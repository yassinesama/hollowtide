"""The hoard rat (art, 26 Nov, card new-monsters-models; his pick on FTT-158: "skeleton rat", small and fast, climbs walls and
cliffs to reach the stocks and eats what a storehouse holds). A dog sized rat of bare bone: a long skull with two yellow
gnawing teeth and blue eyes, a ribcage along a curved spine, four clawed legs, a long beaded tail, and a stolen sack tied on
its back with a plank end and a coin sticking out, so it reads as the one that steals your goods.

Parts (game axes: x right, y up, z forward; origin on the ground under the middle), every moving part at its own joint:
  hoard_rat_hips (root, the pelvis)    hoard_rat_torso (spine and ribs, at the hips)    hoard_rat_head    hoard_rat_jaw
  hoard_rat_sack (on the back, a child of the torso, it bounces)
  hoard_rat_arm_l/_r, hoard_rat_forearm_l/_r (front legs, at the shoulder and elbow)
  hoard_rat_thigh_l/_r, hoard_rat_shin_l/_r (hind legs, at the hip and knee; the long foot is on the shin)
  hoard_rat_tail_1, _2, _3 (a chain from the pelvis back)
Poses: run_0..7 (a bounding gallop), climb_0..3 (body stood up the wall, nose up, belly to the wall), eat_0..3 (head down
gnawing, the jaw chattering). Notes in the pose table say how they fit the game.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_hoard_rat.py
Pictures go to docs/playtest/2026-11-26-new-monsters/. ENEMY_EXPORT=1 writes Art/Feel/enemies/hoard_rat.glb instead.
"""
import json
import math
import os
import random
import subprocess

exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/enemies/new_monster.py").read(), globals())

P = "hoard_rat"
PICS = REPO + "/docs/playtest/2026-11-26-new-monsters/"
os.makedirs(PICS, exist_ok=True)
HIP_Y, HIP_Z = 0.27, -0.2      # the pelvis joint
SH_Y, SH_Z = 0.26, 0.2         # the shoulders
NECK = (0.0, 0.3, 0.3)         # the head's joint
UPPER, FORE = 0.12, 0.12       # front leg bones
THIGH, SHIN = 0.13, 0.12       # hind leg bones
TAIL = 0.24                    # each of the three tail pieces


def spine_ribs(s):
    """The spine as a row of knobbed vertebrae from the pelvis to the neck, rising a little, ribs hanging from it."""
    rng = random.Random(3)
    a, b = (0.0, HIP_Y + 0.02, 0.0), (0.0, NECK[1] - 0.01, NECK[2] - HIP_Z - 0.04)
    n = 9
    for k in range(n):
        u = k / (n - 1)
        c = (0.0, a[1] + (b[1] - a[1]) * u + 0.03 * math.sin(math.pi * u) - HIP_Y, a[2] + (b[2] - a[2]) * u)
        s.lump(c, 0.032, (0.9, 0.8, 1.1), "bone" if k % 2 else "bone_shade", rng)
        s.lump((0.0, c[1] + 0.03, c[2]), 0.014, (0.7, 1.4, 0.7), "bone", rng)      # the knob on top
    for k in range(5):                                                                 # five ribs, widest in the middle
        z = 0.12 + k * 0.055
        y = 0.025 + 0.03 * math.sin(math.pi * (z / 0.5))
        w = 0.085 + 0.03 * math.sin(math.pi * (k + 0.5) / 5)
        deep = 0.12 + 0.025 * math.sin(math.pi * (k + 0.5) / 5)
        pts = []
        for j in range(9):
            t = math.pi * j / 8
            pts.append((math.cos(t) * w, y - math.sin(t) * deep, z - 0.015 * math.sin(t)))
        for p0, p1 in zip(pts, pts[1:]):
            s.beam(p0, p1, 0.013, "bone")


