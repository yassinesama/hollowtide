"""The three towers at the great ballista's level of detail (Yassine, 17 Nov: "The ballista great job btw. I want similar
level of detail now for the volley and even redo the normal tower. Also the catapult should evolve.").

One family of trestles: log legs leaning in, X or knee braces with rope lashings where they cross, ring beams, plank decks
with seams, rope rails on posts, ladders. Part names and pivots stay exactly as today (build_oak.py's PIVOTS and CHILDREN
for the arrow tower and the catapult, build_wood_set.py's for the volley tower), so feel's and world's code keep working.

- arrow_tower (and arrow_tower_stone): still the small basic one, one oak bow shooting level, lower and lighter.
- volley_tower: the trestle grown up: a bow frame on a yoke and turntable, a release bar that looses all twelve, a winch
  to re-draw, arrow tubs. New parts: volley_tower_release (child of the rack, the latches: turn about local x to loose),
  volley_tower_winch (child of the rack, spin about local x to re-draw).
- catapult: the volley tower's stone age evolution: the same trestle heavier, on stone piers, a throwing arm with a cup
  and stone weights, a winch, a pile of rocks.

Run in Blender after build_wood_set.py is loaded (NO_BUILD = True): it gives oak, Shape, assemble, pose, tris, ladder,
small_arrow and the volley's constants. Exports only with export=True.
"""
import math
import os
import random

import bpy
from mathutils import Vector

from build_oak import PEG_R   # noqa: E402

TOWERS_OUT = os.path.join(OUT, "towers")      # review copies; the game files go to GAME_OUT once design says so


# ---------------------------------------------------------------- the shared trestle

def lash(s, at, r=0.075, high=0.08):
    x, y, z = at
    s.lathe((x, y - high / 2, z), (x, y + high / 2, z), [(0, r), (1, r)], "rope", sides=6, smooth=False)


def trestle(s, foot, top, deck, leg_r, x_braces=True, knee=False, stone_piers=0.0, post_up=0.0, colour="frame"):
    """Four legs from (+-foot, +-foot) on the ground (or on stone piers that high) leaning in to (+-top, +-top) under the
    deck; braces on each side and a ring beam; corner posts carried on up post_up over the deck for a rail."""
    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    base = stone_piers

    def on_leg(cx, cz, y):
        f = (y - base) / max(0.01, deck - base)
        return (cx * (foot + (top - foot) * f), y, cz * (foot + (top - foot) * f))

    for cx, cz in corners:
        if stone_piers > 0:     # a stone pier: two courses of rough blocks and a cap
            x, z = cx * foot, cz * foot
            s.box((x, stone_piers * 0.28, z), (0.62, stone_piers * 0.56, 0.62), "stone_dark", chamfer=0.04)
            s.box((x, stone_piers * 0.78, z), (0.54, stone_piers * 0.44, 0.54), "stone", chamfer=0.04)
        else:
            s.box((cx * foot, 0.06, cz * foot), (0.3, 0.12, 0.3), "peg", chamfer=0.0)
        s.cyl(on_leg(cx, cz, base), on_leg(cx, cz, deck + post_up), leg_r, colour, sides=7, chamfer=0.0)
        lash(s, on_leg(cx, cz, deck - 0.2), leg_r + 0.025)
    ring = deck - 0.24
    for i in range(4):
        (ax, az), (bx, bz) = corners[i], corners[(i + 1) % 4]
        s.beam(on_leg(ax, az, ring), on_leg(bx, bz, ring), 0.085, "table")
        if x_braces:
            lo, hi = base + 0.28, ring - 0.06
            s.beam(on_leg(ax, az, lo), on_leg(bx, bz, hi), 0.065, colour)
            s.beam(on_leg(bx, bz, lo), on_leg(ax, az, hi), 0.065, colour)
            mid = [(p + q) / 2 for p, q in zip(on_leg(ax, az, (lo + hi) / 2), on_leg(bx, bz, (lo + hi) / 2))]
            lash(s, mid, 0.07)
        if knee:                # knee braces in the corners only, so a belt can pass under the middle of any side
            for (px, pz), (qx, qz) in (((ax, az), (bx, bz)), ((bx, bz), (ax, az))):
                a = on_leg(px, pz, ring - 0.7)
                b = on_leg(px, pz, ring)
                b = (b[0] + (qx - px) * 0.28, b[1], b[2] + (qz - pz) * 0.28)
                s.beam(a, b, 0.07, colour)
    return on_leg


