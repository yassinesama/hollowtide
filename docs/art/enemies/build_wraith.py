"""The wraith (art, 26 Nov, card new-monsters-models; his pick on FTT-158: a ghost that walks through walls, arrows and rocks
pass through it, only lightning and fire hurt it; the card says "a pale see through ghost"). A tall hooded shape that floats
a hand above the ground: a pale grey robe that narrows into tatters and a long wisp trailing behind, a dark hood with a skull
and two blue eyes inside, long sleeves with bone claws, a faint blue soul in its chest. No legs. The see through look is the
game's material (world's card); the parts are built so that a pale, half transparent drawing reads: dark hood and claws
against a pale robe.

Parts (game axes: x right, y up, z forward; origin on the ground under it), every moving part at its own joint:
  wraith_body (root, the robe's chest)  wraith_head (hood and skull, at the neck)  wraith_jaw
  wraith_arm_l/_r (sleeve, at the shoulder)  wraith_hand_l/_r (bone claws, at the wrist)
  wraith_hem (the ragged lower robe, at the waist; it ripples)  wraith_tail_1, _2 (the wisp trailing behind, a chain)
  and the glow parts the kit splits off: wraith_head_glow (eyes), wraith_body_glow (the soul)
Poses: drift_0..7 (floating forward, a slow bob and ripple), attack_rises, attack_lunges, attack_rakes.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_wraith.py
Pictures go to docs/playtest/2026-11-26-new-monsters/ (drawn half see through, as the game should). ENEMY_EXPORT=1 writes
Art/Feel/enemies/wraith.glb instead.
"""
import math
import os
import random
import subprocess

import bpy

exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/enemies/new_monster.py").read(), globals())

P = "wraith"
PICS = REPO + "/docs/playtest/2026-11-26-new-monsters/"
os.makedirs(PICS, exist_ok=True)
CHEST = (0.0, 1.25, 0.0)       # the body's joint
WAIST = -0.3                   # the hem's joint below the chest
SLEEVE, CLAW = 0.5, 0.16


def ragged(s, top_y, bottom_y, r_top, r_bottom, colour, n=10, seed=1, back=0.0):
    """A tube of robe from top to bottom whose lower edge is torn into points of different length; back pulls the lower
    edge behind (-z), as a robe that trails when it floats forward."""
    rng = random.Random(seed)
    ring_t, ring_b = [], []
    verts = []
    for k in range(n):
        a = 2 * math.pi * k / n
        ring_t.append(len(verts))
        verts.append((math.sin(a) * r_top, top_y, math.cos(a) * r_top))
    for k in range(2 * n):
        a = 2 * math.pi * k / (2 * n)
        deep = bottom_y - (rng.uniform(0.05, 0.22) if k % 2 == 0 else -rng.uniform(0.0, 0.06))
        r = r_bottom * (1.0 if k % 2 == 0 else 0.92)
        ring_b.append(len(verts))
        verts.append((math.sin(a) * r, deep, math.cos(a) * r - back * (0.5 - 0.5 * math.cos(a))))
    faces = []
    for k in range(n):
        t0, t1 = ring_t[k], ring_t[(k + 1) % n]
        b0, b1, b2 = ring_b[2 * k], ring_b[2 * k + 1], ring_b[(2 * k + 2) % (2 * n)]
        faces += [(t0, b0, b1), (t0, b1, t1), (t1, b1, b2)]
    s.add(verts, faces, colour)
    s.add(verts, [tuple(reversed(f)) for f in faces], colour)   # the inside too, on its own points: it shows through the robe


