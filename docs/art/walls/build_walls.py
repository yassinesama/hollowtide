"""Walls, redone by feel (18 Nov, Yassine through design: "redo the walls at the level of the towers, base and belts").
Chunky, bevelled, warm wood and pale stone, low enough to see past (wood about 1.4 m, stone about 1.45 m to the merlons).

How world lays them (WallRenderer, world's answer 18 Nov): a wall is a straight line; one piece per tile, made 1 m long
along +z, origin in its middle on the ground, the same seen from both sides. A gate is one piece made 3 m long. Posts go
where a line ends or turns, and where lines meet (T, cross). Every file keeps world's names; world picks one state part.

Files (Art/Feel/walls, same names as content's so the art table takes these first):
- palisade.glb (level 1): stout sharpened logs lashed to two rails with rope, on a low earth bank.
  palisade_fresh, palisade_hurt (a log gone to a stump, one split short), palisade_broken (two gone, one leaning, a rail
  snapped), palisade_charred (blackened, tips burnt off: while and after it burns), palisade_ruin (the bank, stumps, a fallen
  log: the low line left to rebuild).
- wall_plank.glb (level 2): sawn boards on a stone footing, a square oak post with iron bands, a cap rail.
  wall_plank_fresh, _hurt, _broken, _charred, _ruin.
- wall_stone.glb (level 3): pale cut blocks in staggered courses, a cap course, a walk on top between small merlons.
  wall_stone_fresh, _hurt (cracks, a merlon gone), _broken (the top course and merlons down, rubble), _ruin (a rubble line).
  Stone does not burn: no charred part.
- wall_reinforced.glb, the Ironbound wall (base level 3, Yassine: "a very nice wall with some areas boosted with iron"):
  the stone wall bound in heavy iron, a broad riveted band along the base and under the cap and a riveted plate with a boss
  set into each face, iron capped merlons. wall_reinforced_fresh, _hurt (a plate torn loose), _broken, _ruin.
- palisade_post.glb, wall_plank_post.glb, wall_stone_post.glb, wall_reinforced_post.glb (plated corners, broad bands, a plate a face): one post each, origin on the ground, for ends, corners, T and
  cross joins (one part each, named as the file).
- gate.glb, gate_plank.glb, gate_stone.glb, gate_reinforced.glb (iron plated leaves, iron banded piers): 3 m along z.
  Hurt (below 0.66): <file>_frame_hurt, <file>_door_a_hurt, <file>_door_b_hurt replace frame and leaves (same pivots). <file>_frame (posts or piers and a lintel), <file>_bar (the locking
  bar, pivot on its hinge at z -1.3, lying along +z; it lifts about local x by -80 like today), <file>_door_a (hinge at
  z -1.25, spans to z 0; opens by turning +90 about y), <file>_door_b (hinge at z +1.25, spans to 0; opens by -90 about y);
  both open toward +x. <file>_ruin: the gate fallen (stumps or broken piers, a door lying).

Headless:  /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P docs/art/walls/build_walls.py
WALLS_EXPORT=1 writes the files; always writes pictures into docs/playtest/2026-11-18-walls/.
"""
import math
import os
import random
import subprocess
import tempfile

import bpy
from mathutils import Vector

W = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/"
REPO = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
WALL_OUT = REPO + "unity/Assets/Hollowtide/Art/Feel/walls"
WPICS = os.environ.get("WALLS_PICS") or REPO + "docs/playtest/2026-11-18-walls/"

bpy.ops.wm.read_factory_settings(use_empty=True)
NO_BUILD = True
for f in ("wood-set/build_wood_set.py", "wood-set/soft_glow.py"):
    exec(open(W + f).read(), globals())
palette, slats = oak.write_pictures(tempfile.mkdtemp(prefix="walls_"))
oak.material("oak", palette)

H = 0.5                  # half a piece along z
LOG_R = 0.16
GATE_HALF = 1.5
HINGE = 1.25             # where the door leaves hang
BAR_HINGE = 1.3


# ---------------------------------------------------------------- small helpers

def log(s, z, top, colour="frame", tip="cut", x=0.0, base=0.12, r=LOG_R, lean=0.0):
    """An upright log with a sharpened point, standing at (x, base, z), leaning toward +x by `lean` metres at the top."""
    a = (x, base, z)
    b = (x + lean * 0.86, base + (top - base) * 0.86, z)
    c = (x + lean, top, z)
    s.cyl(a, b, r, colour, sides=7, chamfer=0.0)
    s.lathe(b, c, [(0, r), (1, 0.02)], tip, sides=7, smooth=False)


