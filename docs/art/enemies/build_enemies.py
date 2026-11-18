"""First look at three enemies (feel, 18 Nov, design's job for Yassine): the runner, the bat and the husk, built from parts
in content's creature kit (Art/Models/creatures/build_creatures.py, the shield husk's way: every moving part sits at its
joint). Pictures only, nothing goes into the game: per enemy one picture with the stand-in drawn now beside the new model at
the game's size and camera, then the walk (or flight) over several frames, then the attack up to the hit.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_enemies.py
Pictures go to docs/playtest/2026-11-18-enemies/.

Axes as the creature kit: x right, y up, z forward. A pose moves parts about their own joint: thigh rx negative swings the
leg forward, a knee bends with rx positive only, an elbow folds the forearm forward with rx negative only, a jaw opens with
rx positive, a wing's tip rises with rz of the same sign as its x.
"""
import json
import math
import os
import random
import subprocess

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
KIT = REPO + "/unity/Assets/Hollowtide/Art/Models/creatures/build_creatures.py"
CHARS = REPO + "/unity/Assets/Hollowtide/Resources/Characters/"
PICS = REPO + "/docs/playtest/2026-11-18-enemies/"
TOOLS = REPO + "/docs/art/"
SCRATCH = os.environ.get("ENEMIES_SCRATCH", "/tmp/enemies_scratch")
os.makedirs(SCRATCH, exist_ok=True)
os.makedirs(PICS, exist_ok=True)
os.environ["CREATURES_OUT"] = SCRATCH   # the kit writes its palette there; nothing lands under unity/

bpy.ops.wm.read_factory_settings(use_empty=True)
kit = {"__file__": KIT, "__name__": "creature_kit"}
src = open(KIT).read()
src = src[:src.rindex("\nmain()")]   # the kit's functions without its own run
exec(compile(src, KIT, "exec"), kit)
Shape, bo = kit["Shape"], kit["bo"]
limb, legs, skull, ribs, gait = kit["limb"], kit["legs"], kit["skull"], kit["ribs"], kit["gait"]
game_to_blender = kit["game_to_blender"]
CROWD = 0.55   # WorldGame.CrowdScale: the stand-ins are the pack skeletons at this size


def sheet(s, pts, colour, t=0.006):
    """A thin flat skin lying in the xz plane: points (x, z) in order round it."""
    n = len(pts)
    verts = [(x, -t, z) for x, z in pts] + [(x, t, z) for x, z in pts]
    faces = [tuple(range(n)), tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)]
    s.add(verts, faces, colour)


# ---- the runner: a lean bone runner bent forward, long arms with claws, long legs for a long stride. About 1.2 m.