def build():
    hips = Shape(P + "_hips")
    rng = random.Random(7)
    hips.lump((0.0, 0.0, 0.0), 0.06, (1.4, 0.8, 1.0), "bone_shade", rng)
    for sx in (-1.0, 1.0):                                         # the hip blades
        hips.lump((sx * 0.05, 0.015, 0.03), 0.035, (0.8, 1.0, 1.4), "bone", rng)
    torso = Shape(P + "_torso")
    spine_ribs(torso)
    sack = Shape(P + "_sack")                                      # a stolen sack tied across the back
    sack.lump((0.0, 0.05, 0.0), 0.085, (1.2, 0.8, 1.0), "rag", random.Random(21))
    sack.lump((0.0, 0.12, -0.01), 0.035, (1.0, 0.7, 1.0), "rag_light", random.Random(22))   # the tied neck
    sack.cyl((-0.02, 0.1, 0.03), (0.04, 0.22, 0.09), 0.018, "plank", sides=4, chamfer=0.0)  # a plank end out of it
    sack.cyl((-0.05, 0.13, -0.03), (-0.05, 0.13, -0.045), 0.028, "gold", sides=8, chamfer=0.0)  # and a coin
    for z in (-0.035, 0.035):                                      # the cords round the belly
        sack.lathe((-0.11, 0.0, z), (0.11, 0.0, z), [(0, 0.008), (1, 0.008)], "rope", sides=4, smooth=False)
    head = Shape(P + "_head")                                      # the long rat skull, pointing forward from the neck
    head.lump((0.0, 0.0, 0.06), 0.065, (0.85, 0.75, 1.45), "bone", random.Random(31))
    head.lathe((0.0, -0.01, 0.1), (0.0, -0.025, 0.2), [(0, 0.045), (0.7, 0.028), (1, 0.012)], "bone", sides=6, smooth=False)
    head.lathe((0.0, -0.035, 0.19), (0.0, -0.095, 0.205), [(0, 0.012), (1, 0.004)], "beak", sides=4, smooth=False)   # two gnawing teeth
    head.lathe((0.012, -0.035, 0.19), (0.012, -0.095, 0.205), [(0, 0.012), (1, 0.004)], "beak", sides=4, smooth=False)
    head.lathe((-0.012, -0.035, 0.19), (-0.012, -0.095, 0.205), [(0, 0.012), (1, 0.004)], "beak", sides=4, smooth=False)
    for sx in (-1.0, 1.0):
        head.lump((sx * 0.038, 0.02, 0.09), 0.017, (1.0, 1.0, 0.7), "glow", random.Random(32))     # eyes
        head.lump((sx * 0.05, 0.065, 0.0), 0.04, (0.35, 1.0, 0.8), "rag_light", random.Random(33))   # thin torn ears
    jaw = Shape(P + "_jaw")
    jaw.box((0.0, -0.01, 0.06), (0.06, 0.022, 0.13), "bone_shade", chamfer=0.006)
    jaw.lathe((0.0, -0.005, 0.12), (0.0, 0.035, 0.13), [(0, 0.012), (1, 0.003)], "beak", sides=4, smooth=False)
    shapes = [hips, torso, sack, head, jaw]
    piv = {P + "_hips": (0.0, HIP_Y, HIP_Z), P + "_torso": (0.0, HIP_Y, HIP_Z), P + "_sack": (0.0, HIP_Y + 0.07, HIP_Z + 0.24),
           P + "_head": NECK, P + "_jaw": (0.0, NECK[1] - 0.035, NECK[2] + 0.04)}
    kids = {P + "_torso": P + "_hips", P + "_sack": P + "_torso", P + "_head": P + "_torso", P + "_jaw": P + "_head"}
    for side, sx in (("l", -1.0), ("r", 1.0)):
        arm = limb(f"{P}_arm_{side}", UPPER, 0.016, "bone")
        fore = limb(f"{P}_forearm_{side}", FORE, 0.014, "bone_shade")
        fore.lump((0.0, -FORE, 0.015), 0.022, (1.0, 0.6, 1.3), "bone", random.Random(41))   # the paw
        for dx in (-0.016, 0.0, 0.016):
            fore.lathe((dx, -FORE - 0.005, 0.03), (dx * 1.5, -FORE - 0.02, 0.07), [(0, 0.007), (1, 0)], "beak", sides=4, smooth=False)
        thigh = limb(f"{P}_thigh_{side}", THIGH, 0.022, "bone")
        shin = limb(f"{P}_shin_{side}", SHIN, 0.016, "bone_shade")
        shin.box((0.0, -SHIN + 0.012, 0.045), (0.035, 0.022, 0.12), "bone", chamfer=0.006)        # the long hind foot
        for dx in (-0.012, 0.0, 0.012):
            shin.lathe((dx, -SHIN + 0.01, 0.1), (dx * 1.6, -SHIN - 0.005, 0.135), [(0, 0.006), (1, 0)], "beak", sides=4, smooth=False)
        shapes += [arm, fore, thigh, shin]
        piv[f"{P}_arm_{side}"] = (sx * 0.065, SH_Y, SH_Z)
        piv[f"{P}_forearm_{side}"] = (sx * 0.065, SH_Y - UPPER, SH_Z)
        piv[f"{P}_thigh_{side}"] = (sx * 0.07, HIP_Y, HIP_Z)
        piv[f"{P}_shin_{side}"] = (sx * 0.07, HIP_Y - THIGH, HIP_Z)
        kids[f"{P}_arm_{side}"] = P + "_torso"
        kids[f"{P}_forearm_{side}"] = f"{P}_arm_{side}"
        kids[f"{P}_thigh_{side}"] = P + "_hips"
        kids[f"{P}_shin_{side}"] = f"{P}_thigh_{side}"
    parent, z = P + "_hips", HIP_Z - 0.05
    for k in (1, 2, 3):                                            # the tail: beads getting smaller, three pieces
        t = Shape(f"{P}_tail_{k}")
        r0 = 0.022 - 0.006 * (k - 1)
        for j in range(6):
            u = j / 6
            t.lump((0.0, 0.0, -u * TAIL), r0 * (1 - 0.3 * u), (1.0, 1.0, 1.3), "bone" if j % 2 else "bone_shade", random.Random(50 + j))
        if k == 3:
            t.lathe((0.0, 0.0, -TAIL * 0.85), (0.0, 0.0, -TAIL * 1.15), [(0, 0.008), (1, 0)], "bone", sides=4, smooth=False)
        shapes.append(t)
        piv[t.name] = (0.0, HIP_Y - 0.01, z)
        kids[t.name] = parent
        parent, z = t.name, z - TAIL
    return shapes, piv, kids


