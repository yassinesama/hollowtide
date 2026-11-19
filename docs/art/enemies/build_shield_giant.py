"""The shield husk reworked as a bone giant (feel, 19 Nov, Yassine through design: "a taller bone with shield ... raise his
shield up to trigger the protective field. Shield should be blue like their eyes", then "like a skeleton giant", taken as a
feeling, our own design). About 3.8 m to the horn tips, gaunt and broad shouldered, long forearms, big hands and feet, a
massive weathered skull with two swept horns and blue spikes, burning blue eyes, a blue glow in the ribcage, old hide and
chains hanging. In the left hand a tall bone framed shield whose face is the eyes' blue, glowing, with a skull and a rune.
To raise the dome it plants its feet and lifts the shield over its head with both hands.

Pictures only until he has judged them. Run headless:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/enemies/build_shield_giant.py
Pictures go to docs/playtest/2026-11-19-shield-giant/. GIANT_JOBS picks some of: row, walk, raise, smash, beauty.
GIANT_POSES=1 also writes poses/shield_husk.json; GIANT_EXPORT=1 writes Art/Feel/enemies/shield_husk.glb and stops.

Parts (the creature kit's axes: x right, y up, z forward), every moving part at its own joint, all named shield_husk_<part>:
hips, torso (child of hips), head (child of torso), jaw (child of head), arm_l / arm_r at the shoulders (children of the
torso), forearm_l / forearm_r at the elbows, shield (child of forearm_l, its joint at the left hand's grip: the wrist),
thigh_l / thigh_r at the hips, shin_l / shin_r at the knees. Glowing faces split into <part>_glow children (the kit's
split_glow): head_glow the eyes, torso_glow the heart in the ribs, shield_glow the shield's face, the one world brightens
while the dome stands.
"""
import math
import os
import random

import bpy
from mathutils import Matrix, Vector

REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
HERE = REPO + "/docs/art/enemies/"
ns = {"__file__": HERE + "build_enemies.py", "__name__": "enemies"}
src = open(HERE + "build_enemies.py").read()
src = src[:src.rindex("\nmain()")]
exec(compile(src, HERE + "build_enemies.py", "exec"), ns)
PICS = REPO + "/docs/playtest/2026-11-19-shield-giant/"
os.makedirs(PICS, exist_ok=True)
kit = ns["kit"]
Shape, gait, reach, rmat, ribs = kit["Shape"], kit["gait"], kit["reach"], kit["rmat"], kit["ribs"]
BO = kit["bo"]
game_to_blender = kit["game_to_blender"]
# The bosses' blue, as on the bone catapult: the palette's own glow blue in the "lapis" cell, so these parts are plain blue
# and do not light up the way "glow" faces do. On export it lands on content's blue cell.
BO.COLOURS["lapis"] = BO.COLOURS["glow"]
BLUE, HIDE, CHAIN = "lapis", "mud", "iron_dark"

P = "shield_husk"
HIP = 1.78
THIGH, SHIN = 0.86, 0.86
LEAN = 12.0
UPPER, FORE = 0.92, 0.95
GRIP = FORE + 0.1            # from the elbow to the middle of the hand's grip
SH_X, SH_Y, SH_Z = 0.8, 1.1, -0.06   # the shoulders, in the torso built upright
TORSO_AT = Vector((0.0, HIP + 0.06, 0.0))
# The shield, in its own frame: the left hand's grip at the origin, the face to +z, up +y.
SH_CENTRE = Vector((0.0, 0.0, 0.28))   # the shield's middle seen from its grip bar, which is across the back behind the middle
CLUB_HEAD = 1.78                           # from the right hand's grip to the middle of the club's head, along the club
# The fists (feel, 19 Nov, his verdict "correct the hand so it goes around the massue"). Each hand is part of what it holds:
# the club and the shield parts turn at the wrist, and the hand inside them is a closed fist round the grip. The hand's frame:
# wrist at the origin, the hand down -y, the palm to +z, the thumb out to the side (+x on the right hand, -x on the left).
# The grip passes through the fist across the palm, along x, its middle at FIST_C; the fingers curl round its front.
HANDLE_R, FINGER_R = 0.085, 0.036
FIST_C = Vector((0.0, -0.21, HANDLE_R + 0.07))
CURL = HANDLE_R + FINGER_R + 0.004
CLUB_ROT = Matrix.Rotation(math.radians(-90.0), 3, "Z")   # the club's length (+y) out the thumb side of the right fist
SHIELD_ROT = Matrix(((-1.0, 0.0, 0.0), (0.0, 0.0, -1.0), (0.0, -1.0, 0.0)))   # the bar across the left fist, the board beyond the knuckles
OUTLINE = [(-0.32, 1.0), (-0.02, 1.1), (0.3, 1.17), (0.62, 1.1), (0.92, 1.0), (0.94, -0.25), (0.72, -0.72), (0.3, -1.0),
           (-0.12, -0.72), (-0.34, -0.25)]


def lean(v):
    a = math.radians(LEAN)
    x, y, z = v
    return Vector((x, y * math.cos(a) - z * math.sin(a), y * math.sin(a) + z * math.cos(a)))


def long_bone(s, a, b, r, colour="bone", knob=1.5, seed=0):
    s.cyl(a, b, r, colour, sides=7, chamfer=0.0)
    for k, end in enumerate((a, b)):
        s.lump(end, r * knob, (1.0, 1.0, 1.0), colour, random.Random(seed * 7 + k))


def chain(s, a, b, sag, links, thick=0.028):
    """A hanging chain from a to b, sagging down by sag in the middle: short square links turned every other one."""
    a, b = Vector(a), Vector(b)
    pts = []
    for k in range(links + 1):
        t = k / links
        p = a.lerp(b, t)
        p.y -= sag * 4 * t * (1 - t)
        pts.append(p)
    for k, (p, q) in enumerate(zip(pts, pts[1:])):
        mid = (p + q) / 2
        half = (q - p) * 0.62
        s.lathe(tuple(mid - half), tuple(mid + half), [(0, thick), (1, thick)], CHAIN, sides=4, smooth=False,
                angle=math.pi / 4 if k % 2 else 0.0)


def hang(s, top, long, links, seed):
    """A loose chain end hanging straight down from top, a little crooked."""
    rng = random.Random(seed)
    a = Vector(top)
    b = a + Vector((rng.uniform(-0.05, 0.05), -long, rng.uniform(-0.05, 0.05)))
    chain(s, a, b, 0.0, links)


def horn(s, root, side, seed):
    """A swept horn from the temple: back and up, a little out, bone with a blue tip."""
    pts, r = [], []
    for k in range(7):
        t = k / 6
        pts.append(Vector((root[0] + side * (0.04 + 0.22 * t - 0.06 * t * t), root[1] + 0.02 + 0.12 * t + 0.42 * t * t, root[2] - 0.6 * t + 0.12 * t * t)))
        r.append(0.085 * (1 - t) + 0.012)
    for k, (a, b) in enumerate(zip(pts, pts[1:])):
        s.lathe(tuple(a), tuple(b), [(0, r[k]), (1, r[k + 1])], "bone" if k < 4 else BLUE, sides=6, smooth=False)
        s.lump(tuple(a), r[k] * 1.05, (1.0, 1.0, 1.0), "bone_shade" if k % 2 else "bone", random.Random(seed + k))


def merge_turned(dst, src, rot, at):
    """Copies a shape in turned by rot, then moved to at."""
    n = len(dst.v)
    for v in src.v:
        dst.v.append(tuple(rot @ Vector(v) + at))
    dst.f.extend(tuple(i + n for i in f) for f in src.f)
    dst.colour.extend(src.colour)
    dst.smooth.extend(src.smooth)


def curl_at(dx, deg):
    """A point on the ring the fingers make round the grip: 0 toward the palm, 90 under, 180 in front, 270 above."""
    a = math.radians(deg)
    return Vector((dx, FIST_C.y - CURL * math.sin(a), FIST_C.z - CURL * math.cos(a)))