def stump(s, z, high, colour="frame", x=0.0, base=0.12, r=LOG_R, seed=0):
    """A log snapped off: a short stump with a jagged pale top."""
    s.cyl((x, base, z), (x, high, z), r, colour, sides=7, chamfer=0.0)
    rng = random.Random(seed)
    for k in range(3):
        a = 2 * math.pi * k / 3 + rng.uniform(0, 1)
        dx, dz = math.cos(a) * r * 0.45, math.sin(a) * r * 0.45
        s.lathe((x + dx, high, z + dz), (x + dx, high + rng.uniform(0.06, 0.14), z + dz), [(0, r * 0.45), (1, 0.01)], "cut", sides=4, smooth=False)


def bank(s, colour="clay_dark", top="grass_dark", wide=0.86, high=0.16, zs=(-H, H)):
    """The low earth bank under a palisade: a trapezoid along z with a grassy top strip."""
    z0, z1 = zs
    s.prism([(-wide / 2, 0.0), (wide / 2, 0.0), (wide * 0.3, high), (-wide * 0.3, high)], z0, z1, colour)
    s.box((0.0, high + 0.004, (z0 + z1) / 2), (wide * 0.6, 0.008, z1 - z0), top, chamfer=0.0)


def lump(s, at, r, colour, seed, squash=(1.0, 0.6, 1.0)):
    s.lump(at, r, squash, colour, random.Random(seed))


def rope_ring(s, x, y, z, r):
    s.lathe((x, y - 0.03, z), (x, y + 0.03, z), [(0, r), (1, r)], "rope", sides=7, smooth=False)


# ---------------------------------------------------------------- palisade (level 1)

PAL_Z = (-1.0 / 3.0, 0.0, 1.0 / 3.0)
PAL_TOP = (1.3, 1.42, 1.34)


def palisade(state):
    s = Shape("palisade_" + state)
    burnt = state == "charred"
    wood = "coal" if burnt else "frame"
    alt = "coal_light" if burnt else "table"
    tip = "coal" if burnt else "cut"
    bank(s)
    if state == "ruin":
        for i, z in enumerate(PAL_Z):
            stump(s, z, 0.32 + 0.08 * (i % 2), "coal" if i == 1 else "frame", seed=i + 11)
        s.cyl((0.42, 0.13, -0.42), (0.36, 0.13, 0.4), 0.13, "frame", sides=7, chamfer=0.0)   # a log fallen outside
        lump(s, (-0.3, 0.12, 0.2), 0.12, "clay_dark", 4)
        return s
    gone = {"fresh": (), "charred": (), "hurt": (1,), "broken": (0, 2)}[state]
    for i, z in enumerate(PAL_Z):
        colour = alt if i == 1 else wood
        if i in gone:
            stump(s, z, 0.38 if i == 1 else 0.3, colour, seed=i)
            continue
        top = PAL_TOP[i] - (0.18 if burnt else 0.0)
        if state == "hurt" and i == 2:
            top -= 0.3                                            # split short
        lean = 0.22 if state == "broken" and i == 1 else 0.0
        log(s, z, top, colour, tip, lean=lean)
    for y in (0.45, 1.0):                                         # two rails lashed on one side
        rail = "coal_light" if burnt else "peg"
        if state == "broken" and y > 0.9:
            s.box((-0.2, y, -0.3), (0.08, 0.1, 0.4), rail, chamfer=0.012)   # snapped: only a stub left
            s.beam((-0.2, y - 0.02, 0.0), (-0.32, 0.18, 0.36), 0.08, rail)   # the other half hanging down
        else:
            s.box((-0.2, y, 0.0), (0.08, 0.1, 1.0), rail, chamfer=0.012)
        for i, z in enumerate(PAL_Z):
            if i not in gone and not burnt:
                s.box((-0.12, y, z), (0.1, 0.13, 0.05), "rope", chamfer=0.01)
    if state in ("hurt", "broken"):                               # splinters at the foot
        for k, z in enumerate((-0.15, 0.25)):
            s.beam((0.3, 0.17, z), (0.48, 0.17, z + 0.12), 0.04, "cut")
    return s


def palisade_post():
    s = Shape("palisade_post")
    s.lathe((0.0, 0.0, 0.0), (0.0, 0.17, 0.0), [(0, 0.5), (1, 0.32)], "clay_dark", sides=8, smooth=False)
    log(s, 0.0, 1.62, "frame", "cut", base=0.1, r=0.22)
    for y in (0.45, 1.0):
        rope_ring(s, 0.0, y, 0.0, 0.235)
    return s


# ---------------------------------------------------------------- plank wall (level 2)

PLANK_TOP = 1.36


