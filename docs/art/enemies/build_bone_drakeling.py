"""The bone drakeling (feel, 19 Nov, Yassine through design: "you could have some flying dragons as flyers. Smaller version of
that white dragon with wings that goes and attacks with the bats"). A small flying bone dragon, the winged bone dragon's look
in small: a blocky horned skull with big upper teeth and a heavy lower jaw, blue eyes, a blue glow in the throat and in the
ribs, a spiked spine, a long tail ending in a bone spade, hind legs tucked back, two bone wings with torn grey skin.
Built at 1.7 m nose to tail and 2.6 m across, then grown by SCALE (19 Nov, design: "a speck from the play camera, barely
bigger than the bat ... double it"): about 3.3 m nose to tail and 5 m across the wings, with a slower, heavier beat.

Built with the creature kit like the bat (build_enemies.py build_bat), so world plays its poses as data like the bat's.
Parts (game axes: x right, y up, z forward; the root at the middle of the body, world lifts it into the air):
- bone_drakeling_body (root): ribs, spine, the blue core (body_glow), the small front claws tucked under the chest
- bone_drakeling_neck, child of body; bone_drakeling_head, child of neck (head_glow: the eyes); bone_drakeling_jaw, child
  of head (the heavy lower jaw, jaw_glow: the throat fire); rx opens it
- bone_drakeling_tail, child of body; bone_drakeling_tail_tip, child of tail (the spade); ry sways them
- bone_drakeling_legs, child of body: the hind legs tucked back; rx swings them forward to grab
- bone_drakeling_wing_l / _r at the shoulders (arm, forearm, inner skin), bone_drakeling_hand_l / _r at the wrists (four
  fingers, thumb claw, outer skins): rz beats them, as the bat's wing and hand

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_bone_drakeling.py
Pictures go to docs/playtest/2026-11-19-bone-drakeling/. ENEMY_EXPORT=1 writes Art/Feel/enemies/bone_drakeling.glb
(ENEMY_OUT_DIR for a dry run elsewhere). Poses and key points always go to docs/art/enemies/poses/.
"""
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
PICS = REPO + "/docs/playtest/2026-11-19-bone-drakeling/"
ns["PICS"] = PICS
os.makedirs(PICS, exist_ok=True)
kit = ns["kit"]
Shape, ribs, sheet, wing_curve = kit["Shape"], kit["ribs"], ns["sheet"], ns["wing_curve"]
P = "bone_drakeling"
SCALE = float(os.environ.get("DRAKELING_SCALE", "1.95"))   # every size and joint of the model, one number
DRAGON = os.environ.get("DRAGON_GLB", "/tmp/bone_dragon_out/bone_dragon.glb")   # the winged bone dragon, for size


def spike(s, at, long, r, colour="bone"):
    """A small back spike, leaning back toward the tail."""
    s.lathe(at, (at[0], at[1] + long, at[2] - long * 0.45), [(0, r), (1, 0)], colour, sides=4, smooth=False)