def fist(s, thumb):
    """A big bony hand closed round a grip, in the hand's frame. thumb: +1 the thumb on +x (the right hand), -1 on -x."""
    s.box((0.0, -0.12, 0.015), (0.3, 0.23, 0.11), "bone", chamfer=0.02)   # the palm, its inside against the grip
    for k in range(4):   # the back of the hand: four long bones from the wrist to the knuckles
        dx = (k - 1.5) * 0.072
        s.cyl((dx * 0.7, -0.03, -0.035), (dx, -0.22, -0.02), 0.026, "bone_shade", sides=5, chamfer=0.0)
    for k in range(4):   # fingers from the knuckles under the grip, round its front, the tips back up over it
        dx = (k - 1.5) * 0.072
        r = 0.038 if k in (1, 2) else 0.034
        pts = [curl_at(dx, d) for d in (18, 92, 165, 232)]
        s.lump(tuple(pts[0]), r * 1.25, (1.0, 1.0, 1.0), "bone_shade", random.Random(76 + k))   # the knuckle
        s.lathe(tuple(pts[0]), tuple(pts[1]), [(0, r), (1, r * 0.92)], "bone", sides=6, smooth=False)
        s.lump(tuple(pts[1]), r * 1.05, (1.0, 1.0, 1.0), "bone_shade", random.Random(80 + k))
        s.lathe(tuple(pts[1]), tuple(pts[2]), [(0, r * 0.92), (1, r * 0.82)], "bone", sides=6, smooth=False)
        s.lump(tuple(pts[2]), r * 0.95, (1.0, 1.0, 1.0), "bone_shade", random.Random(84 + k))
        s.lathe(tuple(pts[2]), tuple(pts[3]), [(0, r * 0.82), (1, r * 0.3)], "bone_shade", sides=6, smooth=False)
    # the thumb from the palm's side, over the top of the grip, its tip pressed on the first two fingers
    root = Vector((thumb * 0.16, -0.08, 0.04))
    t1, t2, t3 = curl_at(thumb * 0.17, 318), curl_at(thumb * 0.14, 262), curl_at(thumb * 0.08, 214)
    s.lump(tuple(root), 0.06, (1.0, 1.2, 1.0), "bone_shade", random.Random(88))
    for a, b, r0, r1, col in ((root, t1, 0.045, 0.042, "bone"), (t1, t2, 0.042, 0.038, "bone"), (t2, t3, 0.038, 0.014, "bone_shade")):
        s.lathe(tuple(a), tuple(b), [(0, r0), (1, r1)], col, sides=6, smooth=False)
    s.lump(tuple(t1), 0.045, (1.0, 1.0, 1.0), "bone_shade", random.Random(89))
    s.lump(tuple(t2), 0.04, (1.0, 1.0, 1.0), "bone_shade", random.Random(90))


