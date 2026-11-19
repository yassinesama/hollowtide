"""The Bone Clogger (feel, 19 Nov, Yassine accepted it from docs/units-ideas-codex.md: "throws skulls onto belts as useless
cargo ... the skull chatters whenever it blocks an item"). The runner's own body (build_enemies.py build_runner), hunched
under a wicker basket heaped with skulls strapped to its back, one skull ready in its right claw. It reaches back over its
shoulder into the basket, winds up and lobs the skull overarm onto a belt. The flying skull is world's skull_rock
(Art/Feel/missiles/skull_rock.glb) drawn at about 0.5 of its size; landed on a belt it becomes the item item_skull
(docs/art/items/build_skull_item.py), whose jaw chatters.

Parts (game axes: x right, y up, z forward; origin on the ground under the hips), every moving part at its own joint:
- the runner's parts renamed: bone_clogger_hips (root), _torso, _head, _jaw, _arm_l/_r, _forearm_l/_r, _thigh_l/_r, _shin_l/_r
- bone_clogger_basket, a child of the torso at the torso's joint: the basket, its straps and the heap of skulls
- bone_clogger_skull, a child of forearm_r at the claw: the skull in hand, hidden from the throw on (world flies skull_rock)

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_bone_clogger.py
Pictures go to docs/playtest/2026-11-19-bone-clogger/. ENEMY_EXPORT=1 writes Art/Feel/enemies/bone_clogger.glb
(ENEMY_OUT_DIR for a dry run elsewhere). Poses and key points always go to docs/art/enemies/poses/.
"""
import json
import math
import os
import random
import subprocess

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
ns = {"__file__": HERE + "build_enemies.py", "__name__": "enemies"}
src = open(HERE + "build_enemies.py").read()
src = src[:src.rindex("\nmain()")]
exec(compile(src, HERE + "build_enemies.py", "exec"), ns)
PICS = REPO + "/docs/playtest/2026-11-19-bone-clogger/"
ns["PICS"] = PICS
os.makedirs(PICS, exist_ok=True)
kit = ns["kit"]
Shape, skull, gait = kit["Shape"], kit["skull"], kit["gait"]
P = "bone_clogger"
CLAW = 0.29   # the claw's grip below the elbow, along the forearm (the runner's forearm is 0.25 long, claws to 0.4)


def build():
    shapes, piv, kids = ns["build_runner"]()
    for s in shapes:
        s.name = s.name.replace("runner_", P + "_", 1)
    piv = {n.replace("runner_", P + "_", 1): v for n, v in piv.items()}
    kids = {c.replace("runner_", P + "_", 1): p.replace("runner_", P + "_", 1) for c, p in kids.items()}
    # The basket: built upright in the torso's frame behind the spine, then tipped with the torso's 35 degree hunch.
    b = Shape("tmp")
    c = (0.0, 0.28, -0.27)   # its middle, behind the back
    b.lathe((c[0], c[1] - 0.2, c[2]), (c[0], c[1] + 0.2, c[2]), [(0, 0.15), (0.5, 0.19), (1, 0.21)], "plank", sides=8, smooth=False)
    for k in range(5):        # the weave: darker bands round it
        y = c[1] - 0.17 + k * 0.085
        r = 0.155 + 0.055 * (k / 4)
        b.lathe((c[0], y - 0.012, c[2]), (c[0], y + 0.012, c[2]), [(0, r + 0.008), (1, r + 0.008)], "rope", sides=8, smooth=False)
    b.lathe((c[0], c[1] + 0.2, c[2]), (c[0], c[1] + 0.225, c[2]), [(0, 0.225), (1, 0.215)], "frame", sides=8, smooth=False)   # the rim
    rng = random.Random(9)
    for k, (dx, dy, dz) in enumerate(((0.0, 0.25, 0.0), (-0.1, 0.22, 0.06), (0.1, 0.23, -0.05), (0.05, 0.33, 0.04), (-0.06, 0.32, -0.06), (0.0, 0.41, 0.0))):
        r = 0.075 - 0.004 * k
        at = (c[0] + dx, c[1] + dy, c[2] + dz)
        skull(b, at, r, eyes=False, jaw=True)       # the heap, each one grinning a different way
        for sx in (-1.0, 1.0):
            b.lump((at[0] + sx * r * 0.38, at[1] + r * 0.05, at[2] + r * 0.85), r * 0.22, (1.0, 1.0, 0.5), "rag", rng)   # empty eyes
    for sx in (-1.0, 1.0):    # the straps over the shoulders
        b.beam((sx * 0.13, c[1] + 0.16, c[2] + 0.13), (sx * 0.14, 0.44, 0.03), 0.018, "rope")
        b.beam((sx * 0.13, c[1] - 0.16, c[2] + 0.13), (sx * 0.15, 0.12, 0.05), 0.018, "rope")
    b.tip(35.0)
    basket = Shape(P + "_basket")
    basket.merge(b, (0.0, 0.0, 0.0))
    held = Shape(P + "_skull")   # the skull in the claw, in the forearm's frame from the claw's grip
    skull(held, (0.0, -0.03, 0.05), 0.075, eyes=False, jaw=True)
    for sx in (-1.0, 1.0):
        held.lump((sx * 0.028, -0.025, 0.115), 0.016, (1.0, 1.0, 0.5), "rag", random.Random(11))
    shapes += [basket, held]
    piv[P + "_basket"] = piv[P + "_torso"]
    kids[P + "_basket"] = P + "_torso"
    fr = piv[P + "_forearm_r"]
    piv[P + "_skull"] = (fr[0], fr[1] - CLAW, fr[2])
    kids[P + "_skull"] = P + "_forearm_r"
    return shapes, piv, kids