# ---------------------------------------------------------------- poses
RUN_T = 0.36          # one bound: front paws reach together, hind feet push together
RUN_SPEED = 4.2       # metres a second at that bound


def tail_wave(ph, lift=12.0, sway=18.0):
    return {f"{P}_tail_{k}": [("rx", lift - 6.0 * k * math.cos(ph - 0.7 * k)), ("ry", sway * math.sin(ph - 0.9 * k))] for k in (1, 2, 3)}


def run(t):
    """A bounding gallop: the hind legs push off together while the front reach, then the front land while the hind swing
    under. The spine flexes with it and the sack bounces; the left and right of each pair a little apart."""
    ph = 2 * math.pi * t / RUN_T
    pose = {}
    for side, lag in (("l", 0.0), ("r", 0.35)):
        f, h = ph - lag, ph - lag + math.pi
        pose[f"{P}_arm_{side}"] = [("rx", 25.0 - 40.0 * math.sin(f))]                  # the upper bone down and back
        pose[f"{P}_forearm_{side}"] = [("rx", -40.0 - 30.0 * max(0.0, math.cos(f)))]   # the forearm down and forward
        pose[f"{P}_thigh_{side}"] = [("rx", -35.0 - 45.0 * math.sin(h))]
        pose[f"{P}_shin_{side}"] = [("rx", 70.0 + 30.0 * max(0.0, -math.cos(h)))]
    pose[P + "_hips"] = [("rx", 6.0 * math.sin(ph)), ("move", (0.0, 0.025 * max(0.0, math.sin(ph)), 0.0))]
    pose[P + "_torso"] = [("rx", -8.0 * math.sin(ph))]
    pose[P + "_head"] = [("rx", 10.0 + 6.0 * math.sin(ph))]
    pose[P + "_jaw"] = [("rx", 6.0 + 6.0 * max(0.0, math.sin(2 * ph)))]
    pose[P + "_sack"] = [("rx", 6.0 * math.sin(ph - 0.8)), ("move", (0.0, 0.01 * math.sin(ph - 0.8), 0.0))]
    pose.update(tail_wave(ph))
    return pose


