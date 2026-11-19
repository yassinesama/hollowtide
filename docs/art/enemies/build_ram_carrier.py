"""The ram carrier (feel, 18 Nov, design's job): a husk family brute, the shield husk's bulk and joints, carrying a battering
ram, a thick log with an iron head, held in both hands under the right arm. It walks with it and drives it into a wall.
Pictures only for now, nothing goes into the game: the shield husk it replaces beside the new model at the game's camera,
the walk over several frames, the blow up to the head landing on a real plank wall piece (Art/Feel/walls/wall_plank.glb).

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_ram_carrier.py
Pictures go to docs/playtest/2026-11-18-ram-carrier/.

Parts (axes as the creature kit: x right, y up, z forward), every moving part at its own joint:
- ram_carrier_hips, ram_carrier_torso (child of hips), ram_carrier_head (child of torso)
- ram_carrier_arm_l / _r at the shoulders, ram_carrier_forearm_l / _r at the elbows (children of the arms)
- ram_carrier_ram, the log, a child of the torso, its joint at the rear grip; it slides along z for the blow
- ram_carrier_thigh_l / _r, ram_carrier_shin_l / _r as every walker
The torso is built turned 30 degrees to the left (right shoulder back, left shoulder forward), the stance of someone carrying
a heavy pole at their side, so at rest the log points straight ahead. The hands are put on the log's grips in every pose by
the kit's reach search, so the hands never float off the log.
"""
import math
import os
import random

import bpy
from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
WALLS = REPO + "/unity/Assets/Hollowtide/Art/Feel/walls/"

ns = {"__file__": HERE + "build_enemies.py", "__name__": "enemies"}
src = open(HERE + "build_enemies.py").read()
src = src[:src.rindex("\nmain()")]
exec(compile(src, HERE + "build_enemies.py", "exec"), ns)
ns["PICS"] = REPO + "/docs/playtest/2026-11-18-ram-carrier/"
os.makedirs(ns["PICS"], exist_ok=True)
kit = ns["kit"]
Shape, gait, legs, rmat, reach = kit["Shape"], kit["gait"], kit["legs"], kit["rmat"], kit["reach"]

P = "ram_carrier"
HIP = 1.0
TWIST = 30.0                  # the torso's built in turn to the left, degrees
UPPER, FORE = 0.4, 0.4        # long brute arms
TORSO_AT = (0.0, HIP + 0.08, 0.0)
RAM_AT = (0.44, 0.22, 0.0)    # the log's joint (rear grip) in the torso's frame
GRIP_R = Vector((0.0, 0.2, 0.05))     # where each hand closes on the log, in the log's frame
GRIP_L = Vector((-0.1, 0.18, 0.5))
LOG_BACK, LOG_FRONT, LOG_R = -0.6, 1.75, 0.15


def turned(v, deg):
    a = math.radians(deg)
    x, y, z = v
    return (x * math.cos(a) + z * math.sin(a), y, -x * math.sin(a) + z * math.cos(a))


def shoulder(sign):
    return Vector(turned((sign * 0.38, 0.54, 0.0), TWIST))


