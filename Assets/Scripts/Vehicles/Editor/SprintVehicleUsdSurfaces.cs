using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Materials;
using pxr;
using Unity.Collections;
using UnityEditor.AssetImporters;
using UnityEngine;
using Schema = GLTFast.Schema;

// Use the project's glTF shader generator for the equivalent PreviewSurface inputs.
// Geometry, material assignments, values and textures all come from the USD stage.
internal sealed class SprintVehicleUsdSurfaces : IGltfReadable
{
    private readonly AssetImportContext context;
    private readonly UsdStage stage;
    private readonly Dictionary<string, Material> materials = new(StringComparer.Ordinal);
    private readonly Dictionary<(string path, bool linear, TextureWrapMode u, TextureWrapMode v), int> textures = new();
    private readonly List<Texture2D> images = new();
    private static readonly Schema.Texture TextureDescriptor = new();

    public SprintVehicleUsdSurfaces(AssetImportContext context, UsdStage stage)
    {
        this.context = context;
        this.stage = stage;
    }

    public Material GetMaterial(UsdPrim target)
    {
        using var binding = new UsdShadeMaterialBindingAPI(target);
        using var source = binding.ComputeBoundMaterial();
        using var prim = source.GetPrim();
        if (!prim.IsValid()) throw new InvalidDataException("No USD material bound to " + target.GetPath());
        string path = prim.GetPath().ToString();
        // Different parts can reference the same source material under their own namespace.
        string materialId = Value(prim, "vehicle:materialId", path, v => (string)v);
        if (materials.TryGetValue(materialId, out var existing)) return existing;

        using var shader = ConnectedPrim(prim, "outputs:surface");
        if (shader == null || Value(shader, "info:id", "", v => ((TfToken)v).ToString()) != "UsdPreviewSurface")
            throw new InvalidDataException("Expected a UsdPreviewSurface material at " + path);

        Vector3 diffuse = Color(shader, "inputs:diffuseColor", Vector3.one);
        Vector3 emission = Color(shader, "inputs:emissiveColor", Vector3.zero);
        float opacity = Float(shader, "inputs:opacity", 1);
        float threshold = Float(shader, "inputs:opacityThreshold", 0);
        using var opacityTexture = ConnectedPrim(shader, "inputs:opacity");
        var colorTexture = Texture<Schema.TextureInfo>(shader, "inputs:diffuseColor", out var colorScale);
        var emissiveTexture = Texture<Schema.TextureInfo>(shader, "inputs:emissiveColor", out var emissiveScale);
        var normalTexture = Texture<Schema.NormalTextureInfo>(shader, "inputs:normal", out var normalScale);
        var occlusionTexture = Texture<Schema.OcclusionTextureInfo>(shader, "inputs:occlusion", out var occlusionScale);
        var metallicTexture = Texture<Schema.TextureInfo>(shader, "inputs:metallic", out var metallicScale);
        bool dynamicEmission = Value(prim, "vehicle:dynamicEmission", false, v => (bool)v);
        if (colorTexture != null) diffuse = colorScale;
        if (opacityTexture != null) opacity = colorScale.w;
        if (emissiveTexture != null) emission = emissiveScale;
        if (normalTexture != null) normalTexture.scale = normalScale.x * .5f;
        if (occlusionTexture != null) occlusionTexture.strength = occlusionScale.x;

        var description = new Schema.Material
        {
            name = SprintVehicleUsdImporter.DisplayName(prim),
            doubleSided = Value(prim, "vehicle:doubleSided", false, v => (bool)v),
            alphaCutoff = threshold,
            Emissive = new Color(emission.x, emission.y, emission.z),
            emissiveTexture = emissiveTexture,
            normalTexture = normalTexture,
            occlusionTexture = occlusionTexture,
            pbrMetallicRoughness = new Schema.PbrMetallicRoughness
            {
                baseColorFactor = new[] { diffuse.x, diffuse.y, diffuse.z, opacity },
                baseColorTexture = colorTexture,
                metallicFactor = metallicTexture == null ? Float(shader, "inputs:metallic", 0) : metallicScale.z,
                roughnessFactor = metallicTexture == null ? Float(shader, "inputs:roughness", .5f) : metallicScale.y,
                metallicRoughnessTexture = metallicTexture
            }
        };
        description.SetAlphaMode(threshold > 0 ? Schema.MaterialBase.AlphaMode.Mask
            : opacityTexture != null || opacity < 1 ? Schema.MaterialBase.AlphaMode.Blend
            : Schema.MaterialBase.AlphaMode.Opaque);

        var material = MaterialGenerator.GetDefaultMaterialGenerator().GenerateMaterial(description, this);
        if (!material) throw new InvalidDataException("Could not import material " + path);
        if (dynamicEmission)
        {
            var keyword = material.shader.keywordSpace.FindKeyword("_EMISSIVE");
            if (!keyword.isValid) keyword = material.shader.keywordSpace.FindKeyword("_EMISSION");
            if (!keyword.isValid || !SprintVehicleAssetRig.TryGetEmissionProperty(material, out int emissionProperty))
                throw new InvalidDataException("Expected a material with runtime emission at " + path);
            material.EnableKeyword(keyword.name);
            // A connected texture supplies the mask. Keep its emission disabled until the rig sets a color.
            if (emissiveTexture != null) material.SetVector(emissionProperty, Vector4.zero);
        }
        context.AddObjectToAsset("material:" + materialId, material);
        materials.Add(materialId, material);
        return material;
    }

