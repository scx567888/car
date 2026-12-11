using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using pxr;
using Unity.USD.Core;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

// This importer is selected explicitly for a vehicle's entry layer.
[ScriptedImporter(4, null, new[] { "usda" })]
public sealed class SprintVehicleUsdImporter : ScriptedImporter
{
    private static readonly string[] TransformOps = { "translate", "orient", "scale" };
    private static readonly string[] TransformProperties = { "m_LocalPosition", "m_LocalRotation", "m_LocalScale" };

    public override void OnImportAsset(AssetImportContext context)
    {
        if (!InitUsd.Initialize())
            throw new InvalidOperationException("Unity USD Core could not initialize.");

        using var stage = UsdStage.Open(context.assetPath);
        if (stage == null) throw new InvalidDataException("Could not open " + context.assetPath);
        using var rootPrim = stage.GetDefaultPrim();
        if (!rootPrim.IsValid() || rootPrim.GetPath().ToString() != "/Vehicle" ||
            UsdGeom.UsdGeomGetStageUpAxis(stage).ToString() != "Y" || UsdGeom.UsdGeomGetStageMetersPerUnit(stage) != 1)
            throw new InvalidDataException("The entry must have a /Vehicle default prim, Y up and metersPerUnit = 1.");

        TrackLayers(context, stage);
        var transforms = new Dictionary<string, string>(StringComparer.Ordinal);
        var surfaces = new SprintVehicleUsdSurfaces(context, stage);
        var root = ReadNode(context, rootPrim, null, "", transforms, surfaces);
        context.AddObjectToAsset("Vehicle", root);
        context.SetMainObject(root);

        using var animations = rootPrim.GetChild(new TfToken("Animations"));
        if (!animations.IsValid()) return;
        foreach (var action in animations.GetChildren())
        {
            using (action)
            {
                var clip = ReadClip(action, stage, transforms);
                context.AddObjectToAsset("clip:" + clip.name, clip);
            }
        }
    }

    private static void TrackLayers(AssetImportContext context, UsdStage stage)
    {
        using var layers = stage.GetUsedLayers();
        foreach (var layer in layers)
        {
            using (layer)
            {
                string path = ProjectAssetPath(layer.GetRealPath());
                if (path != null && path != context.assetPath)
                    context.DependsOnSourceAsset(path);
            }
        }
    }