def deck_boards(s, half, y, thick=0.16, planks=4):
    s.box((0.0, y - thick / 2, 0.0), (2 * half, thick, 2 * half), "frame", chamfer=0.015)
    w = 2 * half / planks
    for k in range(planks):
        s.box((-half + w * (k + 0.5), y + 0.005, 0.0), (w - 0.03, 0.02, 2 * half - 0.08), "table", chamfer=0.0)


def rope_rail(s, pts, y):
    for a, b in zip(pts, pts[1:]):
        s.cyl((a[0], y, a[1]), (b[0], y - 0.02, b[1]), 0.018, "rope", sides=4, chamfer=0.0)


def tub_of_arrows(s, x, y, z, n=5, colour="frame"):
    s.lathe((x, y, z), (x, y + 0.24, z), [(0, 0.14), (1, 0.16)], colour, sides=8, smooth=False)
    lash(s, (x, y + 0.12, z), 0.165, 0.04)
    for k in range(n):
        a = 2 * math.pi * k / n
        px, pz = x + 0.08 * math.cos(a), z + 0.08 * math.sin(a)
        s.cyl((px, y + 0.1, pz), (px + 0.025 * math.cos(a), y + 0.7, pz + 0.025 * math.sin(a)), 0.012, "cut", sides=4, chamfer=0.0)
        s.box((px + 0.025 * math.cos(a), y + 0.62, pz + 0.025 * math.sin(a)), (0.05, 0.12, 0.012), "plank", chamfer=0.0)


# ---------------------------------------------------------------- 1. the arrow tower, redone

A = "arrow_tower"


def arrow_frame(stone=False):
    t = Shape(A + "_frame")
    d = oak.DECK_Y
    if stone:                   # option D kept: a cut stone body under the deck, oak posts above it
        body = d - 0.28
        oak.stone_body(t, body)
        for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            t.cyl((cx * 0.68, body + 0.06, cz * 0.68), (cx * 0.68, d + 0.42, cz * 0.68), 0.1, "frame", sides=7, chamfer=0.0)
        cap = lambda cx, cz: (cx * 0.68, d + 0.42, cz * 0.68)
    else:
        on_leg = trestle(t, 0.82, 0.68, d, 0.1, post_up=0.42)
        cap = lambda cx, cz: on_leg(cx, cz, d + 0.42)
    deck_boards(t, 0.85, d - 0.0, planks=3)
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x, y, z = cap(cx, cz)
        t.lathe((x, y, z), (x, y + 0.06, z), [(0, 0.1), (1, 0.0)], "peg", sides=7, smooth=False)
    # shield boards on the north, east and west edges: three planks each, low enough for the level shot over them
    for side in ((0, 1), (1, 0), (-1, 0)):
        for k in (-1, 0, 1):
            if side[1]:
                t.box((k * 0.42, d + 0.17, side[1] * 0.8), (0.38, 0.3, 0.05), "plank" if k == 0 else "table", chamfer=0.01)
            else:
                t.box((side[0] * 0.8, d + 0.17, k * 0.42), (0.05, 0.3, 0.38), "plank" if k == 0 else "table", chamfer=0.01)
        for k in (-0.6, 0.6):   # a bar across the backs
            p = (k, d + 0.24, side[1] * 0.83) if side[1] else (side[0] * 0.83, d + 0.24, k)
            q = (k, d + 0.08, side[1] * 0.83) if side[1] else (side[0] * 0.83, d + 0.08, k)
            t.beam(p, q, 0.03, "frame")
    rope_rail(t, [(-0.68, -0.68), (0.68, -0.68)], d + 0.36)        # the open south side has a rope across
    if not stone:
        ladder(t, 0.0, -0.94, -0.82, d, 5)
    return t