def build_runner():
    p = "runner"
    hip = 0.62
    hips = Shape(p + "_hips")
    hips.lump((0.0, 0.0, 0.0), 0.08, (1.5, 0.7, 0.9), "bone_shade", random.Random(41))
    for z in (0.075, -0.085):   # a torn loin rag, front and back flaps
        hips.prism([(-0.11, 0.02), (0.11, 0.02), (0.09, -0.18), (0.02, -0.12), (-0.04, -0.2), (-0.1, -0.11)], z, z + 0.012, "rag")
    body = Shape("tmp")   # built upright, then bent 35 degrees forward from the hips
    body.cyl((0.0, 0.0, -0.05), (0.0, 0.46, -0.05), 0.026, "bone", sides=6, chamfer=0.0)
    ribs(body, (0.0, 0.27, 0.02), 0.27, 0.22, 0.18, 4)
    body.beam((-0.17, 0.42, -0.04), (0.17, 0.42, -0.04), 0.035, "bone")   # the collar bones
    body.cyl((0.0, 0.44, -0.04), (0.0, 0.53, 0.02), 0.022, "bone", sides=6, chamfer=0.0)
    for k in range(4):   # knobs down the back
        body.lump((0.0, 0.08 + k * 0.1, -0.09), 0.03, (1.0, 0.8, 1.0), "bone_shade", random.Random(50 + k))
    body.prism([(-0.15, 0.4), (0.12, 0.42), (0.16, 0.2), (0.05, 0.27), (-0.06, 0.12), (-0.14, 0.26)], -0.13, -0.11, "rag_light")   # a rag on the back
    body.tip(35.0)
    torso = Shape(p + "_torso")
    torso.merge(body, (0.0, 0.0, 0.0))
    head = Shape(p + "_head")
    skull(head, (0.0, 0.04, 0.06), 0.105, jaw=False)
    for sign in (-1.0, 1.0):   # upper fangs
        head.lathe((sign * 0.035, -0.04, 0.15), (sign * 0.035, -0.09, 0.15), [(0, 0.014), (1, 0)], "bone", sides=4, smooth=False)
    jaw = Shape(p + "_jaw")
    jaw.box((0.0, -0.02, 0.07), (0.12, 0.035, 0.13), "bone_shade", chamfer=0.01)
    for sign in (-1.0, 1.0):
        jaw.lathe((sign * 0.04, 0.0, 0.12), (sign * 0.04, 0.045, 0.12), [(0, 0.012), (1, 0)], "bone", sides=4, smooth=False)
    shapes = [hips, torso, head, jaw]
    a = math.radians(35.0)
    def bent(y, z):
        return (y * math.cos(a) - z * math.sin(a), y * math.sin(a) + z * math.cos(a))
    ny, nz = bent(0.53, 0.02)
    sy, sz = bent(0.42, -0.04)
    torso_at = (0.0, hip + 0.04, 0.0)
    piv = {p + "_hips": (0.0, hip, 0.0), p + "_torso": torso_at,
           p + "_head": (0.0, torso_at[1] + ny, nz + 0.02), p + "_jaw": (0.0, torso_at[1] + ny - 0.03, nz + 0.04)}
    kids = {p + "_torso": p + "_hips", p + "_head": p + "_torso", p + "_jaw": p + "_head"}
    for side, sign in (("l", -1.0), ("r", 1.0)):
        arm = limb(f"{p}_arm_{side}", 0.27, 0.024, "bone")
        fore = Shape(f"{p}_forearm_{side}")
        fore.cyl((0.0, 0.0, 0.0), (0.0, -0.25, 0.0), 0.02, "bone", sides=6, chamfer=0.0)
        fore.lump((0.0, 0.0, 0.0), 0.03, (1.0, 1.0, 1.0), "bone", random.Random(60))
        fore.lump((0.0, -0.26, 0.0), 0.035, (1.0, 1.0, 1.2), "bone_shade", random.Random(61))
        for dx in (-0.025, 0.0, 0.025):   # three long claws
            fore.lathe((dx, -0.27, 0.01), (dx * 1.8, -0.4, 0.07), [(0, 0.012), (1, 0)], "beak", sides=4, smooth=False)
        shapes += [arm, fore]
        sh = (sign * 0.17, torso_at[1] + sy, sz)
        piv[f"{p}_arm_{side}"] = sh
        piv[f"{p}_forearm_{side}"] = (sh[0], sh[1] - 0.27, sh[2])
        kids[f"{p}_arm_{side}"] = p + "_torso"
        kids[f"{p}_forearm_{side}"] = f"{p}_arm_{side}"
    ls, lp, lk = legs(p, hip, 0.09, 0.31, 0.31, 0.03, "bone", "bone_shade")
    for side in ("l", "r"):
        kids[f"{p}_thigh_{side}"] = p + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}


RUN_T = 0.6   # one full stride, seconds


def runner_run(t):
    p = "runner"
    ph = 2 * math.pi * t / RUN_T
    pose = gait(p, t, RUN_T, 40.0, 75.0, 0.0, ())
    for side, sign in (("l", 1.0), ("r", -1.0)):   # the crouch under the stride, the arms swinging against the legs
        pose[f"{p}_thigh_{side}"] = [("rx", -15.0 + pose[f"{p}_thigh_{side}"][0][1])]
        pose[f"{p}_shin_{side}"] = [("rx", 20.0 + pose[f"{p}_shin_{side}"][0][1])]
        pose[f"{p}_arm_{side}"] = [("rx", sign * 38.0 * math.sin(ph)), ("rz", -sign * 8.0)]
        pose[f"{p}_forearm_{side}"] = [("rx", -40.0 - 20.0 * max(0.0, -sign * math.sin(ph)))]
    pose[p + "_torso"] = [("ry", 7.0 * math.sin(ph))]
    pose[p + "_head"] = [("rx", -6.0 + 4.0 * math.cos(2 * ph)), ("ry", -5.0 * math.sin(ph))]
    return pose