def build():
    shapes, piv, kids = [], {}, {}

    def part(name, at, parent=None):
        s = Shape(P + "_" + name)
        shapes.append(s)
        piv[s.name] = tuple(at)
        if parent:
            kids[s.name] = P + "_" + parent
        return s

    # ---- hips: a broad pelvis, a chain belt, hide hanging front and back
    hips = part("hips", (0.0, HIP, 0.0))
    hips.lump((0.0, 0.0, -0.02), 0.32, (1.5, 0.7, 0.9), "bone_shade", random.Random(1))
    for sign in (-1.0, 1.0):
        hips.lump((sign * 0.32, 0.1, -0.04), 0.2, (1.0, 1.1, 0.6), "bone", random.Random(2))
    hips.lathe((0.0, 0.1, -0.02), (0.0, 0.16, -0.02), [(0, 0.44), (1, 0.44)], CHAIN, sides=10, smooth=False)
    hips.prism([(-0.3, 0.12), (0.3, 0.12), (0.26, -0.42), (0.1, -0.3), (-0.04, -0.6), (-0.16, -0.36), (-0.3, -0.48)], 0.24, 0.28, HIDE)
    hips.prism([(-0.34, 0.12), (0.34, 0.12), (0.3, -0.5), (0.12, -0.36), (-0.06, -0.56), (-0.32, -0.4)], -0.32, -0.28, HIDE)
    hang(hips, (0.3, 0.1, 0.18), 0.45, 5, 3)

    # ---- torso: built upright, then hunched forward from the hips
    body = Shape("tmp")
    body.cyl((0.0, 0.0, -0.26), (0.0, 1.2, -0.2), 0.1, "bone", sides=6, chamfer=0.0)
    for k in range(6):   # the spine's knobs, each with a blue spike out the back
        y = 0.1 + k * 0.19
        body.lump((0.0, y, -0.3), 0.1, (1.0, 0.8, 1.0), "bone_shade", random.Random(10 + k))
        body.lathe((0.0, y, -0.34), (0.0, y + 0.1, -0.52 - 0.04 * (k % 2)), [(0, 0.05), (1, 0)], BLUE, sides=4, smooth=False)
    ribs(body, (0.0, 0.7, 0.02), 1.25, 0.78, 0.72, 7)
    body.lump((0.0, 0.74, 0.06), 0.2, (1.0, 1.15, 0.9), "glow", random.Random(20))   # the blue heart behind the ribs
    body.cyl((0.0, 0.44, 0.43), (0.0, 1.02, 0.38), 0.055, "bone_shade", sides=6, chamfer=0.0)   # the breastbone
    for sign in (-1.0, 1.0):
        body.beam((sign * SH_X, SH_Y, SH_Z), (0.0, 1.03, 0.3), 0.12, "bone")   # collar bones
        body.lump((sign * 0.44, 0.95, -0.38), 0.26, (1.1, 1.3, 0.35), "bone_shade", random.Random(21))   # shoulder blades
        body.lump((sign * SH_X, SH_Y, SH_Z), 0.19, (1.0, 1.0, 1.0), "bone", random.Random(22))
    # old hide over the left shoulder, pinned by two blue bone spikes, and a ragged hide down the back
    body.lump((-0.7, 1.18, -0.06), 0.33, (1.1, 0.55, 1.1), HIDE, random.Random(23))
    for k, (dx, dz) in enumerate(((-0.06, -0.08), (-0.2, 0.08))):
        at = Vector((-0.7 + dx, 1.26, -0.06 + dz))
        body.lathe(tuple(at), tuple(at + Vector((-0.12, 0.32, 0.0))), [(0, 0.05), (1, 0)], BLUE, sides=5, smooth=False)
    body.lump((0.74, 1.2, -0.06), 0.3, (1.15, 0.5, 1.15), "bone_shade", random.Random(26))   # a bone plate on the right shoulder
    body.lump((0.76, 1.27, -0.06), 0.21, (1.1, 0.45, 1.1), "bone", random.Random(27))
    for k, (dx, dz) in enumerate(((0.06, -0.12), (0.14, 0.02), (0.02, 0.12))):
        at = Vector((0.74 + dx, 1.32, -0.06 + dz))
        body.lathe(tuple(at), tuple(at + Vector((0.1, 0.24, dz * 0.6))), [(0, 0.045), (1, 0)], BLUE, sides=5, smooth=False)
    body.prism([(-0.4, 1.1), (0.36, 1.12), (0.4, 0.4), (0.18, 0.55), (0.02, 0.2), (-0.16, 0.48), (-0.42, 0.3)], -0.5, -0.46, HIDE)
    # chains across the chest, one end hanging loose
    chain(body, (-0.74, 1.08, 0.06), (0.5, 0.42, 0.46), 0.1, 9)
    chain(body, (0.72, 1.06, 0.06), (0.36, 0.86, 0.44), 0.02, 4)
    hang(body, (0.5, 0.42, 0.46), 0.4, 4, 24)
    body.cyl((0.0, 1.12, -0.18), (0.0, 1.3, -0.08), 0.085, "bone", sides=6, chamfer=0.0)   # the neck
    body.lump((0.0, 1.2, -0.14), 0.08, (1.0, 0.8, 1.0), "bone_shade", random.Random(25))
    body.tip(LEAN)
    torso = part("torso", TORSO_AT, "hips")
    torso.merge(body, (0.0, 0.0, 0.0))

    # ---- head: a massive weathered skull, horns, a ridge of blue spikes, burning eyes; the jaw its own part
    neck = lean((0.0, 1.3, -0.08))
    head_at = TORSO_AT + neck
    head = part("head", head_at, "torso")
    head.lump((0.0, 0.22, 0.06), 0.34, (0.95, 0.98, 1.15), "bone", random.Random(30))
    head.box((0.0, 0.27, 0.36), (0.52, 0.09, 0.14), "bone_shade", chamfer=0.02, turn=0.0)   # the brow ridge
    for sign in (-1.0, 1.0):
        head.lump((sign * 0.13, 0.16, 0.35), 0.12, (1.0, 0.85, 0.5), "coal", random.Random(31))   # deep sockets
        head.lump((sign * 0.13, 0.17, 0.4), 0.052, (1.0, 0.8, 0.5), "glow", random.Random(32))     # the eyes
        head.lump((sign * 0.24, 0.07, 0.26), 0.1, (1.0, 0.7, 1.2), "bone_shade", random.Random(33))   # cheekbones
        horn(head, (sign * 0.25, 0.33, 0.02), sign, 40 if sign > 0 else 50)
    head.prism([(-0.035, 0.1), (0.035, 0.1), (0.0, 0.02)], 0.41, 0.45, "coal")   # the nose hole
    for k in range(6):   # upper teeth
        x = (k - 2.5) * 0.06
        head.lathe((x, 0.0, 0.38 - abs(x) * 0.4), (x, -0.08, 0.39 - abs(x) * 0.4), [(0, 0.026), (1, 0)], "bone", sides=4, smooth=False)
    for k in range(4):   # a ridge of blue spikes over the crown, back to front
        z = -0.18 + k * 0.12
        head.lathe((0.0, 0.48 + 0.02 * k, z), (0.0, 0.66 - 0.03 * k, z - 0.1), [(0, 0.05), (1, 0)], BLUE, sides=4, smooth=False)
    for k in range(3):   # weathering: darker patches on the dome
        head.lump((0.1 * (k - 1), 0.42, -0.05 + 0.1 * k), 0.07, (1.4, 0.3, 1.0), "bone_shade", random.Random(60 + k))
    jaw = part("jaw", head_at + Vector((0.0, 0.04, 0.06)), "head")
    jaw.box((0.0, -0.08, 0.2), (0.42, 0.09, 0.3), "bone_shade", chamfer=0.02)
    for sign in (-1.0, 1.0):
        jaw.beam((sign * 0.2, -0.06, 0.06), (sign * 0.2, 0.02, -0.06), 0.06, "bone_shade")
        jaw.lathe((sign * 0.17, -0.06, 0.3), (sign * 0.21, 0.14, 0.36), [(0, 0.04), (1, 0)], "bone", sides=5, smooth=False)   # tusks
    for k in range(5):
        x = (k - 2) * 0.065
        jaw.lathe((x, -0.04, 0.32 - abs(x) * 0.4), (x, 0.05, 0.32 - abs(x) * 0.4), [(0, 0.024), (1, 0)], "bone", sides=4, smooth=False)

    # ---- arms: long bones, a knob at each joint, long two-bone forearms, big hands
    for side, sign in (("l", -1.0), ("r", 1.0)):
        sh = TORSO_AT + lean((sign * SH_X, SH_Y, SH_Z))
        arm = part("arm_" + side, sh, "torso")
        long_bone(arm, (0.0, 0.0, 0.0), (0.0, -UPPER, 0.0), 0.105, seed=70 if side == "l" else 71)
        arm.lump((0.0, -UPPER, 0.0), 0.15, (1.0, 1.0, 1.0), "bone_shade", random.Random(72))
        fore = part("forearm_" + side, sh + Vector((0.0, -UPPER, 0.0)), "arm_" + side)
        for dx in (-0.055, 0.055):
            fore.cyl((dx, 0.0, 0.0), (dx * 0.8, -FORE + 0.04, 0.0), 0.065, "bone", sides=6, chamfer=0.0)
        fore.lump((0.0, -FORE, 0.0), 0.11, (1.2, 0.8, 1.0), "bone_shade", random.Random(73))   # the wrist; the hand is in the held part
        if side == "r":   # a chain wound round the striking forearm, one end loose
            for k in range(3):
                y = -0.25 - k * 0.14
                fore.lathe((0.0, y, 0.0), (0.0, y - 0.05, 0.0), [(0, 0.11), (1, 0.11)], CHAIN, sides=7, smooth=False)
            hang(fore, (0.08, -0.53, 0.04), 0.3, 3, 74)
        else:
            fore.lump((0.0, -0.3, 0.0), 0.13, (1.1, 1.4, 1.1), HIDE, random.Random(75))   # a hide wrap under the shield

    # ---- the shield: bone frame, the face the eyes' blue (glow), a skull and a rune on it, a grip bar behind; the left fist on it
    holder = part("shield", Vector(piv[P + "_forearm_l"]) + Vector((0.0, -FORE, 0.0)), "forearm_l")
    shield = Shape("tmp_shield")   # drawn with the grip 0.3 left of the middle, then moved so the grip is behind the middle
    pts = [Vector((x, y, 0.0)) for x, y in OUTLINE]
    shield.prism(OUTLINE, 0.04, 0.1, BLUE)   # the board
    c = Vector((0.3, 0.05, 0.12))   # the middle as drawn, before the move
    inner = [(c.x + (x - c.x) * 0.9, c.y - 0.05 + (y - c.y + 0.05) * 0.92) for x, y in OUTLINE]
    shield.prism(inner, 0.1, 0.13, "glow")   # the glowing face
    for k, a in enumerate(pts):   # the rim: long bones edge to edge, a knob at each corner
        b = pts[(k + 1) % len(pts)]
        long_bone(shield, tuple(a + Vector((0, 0, 0.13))), tuple(b + Vector((0, 0, 0.13))), 0.05, knob=1.6, seed=80 + k)
    for x, y in ((0.3, 1.32), (-0.1, 1.24), (0.7, 1.24)):   # three blue spikes standing on the top edge
        shield.lathe((x, y - 0.18, 0.12), (x + (x - 0.3) * 0.25, y + 0.12, 0.12), [(0, 0.06), (1, 0)], BLUE, sides=5, smooth=False)
    sk = Vector((c.x, c.y + 0.2, 0.16))   # the skull boss
    shield.lump(tuple(sk), 0.2, (1.0, 0.95, 0.65), "bone", random.Random(90))
    shield.box((sk.x, sk.y - 0.2, sk.z + 0.02), (0.22, 0.09, 0.1), "bone_shade", chamfer=0.01)
    for sign in (-1.0, 1.0):
        shield.lump((sk.x + sign * 0.08, sk.y + 0.0, sk.z + 0.12), 0.055, (1.0, 0.9, 0.5), "coal", random.Random(91))
        shield.lathe((sk.x + sign * 0.15, sk.y + 0.12, sk.z), (sk.x + sign * 0.3, sk.y + 0.3, sk.z - 0.02), [(0, 0.045), (1, 0)], "bone", sides=5, smooth=False)
    # the rune under the skull: a long stroke down, two arms out and up, a cross bar, in dark bone over the light
    r0 = Vector((c.x, c.y - 0.1, 0.15))
    for a, b in ((r0, r0 + Vector((0, -0.75, 0))), (r0 + Vector((0, -0.25, 0)), r0 + Vector((-0.28, -0.05, 0))),
                 (r0 + Vector((0, -0.25, 0)), r0 + Vector((0.28, -0.05, 0))), (r0 + Vector((-0.18, -0.55, 0)), r0 + Vector((0.18, -0.55, 0)))):
        shield.beam(tuple(a), tuple(b), 0.045, "bone_shade")
    # the grip: a centre grip, a round bar across the back behind the middle, wrapped in hide, standing off the board on two
    # posts. The fist closes round it knuckles first toward the board, the forearm straight out behind the middle, so the
    # shield faces the way the forearm points.
    g = Vector((0.3, 0.05, -0.16))
    shield.lathe(tuple(g + Vector((-0.3, 0, 0))), tuple(g + Vector((0.3, 0, 0))), [(0, HANDLE_R - 0.01), (1, HANDLE_R - 0.01)], HIDE, sides=8, smooth=False)
    for dx in (-0.28, 0.28):
        shield.beam(tuple(g + Vector((dx, 0, 0))), (g.x + dx, g.y, 0.06), 0.07, CHAIN)
    shield.beam((-0.2, 0.6, 0.02), (0.8, 0.6, 0.02), 0.06, "bone_shade")   # back braces, the upright one stopping short of the fist
    shield.beam((-0.2, -0.4, 0.02), (0.8, -0.4, 0.02), 0.06, "bone_shade")
    shield.beam((0.3, -0.7, 0.02), (0.3, -0.4, 0.02), 0.06, "bone_shade")
    shield.beam((0.3, 0.25, 0.02), (0.3, 0.9, 0.02), 0.06, "bone_shade")
    at_grip = Shape("tmp_shield_grip")
    at_grip.merge(shield, tuple(-g))
    merge_turned(holder, at_grip, SHIELD_ROT, FIST_C)
    fist(holder, -1.0)

    # ---- the club in the right hand: a giant's thigh bone, its knuckle end a head of bones lashed round a horned skull
    club = Shape("tmp_club")   # drawn with the grip's middle at the origin, the length along +y, then put in the right fist
    club.lathe((0.0, -0.3, 0.0), (0.0, 1.45, 0.0), [(0, 0.07), (0.12, 0.065), (0.5, 0.08), (0.85, 0.11), (1, 0.14)], "bone", sides=8, smooth=False)
    club.lump((0.0, -0.34, 0.0), 0.11, (1.0, 1.0, 1.0), "bone_shade", random.Random(110))   # the pommel knuckle
    for k in range(4):   # sinew and chain wound round the grip
        y = -0.18 + k * 0.12
        club.lathe((0.0, y, 0.0), (0.0, y + 0.05, 0.0), [(0, 0.085), (1, 0.085)], CHAIN if k % 2 else "coal", sides=7, smooth=False)
    hd = Vector((0.0, CLUB_HEAD, 0.0))
    for k in range(5):   # five short bones lashed round the head, knobs out
        a = 2 * math.pi * k / 5
        o = Vector((math.cos(a), 0.0, math.sin(a)))
        long_bone(club, tuple(hd + o * 0.2 + Vector((0, -0.3, 0))), tuple(hd + o * 0.26 + Vector((0, 0.2, 0))), 0.06, knob=1.9, seed=111 + k)
    club.lump(tuple(hd), 0.27, (1.0, 1.0, 1.0), "bone_shade", random.Random(120))   # the knuckle bundle
    sk = hd + Vector((0.0, 0.12, 0.22))   # a horned skull lashed on the striking face
    club.lump(tuple(sk), 0.2, (0.95, 1.0, 1.0), "bone", random.Random(121))
    for sign in (-1.0, 1.0):
        club.lump(tuple(sk + Vector((sign * 0.08, 0.02, 0.17))), 0.06, (1.0, 0.85, 0.5), "coal", random.Random(122))
        club.lathe(tuple(sk + Vector((sign * 0.14, 0.12, 0.0))), tuple(sk + Vector((sign * 0.34, 0.3, -0.08))), [(0, 0.055), (1, 0)], BLUE, sides=5, smooth=False)
    for k in range(2):   # chain lashing
        y = CLUB_HEAD - 0.22 + k * 0.3
        club.lathe((0.0, y, 0.0), (0.0, y + 0.05, 0.0), [(0, 0.3), (1, 0.3)], CHAIN, sides=9, smooth=False)
    for k, d in enumerate(((0.0, 1.0, 0.0), (0.7, 0.5, -0.4), (-0.7, 0.5, -0.4), (0.0, 0.3, -1.0), (0.8, -0.1, 0.4), (-0.8, -0.1, 0.4))):
        d = Vector(d).normalized()
        club.lathe(tuple(hd + d * 0.2), tuple(hd + d * 0.52), [(0, 0.07), (1, 0)], BLUE, sides=5, smooth=False)   # blue spikes
    held = part("club", Vector(piv[P + "_forearm_r"]) + Vector((0.0, -FORE, 0.0)), "forearm_r")   # turns at the right wrist
    merge_turned(held, club, CLUB_ROT, FIST_C)
    fist(held, 1.0)

    # ---- legs: a long thigh bone, a knee cap, two shin bones, big clawed feet
    for side, sign in (("l", -1.0), ("r", 1.0)):
        hip = (sign * 0.3, HIP - 0.04, 0.0)
        th = part("thigh_" + side, hip, "hips")
        long_bone(th, (0.0, 0.0, 0.0), (0.0, -THIGH, 0.0), 0.12, seed=100 if side == "l" else 101)
        th.lump((0.0, -THIGH + 0.02, 0.12), 0.12, (1.0, 1.0, 0.7), "bone_shade", random.Random(102))   # the knee cap
        sn = part("shin_" + side, (hip[0], hip[1] - THIGH, 0.0), "thigh_" + side)
        sn.cyl((0.0, 0.0, 0.02), (0.0, -SHIN + 0.08, 0.02), 0.1, "bone", sides=6, chamfer=0.0)
        sn.cyl((sign * 0.08, -0.06, -0.05), (sign * 0.07, -SHIN + 0.1, -0.04), 0.06, "bone_shade", sides=5, chamfer=0.0)
        sn.lump((0.0, -SHIN + 0.08, 0.0), 0.13, (1.1, 0.8, 1.0), "bone_shade", random.Random(103))   # the ankle
        sn.lump((0.0, -SHIN + 0.06, -0.1), 0.09, (1.0, 0.7, 1.2), "bone", random.Random(104))     # the heel
        sn.box((0.0, -SHIN + 0.05, 0.15), (0.34, 0.1, 0.4), "bone", chamfer=0.02)               # the foot, sole on the ground
        for k in range(3):   # three claws
            x = (k - 1) * 0.11
            sn.lathe((x, -SHIN + 0.05, 0.32), (x * 1.2, -SHIN + 0.01, 0.56), [(0, 0.05), (1, 0)], "bone_shade", sides=4, smooth=False)
    return shapes, piv, kids