def build():
    body = Shape(P + "_body")
    body.cyl((0.0, 0.04, -0.26), (0.0, 0.05, 0.3), 0.03, "bone", sides=6, chamfer=0.0)        # the spine
    ribs(body, (0.0, -0.02, 0.03), 0.3, 0.17, 0.24, 4)
    body.lump((0.0, -0.03, 0.04), 0.075, (1.0, 0.9, 1.3), "glow", random.Random(5))             # the blue core
    body.lump((0.0, 0.0, -0.22), 0.09, (1.4, 0.7, 0.9), "bone_shade", random.Random(6))         # the hip bone
    for k in range(6):
        spike(body, (0.0, 0.07, 0.24 - k * 0.09), 0.09 - 0.008 * k, 0.025)
    for sign in (-1.0, 1.0):                                                                    # front claws, tucked
        body.beam((sign * 0.08, -0.08, 0.16), (sign * 0.09, -0.16, 0.08), 0.016, "bone")
        for dz in (-0.02, 0.02):
            body.beam((sign * 0.09, -0.16, 0.08), (sign * 0.09 + dz, -0.18, 0.13), 0.01, "beak")
    neck = Shape(P + "_neck")
    for k in range(3):
        neck.lump((0.0, 0.03 * k, 0.07 * k + 0.03), 0.045 - 0.004 * k, (1.0, 0.9, 1.0), "bone", random.Random(20 + k))
        spike(neck, (0.0, 0.03 * k + 0.035, 0.07 * k + 0.03), 0.06, 0.02)
    neck.cyl((0.0, 0.0, 0.0), (0.0, 0.08, 0.22), 0.025, "bone_shade", sides=6, chamfer=0.0)
    head = Shape(P + "_head")                                     # a blocky horned skull, like the big dragon's
    head.box((0.0, 0.03, 0.04), (0.17, 0.13, 0.15), "bone", chamfer=0.02)
    head.box((0.0, 0.0, 0.17), (0.13, 0.07, 0.15), "bone", chamfer=0.015)                      # the snout
    for sign in (-1.0, 1.0):
        head.lump((sign * 0.05, 0.05, 0.1), 0.025, (1.0, 0.8, 0.6), "glow", random.Random(30))    # the eyes
        head.box((sign * 0.05, 0.085, 0.08), (0.07, 0.025, 0.05), "bone_shade", chamfer=0.005)   # the brows
        head.lathe((sign * 0.05, 0.07, 0.0), (sign * 0.11, 0.13, -0.17), [(0, 0.03), (0.6, 0.02), (1, 0)], "bone", sides=5, smooth=False)   # horns
        head.lathe((sign * 0.07, 0.03, -0.01), (sign * 0.12, 0.05, -0.11), [(0, 0.018), (1, 0)], "bone_shade", sides=4, smooth=False)
        for k in range(3):                                                                      # big upper teeth
            z = 0.23 - 0.05 * k
            head.lathe((sign * 0.045, -0.03, z), (sign * 0.045, -0.075 + 0.01 * k, z), [(0, 0.012), (1, 0)], "bone", sides=4, smooth=False)
        head.lump((sign * 0.025, 0.02, 0.245), 0.01, (1.0, 1.0, 1.0), "rag", random.Random(31))  # nostrils
    jaw = Shape(P + "_jaw")                                       # the heavy lower jaw, hinged under the skull
    jaw.box((0.0, -0.02, 0.1), (0.12, 0.04, 0.2), "bone_shade", chamfer=0.01)
    jaw.lump((0.0, 0.0, 0.07), 0.035, (1.2, 0.6, 1.6), "glow", random.Random(40))               # the fire in the throat
    for sign in (-1.0, 1.0):
        for k in range(2):
            z = 0.17 - 0.05 * k
            jaw.lathe((sign * 0.04, 0.0, z), (sign * 0.04, 0.04, z), [(0, 0.01), (1, 0)], "bone", sides=4, smooth=False)
    tail = Shape(P + "_tail")
    for k in range(5):
        tail.lump((0.0, 0.0, -0.07 * k), 0.04 - 0.005 * k, (1.0, 0.9, 1.1), "bone", random.Random(50 + k))
        spike(tail, (0.0, 0.03, -0.07 * k), 0.05 - 0.006 * k, 0.015)
    tip = Shape(P + "_tail_tip")
    for k in range(3):
        tip.lump((0.0, 0.0, -0.06 * k), 0.022 - 0.004 * k, (1.0, 0.9, 1.1), "bone", random.Random(60 + k))
    tip.prism([(0.0, -0.13), (0.07, -0.2), (0.0, -0.32), (-0.07, -0.2)], -0.008, 0.008, "bone_shade")   # the spade (in x, z)
    legs = Shape(P + "_legs")                                     # the hind legs tucked back under the tail
    for sign in (-1.0, 1.0):
        legs.lump((sign * 0.06, 0.0, 0.0), 0.035, (1.0, 1.0, 1.0), "bone", random.Random(70))
        legs.beam((sign * 0.06, 0.0, 0.0), (sign * 0.07, -0.08, -0.1), 0.02, "bone")
        legs.beam((sign * 0.07, -0.08, -0.1), (sign * 0.07, -0.06, -0.22), 0.016, "bone")
        for dx in (-0.02, 0.0, 0.02):
            legs.beam((sign * 0.07, -0.06, -0.22), (sign * 0.07 + dx, -0.09, -0.27), 0.009, "beak")
    shapes = [body, neck, head, jaw, tail, tip, legs]
    piv = {P + "_body": (0.0, 0.0, 0.0), P + "_neck": (0.0, 0.05, 0.3), P + "_head": (0.0, 0.14, 0.53),
           P + "_jaw": (0.0, 0.1, 0.55), P + "_tail": (0.0, 0.03, -0.3), P + "_tail_tip": (0.0, 0.03, -0.62),
           P + "_legs": (0.0, -0.05, -0.18)}
    kids = {P + "_neck": P + "_body", P + "_head": P + "_neck", P + "_jaw": P + "_head", P + "_tail": P + "_body",
            P + "_tail_tip": P + "_tail", P + "_legs": P + "_body"}
    for side, s in (("l", -1.0), ("r", 1.0)):
        wing = Shape(f"{P}_wing_{side}")          # at the shoulder: arm bone, forearm, the inner skin
        E, W = (s * 0.3, 0.03, -0.08), (s * 0.52, 0.03, 0.08)
        wing.beam((0.0, 0.0, 0.0), E, 0.03, "bone")
        wing.beam(E, W, 0.026, "bone")
        wing.lump(E, 0.035, (1.0, 1.0, 1.0), "bone", random.Random(83))
        wing.lump(W, 0.03, (1.0, 1.0, 1.0), "bone", random.Random(84))
        tip3 = (W[0] - s * 0.06, W[2] - 0.45)
        inner = [(0.0, 0.03), (E[0], E[2]), (W[0], W[2])] + wing_curve(tip3, (0.0, -0.36), 0.12, 0.04) + [(0.0, -0.36)]
        sheet(wing, inner, "rag")
        hand = Shape(f"{P}_hand_{side}")          # at the wrist: four long fingers, the thumb claw, the outer skins
        F = [(s * 0.68, 0.1), (s * 0.6, -0.16), (s * 0.36, -0.42), (-s * 0.04, -0.5)]   # the big dragon's long fingers, fanned back level
        for fx, fz in F:
            hand.beam((0.0, 0.0, 0.0), (fx, 0.0, fz), 0.017, "bone")
            hand.lump((fx * 0.5, 0.0, fz * 0.5), 0.02, (1.0, 1.0, 1.0), "bone", random.Random(90))
        hand.lathe((0.0, 0.01, 0.0), (s * 0.03, 0.03, 0.11), [(0, 0.016), (1, 0)], "beak", sides=4, smooth=False)   # thumb claw
        for i, (a, b) in enumerate(zip(F, F[1:])):
            sheet(hand, [(0.0, 0.0), a] + wing_curve(a, b, 0.2, 0.07 if i != 1 else 0.0) + [b], "rag_light" if i == 1 else "rag", t=0.005)
        shapes += [wing, hand]
        sh = (s * 0.1, 0.06, 0.16)
        piv[f"{P}_wing_{side}"] = sh
        piv[f"{P}_hand_{side}"] = (sh[0] + W[0], sh[1] + W[1], sh[2] + W[2])
        kids[f"{P}_wing_{side}"] = P + "_body"
        kids[f"{P}_hand_{side}"] = f"{P}_wing_{side}"
    for sh in shapes:
        sh.v = [tuple(c * SCALE for c in v) for v in sh.v]
    piv = {k: tuple(c * SCALE for c in v) for k, v in piv.items()}
    return shapes, piv, kids


