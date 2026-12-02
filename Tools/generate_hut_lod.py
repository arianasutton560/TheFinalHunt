"""Generate lower-detail GLB copies of the hut without modifying the source.

Run with Blender 5.x:
  blender --background --python Tools/generate_hut_lod.py -- \
    --input Assets/ImportedModels/Huts/hut.glb \
    --output Assets/ImportedModels/Huts/hut_LOD1.glb --ratio 0.20
"""

import argparse
import sys
from pathlib import Path

import bpy


def arguments():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", required=True)
    parser.add_argument("--output", required=True)
    parser.add_argument("--ratio", required=True, type=float)
    return parser.parse_args(argv)


def main():
    args = arguments()
    source = Path(args.input).resolve()
    output = Path(args.output).resolve()
    if not source.is_file():
        raise FileNotFoundError(source)
    if not 0.01 <= args.ratio < 1.0:
        raise ValueError("LOD ratio must be between 0.01 and 1.0")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(source))

    mesh_objects = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    if not mesh_objects:
        raise RuntimeError("The source GLB imported without any mesh objects")

    before = sum(len(obj.data.polygons) for obj in mesh_objects)
    for obj in mesh_objects:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        modifier = obj.modifiers.new(name="Generated LOD", type="DECIMATE")
        modifier.decimate_type = "COLLAPSE"
        modifier.ratio = args.ratio
        modifier.use_collapse_triangulate = False
        bpy.ops.object.modifier_apply(modifier=modifier.name)

    after = sum(len(obj.data.polygons) for obj in mesh_objects)
    output.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(
        filepath=str(output),
        export_format="GLB",
        use_selection=True,
        # The scene LODs reuse the source hut materials in Unity. Leaving the
        # source image out avoids embedding another full-size copy per LOD.
        export_materials="NONE",
        export_image_format="AUTO",
        export_texcoords=True,
        export_normals=True,
        export_animations=False,
        export_cameras=False,
        export_lights=False,
    )
    print(f"LOD generated: {source.name} -> {output.name}")
    print(f"Triangles: {before:,} -> {after:,} ({after / before:.1%})")


if __name__ == "__main__":
    main()