def build():
    body = Shape(P + "_body")                                    # chest and shoulders of the robe, down to the waist
    body.lathe((0.0, WAIST - 0.02, 0.0), (0.0, 0.32, -0.02), [(0, 0.25), (0.6, 0.27), (0.9, 0.22), (1, 0.12)], "plate_light", sides=10)
    for sx in (-1.0, 1.0):
        body.lump((sx * 0.22, 0.24, -0.02), 0.1, (1.0, 0.8, 1.0), "plate_light", random.Random(3))   # shoulders
    body.lump((0.0, 0.08, 0.05), 0.07, (1.0, 1.1, 0.8), "glow", random.Random(4))                     # the soul in the chest
    hem = Shape(P + "_hem")                                      # the lower robe, ragged, trailing a little
    ragged(hem, 0.0, -0.85, 0.25, 0.4, "plate_light", n=10, seed=11, back=0.15)
    ragged(hem, -0.1, -0.7, 0.2, 0.33, "rag_light", n=8, seed=12, back=0.1)    # an inner layer, a little darker
    tail1 = Shape(P + "_tail_1")                                 # the wisp behind: two pieces, a flat ribbon getting thinner
    tail2 = Shape(P + "_tail_2")
    for t, (w0, w1), ln in ((tail1, (0.2, 0.13), 0.42), (tail2, (0.13, 0.0), 0.42)):
        # a torn ribbon: its two edges notched, getting thinner, both sides drawn
        edge = [(-w0, 0.0, 0.0)]
        for k in range(1, 4):
            u = k / 4
            w = w0 + (w1 - w0) * u
            edge.append((-w * (0.7 if k % 2 else 1.0), -0.03 * u, -ln * u))
        edge.append((-w1, -0.04, -ln))
        right = [(-x, y, z) for x, y, z in reversed(edge)]
        ring = edge + right
        n = len(ring)
        t.add(ring, [tuple(range(n))], "plate_light")
        t.add(ring, [tuple(reversed(range(n)))], "plate_light")      # the other side on its own points
    head = Shape(P + "_head")                                    # the hood, open in front, a skull back in its shadow
    head.lathe((0.0, -0.06, -0.04), (0.0, 0.3, -0.1), [(0, 0.17), (0.5, 0.18), (0.85, 0.13), (1, 0.0)], "plate_light", sides=10)
    head.lathe((0.0, -0.02, 0.06), (0.0, 0.2, 0.04), [(0, 0.12), (0.7, 0.115), (1, 0.06)], "rag", sides=10)   # the dark inside
    skull(head, (0.0, 0.07, 0.07), 0.08, eyes=True, jaw=False)
    jaw = Shape(P + "_jaw")
    jaw.box((0.0, -0.015, 0.05), (0.09, 0.025, 0.08), "bone_shade", chamfer=0.006)
    for sx in (-1.0, 1.0):
        jaw.lathe((sx * 0.025, 0.0, 0.085), (sx * 0.025, 0.03, 0.085), [(0, 0.008), (1, 0)], "bone", sides=4, smooth=False)
    shapes = [body, hem, tail1, tail2, head, jaw]
    piv = {P + "_body": CHEST, P + "_hem": (0.0, CHEST[1] + WAIST, 0.0), P + "_tail_1": (0.0, CHEST[1] + WAIST - 0.55, -0.3),
           P + "_tail_2": (0.0, CHEST[1] + WAIST - 0.59, -0.8), P + "_head": (0.0, CHEST[1] + 0.34, 0.0),
           P + "_jaw": (0.0, CHEST[1] + 0.34 + 0.02, 0.06)}
    kids = {P + "_hem": P + "_body", P + "_tail_1": P + "_hem", P + "_tail_2": P + "_tail_1", P + "_head": P + "_body", P + "_jaw": P + "_head"}
    for side, sx in (("l", -1.0), ("r", 1.0)):
        arm = Shape(f"{P}_arm_{side}")                           # a long sleeve flaring to a ragged cuff
        arm.lathe((0.0, 0.03, 0.0), (0.0, -SLEEVE, 0.02), [(0, 0.07), (0.6, 0.085), (1, 0.13)], "plate_light", sides=8)
        ragged(arm, -SLEEVE + 0.02, -SLEEVE - 0.12, 0.12, 0.14, "plate", n=6, seed=20 + int(sx))
        hand = Shape(f"{P}_hand_{side}")                         # bone claws out of the cuff
        hand.lump((0.0, -0.03, 0.0), 0.035, (1.0, 1.2, 0.8), "bone_shade", random.Random(31))
        for k, dx in enumerate((-0.035, -0.012, 0.012, 0.035)):
            ln = CLAW * (0.85 if k in (0, 3) else 1.0)
            hand.lathe((dx, -0.05, 0.0), (dx * 1.6, -0.05 - ln * 0.7, 0.05), [(0, 0.009), (1, 0.007)], "bone", sides=4, smooth=False)
            hand.lathe((dx * 1.6, -0.05 - ln * 0.7, 0.05), (dx * 1.8, -0.05 - ln, 0.11), [(0, 0.007), (1, 0)], "bone_shade", sides=4, smooth=False)
        shapes += [arm, hand]
        sh = (sx * 0.27, CHEST[1] + 0.22, -0.02)
        piv[f"{P}_arm_{side}"] = sh
        piv[f"{P}_hand_{side}"] = (sh[0], sh[1] - SLEEVE, sh[2] + 0.02)
        kids[f"{P}_arm_{side}"] = P + "_body"
        kids[f"{P}_hand_{side}"] = f"{P}_arm_{side}"
    return shapes, piv, kids