FLY_T = 0.9   # one wing beat, seconds: slower than the bat's 0.42, a big heavy flyer


def wings(up, hand, fold=0.0):
    return {f"{P}_wing_l": [("ry", fold), ("rz", -up)], f"{P}_wing_r": [("ry", -fold), ("rz", up)],
            f"{P}_hand_l": [("rz", -hand)], f"{P}_hand_r": [("rz", hand)]}


def fly(t):
    ph = 2 * math.pi * t / FLY_T
    pose = wings(48.0 * math.cos(ph), 32.0 * math.cos(ph - 0.9))
    pose[P + "_body"] = [("rx", -5.0 * math.sin(ph)), ("move", (0.0, 0.05 * SCALE * math.sin(ph), 0.0))]   # it rises a little on each down beat
    pose[P + "_neck"] = [("rx", -10.0 + 5.0 * math.sin(ph))]
    pose[P + "_head"] = [("rx", 12.0 - 5.0 * math.sin(ph))]
    pose[P + "_tail"] = [("rx", 8.0), ("ry", 10.0 * math.sin(ph * 0.5))]
    pose[P + "_tail_tip"] = [("ry", 18.0 * math.sin(ph * 0.5 - 0.8))]
    pose[P + "_legs"] = [("rx", -20.0)]
    return pose