def plank_wall(state):
    s = Shape("wall_plank_" + state)
    burnt = state == "charred"
    s.box((0.0, 0.11, 0.0), (0.4, 0.22, 1.0), "cut_stone", chamfer=0.02)          # the stone footing
    for z in (-0.25, 0.25):
        s.box((0.0, 0.11, z), (0.405, 0.02, 0.02), "mortar", chamfer=0.0)
    if state == "ruin":
        for k, (z, l) in enumerate(((-0.25, 0.42), (0.2, 0.36))):
            s.box((0.18 * (1 if k else -1), 0.27, z), (0.26, 0.05, l), "table", chamfer=0.01, turn=0.4 * (1 if k else -1))
        s.box((0.0, 0.42, 0.0), (0.2, 0.42, 0.2), "frame", chamfer=0.02)
        return s
    rows = 5
    h = (PLANK_TOP - 0.3) / rows
    missing = {"fresh": (), "charred": (), "hurt": (3,), "broken": (2, 3, 4)}[state]
    for k in range(rows):
        y = 0.24 + h * (k + 0.5)
        colour = ("coal" if k % 2 else "coal_light") if burnt else ("frame" if k % 3 == 1 else "table")
        if k in missing:
            if state == "broken" and k == 2:
                s.box((0.0, y, -0.3), (0.09, h - 0.03, 0.4), colour, chamfer=0.012)   # half a board left
            continue
        s.box((0.0, y, 0.0), (0.09, h - 0.03, 1.0), colour, chamfer=0.012)
    if state != "broken":
        s.box((0.0, PLANK_TOP - 0.03, 0.0), (0.16, 0.07, 1.0), "coal" if burnt else "frame", chamfer=0.012)   # cap rail
    top = PLANK_TOP + 0.14 if state != "broken" else 0.9
    s.box((0.0, (0.22 + top) / 2, 0.0), (0.2, top - 0.22, 0.2), "coal" if burnt else "frame", chamfer=0.025)  # the post
    if state != "broken":
        s.lathe((0.0, top, 0.0), (0.0, top + 0.1, 0.0), [(0, 0.13), (1, 0.0)], "peg", sides=4, smooth=False, angle=math.pi / 4)
    for y in (0.5, 1.1):
        if y < top:
            s.box((0.0, y, 0.0), (0.22, 0.05, 0.22), "iron_dark", chamfer=0.0)
    if state == "hurt":
        s.box((0.047, 0.24 + h * 1.5, 0.3), (0.005, 0.02, 0.3), "coal", chamfer=0.0)   # a crack
    return s


def plank_post():
    s = Shape("wall_plank_post")
    s.box((0.0, 0.13, 0.0), (0.5, 0.26, 0.5), "cut_stone", chamfer=0.03)
    s.box((0.0, 0.85, 0.0), (0.3, 1.2, 0.3), "frame", chamfer=0.03)
    s.lathe((0.0, 1.45, 0.0), (0.0, 1.62, 0.0), [(0, 0.2), (1, 0.0)], "peg", sides=4, smooth=False, angle=math.pi / 4)
    for y in (0.5, 1.2):
        s.box((0.0, y, 0.0), (0.32, 0.06, 0.32), "iron_dark", chamfer=0.0)
    return s


# ---------------------------------------------------------------- stone wall (level 3)

ST_W = 0.62
ST_BODY = 1.05
# The Ironbound wall is the one wall runners can never climb (Yassine, 19 Nov: "make those walls look a little taller than
# the others so it is clear", then "make it even more taller, like 25% more"). So it stands about 65 % taller than the stone
# wall (merlon tops 2.35 m against 1.43 m), built of more courses of the same size of block rather than stretched ones, its
# cap juts out over both faces on an iron lip, and a row of iron spikes leans out from that lip. Same for its post and gate.
IB_BODY = 1.92
IB_POST = 2.5
IB_PIER = 2.75


def courses(s, y0, y1, n, wide, skip=None, z0=-H, z1=H):
    """Staggered courses of pale cut blocks between z0 and z1, blocks 0.5 long from z0, every other course shifted a quarter;
    on a 1 m piece the joints land on its ends every other course, so pieces join cleanly. skip(i, j): leave that block out."""
    h = (y1 - y0) / n
    s.box((0.0, (y0 + y1) / 2, (z0 + z1) / 2), (wide - 0.06, y1 - y0 - 0.01, z1 - z0 - 0.06), "mortar", chamfer=0.0)
    for i in range(n):
        yc = y0 + h * (i + 0.5)
        edges = [z0]
        z = z0 + (0.5 if i % 2 == 0 else 0.25)
        while z < z1 - 0.02:
            edges.append(z)
            z += 0.5
        edges.append(z1)
        for j in range(len(edges) - 1):
            a, b = edges[j], edges[j + 1]
            if b - a < 0.02 or (skip and skip(i, j)):
                continue
            colour = "cut_stone" if (i + j) % 3 else "sand_cream"
            s.box((0.0, yc, (a + b) / 2), (wide, h - 0.025, b - a - 0.025), colour, chamfer=0.025)


def rivets(s, x, ys, zs, sx):
    for y in ys:
        for z in zs:
            s.lump((x + sx * 0.012, y, z), 0.024, (0.6, 1.0, 1.0), "iron", random.Random(int(y * 100 + z * 10)))


