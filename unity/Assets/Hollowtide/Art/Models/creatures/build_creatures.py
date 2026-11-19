"""The second wave creatures (8 Nov evening, DESIGN.md "The second wave of content"): carrion kite, mire eel, drowned,
bone archer, shield husk. Each is built from named parts in the oak kit's flat toon look, every moving part a node of
its own sitting at its joint, so world moves them in code the way it moves the skull colossus. No rig.

Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P build_creatures.py
Env: CREATURES_OUT (glb folder, default this folder), CREATURES_RENDERS (pictures, default docs/art/creatures),
OAK_SCRIPT (the oak build script whose shapes this borrows, default ../oak/build_oak.py).

Axes as the oak set: x right, y up, z forward (the way the creature faces). A creature's left is -x.

19 Nov (feel: the ram pair came out in wrong colours): this script also writes creature_palette.png, which shift-feel's enemy
exports read too. A run that moves the palette's cells must be followed by docs/art/enemies/reexport_all.sh, and the palette
committed with every glb that reads it, in the same hour.
"""
import importlib.util
import math
import os
import random

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
OAK_SCRIPT = os.environ.get("OAK_SCRIPT") or os.path.join(HERE, "..", "oak", "build_oak.py")
_spec = importlib.util.spec_from_file_location("build_oak", OAK_SCRIPT)
bo = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(bo)
Shape, game_to_blender, game_matrix = bo.Shape, bo.game_to_blender, bo.game_matrix

OUT = os.environ.get("CREATURES_OUT") or HERE
RENDERS = os.environ.get("CREATURES_RENDERS") or os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", "..", "..", "docs", "art", "creatures"))

# The creature colours go after the oak ones, so every oak colour keeps its cell in the palette.
bo.COLOURS.update({
    "bone": (0.90, 0.87, 0.78), "bone_shade": (0.72, 0.68, 0.60), "glow": (0.45, 0.88, 1.00),
    "rag": (0.30, 0.27, 0.33), "rag_light": (0.43, 0.39, 0.46), "feather": (0.19, 0.17, 0.21),
    "eel": (0.22, 0.35, 0.29), "eel_belly": (0.63, 0.67, 0.52), "weed": (0.27, 0.47, 0.22),
    "mud": (0.36, 0.30, 0.22), "plate": (0.40, 0.43, 0.48), "plate_light": (0.60, 0.63, 0.68), "beak": (0.80, 0.62, 0.30),
    # The golem (9 Nov): rough grey rock, darker cracks, moss in them, one dull amber glow.
    "rock": (0.52, 0.51, 0.48), "rock_dark": (0.36, 0.35, 0.34), "moss": (0.33, 0.49, 0.20), "glow_amber": (0.86, 0.56, 0.20),
    # The necromancer (10 Nov): a dark violet robe with a paler trim.
    "robe": (0.20, 0.14, 0.26), "robe_trim": (0.46, 0.31, 0.56),
})


def palette():
    size = bo.CELL * bo.GRID
    names = list(bo.COLOURS)
    px = [0.0] * (size * size * 4)
    for y in range(size):
        for x in range(size):
            i = x // bo.CELL + y // bo.CELL * bo.GRID
            c = bo.COLOURS[names[i]] if i < len(names) else (1.0, 0.0, 1.0)
            px[(y * size + x) * 4:(y * size + x) * 4 + 4] = [c[0], c[1], c[2], 1.0]
    img = bpy.data.images.new("creature_palette", size, size, alpha=False)
    img.pixels = px
    img.filepath_raw = os.path.join(OUT, "creature_palette.png")
    img.file_format = "PNG"
    img.save()
    return img


# ---- shared limbs. Every limb part hangs from its joint along -y at rest; rx swings it (negative forward), and a knee or
# elbow is a child part at the end of the one above it.

def limb(name, long, r, colour, end=None):
    s = Shape(name)
    s.cyl((0.0, 0.0, 0.0), (0.0, -long, 0.0), r, colour, sides=6, chamfer=0.0)
    s.lump((0.0, 0.0, 0.0), r * 1.5, (1.0, 1.0, 1.0), colour, random.Random(len(name)))
    if end == "foot":
        s.box((0.0, -long + 0.035, 0.05), (r * 2.6, 0.07, 0.2), colour, chamfer=0.015)
    elif end == "hand":
        s.lump((0.0, -long, 0.0), r * 1.6, (1.0, 1.2, 1.0), colour, random.Random(len(name) + 1))
    return s


def legs(p, hip_y, hip_x, thigh, shin, r, colour, foot_colour=None):
    shapes, piv, kids = [], {}, {}
    for side, sign in (("l", -1.0), ("r", 1.0)):
        shapes.append(limb(f"{p}_thigh_{side}", thigh, r, colour))
        sh = limb(f"{p}_shin_{side}", shin, r * 0.9, colour)
        sh.box((0.0, -shin + 0.035, 0.05), (r * 2.8, 0.07, 0.22), foot_colour or colour, chamfer=0.015)   # the foot, sole on the ground
        shapes.append(sh)
        piv[f"{p}_thigh_{side}"] = (sign * hip_x, hip_y, 0.0)
        piv[f"{p}_shin_{side}"] = (sign * hip_x, hip_y - thigh, 0.0)
        kids[f"{p}_shin_{side}"] = f"{p}_thigh_{side}"
    return shapes, piv, kids


def fin(s, outline, t, colour):
    """A thin plate standing in the yz plane along the body: outline points (z, y) in order, t half its thickness."""
    n = len(outline)
    verts = [(-t, y, z) for z, y in outline] + [(t, y, z) for z, y in outline]
    faces = [tuple(range(n)), tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)]
    s.add(verts, faces, colour)


def skull(s, c, r, eyes=True, jaw=True):
    s.lump(c, r, (0.9, 1.0, 1.1), "bone", random.Random(int(r * 1000)))
    if jaw:
        s.box((c[0], c[1] - r * 0.75, c[2] + r * 0.35), (r * 1.1, r * 0.35, r * 0.9), "bone_shade", chamfer=0.01)
    if eyes:
        for sign in (-1.0, 1.0):
            s.lump((c[0] + sign * r * 0.38, c[1] + r * 0.05, c[2] + r * 0.85), r * 0.2, (1.0, 1.0, 0.5), "glow", random.Random(3))


def ribs(s, c, wide, high, deep, n, colour="bone"):
    s.cyl((c[0], c[1] - high / 2, c[2] - deep * 0.45), (c[0], c[1] + high / 2, c[2] - deep * 0.45), 0.035, colour, sides=6, chamfer=0.0)
    for k in range(n):
        y = c[1] + high / 2 - (k + 0.5) * high / n
        w = wide * (0.75 + 0.25 * math.sin(math.pi * (k + 0.5) / n))
        pts = []
        for j in range(9):
            a = math.pi * j / 8
            pts.append((c[0] + math.cos(a) * w / 2, y, c[2] - deep * 0.45 + math.sin(a) * deep))
        for a, b in zip(pts, pts[1:]):
            s.beam(a, b, 0.022, colour)


# ---- the drowned: a wading walker, hunched, weed in its rags, long arms