def arrow_parts(stone=False):
    real_sweep = oak.Shape.sweep

    def sweep(self, path, seg, l, r, y0, y1, colour, chamfer=0.015):
        if self.name.startswith(A + "_limb_") and colour == "iron":
            colour = "bark"
        return real_sweep(self, path, seg, l, r, y0, y1, colour, chamfer)

    oak.Shape.sweep = sweep
    try:
        shapes = oak.build_tower(A, stone)
    finally:
        oak.Shape.sweep = real_sweep
    return [arrow_frame(stone)] + [s for s in shapes if not s.name.endswith("_frame")]


A_PIVOTS = {k: v for k, v in oak.PIVOTS.items() if k.startswith(A + "_")}
A_CHILDREN = {k: v for k, v in oak.CHILDREN.items() if k.startswith(A + "_")}


# ---------------------------------------------------------------- 2. the volley tower, at the ballista's level

def volley_frame_big():
    t = Shape(V + "_frame")
    on_leg = trestle(t, 0.83, 0.7, V_DECK, 0.105, post_up=0.36)
    deck_boards(t, 0.86, V_DECK, planks=4)
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x, _, z = on_leg(cx, cz, V_DECK + 0.36)
        t.lathe((x, V_DECK + 0.36, z), (x, V_DECK + 0.42, z), [(0, 0.105), (1, 0.0)], "peg", sides=7, smooth=False)
    x0 = on_leg(-1, -1, V_DECK + 0.3)[0]
    rope_rail(t, [(x0, x0), (x0, -x0), (-x0, -x0), (-x0, x0)], V_DECK + 0.3)       # west, north and east; the ladder side open
    ladder(t, 0.0, -0.94, -0.82, V_DECK, 4)
    for x in (-0.55, 0.55):     # two tubs of spare arrows at the foot, by the ladder
        tub_of_arrows(t, x, 0.0, -0.72)
    for k in range(3):          # a sheaf lying along the north edge of the deck, tied
        t.cyl((-0.45, V_DECK + 0.03 + k * 0.025, 0.74 - k * 0.02), (0.35, V_DECK + 0.03 + k * 0.025, 0.74 - k * 0.02), 0.012, "cut", sides=4, chamfer=0.0)
    lash(t, (-0.1, V_DECK + 0.05, 0.73), 0.05, 0.04)
    return t


def volley_swivel_big():
    sw = Shape(V + "_swivel")
    sw.lathe((0.0, 0.0, 0.0), (0.0, 0.1, 0.0), [(0, 0.46), (1, 0.42)], "table", sides=12, smooth=False)
    sw.lathe((0.0, 0.1, 0.0), (0.0, 0.14, 0.0), [(0, 0.26), (1, 0.24)], "frame", sides=10, smooth=False)
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 6
        sw.cyl((0.42 * math.sin(a), 0.05, 0.42 * math.cos(a)), (0.58 * math.sin(a), 0.05, 0.58 * math.cos(a)), 0.026, "peg", sides=4, chamfer=0.0)
    sw.box((0.0, 0.17, 0.0), (1.6, 0.1, 0.2), "frame", chamfer=0.012)
    for sx in (-1.0, 1.0):      # two cheeks with a brace fore and aft, and a lashing at the top
        sw.box((sx * 0.75, (0.17 + V_RACK_UP + 0.12) / 2, 0.0), (0.09, V_RACK_UP - 0.02, 0.2), "frame", chamfer=0.0)
        sw.beam((sx * 0.75, 0.2, -0.36), (sx * 0.75, V_RACK_UP - 0.22, -0.05), 0.05, "frame")
        sw.beam((sx * 0.75, 0.2, 0.36), (sx * 0.75, V_RACK_UP - 0.22, 0.05), 0.05, "frame")
        sw.cyl((sx * 0.8, V_RACK_UP, 0.0), (sx * 0.86, V_RACK_UP, 0.0), 0.055, "peg", sides=8, chamfer=0.0)
        lash(sw, (sx * 0.75, V_RACK_UP - 0.18, 0.0), 0.11, 0.06)
    # the trigger: a short lever on the right cheek, its rope going up to the release bar
    sw.beam((0.85, 0.3, -0.05), (0.85, 0.62, -0.25), 0.035, "peg")
    sw.lathe((0.85, 0.6, -0.25), (0.85, 0.66, -0.27), [(0, 0.04), (1, 0.04)], "pot_red", sides=6, smooth=False)
    return sw