SHAPES, PIV, KIDS = build()
S_L = Vector(PIV[P + "_arm_l"])
S_R = Vector(PIV[P + "_arm_r"])


def euler_moves(m):
    e = m.to_euler("XYZ")   # m = Rz @ Ry @ Rx, the game's moves applied left to right
    return [("rz", math.degrees(e.z)), ("ry", math.degrees(e.y)), ("rx", math.degrees(e.x))]


def arm_matrix(a, b, e):
    ra = rmat("ry", a) @ rmat("rx", b)
    return ra, ra @ rmat("rx", e)


WRISTS = {}   # the wrist check per held pose, for the close up pictures and the log


def wrist_angles(rel, thumb):
    """How a hand sits on its forearm: the bend (degrees off the forearm's line), whether it bends toward the palm (+) or back
    (-), and the twist off the relaxed hand (thumb forward)."""
    down = Vector((0.0, -1.0, 0.0))
    h = rel @ down
    bend = math.degrees(down.angle(h))
    curl = math.degrees(math.asin(max(-1.0, min(1.0, h.z)))) - 0.0   # toward the palm side (+z) or the back of the hand
    swing = down.rotation_difference(h).to_matrix()
    tw = swing.inverted() @ rel
    t = tw @ Vector((thumb, 0.0, 0.0))
    twist = math.degrees(math.atan2(t.x, t.z))   # 0: the thumb straight forward, the hand's relaxed way
    return bend, curl, twist


def hold(side, part, grip, thumb_dir, face=None, face_limit=180.0):
    """One arm whose fist closes round a grip. grip: where the grip's middle goes (torso frame, rest coordinates); thumb_dir:
    the grip's direction out of the thumb side. The fist may turn round the grip, so the search runs over the arm itself
    (shoulder ry and rx, elbow rx, every 3 degrees, as the kit's reach): for each arm the hand is laid straight on from the
    forearm, then bent toward the palm or back by up to 40 or 15 degrees, and the one whose fist lands on the grip with the
    straightest wrist wins. face: for the shield, which way the palm must look (into the board), within face_limit degrees.
    Returns the pose, the hand's turn, the miss, and (sideways bend, bend toward the palm, twist off the relaxed hand)."""
    S = S_L if side == "l" else S_R
    thumb = 1.0 if side == "r" else -1.0
    G, u = Vector(grip), Vector(thumb_dir).normalized()
    hx = u * thumb   # the hand's +x
    flexes = [math.radians(f) for f in range(-15, 41, 5)]
    best = None
    for a in range(-150, 151, 3):
        Ra = rmat("ry", a)
        for b in range(-180, 61, 3):
            M = Ra @ rmat("rx", b)
            elbow = S + M @ Vector((0.0, -UPPER, 0.0))
            if (elbow - G).length > FORE + 0.32:
                continue
            for e in range(-150, 1, 3):
                rf = M @ rmat("rx", e)
                f = rf @ Vector((0.0, -1.0, 0.0))
                W = elbow + f * FORE
                if (W - G).length > 0.3:
                    continue
                d0 = f - hx * f.dot(hx)
                if d0.length < 1e-3:
                    continue
                d0.normalize()
                dev = math.degrees(math.asin(max(-1.0, min(1.0, f.dot(hx)))))
                z0 = hx.cross(-d0)
                for fl in flexes:
                    down = d0 * math.cos(fl) + z0 * math.sin(fl)
                    y = -down
                    z = hx.cross(y)
                    Rh = Matrix((hx, y, z)).transposed()
                    miss = (W + Rh @ FIST_C - G).length
                    if miss > 0.15:
                        continue
                    off = math.degrees(down.angle(face)) if face is not None else 0.0
                    if off > face_limit:
                        continue
                    flex = math.degrees(fl)
                    score = 400.0 * miss + abs(dev) + max(0.0, abs(dev) - 20.0) + 0.3 * abs(flex) + 2.0 * max(0.0, -flex - 5.0) + 0.3 * off
                    if best is None or score < best[0]:
                        best = (score, miss, a, b, e, rf, Rh, dev, flex)
    if best is None:
        raise SystemExit("no arm puts the %s fist on its grip at %s" % (part, tuple(round(c, 2) for c in G)))
    _, miss, a, b, e, rf, Rh, dev, flex = best
    rel = rf.transposed() @ Rh
    twist = wrist_angles(rel, thumb)[2]
    pose = {f"{P}_arm_{side}": [("ry", float(a)), ("rx", float(b))], f"{P}_forearm_{side}": [("rx", float(e))],
            f"{P}_{part}": euler_moves(rel)}
    return pose, Rh, miss, (dev, flex, twist)