def build_drowned():
    p = "drowned"
    hip = 0.9
    hips = Shape(p + "_hips")      # the root: the pelvis. World moves it along the path and bobs it; everything hangs from it
    hips.box((0.0, 0.0, 0.0), (0.36, 0.14, 0.22), "bone", chamfer=0.02)
    for z0 in (0.1, -0.13):   # a sodden loincloth, a flap in front and one behind
        hips.prism([(-0.2, 0.06), (0.2, 0.06), (0.22, -0.3), (0.08, -0.22), (-0.04, -0.34), (-0.21, -0.26)], z0, z0 + 0.03, "rag")
    torso = Shape(p + "_torso")    # the spine at the waist: tilt it about local x (positive leans forward)
    torso.lathe((0.0, 0.0, 0.0), (0.0, 0.18, 0.04), [(0, 0.08), (1, 0.08)], "bone_shade", sides=6)
    ribs(torso, (0.0, 0.4, 0.1), 0.44, 0.42, 0.3, 5)
    torso.prism([(-0.27, 0.62), (0.27, 0.62), (0.3, 0.28), (0.12, 0.2), (-0.06, 0.3), (-0.3, 0.22)], -0.02, 0.04, "rag")   # a rag over the back
    for x, y, z in ((-0.2, 0.5, 0.18), (0.16, 0.3, 0.2), (0.24, 0.55, 0.05)):   # weed hanging off the ribs
        torso.beam((x, y, z), (x + 0.03, y - 0.28, z + 0.04), 0.03, "weed")
    head = Shape(p + "_head")      # at the neck: nod about x, turn about y
    head.cyl((0.0, 0.0, 0.0), (0.0, 0.1, 0.03), 0.04, "bone_shade", sides=6, chamfer=0.0)
    skull(head, (0.0, 0.2, 0.06), 0.15)
    head.beam((-0.1, 0.32, 0.0), (-0.16, 0.08, 0.05), 0.03, "weed")
    head.beam((0.08, 0.33, -0.02), (0.15, 0.12, 0.0), 0.03, "weed")
    shapes = [hips, torso, head]
    piv = {p + "_hips": (0.0, hip, 0.0), p + "_torso": (0.0, hip + 0.06, 0.0), p + "_head": (0.0, hip + 0.72, 0.16)}
    kids = {p + "_torso": p + "_hips", p + "_head": p + "_torso"}
    for side, sign in (("l", -1.0), ("r", 1.0)):
        shapes.append(limb(f"{p}_arm_{side}", 0.34, 0.045, "bone"))
        fa = limb(f"{p}_forearm_{side}", 0.36, 0.04, "bone", end="hand")
        for k in (-1, 0, 1):   # long claws
            fa.beam((k * 0.03, -0.38, 0.0), (k * 0.04, -0.47, 0.05), 0.016, "bone_shade")
        shapes.append(fa)
        piv[f"{p}_arm_{side}"] = (sign * 0.27, hip + 0.66, 0.12)
        piv[f"{p}_forearm_{side}"] = (sign * 0.27, hip + 0.32, 0.12)
        kids[f"{p}_arm_{side}"] = p + "_torso"
        kids[f"{p}_forearm_{side}"] = f"{p}_arm_{side}"
    ls, lp, lk = legs(p, hip - 0.02, 0.11, 0.44, 0.44, 0.045, "bone", "mud")
    for side in ("l", "r"):
        kids[f"{p}_thigh_{side}"] = p + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}


# ---- the bone archer: a skeleton in a hood with a quiver; the bow is the arrow tower's rig stood on end

ARCHER_HIP = 0.82
BOW_ARC, BOW_SPREAD = 0.62, math.radians(58)
BOW_TIP = (BOW_ARC * math.sin(BOW_SPREAD), BOW_ARC * (math.cos(BOW_SPREAD) - 1.0))   # (up, back) of the upper tip from the grip


def vbow_parts(p):
    """A bow standing up: two limbs pinned at the grip (the bow's origin), each with its half cord tied at its tip."""
    shapes = []
    for side, sign in (("u", 1.0), ("d", -1.0)):
        l = Shape(f"{p}_bow_limb_{side}")   # pinned at the grip: turn it about local x to bend it on the draw
        pts = [(0.0, sign * BOW_ARC * math.sin(a), BOW_ARC * (math.cos(a) - 1.0)) for a in (BOW_SPREAD * k / 6 for k in range(7))]
        for a, b in zip(pts, pts[1:]):
            l.beam(a, b, 0.028, "frame")
        l.lump(pts[-1], 0.03, (1.0, 1.0, 1.0), "bone", random.Random(5))
        c = Shape(f"{p}_bow_cord_{side}")   # tied at its limb's tip (its origin), running to the middle: point it at the nock, stretch along y
        c.cyl((0.0, 0.0, 0.0), (0.0, -sign * BOW_TIP[0], 0.0), 0.008, "rope", sides=6, chamfer=0.0)
        shapes += [l, c]
    a = Shape(p + "_arrow")        # child of the nock, its tail on the cord: rides the draw; flies off along local z on the loose
    a.cyl((0.0, 0.0, 0.0), (0.0, 0.0, 0.72), 0.012, "cut", sides=6, chamfer=0.0)
    a.lathe((0.0, 0.0, 0.7), (0.0, 0.0, 0.8), [(0, 0.03), (1, 0)], "iron", sides=6, smooth=False)
    a.box((0.0, 0.0, 0.07), (0.005, 0.05, 0.1), "rag_light", chamfer=0.0)
    return shapes + [a]


def vbow_draw(p, pull):
    """The bow drawn by pull: the nock back along -z, each limb bent at the grip just enough that its half cord, which
    does not stretch, still reaches the nock; each half cord pointed from its tip at the nock."""
    up, back = BOW_TIP
    nock = Vector((0.0, back - pull))          # (y, z) in the bow's frame
    best = 0.0
    for k in range(0, 900):
        th = -math.radians(k * 0.05)           # the upper limb bends back: negative about x
        c, s = math.cos(th), math.sin(th)
        tip = Vector((up * c - back * s, up * s + back * c))
        best = th
        if (nock - tip).length <= up:
            break
    c, s = math.cos(best), math.sin(best)
    tip = Vector((up * c - back * s, up * s + back * c))
    d = nock - tip
    alpha = math.atan2(-d.y, -d.x)             # the upper cord runs along -y at rest; turned by alpha about x it runs along d
    phi = alpha - best
    return {p + "_bow_nock": [("move", (0.0, 0.0, -pull))],
            p + "_bow_limb_u": [("rx", math.degrees(best))], p + "_bow_limb_d": [("rx", -math.degrees(best))],
            p + "_bow_cord_u": [("rx", math.degrees(phi)), ("sy", d.length / up)],
            p + "_bow_cord_d": [("rx", -math.degrees(phi)), ("sy", d.length / up)]}


