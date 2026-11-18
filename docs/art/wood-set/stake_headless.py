# The stake trap, round 2 (18 Nov: a clear front), in Blender's background mode:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/wood-set/stake_headless.py
# Writes one picture from the game camera: four single traps facing north, east, south and west (the front is +z, where the
# enemy comes from), then the usual state pictures. STAKE_EXPORT=1 also writes Art/Feel/wood-set/stake_trap.glb.
import math
import os
import subprocess
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("build_wood_set.py", "soft_glow.py", "build_stake_trap.py"):
    exec(open(W + "wood-set/" + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="stake_"))
oak.material("oak", palette)
build_stake_trap(export=bool(os.environ.get("STAKE_EXPORT")))
exec(open(W + "ballista/stage.py").read(), globals())
sc = bpy.context.scene
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.view_settings.view_transform = "Standard"
exec(open(W + "wood-set/shoot_stake_trap.py").read(), globals())
PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-stake-front/"
os.makedirs(PICS, exist_ok=True)

# four turns: copies of the fresh trap, each turned so its front (+z) faces north, east, south, west
pose(S_PIVOTS, S_CHILDREN, STATES["fresh"])
root = bpy.data.objects[T + "_root"]
bpy.context.view_layer.update()
meshes = [o for o in bpy.data.objects if o.name.startswith(T) and o.type == "MESH" and not o.hide_render]
for o in meshes:
    o.hide_render = True
for k, (label, deg) in enumerate((("north", 0.0), ("east", 270.0), ("south", 180.0), ("west", 90.0))):
    x = -3.3 + k * 2.2
    for o in meshes:
        c = bpy.data.objects.new("shot_%s_%s" % (label, o.name), o.data)
        SHOTS.objects.link(c)
        c.matrix_world = o.matrix_world.copy()
        c.rotation_euler.z += math.radians(deg)       # game y up is Blender z; a turn about it
        c.location = Vector(game_to_blender((x, 0.0, 0.0)))
sc.render.resolution_x, sc.render.resolution_y = 1600, 700
cam = sc.camera
cam.data.sensor_fit = "VERTICAL"
cam.data.angle_y = math.radians(40.0)
dist = 9.0
p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)
d = Vector((0.0, math.cos(p), math.sin(p)))
target = Vector(game_to_blender((0.0, 0.2, 0.0)))
cam.location = target + d * dist
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
out = PICS + "stake_turns.png"
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
from bpy_extras.object_utils import world_to_camera_view
xs = [int(world_to_camera_view(sc, cam, Vector(game_to_blender((-3.3 + k * 2.2, 0.0, 0.0)))).x * sc.render.resolution_x) for k in range(4)]
subprocess.run(["python3", W + "wood-set/label_picture.py", out, out, "22"] + ["front %s@%d" % (n, x) for n, x in zip(("north", "east", "south", "west"), xs)])
print("wrote", out)
clear_shots()
for o in meshes:
    o.hide_render = False
shoot_states()
