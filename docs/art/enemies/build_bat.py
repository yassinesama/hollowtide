"""The bat for the game (feel, 19 Nov, design for Yassine: "Why aren't the bats the new bats we've designed?"). The bat drawn on
18 Nov (build_enemies.py build_bat: a small furred body over bone, big ears, fangs, bone fingers with dark torn skin between
them) was never exported, so the game still drew the old hooded stand-in, which is now the exploder's body. This script
exports that bat, touched up to sit beside the drakeling:
- grown by SCALE (1.6): about 2.4 m across the wings, half the drakeling's 5 m, so the two flyers read apart
- bigger eyes and a small blue glow behind the ribs, the undead family's glow (the drakeling's core), so it reads at night
- bigger ears

Parts (game axes: x right, y up, z forward; the root at the middle of the body, world lifts it into the air, 2.2 m as before):
- bat_body (root, bat_body_glow the core), bat_head (bat_head_glow the eyes), bat_jaw (rx opens it), bat_feet (rx swings
  the claws forward to grab), bat_wing_l / _r at the shoulders, bat_hand_l / _r at the wrists (rz beats them)

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_bat.py
Pictures go to docs/playtest/2026-11-19-bat/. ENEMY_EXPORT=1 writes Art/Feel/enemies/bat.glb (ENEMY_OUT_DIR for a dry run
elsewhere). Poses and key points always go to docs/art/enemies/poses/.
"""
import ast
import json
import math
import os
import random
import subprocess

import bpy
from mathutils import Matrix, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
ns = {"__file__": HERE + "build_enemies.py", "__name__": "enemies"}
src = open(HERE + "build_enemies.py").read()
src = src[:src.rindex("\nmain()")]
exec(compile(src, HERE + "build_enemies.py", "exec"), ns)
PICS = REPO + "/docs/playtest/2026-11-19-bat/"
ns["PICS"] = PICS
os.makedirs(PICS, exist_ok=True)
kit = ns["kit"]
Shape = kit["Shape"]
P = "bat"
SCALE = float(os.environ.get("BAT_SCALE", "1.6"))
LIFT = 2.2       # world's flying height for the bat (WorldGame bakes the stand-in at 2.2)
FLAP_T = 0.42    # one wing beat, seconds, as on 18 Nov
FEEL = REPO + "/unity/Assets/Hollowtide/Art/Feel/enemies/"


def build():
    shapes, piv, kids = ns["build_bat"]()
    by = {s.name: s for s in shapes}
    body, head = by[P + "_body"], by[P + "_head"]
    body.lump((0.0, -0.01, 0.02), 0.045, (1.0, 0.9, 1.3), "glow", random.Random(7))      # the blue core behind the ribs
    for sign in (-1.0, 1.0):
        head.lump((sign * 0.026, 0.026, 0.105), 0.019, (1.0, 1.0, 0.6), "glow", random.Random(8))   # bigger eyes
        head.lathe((sign * 0.03, 0.07, 0.02), (sign * 0.11, 0.23, -0.03), [(0, 0.04), (0.6, 0.03), (1, 0)], "rag", sides=4, smooth=False)   # bigger ears
    for sh in shapes:
        sh.v = [tuple(c * SCALE for c in v) for v in sh.v]
    piv = {k: tuple(c * SCALE for c in v) for k, v in piv.items()}
    return shapes, piv, kids


def wings(up, hand, fold=0.0):
    return ns["bat_wings"](up, hand, fold)


def fly(t):
    ph = 2 * math.pi * t / FLAP_T
    pose = wings(45.0 * math.cos(ph), 30.0 * math.cos(ph - 0.9))
    pose[P + "_body"] = [("rx", -6.0 * math.sin(ph)), ("move", (0.0, 0.04 * SCALE * math.sin(ph), 0.0))]   # it rises a little on each down beat
    pose[P + "_head"] = [("rx", 4.0 * math.sin(ph))]
    pose[P + "_feet"] = [("rx", 30.0)]
    return pose


def attack():
    return ns["bat_attack"]()


GLOW_RGB = (0.35, 0.78, 1.0)


def emission_mat(name, rgb, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1.0)
    b.inputs["Emission Color"].default_value = (*rgb, 1.0)
    b.inputs["Emission Strength"].default_value = strength
    return m