def ry(deg):
    return rmat("ry", deg)


def rx(deg):
    return rmat("rx", deg)


def report(what, name, d, ang):
    WRISTS[(what, name)] = ang
    print("%s %-18s fist miss %.3f  sideways %5.1f  %s %5.1f  twist %6.1f" % (what, name, d, ang[0], "toward palm" if ang[1] >= 0 else "BENT BACK", abs(ang[1]), ang[2]))


def shield_at(centre, turn, name):
    """The left fist round the shield's grip bar (across the shield), knuckles toward the board, so the shield faces the way
    the hand points (the fist may turn round the bar by up to 35 degrees, which tips the shield that much about the bar)."""
    thumb_side, n = turn @ Vector((1.0, 0.0, 0.0)), turn @ Vector((0.0, 0.0, 1.0))
    pose, Rh, d, ang = hold("l", "shield", Vector(centre) - turn @ SH_CENTRE, thumb_side, n, 35.0)
    report("SHIELD", name, d, ang)
    print("    shield turned %.0f degrees off the asked angle" % math.degrees((Rh @ Vector((0.0, -1.0, 0.0))).angle(n)))
    return pose


def along(d, roll=0.0):
    """A turn that lays the club's length (its +y) along d, rolled about its own length."""
    return Vector((0.0, 1.0, 0.0)).rotation_difference(Vector(d).normalized()).to_matrix() @ ry(roll)


ARMS = {}


def arm_table(side):
    """Every arm the rig can make (shoulder ry and rx, elbow rx, every 3 degrees, the kit's reach ranges): the forearm's turn
    and where its wrist is, as arrays."""
    if side in ARMS:
        return ARMS[side]
    import numpy as np
    S = np.array(S_L if side == "l" else S_R)
    A, B, E = np.meshgrid(np.radians(np.arange(-150, 151, 3)), np.radians(np.arange(-180, 61, 3)), np.radians(np.arange(-150, 1, 3)), indexing="ij")
    A, B, E = A.ravel(), B.ravel(), E.ravel()

    def ry_(t):
        c, s, o, i = np.cos(t), np.sin(t), np.zeros_like(t), np.ones_like(t)
        return np.stack([np.stack([c, o, s], -1), np.stack([o, i, o], -1), np.stack([-s, o, c], -1)], -2)

    def rx_(t):
        c, s, o, i = np.cos(t), np.sin(t), np.zeros_like(t), np.ones_like(t)
        return np.stack([np.stack([i, o, o], -1), np.stack([o, c, -s], -1), np.stack([o, s, c], -1)], -2)

    M = ry_(A) @ rx_(B)
    rf = M @ rx_(E)
    elbow = S - UPPER * M[:, :, 1]
    W = elbow - FORE * rf[:, :, 1]
    ARMS[side] = (A, B, E, rf, W)
    return ARMS[side]


def club_at(grip, head, name):
    """The right fist round the club's grip, aimed so the club's head goes to head. A real hand on a club: the forearm turns
    the hand up to 90 degrees either way from thumb forward, the wrist bends toward the little finger by up to 40 degrees
    (the snap that brings a hammer's head down) and toward the thumb by up to 20, toward the palm a little. The search runs
    over every arm and every such hand, and keeps the one whose fist lands nearest the grip and whose head lands nearest
    the head."""
    import numpy as np
    A, B, E, rf, W = arm_table("r")
    G, H = np.array(grip), np.array(head)
    keep = np.linalg.norm(W - G, axis=1) < 0.36
    A, B, E, rf, W = A[keep], B[keep], E[keep], rf[keep], W[keep]
    f, fx, fz = -rf[:, :, 1], rf[:, :, 0], rf[:, :, 2]
    best = None
    for tau in range(-120, 121, 10):
        t = np.cos(np.radians(tau)) * fz + np.sin(np.radians(tau)) * fx   # the thumb, turned by the forearm
        for dev in range(-20, 41, 10):
            dv = np.radians(dev)
            u = np.cos(dv) * t + np.sin(dv) * f
            d = np.cos(dv) * f - np.sin(dv) * t
            for flex in (0, 15, 30):
                fl = np.radians(flex)
                z0 = np.cross(u, -d)
                d2 = np.cos(fl) * d + np.sin(fl) * z0
                y = -d2
                z = np.cross(u, y)
                g = W + y * FIST_C.y + z * FIST_C.z
                h = g + u * CLUB_HEAD
                gm, hm = np.linalg.norm(g - G, axis=1), np.linalg.norm(h - H, axis=1)
                score = 150.0 * gm + 80.0 * hm + 0.1 * abs(dev - 10) + 0.05 * flex + 0.1 * max(0, abs(tau) - 70)
                i = int(np.argmin(score))
                if best is None or score[i] < best[0]:
                    best = (score[i], i, tau, dev, flex, gm[i], hm[i], np.stack([u[i], y[i], z[i]], -1), h[i])
    _, i, tau, dev, flex, gm, hm, Rh, h = best
    a, b, e = (round(math.degrees(v[i])) for v in (A, B, E))
    rfm = Matrix(rf[i].tolist())
    rel = rfm.transposed() @ Matrix(Rh.tolist())
    pose = {P + "_arm_r": [("ry", float(a)), ("rx", float(b))], P + "_forearm_r": [("rx", float(e))], P + "_club": euler_moves(rel)}
    WRISTS[("CLUB", name)] = (dev, flex, tau)
    print("CLUB %-18s fist miss %.3f  head miss %.2f  wrist: toward little finger %d, toward palm %d, forearm turn %d" % (name, gm, hm, dev, flex, tau))
    print("    head at", tuple(round(float(c), 2) for c in h))
    return pose


WALK_T = 2.2


def walk(t):
    ph = 2 * math.pi * t / WALK_T
    pose = gait(P, t, WALK_T, 17.0, 30.0, 0.0, ())
    pose.update(SHIELD["carry"])
    pose.update(CLUB["shoulder"])
    pose[P + "_torso"] = [("ry", 5.0 * math.sin(ph)), ("rz", 2.5 * math.sin(ph))]
    pose[P + "_hips"] = [("rz", -2.5 * math.sin(ph))]
    pose[P + "_head"] = [("rx", -10.0), ("ry", -3.0 * math.sin(ph))]
    pose[P + "_jaw"] = [("rx", 5.0 + 3.0 * math.sin(2 * ph))]
    return pose


def planted(crouch):
    """Feet set wide, knees a little bent."""
    return {P + "_thigh_l": [("rz", -11.0), ("rx", -crouch)], P + "_shin_l": [("rx", crouch * 1.6)],
            P + "_thigh_r": [("rz", 11.0), ("rx", -crouch)], P + "_shin_r": [("rx", crouch * 1.6)]}


def raise_frames():
    """The shield up in the left hand alone, the club's head resting on the ground in the right."""
    rest = CLUB["ground"]
    start = {**planted(8.0), **SHIELD["chest"], **rest, P + "_torso": [("rx", 4.0)], P + "_head": [("rx", -18.0)], P + "_jaw": [("rx", 14.0)]}
    high = {**planted(12.0), **SHIELD["high"], **rest, P + "_torso": [("rx", -6.0), ("rz", 4.0)], P + "_head": [("rx", -30.0)], P + "_jaw": [("rx", 32.0)]}
    lower = {**planted(9.0), **SHIELD["lower"], **rest, P + "_torso": [("rx", 2.0)], P + "_head": [("rx", -14.0)], P + "_jaw": [("rx", 8.0)]}
    return [("walking", walk(0.0)), ("plants, lifts", start), ("held high: dome up", high), ("lowers: dome falls", lower)]


