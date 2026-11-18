# Pictures of the main base (18 Nov): the three levels side by side with some bays as doors (belts joined at the open ones),
# and a close up of three doors on the south side: closed, half way, open with a player's belt joined.
# Run in Blender: it loads everything it needs itself.
import os
import subprocess
import bpy

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/build_towers.py", "main-base/build_main_base.py"):
    exec(open(W + f).read(), globals())
exec(open(W + "ballista/stage.py").read(), globals())

MPICS = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/playtest/2026-11-18-main-base/"
# doors per level for the pictures only (design decides the real numbers): bays shown as doors, and which are open
DOORS = {1: {"s2": 1.0, "e2": 0.06, "w3": 0.06, "n2": 1.0},
         2: {"s2": 0.06, "s3": 1.0, "e1": 0.06, "e4": 1.0, "w2": 1.0, "n3": 0.06},
         3: {"s1": 1.0, "s2": 0.06, "s4": 0.06, "e1": 0.06, "e3": 1.0, "e5": 1.0, "w0": 1.0, "w3": 0.06, "n2": 0.06}}


def clear():
    for o in list(bpy.data.objects):
        if o.type in ("MESH", "EMPTY") and o.name != "ground":
            bpy.data.objects.remove(o)


def outside_belt(tag, length=3):
    """A player's belt running straight up to the bay from outside, items going in."""
    side, k = tag[0], int(tag[1])
    deg = dict(SIDES)[side]
    for j in range(length):
        frame, tread = oak.build_straight("shot_belt_%s_%d" % (tag, j))
        for s in (frame, tread):
            s.v = [roty(p, 180.0) for p in s.v]
            s.v = [(p[0] + bay_u(k), p[1], p[2] + HALF_FOOT + 0.5 + j) for p in s.v]
            turn_shape(s, deg)
        assemble([frame, tread], bpy.data.materials["oak"], {}, {})


def pose_doors(doors):
    moves = {}
    for side, _ in SIDES:
        for k in range(N_BAYS):
            tag = "%s%d" % (side, k)
            if tag in doors:
                moves["hearthfire_wall_" + tag] = [("hide",)]
                if doors[tag] < 1.0:
                    moves["hearthfire_door_" + tag] = [("sy", doors[tag])]
                else:
                    moves["hearthfire_door_" + tag] = [("hide",)] if False else []
            else:
                moves["hearthfire_bay_" + tag] = [("hide",)]
                moves["hearthfire_bay_" + tag + "_tread"] = [("hide",)]
                moves["hearthfire_door_" + tag] = [("hide",)]
    return moves


def shoot_levels():
    os.makedirs(MPICS, exist_ok=True)
    paths = []
    for level in (1, 2, 3):
        clear()
        obs, piv, ch = build_main_base(level)
        doors = DOORS[level]
        # in the dict: 1.0 = closed (scale 1), 0.06 = rolled up open
        pose(piv, ch, {k: v for k, v in pose_doors(doors).items() if v})
        for tag, sc in doors.items():
            if sc < 0.5:
                outside_belt(tag)
        aim_camera((0.0, 0.0, 2.6), 19.0, 42.0, 30.0)   # target in Blender space (z up)
        p = MPICS + "main_base_l%d.png" % level
        shoot(p)
        paths.append(p)
    out = MPICS + "main_base_levels.png"
    subprocess.run(["python3", W + "ballista/strip.py", out] + paths)
    return out


def shoot_doors(level=3):
    clear()
    obs, piv, ch = build_main_base(level)
    doors = {"s3": 1.0, "s2": 0.5, "s1": 0.06}       # south side, seen from the front: closed, half way, open (k runs east to west)
    pose(piv, ch, {k: v for k, v in pose_doors(doors).items() if v})
    outside_belt("s1")
    aim_camera(game_to_blender((0.5, 0.4, -3.0)), 6.0, 24.0, 0.0)
    p = MPICS + "main_base_doors.png"
    shoot(p)
    return p