def spikes(s, x, y, zs, sx, long=0.3):
    """A row of iron spikes standing on (x, y, z), leaning out toward sx: the sign that says "cannot be climbed"."""
    for z in zs:
        s.cyl((x, y - 0.02, z), (x, y + 0.06, z), 0.04, "iron_dark", sides=6, chamfer=0.0)
        s.lathe((x, y + 0.06, z), (x + sx * long * 0.3, y + long, z), [(0, 0.035), (1, 0.0)], "iron", sides=5, smooth=False)


def overhang(s, body, half_x, z0, z1, n_spikes, x_only=None):
    """The Ironbound cap jutting out over the faces on an iron lip, with spikes leaning out from the lip."""
    for sx in (x_only or (-1.0, 1.0)):
        lip = sx * (half_x + 0.1)
        s.box((sx * (half_x + 0.04), body - 0.03, (z0 + z1) / 2), (0.14, 0.09, z1 - z0), "iron_dark", chamfer=0.008)   # the corbel band
        s.box((lip, body + 0.05, (z0 + z1) / 2), (0.1, 0.1, z1 - z0), "iron_dark", chamfer=0.01)                      # the lip
        step = (z1 - z0) / n_spikes
        spikes(s, lip + sx * 0.02, body + 0.1, [z0 + step * (k + 0.5) for k in range(n_spikes)], sx)


def iron_dress(s, state, body=IB_BODY):
    """The Ironbound wall's iron on a stone piece (design, 18 Nov: heavy iron, not a cage): on both faces a broad riveted band
    along the base and under the cap, and one solid riveted plate set into the middle of the face. Hurt: the plate torn
    loose, hanging by a corner, on one face."""
    pm = body * 0.5
    for sx in (-1.0, 1.0):
        if body > 1.6:                                                              # a tall face: a band across the middle too
            s.box((sx * (ST_W / 2 + 0.012), pm + 0.45, 0.0), (0.035, 0.12, 1.0), "iron_dark", chamfer=0.008)
            rivets(s, sx * (ST_W / 2 + 0.012), (pm + 0.45,), (-0.42, -0.14, 0.14, 0.42), sx)
        f = sx * (ST_W / 2 + 0.012)
        for yc, hh in ((0.16, 0.24), (body - 0.2, 0.2)):                            # base band, band under the cap
            s.box((f, yc, 0.0), (0.035, hh, 1.0), "iron_dark", chamfer=0.008)
            rivets(s, f, (yc,), (-0.42, -0.25, -0.08, 0.08, 0.25, 0.42), sx)
        if state == "hurt" and sx > 0:
            s.box((f + sx * 0.06, pm - 0.22, 0.12), (0.035, 0.4, 0.4), "iron_dark", chamfer=0.008, turn=0.5)   # torn loose
            s.box((f, pm, 0.0), (0.008, 0.4, 0.38), "coal", chamfer=0.0)                                         # its mark
            continue
        s.box((f, pm, 0.0), (0.04, 0.5, 0.44), "iron_dark", chamfer=0.01)                                      # the plate
        rivets(s, f + sx * 0.005, (pm - 0.18, pm + 0.18), (-0.17, 0.17), sx)
        s.lathe((f, pm, 0.0), (f + sx * 0.06, pm, 0.0), [(0, 0.07), (1, 0.03)], "iron", sides=8, smooth=False)   # a boss


