"""Split the Xingyuan GLB into an editable OpenUSD asset (requires usd-core and numpy)."""

import argparse
from collections import defaultdict
import json
import os
from pathlib import Path
import re
import struct

import numpy as np
from pxr import Gf, Sdf, Tf, Usd, UsdGeom, UsdShade, Vt


SOURCE = Path("Assets/Vehicles/吉利星愿/吉利星愿.glb")
VALUE_TYPES = Sdf.ValueTypeNames
COMPONENT_TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
COMPONENT_COUNTS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def identifier(name):
    return Tf.MakeValidIdentifier(name)


def unique_name(name, existing):
    candidate = identifier(name)
    suffix = 2
    while candidate.casefold() in existing:
        candidate = f"{identifier(name)}_{suffix:02d}"
        suffix += 1
    existing.add(candidate.casefold())
    return candidate


def relative_asset(target, layer):
    path = os.path.relpath(target, layer.parent).replace(os.sep, "/")
    return path if path.startswith("../") else "./" + path


def create_stage(path):
    path.parent.mkdir(parents=True, exist_ok=True)
    stage = Usd.Stage.CreateNew(str(path.resolve()))
    UsdGeom.SetStageUpAxis(stage, UsdGeom.Tokens.y)
    UsdGeom.SetStageMetersPerUnit(stage, 1)
    return stage


def read_glb(path):
    data = path.read_bytes()
    magic, version, size, json_size, json_tag = struct.unpack_from("<4sIII4s", data)
    if (magic, version, size, json_tag) != (b"glTF", 2, len(data), b"JSON"):
        raise ValueError("Expected a glTF 2.0 binary with a JSON chunk")
    binary_size, binary_tag = struct.unpack_from("<I4s", data, 20 + json_size)
    if binary_tag != b"BIN\0" or 28 + json_size + binary_size != size:
        raise ValueError("Expected one embedded GLB buffer")
    return json.loads(data[20:20 + json_size]), memoryview(data)[28 + json_size:]


def quaternion(value):
    x, y, z, w = value
    return Gf.Quatf(float(w), Gf.Vec3f(float(x), float(y), float(z)))


def vector(value):
    return Gf.Vec3f(*(float(item) for item in value))


