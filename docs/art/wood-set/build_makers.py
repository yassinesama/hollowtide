"""Stand-in models for two level 2 chain makers (content, 17 Nov), in the oak family: 3 by 3 on the makers' plank deck,
in at the north mouth (+z), out at the south mouth (-z), one moving part each, same palette and rules as build_oak.py.

- stick_maker: 1 plank in, 2 arrow sticks out. A pole lathe on the long table: a spring pole over it, its cord down to
  a treadle, and between two poppets the stick being turned. Moving part: stick_maker_spindle, spin about local z.
- point_maker: 1 stone in, 3 stone points out. A knapping trip hammer: a stone anvil on a stump, a hammer on a pivot beam
  between two posts. Moving part: point_maker_hammer, pivot on the beam, rest down on the anvil, lift is rx +35.
- items: item_stick (a tied bundle of sticks) and item_stone_point (three points on a little tray), 0.6 long, along z.

Run in Blender after build_wood_set.py is loaded (NO_BUILD = True, it gives oak, Shape, assemble, pose).
Writes into Art/Feel/wood-set/ only when export=True.
"""
import math
import os

import bpy
from mathutils import Vector

from build_oak import maker_deck, table_frame, build_plank, build_stone, TOP, PEG_R, RAIL_LOW   # noqa: E402

STICK, POINT = "stick_maker", "point_maker"
SPINDLE = (0.0, TOP + 0.26, 0.0)
HAMMER = (0.0, 0.92, 0.6)
STICK_LONG = 0.6


def stick_bundle(s, at, n=5, long=STICK_LONG, r=0.028):
    """Sticks lying along z, tied with two rope bands."""
    x0, y0, z0 = at
    spots = [(-0.06, 0.0), (0.0, 0.0), (0.06, 0.0), (-0.03, 0.05), (0.03, 0.05), (0.0, 0.1)][:n]
    for dx, dy in spots:
        s.cyl((x0 + dx, y0 + r + dy, z0 - long / 2), (x0 + dx, y0 + r + dy, z0 + long / 2), r, "cut", sides=5, chamfer=0.0)
    for z in (-long * 0.3, long * 0.3):
        s.lathe((x0, y0 + 0.05, z0 + z - 0.02), (x0, y0 + 0.05, z0 + z + 0.02), [(0, 0.11), (1, 0.11)], "rope", sides=6, smooth=False)


def stone_point(s, at, colour="stone"):
    """One knapped point lying flat, tip to +z: a flattened four-sided spike."""
    x, y, z = at
    s.lathe((x, y + 0.03, z - 0.1), (x, y + 0.03, z + 0.12), [(0, 0.035), (0.35, 0.06), (1, 0.0)], colour, sides=4, smooth=False)


def build_stick_maker():
    t = table_frame(STICK, 0.05)
    maker_deck(t)
    for z in (-0.36, 0.36):        # the two poppets holding the spindle
        t.box((0.0, TOP + 0.16, z), (0.14, 0.32, 0.1), "frame", chamfer=0.012)
        t.cyl((0.0, SPINDLE[1], z - 0.06), (0.0, SPINDLE[1], z + 0.06), 0.03, "peg", sides=6, chamfer=0.0)
    # the spring pole: from a post at the back corner, bending up and over the lathe; its cord comes down to the
    # spindle and on to the treadle on the deck
    base = (-1.15, 0.0, 1.0)
    t.cyl(base, (-1.15, 0.9, 1.0), 0.08, "frame", sides=6, chamfer=0.0)
    pts = [(-1.15, 0.85, 1.0), (-0.85, 1.35, 0.75), (-0.45, 1.62, 0.45), (-0.05, 1.68, 0.12)]
    for a, b in zip(pts, pts[1:]):
        t.cyl(a, b, 0.035, "bark", sides=5, chamfer=0.0)
    t.cyl(pts[-1], (0.0, SPINDLE[1] + 0.05, 0.12), 0.01, "rope", sides=4, chamfer=0.0)
    t.cyl((0.0, SPINDLE[1] - 0.05, 0.12), (0.4, 0.1, 0.12), 0.01, "rope", sides=4, chamfer=0.0)
    t.box((0.4, 0.08, 0.2), (0.5, 0.04, 0.16), "plank", chamfer=0.006)                    # the treadle board
    t.box((0.62, 0.1, 0.42), (0.06, 0.08, 0.06), "peg", chamfer=0.0)
    plank = build_plank("x")[0]                                                            # planks waiting at the back
    for k in range(3):
        t.merge(plank, (0.95, 0.07 + k * 0.08, 0.95), turned=True)
    stick_bundle(t, (-0.95, 0.07, -0.9))                                                   # sticks done, at the front
    stick_bundle(t, (-0.95, 0.2, -0.9), n=3)
    # 18 Nov, more to look at: curled shavings under the lathe, a rack of chisels on a post, the turner's stool
    for k, (x, z) in enumerate(((0.22, -0.1), (0.3, 0.12), (-0.25, 0.05), (0.18, 0.3), (-0.2, -0.25))):
        t.lathe((x, TOP + 0.0, z), (x, TOP + 0.05, z), [(0, 0.06), (0.5, 0.075), (1, 0.03)], "plank" if k % 2 else "slat", sides=6, smooth=False)
    t.box((1.05, 0.5, -0.3), (0.06, 0.9, 0.06), "frame", chamfer=0.0)
    t.box((1.0, 0.72, -0.3), (0.04, 0.06, 0.5), "table", chamfer=0.0)
    for k in range(4):
        z = -0.48 + k * 0.12
        t.cyl((0.98, 0.76, z), (0.98, 0.56, z), 0.012, "bark", sides=4, chamfer=0.0)
        t.box((0.98, 0.52, z), (0.02, 0.08, 0.035), "iron", chamfer=0.0)
    t.lathe((-0.45, 0.07, -0.35), (-0.45, 0.38, -0.35), [(0, 0.1), (1, 0.13)], "bark", sides=8, smooth=False)
    t.lathe((-0.45, 0.38, -0.35), (-0.45, 0.42, -0.35), [(0, 0.15), (1, 0.15)], "cut", sides=8, smooth=False)
    sp = Shape(STICK + "_spindle")     # the stick being turned, on its centres: spin it about local z
    sp.cyl((0.0, 0.0, -0.3), (0.0, 0.0, 0.3), 0.035, "cut", sides=6, chamfer=0.0)
    for z in (-0.12, 0.04, 0.18):
        sp.lathe((0.0, 0.0, z - 0.015), (0.0, 0.0, z + 0.015), [(0, 0.045), (1, 0.045)], "plank", sides=6, smooth=False)
    sp.lathe((0.0, 0.0, 0.08), (0.0, 0.0, 0.14), [(0, 0.05), (1, 0.05)], "rope", sides=6, smooth=False)   # the cord's turns
    return [t, sp]


