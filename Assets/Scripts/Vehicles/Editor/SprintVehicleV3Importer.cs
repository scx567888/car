using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed class SprintVehicleV3Importer : AssetPostprocessor
{
    private const string ModelDirectory = "Assets/Vehicles/";
    private const string PrefabDirectory = "Assets/Game/Vehicles/";
    private const string UsdEntry = "USD/Vehicle.usda";
    private const string LegacyUsdEntry = "usd/Vehicle.usda";
    private static readonly string[] Corners = { "FL", "FR", "RL", "RR" };
    private static readonly HashSet<string> Pending = new(StringComparer.Ordinal);

    [MenuItem("Assets/Vehicles/Import Selected Vehicle", true)]
    private static bool CanImportSelected() => TryGetConfiguration(AssetDatabase.GetAssetPath(Selection.activeObject), out _);

    [MenuItem("Assets/Vehicles/Import Selected Vehicle")]
    private static void ImportSelected()
    {
        if (TryGetConfiguration(AssetDatabase.GetAssetPath(Selection.activeObject), out var config))
            Selection.activeObject = ImportVehicle(config);
    }

    [MenuItem("Assets/Vehicles/Import Selected USD Vehicle", true)]
    private static bool CanImportSelectedUsd() => TryGetUsdConfiguration(AssetDatabase.GetAssetPath(Selection.activeObject), out _);

    [MenuItem("Assets/Vehicles/Import Selected USD Vehicle")]
    private static void ImportSelectedUsd()
    {
        if (TryGetUsdConfiguration(AssetDatabase.GetAssetPath(Selection.activeObject), out var config))
            Selection.activeObject = ImportUsdVehicle(config);
    }

    private static bool TryGetUsdConfiguration(string asset, out string config)
    {
        config = null;
        if (string.IsNullOrEmpty(asset) || !asset.StartsWith(ModelDirectory, StringComparison.Ordinal)) return false;
        string[] path = asset.Substring(ModelDirectory.Length).Split('/');
        if (path.Length != 3 || path[1] is not ("USD" or "usd") || path[2] != "Vehicle.usda") return false;
        config = ModelDirectory + path[0] + "/" + (path[1] == "USD" ? "Vehicle.json" : path[0] + ".json");
        return File.Exists(config) && File.Exists(asset);
    }

    private static bool TryGetConfiguration(string asset, out string config)
    {
        config = null;
        if (string.IsNullOrEmpty(asset) || !asset.StartsWith(ModelDirectory, StringComparison.Ordinal)) return false;
        string[] path = asset.Substring(ModelDirectory.Length).Split('/');
        if (path.Length != 2) return false;
        if (path[1] == "Vehicle.json") config = asset;
        else if (path[1] == path[0] + ".json" || path[1] == path[0] + ".glb")
            config = ModelDirectory + path[0] + "/" + path[0] + ".json";
        else return false;
        return File.Exists(config);
    }

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous)
    {
        foreach (string path in imported.Concat(moved))
            if (TryGetConfiguration(path, out var config)) Pending.Add(config);
        if (Pending.Count > 0)
        {
            EditorApplication.delayCall -= ImportPending;
            EditorApplication.delayCall += ImportPending;
        }
    }

    private static void ImportPending()
    {
        var paths = Pending.ToArray();
        Pending.Clear();
        foreach (string path in paths)
        {
            try
            {
                if (!TryGetConfiguration(path, out _)) continue;
                var config = ReadConfig(path);
                var version = (double?)config["schemaVersion"];
                var entry = (string)config["model"]?["file"];
                if ((version == 1 && entry == UsdEntry) ||
                    (version == 3 && (entry == LegacyUsdEntry || File.Exists(Path.ChangeExtension(path, ".glb")))))
                    ImportVehicle(path);
            }
            catch (Exception error)
            {
                Debug.LogError($"Vehicle import failed for {path}: {error.Message}");
            }
        }
    }

    public static GameObject ImportVehicle(string configPath) => ImportVehicle(configPath, forceUsd: false);

    public static GameObject ImportUsdVehicle(string configPath) => ImportVehicle(configPath, forceUsd: true);

    private static GameObject ImportVehicle(string configPath, bool forceUsd)
    {
        if (!TryGetConfiguration(configPath, out var exact) || exact != configPath)
            throw new InvalidDataException("Expected a vehicle JSON under Assets/Vehicles.");

        var config = ReadConfig(configPath);
        bool canonical = Path.GetFileName(configPath) == "Vehicle.json";
        Require((double?)config["schemaVersion"] == (canonical ? 1 : 3), "Unexpected vehicle schema version.");
        var model = config["model"] as JObject ?? throw new InvalidDataException("Missing model.");
        string name = Path.GetFileNameWithoutExtension(configPath);
        string declaredFile = (string)model["file"];
        string usdEntry = canonical ? UsdEntry : LegacyUsdEntry;
        bool declaredUsd = declaredFile == usdEntry;
        Require((declaredUsd || (!canonical && declaredFile == name + ".glb")) && (string)model["root"] == "Vehicle" &&
            (string)model["coordinateSpace"] == "unityMeters", "Unexpected model file, root or coordinate system.");
        bool usd = declaredUsd || forceUsd;
        string vehicleFolder = Path.GetDirectoryName(configPath).Replace('\\', '/');
        string modelPath = vehicleFolder + "/" + (usd ? usdEntry : declaredFile);
        Require(File.Exists(modelPath), "Missing vehicle model " + modelPath);

        string configuredPrefab = (string)config["gamePhysics"]?["prefab"];
        string defaultPrefab = canonical ? vehicleFolder + "/Unity/Vehicle.prefab" : PrefabDirectory + name + ".prefab";
        Require(string.IsNullOrEmpty(configuredPrefab) || configuredPrefab == defaultPrefab ||
            (!canonical && configuredPrefab == vehicleFolder + "/预制体/" + name + ".prefab"),
            "Prefab path must match the vehicle directory name.");
        string canonicalPrefabPath = string.IsNullOrEmpty(configuredPrefab) ? defaultPrefab : configuredPrefab;
        string prefabPath = usd && !declaredUsd ? canonicalPrefabPath[..^7] + "-USD.prefab" : canonicalPrefabPath;
        string profile = (string)model["profile"];
        Require(profile is "visual" or "drivable", "Invalid visual/drivable profile.");

        if (usd)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(modelPath) is not SprintVehicleUsdImporter)
                AssetDatabase.SetImporterOverride<SprintVehicleUsdImporter>(modelPath);
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
        }
        var imported = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        Require(imported != null, "Could not load an imported vehicle from " + modelPath);
        // glTFast uses the asset filename as the name of a collapsed scene root.
        string wheelGroup = canonical ? "WheelVisuals" : "Wheel visuals";
        var candidates = imported.GetComponentsInChildren<Transform>(true).Where(t => (t.name == "Vehicle" || t == imported.transform) &&
            t.Find("Bodywork/BodyShell") && t.Find(wheelGroup)).ToArray();
        Require(candidates.Length == 1, "Expected one canonical Vehicle root.");
        var sourcePrimitives = usd
            ? candidates[0].GetComponentsInChildren<MeshFilter>(true).ToDictionary(
                filter => "Vehicle/" + AnimationUtility.CalculateTransformPath(filter.transform, candidates[0]),
                filter => filter.sharedMesh.subMeshCount, StringComparer.Ordinal)
            : ReadPrimitiveCounts(ReadGlbJson(modelPath));

        var scene = EditorSceneManager.NewPreviewScene();
        GameObject instance = null;
        try
        {
            instance = Object.Instantiate(candidates[0].gameObject);
            instance.name = "Vehicle";
            SceneManager.MoveGameObjectToScene(instance, scene);
            var bindings = model["parts"] as JObject ?? throw new InvalidDataException("Missing model.parts.");
            var resolved = new Dictionary<string, Transform>(StringComparer.Ordinal);
            var claimed = new HashSet<Transform>();
            foreach (var item in bindings.Properties())
            {
                string state = (string)item.Value["state"];
                string path = (string)item.Value["path"];
                if (state is "shared" or "material" or "absent" or "unknown" or "notApplicable") continue;
                Require(state is "separate" or "anchor", "Unknown binding state for " + item.Name);
                var node = Resolve(instance.transform, path);
                Require(claimed.Add(node), "Multiple independent bindings at " + path);
                if (state == "anchor") Require(!node.TryGetComponent<Renderer>(out _), "Anchor has visible geometry: " + path);
                resolved.Add(item.Name, node);
            }

            foreach (var item in bindings.Properties())
            {
                string state = (string)item.Value["state"];
                if (state is not ("shared" or "material")) continue;
                string ownerId = (string)item.Value["owner"];
                Require(ownerId != null && (string)bindings[ownerId]?["state"] == "separate" && resolved.ContainsKey(ownerId),
                    "Shared provider is missing for " + item.Name);
                if ((string)item.Value["path"] is string sharedPath)
                {
                    var node = Resolve(instance.transform, sharedPath);
                    Require(node.IsChildOf(resolved[ownerId]), "Shared geometry is outside its owner: " + sharedPath);
                    if (state == "material") ValidatePrimitiveIndices(item.Value["primitiveIndices"], sourcePrimitives, sharedPath);
                }
                else Require(state != "material", "Material binding requires a mesh path for " + item.Name);
            }
            Require(resolved.GetValueOrDefault("Vehicle") == instance.transform &&
                resolved.GetValueOrDefault("Bodywork") == instance.transform.Find("Bodywork") &&
                resolved.GetValueOrDefault("BodyShell") == instance.transform.Find("Bodywork/BodyShell") &&
                resolved.GetValueOrDefault("WheelVisuals") == instance.transform.Find(wheelGroup), "Missing core vehicle bindings.");
            var wheels = ReadWheels(model,instance.transform,resolved,profile == "drivable",canonical);
            var (emitters, projectors) = ReadLamps(model,bindings,resolved,instance.transform,sourcePrimitives);
            string prefabFolder = Path.GetDirectoryName(prefabPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(prefabFolder))
            {
                string parent = Path.GetDirectoryName(prefabFolder).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(parent)) AssetDatabase.CreateFolder("Assets", "Game");
                AssetDatabase.CreateFolder(parent, Path.GetFileName(prefabFolder));
            }
            var hinges = ReadHinges(model,config["gamePhysics"]?["panelTuning"],resolved,modelPath,prefabPath,instance.transform);

            var rig = instance.AddComponent<SprintVehicleAssetRig>();
            rig.Bind(hinges, wheels, emitters, projectors);
            if (emitters.Length > 0 || projectors.Length > 0) instance.AddComponent<SprintVehicleLighting>();

            foreach (var item in resolved)
            {
                var id = item.Key;
                if (!(id is "Hood" or "Hatch" || id == "Door_FL" || id == "Door_FR" || id == "Door_RL" || id == "Door_RR")) continue;
                var marker = new SerializedObject(item.Value.gameObject.AddComponent<SprintBreakawayPart>());
                marker.FindProperty("kind").enumValueIndex = (int)(id == "Hood" ? SprintBreakawayPart.Kind.Hood :
                    id == "Hatch" ? SprintBreakawayPart.Kind.Hatch : SprintBreakawayPart.Kind.Door);
                marker.ApplyModifiedPropertiesWithoutUndo();
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath, out bool saved);
            Require(saved && prefab != null, "Could not save generated prefab " + prefabPath);
            return prefab;
        }
        finally
        {
            if (instance) Object.DestroyImmediate(instance);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static SprintVehicleAssetRig.Hinge[] ReadHinges(JObject model, JToken tuning, Dictionary<string, Transform> resolved,
        string modelPath,string prefabPath,Transform root)
    {
        var result = new List<SprintVehicleAssetRig.Hinge>();
        var joints = model["joints"] as JObject ?? throw new InvalidDataException("Missing model.joints.");
        var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().ToArray();
        var claimed = new HashSet<Transform>();
        foreach (var item in joints.Properties())
        {
            var data = item.Value;
            string id = (string)data["target"];
            string kind = (string)data["kind"];
            if (kind == "link")
            {
                Debug.LogWarning($"Vehicle preview has no two-point link driver for {item.Name}.");
                continue;
            }
            Require(id != null && item.Name.StartsWith(id+".",StringComparison.Ordinal) && resolved.ContainsKey(id),
                "Missing independent joint target: "+item.Name);
            string operation = item.Name.Substring(id.Length+1);
            var target = resolved[id];
            Require(target.localScale == Vector3.one && claimed.Add(target),
                "Joint expects an unscaled, independently driven node: "+item.Name);
            var motion = new SprintVehicleAssetRig.Hinge
            {
                partId=id, operation=operation, target=target, openSeconds=.35f, closeSeconds=.28f
            };

            switch (kind)
            {
                case "revolute":
                    var frame=data["frame"];
                    Require((string)frame?["space"]=="partClosedLocal","Unsupported joint frame at "+item.Name);
                    motion.axis=ReadAxis(frame["axis"]);
                    motion.pivot=ReadVector(frame["pivotM"]);
                    motion.min=(float)data["minDeg"];
                    motion.max=(float)data["maxDeg"];
                    break;

                case "prismatic":
                    Require((string)data["space"]=="partClosedLocal","Unsupported joint frame at "+item.Name);
                    motion.linear=true;
                    motion.axis=ReadAxis(data["axis"]);
                    motion.min=(float)data["minM"];
                    motion.max=(float)data["maxM"];
                    break;

                case "clip":
                    string openName=(string)data["openClip"];
                    string closeName=(string)data["closeClip"];
                    motion.openClip=clips.SingleOrDefault(c=>c.name==openName);
                    motion.reverseClose=(bool?)data["reverseClose"]??false;
                    motion.closeClip=motion.reverseClose ? motion.openClip : clips.SingleOrDefault(c=>c.name==closeName);
                    Require(motion.openClip && motion.closeClip,"Missing model clip at "+item.Name);
                    motion.openClip=BindClipToPrefab(motion.openClip,root,prefabPath);
                    motion.closeClip=motion.reverseClose?motion.openClip:BindClipToPrefab(motion.closeClip,root,prefabPath);
                    motion.openSeconds=(float?)data["durationS"]??motion.openClip.length;
                    motion.closeSeconds=(float?)data["durationS"]??motion.closeClip.length;
                    motion.max=1f;
                    break;

                default:
                    throw new InvalidDataException("This importer does not drive "+kind+" joints: "+item.Name);
            }

            if (!motion.openClip && !motion.linear && operation=="Open")
            {
                var game=tuning?[id];
                motion.openSeconds=(float?)game?["openDurationS"]??motion.openSeconds;
                motion.closeSeconds=(float?)game?["closeDurationS"]??motion.closeSeconds;
                if ((float?)game?["maxOpenAngleDeg"] is float limit)
                {
                    Require(float.IsFinite(limit) && limit>0f && limit<=Mathf.Max(Mathf.Abs(motion.min),Mathf.Abs(motion.max)),
                        "Invalid panel angle for "+id);
                    motion.min=Mathf.Max(motion.min,-limit);
                    motion.max=Mathf.Min(motion.max,limit);
                }
            }
            Require(float.IsFinite(motion.min) && float.IsFinite(motion.max) && motion.min<=0f && motion.max>=0f &&
                motion.min<motion.max && float.IsFinite(motion.openSeconds) && motion.openSeconds>0 &&
                float.IsFinite(motion.closeSeconds) && motion.closeSeconds>0,"Invalid range or timing at "+item.Name);
            result.Add(motion);
        }
        return result.ToArray();
    }

    private static AnimationClip BindClipToPrefab(AnimationClip source,Transform root,string prefabPath)
    {
        var bindings=AnimationUtility.GetCurveBindings(source);
        Require(bindings.Length>0,"Clip does not contain transform bindings: "+source.name);
        const string prefix="Vehicle/";
        bool stripRoot=bindings.All(b=>b.path.StartsWith(prefix,StringComparison.Ordinal)||b.path=="Vehicle");
        if(!stripRoot && bindings.All(b=>b.path.Length==0||root.Find(b.path))) return source;

        var corrected=new AnimationClip { name=source.name, frameRate=source.frameRate, legacy=true };
        try
        {
            foreach (var sourceBinding in bindings)
            {
                var binding=sourceBinding;
                if(stripRoot)binding.path=binding.path=="Vehicle"?"":binding.path.Substring(prefix.Length);
                Require((binding.path.Length==0||root.Find(binding.path))&&binding.type==typeof(Transform),
                    "Clip target cannot resolve in vehicle prefab: "+source.name+" / "+sourceBinding.path);
                AnimationUtility.SetEditorCurve(corrected,binding,AnimationUtility.GetEditorCurve(source,sourceBinding));
            }
            corrected.EnsureQuaternionContinuity();

            string bankPath=Path.ChangeExtension(prefabPath,null)+"-Clips.asset";
            var bank=AssetDatabase.LoadAssetAtPath<SprintVehicleClipBank>(bankPath);
            if(!bank)
            {
                bank=ScriptableObject.CreateInstance<SprintVehicleClipBank>();
                AssetDatabase.CreateAsset(bank,bankPath);
            }
            var existing=AssetDatabase.LoadAllAssetsAtPath(bankPath).OfType<AnimationClip>()
                .SingleOrDefault(clip=>clip.name==corrected.name);
            if(existing)
            {
                EditorUtility.CopySerialized(corrected,existing);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                existing=corrected;
                AssetDatabase.AddObjectToAsset(existing,bank);
            }
            AssetDatabase.SaveAssets();
            return existing;
        }
        finally
        {
            if(!AssetDatabase.Contains(corrected))Object.DestroyImmediate(corrected);
        }
    }


    private static SprintVehicleAssetRig.Wheel[] ReadWheels(JObject model, Transform root,
        Dictionary<string, Transform> resolved, bool drivable, bool canonical)
    {
        var result = new SprintVehicleAssetRig.Wheel[Corners.Length];
        var group = resolved["WheelVisuals"];
        int sibling = 0;
        for (int index = 0; index < Corners.Length; index++)
        {
            string c = Corners[index];
            if (!resolved.TryGetValue("Wheel_" + c, out var spin))
            {
                Require(!drivable, "Missing drivable wheel " + c);
                continue;
            }
            Require(spin.parent == group && spin.GetSiblingIndex() == sibling++, "Wrong wheel parent or order for " + c);
            var wheel = model["wheels"]?[c] ?? throw new InvalidDataException("Missing measured wheel " + c);
            float radius = (float)wheel["radiusM"];
            Require(radius > 0f && float.IsFinite(radius) && spin.GetComponentsInChildren<Renderer>(true).Length > 0,
                "Missing rendered tire/rim or wheel radius for " + c);
            Require(Vector3.Distance(ReadVector(wheel["centerM"]),root.InverseTransformPoint(spin.position)) < .001f,
                "Measured wheel center disagrees with the model at " + c);
            var brake = "Brake_" + c;
            resolved.TryGetValue(canonical ? brake : "BrakeCarrier_" + c, out var carrier);
            resolved.TryGetValue(canonical ? brake + "_Disc" : "HubRotor_" + c, out var rotor);
            if (carrier) Require(carrier.parent == root.Find(canonical ? "BrakeVisuals" : "Brake visuals") &&
                Vector3.Distance(carrier.position,spin.position) < .001f, "Brake carrier misaligned at " + c);
            if (rotor) Require(carrier && rotor.parent == carrier && rotor.localPosition.sqrMagnitude < .00000025f, "Hub rotor pivot must coincide with the wheel axle at " + c);
            foreach (string part in new[] { canonical ? brake + "_Caliper" : "Caliper_" + c, "Knuckle_" + c, "DustShield_" + c })
            {
                if (!resolved.TryGetValue(part, out var fixedPart)) continue;
                Require(carrier && fixedPart.IsChildOf(carrier) && !fixedPart.IsChildOf(spin)
                    && (!rotor || !fixedPart.IsChildOf(rotor)),
                    part + " must follow the brake carrier without wheel roll.");
            }
            result[index] = new SprintVehicleAssetRig.Wheel
            { spinning = spin, carrier = carrier, rotor = rotor, axle = ReadAxis(wheel["axleAxis"]) };
        }
        Require(sibling == group.childCount, "Wheel group contains unbound or unexpected children.");
        return result;
    }

    private static (SprintVehicleAssetRig.Emitter[], SprintVehicleAssetRig.Projector[]) ReadLamps(JObject model, JObject bindings,
        Dictionary<string, Transform> resolved, Transform root, Dictionary<string, int> primitiveCounts)
    {
        var result = new List<SprintVehicleAssetRig.Emitter>();
        var projectors = new List<SprintVehicleAssetRig.Projector>();
        var lighting = model["lighting"] as JObject ?? throw new InvalidDataException("Missing model.lighting.");
        var claimed = new HashSet<(Renderer, int, int)>();
        foreach (var channel in lighting.Properties())
        {
            var fixtures = ((JArray)channel.Value["fixtures"]).Select(f =>
            {
                string id = (string)f;
                string owner = (string)bindings[id]?["owner"] ?? id;
                return resolved.TryGetValue(owner, out var found) ? found : throw new InvalidDataException("Missing lamp fixture " + id);
            }).ToArray();
            if (channel.Value["projections"] is JArray projections)
            {
                foreach (var projection in projections)
                {
                    string id = (string)projection["anchor"];
                    var anchor = resolved.GetValueOrDefault(id);
                    Require(anchor && fixtures.Any(f => anchor.IsChildOf(f)), "Invalid lamp projection anchor " + id);
                    float range = (float)projection["rangeM"];
                    float candela = (float)projection["intensityCd"];
                    float angle = (float)projection["outerConeDeg"];
                    Require(float.IsFinite(range) && range > 0f && float.IsFinite(candela) && candela >= 0f &&
                        angle > 0f && angle <= 179f, "Invalid lamp projection values at " + id);
                    var light = anchor.gameObject.AddComponent<Light>();
                    light.type = LightType.Spot;
                    light.range = range;
                    light.spotAngle = angle;
                    light.innerSpotAngle = angle * .52f;
                    // Map the authored candela value to the project's URP scene intensity.
                    light.intensity = candela * .001f;
                    light.enabled = false;
                    projectors.Add(new SprintVehicleAssetRig.Projector { channel = channel.Name, light = light });
                }
            }
            var targets=channel.Value["targets"] as JArray;
            if(targets==null) continue;
            foreach (var target in targets)
            {
                string path = (string)target["path"];
                if ((string)target["kind"]=="visibility")
                {
                    Debug.LogWarning("Vehicle preview omits visibility lamp binding at "+path+".");
                    continue;
                }
                var node = Resolve(root, path);
                Require((string)target["kind"] == "emissive" && fixtures.Any(f => node.IsChildOf(f)),
                    "Unsupported lamp mode or target outside fixture at " + path);
                ValidatePrimitiveIndices(target["primitiveIndices"],primitiveCounts,path);
                var renderer = node.GetComponent<Renderer>();
                Require(renderer != null && primitiveCounts[path] == 1 && renderer.sharedMaterials.Length == 1,
                    "Emitter requires a verifiable one-primitive mesh node at " + path);
                var material = renderer.sharedMaterials[0];
                Require(SprintVehicleAssetRig.TryGetEmissionProperty(material, out _) &&
                    (material.IsKeywordEnabled("_EMISSIVE") || material.IsKeywordEnabled("_EMISSION")),
                    "Shader emission variant is disabled at " + path);
                var color = ReadVector(target["colorLinear"]);
                float scale = (float)target["strength"];
                int priority = (int?)channel.Value["priority"] ?? 0;
                Require(float.IsFinite(scale) && scale >= 0f && color.x >= 0f && color.y >= 0f && color.z >= 0f &&
                    claimed.Add((renderer,0,priority)), "Invalid emission or priority collision at " + path);
                result.Add(new SprintVehicleAssetRig.Emitter
                {
                    channel = channel.Name, renderer = renderer, slot = 0, priority = priority,
                    output = new Color(color.x * scale,color.y * scale,color.z * scale,1f)
                });
            }
        }
        return (result.ToArray(), projectors.ToArray());
    }

    private static Dictionary<string, int> ReadPrimitiveCounts(JObject glb)
    {
        var nodes = (JArray)glb["nodes"];
        var scenes = (JArray)glb["scenes"];
        var roots = (JArray)scenes[(int?)glb["scene"] ?? 0]["nodes"];
        Require(roots.Count == 1 && (string)nodes[(int)roots[0]]["name"] == "Vehicle","GLB default scene needs a single Vehicle root.");
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        void Visit(int index, string parent)
        {
            var n = nodes[index];
            var path = parent + (string)n["name"];
            int count = n["mesh"] != null ? ((JArray)glb["meshes"][(int)n["mesh"]]["primitives"]).Count : 0;
            Require(result.TryAdd(path,count),"Duplicate GLB node path " + path);
            if (n["children"] is JArray children) foreach (var child in children) Visit((int)child,path + "/");
        }
        Visit((int)roots[0], "");
        return result;
    }

    private static void ValidatePrimitiveIndices(JToken token, Dictionary<string, int> counts, string path)
    {
        Require(counts.TryGetValue(path,out var count) && token is JArray indices && indices.Count > 0 &&
            indices.All(index => index.Type == JTokenType.Integer && (int)index >= 0 && (int)index < count),
            "Missing or invalid primitive indices at " + path);
    }

    private static JObject ReadConfig(string file) => JObject.Parse(File.ReadAllText(file),
        new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

    private static JObject ReadGlbJson(string file)
    {
        using var reader = new BinaryReader(File.OpenRead(file));
        Require(reader.ReadUInt32() == 0x46546C67 && reader.ReadUInt32() == 2, "Expected a glTF 2.0 GLB.");
        Require(reader.ReadUInt32() == reader.BaseStream.Length, "GLB length does not match header.");
        int length = reader.ReadInt32();
        Require(reader.ReadUInt32() == 0x4E4F534A && length > 0 && length <= reader.BaseStream.Length - 20, "Missing GLB JSON chunk.");
        return JObject.Parse(System.Text.Encoding.UTF8.GetString(reader.ReadBytes(length)));
    }

    private static Transform Resolve(Transform root, string path)
    {
        Require(path == "Vehicle" || path?.StartsWith("Vehicle/",StringComparison.Ordinal) == true,
            "Invalid Vehicle path " + path);
        if (path == "Vehicle") return root;
        var node = root.Find(path.Substring("Vehicle/".Length));
        Require(node != null, "Imported node does not resolve: " + path);
        return node;
    }

    private static Vector3 ReadVector(JToken token)
    {
        if (token is not JArray { Count: 3 } values) throw new InvalidDataException("Expected XYZ vector.");
        var v = new Vector3((float)values[0],(float)values[1],(float)values[2]);
        Require(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), "Non-finite XYZ vector.");
        return v;
    }

    private static Vector3 ReadAxis(JToken token)
    {
        var result = ReadVector(token);
        Require(Mathf.Abs(result.sqrMagnitude - 1f) < .001f, "Expected a unit axis.");
        return result;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}