DRIFT_T = 1.6         # one slow float cycle
SPEED = 1.6           # metres a second as drawn (the rules' speed decides; the robe has no feet to slide)


def drift(t):
    ph = 2 * math.pi * t / DRIFT_T
    pose = {P + "_body": [("move", (0.0, 0.06 * math.sin(ph), 0.0)), ("rx", 10.0), ("rz", 3.0 * math.sin(ph))],
            P + "_hem": [("rx", -14.0 + 4.0 * math.sin(ph - 0.8)), ("rz", -4.0 * math.sin(ph - 0.8))],
            P + "_tail_1": [("rx", -12.0 + 10.0 * math.sin(ph - 1.4)), ("ry", 12.0 * math.sin(ph - 1.0))],
            P + "_tail_2": [("rx", -10.0 + 14.0 * math.sin(ph - 2.0)), ("ry", 18.0 * math.sin(ph - 1.6))],
            P + "_head": [("rx", -6.0 + 3.0 * math.sin(ph + 0.5)), ("ry", 8.0 * math.sin(ph / 2))],
            P + "_jaw": [("rx", 6.0 + 6.0 * max(0.0, math.sin(ph)))]}
    for side, sign, lag in (("l", 1.0, 0.0), ("r", -1.0, 1.2)):     # the arms float half raised, reaching, drifting apart
        pose[f"{P}_arm_{side}"] = [("rx", -50.0 + 10.0 * math.sin(ph + lag)), ("rz", -sign * (14.0 + 5.0 * math.sin(ph + lag)))]
        pose[f"{P}_hand_{side}"] = [("rx", -20.0 + 15.0 * math.sin(ph + lag + 0.8))]
    return pose


def attack():
    """Rises with the arms spread back, lunges forward and down with both claws out, rakes them down screaming."""
    out = []
    for lab, b, arm, hand, head, jaw, hem in (
            ("rises", [("move", (0.0, 0.18, -0.1)), ("rx", -14.0)], (-130.0, 30.0), -40.0, -18.0, 25.0, 10.0),
            ("lunges", [("move", (0.0, -0.05, 0.25)), ("rx", 32.0)], (-95.0, 10.0), -10.0, 14.0, 45.0, -30.0),
            ("rakes", [("move", (0.0, -0.1, 0.35)), ("rx", 38.0)], (-30.0, 8.0), 25.0, 22.0, 50.0, -35.0)):
        pose = {P + "_body": b, P + "_hem": [("rx", hem)], P + "_tail_1": [("rx", hem * 0.6)], P + "_tail_2": [("rx", hem * 0.4)],
                P + "_head": [("rx", head)], P + "_jaw": [("rx", jaw)]}
        for side, sign in (("l", 1.0), ("r", -1.0)):
            pose[f"{P}_arm_{side}"] = [("rx", arm[0]), ("rz", -sign * arm[1])]
            pose[f"{P}_hand_{side}"] = [("rx", hand)]
        out.append((lab, pose))
    return out