CLIMB_T = 0.5         # one cycle of clawing up a wall
CLIMB_SPEED = 1.6     # metres up a second
CLIMB_TILT = -88.0    # the hips' turn: forward becomes up, the belly faces the wall in front


def climb(t):
    """Stood on the wall face: the body turned nose up about the pelvis, the legs reaching up (forward in its own frame)
    in a diagonal trot, claws to the wall, the tail hanging down the wall, the head turning to look round."""
    ph = 2 * math.pi * t / CLIMB_T
    pose = {P + "_hips": [("move", (0.0, 0.22, 0.05)), ("rx", CLIMB_TILT)]}
    for side, lag in (("l", 0.0), ("r", math.pi)):
        f, h = ph + lag, ph + lag + math.pi      # diagonal pairs: front left with hind right
        pose[f"{P}_arm_{side}"] = [("rx", -20.0 - 50.0 * math.sin(f)), ("rz", (12.0 if side == "r" else -12.0))]
        pose[f"{P}_forearm_{side}"] = [("rx", -20.0 - 40.0 * max(0.0, math.cos(f)))]
        pose[f"{P}_thigh_{side}"] = [("rx", -40.0 - 40.0 * math.sin(h)), ("rz", (15.0 if side == "r" else -15.0))]
        pose[f"{P}_shin_{side}"] = [("rx", 60.0 + 35.0 * max(0.0, -math.cos(h)))]
    pose[P + "_torso"] = [("ry", 6.0 * math.sin(ph)), ("rx", 4.0)]
    pose[P + "_head"] = [("rx", -18.0), ("ry", 20.0 * math.sin(ph / 2))]
    pose[P + "_jaw"] = [("rx", 10.0)]
    pose[P + "_sack"] = [("rx", 8.0)]
    # the tail hangs down the wall: with the body stood up its rest line already points down, so it only sways
    pose.update({f"{P}_tail_{k}": [("rx", -10.0 + 3.0 * k), ("ry", 12.0 * math.sin(ph - 0.8 * k))] for k in (1, 2, 3)})
    return pose


EAT_T = 0.6           # one gnaw: the head dips and the jaw chatters twice


def eat(t):
    """Crouched over the stock, front paws holding it down, the head dipping in to gnaw, the tail lashing."""
    ph = 2 * math.pi * t / EAT_T
    pose = {P + "_hips": [("move", (0.0, -0.05, 0.0)), ("rx", -6.0)], P + "_torso": [("rx", 24.0)],
            P + "_head": [("rx", 48.0 + 14.0 * math.sin(ph))], P + "_jaw": [("rx", 6.0 + 22.0 * max(0.0, math.sin(2 * ph)))],
            P + "_sack": [("rx", 3.0 * math.sin(ph))]}
    for side in ("l", "r"):
        pose[f"{P}_arm_{side}"] = [("rx", -20.0)]
        pose[f"{P}_forearm_{side}"] = [("rx", -60.0)]
        pose[f"{P}_thigh_{side}"] = [("rx", -65.0)]
        pose[f"{P}_shin_{side}"] = [("rx", 105.0)]
    pose.update(tail_wave(ph * 2, lift=8.0, sway=30.0))
    return pose


# ---------------------------------------------------------------- build, table, export
sc, cam, MAT = stage()
shapes, piv, kids = build()
obs = ns["make_model"](shapes, piv, kids, MAT)
print("parts:", sorted(o.name for o in obs))
poses = {}
for i in range(8):
    poses["run_%d" % i] = run(i * RUN_T / 8)
for i in range(4):
    poses["climb_%d" % i] = climb(i * CLIMB_T / 4)
for i in range(4):
    poses["eat_%d" % i] = eat(i * EAT_T / 4)
