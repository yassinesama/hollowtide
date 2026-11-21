# Prints what a KayKit character file holds: its objects, its bones (with rest positions) and its clips.
# Run: blender -b -P docs/art/hero/inspect_rig.py -- <path to fbx>
import sys
import bpy

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)

print("== objects")
for o in bpy.data.objects:
    dims = tuple(round(d, 3) for d in o.dimensions)
    print(f"{o.name:30s} {o.type:9s} parent={o.parent.name if o.parent else '-':20s} bone={o.parent_bone or '-':18s} dims={dims} verts={len(o.data.vertices) if o.type == 'MESH' else '-'} groups={[g.name for g in o.vertex_groups][:6] if o.type == 'MESH' else ''}")

arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
print("== bones of", arm.name, "scale", tuple(arm.scale), "rot", tuple(round(r, 3) for r in arm.rotation_euler))
mw = arm.matrix_world
for b in arm.data.bones:
    h = mw @ b.head_local
    t = mw @ b.tail_local
    print(f"{b.name:22s} parent={b.parent.name if b.parent else '-':18s} head=({h.x:.3f},{h.y:.3f},{h.z:.3f}) tail=({t.x:.3f},{t.y:.3f},{t.z:.3f})")

print("== actions", len(bpy.data.actions))
for a in bpy.data.actions:
    print(f"{a.name:40s} frames={tuple(int(f) for f in a.frame_range)}")