def build_bone_archer():
    p = "bone_archer"
    hip = ARCHER_HIP
    hips = Shape(p + "_hips")
    hips.box((0.0, 0.0, 0.0), (0.3, 0.12, 0.18), "bone", chamfer=0.02)
    torso = Shape(p + "_torso")
    torso.cyl((0.0, 0.0, 0.0), (0.0, 0.2, 0.0), 0.04, "bone_shade", sides=6, chamfer=0.0)
    ribs(torso, (0.0, 0.38, 0.06), 0.34, 0.34, 0.22, 5)
    torso.prism([(-0.24, 0.58), (0.24, 0.58), (0.26, 0.05), (0.0, -0.08), (-0.26, 0.05)], -0.1, -0.06, "rag")   # a cloak down the back
    torso.cyl((0.12, 0.2, -0.14), (-0.06, 0.62, -0.14), 0.07, "peg", sides=8, chamfer=0.01)   # the quiver, slung across the back
    for dx in (-0.02, 0.03):
        torso.cyl((-0.06 + dx, 0.6, -0.14), (-0.1 + dx, 0.74, -0.14), 0.01, "cut", sides=6, chamfer=0.0)
    head = Shape(p + "_head")
    head.cyl((0.0, 0.0, 0.0), (0.0, 0.08, 0.0), 0.035, "bone_shade", sides=6, chamfer=0.0)
    skull(head, (0.0, 0.17, 0.03), 0.12)
    head.lathe((0.0, 0.06, -0.04), (0.0, 0.36, 0.0), [(0, 0.17), (0.6, 0.15), (1, 0.02)], "rag", sides=8, smooth=False)   # the hood
    shapes = [hips, torso, head]
    piv = {p + "_hips": (0.0, hip, 0.0), p + "_torso": (0.0, hip + 0.05, 0.0), p + "_head": (0.0, hip + 0.62, 0.04)}
    kids = {p + "_torso": p + "_hips", p + "_head": p + "_torso"}
    # The bow arm (left) is raised forward at rest, the bow upright in its hand: an archer at the ready.
    arm_l = Shape(p + "_arm_l")    # the left shoulder: swing it about x and y to aim the bow
    arm_l.cyl((0.0, 0.0, 0.0), (0.0, -0.04, 0.27), 0.035, "bone", sides=6, chamfer=0.0)
    arm_l.lump((0.0, 0.0, 0.0), 0.05, (1.0, 1.0, 1.0), "bone", random.Random(7))
    fore_l = Shape(p + "_forearm_l")   # the left elbow, the bow in its hand
    fore_l.cyl((0.0, 0.0, 0.0), (0.0, 0.0, 0.26), 0.03, "bone", sides=6, chamfer=0.0)
    fore_l.lump((0.0, 0.0, 0.27), 0.045, (1.0, 1.0, 1.0), "bone", random.Random(8))
    bow = Shape(p + "_bow")        # the grip in the left hand: the bow stands up, shooting along +z
    bow.box((0.0, 0.0, 0.0), (0.05, 0.12, 0.05), "peg", chamfer=0.008)
    shapes += [arm_l, fore_l, bow] + vbow_parts(p)
    shoulder_l = (-0.2, hip + 0.52, 0.02)
    elbow_l = (shoulder_l[0], shoulder_l[1] - 0.04, shoulder_l[2] + 0.27)
    grip = (elbow_l[0], elbow_l[1], elbow_l[2] + 0.27)
    up, back = BOW_TIP
    piv.update({p + "_arm_l": shoulder_l, p + "_forearm_l": elbow_l, p + "_bow": grip,
                p + "_bow_limb_u": grip, p + "_bow_limb_d": grip,
                p + "_bow_cord_u": (grip[0], grip[1] + up, grip[2] + back), p + "_bow_cord_d": (grip[0], grip[1] - up, grip[2] + back),
                p + "_bow_nock": (grip[0], grip[1], grip[2] + back), p + "_arrow": (grip[0], grip[1], grip[2] + back)})
    kids.update({p + "_arm_l": p + "_torso", p + "_forearm_l": p + "_arm_l", p + "_bow": p + "_forearm_l",
                 p + "_bow_limb_u": p + "_bow", p + "_bow_limb_d": p + "_bow", p + "_bow_cord_u": p + "_bow_limb_u",
                 p + "_bow_cord_d": p + "_bow_limb_d", p + "_bow_nock": p + "_bow", p + "_arrow": p + "_bow_nock"})
    shapes.append(limb(p + "_arm_r", 0.28, 0.035, "bone"))       # the right shoulder: it reaches for the cord
    shapes.append(limb(p + "_forearm_r", 0.27, 0.03, "bone", end="hand"))
    piv.update({p + "_arm_r": (0.2, hip + 0.52, 0.02), p + "_forearm_r": (0.2, hip + 0.24, 0.02)})
    kids.update({p + "_arm_r": p + "_torso", p + "_forearm_r": p + "_arm_r"})
    ls, lp, lk = legs(p, hip - 0.02, 0.1, 0.4, 0.4, 0.038, "bone")
    for side in ("l", "r"):
        kids[f"{p}_thigh_{side}"] = p + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}, {p + "_bow_nock": p + "_bow"}


# ---- the shield husk: a hulk in plate, a tower shield on the left arm held in front, a mace in the right

def build_shield_husk():
    p = "shield_husk"
    hip = 1.0
    hips = Shape(p + "_hips")
    hips.box((0.0, 0.0, 0.0), (0.5, 0.2, 0.32), "plate", chamfer=0.03)
    hips.prism([(-0.3, 0.0), (0.3, 0.0), (0.32, -0.34), (-0.32, -0.34)], 0.12, 0.17, "rag")   # a tabard flap
    torso = Shape(p + "_torso")
    torso.lathe((0.0, 0.05, 0.0), (0.0, 0.66, 0.0), [(0, 0.22), (0.4, 0.33), (0.8, 0.34), (1, 0.24)], "plate", sides=10)
    torso.lathe((0.0, 0.3, 0.0), (0.0, 0.36, 0.0), [(0, 0.335), (1, 0.335)], "plate_light", sides=10, smooth=False)
    for sign in (-1.0, 1.0):   # pauldrons
        torso.lump((sign * 0.34, 0.6, 0.0), 0.16, (1.1, 0.8, 1.0), "plate_light", random.Random(11))
    head = Shape(p + "_head")
    head.lathe((0.0, 0.0, 0.0), (0.0, 0.34, 0.0), [(0, 0.14), (0.5, 0.16), (0.85, 0.15), (1, 0.05)], "plate", sides=10)
    head.box((0.0, 0.17, 0.15), (0.2, 0.035, 0.03), "glow", chamfer=0.0)   # the eyes behind the visor slit
    shapes = [hips, torso, head]
    piv = {p + "_hips": (0.0, hip, 0.0), p + "_torso": (0.0, hip + 0.08, 0.0), p + "_head": (0.0, hip + 0.76, 0.02)}
    kids = {p + "_torso": p + "_hips", p + "_head": p + "_torso"}
    arm_l = Shape(p + "_arm_l")    # the left shoulder, the elbow set: upper arm down, forearm forward holding the shield
    arm_l.cyl((0.0, 0.0, 0.0), (0.0, -0.3, 0.06), 0.07, "plate", sides=8, chamfer=0.0)
    arm_l.cyl((0.0, -0.3, 0.06), (0.04, -0.32, 0.4), 0.065, "plate", sides=8, chamfer=0.0)
    arm_l.lump((0.0, -0.3, 0.06), 0.08, (1.0, 1.0, 1.0), "plate_light", random.Random(12))
    shield = Shape(p + "_shield")  # the grip in the left hand: a tower shield in front of the body, its face to +z
    shield.box((0.22, -0.1, 0.06), (0.86, 1.25, 0.08), "frame", chamfer=0.02)
    for y in (-0.6, 0.4):
        shield.box((0.22, y, 0.11), (0.88, 0.07, 0.03), "iron_dark", chamfer=0.0)
    shield.lathe((0.22, -0.1, 0.1), (0.22, -0.1, 0.18), [(0, 0.12), (1, 0.04)], "iron", sides=8, smooth=False)   # the boss
    shield.box((0.0, 0.0, -0.01), (0.06, 0.14, 0.05), "iron_dark", chamfer=0.0)   # the handle in the fist
    arm_r = Shape(p + "_arm_r")    # the right shoulder, the mace arm hanging: swing it about x to strike
    arm_r.cyl((0.0, 0.0, 0.0), (0.0, -0.62, 0.0), 0.065, "plate", sides=8, chamfer=0.0)
    arm_r.lump((0.0, -0.32, 0.0), 0.08, (1.0, 1.0, 1.0), "plate_light", random.Random(13))
    arm_r.lump((0.0, -0.66, 0.0), 0.08, (1.0, 1.0, 1.0), "plate", random.Random(14))
    mace = Shape(p + "_mace")      # the grip in the right fist: the haft runs forward, the head at the far end
    head_at = (0.0, -0.4, 0.42)   # the haft slants down and forward from the fist, the head low in front
    mace.cyl((0.0, 0.06, -0.06), head_at, 0.03, "peg", sides=6, chamfer=0.0)
    mace.lump(head_at, 0.13, (1.0, 1.0, 1.0), "iron_dark", random.Random(15))
    for a in range(6):
        t = 2 * math.pi * a / 6
        mace.lathe(head_at, (head_at[0] + 0.17 * math.cos(t), head_at[1] + 0.17 * math.sin(t), head_at[2]), [(0, 0.04), (1, 0)], "iron", sides=4, smooth=False)
    shapes += [arm_l, shield, arm_r, mace]
    sh_l, sh_r = (-0.38, hip + 0.62, 0.0), (0.38, hip + 0.62, 0.0)
    piv.update({p + "_arm_l": sh_l, p + "_shield": (sh_l[0] + 0.04, sh_l[1] - 0.32, sh_l[2] + 0.44),
                p + "_arm_r": sh_r, p + "_mace": (sh_r[0], sh_r[1] - 0.66, sh_r[2])})
    kids.update({p + "_arm_l": p + "_torso", p + "_shield": p + "_arm_l", p + "_arm_r": p + "_torso", p + "_mace": p + "_arm_r"})
    ls, lp, lk = legs(p, hip - 0.04, 0.15, 0.48, 0.48, 0.07, "plate", "iron_dark")
    for side in ("l", "r"):
        kids[f"{p}_thigh_{side}"] = p + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}



