"""Create simplified GLB LODs from Unity's scene-matched skeleton Mesh assets.

Run with Blender 5.x:
  blender --background --python Tools/decimate_scene_skeleton_assets.py -- \
    --input Assets/ImportedModels/PerformanceLODs/SceneCustomSkeletons \
    --output Assets/ImportedModels/PerformanceLODs/SceneCustomSkeletonsLOD
"""

import argparse
import re
import struct
import sys
from pathlib import Path

import bpy


RATIOS = (("LOD0", 0.60), ("LOD1", 0.22), ("LOD2", 0.08))


def get_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", required=True)
    parser.add_argument("--output", required=True)
    return parser.parse_args(argv)


def parse_asset(path):
    text = path.read_text(encoding="utf-8", errors="strict")
    vertex_count = int(re.search(r"m_VertexCount: (\d+)", text).group(1))
    data_size = int(re.search(r"m_DataSize: (\d+)", text).group(1))
    stride = data_size // vertex_count
    vertex_hex = re.search(r"_typelessdata: ([0-9a-f]+)", text).group(1)
    vertex_data = bytes.fromhex(vertex_hex)
    index_hex = re.search(r"m_IndexBuffer: ([0-9a-f]+)", text).group(1)
    index_data = bytes.fromhex(index_hex)
    index_format = int(re.search(r"m_IndexFormat: (\d+)", text).group(1))
    index_size = 4 if index_format == 1 else 2
    vertices = [struct.unpack_from("<3f", vertex_data, i * stride) for i in range(vertex_count)]
    uvs = [struct.unpack_from("<2f", vertex_data, i * stride + 40) for i in range(vertex_count)]

    submesh_text = text.split("  m_SubMeshes:", 1)[1].split("  m_Shapes:", 1)[0]
    submeshes = []
    for block in re.split(r"(?=\n  - serializedVersion:)", submesh_text):
        count = re.search(r"indexCount: (\d+)", block)
        if not count:
            continue
        first_byte = int(re.search(r"firstByte: (\d+)", block).group(1))
        base_vertex = int(re.search(r"baseVertex: (-?\d+)", block).group(1))
        topology = int(re.search(r"topology: (\d+)", block).group(1))
        if topology != 0:
            raise ValueError(f"Unsupported non-triangle topology in {path.name}")
        submeshes.append((first_byte // index_size, int(count.group(1)), base_vertex))

    faces = []
    for start, count, base_vertex in submeshes:
        indices = struct.unpack_from(f"<{count}{'I' if index_size == 4 else 'H'}", index_data, start * index_size)
        for i in range(0, count - 2, 3):
            # Unity's front-face winding is clockwise; Blender's is counter-clockwise.
            faces.append((indices[i] + base_vertex, indices[i + 2] + base_vertex, indices[i + 1] + base_vertex))

    if not faces:
        raise ValueError(f"No triangles were decoded from {path.name}")
    return vertices, uvs, faces


def export_lod(input_path, output_path, vertices, uvs, faces, ratio):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = bpy.data.meshes.new(input_path.stem)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    uv_layer = mesh.uv_layers.new(name="UVMap")
    for polygon in mesh.polygons:
        for loop_index in polygon.loop_indices:
            uv_layer.data[loop_index].uv = uvs[mesh.loops[loop_index].vertex_index]
            polygon.use_smooth = True

    obj = bpy.data.objects.new(input_path.stem, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    before = len(mesh.polygons)
    modifier = obj.modifiers.new(name="Generated mesh LOD", type="DECIMATE")
    modifier.decimate_type = "COLLAPSE"
    modifier.ratio = ratio
    modifier.use_collapse_triangulate = False
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    after = len(obj.data.polygons)

    output_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=str(output_path),
        export_format="GLB",
        use_selection=True,
        export_materials="NONE",
        export_texcoords=True,
        export_normals=True,
        export_animations=False,
        export_cameras=False,
        export_lights=False,
    )
    print(f"{input_path.name} -> {output_path.name}: {before:,} -> {after:,} triangles ({after / before:.1%})")


def main():
    args = get_args()
    source_dir = Path(args.input).resolve()
    output_dir = Path(args.output).resolve()
    assets = sorted(source_dir.glob("*.asset"))
    if not assets:
        raise FileNotFoundError(f"No Unity Mesh assets found in {source_dir}")

    for asset in assets:
        vertices, uvs, faces = parse_asset(asset)
        for suffix, ratio in RATIOS:
            export_lod(asset, output_dir / f"{asset.stem}_{suffix}.glb", vertices, uvs, faces, ratio)


if __name__ == "__main__":
    main()
