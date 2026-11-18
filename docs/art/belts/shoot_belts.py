# Pictures of the high detail belts from the game's camera (18 Nov): a run from a junction, a turn, a straight run into an
# open door of the main base (level 1); one at the game's opening distance (14) and one closer (7).
#   /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/belts/shoot_belts.py
import math
import os
import subprocess
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/build_towers.py", "belts/build_belts.py", "main-base/build_main_base.py"):
    exec(open(W + f).read(), globals())
exec(open(W + "ballista/stage.py").read(), globals())
try:
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
except TypeError:
    bpy.context.scene.render.engine = "BLENDER_EEVEE_NEXT"
bpy.context.scene.view_settings.view_transform = "Standard"
PICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-belts/"
os.makedirs(PICS, exist_ok=True)
scratch = tempfile.mkdtemp(prefix="belts_")
materials(scratch)
MAT = bpy.data.materials["oak"]
count = [0]


def put(builder, x, z, yaw, hide=()):
    """Builds a fresh copy of a belt piece and stands it on the tile whose middle is (x, z), turned yaw degrees."""
    count[0] += 1
    shapes = builder()
    for s in shapes:
        s.name = "p%d_%s" % (count[0], s.name)
    obs = assemble(shapes, MAT, {}, {})
    for o in obs:
        o.location = Vector(game_to_blender((x, 0.0, z)))
        o.rotation_euler = (0.0, 0.0, -math.radians(yaw))
        if any(o.name.endswith(h) for h in hide):
            o.hide_render = True
    return obs


def game_camera(target, dist):
    cam = bpy.context.scene.camera
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    p = math.radians(68.0 - 34.0 * (110.0 - dist) / 102.0)   # CameraRig.Place
    d = Vector((0.0, math.cos(p), math.sin(p)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def scene():
    obs, piv, ch = build_main_base(1)
    moves = {}
    for side, _ in SIDES:
        for k in DOOR_BAYS:
            tag = "%s%d" % (side, k)
            moves["hearthfire_wall_" + tag] = [("hide",)]
            if tag == "s0":
                moves["hearthfire_door_" + tag] = [("move", (0.0, DOOR_OPEN, 0.0))]
    pose(piv, ch, moves)
    # into the south door s0 (x 2.5): a run north, a turn from the west, a run east from a junction
    for z in (-3.5, -4.5, -5.5):
        put(lambda: build_straight("belt_straight"), 2.5, z, 0.0)
    put(lambda: build_turn("belt_turn_from_left", "left"), 2.5, -6.5, 0.0)
    for x in (0.5, 1.5):
        put(lambda: build_straight("belt_straight"), x, -6.5, 90.0)
    keep = ("_arm_w", "_arm_w_in", "_arrow_w_in", "_arm_e", "_arm_e_out", "_arrow_e_out", "_arm_s", "_arm_s_out", "_arrow_s_out")
    junction = put(lambda: build_junction("belt_junction"), -0.5, -6.5, 0.0)
    for o in junction:
        if ("_arm_" in o.name or "_arrow_" in o.name) and not any(o.name.endswith(k) for k in keep):
            o.hide_render = True
    for x in (-2.5, -1.5):
        put(lambda: build_straight("belt_straight"), x, -6.5, 90.0)
    put(lambda: build_end("belt_end"), -2.5, -6.5, 270.0)          # the roller where the run starts
    put(lambda: build_straight("belt_straight"), -0.5, -7.5, 180.0)
    put(lambda: build_bridge("belt_bridge"), -0.5, -8.5, 180.0)
    put(lambda: build_straight("belt_straight"), -0.5, -9.5, 180.0)
    put(lambda: build_end("belt_end"), -0.5, -9.5, 180.0)
    for x in (-1.5, -0.5, 0.5):                                      # a belt crossing under the bridge
        put(lambda: build_straight("belt_straight"), x, -8.5, 90.0)


scene()
sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
game_camera(game_to_blender((0.3, 0.0, -6.0)), 14.0)
shoot(PICS + "belts_game.png")
game_camera(game_to_blender((0.8, 0.0, -6.3)), 7.0)
shoot(PICS + "belts_close.png")