WALK_T = 0.8   # one stride: a hunched trot, slower than the runner's 0.6 (it carries a basket)
SPEED = 2.6    # metres a second at that stride


def walk(t):
    ph = 2 * math.pi * t / WALK_T
    pose = gait(P, t, WALK_T, 32.0, 55.0, 0.0, ())
    for side in ("l", "r"):
        pose[f"{P}_thigh_{side}"] = [("rx", -12.0 + pose[f"{P}_thigh_{side}"][0][1])]
        pose[f"{P}_shin_{side}"] = [("rx", 15.0 + pose[f"{P}_shin_{side}"][0][1])]
    pose[P + "_arm_l"] = [("rx", -35.0), ("rz", 12.0)]          # the left claw holds the strap at the chest
    pose[P + "_forearm_l"] = [("rx", -95.0)]
    pose[P + "_arm_r"] = [("rx", -25.0 - 25.0 * math.sin(ph)), ("rz", -10.0)]   # the right swings with the skull in it
    pose[P + "_forearm_r"] = [("rx", -45.0)]
    pose[P + "_torso"] = [("rx", 8.0), ("ry", 6.0 * math.sin(ph))]
    pose[P + "_basket"] = [("rx", 3.0 * math.sin(2 * ph))]    # the load bounces on each step
    pose[P + "_head"] = [("rx", -10.0 + 4.0 * math.cos(2 * ph))]
    pose[P + "_jaw"] = [("rx", 8.0 + 8.0 * max(0.0, math.sin(2 * ph)))]   # it chatters along too
    return pose


def throw():
    """Reach back into the basket, wind up with the skull behind the head, lob it overarm, follow through (skull gone)."""
    legs = {f"{P}_thigh_l": [("rx", -30.0)], f"{P}_shin_l": [("rx", 35.0)], f"{P}_thigh_r": [("rx", 18.0)], f"{P}_shin_r": [("rx", 20.0)]}
    strap = {P + "_arm_l": [("rx", -35.0), ("rz", 12.0)], P + "_forearm_l": [("rx", -95.0)]}
    gone = {P + "_skull": [("hide",)]}
    return [
        ("reaches into the basket", {**legs, **strap, P + "_torso": [("rx", -5.0), ("ry", -20.0)], P + "_head": [("rx", 5.0), ("ry", 25.0)],
                                     P + "_arm_r": [("rx", -205.0), ("rz", -18.0)], P + "_forearm_r": [("rx", -55.0)], **gone}),
        ("winds up", {**legs, **strap, P + "_torso": [("rx", -15.0), ("ry", -30.0)], P + "_head": [("rx", 0.0)],
                      P + "_arm_r": [("rx", -170.0), ("rz", -15.0)], P + "_forearm_r": [("rx", -75.0)], P + "_jaw": [("rx", 25.0)]}),
        ("lobs it", {**legs, **strap, P + "_torso": [("rx", 25.0), ("ry", 20.0)], P + "_head": [("rx", -15.0)],
                     P + "_arm_r": [("rx", -115.0), ("rz", -8.0)], P + "_forearm_r": [("rx", -15.0)], P + "_jaw": [("rx", 30.0)]}),
        ("follows through", {**legs, **strap, P + "_torso": [("rx", 30.0), ("ry", 25.0)], P + "_head": [("rx", -20.0)],
                             P + "_arm_r": [("rx", -40.0), ("rz", -5.0)], P + "_forearm_r": [("rx", -10.0)], P + "_jaw": [("rx", 12.0)], **gone}),
    ]