def tipped(p):
    a = math.radians(V_TILT)
    c, s = math.cos(a), math.sin(a)
    return (p[0], p[1] * c - p[2] * s, p[1] * s + p[2] * c)


V_NOCK_Z = V_BOW_FRONT - V_BOW_ARC * (1 - math.cos(V_BOW_SPREAD)) - V_DRAW
V_RELEASE_LOCAL = (0.66, -0.48, V_NOCK_Z)       # the release bar's hinge, rack frame before the lean
V_WINCH_LOCAL = (0.0, -0.62, -0.18)             # the winch drum's axle under the rack's back


def volley_rack_big():
    shapes = volley_rack()
    r = shapes[0]
    for sx in (-1.0, 1.0):      # lashings where the frame joins, and a rope from each corner to the winch
        for y in (-0.48, 0.48):
            lash(r, (sx * 0.66, y, V_BOW_FRONT), 0.06, 0.05)
    for sx in (-1.0, 1.0):      # the winch's two hangers under the back
        r.box((sx * 0.5, -0.56, -0.15), (0.05, 0.16, 0.08), "frame", chamfer=0.0)
    rel = Shape(V + "_release")  # three latch bars holding the twelve nocks and the upright joining them: turn about local x to loose
    for y in V_ROWS:
        rel.box((-0.66, y + 0.04 + 0.48, 0.0), (1.28, 0.03, 0.04), "peg", chamfer=0.0)
    rel.box((0.0, 0.48, 0.0), (0.05, 1.0, 0.05), "frame", chamfer=0.0)
    rel.cyl((0.0, 0.0, 0.02), (0.18, -0.12, 0.02), 0.014, "rope", sides=4, chamfer=0.0)   # the trigger rope's end
    w = Shape(V + "_winch")      # the drum that winds the twelve strings back: spin about local x
    w.cyl((-0.48, 0.0, 0.0), (0.48, 0.0, 0.0), 0.03, "peg", sides=6, chamfer=0.0)
    w.lathe((-0.3, 0.0, 0.0), (0.3, 0.0, 0.0), [(0, 0.08), (0.1, 0.06), (0.9, 0.06), (1, 0.08)], "frame", sides=8)
    w.cyl((-0.22, 0.0, 0.0), (0.22, 0.0, 0.0), 0.066, "rope", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):
        for k in range(4):
            a = math.pi / 2 * k + (math.pi / 4 if sx > 0 else 0.0)
            w.beam((sx * 0.5, 0.0, 0.0), (sx * 0.5, 0.17 * math.sin(a), 0.17 * math.cos(a)), 0.025, "frame")
    for s in (rel, w):
        s.tip(V_TILT)
    return shapes + [rel, w]


def volley_pivots():
    p = dict(V_PIVOTS)
    rx, ry, rz = V_RACK
    for name, local in ((V + "_release", V_RELEASE_LOCAL), (V + "_winch", V_WINCH_LOCAL)):
        t = tipped(local)
        p[name] = (rx + t[0], ry + t[1], rz + t[2])
    return p


V2_CHILDREN = {**V_CHILDREN, V + "_release": V + "_rack", V + "_winch": V + "_rack"}


# ---------------------------------------------------------------- 3. the catapult, the volley tower grown into stone

C = "catapult"
C_DECK = oak.CAT_DECK
C_TURN = (0.0, C_DECK, 0.0)
C_ARM = (0.0, C_DECK + 0.52, 0.05)
C_WINCH = (0.0, C_DECK + 0.38, 0.58)
C_ARM_LONG, C_ARM_SHORT = 1.05, 0.42