    internal static string ProjectAssetPath(string fullPath)
    {
        if (string.IsNullOrEmpty(fullPath)) return null;
        string relative = Path.GetRelativePath(Application.dataPath, fullPath).Replace('\\', '/');
        return relative == ".." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative)
            ? null : "Assets/" + relative;
    }

    private static GameObject ReadNode(AssetImportContext context, UsdPrim prim, Transform parent, string path,
        Dictionary<string, string> transforms, SprintVehicleUsdSurfaces surfaces)
    {
        var node = new GameObject(SceneNodeName(prim));
        node.transform.SetParent(parent, false);
        using var time = UsdTimeCode.Default();
        using var translation = prim.GetAttribute(new TfToken("xformOp:translate"));
        using var orientation = prim.GetAttribute(new TfToken("xformOp:orient"));
        using var scale = prim.GetAttribute(new TfToken("xformOp:scale"));
        node.transform.localPosition = Position(translation, time);
        node.transform.localRotation = Rotation(orientation, time);
        node.transform.localScale = Scale(scale, time);
        string primPath = prim.GetPath().ToString();
        transforms.Add(primPath, path);
        if (prim.GetTypeName().ToString() == "Mesh")
            ReadMesh(context, prim, primPath, node, surfaces);
        foreach (var child in prim.GetChildren())
        {
            using (child)
            {
                if (child.GetTypeName().ToString() is "GeomSubset" or "Scope") continue;
                string childName = SceneNodeName(child);
                ReadNode(context, child, parent: node.transform, path.Length == 0 ? childName : path + "/" + childName,
                    transforms, surfaces);
            }
        }
        return node;
    }

    internal static string DisplayName(UsdPrim prim)
    {
        using var value = prim.GetMetadata(new TfToken("displayName"));
        return value.IsEmpty() ? prim.GetName().ToString() : (string)value;
    }

    private static string SceneNodeName(UsdPrim prim)
    {
        // Keep the shared v3 JSON and GLB bindings usable while USD uses the canonical part names.
        using var attribute = prim.GetAttribute(new TfToken("vehicle:legacyName"));
        if (!attribute.IsValid() || !attribute.HasAuthoredValue()) return DisplayName(prim);
        using var value = attribute.Get();
        return (string)value;
    }

    private static void ReadMesh(AssetImportContext context, UsdPrim prim, string primPath, GameObject node,
        SprintVehicleUsdSurfaces surfaces)
    {
        using var source = new UsdGeomMesh(prim);
        using VtVec3fArray points = source.GetPointsAttr().Get();
        using VtVec3fArray normals = source.GetNormalsAttr().Get();
        using VtIntArray indices = source.GetFaceVertexIndicesAttr().Get();
        using VtIntArray counts = source.GetFaceVertexCountsAttr().Get();
        var vertices = CopyArray<Vector3>((int)points.size(), points.CopyToArray);
        var vertexNormals = CopyArray<Vector3>((int)normals.size(), normals.CopyToArray);
        var allTriangles = CopyArray<int>((int)indices.size(), indices.CopyToArray);
        var faceSizes = CopyArray<int>((int)counts.size(), counts.CopyToArray);
        using TfToken winding = source.GetOrientationAttr().Get();
        if (faceSizes.Any(n => n != 3) || allTriangles.Length != faceSizes.Length * 3 ||
            vertices.Length != vertexNormals.Length || source.GetNormalsInterpolation().ToString() != "vertex" ||
            winding.ToString() == "leftHanded")
            throw new InvalidDataException("Expected a right-handed triangle mesh with vertex normals at " + primPath);

        // Match the game's glTF coordinate convention without adding a reflected parent transform.
        for (int i = 0; i < vertices.Length; i++) vertices[i].x = -vertices[i].x;
        for (int i = 0; i < vertexNormals.Length; i++) vertexNormals[i].x = -vertexNormals[i].x;
        for (int i = 0; i < allTriangles.Length; i += 3)
            (allTriangles[i + 1], allTriangles[i + 2]) = (allTriangles[i + 2], allTriangles[i + 1]);

        var mesh = new Mesh { name = node.name, indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.vertices = vertices;
        mesh.normals = vertexNormals;
        using var primvars = new UsdGeomPrimvarsAPI(prim);
        SetUvs(mesh, primvars, "st", 0);
        SetUvs(mesh, primvars, "st1", 1);

        using var binding = new UsdShadeMaterialBindingAPI(prim);
        using var subsets = binding.GetMaterialBindSubsets();
        var orderedSubsets = subsets.OrderBy(subset => subset.GetPrim().GetName().ToString(), StringComparer.Ordinal).ToArray();
        var materials = new Material[Math.Max(orderedSubsets.Length, 1)];
        mesh.subMeshCount = materials.Length;
        if (orderedSubsets.Length == 0)
        {
            mesh.SetTriangles(allTriangles, 0, false);
            materials[0] = surfaces.GetMaterial(prim);
        }
        else
        {
            var assigned = new bool[faceSizes.Length];
            for (int slot = 0; slot < orderedSubsets.Length; slot++)
            {
                using var subset = orderedSubsets[slot];
                using VtIntArray faces = subset.GetIndicesAttr().Get();
                var triangles = new int[checked((int)faces.size() * 3)];
                var members = CopyArray<int>((int)faces.size(), faces.CopyToArray);
                for (int i = 0; i < members.Length; i++)
                {
                    int face = members[i];
                    if ((uint)face >= assigned.Length || assigned[face])
                        throw new InvalidDataException("Overlapping or invalid USD material subset at " + primPath);
                    assigned[face] = true;
                    Array.Copy(allTriangles, face * 3, triangles, i * 3, 3);
                }
                mesh.SetTriangles(triangles, slot, false);
                materials[slot] = surfaces.GetMaterial(subset.GetPrim());
            }
            if (Array.IndexOf(assigned, false) >= 0)
                throw new InvalidDataException("USD material subsets do not cover " + primPath);
        }

        mesh.RecalculateBounds();
        if (mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) mesh.RecalculateTangents();
        context.AddObjectToAsset("mesh:" + primPath, mesh);
        node.AddComponent<MeshFilter>().sharedMesh = mesh;
        node.AddComponent<MeshRenderer>().sharedMaterials = materials;
    }

    private static void SetUvs(Mesh mesh, UsdGeomPrimvarsAPI primvars, string name, int channel)
    {
        using var uv = primvars.GetPrimvar(new TfToken(name));
        if (!uv.IsDefined()) return;
        using var value = new VtValue();
        if (uv.GetInterpolation().ToString() != "vertex" || !uv.ComputeFlattened(value, UsdTimeCode.Default()))
            throw new InvalidDataException("Expected vertex UVs on " + mesh.name);
        using VtVec2fArray data = value;
        mesh.SetUVs(channel, CopyArray<Vector2>((int)data.size(), data.CopyToArray));
    }

    private static T[] CopyArray<T>(int count, Action<IntPtr> copy) where T : struct
    {
        var result = new T[count];
        if (count == 0) return result;
        var handle = GCHandle.Alloc(result, GCHandleType.Pinned);
        try { copy(handle.AddrOfPinnedObject()); }
        finally { handle.Free(); }
        return result;
    }

    private static AnimationClip ReadClip(UsdPrim action, UsdStage stage, Dictionary<string, string> targets)
    {
        var clip = new AnimationClip
        {
            name = action.GetName().ToString(), legacy = true, frameRate = (float)stage.GetFramesPerSecond()
        };
        double timeCodesPerSecond = stage.GetTimeCodesPerSecond();
        var boundTracks = new HashSet<(string path, int op)>();
        foreach (var track in action.GetChildren())
        {
            using (track)
            {
                using var targetAttr = track.GetAttribute(new TfToken("target"));
                using var propertyAttr = track.GetAttribute(new TfToken("property"));
                using var attribute = track.GetAttribute(new TfToken("values"));
                if (!targetAttr.IsValid() || !propertyAttr.IsValid() || !attribute.IsValid())
                    throw new InvalidDataException("Missing target, property or values at " + track.GetPath());
                using var targetValue = targetAttr.Get();
                using var propertyValue = propertyAttr.Get();
                using TfToken property = propertyValue;
                string relativePath = (string)targetValue;
                string primPath = relativePath == "." ? "/Vehicle" : "/Vehicle/" + relativePath;
                int op = Array.FindIndex(TransformOps, name => "xformOp:" + name == property.ToString());
                if (op < 0 || !targets.TryGetValue(primPath, out string unityPath) || !boundTracks.Add((primPath, op)))
                    throw new InvalidDataException("Invalid or duplicate vehicle animation target at " + track.GetPath());

                using var times = attribute.GetTimeSamples();
                if (times.Count == 0)
                    throw new InvalidDataException("No time samples at " + track.GetPath());
                int count = op == 1 ? 4 : 3;
                var keys = Enumerable.Range(0, count).Select(_ => new Keyframe[times.Count]).ToArray();
                for (int i = 0; i < times.Count; i++)
                {
                    using var time = new UsdTimeCode(times[i]);
                    float seconds = (float)(times[i] / timeCodesPerSecond);
                    Vector4 value;
                    if (op == 1)
                    {
                        var q = Rotation(attribute, time);
                        value = new Vector4(q.x, q.y, q.z, q.w);
                        if (i > 0 && Vector4.Dot(value, new Vector4(keys[0][i-1].value, keys[1][i-1].value,
                            keys[2][i-1].value, keys[3][i-1].value)) < 0) value = -value;
                    }
                    else value = op == 0 ? Position(attribute, time) : Scale(attribute, time);
                    for (int component = 0; component < count; component++)
                        keys[component][i] = new Keyframe(seconds, value[component]);
                }
                for (int component = 0; component < count; component++)
                {
                    var curve = new AnimationCurve(keys[component]);
                    for (int i = 0; i < curve.length; i++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                        AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    }
                    clip.SetCurve(unityPath, typeof(Transform), TransformProperties[op] + "." + "xyzw"[component], curve);
                }
            }
        }
        clip.EnsureQuaternionContinuity();
        if (clip.empty) throw new InvalidDataException("No transform tracks in " + action.GetPath());
        return clip;
    }

    private static Vector3 Position(UsdAttribute attribute, UsdTimeCode time)
    {
        using (GfVec3f value = attribute.Get(time)) return new Vector3(-value[0], value[1], value[2]);
    }

    private static Vector3 Scale(UsdAttribute attribute, UsdTimeCode time)
    {
        using (GfVec3f value = attribute.Get(time)) return new Vector3(value[0], value[1], value[2]);
    }

    private static Quaternion Rotation(UsdAttribute attribute, UsdTimeCode time)
    {
        using (GfQuatf value = attribute.Get(time))
        using (var v = value.GetImaginary()) return new Quaternion(v[0], -v[1], -v[2], value.GetReal());
    }
}