def runner_attack():
    p = "runner"
    crouch = {f"{p}_thigh_l": [("rx", -40.0)], f"{p}_shin_l": [("rx", 60.0)], f"{p}_thigh_r": [("rx", 15.0)], f"{p}_shin_r": [("rx", 35.0)]}
    rear = {**crouch, p + "_torso": [("rx", -25.0)], p + "_head": [("rx", 10.0)],
            f"{p}_arm_l": [("rx", -150.0), ("rz", 15.0)], f"{p}_arm_r": [("rx", -150.0), ("rz", -15.0)],
            f"{p}_forearm_l": [("rx", -50.0)], f"{p}_forearm_r": [("rx", -50.0)], p + "_jaw": [("rx", 20.0)]}
    swipe = {**crouch, p + "_torso": [("rx", 5.0)], p + "_head": [("rx", -5.0)],
             f"{p}_arm_l": [("rx", -95.0), ("rz", 10.0)], f"{p}_arm_r": [("rx", -95.0), ("rz", -10.0)],
             f"{p}_forearm_l": [("rx", -25.0)], f"{p}_forearm_r": [("rx", -25.0)], p + "_jaw": [("rx", 35.0)]}
    hit = {f"{p}_thigh_l": [("rx", -50.0)], f"{p}_shin_l": [("rx", 55.0)], f"{p}_thigh_r": [("rx", 30.0)], f"{p}_shin_r": [("rx", 20.0)],
           p + "_torso": [("rx", 18.0)], p + "_head": [("rx", -15.0)],
           f"{p}_arm_l": [("rx", -45.0), ("rz", 6.0)], f"{p}_arm_r": [("rx", -45.0), ("rz", -6.0)],
           f"{p}_forearm_l": [("rx", -10.0)], f"{p}_forearm_r": [("rx", -10.0)], p + "_jaw": [("rx", 35.0)]}
    return [("rears up", rear), ("swipe", swipe), ("claws land", hit)]


# ---- the husk: the shield husk's body and joints with the shield gone, a plain rag jerkin, bare bone limbs, a club.

def build_husk():
    shapes, piv, kids = kit["build_shield_husk"]()
    ren = lambda n: n.replace("shield_husk", "husk")
    drop = {"shield_husk_shield", "shield_husk_mace", "shield_husk_arm_l"}
    shapes = [s for s in shapes if s.name not in drop]
    for s in shapes:
        s.name = ren(s.name)
    piv = {ren(k): v for k, v in piv.items() if k not in drop}
    kids = {ren(k): ren(v) for k, v in kids.items() if k not in drop}
    look = {"husk_hips": {"plate": "rag"}, "husk_torso": {"plate": "rag_light", "plate_light": "bone"},
            "husk_head": {}}
    for s in shapes:
        m = look.get(s.name, {"plate": "bone_shade", "plate_light": "bone"})
        s.colour = [m.get(c, c) for c in s.colour]
    p = "husk"
    arm_l = Shape(p + "_arm_l")   # the left arm now hangs free like the right
    arm_l.cyl((0.0, 0.0, 0.0), (0.0, -0.62, 0.0), 0.065, "bone_shade", sides=8, chamfer=0.0)
    arm_l.lump((0.0, -0.32, 0.0), 0.08, (1.0, 1.0, 1.0), "bone", random.Random(71))
    arm_l.lump((0.0, -0.66, 0.0), 0.085, (1.0, 1.0, 1.0), "bone", random.Random(72))
    club = Shape(p + "_club")      # held in the right fist like the mace was: the haft runs down and forward
    grip, head_at = Vector((0.0, 0.06, -0.06)), Vector((0.0, -0.4, 0.42))
    d = (head_at - grip).normalized()
    club.cyl(tuple(grip), tuple(head_at - d * 0.05), 0.032, "peg", sides=6, chamfer=0.0)
    club.lathe(tuple(head_at - d * 0.12), tuple(head_at + d * 0.26), [(0, 0.05), (0.3, 0.11), (0.85, 0.12), (1, 0.08)], "frame", sides=7)
    for k in range(5):   # iron studs driven in
        a = 2 * math.pi * k / 5
        at = head_at + d * (0.06 + 0.05 * (k % 2))
        u = d.orthogonal().normalized()
        v = d.cross(u)
        out = u * math.cos(a) + v * math.sin(a)
        club.lathe(tuple(at + out * 0.1), tuple(at + out * 0.18), [(0, 0.03), (1, 0)], "iron", sides=4, smooth=False)
    shapes += [arm_l, club]
    sh_l = (-0.38, 1.0 + 0.62, 0.0)
    piv[p + "_arm_l"] = sh_l
    piv[p + "_club"] = piv[p + "_arm_r"][0], piv[p + "_arm_r"][1] - 0.66, piv[p + "_arm_r"][2]
    kids[p + "_arm_l"] = p + "_torso"
    kids[p + "_club"] = p + "_arm_r"
    return shapes, piv, kids