def catapult_frame():
    t = Shape(C + "_frame")
    on_leg = trestle(t, 1.17, 1.12, C_DECK, 0.14, x_braces=False, knee=True, stone_piers=0.5, post_up=0.4)
    deck_boards(t, 1.32, C_DECK, planks=5)
    for k in range(-2, 3):      # seams across the boards
        t.box((0.0, C_DECK + 0.017, k * 0.5), (2.56, 0.008, 0.02), "seam", chamfer=0.0)
    pts = []
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x, _, z = on_leg(cx, cz, C_DECK + 0.4)
        t.lathe((x, C_DECK + 0.4, z), (x, C_DECK + 0.47, z), [(0, 0.14), (1, 0.0)], "peg", sides=7, smooth=False)
        pts.append((x, z))
    for a, b in zip(pts, pts[1:] + pts[:1]):
        t.beam((a[0], C_DECK + 0.3, a[1]), (b[0], C_DECK + 0.3, b[1]), 0.06, "table")
    rng = random.Random(41)    # the rock pile in the north-east corner, and two on the ground by the south-west pier
    for k in range(6):
        t.lump((0.85 + rng.uniform(-0.2, 0.2), C_DECK + 0.12 + (0.14 if k > 3 else 0.0), 0.85 + rng.uniform(-0.2, 0.2)),
               rng.uniform(0.12, 0.16), (1.0, 0.85, 1.0), "stone" if k % 2 else "stone_dark", rng)
    for x, z in ((-0.85, -1.35), (-0.55, -1.38)):
        t.lump((x, 0.13, z), 0.14, (1.0, 0.8, 1.0), "stone_dark", rng)
    t.crate(-0.9, C_DECK, 0.85, 0.4, 0.4, 0.26)
    return t


def catapult_turn():
    s = Shape(C + "_turn")       # the turntable and the machine's A-frames: turn about local y
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.09, 0.0), [(0, 1.0), (0.5, 1.02), (1, 0.98)], "table", sides=14)
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.05, 0.0), [(0, 1.05), (1, 1.05)], "bark", sides=14, smooth=False)   # a rim of bent oak, no iron
    for k in range(8):
        a = 2 * math.pi * k / 8 + math.pi / 8
        s.cyl((0.95 * math.sin(a), 0.05, 0.95 * math.cos(a)), (1.12 * math.sin(a), 0.05, 1.12 * math.cos(a)), 0.03, "peg", sides=4, chamfer=0.0)
    for x in (-0.44, 0.44):
        s.box((x, 0.18, 0.0), (0.16, 0.16, 1.8), "frame", chamfer=0.015)              # the two sills
        for z in (-0.55, 0.62):                                                          # an A-frame each side: two legs to the axle
            s.beam((x, 0.24, z), (x * 0.82, 0.54, 0.05), 0.075, "frame")
        lash(s, (x * 0.82, 0.5, 0.05), 0.1, 0.06)
        s.box((x * 0.82, 0.52, 0.05), (0.12, 0.12, 0.16), "peg", chamfer=0.01)        # the bearing block
    for z in (-0.75, 0.75):
        s.box((0.0, 0.3, z), (0.98, 0.1, 0.12), "frame", chamfer=0.012)
    # two tall uprights and the top beam the arm stops against at the end of its throw: the machine's height
    for x in (-0.46, 0.46):
        s.beam((x, 0.26, -0.55), (x, 1.5, -0.25), 0.09, "frame")
        s.beam((x, 0.26, 0.2), (x, 1.2, -0.2), 0.06, "frame")
        lash(s, (x, 1.18, -0.25), 0.1, 0.05)
    s.box((0.0, 1.5, -0.25), (1.06, 0.14, 0.16), "table", chamfer=0.012)
    s.box((0.0, 1.42, -0.25), (0.3, 0.06, 0.2), "rope", chamfer=0.0)        # the padding the arm strikes
    s.box((0.0, 0.24, -0.62), (0.98, 0.1, 0.12), "frame", chamfer=0.012)
    s.beam((0.0, 0.32, -0.75), (0.0, 0.42, -0.9), 0.05, "frame")                        # the stop post the cocked arm rests on
    s.box((0.0, 0.43, -0.9), (0.22, 0.04, 0.1), "rope", chamfer=0.0)
    for x in (-0.32, 0.32):                                                              # the winch's bearings on the back beam
        s.box((x, 0.36, 0.58), (0.07, 0.14, 0.12), "frame", chamfer=0.01)
    return s


