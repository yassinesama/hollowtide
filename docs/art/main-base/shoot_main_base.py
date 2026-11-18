# Pictures of the main base, fourth round (18 Nov): the three levels side by side from the game's own camera (CameraRig:
# 40 degree field, pitch from the distance), two south doors open with belts joined at each level, and behind each (north)
# an arrow tower and a short belt one and two tiles back, to check they stay in sight; the same by night; then the door
# closed, half way and open, closer but at the same angle.
# Run in Blender (headless: shoot_headless.py loads everything and calls these).
import math
import os
import subprocess

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
MPICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-main-base-r4/"
GAME_DIST = 22.0
GAME_PITCH = 68.0 - 34.0 * (110.0 - GAME_DIST) / (110.0 - 8.0)   # CameraRig.Place
# doors per level: bays shown as doors and how open each is (0 shut, 1 open); every other bay plain wall
# (door bays are tiles 0, 2, 4 of each side; a door bay missing here shows its shut door)
DOORS = {1: {"s0": 1.0, "s4": 1.0, "e2": 1.0},
         2: {"s0": 1.0, "s4": 1.0, "e0": 1.0},
         3: {"s0": 1.0, "s4": 1.0, "e2": 1.0, "w2": 1.0}}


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
        frame, tread = (build_straight if "deck_tread" in globals() else oak.build_straight)("shot_belt_%s_%d_%d" % (tag, j, int(at[0] * 10)))
        for s in (frame, tread):
            s.v = [roty(p, 180.0) for p in s.v]
            s.v = [(p[0] + bay_u(k), p[1], p[2] + HALF_FOOT + 0.5 + j) for p in s.v]
            turn_shape(s, deg)
            s.v = [(p[0] + at[0], p[1], p[2] + at[1]) for p in s.v]
        assemble([frame, tread], bpy.data.materials["oak"], {}, {})


def door_moves(doors):
    moves = {}
    for side, _ in SIDES:
        for k in DOOR_BAYS:
            tag = "%s%d" % (side, k)
            moves["hearthfire_wall_" + tag] = [("hide",)]
            if doors.get(tag, 0.0) > 0.0:
                moves["hearthfire_door_" + tag] = [("move", (0.0, DOOR_OPEN * doors[tag], 0.0))]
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


def place_behind(x, n):
    """An arrow tower and a short belt in the first and second tile rows north of a base standing at game x (rows z 3.5, 4.5)."""
    for row, (tx, bx) in ((3.5, (1.5, -1.5)), (4.5, (-1.5, 1.5))):
        obs, piv, ch = build_level(A, 1)
        pose(piv, ch, AIMS[A])
        for o in obs:
            if o.parent is None:
                o.location.x -= x + tx
                o.location.y -= row
            if o.data is not None:
                o.data.name = "B%d_%d_%s" % (n, int(row), o.data.name)
            o.name = "B%d_%d_%s" % (n, int(row), o.name)
        for j in range(3):
            frame, tread = (build_straight if "deck_tread" in globals() else oak.build_straight)("behind_%d_%d_%d" % (n, int(row), j))
            for sh in (frame, tread):
                turn_shape(sh, 90.0)
                sh.v = [(q[0] + x + bx - 1.0 + j, q[1], q[2] + row) for q in sh.v]
            assemble([frame, tread], bpy.data.materials["oak"], {}, {})


def night(on):
    """Dusk light: a low blue moon instead of the sun, a dark sky, warm lights in the fires; the glow faces carry the rest."""
    sc = bpy.context.scene
    bg = next(nd for nd in sc.world.node_tree.nodes if nd.type == "BACKGROUND")
    sun = bpy.data.objects["sun"]
    if on:
        bg.inputs[0].default_value = (0.05, 0.07, 0.14, 1)
        bg.inputs[1].default_value = 0.5
        sun.data.energy, sun.data.color = 0.35, (0.55, 0.65, 1.0)
        next(nd for nd in bpy.data.materials["glow"].node_tree.nodes if nd.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value = 6.0
        for o in list(bpy.data.objects):
            if o.type == "EMPTY" and o.name.endswith("hearthfire_fire"):
                l = bpy.data.lights.new("firelight", "POINT")
                l.energy, l.color, l.shadow_soft_size = 900.0, (1.0, 0.6, 0.25), 0.4
                lo = bpy.data.objects.new("firelight", l)
                bpy.context.scene.collection.objects.link(lo)
                lo.location = o.matrix_world.translation
    else:
        bg.inputs[0].default_value = (0.55, 0.62, 0.72, 1)
        bg.inputs[1].default_value = 0.9
        sun.data.energy, sun.data.color = 3.2, (1.0, 1.0, 1.0)


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


def shoot_levels(dark=False):
    os.makedirs(MPICS, exist_ok=True)
    clear()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    for n, (level, x) in enumerate(((1, -8.5), (2, 0.0), (3, 8.5))):
        place_base(level, DOORS[level], x)
        if "build_level" in globals():
            place_behind(x, n)
    night(dark)
    game_camera((0.0, 0.0, 1.0), dist=26.0, pitch=68.0 - 34.0 * (110.0 - 26.0) / 102.0)
    p = MPICS + ("main_base_night.png" if dark else "main_base_levels.png")
    shoot(p)
    night(False)
    for o in list(bpy.data.objects):
        if o.name.startswith("firelight"):
            bpy.data.objects.remove(o)
    subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "24", "level 1@440", "level 2@960", "level 3@1480"])
    return p


def shoot_doors(level=3):
    clear()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 1500, 900
    doors = {"s4": 0.0, "s2": 0.5, "s0": 1.0}       # south side seen from the front: closed, half way, open (k runs east to west)
    obs, piv, ch = build_main_base(level)
    pose(piv, ch, door_moves(doors))
    outside_belt("s0")
    game_camera(game_to_blender((0.5, 1.0, -3.2)), dist=9.5, pitch=GAME_PITCH)
    p = MPICS + "main_base_doors.png"
    shoot(p)
    from bpy_extras.object_utils import world_to_camera_view
    xs = [int(world_to_camera_view(sc, sc.camera, Vector(game_to_blender((bay_u(k) * -1.0, 0.0, -FACE)))).x * sc.render.resolution_x) for k in (4, 2, 0)]
    subprocess.run(["python3", W + "wood-set/label_picture.py", p, p, "20", "closed@%d" % xs[0], "half way@%d" % xs[1], "open@%d" % xs[2]])
    return p
