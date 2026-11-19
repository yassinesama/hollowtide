"""First sketch of a giant skeleton with a big club (feel, 18 Nov, design's job): a mini boss candidate, picture only. About
3.4 m tall, hunched, bare bone with a few scraps of rusted iron and rag, a broken iron crown, a tree trunk club studded with
stones in the right fist. The shield husk stands beside it at the game's camera for size, then the walk, then the club
coming down on a plank wall piece.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_giant_skeleton.py
Pictures go to docs/playtest/2026-11-18-ram-carrier/ (the same job folder).

Parts as every walker in the creature kit, each named giant_skeleton_<part>: hips, torso, head, jaw, arm_l / _r,
forearm_l / _r, club (a child of the right forearm, its joint at the fist), thigh_l / _r, shin_l / _r.
"""
import math
import random

from mathutils import Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
g = {"__file__": HERE + "build_ram_carrier.py", "__name__": "ram_stage"}
exec(compile(open(HERE + "build_ram_carrier.py").read(), HERE + "build_ram_carrier.py", "exec"), g)
ns, kit = g["ns"], g["kit"]
Shape, gait, legs, limb, skull, ribs = kit["Shape"], kit["gait"], kit["legs"], kit["limb"], kit["skull"], kit["ribs"]
g["NAMES"] = ("shield husk (for size)", "giant skeleton")

P = "giant_skeleton"
HIP = 1.62
LEAN = 18.0
UPPER, FORE = 0.78, 0.72


def lean(y, z):
    a = math.radians(LEAN)
    return (y * math.cos(a) - z * math.sin(a), y * math.sin(a) + z * math.cos(a))