# ---- the golem (9 Nov, ring 3 breaker): a hulking stack of rough rock blocks with moss in the cracks, short thick legs,
# long arms whose fists reach the ground, a small head sunk between the shoulders with one dull amber eye
# (golem_head_glow). About 2 m tall. Parts and joints as the drowned: hips, torso, head, arm and forearm, thigh and shin.

def rock_block(s, c, size, rng, colour="rock"):
    """A rough block: a box turned a little about y, a few lumps to break its edges."""
    s.box(c, size, colour, chamfer=0.04, turn=rng.uniform(-0.25, 0.25))
    for _ in range(2):
        d = (rng.uniform(-0.4, 0.4) * size[0], rng.uniform(-0.3, 0.3) * size[1], rng.uniform(-0.4, 0.4) * size[2])
        s.lump((c[0] + d[0], c[1] + d[1], c[2] + d[2]), min(size) * 0.42, (1.0, 0.8, 1.0), colour, rng)


def moss(s, c, r, rng):
    s.lump(c, r, (1.3, 0.45, 1.3), "moss", rng)


def build_golem():
    p = "golem"
    rng = random.Random(77)
    hip = 0.72
    hips = Shape(p + "_hips")
    rock_block(hips, (0.0, 0.0, 0.0), (0.78, 0.3, 0.5), rng, "rock_dark")
    torso = Shape(p + "_torso")    # leaning forward a little, the chest wider than the belly
    rock_block(torso, (0.0, 0.3, 0.02), (0.72, 0.42, 0.5), rng)
    rock_block(torso, (0.0, 0.72, 0.08), (1.0, 0.5, 0.62), rng)
    rock_block(torso, (0.0, 1.08, 0.12), (1.08, 0.36, 0.6), rng, "rock_dark")
    for sign in (-1.0, 1.0):       # the shoulder boulders
        torso.lump((sign * 0.56, 1.02, 0.08), 0.27, (1.0, 0.9, 1.0), "rock", rng)
        moss(torso, (sign * 0.5, 1.24, 0.08), 0.12, rng)
    for c in ((0.18, 0.52, 0.33), (-0.24, 0.92, 0.39), (0.05, 0.98, 0.4), (-0.3, 0.5, 0.26)):   # moss in the cracks, front
        moss(torso, c, 0.1, rng)
    moss(torso, (0.1, 0.88, -0.24), 0.14, rng)
    head = Shape(p + "_head")      # small, sunk between the shoulders, jutting forward
    rock_block(head, (0.0, 0.1, 0.04), (0.34, 0.26, 0.32), rng)
    head.box((0.0, 0.2, 0.06), (0.4, 0.07, 0.36), "rock_dark", chamfer=0.02)   # the heavy brow
    head.lump((0.0, 0.1, 0.21), 0.065, (1.3, 0.75, 0.5), "glow_amber", random.Random(5))   # the one eye
    moss(head, (0.08, 0.26, -0.02), 0.08, rng)
    shapes = [hips, torso, head]
    piv = {p + "_hips": (0.0, hip, 0.0), p + "_torso": (0.0, hip + 0.1, 0.0), p + "_head": (0.0, hip + 1.2, 0.22)}
    kids = {p + "_torso": p + "_hips", p + "_head": p + "_torso"}
    upper, fore = 0.74, 0.8
    for side, sign in (("l", -1.0), ("r", 1.0)):
        arm = Shape(f"{p}_arm_{side}")
        arm.lump((0.0, -0.05, 0.0), 0.2, (1.0, 1.0, 1.0), "rock", rng)
        rock_block(arm, (0.0, -upper * 0.55, 0.0), (0.26, upper * 0.8, 0.26), rng)
        fa = Shape(f"{p}_forearm_{side}")
        fa.lump((0.0, 0.0, 0.0), 0.17, (1.0, 1.0, 1.0), "rock", rng)   # the elbow
        rock_block(fa, (0.0, -fore * 0.45, 0.0), (0.3, fore * 0.75, 0.3), rng, "rock_dark")
        fa.lump((0.0, -fore, 0.02), 0.2, (1.05, 0.95, 1.1), "rock", rng)   # the fist, near the ground
        moss(fa, (sign * 0.1, -fore * 0.3, 0.12), 0.07, rng)
        shapes += [arm, fa]
        sh = (sign * 0.62, hip + 1.08, 0.08)
        piv[f"{p}_arm_{side}"] = sh
        piv[f"{p}_forearm_{side}"] = (sh[0], sh[1] - upper, sh[2])
        kids[f"{p}_arm_{side}"] = p + "_torso"
        kids[f"{p}_forearm_{side}"] = f"{p}_arm_{side}"
    ls, lp, lk = legs(p, hip - 0.05, 0.25, 0.34, 0.33, 0.15, "rock", "rock_dark")
    for side in ("l", "r"):
        kids[f"{p}_thigh_{side}"] = p + "_hips"
    for sh in ls:   # thick blocky legs over the round limb
        rock_block(sh, (0.0, -0.17, 0.0), (0.32, 0.28, 0.32), rng, "rock" if "thigh" in sh.name else "rock_dark")
    return shapes + ls, {**piv, **lp}, {**kids, **lk}


# ---- the necromancer (10 Nov, boss): a tall robed skeleton in a hood, a long staff with a skull and a glowing stone. It
# walks slowly (bony feet under the robe hem), swings the staff at what stands in reach, and raises the dead: both arms up,
# a circle on the ground (the circle is world's, drawn here only in the picture). Parts as the drowned plus the staff.