def build_ram_carrier():
    hips = Shape(P + "_hips")
    hips.box((0.0, 0.0, 0.0), (0.54, 0.22, 0.34), "plate", chamfer=0.03)
    hips.prism([(-0.3, 0.0), (0.3, 0.0), (0.33, -0.38), (0.05, -0.3), (-0.33, -0.36)], 0.13, 0.18, "rag")   # torn tabard
    hips.prism([(-0.28, 0.0), (0.28, 0.0), (0.3, -0.3), (-0.3, -0.33)], -0.2, -0.15, "rag_light")
    torso = Shape(P + "_torso")
    torso.lathe((0.0, 0.05, 0.0), (0.0, 0.68, 0.0), [(0, 0.23), (0.4, 0.35), (0.8, 0.36), (1, 0.25)], "plate", sides=10)
    torso.lathe((0.0, 0.3, 0.0), (0.0, 0.36, 0.0), [(0, 0.355), (1, 0.355)], "plate_light", sides=10, smooth=False)
    torso.lathe((0.0, 0.62, 0.0), (0.0, 0.72, 0.0), [(0, 0.28), (1, 0.22)], "iron_dark", sides=8, smooth=False)   # heavy collar
    torso.lump((-0.36, 0.6, 0.0), 0.19, (1.15, 0.85, 1.05), "plate_light", random.Random(21))   # big left pauldron
    torso.lump((0.36, 0.6, 0.0), 0.13, (1.0, 0.8, 1.0), "plate", random.Random(22))
    torso.prism([(-0.3, 0.66), (0.3, 0.66), (0.34, 0.1), (0.1, 0.2), (-0.12, 0.05), (-0.33, 0.18)], -0.38, -0.34, "rag")   # a rag down the back
    torso.v = [turned(v, TWIST) for v in torso.v]
    head = Shape(P + "_head")
    head.lathe((0.0, 0.0, 0.0), (0.0, 0.34, 0.0), [(0, 0.14), (0.5, 0.16), (0.85, 0.15), (1, 0.05)], "plate", sides=10)
    head.box((0.0, 0.17, 0.15), (0.2, 0.035, 0.03), "glow", chamfer=0.0)   # eyes behind the visor slit
    for sign in (-1.0, 1.0):   # curled ram horns, so the brute reads apart from the shield husk at play distance
        c = Vector((sign * 0.17, 0.15, -0.04))
        pts = []
        for k in range(10):
            a = 1.75 * math.pi * k / 9
            r = 0.12 * (1.0 - 0.6 * k / 9)
            pts.append(c + Vector((sign * 0.025 * a, r * math.cos(a), -r * math.sin(a))))
        for k, (a, b) in enumerate(zip(pts, pts[1:])):
            w0, w1 = 0.05 * (1 - 0.65 * k / 9), 0.05 * (1 - 0.65 * (k + 1) / 9)
            head.lathe(tuple(a), tuple(b), [(0, w0), (1, w1)], "bone_shade" if k % 2 else "bone", sides=6, smooth=False)
    shapes = [hips, torso, head]
    piv = {P + "_hips": (0.0, HIP, 0.0), P + "_torso": TORSO_AT, P + "_head": (0.0, HIP + 0.78, 0.02)}
    kids = {P + "_torso": P + "_hips", P + "_head": P + "_torso"}
    for side, sign in (("l", -1.0), ("r", 1.0)):
        arm = Shape(f"{P}_arm_{side}")
        arm.cyl((0.0, 0.0, 0.0), (0.0, -UPPER, 0.0), 0.075, "plate", sides=8, chamfer=0.0)
        arm.lump((0.0, -UPPER, 0.0), 0.085, (1.0, 1.0, 1.0), "plate_light", random.Random(23))
        fore = Shape(f"{P}_forearm_{side}")
        fore.cyl((0.0, 0.0, 0.0), (0.0, -FORE + 0.04, 0.0), 0.068, "bone_shade", sides=8, chamfer=0.0)
        fore.lathe((0.0, -0.05, 0.0), (0.0, -0.2, 0.0), [(0, 0.085), (1, 0.08)], "iron_dark", sides=8, smooth=False)   # bracer
        fore.lump((0.0, -FORE, 0.0), 0.095, (1.0, 1.1, 1.0), "bone", random.Random(24))   # the fist
        shapes += [arm, fore]
        sh = Vector(TORSO_AT) + shoulder(sign)
        piv[f"{P}_arm_{side}"] = tuple(sh)
        piv[f"{P}_forearm_{side}"] = (sh.x, sh.y - UPPER, sh.z)
        kids[f"{P}_arm_{side}"] = P + "_torso"
        kids[f"{P}_forearm_{side}"] = f"{P}_arm_{side}"
    ram = Shape(P + "_ram")
    ram.cyl((0.0, 0.0, LOG_BACK), (0.0, 0.0, LOG_FRONT), LOG_R, "bark", sides=9, chamfer=0.0, cap_colour="cut")
    for k, z in enumerate((-0.35, 0.3, 0.9, 1.35)):   # knots in the bark
        a = 2.1 * k
        ram.lump((LOG_R * math.cos(a), LOG_R * math.sin(a), z), 0.045, (1.0, 1.0, 1.3), "peg", random.Random(30 + k))
    for z in (-0.45, 0.25, 1.05):   # iron bands
        ram.lathe((0.0, 0.0, z), (0.0, 0.0, z + 0.07), [(0, LOG_R + 0.018), (1, LOG_R + 0.018)], "iron_dark", sides=9, smooth=False)
    for z in (GRIP_R.z, GRIP_L.z):   # rope wound round the grips
        ram.lathe((0.0, 0.0, z - 0.09), (0.0, 0.0, z + 0.09), [(0, LOG_R + 0.012), (0.5, LOG_R + 0.02), (1, LOG_R + 0.012)], "rope", sides=9, smooth=False)
    ram.lathe((0.0, 0.0, LOG_FRONT - 0.15), (0.0, 0.0, LOG_FRONT + 0.3),
              [(0, LOG_R + 0.025), (0.45, 0.22), (0.85, 0.215), (1, 0.16)], "iron_dark", sides=9, smooth=False)   # the iron head
    ram.lathe((0.0, 0.0, LOG_FRONT + 0.3), (0.0, 0.0, LOG_FRONT + 0.34), [(0, 0.16), (1, 0.11)], "iron", sides=9, smooth=False)   # its striking face
    for k in range(6):   # stubby spikes round the head
        a = 2 * math.pi * k / 6 + 0.3
        at = Vector((0.2 * math.cos(a), 0.2 * math.sin(a), LOG_FRONT + 0.14))
        out = Vector((math.cos(a), math.sin(a), 0.25)).normalized()
        ram.lathe(tuple(at), tuple(at + out * 0.11), [(0, 0.04), (1, 0)], "iron", sides=4, smooth=False)
    shapes.append(ram)
    piv[P + "_ram"] = tuple(Vector(TORSO_AT) + Vector(RAM_AT))
    kids[P + "_ram"] = P + "_torso"
    ls, lp, lk = legs(P, HIP - 0.04, 0.16, 0.48, 0.48, 0.08, "plate", "iron_dark")
    for side in ("l", "r"):
        kids[f"{P}_thigh_{side}"] = P + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}