def smash_frames():
    """The club on a wall: wound up over the right shoulder, swung up over the head, brought down on the wall, recovered.
    The shield stays at its side here; the arms are separate, so world can play the smash with the shield up."""
    base = dict(SHIELD["carry"])
    wind = {**base, **CLUB["wind"], P + "_torso": [("rx", -10.0), ("ry", 22.0)], P + "_head": [("rx", -12.0)], P + "_jaw": [("rx", 20.0)],
            P + "_thigh_r": [("rx", 14.0)], P + "_thigh_l": [("rx", -12.0)], P + "_shin_l": [("rx", 8.0)]}
    up = {**base, **CLUB["up"], P + "_torso": [("rx", -6.0), ("ry", 10.0)], P + "_head": [("rx", -16.0)], P + "_jaw": [("rx", 28.0)],
          P + "_thigh_r": [("rx", 10.0)], P + "_thigh_l": [("rx", -20.0)], P + "_shin_l": [("rx", 14.0)]}
    lands = {**base, **CLUB["lands"], P + "_torso": [("rx", 22.0), ("ry", -6.0)], P + "_head": [("rx", -20.0)], P + "_jaw": [("rx", 36.0)],
             P + "_thigh_l": [("rx", -38.0)], P + "_shin_l": [("rx", 28.0)], P + "_thigh_r": [("rx", 22.0)], P + "_shin_r": [("rx", 8.0)]}
    back = {**base, **CLUB["recover"], P + "_torso": [("rx", 10.0)], P + "_head": [("rx", -12.0)], P + "_jaw": [("rx", 10.0)],
            P + "_thigh_l": [("rx", -22.0)], P + "_shin_l": [("rx", 16.0)], P + "_thigh_r": [("rx", 10.0)]}
    return [("wind up", wind), ("over the head", up), ("lands on the wall", lands), ("recovers", back)]


# Where the shield and the club go (torso frame, rest coordinates).
HEAD_TOP = TORSO_AT.y + lean((0.0, 1.3, -0.08)).y + 0.6
SHIELD = {
    "carry": shield_at((-1.25, 1.85, 1.2), ry(-35.0), "carry"),          # in guard at its left front, forearm forward, face forward and out
    "chest": shield_at((-0.55, 2.75, 1.35), rx(-10.0), "chest"),
    "high": shield_at((-0.45, HEAD_TOP + 0.85, 0.35), rx(-62.0) @ ry(-6.0), "high"),   # over the head, face up and a little forward
    "lower": shield_at((-0.55, 3.3, 1.15), rx(-38.0) @ ry(-10.0), "lower"),
}
CLUB = {
    "shoulder": club_at((0.95, 2.5, 0.5), (0.8, 3.3, -1.0), "on the shoulder"),           # the club over the right shoulder, head behind
    "ground": club_at((1.0, 1.7, 0.45), (1.35, 0.3, 1.6), "head on the ground"),          # resting, its head on the ground ahead
    "wind": club_at((0.85, 3.4, -0.1), (0.9, 2.9, -1.8), "wind up"),                       # cocked behind the right shoulder
    "up": club_at((0.6, 4.0, 0.4), (0.6, 5.3, -0.4), "over the head"),                     # the top of the swing, head up and back
    "lands": club_at((0.45, 2.75, 1.7), (0.4, 1.5, 3.0), "lands"),                        # arm out ahead, the head snapped down onto the wall
    "recover": club_at((0.85, 1.8, 0.95), (1.1, 0.6, 2.3), "recovers"),
}


# ---- pictures

CROWD = ns["CROWD"]
place, stand_in, aim, shoot, label, pixel_x, hide, holder_at = (ns[k] for k in ("place", "stand_in", "aim", "shoot", "label", "pixel_x", "hide", "holder_at"))
OLD = REPO + "/unity/Assets/Hollowtide/Art/Models/creatures/shield_husk.glb"
GLOW_RGB = BO.COLOURS["glow"]


def game_pitch(dist):
    return 68.0 - 34.0 * (110.0 - dist) / 102.0   # the game's camera rig: its pitch at this zoom distance


def emission_mat(name, rgb, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1.0)
    b.inputs["Emission Color"].default_value = (*rgb, 1.0)
    b.inputs["Emission Strength"].default_value = strength
    return m


def dome_mat():
    """The game's WorldDome: light blue, nearly clear in the middle, brighter at its rim."""
    m = bpy.data.materials.new("dome")
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.35
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs[6].default_value = (0.55, 0.85, 1.0, 1.0)
    mix.inputs[7].default_value = (0.75, 0.95, 1.0, 1.0)
    nt.links.new(lw.outputs["Facing"], mix.inputs["Factor"])
    nt.links.new(mix.outputs[2], b.inputs["Base Color"])
    nt.links.new(mix.outputs[2], b.inputs["Emission Color"])
    b.inputs["Emission Strength"].default_value = 0.12
    ramp = nt.nodes.new("ShaderNodeMapRange")
    ramp.inputs["To Min"].default_value = 0.07
    ramp.inputs["To Max"].default_value = 0.55
    nt.links.new(lw.outputs["Facing"], ramp.inputs["Value"])
    nt.links.new(ramp.outputs["Result"], b.inputs["Alpha"])
    try:
        m.surface_render_method = "BLENDED"
    except (AttributeError, TypeError):
        m.blend_method = "BLEND"
    return m


def add_dome(at, radius, coll):
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=1.0)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -1e-4], context="VERTS")
    me = bpy.data.meshes.new("dome")
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(DOME_MAT)
    ob = bpy.data.objects.new("dome", me)
    ob.location = (at[0], at[1], 0.0)
    ob.scale = (radius, radius, radius)
    ob.visible_shadow = False
    coll.objects.link(ob)
    return ob


def outline(sc, dome_coll):
    """A thin dark outline, the game's toon edge."""
    sc.render.use_freestyle = True
    sc.render.line_thickness_mode = "ABSOLUTE"
    sc.render.line_thickness = 1.0
    fs = sc.view_layers[0].freestyle_settings
    ls = fs.linesets[0] if len(fs.linesets) else fs.linesets.new("outline")
    ls.select_silhouette, ls.select_border, ls.select_crease = True, True, False
    ls.select_by_collection = True
    ls.collection = dome_coll
    ls.collection_negation = "EXCLUSIVE"
    if ls.linestyle is None:
        ls.linestyle = bpy.data.linestyles.new("outline")
    ls.linestyle.color = (0.05, 0.05, 0.07)
    ls.linestyle.thickness = 1.3


def mood(sc, night):
    ground = bpy.data.objects["ground"]
    g = next(n for n in ground.data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    g.inputs["Base Color"].default_value = (0.035, 0.05, 0.06, 1.0) if night else (0.19, 0.42, 0.13, 1.0)
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.25, 0.32, 0.55, 1.0) if night else (1.0, 1.0, 1.0, 1.0)
    bg.inputs[1].default_value = 0.34 if night else 0.62
    sun = bpy.data.objects["sun"].data
    sun.energy = 0.8 if night else 2.2
    sun.color = (0.65, 0.75, 1.0) if night else (1.0, 1.0, 1.0)
    next(n for n in GLOW.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value = 1.0 if night else 0.3


NIGHT_LIGHTS = []


def glow_lights(copies, night, energy=700.0):
    """At night a blue light at the shield's face and in the ribs, so the glow spills on the bones and the ground."""
    for o in NIGHT_LIGHTS:
        bpy.data.objects.remove(o)
    NIGHT_LIGHTS.clear()
    if not night:
        return
    bpy.context.view_layer.update()
    for ob, c in copies.items():
        if ob.name in (P + "_shield_glow", P + "_torso_glow"):
            pts = [c.matrix_world @ v.co for v in c.data.vertices]
            mid = sum(pts, Vector()) / len(pts)
            l = bpy.data.lights.new("glowlight", "POINT")
            l.color, l.energy, l.shadow_soft_size = GLOW_RGB, energy if "shield" in ob.name else energy * 0.3, 0.4
            lo = bpy.data.objects.new("glowlight", l)
            lo.location = mid + Vector((0.0, 0.0, 0.15))
            bpy.context.scene.collection.objects.link(lo)
            NIGHT_LIGHTS.append(lo)


def import_old(x, yaw):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=OLD)
    new = [o for o in bpy.data.objects if o not in before]
    h = holder_at("old", x, 0.0, yaw)
    for o in new:
        if o.parent is None:
            o.parent = h
    return new + [h]