def build_giant():
    hips = Shape(P + "_hips")
    hips.lump((0.0, 0.0, 0.0), 0.2, (1.5, 0.7, 0.9), "bone_shade", random.Random(91))
    hips.lathe((0.0, -0.02, 0.0), (0.0, 0.08, 0.0), [(0, 0.3), (1, 0.3)], "iron_dark", sides=10, smooth=False)   # a rusted belt
    hips.prism([(-0.28, 0.0), (0.26, 0.0), (0.22, -0.5), (0.04, -0.38), (-0.12, -0.55), (-0.27, -0.42)], 0.2, 0.23, "rag")
    hips.prism([(-0.26, 0.0), (0.26, 0.0), (0.24, -0.46), (-0.2, -0.5)], -0.23, -0.2, "rag")
    body = Shape("tmp")   # built upright, then hunched forward from the hips
    body.cyl((0.0, 0.0, -0.12), (0.0, 0.95, -0.12), 0.06, "bone", sides=6, chamfer=0.0)
    for k in range(5):   # the spine's knobs
        body.lump((0.0, 0.12 + k * 0.18, -0.2), 0.06, (1.0, 0.8, 1.0), "bone_shade", random.Random(92 + k))
    ribs(body, (0.0, 0.55, 0.02), 0.82, 0.62, 0.5, 6)
    body.beam((-0.48, 0.9, -0.08), (0.48, 0.9, -0.08), 0.08, "bone")   # collar bones
    body.cyl((0.0, 0.92, -0.1), (0.0, 1.08, 0.0), 0.05, "bone", sides=6, chamfer=0.0)
    body.lump((-0.5, 0.9, -0.06), 0.24, (1.15, 0.75, 1.1), "iron_dark", random.Random(97))   # one rusted pauldron, chained on
    body.lump((-0.5, 0.95, -0.06), 0.17, (1.1, 0.6, 1.0), "rust", random.Random(98))
    body.beam((-0.38, 0.95, 0.12), (0.3, 0.55, 0.22), 0.03, "iron")   # the chain across the chest
    body.beam((-0.38, 0.95, -0.3), (0.3, 0.55, -0.32), 0.03, "iron")
    body.prism([(-0.3, 0.85), (0.32, 0.88), (0.36, 0.3), (0.12, 0.45), (-0.1, 0.22), (-0.34, 0.4)], -0.42, -0.38, "rag")   # a rag on the back
    body.tip(LEAN)
    torso = Shape(P + "_torso")
    torso.merge(body, (0.0, 0.0, 0.0))
    head = Shape(P + "_head")
    skull(head, (0.0, 0.1, 0.1), 0.24, jaw=False)
    head.lathe((0.0, 0.26, 0.06), (0.0, 0.33, 0.06), [(0, 0.2), (1, 0.2)], "iron_dark", sides=9, smooth=False)   # a broken iron crown
    for k in range(7):
        a = 2 * math.pi * k / 9 + 0.4
        tall = (0.16, 0.1, 0.18, 0.06, 0.14, 0.12, 0.17)[k]
        at = (0.2 * math.cos(a), 0.31, 0.06 + 0.2 * math.sin(a))
        head.lathe(at, (at[0] * 1.05, at[1] + tall, at[2] * 1.05), [(0, 0.04), (1, 0)], "iron_dark", sides=4, smooth=False)
    for sign in (-1.0, 1.0):   # tusk-like upper teeth
        head.lathe((sign * 0.08, -0.08, 0.28), (sign * 0.09, -0.19, 0.3), [(0, 0.03), (1, 0)], "bone", sides=4, smooth=False)
    jaw = Shape(P + "_jaw")
    jaw.box((0.0, -0.04, 0.12), (0.3, 0.08, 0.26), "bone_shade", chamfer=0.02)
    for k in range(4):
        jaw.lathe(((k - 1.5) * 0.06, 0.0, 0.23), ((k - 1.5) * 0.06, 0.06, 0.23), [(0, 0.022), (1, 0)], "bone", sides=4, smooth=False)
    shapes = [hips, torso, head, jaw]
    torso_at = (0.0, HIP + 0.06, 0.0)
    ny, nz = lean(1.08, 0.0)
    sy, sz = lean(0.9, -0.08)
    head_at = (0.0, torso_at[1] + ny, nz + 0.04)
    piv = {P + "_hips": (0.0, HIP, 0.0), P + "_torso": torso_at, P + "_head": head_at, P + "_jaw": (0.0, head_at[1] - 0.08, head_at[2] + 0.04)}
    kids = {P + "_torso": P + "_hips", P + "_head": P + "_torso", P + "_jaw": P + "_head"}
    for side, sign in (("l", -1.0), ("r", 1.0)):
        arm = limb(f"{P}_arm_{side}", UPPER, 0.065, "bone")
        fore = Shape(f"{P}_forearm_{side}")
        for dx in (-0.03, 0.03):   # two bones, radius and ulna
            fore.cyl((dx, 0.0, 0.0), (dx, -FORE + 0.06, 0.0), 0.04, "bone", sides=6, chamfer=0.0)
        fore.lump((0.0, 0.0, 0.0), 0.08, (1.0, 1.0, 1.0), "bone_shade", random.Random(99))
        fore.lump((0.0, -FORE, 0.0), 0.12, (1.1, 1.0, 1.2), "bone_shade", random.Random(100))   # a big bony fist
        if side == "l":
            for dx in (-0.06, 0.0, 0.06):   # the free hand's long fingers
                fore.lathe((dx, -FORE - 0.06, 0.04), (dx * 1.3, -FORE - 0.26, 0.1), [(0, 0.025), (1, 0.008)], "bone", sides=4, smooth=False)
        shapes += [arm, fore]
        sh = (sign * 0.5, torso_at[1] + sy, sz)
        piv[f"{P}_arm_{side}"] = sh
        piv[f"{P}_forearm_{side}"] = (sh[0], sh[1] - UPPER, sh[2])
        kids[f"{P}_arm_{side}"] = P + "_torso"
        kids[f"{P}_forearm_{side}"] = f"{P}_arm_{side}"
    club = Shape(P + "_club")   # in the right fist: the trunk runs forward and down, the heavy end in front
    grip, end = Vector((0.0, 0.18, -0.16)), Vector((0.0, -0.55, 1.45))
    d = (end - grip).normalized()
    club.lathe(tuple(grip), tuple(end), [(0, 0.07), (0.3, 0.09), (0.65, 0.18), (0.9, 0.24), (1, 0.18)], "bark", sides=8)
    club.lathe(tuple(grip + d * 0.08), tuple(grip + d * 0.3), [(0, 0.085), (1, 0.085)], "rag_light", sides=8, smooth=False)   # a rag wrap
    u = d.orthogonal().normalized()
    v = d.cross(u)
    for k in range(7):   # stones and iron spikes driven into the heavy end
        a = 2 * math.pi * k / 7 + 0.5
        at = grip + d * (1.25 + 0.18 * (k % 3)) + (u * math.cos(a) + v * math.sin(a)) * 0.2
        if k % 2:
            club.lump(tuple(at), 0.07, (1.0, 0.8, 1.0), "stone", random.Random(110 + k))
        else:
            out = (u * math.cos(a) + v * math.sin(a))
            club.lathe(tuple(at), tuple(at + out * 0.14), [(0, 0.04), (1, 0)], "iron", sides=4, smooth=False)
    shapes.append(club)
    fist = piv[P + "_forearm_r"]
    piv[P + "_club"] = (fist[0], fist[1] - FORE, fist[2])
    kids[P + "_club"] = P + "_forearm_r"
    ls, lp, lk = legs(P, HIP - 0.06, 0.2, 0.8, 0.8, 0.07, "bone", "bone_shade")
    for side in ("l", "r"):
        kids[f"{P}_thigh_{side}"] = P + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}