def build_necromancer():
    p = "necromancer"
    rng = random.Random(81)
    hip = 0.98
    hips = Shape(p + "_hips")      # the robe's skirt, hem a hand above the ground
    hips.lathe((0.0, 0.05, 0.0), (0.0, -0.82, 0.0), [(0, 0.27), (0.5, 0.36), (1, 0.48)], "robe", sides=10)
    hips.lathe((0.0, -0.78, 0.0), (0.0, -0.84, 0.0), [(0, 0.485), (1, 0.485)], "robe_trim", sides=10, smooth=False)
    torso = Shape(p + "_torso")
    torso.lathe((0.0, 0.0, 0.0), (0.0, 0.72, 0.0), [(0, 0.26), (0.6, 0.3), (1, 0.2)], "robe", sides=10)
    torso.box((0.0, 0.36, 0.25), (0.08, 0.6, 0.06), "robe_trim", chamfer=0.01)    # the trim down the front
    for sign in (-1.0, 1.0):       # the mantle over the shoulders
        torso.lump((sign * 0.3, 0.66, 0.0), 0.17, (1.1, 0.75, 1.0), "robe_trim", rng)
    ribs(torso, (0.0, 0.42, 0.12), 0.3, 0.3, 0.16, 3)                             # ribs showing through the open robe
    head = Shape(p + "_head")
    skull(head, (0.0, 0.14, 0.05), 0.15)
    head.lathe((0.0, -0.04, -0.06), (0.0, 0.42, -0.06), [(0, 0.24), (0.55, 0.25), (1, 0.03)], "robe", sides=10)   # the hood
    shapes = [hips, torso, head]
    piv = {p + "_hips": (0.0, hip, 0.0), p + "_torso": (0.0, hip + 0.04, 0.0), p + "_head": (0.0, hip + 0.76, 0.04)}
    kids = {p + "_torso": p + "_hips", p + "_head": p + "_torso"}
    upper, fore = 0.36, 0.36
    for side, sign in (("l", -1.0), ("r", 1.0)):
        arm = Shape(f"{p}_arm_{side}")
        arm.lathe((0.0, 0.0, 0.0), (0.0, -upper, 0.0), [(0, 0.09), (1, 0.1)], "robe", sides=8)
        fa = Shape(f"{p}_forearm_{side}")
        fa.lathe((0.0, 0.0, 0.0), (0.0, -fore * 0.75, 0.0), [(0, 0.1), (1, 0.15)], "robe", sides=8)   # the wide sleeve
        fa.cyl((0.0, -fore * 0.6, 0.0), (0.0, -fore, 0.0), 0.025, "bone", sides=6, chamfer=0.0)       # the bony wrist
        fa.lump((0.0, -fore - 0.03, 0.0), 0.055, (1.0, 1.3, 0.8), "bone", rng)                        # the hand
        shapes += [arm, fa]
        sh = (sign * 0.36, hip + 0.66, 0.0)
        piv[f"{p}_arm_{side}"] = sh
        piv[f"{p}_forearm_{side}"] = (sh[0], sh[1] - upper, sh[2])
        kids[f"{p}_arm_{side}"] = p + "_torso"
        kids[f"{p}_forearm_{side}"] = f"{p}_arm_{side}"
    staff = Shape(p + "_staff")    # held in the right hand, upright at rest, the head well above the hood
    staff.cyl((0.0, -0.75, 0.0), (0.0, 1.1, 0.0), 0.03, "bark", sides=6, chamfer=0.0)
    staff.lump((0.0, 1.06, 0.0), 0.06, (1.6, 0.5, 1.6), "bark", rng)
    skull(staff, (0.0, 1.17, 0.03), 0.075, jaw=False)
    staff.lump((0.0, 1.31, 0.0), 0.06, (1.0, 1.4, 1.0), "glow", random.Random(4))   # the stone over the skull
    shapes.append(staff)
    piv[p + "_staff"] = (0.36, hip + 0.66 - upper - fore - 0.03, 0.0)
    kids[p + "_staff"] = p + "_forearm_r"
    ls, lp, lk = legs(p, hip - 0.04, 0.12, 0.47, 0.47, 0.04, "bone", "bone")
    for side in ("l", "r"):
        kids[f"{p}_thigh_{side}"] = p + "_hips"
    return shapes + ls, {**piv, **lp}, {**kids, **lk}

# ---- the carrion kite: a flyer, ragged wings flapping at the shoulder, talons that grab items off a belt

def build_carrion_kite():
    p = "carrion_kite"
    body = Shape(p + "_body")      # the root, the bird's middle: world flies it and pitches it into the dive
    body.lump((0.0, 0.0, 0.0), 0.2, (0.9, 0.8, 1.6), "feather", random.Random(21))
    ribs(body, (0.0, -0.02, 0.05), 0.24, 0.16, 0.2, 4)
    body.lump((0.0, 0.04, 0.28), 0.1, (0.9, 0.9, 1.2), "rag_light", random.Random(22))   # the ruff at the neck
    head = Shape(p + "_head")      # at the neck: turn about y, nod about x
    skull(head, (0.0, 0.03, 0.08), 0.09, jaw=False)
    head.lathe((0.0, 0.02, 0.14), (0.0, -0.05, 0.3), [(0, 0.045), (0.7, 0.03), (1, 0)], "beak", sides=6, smooth=False)
    shapes = [body, head]
    piv = {p + "_body": (0.0, 0.0, 0.0), p + "_head": (0.0, 0.06, 0.34)}
    kids = {p + "_head": p + "_body"}
    for side, sign in (("l", -1.0), ("r", 1.0)):
        w = Shape(f"{p}_wing_{side}")   # at the shoulder: flap about local z (the tip rises with rz of the same sign as x), fold back about y
        joints = [(0.0, 0.0, 0.0), (sign * 0.4, 0.04, 0.06), (sign * 0.88, 0.0, -0.08)]
        for a, b in zip(joints, joints[1:]):
            w.beam(a, b, 0.03, "bone")
        for k in range(7):   # the ragged flight feathers trailing back from the arm
            u = (k + 0.5) / 7
            x = sign * 0.88 * u
            z = 0.06 * math.sin(math.pi * u) - 0.08 * u
            long = 0.34 + 0.12 * math.sin(math.pi * u) - (0.08 if k % 2 else 0.0)
            w.box((x, -0.01, z - long / 2), (0.13, 0.015, long), "feather" if k % 3 else "rag", chamfer=0.0)
        w.box((sign * 0.2, 0.0, -0.06), (0.4, 0.012, 0.18), "rag_light", chamfer=0.0)   # the inner membrane
        shapes.append(w)
        piv[f"{p}_wing_{side}"] = (sign * 0.12, 0.06, 0.08)
        kids[f"{p}_wing_{side}"] = p + "_body"
    tail = Shape(p + "_tail")      # at the rump: fan, tilt about local x to steer the dive
    for k in range(5):
        a = math.radians(-30 + k * 15)
        tail.box((math.sin(a) * 0.14, 0.0, -math.cos(a) * 0.14), (0.07, 0.015, 0.28), "feather", chamfer=0.0, turn=a)
    talons = Shape(p + "_talons")  # under the body: tucked back in flight, swing forward about x to grab
    for sign in (-1.0, 1.0):
        talons.cyl((sign * 0.06, 0.0, 0.0), (sign * 0.06, -0.18, -0.04), 0.02, "bone", sides=6, chamfer=0.0)
        for dz in (-0.04, 0.0, 0.05):
            talons.beam((sign * 0.06, -0.18, -0.04), (sign * 0.07, -0.24, -0.04 + dz * 1.6), 0.012, "beak")
    shapes += [tail, talons]
    piv.update({p + "_tail": (0.0, 0.02, -0.3), p + "_talons": (0.0, -0.1, 0.0)})
    kids.update({p + "_tail": p + "_body", p + "_talons": p + "_body"})
    return shapes, piv, kids