# ---------------------------------------------------------------- build, poses, key points, export
sc, cam = ns["stage"]()
MAT = kit["bo"].material("creature", kit["palette"]())
shapes, piv, kids = build()
obs = ns["make_model"](shapes, piv, kids, MAT)
print("parts:", sorted(o.name for o in obs))
poses = {"walk_%.2f" % t: walk(t) for t in [i * WALK_T / 8 for i in range(8)]}
for lab, p in throw():
    poses["throw_" + lab.split()[0]] = p
plain = lambda pose: {part: [[m[0], 1] if len(m) == 1 else [m[0], [round(c, 3) for c in m[1]] if isinstance(m[1], (tuple, list)) else round(float(m[1]), 2)] for m in moves] for part, moves in pose.items()}
table = {k: plain(v) for k, v in poses.items()}
os.makedirs(HERE + "poses", exist_ok=True)
json.dump({"joints": {k: [round(c, 3) for c in v] for k, v in piv.items()}, "poses": table,
           "notes": {"root": "joints, poses and points share one frame: x right, y up, z forward, origin on the ground under the hips",
                     "walk_period_s": WALK_T, "speed_m_s": SPEED, "walk": "8 poses over one stride",
                     "throw_order": ["reaches", "winds", "lobs", "follows"],
                     "throw_timing_s": {"reaches": 0.35, "winds": 0.3, "lobs": 0.12, "follows": 0.3, "back_to_walk": 0.3},
                     "skull_leaves": "at lobs the held skull is still drawn; hide bone_clogger_skull from follows on and fly skull_rock from the 'release' point at about 0.5 of its size, landing as the belt item item_skull",
                     "hide": "[\"hide\", 1] hides a part in that pose (bone_clogger_skull at reaches and follows)"}},
          open(HERE + "poses/bone_clogger.json", "w"), indent=1)
kp = {}
exec(open(HERE + "key_points.py").read(), kp)
kp["write"](HERE + "poses/bone_clogger.points.json", piv, kids, table,
            {"release": (P + "_skull", (0.0, -0.03, 0.05)), "claw_r": (P + "_forearm_r", (0.0, -CLAW, 0.0)),
             "claw_l": (P + "_forearm_l", (0.0, -CLAW, 0.0)), "basket_top": (P + "_basket", (0.0, 0.62, -0.05))})
if os.environ.get("ENEMY_EXPORT"):
    exec(open(HERE + "export_enemy.py").read(), globals())
    export_enemy(obs, P)
    raise SystemExit(0)


# ---------------------------------------------------------------- pictures
def flying_skull(mat, tip, fwd, top=None):
    """The thrown skull ahead and above the claw, a few puffs back along its arc."""
    s = Shape("thrown")
    skull(s, (0.0, 0.0, 0.0), 0.11, eyes=False, jaw=True)
    ob = s.object(mat)
    up = Vector((0.0, 0.0, 1.0))
    ob.location = tip + fwd * 0.6 + up * 0.25
    trail = Shape("trail")
    for k in range(1, 5):
        u = k / 5.0
        d = -fwd * (0.6 * u) + up * (0.1 * u - 0.35 * u * u)
        trail.lump((-d.x, d.z, -d.y), 0.05 * (1 - u * 0.6), (1.0, 1.0, 1.0), "stone", random.Random(10 + k))
    t = trail.object(mat)
    t.location = ob.location
    return ob


ns["target_post"] = flying_skull
NAMES = ("runner (for size)", "bone clogger")
label0 = ns["label"]
ns["label"] = lambda src_, out, y, items: label0(src_, out, y, [(NAMES[0] if n.startswith("now") else (NAMES[1] if n == "new" else n), x) for n, x in items])
frames = [("%.1f s" % t, walk(t)) for t in (0.0, 0.2, 0.4, 0.6)]
enemy = (P, obs, ("Skeleton_Minion", "Running_C", ns["CROWD"], (1.0, 1.0, 1.0)), walk(0.2), frames, "walk",
         [(l, p, 0.0) for l, p in throw()[:3]],
         dict(size=1.0, lift=0.0, plant=True, hit="_skull", gap=1.0, high=0.6, far=4.8, step=1.4, side_yaw=90.0, side_far=6.2,
              side_pitch=8.0, attack_high=0.9, attack_far=8.0))
out = ns["picture"](sc, cam, MAT, enemy)
belt = PICS + "skull_on_belt_close.png"
sheet = PICS + "bone_clogger_sheet.png"
parts = [out] + ([belt] if os.path.exists(belt) else [])
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", sheet] + parts, check=True)
print("PICTURE", sheet)