def hold(pose, ram_move=(0.0, 0.0, 0.0), ram_rx=0.0):
    """Adds the log's slide and both arms reaching its grips to a pose (all in the torso's frame, so the torso may bend)."""
    pose = dict(pose)
    pose[P + "_ram"] = [("move", ram_move), ("rx", ram_rx)]
    R = rmat("rx", ram_rx)
    for side, sign, grip in (("l", -1.0, GRIP_L), ("r", 1.0, GRIP_R)):
        target = Vector(RAM_AT) + Vector(ram_move) + R @ grip
        best = reach(shoulder(sign), UPPER, FORE, target)
        if best is None:
            raise SystemExit("%s hand cannot reach its grip at %s" % (side, tuple(round(c, 2) for c in target)))
        d, a, b, e = best
        if d > 0.06:
            print("WARNING", side, "hand misses its grip by", round(d, 3))
        pose[f"{P}_arm_{side}"] = [("ry", float(a)), ("rx", float(b))]
        pose[f"{P}_forearm_{side}"] = [("rx", float(e))]
    return pose


WALK_T = 1.5


def walk(t):
    ph = 2 * math.pi * t / WALK_T
    pose = gait(P, t, WALK_T, 17.0, 32.0, 0.0, ())
    pose[P + "_hips"] = [("rz", 3.0 * math.sin(ph))]
    pose[P + "_torso"] = [("rx", 5.0)]
    pose[P + "_head"] = [("rx", -4.0)]
    return hold(pose, (0.0, 0.025 * math.cos(2 * ph), 0.0))