def stone_wall(state, prefix="wall_stone", iron=False):
    s = Shape(prefix + "_" + state)
    body, n = (IB_BODY, 7) if iron else (ST_BODY, 4)
    if state == "ruin":
        courses(s, 0.0, 0.55 if iron else 0.3, 2 if iron else 1, ST_W)
        for k, (x, z) in enumerate(((0.35, -0.3), (-0.38, 0.1), (0.3, 0.35))):
            s.box((x, 0.09, z), (0.3, 0.18, 0.22), "cut_stone", chamfer=0.03, turn=0.5 * k)
        lump(s, (0.0, 0.32, 0.1), 0.18, "cut_stone_dark", 3)
        if iron:
            s.beam((0.42, 0.04, -0.4), (0.5, 0.04, 0.3), 0.05, "iron_dark")
            s.box((-0.45, 0.03, -0.25), (0.08, 0.04, 0.3), "iron_dark", chamfer=0.005, turn=0.7)
        return s
    if state == "broken":
        nb = 4 if iron else 3
        courses(s, 0.0, body * 0.6, nb, ST_W, skip=lambda i, j: i == nb - 1 and j == 0)
        for k, (x, z) in enumerate(((0.42, -0.2), (0.4, 0.25), (-0.44, 0.0))):
            s.box((x, 0.1, z), (0.3, 0.2, 0.24), "cut_stone", chamfer=0.03, turn=0.6 * k)
        lump(s, (0.3, 0.1, 0.4), 0.14, "cut_stone_dark", 5)
        if iron:
            for sx in (-1.0, 1.0):
                s.box((sx * (ST_W / 2 + 0.012), 0.3, 0.0), (0.03, 0.08, 1.0), "iron_dark", chamfer=0.006)
            s.beam((ST_W / 2 + 0.02, 0.6, -0.1), (ST_W / 2 + 0.3, 0.05, 0.35), 0.06, "iron_dark")   # a bent band
            s.beam((-ST_W / 2 - 0.1, 0.05, -0.35), (-ST_W / 2 - 0.25, 0.05, 0.2), 0.05, "iron_dark")   # the spiked lip fallen
            spikes(s, -ST_W / 2 - 0.18, 0.06, (-0.2, 0.05), -1.0, long=0.2)
        return s
    courses(s, 0.0, body, n, ST_W, skip=(lambda i, j: i == n - 1 and j == 1) if state == "hurt" else None)
    s.box((0.0, body + 0.05, 0.0), (ST_W + 0.1, 0.1, 1.0), "cut_stone_dark", chamfer=0.02)   # the cap course
    s.box((0.0, body + 0.101, 0.0), (ST_W - 0.26, 0.004, 1.0), "mortar", chamfer=0.0)        # the walk on top
    for x in (-(ST_W / 2 - 0.02), ST_W / 2 - 0.02):                                          # small merlons, both edges
        if state == "hurt" and x > 0:
            lump(s, (x + 0.15, 0.08, 0.1), 0.1, "cut_stone", 9)                               # fallen at the foot
            continue
        s.box((x, body + 0.24, 0.0), (0.14, 0.28, 0.42), "cut_stone", chamfer=0.025)
        if iron:
            s.box((x, body + 0.405, 0.0), (0.18, 0.05, 0.46), "iron_dark", chamfer=0.008)     # its iron cap
    if state == "hurt":
        for (y, z, l, t) in ((0.5, -0.1, 0.35, 0.6), (0.75, 0.2, 0.25, -0.5)):              # cracks on both faces
            for sx in (-1, 1):
                s.box((sx * (ST_W / 2 + 0.004), y, z), (0.006, 0.025, l), "coal", chamfer=0.0, turn=0.0)
    if iron:
        iron_dress(s, state, body)
        overhang(s, body, ST_W / 2, -H, H, 4)
    return s


def plated_pier(s, half, y0, y1, z=0.0):
    """Heavy iron on a square stone pier of this half width: plated corners (an L of plate on each), a broad riveted band at
    the foot and under the top, a riveted plate on each face."""
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        s.box((cx * (half - 0.06), (y0 + y1) / 2, z + cz * (half + 0.012)), (0.16, y1 - y0, 0.035), "iron_dark", chamfer=0.008)
        s.box((cx * (half + 0.012), (y0 + y1) / 2, z + cz * (half - 0.06)), (0.035, y1 - y0, 0.16), "iron_dark", chamfer=0.008)
    for yc, hh in ((y0 + 0.14, 0.24), (y1 - 0.12, 0.2)):
        s.box((0.0, yc, z), (2 * half + 0.035, hh, 2 * half + 0.035), "iron_dark", chamfer=0.008)
    ym = (y0 + y1) / 2 + 0.05
    for sx in (-1, 1):
        s.box((sx * (half + 0.016), ym, z), (0.04, 0.42, 2 * half - 0.4), "iron_dark", chamfer=0.01)
        s.box((0.0, ym, z + sx * (half + 0.016)), (2 * half - 0.4, 0.42, 0.04), "iron_dark", chamfer=0.01)
        for k in (-1, 1):
            for yy in (ym - 0.14, ym + 0.14):
                s.lump((sx * (half + 0.04), yy, z + k * (half - 0.32)), 0.024, (0.6, 1.0, 1.0), "iron", random.Random(k))
                s.lump((k * (half - 0.32), yy, z + sx * (half + 0.04)), 0.024, (1.0, 1.0, 0.6), "iron", random.Random(k + 5))


def stone_post(prefix="wall_stone", iron=False):
    s = Shape(prefix + "_post")
    body, n = (IB_POST, 9) if iron else (1.5, 5)
    courses(s, 0.0, body, n, 0.86, z0=-0.43, z1=0.43)
    s.box((0.0, body + 0.06, 0.0), (0.98, 0.12, 0.98), "cut_stone_dark", chamfer=0.025)
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        s.box((cx * 0.36, body + 0.28, cz * 0.36), (0.22, 0.32, 0.22), "cut_stone", chamfer=0.025)
        if iron:
            s.box((cx * 0.36, body + 0.46, cz * 0.36), (0.26, 0.05, 0.26), "iron_dark", chamfer=0.008)
    if iron:
        plated_pier(s, 0.43, 0.0, body - 0.08)
        for sx in (-1.0, 1.0):                                    # spikes leaning out on all four sides
            spikes(s, sx * 0.56, body + 0.04, (-0.15, 0.15), sx)
            for z in (-0.15, 0.15):
                s.cyl((z, body - 0.02, sx * 0.56), (z, body + 0.1, sx * 0.56), 0.04, "iron_dark", sides=6, chamfer=0.0)
                s.lathe((z, body + 0.1, sx * 0.56), (z, body + 0.34, sx * 0.56 + sx * 0.09), [(0, 0.035), (1, 0.0)], "iron", sides=5, smooth=False)
        s.box((0.0, body - 0.03, 0.0), (1.12, 0.09, 1.12), "iron_dark", chamfer=0.008)   # the iron lip jutting out
    return s


