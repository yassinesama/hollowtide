# Run in Blender after build_bone_turrets.py: renders each bone turret beside our own tower (the ref_*
# collections) from the game camera's pitch, 50 degrees down, into docs/playtest/2026-11-16-bone-turrets/.
import bpy, math, os
from mathutils import Vector

sc = bpy.context.scene
out = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-16-bone-turrets/"
os.makedirs(out, exist_ok=True)
cam = bpy.data.objects.get("shot_cam")
if not cam:
    cam = bpy.data.objects.new("shot_cam", bpy.data.cameras.new("shot_cam")); sc.collection.objects.link(cam)
sc.camera = cam
sc.render.resolution_x, sc.render.resolution_y = 1000, 700
refs = {"bone_arrow_tower": "arrow_tower", "bone_catapult": "catapult", "bone_flame_tower": "flame_tower"}
gap = {"bone_arrow_tower": 2.3, "bone_catapult": 3.2, "bone_flame_tower": 2.4}
allobj = [o for o in bpy.data.objects if o.type in ('MESH', 'EMPTY')]
for b, r in refs.items():
    for o in allobj: o.hide_render = True
    refcol = bpy.data.collections["ref_" + r]
    for o in refcol.objects: o.hide_render = False
    rx = [o for o in refcol.objects if o.parent is None][0].location.x
    for o in bpy.data.collections["bone_turrets"].objects:
        if o.name.startswith(b):
            o.hide_render = False
            if o.parent is None: o.location.x, o.location.y = rx + gap[b], 0
    mid = Vector((rx + gap[b] / 2, 0, 1.1))
    pitch = math.radians(50); dist = 8.5 if b != "bone_catapult" else 10.5
    d = Vector((0.25, -math.cos(pitch), math.sin(pitch))).normalized()
    cam.location = mid + d * dist
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = out + b + "_beside_" + r + ".png"
    bpy.ops.render.render(write_still=True)
    print("wrote", sc.render.filepath)
for o in allobj: o.hide_render = False