class Vehicle:
    def __init__(self, source, destination):
        self.data, self.buffer = read_glb(source)
        self.destination = destination
        self.nodes = self.data["nodes"]
        self.node_paths = {}
        self.mesh_paths = {}
        self.materials = {}
        self.mesh_counts = {}
        self.mesh_users = defaultdict(list)
        for node in self.nodes:
            if "mesh" in node:
                self.mesh_users[node["mesh"]].append(node["name"])
        names_path = Path(__file__).with_name("vehicle_usd_names") / (source.stem + ".json")
        self.names = json.loads(names_path.read_text(encoding="utf-8")) if names_path.is_file() else {}
        self.part_names = set()
        if self.data.get("extensionsRequired") or self.data.get("skins"):
            raise ValueError("This converter expects uncompressed rigid vehicle meshes")

    def accessor(self, index):
        accessor = self.data["accessors"][index]
        if accessor.get("sparse") or accessor.get("normalized"):
            raise ValueError(f"Unsupported accessor {index}")
        view = self.data["bufferViews"][accessor["bufferView"]]
        dtype = np.dtype(COMPONENT_TYPES[accessor["componentType"]])
        components = COMPONENT_COUNTS[accessor["type"]]
        return np.ndarray(
            (accessor["count"], components),
            dtype=dtype,
            buffer=self.buffer,
            offset=view.get("byteOffset", 0) + accessor.get("byteOffset", 0),
            strides=(view.get("byteStride", dtype.itemsize * components), dtype.itemsize),
        )

    def write_textures(self):
        folder = self.destination / "Textures"
        folder.mkdir(exist_ok=True, parents=True)
        self.images = []
        names = self.names.get("textures", {})
        assigned = set()
        for image in self.data["images"]:
            suffix = {"image/png": ".png", "image/jpeg": ".jpg"}[image["mimeType"]]
            source_name = image.get("name") or "Image"
            name = unique_name(names.get(source_name, Path(source_name).stem), assigned)
            path = folder / (name + suffix)
            view = self.data["bufferViews"][image["bufferView"]]
            offset = view.get("byteOffset", 0)
            path.write_bytes(self.buffer[offset:offset + view["byteLength"]])
            self.images.append(path)

    def connect_texture(self, shader, channel, info, color_space, scale, bias=None):
        material = shader.GetPath().GetParentPath()
        stage = shader.GetPrim().GetStage()
        texture = self.data["textures"][info["index"]]
        uv_set = info.get("texCoord", 0)
        reader_path = material.AppendChild(f"UV{uv_set}")
        reader = UsdShade.Shader.Get(stage, reader_path)
        if not reader:
            reader = UsdShade.Shader.Define(stage, reader_path)
            reader.CreateIdAttr("UsdPrimvarReader_float2")
            reader.CreateInput("varname", VALUE_TYPES.String).Set("st" if uv_set == 0 else f"st{uv_set}")
            reader.CreateOutput("result", VALUE_TYPES.Float2)
        sampler = UsdShade.Shader.Define(stage, material.AppendChild(channel))
        sampler.CreateIdAttr("UsdUVTexture")
        image_name = self.data["images"][texture["source"]].get("name")
        if image_name:
            sampler.GetPrim().SetCustomDataByKey("gltfImageName", image_name)
        sampler.CreateInput("file", VALUE_TYPES.Asset).Set(
            Sdf.AssetPath(relative_asset(self.images[texture["source"]], Path(stage.GetRootLayer().realPath)))
        )
        sampler.CreateInput("sourceColorSpace", VALUE_TYPES.Token).Set(color_space)
        sampler.CreateInput("st", VALUE_TYPES.Float2).ConnectToSource(reader.GetOutput("result"))
        gltf_sampler = self.data["samplers"][texture["sampler"]] if "sampler" in texture else {}
        wraps = {10497: "repeat", 33071: "clamp", 33648: "mirror"}
        for usd_name, gltf_name in (("wrapS", "wrapS"), ("wrapT", "wrapT")):
            sampler.CreateInput(usd_name, VALUE_TYPES.Token).Set(wraps[gltf_sampler.get(gltf_name, 10497)])
        if scale != (1, 1, 1, 1):
            sampler.CreateInput("scale", VALUE_TYPES.Float4).Set(Gf.Vec4f(*scale))
        if bias:
            sampler.CreateInput("bias", VALUE_TYPES.Float4).Set(Gf.Vec4f(*bias))
        return sampler

    def write_materials(self):
        filenames = set()
        names = self.names.get("materials", {})
        for index, source in enumerate(self.data["materials"]):
            source_name = source.get("name") or "Material"
            name = unique_name(names.get(source_name, source_name), filenames)
            library = self.destination / "Materials" / (name + ".usda")
            stage = create_stage(library)
            stage.SetDefaultPrim(UsdGeom.Scope.Define(stage, "/Materials").GetPrim())
            material = UsdShade.Material.Define(stage, f"/Materials/{name}")
            material.GetPrim().SetDisplayName(name)
            material.GetPrim().SetCustomDataByKey("gltfMaterialName", source_name)
            material.GetPrim().CreateAttribute("vehicle:materialId", VALUE_TYPES.String, custom=True).Set(name)
            if source.get("doubleSided", False):
                material.GetPrim().CreateAttribute("vehicle:doubleSided", VALUE_TYPES.Bool, custom=True).Set(True)
            self.materials[index] = (library, material.GetPath())
            shader = UsdShade.Shader.Define(stage, material.GetPath().AppendChild("PreviewSurface"))
            shader.CreateIdAttr("UsdPreviewSurface")
            material.CreateSurfaceOutput().ConnectToSource(shader.CreateOutput("surface", VALUE_TYPES.Token))
            pbr = source.get("pbrMetallicRoughness", {})
            base = tuple(pbr.get("baseColorFactor", (1., 1., 1., 1.)))
            metallic = pbr.get("metallicFactor", 1.)
            roughness = pbr.get("roughnessFactor", 1.)
            emission = tuple(source.get("emissiveFactor", (0., 0., 0.)))
            color = shader.CreateInput("diffuseColor", VALUE_TYPES.Color3f)
            opacity = shader.CreateInput("opacity", VALUE_TYPES.Float)
            metal = shader.CreateInput("metallic", VALUE_TYPES.Float)
            rough = shader.CreateInput("roughness", VALUE_TYPES.Float)
            emissive = shader.CreateInput("emissiveColor", VALUE_TYPES.Color3f)
            color.Set(Gf.Vec3f(*base[:3]))
            has_opacity = source.get("alphaMode", "OPAQUE") != "OPAQUE"
            opacity.Set(base[3] if has_opacity else 1.)
            metal.Set(metallic)
            rough.Set(roughness)
            emissive.Set(Gf.Vec3f(*emission))
            if source.get("alphaMode") == "MASK":
                shader.CreateInput("opacityThreshold", VALUE_TYPES.Float).Set(source.get("alphaCutoff", 0.5))
            if "baseColorTexture" in pbr:
                tex = self.connect_texture(shader, "BaseColor", pbr["baseColorTexture"], "sRGB", base)
                color.ConnectToSource(tex.CreateOutput("rgb", VALUE_TYPES.Float3))
                if has_opacity:
                    opacity.ConnectToSource(tex.CreateOutput("a", VALUE_TYPES.Float))
            if "metallicRoughnessTexture" in pbr:
                tex = self.connect_texture(
                    shader, "MetallicRoughness", pbr["metallicRoughnessTexture"], "raw", (1, roughness, metallic, 1)
                )
                metal.ConnectToSource(tex.CreateOutput("b", VALUE_TYPES.Float))
                rough.ConnectToSource(tex.CreateOutput("g", VALUE_TYPES.Float))
            if "emissiveTexture" in source:
                tex = self.connect_texture(shader, "Emission", source["emissiveTexture"], "sRGB", (*emission, 1))
                emissive.ConnectToSource(tex.CreateOutput("rgb", VALUE_TYPES.Float3))
            if "normalTexture" in source:
                strength = source["normalTexture"].get("scale", 1)
                tex = self.connect_texture(
                    shader, "Normal", source["normalTexture"], "raw",
                    (2 * strength, 2 * strength, 2, 1), (-strength, -strength, -1, 0),
                )
                shader.CreateInput("normal", VALUE_TYPES.Normal3f).ConnectToSource(tex.CreateOutput("rgb", VALUE_TYPES.Float3))
            if "occlusionTexture" in source:
                strength = source["occlusionTexture"].get("strength", 1)
                tex = self.connect_texture(
                    shader, "Occlusion", source["occlusionTexture"], "raw", (strength, 1, 1, 1),
                    (1 - strength, 0, 0, 0) if strength != 1 else None,
                )
                shader.CreateInput("occlusion", VALUE_TYPES.Float).ConnectToSource(tex.CreateOutput("r", VALUE_TYPES.Float))
            stage.GetRootLayer().Save()

    def mesh_layer(self, index, unused=False):
        if index in self.mesh_paths:
            return self.mesh_paths[index]
        source_name = self.data["meshes"][index].get("name")
        if unused:
            folder = self.destination / "Unused"
            name = unique_name(source_name or "Mesh", self.unused_names)
        else:
            folder = self.destination / "Parts"
            users = self.mesh_users[index]
            aliases = self.names.get("sharedMeshes", {})
            label = next((aliases[user] for user in users if user in aliases), source_name or users[0])
            name = unique_name(label + "_SharedMesh", self.part_names)
        path = folder / (name + ".usda")
        stage = create_stage(path)
        mesh = UsdGeom.Mesh.Define(stage, "/" + name)
        stage.SetDefaultPrim(mesh.GetPrim())
        self.write_mesh(index, mesh)
        if not unused:
            mesh.GetPrim().SetCustomDataByKey("gltfMeshUsers", Vt.StringArray(self.mesh_users[index]))
        if unused:
            self.bind_mesh(index, mesh.GetPrim(), mesh.GetPath(), path)
        stage.GetRootLayer().Save()
        self.mesh_paths[index] = path
        return path

    def write_mesh(self, index, mesh):
        stage = mesh.GetPrim().GetStage()
        source = self.data["meshes"][index]
        if "name" in source:
            mesh.GetPrim().SetCustomDataByKey("gltfMeshName", source["name"])
        prims = source["primitives"]
        positions, normals, indices = [], [], []
        texcoords = {name: [] for name in ("TEXCOORD_0", "TEXCOORD_1") if any(name in p["attributes"] for p in prims)}
        point_count, face_count = 0, 0
        for slot, primitive in enumerate(prims):
            if primitive.get("mode", 4) != 4 or primitive.get("targets"):
                raise ValueError(f"Unsupported mesh primitive at {mesh.GetPath()}")
            attributes = primitive["attributes"]
            points = self.accessor(attributes["POSITION"])
            positions.append(points)
            normals.append(self.accessor(attributes["NORMAL"]))
            for name, arrays in texcoords.items():
                if name in attributes:
                    values = self.accessor(attributes[name]).copy()
                    values[:, 1] = 1 - values[:, 1]
                else:
                    values = np.zeros((len(points), 2), dtype=np.float32)
                arrays.append(values)
            faces = self.accessor(primitive["indices"]).ravel().astype(np.int32) + point_count
            indices.append(faces)
            triangles = len(faces) // 3
            if len(prims) > 1:
                subset = UsdGeom.Subset.Define(stage, mesh.GetPath().AppendChild(f"Slot_{slot:03d}"))
                subset.CreateElementTypeAttr(UsdGeom.Tokens.face)
                subset.CreateFamilyNameAttr("materialBind")
                subset.CreateIndicesAttr(Vt.IntArray.FromNumpy(np.arange(face_count, face_count + triangles, dtype=np.int32)))
            face_count += triangles
            point_count += len(points)
        points = np.concatenate(positions)
        mesh.CreatePointsAttr(Vt.Vec3fArray.FromNumpy(points))
        mesh.CreateExtentAttr(Vt.Vec3fArray.FromNumpy(np.array([points.min(axis=0), points.max(axis=0)])))
        mesh.CreateNormalsAttr(Vt.Vec3fArray.FromNumpy(np.concatenate(normals)))
        mesh.SetNormalsInterpolation(UsdGeom.Tokens.vertex)
        mesh.CreateFaceVertexIndicesAttr(Vt.IntArray.FromNumpy(np.concatenate(indices)))
        mesh.CreateFaceVertexCountsAttr(Vt.IntArray.FromNumpy(np.full(face_count, 3, dtype=np.int32)))
        mesh.CreateSubdivisionSchemeAttr(UsdGeom.Tokens.none)
        mesh.CreateDoubleSidedAttr(any(self.data["materials"][p["material"]].get("doubleSided", False) for p in prims))
        if len(prims) > 1:
            UsdGeom.Subset.SetFamilyType(mesh, "materialBind", UsdGeom.Tokens.partition)
        for name, arrays in texcoords.items():
            uv = UsdGeom.PrimvarsAPI(mesh).CreatePrimvar(
                "st" if name == "TEXCOORD_0" else "st1", VALUE_TYPES.TexCoord2fArray, UsdGeom.Tokens.vertex
            )
            uv.Set(Vt.Vec2fArray.FromNumpy(np.concatenate(arrays)))
        self.mesh_counts[index] = face_count

    def bind_mesh(self, index, prim, owner_path, layer_path):
        stage = prim.GetStage()
        scope_path = owner_path.AppendChild("Materials")
        UsdGeom.Scope.Define(stage, scope_path)
        primitives = self.data["meshes"][index]["primitives"]
        for slot, primitive in enumerate(primitives):
            library, material_path = self.materials[primitive["material"]]
            alias_path = scope_path.AppendChild(material_path.name)
            if not stage.GetPrimAtPath(alias_path):
                alias = stage.OverridePrim(alias_path)
                alias.GetReferences().AddReference(relative_asset(library, layer_path), material_path)
            target = prim if len(primitives) == 1 else stage.OverridePrim(prim.GetPath().AppendChild(f"Slot_{slot:03d}"))
            UsdShade.MaterialBindingAPI.Apply(target)
            target.CreateRelationship("material:binding").SetTargets([alias_path])

    def part_name(self, index, parent_index, parent_path):
        source_name = self.nodes[index]["name"]
        overrides = self.names.get("parts", {})
        if source_name in overrides:
            return overrides[source_name]
        name = re.sub(r"^(?:(?:Src|X)_)+", "", source_name)
        owner = parent_path.name
        parent_name = self.nodes[parent_index]["name"]
        if name == parent_name + "_Mesh":
            return "Mesh"
        if name.startswith("Door_") and name.endswith("_Body") and owner.startswith("Door_"):
            return owner + "_InnerBody"
        if name == "VanityRecessCover":
            return owner + "_VanityCover"
        if name in {"LampEmitter", "LampHousing", "LampLens"}:
            return owner + "_" + name.removeprefix("Lamp")
        for prefix, suffix in (
            ("DoorSkin_", "Skin"), ("Glass_", "Glass"), ("DoorHandleOuterAssembly_", "OuterHandleAssembly"),
            ("DoorHandleInner_", "InnerHandle"), ("DoorHandleOuter_", "OuterHandle"),
            ("DoorHandlePocket_", "OuterHandlePocket"), ("DoorHandleLinkage_", "OuterHandleLinkage"),
        ):
            corner = name.removeprefix(prefix)
            if name.startswith(prefix) and corner in ("FL", "FR", "RL", "RR"):
                return f"Door_{corner}_{suffix}"
        return identifier(name)

    def part_path(self, canonical):
        name = canonical.name
        if name.casefold() in self.part_names:
            raise ValueError(f"Duplicate part file name at {canonical}; set a meaningful name in the vehicle mapping")
        self.part_names.add(name.casefold())
        return self.destination / "Parts" / (name + ".usda")

    def write_node(self, index, path, canonical, layer_path, stage, owner_path):
        source = self.nodes[index]
        if source.get("matrix"):
            raise ValueError(f"Expected TRS at {canonical}")
        mesh_index = source.get("mesh")
        node = UsdGeom.Xformable(stage.DefinePrim(path, "Mesh" if mesh_index is not None else "Xform"))
        prim = node.GetPrim()
        self.node_paths[index] = canonical
        if prim.GetName() != source["name"]:
            prim.CreateAttribute("vehicle:legacyName", VALUE_TYPES.String, custom=True).Set(source["name"])
        if source.get("extras"):
            prim.SetCustomDataByKey("gltfExtras", source["extras"])
        if mesh_index is not None:
            if len(self.mesh_users[mesh_index]) > 1:
                mesh_path = self.mesh_layer(mesh_index)
                prim.GetReferences().AddReference(relative_asset(mesh_path, layer_path))
            else:
                self.write_mesh(mesh_index, UsdGeom.Mesh(prim))
            self.bind_mesh(mesh_index, prim, owner_path, layer_path)
        node.AddTranslateOp(UsdGeom.XformOp.PrecisionFloat).Set(vector(source.get("translation", (0, 0, 0))))
        node.AddOrientOp().Set(quaternion(source.get("rotation", (0, 0, 0, 1))))
        node.AddScaleOp().Set(vector(source.get("scale", (1, 1, 1))))
        used_names = set()
        for child_index in source.get("children", []):
            child_name = self.part_name(child_index, index, canonical)
            if child_name in used_names:
                raise ValueError(f"USD sibling name collision at {canonical}/{child_name}")
            used_names.add(child_name)
            child_canonical = canonical.AppendChild(child_name)
            child = self.nodes[child_index]
            group = child_canonical.pathElementCount == 2
            anchor = "mesh" not in child and not child.get("children")
            handle_detail = owner_path.name.endswith("_OuterHandleAssembly")
            if group or anchor or handle_detail or child_name == "Mesh":
                self.write_node(child_index, path.AppendChild(child_name), child_canonical, layer_path, stage, owner_path)
            else:
                child_layer = self.part_path(child_canonical)
                child_stage = create_stage(child_layer)
                child_root = Sdf.Path("/" + child_name)
                self.write_node(child_index, child_root, child_canonical, child_layer, child_stage, child_root)
                child_stage.SetDefaultPrim(child_stage.GetPrimAtPath(child_root))
                child_stage.GetRootLayer().Save()
                stage.OverridePrim(path.AppendChild(child_name)).GetReferences().AddReference(
                    relative_asset(child_layer, layer_path)
                )

    def write_animations(self, vehicle_stage, vehicle_path):
        animations = UsdGeom.Scope.Define(vehicle_stage, "/Vehicle/Animations")
        for clip in self.data["animations"]:
            name = identifier(clip["name"])
            path = self.destination / "Animations" / (name + ".usda")
            stage = create_stage(path)
            clip_prim = UsdGeom.Scope.Define(stage, "/" + name).GetPrim()
            stage.SetDefaultPrim(clip_prim)
            stage.SetTimeCodesPerSecond(1)
            for index, channel in enumerate(clip["channels"]):
                sampler = clip["samplers"][channel["sampler"]]
                if sampler.get("interpolation", "LINEAR") != "LINEAR":
                    raise ValueError(f"Unsupported interpolation in {clip['name']}")
                times = self.accessor(sampler["input"]).ravel()
                values = self.accessor(sampler["output"])
                target = channel["target"]
                op, value_type, convert = {
                    "translation": ("translate", VALUE_TYPES.Float3, vector),
                    "rotation": ("orient", VALUE_TYPES.Quatf, quaternion),
                    "scale": ("scale", VALUE_TYPES.Float3, vector),
                }[target["path"]]
                target_path = self.node_paths[target["node"]]
                track_name = f"{target_path.name}_{op}_{index:02d}"
                track = UsdGeom.Scope.Define(stage, clip_prim.GetPath().AppendChild(track_name)).GetPrim()
                track.CreateAttribute("target", VALUE_TYPES.String, custom=True).Set(
                    target_path.MakeRelativePath(Sdf.Path("/Vehicle")).pathString
                )
                track.CreateAttribute("property", VALUE_TYPES.Token, custom=True).Set("xformOp:" + op)
                attr = track.CreateAttribute("values", value_type, custom=True)
                for time, value in zip(times, values, strict=True):
                    attr.Set(convert(value), float(time))
            stage.GetRootLayer().Save()
            vehicle_stage.OverridePrim(animations.GetPath().AppendChild(name)).GetReferences().AddReference(
                relative_asset(path, vehicle_path), clip_prim.GetPath()
            )

    def convert(self):
        self.write_textures()
        self.write_materials()
        vehicle_path = self.destination / "Vehicle.usda"
        stage = create_stage(vehicle_path)
        stage.SetTimeCodesPerSecond(1)
        stage.SetFramesPerSecond(30)
        root, = self.data["scenes"][self.data.get("scene", 0)]["nodes"]
        vehicle_prim = Sdf.Path("/Vehicle")
        self.write_node(root, vehicle_prim, vehicle_prim, vehicle_path, stage, vehicle_prim)
        stage.SetDefaultPrim(stage.GetPrimAtPath(vehicle_prim))
        self.write_animations(stage, vehicle_path)
        stage.GetRootLayer().Save()
        referenced_meshes = len(self.mesh_counts)
        self.unused_names = set()
        for index in range(len(self.data["meshes"])):
            if index not in self.mesh_counts:
                self.mesh_layer(index, unused=True)
        unused_dir = (self.destination / "Unused").resolve()
        if any(layer.realPath and Path(layer.realPath).is_relative_to(unused_dir) for layer in stage.GetUsedLayers()):
            raise ValueError("Vehicle.usda references an unused mesh")
        triangles = 0
        for index, path in self.node_paths.items():
            prim = stage.GetPrimAtPath(path)
            if not prim.IsDefined():
                raise ValueError(f"Missing composed node {path}")
            mesh_index = self.nodes[index].get("mesh")
            if mesh_index is None:
                continue
            mesh = UsdGeom.Mesh(prim)
            count = len(mesh.GetFaceVertexCountsAttr().Get())
            if count != self.mesh_counts[mesh_index]:
                raise ValueError(f"Composed triangle count differs at {path}")
            targets = [subset.GetPrim() for subset in UsdShade.MaterialBindingAPI(prim).GetMaterialBindSubsets()] or [prim]
            if any(not UsdShade.MaterialBindingAPI(target).ComputeBoundMaterial()[0] for target in targets):
                raise ValueError(f"Unbound material at {path}")
            triangles += count
        print(
            f"{len(self.node_paths)} nodes, {referenced_meshes} referenced meshes, "
            f"{len(self.mesh_counts) - referenced_meshes} unused meshes, {triangles:,} composed triangles"
        )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", nargs="?", type=Path, default=SOURCE)
    parser.add_argument("destination", nargs="?", type=Path)
    args = parser.parse_args()
    destination = args.destination or args.source.parent / "usd"
    if destination.exists() and any(destination.iterdir()):
        parser.error(f"Output directory must be empty: {destination}")
    Vehicle(args.source, destination).convert()


if __name__ == "__main__":
    main()