# ---------------------------------------------------------------- gates (3 m)

def door(name, kind, hinge_z, sign, hurt=False):
    """A door leaf hanging at z = hinge_z, spanning toward the middle (sign +1: toward +z). Built round its hinge. Hurt:
    a log snapped short (wood), or a hole hacked through with splinters and a torn band (boards, iron)."""
    d = Shape(name)
    w = HINGE - 0.02
    zc = sign * w / 2
    hi = 2.4 if kind == "reinforced" else 1.3       # the Ironbound gate is taller, its leaves fill the higher arch
    if kind == "wood":
        n = 4
        for k in range(n):
            z = sign * (k + 0.5) * w / n
            if hurt and k == 2:
                stump(d, z, 0.7, "table", base=0.06, r=w / n / 2, seed=k)
                continue
            log(d, z, hi + (0.08 if k % 2 else 0.0), "frame" if k % 2 else "table", "cut", base=0.06, r=w / n / 2)
        for y in (0.4, 1.0):
            d.box((0.0, y, zc), (0.06, 0.1, w), "peg", chamfer=0.01)
        return d
    board = "table" if kind == "plank" else "frame"
    d.box((0.0, 0.06 + hi / 2, zc), (0.09, hi, w), board, chamfer=0.015)
    for k in range(1, 4):
        for sx in (-1, 1):
            d.box((sx * 0.047, 0.06 + hi / 2, sign * k * w / 4), (0.005, hi - 0.04, 0.012), "peg", chamfer=0.0)
    if kind == "reinforced":                       # plated in iron: two plates a face with a rivet grid and a boss
        for sx in (-1, 1):
            for yc in (0.4, 1.0, 1.6, 2.2):
                d.box((sx * 0.055, yc, zc), (0.02, 0.5, w - 0.08), "iron_dark", chamfer=0.006)
                for k in range(4):
                    for yy in (yc - 0.18, yc + 0.18):
                        d.lump((sx * 0.068, yy, sign * (0.12 + k * (w - 0.24) / 3)), 0.02, (0.6, 1.0, 1.0), "iron", random.Random(k))
            d.lathe((sx * 0.065, 0.7, zc), (sx * 0.1, 0.7, zc), [(0, 0.09), (1, 0.03)], "iron", sides=8, smooth=False)
    else:
        for y in (0.35, 1.05):
            if hurt and y > 1.0:
                d.beam((0.06, y, sign * 0.1), (0.07, y - 0.35, sign * (w - 0.15)), 0.07, "iron_dark")   # torn band hanging
                continue
            d.box((0.0, y, zc), (0.11, 0.08, w), "iron_dark", chamfer=0.0)
        if kind == "stone":
            for y in (0.35, 1.05):
                for k in range(4):
                    d.lump((0.06, y, sign * (0.15 + k * (w - 0.3) / 3)), 0.02, (1.0, 1.0, 1.0), "iron", random.Random(k))
        d.beam((0.0, 0.4, sign * 0.1), (0.0, 1.0, sign * (w - 0.1)), 0.07, "peg")
    if hurt:                                       # a hole hacked through, splinters round it
        hz_ = sign * w * 0.62
        d.box((0.0, 0.85, hz_), (0.13, 0.26, 0.2), "coal", chamfer=0.01)
        for k, (dy, dz) in enumerate(((0.15, -0.06), (-0.13, 0.07), (0.05, 0.12))):
            for sx in (-1, 1):
                d.lathe((sx * 0.06, 0.85 + dy, hz_ + dz * sign), (sx * 0.14, 0.85 + dy * 1.3, hz_ + dz * sign * 1.4), [(0, 0.025), (1, 0.0)], "cut", sides=4, smooth=False)
    return d