def blow():
    back = {P + "_hips": [("move", (0.0, 0.0, -0.12))], P + "_torso": [("rx", -8.0)], P + "_head": [("rx", 6.0)],
            P + "_thigh_l": [("rx", -12.0)], P + "_shin_l": [("rx", 8.0)], P + "_thigh_r": [("rx", 18.0)], P + "_shin_r": [("rx", 14.0)]}
    lunge = {P + "_hips": [("move", (0.0, 0.0, 0.12))], P + "_torso": [("rx", 10.0)], P + "_head": [("rx", -6.0)],
             P + "_thigh_l": [("rx", -32.0)], P + "_shin_l": [("rx", 26.0)], P + "_thigh_r": [("rx", 20.0)], P + "_shin_r": [("rx", 8.0)]}
    land = {P + "_hips": [("move", (0.0, 0.0, 0.3))], P + "_torso": [("rx", 18.0)], P + "_head": [("rx", -12.0)],
            P + "_thigh_l": [("rx", -42.0)], P + "_shin_l": [("rx", 30.0)], P + "_thigh_r": [("rx", 28.0)], P + "_shin_r": [("rx", 6.0)]}
    return [("ram drawn back", hold(back, (0.0, 0.05, -0.22), 4.0)), ("drives in", hold(lunge, (0.0, 0.0, 0.06), -2.0)),
            ("head lands on the wall", hold(land, (0.0, -0.02, 0.16), -6.0))]


# ---- the stage, borrowed from build_enemies with three changes: the shield husk stands where the stand-in stood, the
# blow lands on a real plank wall piece instead of a post, and the labels say so.

def shield_husk_beside(model, clip, size, tint, x, lift, yaw, share=0.4):
    shapes, piv, kids = kit["build_shield_husk"]()
    obs = ns["make_model"](shapes, piv, kids, MAT)
    for o in obs:
        o.name = "Skeleton_" + o.name   # build_enemies measures the stand-in's height by this prefix
    h, copies = ns["place"](obs, {}, x, lift, yaw, 1.0, True, "Skeleton_shield_husk")
    return bpy.context.scene.frame_current, obs + [h] + list(copies.values())


def wall_at(mat, tip, fwd, top=None):
    """A fresh plank wall piece across the way, its near face where the ram's head is, standing on the ground."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=WALLS + "wall_plank.glb")
    new = [o for o in bpy.data.objects if o not in before]
    keep = [o for o in new if o.type == "MESH" and o.name.startswith("wall_plank_hurt")]
    for o in new:
        if o not in keep and o.type == "MESH":
            o.hide_render = True
    piece = keep[0]
    piece.parent = None
    bpy.context.view_layer.update()
    side = Vector((fwd.y, -fwd.x, 0.0))
    turn = math.atan2(fwd.y, fwd.x)
    piece.rotation_euler = (0.0, 0.0, turn)   # its 1 m length across the way the brute faces
    piece.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()
    pts = [piece.matrix_world @ v.co for v in piece.data.vertices]
    near = min(p.dot(fwd) for p in pts)
    mid_side = (min(p.dot(side) for p in pts) + max(p.dot(side) for p in pts)) / 2
    low = min(p.z for p in pts)
    shift = fwd * (tip.dot(fwd) - near - 0.04) + side * (tip.dot(side) - mid_side)
    piece.location = (shift.x, shift.y, -low)
    bpy.context.view_layer.update()
    top_z = max((piece.matrix_world @ v.co).z for v in piece.data.vertices)
    print("wall from 0 to", round(top_z, 2), "m, head at", round(tip.z, 2), "m")
    return piece


def relabel(src, out, y, items):
    items = [("shield husk (it replaces)" if n.startswith("now") else ("ram carrier" if n == "new" else n), x) for n, x in items]
    LABEL(src, out, y, items)


LABEL = ns["label"]
ns["stand_in"] = shield_husk_beside
ns["target_post"] = wall_at
ns["label"] = relabel

sc, cam = ns["stage"]()
MAT = kit["bo"].material("creature", kit["palette"]())
obs = ns["make_model"](*build_ram_carrier(), MAT)
frames = [("%.2f s" % t, walk(t)) for t in (0.0, 0.375, 0.75, 1.125)]
enemy = ("ram_carrier", obs, ("shield_husk", None, 1.0, None), walk(0.375), frames, "walk", [(l, p, 0.0) for l, p in blow()],
         dict(size=1.0, lift=0.0, plant=True, hit="_ram", gap=1.6, high=0.95, far=7.5, step=3.6, side_yaw=65.0, side_far=21.0,
              side_pitch=10.0, attack_high=1.1, side_high=1.0, attack_far=21.0, attack_pitch=14.0))
print("PICTURE", ns["picture"](sc, cam, MAT, enemy))