def catapult_arm():
    a = Shape(C + "_arm")        # level and cocked, the cup to the south: the throw swings it up about local x
    a.beam((0.0, 0.0, C_ARM_SHORT), (0.0, 0.0, -C_ARM_LONG), 0.085, "table")
    a.cyl((-0.42, 0.0, 0.0), (0.42, 0.0, 0.0), 0.06, "peg", sides=8, chamfer=0.0)          # the axle through the frames
    for z in (-0.35, -0.7):
        lash(a, (0.0, 0.0, z), 0.08, 0.05)
    a.lathe((0.0, 0.0, -C_ARM_LONG - 0.03), (0.0, 0.16, -C_ARM_LONG - 0.03), [(0, 0.08), (1, 0.21)], "peg", sides=8)   # the cup
    rng = random.Random(53)    # stone weights lashed on the short end: the counterweight
    for k, (x, z) in enumerate(((-0.11, 0.3), (0.11, 0.3), (0.0, 0.38), (0.0, 0.22))):
        a.lump((x, 0.1 + (0.1 if k == 2 else 0.0), z), 0.11, (1.0, 0.8, 1.0), "stone" if k % 2 else "stone_dark", rng)
    a.box((0.0, 0.06, 0.3), (0.34, 0.06, 0.3), "frame", chamfer=0.01)
    lash(a, (0.0, 0.1, 0.3), 0.2, 0.05)
    st = Shape(C + "_stone")     # the loaded stone in the cup, child of the arm at its origin: hide it on the shot
    st.lump((0.0, 0.2, -C_ARM_LONG - 0.03), 0.14, (1.0, 0.9, 1.0), "stone", random.Random(31))
    w = Shape(C + "_winch")      # the drum that winds the arm back down: spin about local x
    w.cyl((-0.32, 0.0, 0.0), (0.32, 0.0, 0.0), 0.035, "peg", sides=6, chamfer=0.0)
    w.lathe((-0.24, 0.0, 0.0), (0.24, 0.0, 0.0), [(0, 0.12), (0.1, 0.085), (0.9, 0.085), (1, 0.12)], "frame", sides=10)
    w.cyl((-0.15, 0.0, 0.0), (0.15, 0.0, 0.0), 0.095, "rope", sides=10, chamfer=0.0)
    for sx in (-1.0, 1.0):
        for k in range(4):
            ang = math.pi / 2 * k + (math.pi / 4 if sx > 0 else 0.0)
            w.beam((sx * 0.3, 0.0, 0.0), (sx * 0.3, math.sin(ang) * 0.24, math.cos(ang) * 0.24), 0.035, "frame")
    return [a, st, w]


C_PIVOTS = {k: v for k, v in oak.PIVOTS.items() if k.startswith(C + "_")}
C_CHILDREN = {k: v for k, v in oak.CHILDREN.items() if k.startswith(C + "_")}


# ---------------------------------------------------------------- build

def build_towers(export_to=None):
    mat = bpy.data.materials["oak"]
    made = {}
    made[A] = assemble(arrow_parts(), mat, A_PIVOTS, A_CHILDREN, empties=[A + "_nock"])
    made[V] = assemble([volley_frame_big(), volley_swivel_big()] + volley_rack_big(), mat, volley_pivots(), V2_CHILDREN)
    made[C] = assemble([catapult_frame(), catapult_turn()] + catapult_arm(), mat, C_PIVOTS, C_CHILDREN)
    if export_to:
        os.makedirs(export_to, exist_ok=True)
        for name, obs in made.items():
            oak.export(os.path.join(export_to, name + ".glb"), obs)
    for name, obs in made.items():
        print(name, "tris", tris(obs))
    return made


def build_stone_arrow_tower(export_to=None):
    """The stone variant, built after the oak one has been exported (the same part names)."""
    mat = bpy.data.materials["oak"]
    obs = assemble(arrow_parts(stone=True), mat, A_PIVOTS, A_CHILDREN, empties=[A + "_nock"])
    if export_to:
        oak.export(os.path.join(export_to, A + "_stone.glb"), obs)
    print("arrow_tower_stone tris", tris(obs))
    return obs