def build_point_maker():
    t = Shape(POINT + "_frame")
    maker_deck(t)
    t.cyl((0.0, 0.07, 0.0), (0.0, 0.42, 0.0), 0.3, "bark", sides=10, chamfer=0.015)       # the stump
    t.box((0.0, 0.52, -0.02), (0.46, 0.2, 0.42), "stone", chamfer=0.03)                   # the anvil stone
    for x, z, c in ((-0.12, 0.05, "stone"), (0.1, -0.08, "stone_dark"), (0.02, 0.1, "stone")):
        stone_point(t, (x, 0.62, z), c)
    for sx in (-1.0, 1.0):              # the hammer's frame: two posts and the pivot beam at the back
        t.cyl((sx * 0.5, 0.07, HAMMER[2]), (sx * 0.5, HAMMER[1] + 0.12, HAMMER[2]), 0.08, "frame", sides=8, chamfer=0.015)
        t.beam((sx * 0.5, 0.07, HAMMER[2] + 0.45), (sx * 0.5, HAMMER[1] - 0.2, HAMMER[2]), 0.05, "frame")
    t.cyl((-0.58, HAMMER[1], HAMMER[2]), (0.58, HAMMER[1], HAMMER[2]), 0.045, "peg", sides=8, chamfer=0.0)
    for x in (-0.95, -0.7):            # raw stones waiting at the back, a tray of points done at the front
        t.merge(build_stone("x")[0], (x, 0.07, 0.95))
    t.box((0.9, 0.11, -0.9), (0.46, 0.08, 0.34), "frame", chamfer=0.01)
    t.lathe((-0.75, 0.07, -0.45), (-0.75, 0.33, -0.45), [(0, 0.13), (1, 0.15)], "frame", sides=8, smooth=False)   # a water bucket
    t.lathe((-0.75, 0.3, -0.45), (-0.75, 0.31, -0.45), [(0, 0.13), (1, 0.13)], "crystal", sides=8, smooth=False)
    lash(t, (-0.75, 0.2, -0.45), 0.155, 0.03)
    for k in range(5):
        stone_point(t, (0.74 + k * 0.08, 0.14, -0.9), "stone" if k % 2 else "stone_dark")
    rngs = [(-0.3, 0.32), (0.32, -0.26), (0.28, 0.3), (-0.25, -0.3)]
    for x, z in rngs:                  # chips round the stump
        t.box((x, 0.08, z), (0.07, 0.03, 0.05), "stone_dark", chamfer=0.0, turn=x * 3.0)
    h = Shape(POINT + "_hammer")       # on its pivot beam: rest down on the anvil, lift with rx +35
    h.cyl((0.0, 0.0, 0.08), (0.0, -0.22, -0.62), 0.04, "cut", sides=6, chamfer=0.0)
    h.box((0.0, -0.28, -0.62), (0.2, 0.16, 0.16), "stone_dark", chamfer=0.02)
    h.lathe((0.0, -0.05, -0.08), (0.0, -0.08, -0.16), [(0, 0.05), (1, 0.05)], "rope", sides=6, smooth=False)
    return [t, h]


def build_item_stick():
    s = Shape("item_stick")
    stick_bundle(s, (0.0, 0.0, 0.0))
    return [s]


def build_item_stone_point():
    s = Shape("item_stone_point")
    s.box((0.0, 0.025, 0.0), (0.3, 0.05, 0.56), "frame", chamfer=0.008)
    for x, c in ((-0.08, "stone"), (0.0, "stone_dark"), (0.08, "stone")):
        stone_point(s, (x, 0.05, 0.0), c)
    return [s]


M_PIVOTS = {STICK + "_spindle": SPINDLE, POINT + "_hammer": HAMMER}


def build_makers(export=False):
    mat = bpy.data.materials["oak"]
    made = {STICK: assemble(build_stick_maker(), mat, M_PIVOTS, {}),
            POINT: assemble(build_point_maker(), mat, M_PIVOTS, {}),
            "item_stick": assemble(build_item_stick(), mat, {}, {}),
            "item_stone_point": assemble(build_item_stone_point(), mat, {}, {})}
    if export:
        os.makedirs(GAME_OUT, exist_ok=True)
        for name, obs in made.items():
            oak.export(os.path.join(GAME_OUT, name + ".glb"), obs)
    for name, obs in made.items():
        print(name, "tris", tris(obs))
    return made