    private T Texture<T>(UsdPrim surface, string input, out Vector4 scale) where T : Schema.TextureInfoBase, new()
    {
        using var sampler = ConnectedPrim(surface, input);
        scale = Vector4.one;
        if (sampler == null) return null;
        if (Value(sampler, "info:id", "", v => ((TfToken)v).ToString()) != "UsdUVTexture")
            throw new InvalidDataException("Expected a UsdUVTexture at " + sampler.GetPath());
        string path = Value(sampler, "inputs:file", "", v => ((SdfAssetPath)v).GetResolvedPath());
        if (string.IsNullOrEmpty(path)) throw new FileNotFoundException("Missing texture at " + sampler.GetPath());
        scale = Value(sampler, "inputs:scale", Vector4.one, v =>
        {
            using GfVec4f s = v;
            return new Vector4(s[0], s[1], s[2], s[3]);
        });
        bool linear = Value(sampler, "inputs:sourceColorSpace", "", v => ((TfToken)v).ToString()) == "raw";
        var wrapU = Wrap(sampler, "inputs:wrapS");
        var wrapV = Wrap(sampler, "inputs:wrapT");
        var key = (path, linear, wrapU, wrapV);
        if (!textures.TryGetValue(key, out int index))
        {
            string relative = SprintVehicleUsdImporter.ProjectAssetPath(path);
            if (relative == null)
                throw new InvalidDataException("Vehicle textures must be under Assets: " + path);
            context.DependsOnSourceAsset(relative);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear)
            {
                name = Path.GetFileNameWithoutExtension(path), wrapModeU = wrapU, wrapModeV = wrapV,
                filterMode = FilterMode.Trilinear
            };
            if (!texture.LoadImage(File.ReadAllBytes(path), markNonReadable: true))
                throw new InvalidDataException("Could not read texture: " + path);
            context.AddObjectToAsset($"texture:{relative}:{linear}:{wrapU}:{wrapV}", texture);
            index = images.Count;
            images.Add(texture);
            textures.Add(key, index);
        }
        using var coordinates = ConnectedPrim(sampler, "inputs:st");
        bool transformed = coordinates != null &&
            Value(coordinates, "info:id", "", v => ((TfToken)v).ToString()) == "UsdTransform2d";
        using var source = transformed ? ConnectedPrim(coordinates, "inputs:in") : null;
        var reader = source ?? coordinates;
        int channel = reader != null && Value(reader, "inputs:varname", "st", v => (string)v) == "st1" ? 1 : 0;
        var textureInfo = new T { index = index, texCoord = channel };
        if (transformed)
        {
            Vector2 ReadVector(VtValue value)
            {
                using GfVec2f vector = value;
                return new Vector2(vector[0], vector[1]);
            }
            if (Value(coordinates, "inputs:rotation", 0f, v => (float)v) != 0f)
                throw new InvalidDataException("Vehicle USD texture coordinates only support tiling and translation at " + coordinates.GetPath());
            var tiling = Value(coordinates, "inputs:scale", Vector2.one, ReadVector);
            var offset = Value(coordinates, "inputs:translation", Vector2.zero, ReadVector);
            var extensions = new Schema.TextureInfoExtensions
            {
                KHR_texture_transform = new Schema.TextureTransform
                {
                    scale = new[] { tiling.x, tiling.y },
                    // Convert the USD UV transform to glTF's opposite vertical coordinate convention.
                    offset = new[] { offset.x, 1f - offset.y - tiling.y }
                }
            };
            switch (textureInfo)
            {
                case Schema.TextureInfo color: color.extensions = extensions; break;
                case Schema.NormalTextureInfo normal: normal.extensions = extensions; break;
                case Schema.OcclusionTextureInfo occlusion: occlusion.extensions = extensions; break;
            }
        }
        return textureInfo;
    }

    private static TextureWrapMode Wrap(UsdPrim sampler, string attribute)
    {
        return Value(sampler, attribute, "repeat", v => ((TfToken)v).ToString()) switch
        {
            "clamp" => TextureWrapMode.Clamp,
            "mirror" => TextureWrapMode.Mirror,
            _ => TextureWrapMode.Repeat
        };
    }

    private UsdPrim ConnectedPrim(UsdPrim prim, string name)
    {
        using var attribute = prim.GetAttribute(new TfToken(name));
        using var connections = new SdfPathVector();
        return attribute.IsValid() && attribute.GetConnections(connections) && connections.Count > 0
            ? stage.GetPrimAtPath(connections[0].GetPrimPath()) : null;
    }

    private static T Value<T>(UsdPrim prim, string name, T fallback, Func<VtValue, T> read)
    {
        using var attr = prim.GetAttribute(new TfToken(name));
        if (!attr.IsValid() || !attr.HasAuthoredValue()) return fallback;
        using var value = attr.Get();
        return read(value);
    }

    private static float Float(UsdPrim prim, string attr, float fallback) => Value(prim, attr, fallback, v => (float)v);

    private static Vector3 Color(UsdPrim prim, string attr, Vector3 fallback) => Value(prim, attr, fallback, v =>
    {
        using GfVec3f rgb = v;
        return new Vector3(rgb[0], rgb[1], rgb[2]);
    });

    // The shader generator consumes only the texture methods of IGltfReadable.
    public Schema.TextureBase GetSourceTexture(int index = 0) => TextureDescriptor;
    public Texture2D GetTexture(int index = 0) => images[index];
    public bool IsTextureYFlipped(int index = 0) => false;
    public int MaterialCount => materials.Count;
    public int ImageCount => images.Count;
    public int TextureCount => images.Count;
    public Texture2D GetImage(int index = 0) => GetTexture(index);
    public Material GetMaterial(int index = 0) => throw new NotSupportedException();
    public Material GetDefaultMaterial() => throw new NotSupportedException();
    public Task<Material> GetMaterialAsync(int index) => throw new NotSupportedException();
    public Task<Material> GetMaterialAsync(int index, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<Material> GetDefaultMaterialAsync() => throw new NotSupportedException();
    public Task<Material> GetDefaultMaterialAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    public int MaterialsVariantsCount => 0;
    public string GetMaterialsVariantName(int index) => throw new NotSupportedException();
    public IMaterialsVariantsSlot[] GetMaterialsVariantsSlots(int meshIndex, int meshNumeration) => throw new NotSupportedException();
    public Schema.CameraBase GetSourceCamera(uint index) => throw new NotSupportedException();
    public Schema.MaterialBase GetSourceMaterial(int index = 0) => throw new NotSupportedException();
    public Schema.MeshBase GetSourceMesh(int meshIndex) => throw new NotSupportedException();
    public Schema.MeshPrimitiveBase GetSourceMeshPrimitive(int meshIndex, int primitiveIndex) => throw new NotSupportedException();
    public Schema.NodeBase GetSourceNode(int index = 0) => throw new NotSupportedException();
    public Schema.Scene GetSourceScene(int index = 0) => throw new NotSupportedException();
    public Schema.Image GetSourceImage(int index = 0) => throw new NotSupportedException();
    public Schema.LightPunctual GetSourceLightPunctual(uint index) => throw new NotSupportedException();
    public Matrix4x4[] GetBindPoses(int skinId) => throw new NotSupportedException();
    public NativeSlice<byte> GetAccessor(int accessorIndex) => throw new NotSupportedException();
    public NativeSlice<byte> GetAccessorData(int accessorIndex) => throw new NotSupportedException();
}