def row(sc, cam):
    xs = {"runner": -5.4, "husk": -3.5, "today": -1.3, "new": 1.9}
    made = []
    f, m = stand_in("Skeleton_Minion", "Running_C", CROWD, (1.0, 1.0, 1.0), x=xs["runner"], lift=0.0, yaw=200.0)
    made += m
    f2, m = stand_in("Skeleton_Warrior", "Walking_D_Skeletons", CROWD * 1.1, (1.0, 1.0, 1.0), x=xs["husk"], lift=0.0, yaw=200.0)
    made += m
    sc.frame_set(f)
    made += import_old(xs["today"], 200.0)
    h, copies = place(OBS, walk(0.4), xs["new"], 0.0, 200.0, 1.0, True, P)
    made += [h] + list(copies.values())
    bpy.context.view_layer.update()
    zs = [(c.matrix_world @ Vector(b)).z for c in copies.values() if c.type == "MESH" for b in c.bound_box]
    print("GIANT height m", round(max(zs) - min(zs), 2))
    sc.render.resolution_x, sc.render.resolution_y = 1800, 860
    dist = 10.5
    aim(cam, game_to_blender((-1.6, 1.5, 0.0)), dist, game_pitch(dist), 0.0, game=True)
    outs = []
    for night in (False, True):
        mood(sc, night)
        glow_lights(copies, night)
        p = PICS + "row_%s.png" % ("night" if night else "day")
        shoot(sc, p)
        label(p, p, 20, [(k, pixel_x(sc, cam, Vector(game_to_blender((x, 0, 0))))) for k, x in xs.items()])
        outs.append(p)
    glow_lights(copies, False)
    hide(made)
    return outs


WALLS = REPO + "/unity/Assets/Hollowtide/Art/Feel/walls/"
STRIKE = {}