# ---------------------------------------------------------------- build, table, export
sc, cam, MAT = stage()
shapes, piv, kids = build()
obs = ns["make_model"](shapes, piv, kids, MAT)
print("parts:", sorted(o.name for o in obs))
poses = {"drift_%d" % i: drift(i * DRIFT_T / 8) for i in range(8)}
for lab, pose in attack():
    poses["attack_" + lab] = pose
notes = {"drift": "drift_0..7 over one float cycle of %.1f s; the hover and bob are in the body's move, so no extra height is needed" % DRIFT_T,
         "drift_period_s": DRIFT_T, "speed_m_s": SPEED,
         "attack_order": ["rises", "lunges", "rakes"], "attack_timing_s": {"rises": 0.4, "lunges": 0.18, "rakes": 0.15, "back_to_drift": 0.4},
         "look": "drawn half see through and pale (world's material: robe parts at about 0.55 alpha, the glow parts, eyes and soul, solid and lit); "
                 "the dark hood inside and the claws keep their shape through it",
         "size": "about 2.0 m to the hood's top, the hem a hand above the ground; built at that size"}
points = {"claw_l": (P + "_hand_l", (-0.06, -0.05 - CLAW, 0.11)), "claw_r": (P + "_hand_r", (0.06, -0.05 - CLAW, 0.11)),
          "eyes": (P + "_head", (0.0, 0.08, 0.14)), "soul": (P + "_body", (0.0, 0.08, 0.05))}
table(P, piv, kids, poses, notes, points)
export_if_asked(obs, P)

# ---------------------------------------------------------------- pictures, half see through as the game should draw it
ghost = MAT.copy()
ghost.name = "ghost"
bsdf = next(n for n in ghost.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
bsdf.inputs["Alpha"].default_value = 0.6
bsdf.inputs["Emission Color"].default_value = (0.7, 0.85, 0.95, 1.0)   # a faint cold light of its own
bsdf.inputs["Emission Strength"].default_value = 0.25
try:
    ghost.surface_render_method = "BLENDED"
except AttributeError:
    ghost.blend_method = "BLEND"
for ob in obs:
    ob.visible_shadow = False       # a ghost throws no shadow
    if ob.type == "MESH" and not ob.name.endswith("_glow"):
        ob.data.materials[0] = ghost
glow = MAT.copy()
glow.name = "ghost_glow"
g = next(n for n in glow.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
g.inputs["Emission Color"].default_value = (0.45, 0.88, 1.0, 1.0)
g.inputs["Emission Strength"].default_value = 1.2
for ob in obs:
    if ob.type == "MESH" and ob.name.endswith("_glow"):
        ob.data.materials[0] = glow

shots = [beside_runner(sc, cam, obs, poses["drift_2"], P, PICS, "wraith", high=1.0, far=5.6, plant=False),
         four_sides(sc, cam, obs, poses["drift_2"], P, PICS, high=1.05, far=4.8, plant=False)]
shots.append(frames(sc, cam, obs, MAT, [("drift %d" % i, poses["drift_%d" % i]) for i in range(0, 8, 2)], P, PICS, "drift", high=1.0, far=10.0,
                    step=1.4, plant=False, width=1600, tall=560))
shots.append(frames(sc, cam, obs, MAT, [("attack " + lab, poses["attack_" + lab]) for lab in ("rises", "lunges", "rakes")], P, PICS, "attack",
                    high=1.0, far=9.0, step=1.5, yaw=120.0, pitch=12.0, plant=False, width=1400, tall=560))
sheet = PICS + P + "_sheet.png"
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", sheet] + shots, check=True)
print("PICTURE", sheet)