HUSK_T = 1.4
HUSK_SIZE = 0.78   # the shield husk is 2.1 m; the stand-in husk is drawn 1.6 m, so the new one is shrunk to match


def husk_walk(t):
    pose = gait("husk", t, HUSK_T, 18.0, 34.0, 14.0)
    pose["husk_arm_r"] = [("rx", -8.0 * math.sin(2 * math.pi * t / HUSK_T))]
    pose["husk_torso"] = [("rx", 6.0), ("ry", 5.0 * math.sin(2 * math.pi * t / HUSK_T))]
    pose["husk_hips"] = [("rz", 3.0 * math.sin(2 * math.pi * t / HUSK_T))]
    return pose


def husk_attack():
    return [("club up", {"husk_arm_r": [("rx", -165.0)], "husk_club": [("rx", -50.0)], "husk_torso": [("rx", -10.0), ("ry", 15.0)],
                         "husk_arm_l": [("rx", -30.0)]}),
            ("swing", {"husk_arm_r": [("rx", -110.0)], "husk_club": [("rx", -10.0)], "husk_torso": [("rx", 4.0), ("ry", 5.0)],
                       "husk_arm_l": [("rx", 20.0)], "husk_thigh_l": [("rx", -20.0)], "husk_shin_l": [("rx", 15.0)]}),
            ("club lands", {"husk_arm_r": [("rx", -55.0)], "husk_club": [("rx", 20.0)], "husk_torso": [("rx", 16.0), ("ry", -6.0)],
                            "husk_arm_l": [("rx", 30.0)], "husk_thigh_l": [("rx", -30.0)], "husk_shin_l": [("rx", 25.0)],
                            "husk_thigh_r": [("rx", 12.0)], "husk_shin_r": [("rx", 10.0)]})]


# ---- the bat: a small furred body over bone, big ears, fangs, wings of bone fingers with dark ragged skin between them,
# hinged at the shoulder and again at the wrist so the tips trail the beat. About 1.5 m across.

def wing_curve(a, b, deep, tear):
    """Points of a skin's back edge from finger tip a to tip b, curving in towards the wrist, one torn notch."""
    out = []
    for u in (0.2, 0.4, 0.5, 0.6, 0.8):
        m = (a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u)
        k = 1.0 - deep * math.sin(math.pi * u) - (tear if u == 0.5 else 0.0)
        out.append((m[0] * k, m[1] * k))
    return out


