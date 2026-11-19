"""The TNT bat (feel, 18 Nov, design's job for Yassine): our bat (build_enemies.build_bat) with a bundle of red TNT sticks
strapped under its belly, a lit fuse curling up behind and a bright spark at its end, so it reads as a flying bomb at play
distance. Pictures only: the stand-in beside the new model at the game's camera, the flight over several frames, then the
dive into a plank wall and the blast.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_tnt_bat.py
Pictures go to docs/playtest/2026-11-18-tnt-bat/.

Parts as the bat, each named tnt_bat_<part>: body, head, jaw, feet, wing_l / _r, hand_l / _r, plus tnt_bat_tnt (the bundle, a
child of the body) whose spark faces go to tnt_bat_tnt_glow so world can flicker them alone.
"""
import math
import random

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
g = {"__file__": HERE + "build_ram_carrier.py", "__name__": "ram_stage"}
exec(compile(open(HERE + "build_ram_carrier.py").read(), HERE + "build_ram_carrier.py", "exec"), g)
ns, kit = g["ns"], g["kit"]
Shape = kit["Shape"]
g["NAMES"] = ("now (stand-in)", "TNT bat")
P = "tnt_bat"


def ren(name):
    return name.replace("bat_", P + "_", 1) if name.startswith("bat_") else name


def renamed(pose):
    return {ren(k): v for k, v in pose.items()}


def build_tnt_bat():
    shapes, piv, kids = ns["build_bat"]()
    for s in shapes:
        s.name = ren(s.name)
    piv = {ren(k): v for k, v in piv.items()}
    kids = {ren(k): ren(v) for k, v in kids.items()}
    tnt = Shape(P + "_tnt")   # under the belly, the sticks along the body
    # big on purpose: at play distance the bundle must read before the bat does (sticks as long as the bat's body)
    R = 0.048
    for i, (x, y) in enumerate(((-0.1, 0.0), (0.0, 0.0), (0.1, 0.0), (-0.05, 0.085), (0.05, 0.085), (0.0, -0.085))):
        z0 = -0.27 + 0.02 * (i % 2)
        tnt.cyl((x, -y, z0), (x, -y, z0 + 0.52), R, "pot_red", sides=7, chamfer=0.0, cap_colour="cut")
    for z in (-0.15, 0.15):   # two straps over the bundle and round the body
        tnt.lathe((0.0, -0.0, z - 0.03), (0.0, -0.0, z + 0.03), [(0, 0.165), (1, 0.165)], "rope", sides=8, smooth=False)
    tnt.box((0.0, -0.135, 0.0), (0.16, 0.012, 0.13), "plank", chamfer=0.0)   # a pale paper label underneath
    pts = [Vector((0.0, 0.08, -0.26)), Vector((0.03, 0.17, -0.34)), Vector((0.08, 0.3, -0.33)), Vector((0.07, 0.42, -0.25))]
    for a, b in zip(pts, pts[1:]):   # the fuse, curling up behind
        tnt.beam(tuple(a), tuple(b), 0.018, "coal")
    tip = pts[-1]
    tnt.lump(tuple(tip), 0.07, (1.0, 1.0, 1.0), "glow_amber", random.Random(5))   # the spark, bright, with rays
    for k in range(9):
        a, e = 2 * math.pi * k / 9, (k % 3 - 1) * 0.6
        d = Vector((math.cos(a) * math.cos(e), math.sin(e), math.sin(a) * math.cos(e)))
        tnt.lathe(tuple(tip), tuple(tip + d * (0.16 + 0.06 * (k % 2))), [(0, 0.03), (1, 0)], "glow_amber", sides=4, smooth=False)
    shapes.append(tnt)
    piv[P + "_tnt"] = (piv[P + "_body"][0], piv[P + "_body"][1] - 0.15, piv[P + "_body"][2] + 0.01)
    kids[P + "_tnt"] = P + "_body"
    return shapes, piv, kids