def attack():
    return [("hovers", {**wings(70.0, -25.0), P + "_body": [("rx", -25.0)], P + "_neck": [("rx", -15.0)], P + "_head": [("rx", 25.0)],
                        P + "_legs": [("rx", 10.0)], P + "_tail": [("rx", 25.0)]}),
            ("dives", {**wings(15.0, 15.0, 55.0), P + "_body": [("rx", 40.0)], P + "_neck": [("rx", 10.0)], P + "_head": [("rx", -5.0)],
                       P + "_legs": [("rx", -40.0)], P + "_tail": [("rx", -15.0)]}),
            ("bites", {**wings(-20.0, 25.0), P + "_body": [("rx", 25.0)], P + "_neck": [("rx", 20.0)], P + "_head": [("rx", 5.0)],
                       P + "_jaw": [("rx", 40.0)], P + "_legs": [("rx", 50.0)], P + "_tail": [("rx", 10.0)]}),
            # 19 Nov (content: it spits fire on wooden things): hanging in the air on spread wings, the head thrust down and
            # forward, the jaw wide; world spits its fire from the "spit" point
            ("spits", {**wings(55.0, -10.0), P + "_body": [("rx", 15.0)], P + "_neck": [("rx", 25.0)], P + "_head": [("rx", 10.0)],
                       P + "_jaw": [("rx", 45.0)], P + "_legs": [("rx", -10.0)], P + "_tail": [("rx", 15.0)]})]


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
    for m, day, nite in ((GLOW, 0.3, 1.6), (BOSS_GLOW, 1.2, 4.0)):
        if m is not None:
            next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value = nite if night else day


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
piv_all = {o.name: None for o in obs}
print("parts:", sorted(o.name for o in obs))

poses = {"fly_%.3f" % t: fly(t) for t in [i * FLY_T / 8 for i in range(8)]}
for lab, p in attack():
    poses["attack_" + lab] = p
kp = {}
exec(open(HERE + "key_points.py").read(), kp)
plain = lambda pose: {part: [[m[0], [round(c, 3) for c in m[1]] if isinstance(m[1], (tuple, list)) else round(float(m[1]), 2)] for m in moves] for part, moves in pose.items()}
table = {k: plain(v) for k, v in poses.items()}
os.makedirs(HERE + "poses", exist_ok=True)
json.dump({"joints": {k: [round(c, 3) for c in v] for k, v in piv.items()}, "poses": table,
           "notes": {"root": "joints, poses and points share one frame: x right, y up, z forward, origin at the middle of the body (world lifts it into the air like the bat)",
                     "fly_period_s": FLY_T, "fly": "8 poses over one wing beat", "scale": "built at 1.0 and grown by %.2f: every joint and point here is already at the grown size" % SCALE, "attack_order": ["hovers", "dives", "bites"], "spit": "attack_spits: held about 0.6 s while world spits fire from the 'spit' point (the throat fire at the jaw), forward and down",
                     "attack_timing_s": {"hovers": 0.3, "dives": 0.35, "bites": 0.12, "back_to_fly": 0.3},
                     "glow": "bone_drakeling_body_glow the core, bone_drakeling_head_glow the eyes, bone_drakeling_jaw_glow the throat fire"}},
          open(HERE + "poses/bone_drakeling.json", "w"), indent=1)
kp["write"](HERE + "poses/bone_drakeling.points.json", piv, kids, table,
            {"bite": (P + "_jaw", (0.0, 0.0, 0.2 * SCALE)), "spit": (P + "_jaw", (0.0, 0.02 * SCALE, 0.12 * SCALE)), "snout": (P + "_head", (0.0, 0.0, 0.25 * SCALE)),
             "wing_tip_l": (P + "_hand_l", (-0.68 * SCALE, 0.0, 0.1 * SCALE)), "wing_tip_r": (P + "_hand_r", (0.68 * SCALE, 0.0, 0.1 * SCALE))})
