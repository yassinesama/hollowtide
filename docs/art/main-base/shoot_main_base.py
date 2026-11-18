# Pictures of the main base, second round (18 Nov): the three levels side by side from the game's own camera (CameraRig:
# 40 degree field, distance 28, pitch 40.7 at that distance, so the tallest level fits), two south doors open with belts joined at each level; then the
# door closed, half way and open, closer but at the same angle.
# Run in Blender (headless: shoot_headless.py loads everything and calls these).
import math
import os
import subprocess

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
MPICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-main-base/"
GAME_DIST = 22.0
GAME_PITCH = 68.0 - 34.0 * (110.0 - GAME_DIST) / (110.0 - 8.0)   # CameraRig.Place
# doors per level: bays shown as doors and how open each is (0 shut, 1 open); every other bay plain wall
DOORS = {1: {"s1": 1.0, "s4": 1.0, "s2": 0.0, "e1": 0.0, "e4": 1.0, "w2": 0.0},
         2: {"s1": 1.0, "s4": 1.0, "s3": 0.0, "e2": 0.0, "w1": 1.0, "w4": 0.0},
         3: {"s1": 1.0, "s4": 1.0, "s2": 0.0, "s3": 0.0, "e1": 0.0, "e4": 1.0, "w1": 1.0, "w4": 0.0}}


def clear():
    for o in list(bpy.data.objects):
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            bpy.data.objects.remove(o)


def game_camera(target, dist=GAME_DIST, pitch=GAME_PITCH):
    cam = bpy.context.scene.camera
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle_y = math.radians(40.0)
    p = math.radians(pitch)
    d = Vector((0.0, math.cos(p), math.sin(p)))      # from the south, as the game's yaw 0
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def outside_belt(tag, at=(0.0, 0.0), length=3):
    """A player's belt running straight up to the bay from outside, items going in."""
    side, k = tag[0], int(tag[1])
    deg = dict(SIDES)[side]
    for j in range(length):
        frame, tread = oak.build_straight("shot_belt_%s_%d_%d" % (tag, j, int(at[0] * 10)))
        for s in (frame, tread):
            s.v = [roty(p, 180.0) for p in s.v]
            s.v = [(p[0] + bay_u(k), p[1], p[2] + HALF_FOOT + 0.5 + j) for p in s.v]
            turn_shape(s, deg)
            s.v = [(p[0] + at[0], p[1], p[2] + at[1]) for p in s.v]
        assemble([frame, tread], bpy.data.materials["oak"], {}, {})


def door_moves(doors):
    moves = {}
    for side, _ in SIDES:
        for k in range(N_BAYS):
            tag = "%s%d" % (side, k)
            if tag in doors:
                moves["hearthfire_wall_" + tag] = [("hide",)]
                if doors[tag] > 0.0:
                    moves["hearthfire_door_" + tag] = [("move", (0.0, DOOR_OPEN * doors[tag], 0.0))]
            else:
                moves["hearthfire_bay_" + tag] = [("hide",)]
                moves["hearthfire_bay_" + tag + "_tread"] = [("hide",)]
                moves["hearthfire_door_" + tag] = [("hide",)]
    return moves


def place_base(level, doors, x):
    """Builds one level, poses its doors, moves the whole thing x along (game x) and renames it so the next can be built."""
    obs, piv, ch = build_main_base(level)
    pose(piv, ch, door_moves(doors))
    for o in obs:
        if o.parent is None:
            o.location.x -= x                        # game x is Blender -x
        if o.data is not None:
            o.data.name = "L%d_%s" % (level, o.data.name)   # the next build clears meshes of its own names
        o.name = "L%d_%s" % (level, o.name)
    for tag, v in doors.items():
        if v >= 1.0 and tag[0] in "se":
            outside_belt(tag, (x, 0.0))
    return obs


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


def shoot_levels():
    os.makedirs(MPICS, exist_ok=True)
    clear()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    for level, x in ((1, -8.5), (2, 0.0), (3, 8.5)):
        place_base(level, DOORS[level], x)
    game_camera((0.0, 0.0, 4.5), dist=28.0, pitch=68.0 - 34.0 * (110.0 - 28.0) / 102.0)
    p = MPICS + "main_base_levels.png"
    shoot(p)
    subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "24", "level 1@440", "level 2@960", "level 3@1480"])
    return p


def shoot_doors(level=3):
    clear()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1500, 900
    doors = {"s3": 0.0, "s2": 0.5, "s1": 1.0}       # south side seen from the front: closed, half way, open (k runs east to west)
    obs, piv, ch = build_main_base(level)
    pose(piv, ch, door_moves(doors))
    outside_belt("s1")
    game_camera(game_to_blender((0.5, 1.0, -3.2)), dist=8.0, pitch=GAME_PITCH)
    p = MPICS + "main_base_doors.png"
    shoot(p)
    from bpy_extras.object_utils import world_to_camera_view
    xs = [int(world_to_camera_view(sc, sc.camera, Vector(game_to_blender((bay_u(k) * -1.0, 0.0, -FACE)))).x * sc.render.resolution_x) for k in (3, 2, 1)]
    subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "20", "closed@%d" % xs[0], "half way@%d" % xs[1], "open@%d" % xs[2]])
    return p