def flap(t):
    pose = renamed(ns["bat_flap"](t))
    ph = 2 * math.pi * t / ns["FLAP_T"]
    pose[P + "_tnt"] = [("rx", 4.0 * math.sin(ph))]   # the load swings a little under the beat
    return pose


def attack():
    hover, dive, bite = [renamed(p) for _, p in ns["bat_attack"]()]
    hover[P + "_feet"] = [("rx", 40.0)]
    hit = dict(dive)
    hit[P + "_body"] = [("rx", 55.0)]
    return [("spots the wall", hover), ("dives", dive), ("hits: the blast", hit)]


def blast(at, wall_obs):
    """The bang where the bundle hits: a fire ball, smoke round it, splinters and bat bones flung out."""
    s = Shape("blast")
    rng = random.Random(7)
    s.lump((0.0, 0.0, 0.0), 0.36, (1.0, 1.0, 1.0), "glow_amber", random.Random(99))   # the white hot heart
    for k in range(12):   # the fire ball round it
        d = Vector((rng.uniform(-1, 1), rng.uniform(-0.3, 1), rng.uniform(-1, 1))).normalized()
        s.lump(tuple(d * rng.uniform(0.3, 0.5)), rng.uniform(0.2, 0.3), (1.0, 0.9, 1.0), "flame" if k % 3 else "glow_amber", random.Random(k))
    for k in range(6):   # a few puffs of pale smoke at the rim, on top
        a = 2 * math.pi * k / 6
        s.lump((0.7 * math.cos(a), 0.45 + 0.15 * (k % 2), 0.7 * math.sin(a)), 0.16, (1.0, 0.8, 1.0), "stone", random.Random(20 + k))
    for k in range(10):   # bits flung out: splinters and bones
        d = Vector((math.cos(k * 2.4), 0.3 + 0.5 * math.sin(k * 1.3), math.sin(k * 2.4))).normalized()
        a = d * 0.9
        s.beam(tuple(a), tuple(a + d * 0.22), 0.025, "bone" if k % 3 == 0 else "plank")
    ob = s.object(g["MAT"])
    ob.location = at
    return ob


def wall_and_blast(mat, tip, fwd, top=None):
    w = g["wall_at"](mat, tip, fwd)
    b = blast(tip - fwd * 0.25 + Vector((0.0, 0.0, 0.1)), w)   # on the near face, in front of the wall
    b.parent = w
    b.matrix_parent_inverse = w.matrix_world.inverted()
    return w


ns["PICS"] = REPO + "/docs/playtest/2026-11-18-tnt-bat/"
import os
os.makedirs(ns["PICS"], exist_ok=True)
ns["target_post"] = wall_and_blast
ns["stand_in"] = ns["stand_in_fbx"]
sc, cam, MAT = g["sc"], g["cam"], g["MAT"]
obs = ns["make_model"](*build_tnt_bat(), MAT)
FT = ns["FLAP_T"]
frames = [("%.2f s" % t, flap(t)) for t in (0.0, FT / 6, FT / 3, FT / 2, 2 * FT / 3, 5 * FT / 6)]
rest = renamed({**ns["bat_wings"](6.0, 4.0), "bat_feet": [("rx", 30.0)]})
hits = attack()
hide_all = {o.name: [("hide",)] for o in obs}
hits[-1] = (hits[-1][0], {**hits[-1][1], **hide_all})   # the bat is gone in the blast
enemy = ("tnt_bat", obs, ("Skeleton_Rogue", "Running_C", ns["CROWD"] * 0.6, (0.45, 0.35, 0.6)), rest, frames, "flap",
         [(l, p, dz) for (l, p), dz in zip(hits, (-0.5, -1.0, -1.25))],
         dict(size=1.0, lift=ns["BAT_LIFT"], plant=False, hit="_tnt", gap=1.2, high=-0.6, far=6.0, step=1.6, side_yaw=60.0,
              side_far=6.0, side_pitch=22.0, attack_high=1.5, side_high=0.0, attack_far=12.0, attack_pitch=12.0))
print("PICTURE", ns["picture"](sc, cam, MAT, enemy))