# ---- the mire eel: a long body of segments in a chain; a travelling wave down the chain swims it in S curves

EEL_SEGS, EEL_SEG = 7, 0.24


def build_mire_eel():
    p = "mire_eel"
    head = Shape(p + "_head")      # the root, at the back of the skull: world swims it; the chain follows behind
    head.lump((0.0, 0.02, 0.1), 0.14, (0.85, 0.7, 1.3), "eel", random.Random(31))
    head.lump((0.0, -0.04, 0.12), 0.11, (0.8, 0.45, 1.2), "eel_belly", random.Random(32))
    for sign in (-1.0, 1.0):
        head.lump((sign * 0.08, 0.08, 0.18), 0.03, (1.0, 1.0, 1.0), "glow", random.Random(33))
        head.lathe((sign * 0.07, 0.06, 0.0), (sign * 0.12, 0.2, -0.08), [(0, 0.025), (1, 0)], "bone", sides=4, smooth=False)   # horns
    jaw = Shape(p + "_jaw")        # the lower jaw at its hinge: open it about local x (positive drops it)
    jaw.box((0.0, -0.02, 0.1), (0.16, 0.04, 0.22), "eel_belly", chamfer=0.01)
    for k in range(4):
        for sign in (-1.0, 1.0):
            jaw.lathe((sign * 0.06, 0.0, 0.04 + k * 0.05), (sign * 0.06, 0.05, 0.04 + k * 0.05), [(0, 0.012), (1, 0)], "bone", sides=4, smooth=False)
    shapes = [head, jaw]
    piv = {p + "_head": (0.0, 0.1, 0.9), p + "_jaw": (0.0, 0.04, 0.92)}
    kids = {p + "_jaw": p + "_head"}
    parent = p + "_head"
    for k in range(EEL_SEGS):
        s = Shape(f"{p}_seg_{k + 1}")   # hinged at its front end: turn it about local y; each one follows the one in front
        r = 0.11 * (1.0 - 0.1 * k)
        s.lathe((0.0, 0.0, 0.0), (0.0, 0.0, -EEL_SEG), [(0, r), (0.5, r * 1.05), (1, r * 0.92)], "eel", sides=8)
        s.box((0.0, -r * 0.55, -EEL_SEG / 2), (r * 1.3, r * 0.5, EEL_SEG * 0.9), "eel_belly", chamfer=0.01)
        fin(s, [(0.0, r * 0.8), (-EEL_SEG * 0.1, r * 1.6), (-EEL_SEG * 0.8, r * 1.3), (-EEL_SEG, r * 0.8)], 0.008, "bone")   # a ridge of fin spines
        if k == EEL_SEGS - 1:
            fin(s, [(-EEL_SEG, 0.0), (-EEL_SEG - 0.3, 0.16), (-EEL_SEG - 0.36, -0.1)], 0.01, "eel")   # the tail fin
        shapes.append(s)
        name = f"{p}_seg_{k + 1}"
        piv[name] = (0.0, 0.1, 0.9 - 0.04 - k * EEL_SEG)
        kids[name] = parent
        parent = name
    return shapes, piv, kids


# ---- poses: every move about the part's own joint, in the game's axes (see build_oak.game_matrix)

def gait(p, t, period, thigh, knee, arm, arms=("l", "r")):
    ph = 2 * math.pi * t / period
    pose = {f"{p}_thigh_l": [("rx", -thigh * math.sin(ph))], f"{p}_thigh_r": [("rx", thigh * math.sin(ph))],
            f"{p}_shin_l": [("rx", knee * max(0.0, math.cos(ph)))], f"{p}_shin_r": [("rx", knee * max(0.0, -math.cos(ph)))]}
    for side, sign in (("l", 1.0), ("r", -1.0)):
        if side in arms:
            pose[f"{p}_arm_{side}"] = [("rx", sign * arm * math.sin(ph))]
    return pose