def build_bat():
    p = "bat"
    body = Shape(p + "_body")
    body.lump((0.0, 0.0, 0.0), 0.09, (1.0, 0.85, 1.5), "rag", random.Random(81))
    ribs(body, (0.0, -0.01, 0.02), 0.15, 0.08, 0.12, 3)
    body.lump((0.0, 0.03, 0.1), 0.07, (1.1, 0.9, 0.9), "rag_light", random.Random(82))   # the ruff
    head = Shape(p + "_head")
    skull(head, (0.0, 0.02, 0.05), 0.065, jaw=False)
    for sign in (-1.0, 1.0):
        head.lathe((sign * 0.035, 0.06, 0.03), (sign * 0.09, 0.19, -0.01), [(0, 0.035), (0.6, 0.025), (1, 0)], "rag_light", sides=4, smooth=False)   # ears
        head.lathe((sign * 0.02, -0.02, 0.1), (sign * 0.02, -0.065, 0.1), [(0, 0.012), (1, 0)], "bone", sides=4, smooth=False)   # fangs
    jaw = Shape(p + "_jaw")
    jaw.box((0.0, -0.015, 0.045), (0.07, 0.025, 0.08), "bone_shade", chamfer=0.006)
    feet = Shape(p + "_feet")      # the hind claws, tucked back in flight, swung forward to grab
    for sign in (-1.0, 1.0):
        feet.cyl((sign * 0.04, 0.0, 0.0), (sign * 0.05, -0.1, -0.06), 0.014, "bone", sides=5, chamfer=0.0)
        for dz in (-0.02, 0.02):
            feet.beam((sign * 0.05, -0.1, -0.06), (sign * 0.06 + dz, -0.14, -0.03), 0.01, "beak")
    shapes = [body, head, jaw, feet]
    piv = {p + "_body": (0.0, 0.0, 0.0), p + "_head": (0.0, 0.02, 0.13), p + "_jaw": (0.0, 0.0, 0.16), p + "_feet": (0.0, -0.05, -0.1)}
    kids = {p + "_head": p + "_body", p + "_jaw": p + "_head", p + "_feet": p + "_body"}
    for side, s in (("l", -1.0), ("r", 1.0)):
        wing = Shape(f"{p}_wing_{side}")   # at the shoulder: arm bone, forearm, the inner skin
        E, W = (s * 0.2, 0.02, -0.06), (s * 0.36, 0.02, 0.06)
        wing.beam((0.0, 0.0, 0.0), E, 0.028, "bone")
        wing.beam(E, W, 0.024, "bone")
        wing.lump(E, 0.025, (1.0, 1.0, 1.0), "bone", random.Random(83))
        tip3 = (W[0] + s * -0.04, W[2] - 0.32)
        inner = [(0.0, 0.03), (E[0], E[2]), (W[0], W[2])] + [(x, z) for x, z in wing_curve((tip3[0], tip3[1]), (s * 0.0, -0.2), 0.15, 0.0)] + [(s * 0.0, -0.2)]
        sheet(wing, [(x, z) for x, z in inner], "rag")
        hand = Shape(f"{p}_hand_{side}")   # at the wrist: three long fingers, the thumb claw, the outer skins
        F = [(s * 0.36, 0.1), (s * 0.4, -0.13), (s * -0.04, -0.32)]
        F[1] = (s * 0.36, -0.14)
        F.insert(2, (s * 0.2, -0.3))
        for fx, fz in F:
            hand.beam((0.0, 0.0, 0.0), (fx, 0.0, fz), 0.016, "bone")
        hand.lathe((0.0, 0.01, 0.0), (s * 0.03, 0.03, 0.08), [(0, 0.012), (1, 0)], "beak", sides=4, smooth=False)   # thumb claw
        for i, (a, b) in enumerate(zip(F, F[1:])):
            sheet(hand, [(0.0, 0.0), a] + wing_curve(a, b, 0.17, 0.05 if i == 1 else 0.0) + [b], "rag", t=0.005)
        shapes += [wing, hand]
        sh = (s * 0.06, 0.03, 0.04)
        piv[f"{p}_wing_{side}"] = sh
        piv[f"{p}_hand_{side}"] = (sh[0] + W[0], sh[1] + W[1], sh[2] + W[2])
        kids[f"{p}_wing_{side}"] = p + "_body"
        kids[f"{p}_hand_{side}"] = f"{p}_wing_{side}"
    return shapes, piv, kids


FLAP_T = 0.42
BAT_LIFT = 2.2   # the stand-in bat is drawn this high


def bat_wings(up, hand, fold=0.0):
    return {"bat_wing_l": [("ry", fold), ("rz", -up)], "bat_wing_r": [("ry", -fold), ("rz", up)],
            "bat_hand_l": [("rz", -hand)], "bat_hand_r": [("rz", hand)]}


def bat_flap(t):
    ph = 2 * math.pi * t / FLAP_T
    pose = bat_wings(45.0 * math.cos(ph), 30.0 * math.cos(ph - 0.9))
    pose["bat_body"] = [("rx", -6.0 * math.sin(ph))]
    pose["bat_feet"] = [("rx", 30.0)]
    return pose


