# Prints, for each FBX given, every object's scale and world box, the whole file's box, and the file's unit scale,
# so a model drawn the wrong size in the game (WorldKit.Model sizes by the box around every renderer) can be traced.
# Run: blender -b -P docs/art/hero/check_bounds.py -- <a.fbx> [<b.fbx> ...]
import sys

import bpy
from mathutils import Vector


def report(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    print("==", path, "unit scale", bpy.context.scene.unit_settings.scale_length)
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for o in bpy.data.objects:
        line = f"  {o.type:9} {o.name:24} scale {tuple(round(s, 4) for s in o.matrix_world.to_scale())}"
        if o.type == "MESH":
            pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
            a = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
            b = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
            lo = Vector(map(min, lo, a))
            hi = Vector(map(max, hi, b))
            line += f" box {tuple(round(v, 3) for v in a)} to {tuple(round(v, 3) for v in b)}"
        print(line)
    print("  all meshes:", tuple(round(v, 3) for v in lo), "to", tuple(round(v, 3) for v in hi), "size", tuple(round(v, 3) for v in hi - lo))


for p in sys.argv[sys.argv.index("--") + 1:]:
    report(p)