def gate_frame(name, kind, hurt=False):
    frame = Shape(name)
    if kind == "wood":
        bank(frame, zs=(-GATE_HALF, -HINGE - 0.05))
        bank(frame, zs=(HINGE + 0.05, GATE_HALF))
        for z in (-1.36, 1.36):
            if hurt and z < 0:                     # one post's top hacked off, the lintel slipped down on it
                stump(frame, z, 1.32, "frame", base=0.1, r=0.2, seed=31)
            else:
                log(frame, z, 1.9, "frame", "cut", base=0.1, r=0.2)
            for y in (0.45, 1.05):
                rope_ring(frame, 0.0, y, z, 0.215)
        if hurt:
            frame.beam((0.0, 1.42, -1.6), (0.0, 1.72, 1.6), 0.24, "table")
        else:
            frame.cyl((0.0, 1.72, -1.6), (0.0, 1.72, 1.6), 0.13, "table", sides=7, chamfer=0.0)    # the log lintel
            frame.box((0.0, 1.72, -1.36), (0.3, 0.1, 0.12), "rope", chamfer=0.01)
        frame.box((0.0, 1.72, 1.36), (0.3, 0.1, 0.12), "rope", chamfer=0.01)
    elif kind == "plank":
        for z in (-1.38, 1.38):
            frame.box((0.0, 0.13, z), (0.48, 0.26, 0.48), "cut_stone", chamfer=0.03)
            frame.box((0.0, 1.0, z), (0.28, 1.6, 0.28), "frame", chamfer=0.03)
            for y in (0.5, 1.4):
                frame.box((0.0, y, z), (0.3, 0.06, 0.3), "iron_dark", chamfer=0.0)
        frame.box((0.0, 1.76, 0.0), (0.3, 0.16, 3.0), "table", chamfer=0.02)                      # the beam over
        frame.box((0.0, 1.86, 0.0), (0.36, 0.05, 3.06), "frame", chamfer=0.01)
        for z in (-1.0, 1.0):
            if hurt and z > 0:
                frame.beam((0.05, 0.08, 1.2), (0.45, 0.12, 0.6), 0.1, "frame")                     # the brace knocked down
                continue
            frame.beam((0.0, 1.68, z * 1.38), (0.0, 1.3, z * 1.0), 0.1, "frame")                   # knee braces
        if hurt:
            for sx in (-1, 1):
                frame.box((sx * 0.152, 1.76, -0.4), (0.006, 0.03, 0.5), "coal", chamfer=0.0)        # a split in the beam
    else:
        iron = kind == "reinforced"
        ph, n = (IB_PIER, 10) if iron else (1.7, 6)
        ly = ph - 0.08                                                                              # the lintel's middle
        for z in (-1.5 + 0.3, 1.5 - 0.3):                                                           # the piers
            courses(frame, 0.0, ph, n, 0.8, z0=z - 0.3, z1=z + 0.3,
                    skip=(lambda i, j: i == n - 1 and j == 0) if hurt and z < 0 else None)
            frame.box((0.0, ph + 0.06, z), (0.9, 0.12, 0.7), "cut_stone_dark", chamfer=0.025)
            for k, zz in enumerate((z - 0.18, z + 0.18)):
                for sx in (-1, 1):
                    if hurt and z > 0 and k == 1 and sx > 0:
                        lump(frame, (0.6, 0.1, zz), 0.1, "cut_stone", 13)                         # a merlon fallen
                        continue
                    frame.box((sx * 0.3, ph + 0.27, zz), (0.16, 0.3, 0.2), "cut_stone", chamfer=0.025)
                    if iron:
                        frame.box((sx * 0.3, ph + 0.44, zz), (0.2, 0.05, 0.24), "iron_dark", chamfer=0.006)
            if iron:
                plated_pier(frame, 0.3, 0.0, ph - 0.1, z=z) if not hurt or z > 0 else plated_pier(frame, 0.3, 0.0, ph - 0.6, z=z)
                overhang(frame, ph, 0.4, z - 0.35, z + 0.35, 3)
            if hurt:
                for sx in (-1, 1):
                    frame.box((sx * 0.404, 0.9, z + 0.05), (0.006, 0.025, 0.4), "coal", chamfer=0.0)
                    frame.box((sx * 0.404, 0.55, z - 0.1), (0.006, 0.025, 0.3), "coal", chamfer=0.0)
        frame.box((0.0, ly, 0.0), (0.7, 0.24, 1.8), "cut_stone", chamfer=0.025)                    # the lintel stone
        for z in (-0.6, 0.0, 0.6):
            frame.box((0.0, ly, z), (0.72, 0.25, 0.02), "mortar", chamfer=0.0)
        frame.box((0.0, ly, 0.0), (0.74, 0.08, 0.26), "cut_stone_dark", chamfer=0.015)              # keystone
        if iron:
            for z in (-0.6, 0.6):
                frame.box((0.0, ly, z), (0.74, 0.26, 0.08), "iron_dark", chamfer=0.006)
            for sx in (-1.0, 1.0):                                                                  # spikes along the lintel
                spikes(frame, sx * 0.3, ly + 0.12, (-0.6, -0.2, 0.2, 0.6), sx, long=0.26)
    return frame