WALK_T = 2.0


def walk(t):
    ph = 2 * math.pi * t / WALK_T
    pose = gait(P, t, WALK_T, 20.0, 36.0, 0.0, ())
    pose[P + "_arm_l"] = [("rx", 22.0 * math.sin(ph)), ("rz", -6.0)]
    pose[P + "_forearm_l"] = [("rx", -25.0)]
    pose[P + "_arm_r"] = [("rx", -12.0 - 8.0 * math.sin(ph)), ("rz", 8.0)]
    pose[P + "_forearm_r"] = [("rx", -30.0)]
    pose[P + "_torso"] = [("ry", 6.0 * math.sin(ph)), ("rz", 3.0 * math.sin(ph))]
    pose[P + "_head"] = [("rx", -8.0)]
    pose[P + "_jaw"] = [("rx", 6.0 + 5.0 * math.sin(2 * ph))]
    return pose


def smash():
    up = {P + "_arm_r": [("rx", -175.0), ("rz", 10.0)], P + "_forearm_r": [("rx", -55.0)], P + "_club": [("rx", -20.0)],
          P + "_torso": [("rx", -16.0), ("ry", 18.0)], P + "_head": [("rx", -4.0)], P + "_jaw": [("rx", 25.0)],
          P + "_arm_l": [("rx", -40.0), ("rz", -25.0)], P + "_forearm_l": [("rx", -30.0)],
          P + "_thigh_l": [("rx", -18.0)], P + "_shin_l": [("rx", 10.0)], P + "_thigh_r": [("rx", 14.0)], P + "_shin_r": [("rx", 10.0)]}
    swing = {P + "_arm_r": [("rx", -120.0), ("rz", 6.0)], P + "_forearm_r": [("rx", -20.0)], P + "_club": [("rx", 0.0)],
             P + "_torso": [("rx", 6.0), ("ry", 6.0)], P + "_head": [("rx", -10.0)], P + "_jaw": [("rx", 30.0)],
             P + "_arm_l": [("rx", 25.0), ("rz", -15.0)], P + "_forearm_l": [("rx", -20.0)],
             P + "_thigh_l": [("rx", -32.0)], P + "_shin_l": [("rx", 22.0)], P + "_thigh_r": [("rx", 20.0)], P + "_shin_r": [("rx", 10.0)]}
    land = {P + "_arm_r": [("rx", -62.0), ("rz", 4.0)], P + "_forearm_r": [("rx", -8.0)], P + "_club": [("rx", 15.0)],
            P + "_torso": [("rx", 22.0), ("ry", -6.0)], P + "_head": [("rx", -18.0)], P + "_jaw": [("rx", 35.0)],
            P + "_arm_l": [("rx", 35.0), ("rz", -10.0)], P + "_forearm_l": [("rx", -15.0)],
            P + "_thigh_l": [("rx", -42.0)], P + "_shin_l": [("rx", 30.0)], P + "_thigh_r": [("rx", 26.0)], P + "_shin_r": [("rx", 6.0)]}
    return [("club up", up), ("swing", swing), ("club lands on the wall", land)]


ns["PICS"] = REPO + "/docs/playtest/2026-11-18-ram-carrier/"
sc, cam, MAT = g["sc"], g["cam"], g["MAT"]
obs = ns["make_model"](*build_giant(), MAT)
frames = [("%.2f s" % t, walk(t)) for t in (0.0, 0.5, 1.0, 1.5)]
enemy = ("giant_skeleton", obs, ("shield_husk", None, 1.0, None), walk(0.5), frames, "walk", [(l, p, 0.0) for l, p in smash()],
         dict(size=1.0, lift=0.0, plant=True, hit="_club", gap=1.8, high=1.5, far=10.0, step=3.4, side_yaw=65.0, side_far=22.0,
              side_pitch=10.0, attack_high=1.7, side_high=1.6, attack_far=22.0, attack_pitch=12.0))
print("PICTURE", ns["picture"](sc, cam, MAT, enemy))