def mood(night):
    ground = bpy.data.objects["ground"]
    g = next(n for n in ground.data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    g.inputs["Base Color"].default_value = (0.035, 0.05, 0.06, 1.0) if night else (0.19, 0.42, 0.13, 1.0)
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.25, 0.32, 0.55, 1.0) if night else (1.0, 1.0, 1.0, 1.0)
    bg.inputs[1].default_value = 0.34 if night else 0.62
    sun = bpy.data.objects["sun"].data
    sun.energy = 0.8 if night else 2.2
    sun.color = (0.65, 0.75, 1.0) if night else (1.0, 1.0, 1.0)
    next(n for n in GLOW.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value = 1.6 if night else 0.3


def glow_copies(objs):
    for c in objs:
        if c.type == "MESH" and c.name.split(".")[0].endswith("_glow"):
            c.data = c.data.copy()
            c.data.materials.clear()
            c.data.materials.append(GLOW)


def place(obs, pose, gx, lift, yaw, size=1.0):
    h, copies = ns["place"](obs, pose, gx, lift, yaw, size)
    for o, c in copies.items():
        if o.name.endswith("_glow") and c.type == "MESH":
            c.data = c.data.copy()
            c.data.materials.clear()
            c.data.materials.append(GLOW)
    return h, list(copies.values())


def label(path, items, y=16, stagger=True):
    for k, (n, at) in enumerate(items):
        x = ns["pixel_x"](sc, cam, Vector(at))
        subprocess.run(["python3", ns["TOOLS"] + "wood-set/label_picture.py", path, path, str(y + 50 * k * stagger)] + ["%s@%d" % (n, x)], check=True)


# ---------------------------------------------------------------- build, poses, key points, export
sc, cam = ns["stage"]()
MAT = kit["bo"].material("creature", kit["palette"]())
shapes, piv, kids = build()
obs = ns["make_model"](shapes, piv, kids, MAT)
print("parts:", sorted(o.name for o in obs))

poses = {"fly_%.3f" % t: fly(t) for t in [i * FLAP_T / 8 for i in range(8)]}
for lab, p in attack():
    poses["attack_" + lab] = p
kp = {}
exec(open(HERE + "key_points.py").read(), kp)
plain = lambda pose: {part: [[m[0], [round(c, 3) for c in m[1]] if isinstance(m[1], (tuple, list)) else round(float(m[1]), 2)] for m in moves] for part, moves in pose.items()}
table = {k: plain(v) for k, v in poses.items()}
json.dump({"joints": {k: [round(c, 3) for c in v] for k, v in piv.items()}, "poses": table,
           "notes": {"root": "joints, poses and points share one frame: x right, y up, z forward, origin at the middle of the body; world lifts it %.1f m into the air" % LIFT,
                     "fly_period_s": FLAP_T, "fly": "8 poses over one wing beat",
                     "scale": "built at 1.0 and grown by %.2f: every joint and point here is already at the grown size (about 2.4 m across the wings)" % SCALE,
                     "attack_order": ["hovers", "dives", "bites"],
                     "attack_timing_s": {"hovers": 0.25, "dives": 0.3, "bites": 0.1, "back_to_fly": 0.25},
                     "glow": "bat_body_glow the core behind the ribs, bat_head_glow the eyes"}},
          open(HERE + "poses/bat.json", "w"), indent=1)
kp["write"](HERE + "poses/bat.points.json", piv, kids, table,
            {"bite": (P + "_jaw", (0.0, 0.0, 0.09 * SCALE)), "snout": (P + "_head", (0.0, 0.0, 0.12 * SCALE)),
             "feet": (P + "_feet", (0.0, -0.14 * SCALE, -0.03 * SCALE)),
             "wing_tip_l": (P + "_hand_l", (-0.36 * SCALE, 0.0, 0.1 * SCALE)), "wing_tip_r": (P + "_hand_r", (0.36 * SCALE, 0.0, 0.1 * SCALE))})
if os.environ.get("ENEMY_EXPORT"):
    exec(open(HERE + "export_enemy.py").read(), globals())
    export_enemy(obs, P)
    raise SystemExit(0)

# ---------------------------------------------------------------- pictures
GLOW = emission_mat("glow_light", GLOW_RGB, 0.3)
G = ns["game_to_blender"]

# the exploder as the game draws it: the hooded stand-in rig with its TNT, from build_exploder.py's own functions
ex_src = open(HERE + "build_exploder.py").read()
ex_tree = ast.parse(ex_src)
ex = {"ns": ns, "kit": kit, "Shape": Shape, "MAT": MAT, "CHARS": ns["CHARS"], "SIZE": ns["CROWD"] * 0.6, "TINT": (0.45, 0.35, 0.6),
      "math": math, "random": random, "bpy": bpy, "Matrix": Matrix, "Vector": Vector}
for node in ex_tree.body:
    if isinstance(node, ast.FunctionDef) and node.name in ("build_tnt", "exploder"):
        exec(compile(ast.Module([node], []), HERE + "build_exploder.py", "exec"), ex)


def import_glb(path, gx, lift, yaw):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    h = ns["holder_at"]("drakeling", 0.0, 0.0, 0.0)
    for o in new:
        if o.parent is None:
            o.parent = h
    h.location = G((gx, lift, 0.0))
    h.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    for o in new:
        if o.type == "MESH" and o.name.split(".")[0].endswith("_glow"):
            o.data.materials.clear()
            o.data.materials.append(GLOW)
    return new + [h]


made = []
made += import_glb(FEEL + "bone_drakeling.glb", -7.0, 3.5, 90.0)
h, c = place(obs, fly(FLAP_T * 0.25), 0.0, LIFT, 110.0)
made += [h] + c
eo, _ = ex["exploder"]("Running_C", 0.3, 6.0, 90.0)
made += eo
rows = []
for night in (False, True):
    mood(night)
    sc.frame_set(1000)
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    dist = 46.0
    ns["aim"](cam, G((0.0, 0.0, 0.0)), dist, 68.0 - 34.0 * (110.0 - dist) / 102.0, 0.0, game=True)
    bpy.context.view_layer.update()
    p = PICS + "play_%s.png" % ("night" if night else "day")
    ns["shoot"](sc, p)
    label(p, [("drakeling", G((-7.0, 3.5, 0.0))), ("bat", G((0.0, LIFT, 0.0))), ("exploder", G((6.0, 0.5, 0.0)))])
    rows.append(p)
mood(False)
sc.render.resolution_x, sc.render.resolution_y = 2000, 900
ns["aim"](cam, G((0.0, 1.8, 0.0)), 13.0, 22.0, 0.0, game=True)
bpy.context.view_layer.update()
p = PICS + "beside.png"
ns["shoot"](sc, p)
label(p, [("drakeling 5 m across", G((-7.0, 3.5, 0.0))), ("bat 2.4 m across", G((0.0, LIFT, 0.0))), ("exploder (walks)", G((6.0, 0.5, 0.0)))])
rows.append(p)
ns["hide"](made)

for night, name, frames, yaw, pitch in ((False, "row_fly", [("%.2f s" % t, fly(t)) for t in [k * FLAP_T / 6 for k in range(6)]], 180.0, 20.0),
                                        (True, "row_attack", attack(), 65.0, 12.0)):
    mood(night)
    made, items = [], []
    step = 1.4 * SCALE
    for i, (lab, pose) in enumerate(frames):
        h, c = place(obs, pose, 50.0 + i * step, 1.2 * SCALE, yaw)
        made += [h] + c
        items.append((lab, G((50.0 + i * step, 0.0, 0.0))))
    mid = 50.0 + step * (len(frames) - 1) / 2
    sc.render.resolution_x, sc.render.resolution_y = 2000, 560
    ns["aim"](cam, G((mid, 1.2 * SCALE, 0.0)), (len(frames) * step + 1.0) * 1.35, pitch, 0.0)
    bpy.context.view_layer.update()
    p = PICS + name + ".png"
    ns["shoot"](sc, p)
    label(p, items, stagger=False)
    rows.append(p)
    ns["hide"](made)
mood(False)
out = PICS + "bat.png"
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", PICS + "row_play.png"] + rows[:2], check=True)
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", out, PICS + "row_play.png"] + rows[2:], check=True)
print("PICTURE", out)