def bat_attack():
    return [("hovers", {**bat_wings(70.0, -25.0), "bat_body": [("rx", -20.0)], "bat_feet": [("rx", 20.0)]}),
            ("dives", {**bat_wings(15.0, 10.0, 50.0), "bat_body": [("rx", 40.0)], "bat_head": [("rx", -15.0)], "bat_feet": [("rx", 45.0)]}),
            ("bites", {**bat_wings(-20.0, 25.0), "bat_body": [("rx", 25.0)], "bat_head": [("rx", 10.0)], "bat_jaw": [("rx", 40.0)],
                       "bat_feet": [("rx", -60.0)]})]


# ---- the stage

def make_model(shapes, piv, kids, mat):
    shapes = kit["split_glow"](shapes, piv, kids)
    obs = [s.object(mat) for s in shapes]
    by = {ob.name: ob for ob in obs}
    for ob in obs:
        ob.location = game_to_blender(piv[ob.name])
    for child, parent in kids.items():
        c, pa = by[child], by[parent]
        c.parent = pa
        c.matrix_parent_inverse.identity()
        c.location = Vector(game_to_blender(piv[child])) - Vector(game_to_blender(piv[parent]))
    for ob in obs:
        ob.hide_render = True
    return obs


def stage():
    sc = bpy.context.scene
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-400, -200, 0), (400, -200, 0), (400, 200, 0), (-400, 200, 0)], [], [(0, 1, 2, 3)])
    grass = bpy.data.materials.new("grass")
    grass.use_nodes = True
    next(n for n in grass.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1.0)
    ground.materials.append(grass)
    sc.collection.objects.link(bpy.data.objects.new("ground", ground))
    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 2.2
    sun.angle = math.radians(8)
    so = bpy.data.objects.new("sun", sun)
    so.rotation_euler = (math.radians(45), math.radians(20), math.radians(-30))
    sc.collection.objects.link(so)
    w = bpy.data.worlds.new("world")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (1.0, 1.0, 1.0, 1.0)
    bg.inputs[1].default_value = 0.62
    sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    return sc, cam


def aim(cam, target, far, pitch, yaw=0.0, game=False):
    """game: the game's camera lens (CameraRig: 40 degrees top to bottom); else a 50 mm lens for the move strips."""
    p, y = math.radians(pitch), math.radians(yaw)
    d = Vector((math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), math.sin(p)))
    if game:
        cam.data.sensor_fit = "VERTICAL"
        cam.data.angle_y = math.radians(40.0)
    else:
        cam.data.sensor_fit = "AUTO"
        cam.data.lens = 50
    cam.location = Vector(target) + d * far
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()


def holder_at(name, x, lift, yaw, size=1.0):
    h = bpy.data.objects.new(name, None)
    h.location = game_to_blender((x, lift, 0.0))
    h.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    h.scale = (size, size, size)
    bpy.context.scene.collection.objects.link(h)
    return h


def place(obs, pose, x, lift, yaw, size=1.0, plant=False, prefix=""):
    h = holder_at("h", x, lift, yaw, size)
    copies = kit["pose_copies"](obs, pose, h, bpy.context.scene)
    if plant:
        h.location.z -= kit["lowest"](copies, prefix)
    bpy.context.view_layer.update()
    return h, copies


def far_point(copies, part_key, h):
    """The point of the named parts farthest forward along the creature's facing, in the world."""
    fwd = (h.matrix_world.to_3x3() @ Vector(game_to_blender((0.0, 0.0, 1.0)))).normalized()
    best = None
    for ob, c in copies.items():
        if c.type != "MESH" or part_key not in ob.name:
            continue
        for v in c.data.vertices:
            w = c.matrix_world @ v.co
            if best is None or w.dot(fwd) > best.dot(fwd):
                best = w
    return best, fwd


def target_post(mat, at, fwd, top=None):
    """A wooden post just in front of the hit, standing on the ground: what the blow lands on."""
    s = Shape("post")
    high = top if top is not None else 0.9
    s.cyl((0.0, 0.0, 0.0), (0.0, high, 0.0), 0.09, "frame", sides=8)
    s.box((0.0, high * 0.7, 0.0), (0.21, 0.05, 0.21), "iron_dark", chamfer=0.0)
    ob = s.object(mat)
    ob.location = Vector((at.x + fwd.x * 0.09, at.y + fwd.y * 0.09, 0.0))
    return ob


# ---- the stand-ins: the pack skeletons as WorldGame.CrowdKind bakes them, in the clip they play

SKEL_MATS = {}