def rmat(kind, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return Matrix({"rx": ((1, 0, 0), (0, c, -s), (0, s, c)), "ry": ((c, 0, s), (0, 1, 0), (-s, 0, c))}[kind])


def reach(shoulder, upper, fore, target):
    """The right arm's shoulder (ry then rx) and elbow (rx) that put its hand nearest the target, by a plain search."""
    best = None
    S, T = Vector(shoulder), Vector(target)
    for a in range(-150, 151, 3):
        Ra = rmat("ry", a)
        for b in range(-180, 61, 3):
            M = Ra @ rmat("rx", b)
            elbow = S + M @ Vector((0.0, -upper, 0.0))
            if (elbow - T).length > fore + 0.02:
                continue
            for e in range(-150, 1, 3):   # an elbow folds the forearm forward: negative about x
                hand = elbow + M @ rmat("rx", e) @ Vector((0.0, -fore, 0.0))
                d = (hand - T).length
                if best is None or d < best[0]:
                    best = (d, a, b, e)
    return best


def archer_draw(piv, pull):
    p = "bone_archer"
    pose = vbow_draw(p, pull)
    nock = Vector(piv[p + "_bow_nock"]) + Vector((0.0, 0.0, -pull))
    d, a, b, e = reach(piv[p + "_arm_r"], 0.28, 0.27, nock)
    pose[p + "_arm_r"] = [("ry", float(a)), ("rx", float(b))]
    pose[p + "_forearm_r"] = [("rx", float(e))]
    return pose, d


# ---- export and pictures

def split_glow(shapes, piv, kids):
    """Moves every glowing face (eyes, the visor slit) of a part into a small mesh of its own, <part>_glow, a child of the
    part at the same pivot, so world can light it alone (the toon material has one glow colour a model)."""
    out = []
    for sh in shapes:
        out.append(sh)
        if not any(c.startswith("glow") for c in sh.colour):
            continue
        g = Shape(sh.name + "_glow")
        index = {}
        keep_f, keep_c, keep_s = [], [], []
        for f, c, sm in zip(sh.f, sh.colour, sh.smooth):
            if not c.startswith("glow"):
                keep_f.append(f), keep_c.append(c), keep_s.append(sm)
                continue
            for i in f:
                if i not in index:
                    index[i] = len(g.v)
                    g.v.append(sh.v[i])
            g.f.append(tuple(index[i] for i in f))
            g.colour.append(c)
            g.smooth.append(sm)
        sh.f, sh.colour, sh.smooth = keep_f, keep_c, keep_s
        piv[g.name] = piv[sh.name]
        kids[g.name] = sh.name
        out.append(g)
    return out


def make(model, shapes, piv, kids, empties, mat):
    shapes = split_glow(shapes, piv, kids)
    obs = [s.object(mat) for s in shapes]
    for e in empties:
        ob = bpy.data.objects.new(e, None)
        ob.empty_display_size = 0.04
        bpy.context.scene.collection.objects.link(ob)
        obs.append(ob)
    by = {ob.name: ob for ob in obs}
    for ob in obs:
        ob.location = game_to_blender(piv[ob.name])
    for child, parent in kids.items():
        c, pa = by[child], by[parent]
        c.parent = pa
        c.matrix_parent_inverse = Matrix()
        c.location = Vector(game_to_blender(piv[child])) - Vector(game_to_blender(piv[parent]))
    bpy.context.view_layer.update()
    bo.export(os.path.join(OUT, model + ".glb"), obs)
    return obs


def pose_copies(obs, pose, holder, scene):
    copies = {}
    for ob in obs:
        c = ob.copy()
        c.hide_render = False
        scene.collection.objects.link(c)
        copies[ob] = c
    for ob, c in copies.items():
        c.parent = copies[ob.parent] if ob.parent in copies else holder
        if ob.name in pose:
            if ("hide",) in pose[ob.name]:
                c.hide_render = True
            c.matrix_basis = ob.matrix_basis @ game_matrix(pose[ob.name])
    return copies


def lowest(copies, prefix):
    bpy.context.view_layer.update()
    z = None
    for ob, c in copies.items():
        if c.type == "MESH" and ob.name.startswith(prefix) and ("_shin_" in ob.name):
            for v in c.data.vertices:
                w = (c.matrix_world @ v.co).z
                z = w if z is None else min(z, w)
    return z


def gap(copies, a_name, b_name, far_end):
    """Distance from the far end of a cord (its vertex farthest from its origin) to another part's origin."""
    bpy.context.view_layer.update()
    a = next(c for ob, c in copies.items() if ob.name == a_name)
    b = next(c for ob, c in copies.items() if ob.name == b_name)
    v = max(a.data.vertices, key=lambda v: v.co.length if far_end else -v.co.length)
    return ((a.matrix_world @ v.co) - b.matrix_world.translation).length


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(RENDERS, exist_ok=True)
    mat = bo.material("creature", palette())
    built = {
        "drowned": build_drowned() + ({},),
        "bone_archer": build_bone_archer(),
        "shield_husk": build_shield_husk() + ({},),
        "carrion_kite": build_carrion_kite() + ({},),
        "mire_eel": build_mire_eel() + ({},),
        "golem": build_golem() + ({},),
        "necromancer": build_necromancer() + ({},),
    }
    models, pivots = {}, {}
    for model, (shapes, piv, kids, empties) in built.items():
        models[model] = make(model, shapes, piv, kids, empties, mat)
        pivots[model] = piv

    scene = bpy.context.scene
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-600, -200, -0.002), (600, -200, -0.002), (600, 200, -0.002), (-600, 200, -0.002)], [], [(0, 1, 2, 3)])
    grass = bpy.data.materials.new("grass")
    grass.use_nodes = True
    grass.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.19, 0.42, 0.13, 1.0)
    ground.materials.append(grass)
    scene.collection.objects.link(bpy.data.objects.new("ground", ground))
    water = bpy.data.materials.new("water")
    water.use_nodes = True
    water.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.33, 0.55, 1.0)

    def pool(x0, x1, z0, z1, y):
        me = bpy.data.meshes.new("pool")
        a, b = game_to_blender((x0, y, z0)), game_to_blender((x1, y, z1))
        me.from_pydata([(a[0], a[1], y), (b[0], a[1], y), (b[0], b[1], y), (a[0], b[1], y)], [], [(0, 1, 2, 3)])
        me.materials.append(water)
        scene.collection.objects.link(bpy.data.objects.new("pool", me))

    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 1.6
    sun.angle = math.radians(8)
    s = bpy.data.objects.new("sun", sun)
    s.rotation_euler = (math.radians(50), math.radians(25), math.radians(-30))
    scene.collection.objects.link(s)
    world = bpy.data.worlds.new("world")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1.0, 1.0, 1.0, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.62
    scene.world = world
    cam_data = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cam_data)
    cam.rotation_mode = "QUATERNION"
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = 1800, 900
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    scene.render.engine = "BLENDER_EEVEE"
    cam_data.lens = 50
    for obs in models.values():
        for ob in obs:
            ob.hide_render = True

    # The strips: (file, model, [(label, pose)], gap between frames, height looked at, distance, pitch, yaw, plant feet,
    # water height or None). Walk frames are 0.3 s apart.
    T = {"drowned": 1.6, "bone_archer": 1.1, "shield_husk": 1.4, "golem": 2.0, "necromancer": 2.2}
    def walk(p, period, thigh, knee, arm, arms=("l", "r")):
        return [(f"walk {t:.1f} s", gait(p, t, period, thigh, knee, arm, arms)) for t in (0.0, 0.3, 0.6)]

    archer_piv = pivots["bone_archer"]
    drawn, reach_gap = archer_draw(archer_piv, 0.4)
    loosed, _ = archer_draw(archer_piv, 0.0)
    loosed = {k: v for k, v in loosed.items() if k.endswith("_arm_r") or k.endswith("_forearm_r")}
    loosed["bone_archer_arrow"] = [("move", (0.0, 0.0, 0.6))]
    print(f"archer: right hand {reach_gap * 100:.1f} cm from the nock when drawn")

    flap = lambda t: 34.0 * math.cos(2 * math.pi * t / 1.2)
    kite = "carrion_kite"
    def wings(deg, fold=0.0):
        return {f"{kite}_wing_l": [("ry", fold), ("rz", -deg)], f"{kite}_wing_r": [("ry", -fold), ("rz", deg)]}

    def swim(t, amp=24.0, period=1.2):
        pose = {}
        for k in range(EEL_SEGS):
            pose[f"mire_eel_seg_{k + 1}"] = [("ry", amp * math.sin(2 * math.pi * t / period - k * 0.9))]
        return pose

    strips = [
        ("creature_drowned", "drowned", [("rest", {})] + walk("drowned", T["drowned"], 22.0, 40.0, 14.0) + [
            ("arms up", {"drowned_torso": [("rx", -12.0)], "drowned_arm_l": [("rx", -165.0)], "drowned_arm_r": [("rx", -165.0)],
                         "drowned_forearm_l": [("rx", -20.0)], "drowned_forearm_r": [("rx", -20.0)]}),
            ("slam", {"drowned_torso": [("rx", 28.0)], "drowned_arm_l": [("rx", -70.0)], "drowned_arm_r": [("rx", -70.0)],
                      "drowned_forearm_l": [("rx", -10.0)], "drowned_forearm_r": [("rx", -10.0)]})], 1.6, 0.9, 7.0, 8.0, 90.0, True, 0.35),
        ("creature_bone_archer", "bone_archer", [("rest", {})] + walk("bone_archer", T["bone_archer"], 26.0, 45.0, 16.0, ("r",)) + [
            ("drawn", drawn), ("loosed", loosed)], 1.5, 0.95, 6.6, 8.0, 90.0, True, None),
        ("creature_shield_husk", "shield_husk", [("rest", {})] + walk("shield_husk", T["shield_husk"], 18.0, 34.0, 0.0, ()) + [
            ("mace up", {"shield_husk_arm_r": [("rx", -170.0)], "shield_husk_mace": [("rx", -40.0)]}),
            ("strike", {"shield_husk_arm_r": [("rx", -60.0)], "shield_husk_mace": [("rx", 20.0)], "shield_husk_torso": [("rx", 12.0)]})],
         1.9, 1.1, 8.2, 12.0, 125.0, True, None),
        ("creature_carrion_kite", "carrion_kite", [("glide", wings(6.0))] + [(f"flap {t:.1f} s", wings(flap(t))) for t in (0.0, 0.3, 0.6)] + [
            ("dive", {f"{kite}_body": [("rx", 50.0)], **wings(30.0, 55.0), f"{kite}_talons": [("rx", -75.0)], f"{kite}_tail": [("rx", -20.0)],
                      f"{kite}_head": [("rx", -25.0)]})], 2.2, 0.0, 7.5, 24.0, 35.0, False, None),
        ("creature_mire_eel", "mire_eel", [("rest", {})] + [(f"swim {t:.1f} s", swim(t)) for t in (0.0, 0.3, 0.6)] + [
            ("bite", {**swim(0.15, 14.0), "mire_eel_head": [("rx", -16.0)], "mire_eel_jaw": [("rx", 38.0)],
                      "mire_eel_seg_1": [("rx", 16.0), ("ry", 14.0 * math.sin(2 * math.pi * 0.15 / 1.2))]})], 2.4, 0.15, 7.0, 40.0, 30.0, False, 0.08),
    ]
    strips.append(("creature_golem", "golem", [("rest", {})] + walk("golem", T["golem"], 16.0, 26.0, 18.0) + [
        ("fists up", {"golem_torso": [("rx", -10.0)], "golem_arm_l": [("rx", -150.0)], "golem_arm_r": [("rx", -150.0)],
                      "golem_forearm_l": [("rx", -30.0)], "golem_forearm_r": [("rx", -30.0)]}),
        ("smash", {"golem_torso": [("rx", 25.0)], "golem_arm_l": [("rx", -60.0)], "golem_arm_r": [("rx", -60.0)],
                   "golem_forearm_l": [("rx", -10.0)], "golem_forearm_r": [("rx", -10.0)]})], 2.4, 1.0, 9.0, 12.0, 125.0, True, None))
    def necro_walk():   # the robe hides the knees, so the body rocks side to side with each step and the free arm swings
        out = []
        for label, pose in walk("necromancer", T["necromancer"], 14.0, 24.0, 16.0, ("l",)):
            t = float(label.split()[1])
            pose["necromancer_hips"] = [("rz", 6.0 * math.sin(2 * math.pi * t / T["necromancer"]))]
            out.append((label, pose))
        return out

    strips.append(("creature_necromancer", "necromancer", [("rest", {})] + necro_walk() + [
        ("staff up", {"necromancer_arm_r": [("rx", -150.0)], "necromancer_forearm_r": [("rx", -20.0)], "necromancer_torso": [("rx", -6.0)],
                      "necromancer_staff": [("rx", 120.0)]}),   # the wrist turns the staff so its head leans back over the shoulder
        ("staff strike", {"necromancer_arm_r": [("rx", -55.0)], "necromancer_forearm_r": [("rx", -15.0)], "necromancer_staff": [("rx", 60.0)],
                          "necromancer_torso": [("rx", 14.0)]}),
        ("raise", {"necromancer_arm_l": [("rx", -165.0), ("rz", 18.0)], "necromancer_arm_r": [("rx", -165.0), ("rz", -18.0)],
                   "necromancer_forearm_l": [("rx", -10.0)], "necromancer_forearm_r": [("rx", -10.0)], "necromancer_torso": [("rx", -10.0)],
                   "necromancer_head": [("rx", -15.0)], "necromancer_staff": [("rx", 170.0)]})], 2.2, 1.2, 9.5, 12.0, 140.0, True, None))
    root_x = 0.0
    for k, (file, model, frames, step, high, far, pitch, yaw, plant, water_y) in enumerate(strips):
        base = root_x - k * 40.0
        made = []
        lift = 1.2 if model == "carrion_kite" else 0.0
        for i, (label, pose) in enumerate(frames):
            holder = bpy.data.objects.new(f"{file}_{i}", None)
            holder.location = game_to_blender((base + i * step, lift, 0.0))
            holder.rotation_euler = (0.0, 0.0, -math.radians(yaw))
            scene.collection.objects.link(holder)
            copies = pose_copies(models[model], pose, holder, scene)
            if plant:
                z = lowest(copies, model)
                holder.location.z -= z
            if model == "bone_archer" and label in ("rest", "drawn"):
                for side in ("u", "d"):
                    g = gap(copies, f"bone_archer_bow_cord_{side}", "bone_archer_bow_nock", True)
                    print(f"archer {label}: cord {side} ends {g * 100:.1f} cm from the nock")
            made += [holder] + list(copies.values())
            if model == "necromancer" and label == "raise":
                ring = Shape("raise_circle_picture")
                for k in range(24):
                    a0, a1 = 2 * math.pi * k / 24, 2 * math.pi * (k + 0.5) / 24
                    ring.beam((1.2 * math.cos(a0), 0.02, 1.2 * math.sin(a0)), (1.2 * math.cos(a1), 0.02, 1.2 * math.sin(a1)), 0.05, "glow")
                rob = ring.object(models[model][0].active_material)
                rob.location = holder.location
                made.append(rob)
        if water_y is not None:
            pool(base - 2.0, base + len(frames) * step + 1.0, -2.5, 2.5, water_y)
        bpy.context.view_layer.update()
        mid = base + step * (len(frames) - 1) / 2
        target = Vector(game_to_blender((mid, high + lift, 0.0)))
        a = math.radians(pitch)
        width = (len(frames) - 1) * step + 2.5
        cam.location = target + Vector((0.0, math.cos(a), math.sin(a))) * max(far, width * 1.45)
        cam.rotation_quaternion = (target - cam.location).to_track_quat("-Z", "Y")
        scene.render.filepath = os.path.join(RENDERS, file + ".png")
        bpy.ops.render.render(write_still=True)
        for ob in made:
            ob.hide_render = True

    # All five at rest in a row, from the game's camera (pitch 50), the eel in a strip of water.
    made = []
    for i, (model, lift) in enumerate((("drowned", 0.0), ("bone_archer", 0.0), ("shield_husk", 0.0), ("carrion_kite", 1.4), ("mire_eel", 0.0), ("golem", 0.0), ("necromancer", 0.0))):
        holder = bpy.data.objects.new(f"row_{model}", None)
        holder.location = game_to_blender((300.0 + i * 2.2, lift, 0.0))
        holder.rotation_euler = (0.0, 0.0, -math.radians(200.0))   # turned to face the camera
        scene.collection.objects.link(holder)
        made += [holder] + list(pose_copies(models[model], {}, holder, scene).values())
    pool(308.0, 310.8, -1.6, 1.6, 0.08)
    target = Vector(game_to_blender((305.5, 0.7, 0.0)))
    a = math.radians(50.0)
    cam.location = target + Vector((0.0, math.cos(a), math.sin(a))) * 17.5
    cam.rotation_quaternion = (target - cam.location).to_track_quat("-Z", "Y")
    scene.render.filepath = os.path.join(RENDERS, "wave2_creatures.png")
    bpy.ops.render.render(write_still=True)
    for ob in made:
        ob.hide_render = True

    # The golem alone from the game's camera (pitch 50), beside a shield husk for size.
    made = []
    for model, x in (("golem", 100.0), ("shield_husk", 101.6), ("necromancer", 103.2)):
        holder = bpy.data.objects.new(f"size_{model}", None)
        holder.location = game_to_blender((x, 0.0, 0.0))
        holder.rotation_euler = (0.0, 0.0, -math.radians(200.0))
        scene.collection.objects.link(holder)
        made += [holder] + list(pose_copies(models[model], {}, holder, scene).values())
    target = Vector(game_to_blender((101.6, 0.9, 0.0)))
    a = math.radians(50.0)
    cam.location = target + Vector((0.0, math.cos(a), math.sin(a))) * 8.0
    cam.rotation_quaternion = (target - cam.location).to_track_quat("-Z", "Y")
    scene.render.resolution_x, scene.render.resolution_y = 1200, 900
    scene.render.filepath = os.path.join(RENDERS, "creature_golem_game.png")
    bpy.ops.render.render(write_still=True)



main()