def wall_at(tip, fwd):
    """A plank wall piece across the way, its near face where the club's head lands, standing on the ground (as the ram's)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=WALLS + "wall_plank.glb")
    new = [o for o in bpy.data.objects if o not in before]
    keep = [o for o in new if o.type == "MESH" and o.name.startswith("wall_plank_hurt")]
    for o in new:
        if o not in keep and o.type == "MESH":
            o.hide_render = True
    piece = keep[0]
    piece.parent = None
    side = Vector((fwd.y, -fwd.x, 0.0))
    piece.rotation_euler = (0.0, 0.0, math.atan2(fwd.y, fwd.x))
    piece.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()
    pts = [piece.matrix_world @ v.co for v in piece.data.vertices]
    near = min(q.dot(fwd) for q in pts)
    mid_side = (min(q.dot(side) for q in pts) + max(q.dot(side) for q in pts)) / 2
    low = min(q.z for q in pts)
    shift = fwd * (tip.dot(fwd) - near - 0.12) + side * (tip.dot(side) - mid_side)
    piece.location = (shift.x, shift.y, -low)
    bpy.context.view_layer.update()
    return new


def strip(sc, cam, name, frames, yaw, step, high, far, pitch=10.0, wall=None):
    """Frames side by side. wall: the frame where the club lands; a wall stands there and stays for the frames after."""
    made, items, off = [], [], None
    x0 = 60.0
    for i, (lab, pose) in enumerate(frames):
        h, copies = place(OBS, pose, x0 + i * step, 0.0, yaw, 1.0, True, P)
        made += [h] + list(copies.values())
        items.append((lab, x0 + i * step))
        if wall is not None and i == wall:
            tip, fwd = ns["far_point"](copies, "_club", h)
            off = tip - h.location
            ahead = off.dot(fwd)
            STRIKE.update(ahead=ahead, high=tip.z)
            print("CLUB lands %.2f m ahead of the root, %.2f m up" % (ahead, tip.z))
            made += wall_at(tip, fwd)
        elif off is not None:
            made += wall_at(h.location + off, fwd)
    sc.render.resolution_x, sc.render.resolution_y = 1800, 760
    mid = x0 + step * (len(frames) - 1) / 2 + (1.0 if wall is not None else 0.0)
    aim(cam, game_to_blender((mid, high, 0.0)), far, pitch, 0.0)
    bpy.context.view_layer.update()
    mood(sc, False)
    p = PICS + name + ".png"
    shoot(sc, p)
    label(p, p, 16, [(lab, pixel_x(sc, cam, Vector(game_to_blender((x, 0, 0))))) for lab, x in items])
    hide(made)
    return p


def beauty(sc, cam, radius, moods=(False, True)):
    made = []
    coll = DOME_COLL
    h, copies = place(OBS, raise_frames()[2][1], 0.0, 0.0, 165.0, 1.0, True, P)
    made += [h] + list(copies.values())
    for k, (x, z, yaw) in enumerate(((-1.6, 0.9, 190.0), (1.5, 1.2, 175.0), (0.9, -1.4, 200.0), (-1.2, -1.0, 160.0))):
        f, m = stand_in("Skeleton_Minion", "Running_C", CROWD, (1.0, 1.0, 1.0), x=x, lift=0.0, yaw=yaw, share=0.2 + 0.2 * k)
        for o in m:
            if o.name.startswith("standin"):
                o.location.y -= z   # game z is Blender -y
        made += m
    sc.frame_set(f)
    dome = add_dome((0.0, 0.0), radius, coll)
    made.append(dome)
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1100
    aim(cam, game_to_blender((0.0, 2.6, 0.0)), 12.5, 24.0, 22.0, game=True)
    outs = []
    for night in moods:
        mood(sc, night)
        glow_lights(copies, night)
        p = PICS + "beauty_%s_dome_%sm.png" % ("night" if night else "day", ("%.1f" % radius).replace(".", "_"))
        shoot(sc, p)
        outs.append(p)
    glow_lights(copies, False)
    hide(made)
    dome.hide_render = True
    return outs


sc, cam = ns["stage"]()
MAT = BO.material("creature", kit["palette"]())
OBS = ns["make_model"](SHAPES, PIV, KIDS, MAT)
tris = sum(len(p.vertices) - 2 for o in OBS if o.type == "MESH" for p in o.data.polygons)
print("GIANT parts", len(OBS), "triangles", tris)

if os.environ.get("GIANT_EXPORT"):   # into Art/Feel/enemies under the shield husk's name: world's art table reads Art/Feel first
    bpy.context.view_layer.update()
    exec(open(HERE + "export_enemy.py").read(), globals())
    export_enemy(OBS, "shield_husk")
    raise SystemExit(0)


STRIKE_LOCAL = tuple(round(c, 2) for c in CLUB_ROT @ Vector((0.0, CLUB_HEAD + 0.12, 0.45)) + FIST_C)


def hand_closeups(sc, cam):
    """Every held pose, the fist close up from two sides: from the little finger's side and the front (the fingers' curl round
    the grip), and from the thumb's side and above (the thumb over, the wrist's line). One row per hand."""
    walk0, raise_ = walk(0.0), dict(raise_frames())
    smash = dict(smash_frames())
    club = [("on the shoulder", walk0), ("head on the ground", raise_["held high: dome up"]), ("wind up", smash["wind up"]),
            ("over the head", smash["over the head"]), ("lands", smash["lands on the wall"]), ("recovers", smash["recovers"])]
    shield = [("carry", walk0), ("chest", raise_["plants, lifts"]), ("high", raise_["held high: dome up"]), ("lower", raise_["lowers: dome falls"])]
    sc.render.resolution_x, sc.render.resolution_y = 480, 480
    mood(sc, False)
    cam.data.sensor_fit, cam.data.lens = "AUTO", 50
    rows = []
    for what, frames, thumb in (("club", club, 1.0), ("shield", shield, -1.0)):
        for view, vdir in (("a", Vector((-thumb * 0.55, -0.15, 0.85))), ("b", Vector((thumb * 0.6, 0.5, -0.45)))):
            tiles = []
            for i, (name, pose) in enumerate(frames):
                h, copies = place(OBS, pose, 300.0 + 20 * i, 0.0, 0.0, 1.0, True, P)
                ob = next(c for o, c in copies.items() if o.name == P + "_" + what)
                m = ob.matrix_world
                at = m @ Vector(game_to_blender(FIST_C))
                d = (m.to_3x3() @ Vector(game_to_blender(vdir))).normalized()
                cam.location = at + d * 1.15
                cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
                bpy.context.view_layer.update()
                p = PICS + "hand_%s_%s_%d.png" % (what, view, i)
                shoot(sc, p)
                ang = WRISTS.get((what.upper(), name))
                txt = name if ang is None else "%s  bend %d" % (name, round(ang[0]))
                label(p, p, 14, [(txt, 240)])
                tiles.append(p)
                hide([h] + list(copies.values()))
            row = PICS + "hands_%s_%s.png" % (what, view)
            __import__("subprocess").run(["python3", REPO + "/docs/art/ballista/strip.py", row] + tiles, check=True)
            for t in tiles:
                os.remove(t)
            rows.append(row)
    sheet = PICS + "hands.png"
    __import__("subprocess").run(["python3", REPO + "/docs/art/ballista/strip.py", "-v", sheet] + rows, check=True)
    for r in rows:
        os.remove(r)
    return sheet


def fist_closeup(sc, cam):
    """The right fist on the club, large: walking with it on the shoulder, and the blow landing."""
    smash = dict(smash_frames())
    sc.render.resolution_x, sc.render.resolution_y = 900, 900
    mood(sc, False)
    cam.data.sensor_fit, cam.data.lens = "AUTO", 50
    tiles = []
    for i, (name, pose, vdir) in enumerate((("walking, club on the shoulder", walk(0.0), Vector((-0.55, -0.15, 0.85))),
                                            ("the blow lands", smash["lands on the wall"], Vector((-0.55, -0.15, 0.85))))):
        h, copies = place(OBS, pose, 400.0 + 20 * i, 0.0, 0.0, 1.0, True, P)
        ob = next(c for o, c in copies.items() if o.name == P + "_club")
        m = ob.matrix_world
        at = m @ Vector(game_to_blender(FIST_C))
        d = (m.to_3x3() @ Vector(game_to_blender(vdir))).normalized()
        cam.location = at + d * 1.0
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        bpy.context.view_layer.update()
        p = PICS + "fist_%d.png" % i
        shoot(sc, p)
        label(p, p, 18, [(name, 450)])
        tiles.append(p)
        hide([h] + list(copies.values()))
    out = PICS + "fist_on_club.png"
    __import__("subprocess").run(["python3", REPO + "/docs/art/ballista/strip.py", out] + tiles, check=True)
    for t in tiles:
        os.remove(t)
    return out


def plain(pose):
    return {part: [[m[0], round(float(m[1]), 2)] for m in moves] for part, moves in pose.items()}


def dump_poses():   # the pose table world plays, from the same functions as the pictures
    import json
    poses = {"walk_%.3f" % t: plain(walk(t)) for t in [i * WALK_T / 8 for i in range(8)]}
    for lab, pose in raise_frames()[1:]:
        poses["raise_" + lab.split(":")[0].replace(", ", "_").replace(" ", "_")] = plain(pose)
    for lab, pose in smash_frames():
        poses["smash_" + lab.replace(" ", "_")] = plain(pose)
    for k in ("carry", "chest", "high", "lower"):
        poses["shield_" + k] = plain(SHIELD[k])
    for k in CLUB:
        poses["club_" + k] = plain(CLUB[k])
    piv = {o.name: [round(c, 3) for c in PIV[o.name]] for o in OBS}
    kp = {}
    exec(open(HERE + "key_points.py").read(), kp)
    pts = {"club_head": (P + "_club", CLUB_ROT @ Vector((0.0, CLUB_HEAD, 0.0)) + FIST_C),
           "club_strike_face": (P + "_club", Vector(STRIKE_LOCAL)),
           "hand_r": (P + "_club", FIST_C), "hand_l": (P + "_shield", FIST_C),
           "shield_centre": (P + "_shield", SHIELD_ROT @ SH_CENTRE + FIST_C),
           "head": (P + "_head", Vector((0.0, 0.22, 0.06)))}
    kids = {k: v for k, v in KIDS.items()}
    for o in OBS:   # the glow children split off by the kit
        if o.parent is not None:
            kids[o.name] = o.parent.name
    allpiv = {o.name: PIV[o.name] for o in OBS}
    strike = kp["point"](allpiv, kids, poses["smash_lands_on_the_wall"], P + "_club", Vector(STRIKE_LOCAL))
    notes = {
        "root": "joints, poses and points share one frame: x right, y up, z forward, origin on the ground under the middle (the feet frame). The hips joint is at (0, %.2f, 0) in it; in the exported model every part's node sits at its joint measured from that same origin" % HIP,
        "walk_period_s": WALK_T, "walk": "8 poses over one period, the club on the right shoulder, the shield held in guard at the left front",
        "raise_order": ["walk_0.000", "raise_plants_lifts", "raise_held_high", "raise_lowers"],
        "raise_timing_s": {"plants_lifts": 0.35, "held_high": 0.35, "hold while the dome stands": "-", "lowers": 0.4, "back_to_walk": 0.4},
        "smash_order": ["smash_wind_up", "smash_over_the_head", "smash_lands_on_the_wall", "smash_recovers"],
        "smash_timing_s": {"wind_up": 0.55, "over_the_head": 0.2, "lands_on_the_wall": 0.12, "recovers": 0.5, "back_to_walk": 0.4},
        "arms": "each arm is solved so its hand stays on its grip; take the left arm and shield from one pose and the right arm and club from another freely (smash with the shield up: the raise_held_high left side with the smash right side), but never mix an arm with another pose's forearm or held part",
        "strike_point": "the club's skull face: club part local (%.2f, %.2f, %.2f); at smash_lands_on_the_wall it is at (%.2f, %.2f, %.2f): %.2f m up and %.2f m ahead of the root (shield_husk.points.json has it for every pose)" % (*STRIKE_LOCAL, *strike, strike[1], strike[2]),
        "hands": "each hand is part of what it holds: shield_husk_club and shield_husk_shield turn at the wrists (their joints), the fist closed round the grip inside them",
        "glow": "shield_husk_shield_glow is the shield's face: brighten it while the dome stands; shield_husk_torso_glow the heart, shield_husk_head_glow the eyes",
        "shield_burnt": "hide shield_husk_shield (its glow is its child) when the shield burns",
    }
    json.dump({"joints": piv, "poses": poses, "notes": notes}, open(HERE + "poses/shield_husk.json", "w"), indent=1)
    print("wrote", HERE + "poses/shield_husk.json", len(poses), "poses")
    kp["write"](HERE + "poses/shield_husk.points.json", allpiv, kids, poses, pts)
    # the same point through Blender's own scene, to prove the written rule is the pictures' rule
    h, copies = place(OBS, poses["smash_lands_on_the_wall"], 0.0, 0.0, 0.0, 1.0, False, P)
    c = next(c for o, c in copies.items() if o.name == P + "_club")
    w = c.matrix_world @ Vector(game_to_blender(pts["club_head"][1]))
    print("CHECK club head at smash_lands, Blender scene", [round(v, 3) for v in (-w.x, w.z, -w.y)],
          "key_points", kp["point"]({o.name: PIV[o.name] for o in OBS}, kids, poses["smash_lands_on_the_wall"], P + "_club", pts["club_head"][1]))
    hide([h] + list(copies.values()))

GLOW = emission_mat("glow_light", GLOW_RGB, 1.6)
for o in OBS:
    if o.name.endswith("_glow"):
        o.data.materials[0] = GLOW
DOME_MAT = dome_mat()
DOME_COLL = bpy.data.collections.new("domes")
sc.collection.children.link(DOME_COLL)
outline(sc, DOME_COLL)
jobs = os.environ.get("GIANT_JOBS", "row,walk,raise,smash,beauty").split(",")
outs = []
if "row" in jobs:
    outs += row(sc, cam)
if "walk" in jobs:
    outs.append(strip(sc, cam, "walk", [("walk %.2f s" % t, walk(t)) for t in (0.0, 0.55, 1.1, 1.65)], 90.0, 4.2, 2.0, 22.0))
if "raise" in jobs:
    a = strip(sc, cam, "raise_front", raise_frames(), 160.0, 5.0, 2.6, 26.0, pitch=30.0)
    b = strip(sc, cam, "raise_side", raise_frames(), 90.0, 5.0, 2.6, 26.0, pitch=8.0)
    p = PICS + "raise.png"
    __import__("subprocess").run(["python3", REPO + "/docs/art/ballista/strip.py", "-v", p, a, b], check=True)
    outs.append(p)
if "smash" in jobs:
    outs.append(strip(sc, cam, "smash", smash_frames(), 90.0, 5.5, 2.3, 30.0, wall=2))
if "beauty" in jobs:
    outs += beauty(sc, cam, 4.5)
if "hands" in jobs:
    outs.append(hand_closeups(sc, cam))
if "fist" in jobs:
    outs.append(fist_closeup(sc, cam))
print("PICTURES", outs)
if os.environ.get("GIANT_POSES"):
    dump_poses()