notes = {"run": "run_0..7, one bound over %.2f s, about %.1f m a second" % (RUN_T, RUN_SPEED), "run_period_s": RUN_T, "run_speed_m_s": RUN_SPEED,
         "climb": "climb_0..3, one cycle over %.2f s, about %.1f m up a second. The hips turn %d degrees about x and move up and back, so the "
                  "rat stands on its pelvis nose up with its belly and claws toward +z: turn the model so +z points INTO the wall, put its "
                  "origin on the wall's face (the 'belly' key point sits there, z about 0) and raise it as it climbs." % (CLIMB_T, CLIMB_SPEED, CLIMB_TILT),
         "climb_period_s": CLIMB_T, "climb_speed_m_s": CLIMB_SPEED,
         "eat": "eat_0..3, one gnaw over %.2f s, played in place while it eats a store" % EAT_T, "eat_period_s": EAT_T,
         "size": "about 0.95 m nose to rump, 1.7 m with the tail, 0.42 m high at the ears, built at that size"}
points = {"nose": (P + "_head", (0.0, -0.03, 0.21)), "teeth": (P + "_head", (0.0, -0.09, 0.2)),
          "paw_l": (P + "_forearm_l", (0.0, -FORE, 0.03)), "paw_r": (P + "_forearm_r", (0.0, -FORE, 0.03)),
          "foot_l": (P + "_shin_l", (0.0, -SHIN, 0.1)), "foot_r": (P + "_shin_r", (0.0, -SHIN, 0.1)),
          "belly": (P + "_torso", (0.0, -0.14, 0.3)), "tail_tip": (P + "_tail_3", (0.0, 0.0, -TAIL * 1.15))}
table(P, piv, kids, poses, notes, points)
export_if_asked(obs, P)

# ---------------------------------------------------------------- pictures
shots = [beside_runner(sc, cam, obs, run(0.05), P, PICS, "hoard rat", high=0.45, far=4.2),
         four_sides(sc, cam, obs, run(0.05), P, PICS, high=0.22, far=2.6)]
shots.append(frames(sc, cam, obs, MAT, [("run %d" % i, poses["run_%d" % i]) for i in range(0, 8, 2)], P, PICS, "run", high=0.25,
                    step=1.1, width=1600, tall=520))
shots.append(frames(sc, cam, obs, MAT, [("eat %d" % i, poses["eat_%d" % i]) for i in range(4)], P, PICS, "eat", high=0.2,
                    step=1.1, width=1600, tall=520))


WALL_FACE = json.load(open(HERE + "poses/%s.points.json" % P))["climb_0"]["belly"]["at"][2] + 0.03


def wall_climb():
    """The rat climbing a stone wall, four moments up it, seen from the side and from the game camera."""
    out = []
    wall = Shape("wall")
    wall.box((0.0, 1.1, WALL_FACE + 0.2), (5.0, 2.2, 0.4), "stone", chamfer=0.02)
    w = wall.object(MAT)
    made = [w]
    for i in range(4):
        x = -1.2 + i * 0.8
        h, copies = ns["place"](obs, poses["climb_%d" % i], x, 0.15 + i * 0.4, 0.0, 1.0, False, P)
        made += [h] + list(copies.values())
    for name, yaw, pitch, far in (("climb_game", 0.0, 47.0, 5.5), ("climb_side", 90.0, 8.0, 4.0)):
        if name == "climb_side":     # one rat alone, so the side view is not four rats in a row
            ns["hide"](made[1:])
            h, copies = ns["place"](obs, poses["climb_1"], -2.1, 0.55, 0.0, 1.0, False, P)
            made += [h] + list(copies.values())
        sc.render.resolution_x, sc.render.resolution_y = 1400, 800
        ns["aim"](cam, game_to_blender((-2.1, 1.2, WALL_FACE - 0.35) if yaw else (0.0, 1.0, 0.2)), far, pitch, yaw, game=(name == "climb_game"))
        bpy.context.view_layer.update()
        p = PICS + "%s_%s.png" % (P, name)
        ns["shoot"](sc, p)
        _label(p, 16, [("climbing a wall, " + ("from the side" if yaw else "game camera"), 700)])
        out.append(p)
    ns["hide"](made)
    return out


shots += wall_climb()
sheet = PICS + P + "_sheet.png"
subprocess.run(["python3", ns["TOOLS"] + "ballista/strip.py", "-v", sheet] + shots, check=True)
print("PICTURE", sheet)