if os.environ.get("ENEMY_EXPORT"):
    exec(open(HERE + "export_enemy.py").read(), globals())
    export_enemy(obs, P)
    raise SystemExit(0)

# ---------------------------------------------------------------- pictures
GLOW = emission_mat("glow_light", GLOW_RGB, 0.3)
BOSS_GLOW = None
bat_obs = ns["make_model"](*ns["build_bat"](), MAT)

# the big winged bone dragon, walking, side on, at its own size
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=DRAGON)
dragon = [o for o in bpy.data.objects if o not in before]
BOSS_GLOW = bpy.data.materials.get("boss_glow")
arm = next(o for o in dragon if o.type == "ARMATURE")
act = next(a for a in bpy.data.actions if a.name.endswith("Walk"))
arm.animation_data_create()
arm.animation_data.action = act
f0, f1 = act.frame_range
sc.frame_set(int(f0 + (f1 - f0) * 0.5))
for o in dragon:
    if o.parent is None:
        o.matrix_world = Matrix.Rotation(math.radians(90), 4, "Z") @ o.matrix_world
        o.location.x -= 9.0   # Blender x: the game's x is mirrored (game_to_blender), so the flyers at game x -1 and -3.5 sit to its other side
bpy.context.view_layer.update()

made = []
h, c = place(obs, fly(0.0), -1.0, 3.5, 90.0)
made += [h] + c
h, c = place(bat_obs, ns["bat_flap"](0.0), -5.0, ns["BAT_LIFT"], 90.0)
made += [h] + c
G = ns["game_to_blender"]
rows = []
for night in (False, True):
    mood(night)
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    dist = 46.0
    ns["aim"](cam, G((-1.0, 0.0, 0.0)), dist, 68.0 - 34.0 * (110.0 - dist) / 102.0, 0.0, game=True)
    bpy.context.view_layer.update()
    p = PICS + "play_%s.png" % ("night" if night else "day")
    ns["shoot"](sc, p)
    label(p, [("bone dragon (8 m)", (-9.0, 0, 0)), ("drakeling", G((-1.0, 3.5, 0.0))), ("bat", G((-5.0, 2.2, 0.0)))])
    rows.append(p)
mood(False)
sc.render.resolution_x, sc.render.resolution_y = 2000, 900
ns["aim"](cam, G((-1.0, 2.2, 0.0)), 15.0, 22.0, 0.0, game=True)
bpy.context.view_layer.update()
p = PICS + "beside.png"
ns["shoot"](sc, p)
label(p, [("bone dragon (8 m)", (-9.0, 0, 0)), ("drakeling 5 m across", G((-1.0, 3.5, 0.0))), ("bat 1.5 m", G((-5.0, 2.2, 0.0)))])
rows.append(p)
ns["hide"](made)
for o in dragon:
    o.hide_render = True
    for ch in o.children_recursive:
        ch.hide_render = True

# The beat, from the front and a little above (the wings read best there), then the attack from the side.
for night, name, frames, yaw, pitch in ((False, "row_fly", [("%.2f s" % t, fly(t)) for t in [k * FLY_T / 6 for k in range(6)]], 180.0, 20.0),
                                        (False, "row_attack", attack(), 65.0, 12.0)):
    mood(night)
    made, items = [], []
    step = 2.6 * SCALE
    for i, (lab, pose) in enumerate(frames):
        h, c = place(obs, pose, 50.0 + i * step, 1.6 * SCALE, yaw)
        made += [h] + c
        items.append((lab, G((50.0 + i * step, 0.0, 0.0))))
    mid = 50.0 + step * (len(frames) - 1) / 2
    sc.render.resolution_x, sc.render.resolution_y = 2000, 560
    ns["aim"](cam, G((mid, 1.6 * SCALE, 0.0)), (len(frames) * step + 1.0) * 1.35, pitch, 0.0)
    bpy.context.view_layer.update()
    p = PICS + name + ".png"
    ns["shoot"](sc, p)
    label(p, items, stagger=False)
    rows.append(p)
    ns["hide"](made)
mood(False)
out = PICS + "bone_drakeling.png"
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", PICS + "row_play.png"] + rows[:2], check=True)
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", out, PICS + "row_play.png"] + rows[2:], check=True)
print("PICTURE", out)