def skel_mat(tint):
    key = tuple(round(c, 3) for c in tint)
    if key in SKEL_MATS:
        return SKEL_MATS[key]
    m = bpy.data.materials.new("skel_%d" % len(SKEL_MATS))
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(CHARS + "skeleton_texture.png", check_existing=True)
    tex.interpolation = "Closest"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    nt.links.new(tex.outputs["Color"], mix.inputs[6])
    mix.inputs[7].default_value = (*tint, 1.0)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    SKEL_MATS[key] = m
    return m


def stand_in(model, clip, size, tint, x, lift, yaw, share=0.4):
    before = set(bpy.data.objects)
    acts_before = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=CHARS + model + ".fbx")
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    mat = skel_mat(tint)
    for o in new:
        if o.type == "MESH":
            for i in range(len(o.data.materials)):
                o.data.materials[i] = mat
    act = next(a for a in bpy.data.actions if a.name.endswith("|" + clip) and a not in acts_before)
    arm.animation_data_create()
    arm.animation_data.action = act
    f0, f1 = act.frame_range
    h = holder_at("standin", 0.0, 0.0, 0.0)
    arm.parent = h
    arm.matrix_parent_inverse.identity()
    h.scale = (size, size, size)
    h.location = game_to_blender((x, lift, 0.0))
    h.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    return int(f0 + (f1 - f0) * share), new + [h]


def pixel_x(sc, cam, world):
    v = world_to_camera_view(sc, cam, world)
    return int(v.x * sc.render.resolution_x)


def shoot(sc, path):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


def label(src, out, y, items):
    subprocess.run(["python3", TOOLS + "wood-set/label_picture.py", src, out, str(y)] + ["%s@%d" % (n, x) for n, x in items], check=True)


def hide(objs):
    for o in objs:
        o.hide_render = True
        if o.type == "ARMATURE":
            for c in o.children_recursive:
                c.hide_render = True


def picture(sc, cam, mat, enemy):
    name, obs, old, look_new, cycle, cycle_label, attack, opts = enemy
    size, lift, plant, hit_key = opts["size"], opts["lift"], opts["plant"], opts["hit"]
    rows = []
    # Row 1: now and new side by side, the game's camera (pitch 50 from the south), the same size as in the game.
    frame, made = stand_in(*old, x=-0.9 * opts["gap"], lift=lift, yaw=200.0)
    sc.frame_set(frame)
    h, copies = place(obs, look_new, 0.9 * opts["gap"], lift, 200.0, size, plant, name)
    made += [h] + list(copies.values())
    sc.render.resolution_x, sc.render.resolution_y = 1800, 800
    bpy.context.view_layer.update()
    zs = [(o.matrix_world @ Vector(c)).z for o in made if o.type == "MESH" and o.name.startswith("Skeleton") for c in o.bound_box]
    print(name, "stand-in height", round(max(zs) - min(zs), 2))
    aim(cam, game_to_blender((0.0, lift + opts["high"], 0.0)), opts["far"], 50.0, 0.0, game=True)
    bpy.context.view_layer.update()
    p = PICS + name + "_row1.png"
    shoot(sc, p)
    label(p, p, 20, [("now (stand-in)", pixel_x(sc, cam, Vector(game_to_blender((-0.9 * opts["gap"], 0, 0))))),
                     ("new", pixel_x(sc, cam, Vector(game_to_blender((0.9 * opts["gap"], 0, 0)))))])
    rows.append(p)
    hide(made)
    # Row 2: the walk or flight, frames side by side from the side.
    made, items = [], []
    step = opts["step"]
    n = len(cycle)
    x0 = 50.0
    for i, (lab, pose) in enumerate(cycle):
        h, copies = place(obs, pose, x0 + i * step, lift, opts["side_yaw"], size, plant, name)
        made += [h] + list(copies.values())
        items.append((lab, x0 + i * step))
    sc.render.resolution_x, sc.render.resolution_y = 1800, 640
    mid = x0 + step * (n - 1) / 2
    aim(cam, game_to_blender((mid, lift + opts.get("side_high", opts["high"]), 0.0)), max(opts["side_far"], ((n - 1) * step + 2.0) * 1.45), opts["side_pitch"], 0.0)
    bpy.context.view_layer.update()
    p = PICS + name + "_row2.png"
    shoot(sc, p)
    label(p, p, 16, [(cycle_label + " " + lab, pixel_x(sc, cam, Vector(game_to_blender((x, 0, 0))))) for lab, x in items])
    rows.append(p)
    hide(made)
    # Row 3: the attack up to the hit, a post standing where the blow lands.
    made, items = [], []
    x0 = 100.0
    for i, (lab, pose, dz) in enumerate(attack):
        h, copies = place(obs, pose, x0 + i * step, lift + dz, opts["side_yaw"], size, plant, name)
        made += [h] + list(copies.values())
        items.append((lab, x0 + i * step))
        if i == len(attack) - 1:
            tip, fwd = far_point(copies, hit_key, h)
            made.append(target_post(mat, tip, fwd, top=tip.z if opts.get("post_under") else None))
            print(name, "hit point", tuple(round(c, 2) for c in tip))
    mid = x0 + step * (len(attack) - 1) / 2
    aim(cam, game_to_blender((mid, opts["attack_high"], 0.0)), max(opts.get("attack_far", opts["side_far"]), ((len(attack) - 1) * step + 2.4) * 1.6), opts.get("attack_pitch", opts["side_pitch"]), 0.0)
    bpy.context.view_layer.update()
    p = PICS + name + "_row3.png"
    shoot(sc, p)
    label(p, p, 16, [(lab, pixel_x(sc, cam, Vector(game_to_blender((x, 0, 0))))) for lab, x in items])
    rows.append(p)
    hide(made)
    out = PICS + name + ".png"
    subprocess.run(["python3", TOOLS + "ballista/strip.py", "-v", out] + rows, check=True)
    return out


