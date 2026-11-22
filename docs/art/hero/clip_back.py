# How far back each part of the hero reaches behind his chest, frame by frame, in one clip. The game straps the log stack to
# his chest bone and keeps it clear of the furthest-back part of his body, so a part that throws back fast makes the stack
# jump. Prints, per frame, the furthest-back point of the whole body and of each named bone's skin, in the chest's frame,
# and how much it moved since the frame before (cm).
# Run: blender -b -P docs/art/hero/clip_back.py -- <blend> <clip> [bone ...]
import sys

import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
blend, clip, bones = args[0], args[1], args[2:]
bpy.ops.wm.open_mainfile(filepath=blend)
rig = bpy.data.objects["Rig"]
body = bpy.data.objects["Hero_Body"]
act = bpy.data.actions[clip]
rig.animation_data.action = act
scene = bpy.context.scene
start, end = (int(f) for f in act.frame_range)

# Which vertices belong mostly to which bone (the bone with the biggest weight).
owner = {}
for v in body.data.vertices:
    if v.groups:
        g = max(v.groups, key=lambda g: g.weight)
        owner[v.index] = body.vertex_groups[g.group].name

def back_of(frame):
    scene.frame_set(frame)
    chest = rig.pose.bones["chest"]
    to_chest = (rig.matrix_world @ chest.matrix).inverted()
    rest_back = (rig.matrix_world @ rig.data.bones["chest"].matrix_local).inverted().to_3x3() @ Vector((0, 1, 0))
    rest_back.normalize()
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg)
    mesh = ev.to_mesh()
    best = {"all": -9.0}
    for b in bones:
        best[b] = -9.0
    mw = ev.matrix_world
    for v in mesh.vertices:
        p = to_chest @ (mw @ v.co)
        d = p.dot(rest_back)
        best["all"] = max(best["all"], d)
        o = owner.get(v.index)
        if o in best:
            best[o] = max(best[o], d)
    ev.to_mesh_clear()
    return best

prev = None
cols = ["all"] + bones
print("clip", clip, "frames", start, end)
print("frame  t    " + "  ".join(f"{c:>18s}" for c in cols))
for f in range(start, end + 1):
    b = back_of(f)
    cells = []
    for c in cols:
        step = "" if prev is None else f"{(b[c] - prev[c]) * 100:+5.1f}"
        cells.append(f"{b[c] * 100:6.1f} {step:>6s} cm")
    print(f"{f:5d} {(f - start) / max(1, end - start):.2f}  " + "  ".join(f"{s:>18s}" for s in cells))
    prev = b