def gate(file, kind):
    piers = kind in ("stone", "reinforced")
    hz = HINGE - (0.35 if piers else 0.0)
    bh = 0.9 if piers else BAR_HINGE
    frame = gate_frame(file + "_frame", kind)
    frame_hurt = gate_frame(file + "_frame_hurt", kind, hurt=True)
    leaves = [door(file + "_door_a", kind, -hz, 1.0), door(file + "_door_b", kind, hz, -1.0),
              door(file + "_door_a_hurt", kind, -hz, 1.0, hurt=True), door(file + "_door_b_hurt", kind, hz, -1.0, hurt=True)]
    if piers:
        sc = (HINGE - 0.35 - 0.02) / (HINGE - 0.02)                                                   # narrower leaves between piers
        for d in leaves:
            d.v = [(p[0], p[1], p[2] * sc) for p in d.v]
    # the bar: on its hinge, lying along +z across both doors at 0.95, resting in a fork on the other side
    bar = Shape(file + "_bar")
    long = 2 * bh
    bar.box((-0.1, 0.0, long / 2), (0.08, 0.14, long), "iron_dark" if kind == "reinforced" else "table", chamfer=0.015)
    for k in range(4):
        bar.box((-0.1, 0.0, 0.3 + k * (long - 0.6) / 3), (0.1, 0.16, 0.06), "iron" if kind == "reinforced" else "iron_dark", chamfer=0.01)
    for f in (frame, frame_hurt):
        f.box((-0.1, 0.95, bh + 0.04), (0.06, 0.22, 0.08), "iron_dark", chamfer=0.0)                 # the fork
        f.box((-0.1, 0.95, -bh - 0.03), (0.14, 0.2, 0.06), "iron_dark", chamfer=0.0)                 # the hinge plate
    ruin = Shape(file + "_ruin")
    if piers:
        for z in (-1.2, 1.2):
            courses(ruin, 0.0, 0.5, 2, 0.8, z0=z - 0.3, z1=z + 0.3)
        for k, (x, z) in enumerate(((0.5, -0.6), (-0.45, 0.4), (0.4, 0.7))):
            ruin.box((x, 0.12, z), (0.4, 0.24, 0.3), "cut_stone", chamfer=0.03, turn=0.5 * k)
    else:
        for z in (-1.36, 1.36):
            stump(ruin, z, 0.42, "frame", base=0.0, r=0.2, seed=int(z * 10) + 20)
    lying = {"wood": "coal_light", "plank": "table", "stone": "frame", "reinforced": "iron_dark"}[kind]
    ruin.box((0.55, 0.06, 0.1), (0.9, 0.08, 1.1), lying, chamfer=0.015, turn=0.3)  # a door lying
    piv = {frame.name: (0.0, 0.0, 0.0), frame_hurt.name: (0.0, 0.0, 0.0), ruin.name: (0.0, 0.0, 0.0), bar.name: (0.0, 0.95, -bh)}
    for d in leaves:
        piv[d.name] = (0.0, 0.0, -hz if "_door_a" in d.name else hz)
    return [frame, frame_hurt] + leaves + [bar, ruin], piv


# ---------------------------------------------------------------- files

STATES = ("fresh", "hurt", "broken", "charred", "ruin")
SEGMENTS = {"palisade": (palisade, STATES), "wall_plank": (plank_wall, STATES),
            "wall_stone": (stone_wall, ("fresh", "hurt", "broken", "ruin")),
            "wall_reinforced": (lambda st: stone_wall(st, "wall_reinforced", iron=True), ("fresh", "hurt", "broken", "ruin"))}
POSTS = {"palisade_post": palisade_post, "wall_plank_post": plank_post, "wall_stone_post": stone_post,
         "wall_reinforced_post": lambda: stone_post("wall_reinforced", iron=True)}
GATES = {"gate": "wood", "gate_plank": "plank", "gate_stone": "stone", "gate_reinforced": "reinforced"}


def build_file(file):
    if file in SEGMENTS:
        fn, states = SEGMENTS[file]
        shapes = [fn(st) for st in states]
        piv = {s.name: (0.0, 0.0, 0.0) for s in shapes}
    elif file in POSTS:
        shapes = [POSTS[file]()]
        piv = {shapes[0].name: (0.0, 0.0, 0.0)}
    else:
        shapes, piv = gate(file, GATES[file])
    return shapes, piv


def export_all():
    os.makedirs(WALL_OUT, exist_ok=True)
    for file in list(SEGMENTS) + list(POSTS) + list(GATES):
        shapes, piv = build_file(file)
        obs = assemble(shapes, bpy.data.materials["oak"], piv, {})
        oak.export(os.path.join(WALL_OUT, file + ".glb"), obs)
        print(file, "tris", tris(obs))
        for o in obs:
            bpy.data.objects.remove(o)


if os.environ.get("WALLS_EXPORT"):
    export_all()
exec(open(W + "walls/shoot_walls.py").read(), globals())