def main():
    sc, cam = stage()
    mat = bo.material("creature", kit["palette"]())
    runner = make_model(*build_runner(), mat)
    husk = make_model(*build_husk(), mat)
    bat = make_model(*build_bat(), mat)
    run_frames = [("%.1f s" % t, runner_run(t)) for t in (0.0, 0.1, 0.2, 0.3, 0.4, 0.5)]
    walk_frames = [("%.2f s" % t, husk_walk(t)) for t in (0.0, 0.35, 0.7, 1.05)]
    flap_frames = [("%.2f s" % t, bat_flap(t)) for t in (0.0, 0.07, 0.14, 0.21, 0.28, 0.35)]
    enemies = [
        ("runner", runner, ("Skeleton_Minion", "Running_C", CROWD, (1.0, 1.0, 1.0)), runner_run(0.1), run_frames, "run",
         [(l, p, 0.0) for l, p in runner_attack()],
         dict(size=1.0, lift=0.0, plant=True, hit="forearm", gap=1.0, high=0.55, far=4.6, step=1.3, side_yaw=90.0, side_far=6.0,
              side_pitch=8.0, attack_high=0.75)),
        ("husk", husk, ("Skeleton_Warrior", "Walking_D_Skeletons", CROWD * 1.1, (1.0, 1.0, 1.0)), husk_walk(0.35), walk_frames, "walk",
         [(l, p, 0.0) for l, p in husk_attack()],
         dict(size=HUSK_SIZE, lift=0.0, plant=True, hit="club", gap=1.2, high=0.75, far=5.6, step=1.7, side_yaw=90.0, side_far=6.5,
              side_pitch=8.0, attack_high=1.0, side_high=0.95, attack_far=8.5)),
        ("bat", bat, ("Skeleton_Rogue", "Running_C", CROWD * 0.6, (0.45, 0.35, 0.6)), {**bat_wings(6.0, 4.0), "bat_feet": [("rx", 30.0)]}, flap_frames, "flap",
         [(l, p, dz) for (l, p), dz in zip(bat_attack(), (-0.5, -1.0, -1.45))],
         dict(size=1.0, lift=BAT_LIFT, plant=False, hit="jaw", gap=1.2, high=-0.6, far=6.0, step=1.3, side_yaw=60.0, side_far=6.0,
              side_pitch=22.0, attack_high=1.2, side_high=0.0, post_under=True, attack_far=10.5, attack_pitch=6.0)),
    ]
    only = os.environ.get("ENEMIES_ONLY")
    outs = []
    for e in enemies:
        if only and e[0] not in only.split(","):
            continue
        outs.append(picture(sc, cam, mat, e))
    print("PICTURES", json.dumps(outs))


main()
