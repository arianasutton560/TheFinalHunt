"""Generate material-free, lower-detail GLB copies without modifying sources.

Run with Blender 5.x:
  blender --background --python Tools/generate_hut_lod.py -- \
    --input Assets/ImportedModels/sm_human_skeleton.fbx \
    --output Assets/ImportedModels/PerformanceLODs/skeleton_LOD0.glb \
    --no-decimate --merge-meshes
  blender --background --python Tools/generate_hut_lod.py -- \
    --input Assets/ImportedModels/sm_human_skeleton.fbx \
    --output Assets/ImportedModels/PerformanceLODs/skeleton_LOD1.glb \
    --ratio 0.10 --merge-meshes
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
    parser.add_argument("--ratio", type=float)
    parser.add_argument("--merge-meshes", action="store_true")
    parser.add_argument("--no-decimate", action="store_true")
    return parser.parse_args(argv)


def main():
    args = arguments()
    source = Path(args.input).resolve()
    output = Path(args.output).resolve()
    if not source.is_file():
        raise FileNotFoundError(source)
    if args.no_decimate == (args.ratio is not None):
        raise ValueError("Specify either --no-decimate or --ratio")
    if args.ratio is not None and not 0.01 <= args.ratio < 1.0:
        raise ValueError("LOD ratio must be between 0.01 and 1.0")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    if source.suffix.lower() == ".glb":
        bpy.ops.import_scene.gltf(filepath=str(source))
    elif source.suffix.lower() == ".fbx":
        bpy.ops.import_scene.fbx(filepath=str(source))
    else:
        raise ValueError(f"Unsupported source format: {source.suffix}")

    mesh_objects = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    if not mesh_objects:
        raise RuntimeError("The source GLB imported without any mesh objects")

    before = sum(triangle_count(obj.data) for obj in mesh_objects)

    if args.merge_meshes and len(mesh_objects) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for obj in mesh_objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = mesh_objects[0]
        bpy.ops.object.join()
        mesh_objects = [bpy.context.view_layer.objects.active]
        # Join keeps the active object's transform. Bake it so the exported
        # merged LOD retains the source model's original root-space placement.
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    if not args.no_decimate:
        for obj in mesh_objects:
            bpy.ops.object.select_all(action="DESELECT")
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            modifier = obj.modifiers.new(name="Generated LOD", type="DECIMATE")
            modifier.decimate_type = "COLLAPSE"
            modifier.ratio = args.ratio
            modifier.use_collapse_triangulate = False
            bpy.ops.object.modifier_apply(modifier=modifier.name)

    after = sum(triangle_count(obj.data) for obj in mesh_objects)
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


def triangle_count(mesh):
    mesh.calc_loop_triangles()
    return len(mesh.loop_triangles)


if __name__ == "__main__":
    main()
