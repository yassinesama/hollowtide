"""Fewer points in a .glb model, with Blender (1 Dec, his ask: "reduce the size as much as possible ... we can simplify in blender").

Two steps, each said:
1. flat: faces that lie in one plane and share a colour square and a normal are merged (Blender's planar dissolve, 1 degree, kept
   apart at every colour, material, seam and sharp edge). A low poly model looks the same; only the hidden inner lines go.
2. ratio R (only with --ratio R, for example 0.6): then Blender's collapse keeps R of the triangles. This one can change round
   edges, so its pictures are checked before it is kept.
Every mesh is written back to the same file name, with the same node names, so the game finds every part it asks for by name.

  blender -b --python game/tools/glb_simplify.py -- <out folder> [--ratio R] <model.glb> ...
"""
import os
import sys

import bpy


def say(line):
    print("glb simplify: " + line, flush=True)


def points():
    return sum(len(o.data.vertices) for o in bpy.data.objects if o.type == "MESH")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    out_dir = argv.pop(0)
    ratio = None
    if "--ratio" in argv:
        k = argv.index("--ratio")
        ratio = float(argv[k + 1])
        del argv[k:k + 2]
    os.makedirs(out_dir, exist_ok=True)
    for path in argv:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)
        before = points()
        for o in [o for o in bpy.data.objects if o.type == "MESH"]:
            if o.data.users > 1:
                continue   # shared shape: leave it as it is
            m = o.modifiers.new("flat", "DECIMATE")
            m.decimate_type = "DISSOLVE"
            m.angle_limit = 0.0175
            m.delimit = {"NORMAL", "MATERIAL", "SEAM", "SHARP", "UV"}
            if ratio:
                c = o.modifiers.new("fewer", "DECIMATE")
                c.decimate_type = "COLLAPSE"
                c.ratio = ratio
            bpy.context.view_layer.objects.active = o
            for mod in list(o.modifiers):
                if mod.type == "DECIMATE":
                    bpy.ops.object.modifier_apply(modifier=mod.name)
        after = points()
        out = os.path.join(out_dir, os.path.basename(path))
        bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_yup=True, export_apply=False, export_extras=True)
        say(f"{os.path.basename(path)}: {before} points in Blender, {after} after ({after * 100 // max(1, before)} percent)")


main()
