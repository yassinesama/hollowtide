"""The gather machines family (26 Nov, card gather-machines, his art direction): like the inside of a fancy watch, an open
mechanism with brass wheels you watch working from the game camera, cute, engineered. Our own designs. Sketches:
docs/design/gather-machines/index.html.

Every machine here stands on 2 by 1 tiles: 1 m across x, 2 m along z, the way the belt runs (items ride +z). Its parts:
  a plinth whose two long walls have round holes, brass rimmed, showing three wheels inside (each wheel is one part: a gear
  behind each long wall on one axle, spun about local x);
  a raised bed above floor level (BED_Y) carrying a strip of belt tread (<kind>_bed_tread, the belts' tread material),
  open on both long sides so every piece is seen going in, being worked and coming out;
  corner posts holding a roof; a balance wheel lying on the roof (spun back and forth about local y), like a watch's.
The step (wood, plank, stone, iron) says what the case is made of; the parts and joints are the same in every step.

Loaded with exec after build_wood_set.py, soft_glow.py, build_towers.py, build_levels.py, build_missiles.py,
build_arrow_tower.py, build_plank.py and build_building_steps.py (oak, recolour and STEPS come from them).

The sawmill (saw_table, card sawmill-model, his pick "sawmill ok as drawn"): a big round blade on an arm above the bed. The arm
(saw_table_arm) slides straight down and up on two guide posts standing on the roof: up, the blade spins clear of the pieces
riding under it and sticks out of the roof; down (ARM_TRAVEL lower), its lowest tooth just touches the tread, the cut above
floor level. The blade (saw_table_blade) is the arm's child, on the same axle, spun about local x.
"""
import math
import random

BED_Y = 0.5            # the tread's top: pieces ride this high through the machine (the belt outside is at oak.TOP 0.24)
PLINTH = 0.44          # the plinth walls' top, the bed's frame sits on it
HALF_Z = 1.0             # half the length along z
HALF_X = 0.5             # half the width along x
WALL = 0.05            # long wall thickness
FACE = HALF_X - 0.02   # the long walls' outer face: their brass rims stand out to the footprint's edge, not past it
WHEEL_Y = 0.235        # the wheels' axle height, the middle of the holes
WHEEL_Z = (-0.35, 0.0, 0.35)
WHEEL_R = 0.15         # a wheel's rim; its teeth reach WHEEL_R + 0.03
HOLE_R = 0.135
HOLE_CELL = 0.32       # each hole sits in a square of the wall this wide
ROOF_LOW, ROOF_TOP = 0.98, 1.08
ROOF_Z = 0.55         # the roof covers only the middle, so the pieces riding in and out are seen from above too
SLOT = 0.07            # half the width of the roof's slot the saw's arm passes through
BALANCE = (0.25, ROOF_TOP + 0.06, 0.32)
BALANCE_R = 0.13

# the sawmill
SAW_R = 0.36
SAW_UP = 1.2           # the blade's axle with the arm up: its lowest tooth 0.84, clear of a log riding on the bed
ARM_TRAVEL = SAW_UP - (BED_Y + SAW_R + 0.01)    # how far the arm slides down for a cut: 0.33
CROSS = 0.44           # the arm's crosshead, this far above the axle
GUIDE_X, GUIDE_TOP = 0.4, 1.8

WHEEL_COLOURS = ("gold", "silver", "copper")


def case_colours(step):
    """What the case is made of at each step: (walls, posts, roof, trim)."""
    return {"wood": ("frame", "bark", "frame", "peg"), "plank": ("plank", "table", "table", "seam"),
            "stone": ("cut_stone", "cut_stone_dark", "cut_stone_dark", "mortar"),
            "iron": ("cut_stone", "iron_dark", "iron_dark", "iron_dark")}[step]


def frame_of(axis):
    """Two unit vectors across an axis ("x" or "y"), and the axis itself, in game coordinates."""
    if axis == "x":
        return (0.0, 0.0, 1.0), (0.0, 1.0, 0.0), (1.0, 0.0, 0.0)
    return (1.0, 0.0, 0.0), (0.0, 0.0, 1.0), (0.0, 1.0, 0.0)


def ring(s, centre, axis, outer, inner, thick, colour):
    """A flat ring (outer and inner: lists of radii by angle, same length), thick along the axis, centred on centre."""
    u, v, a = frame_of(axis)
    n = len(outer)
    verts = []
    for side in (-0.5, 0.5):
        for radii in (outer, inner):
            for k, r in enumerate(radii):
                th = 2 * math.pi * k / n
                c, sn = math.cos(th) * r, math.sin(th) * r
                verts.append(tuple(centre[i] + u[i] * c + v[i] * sn + a[i] * side * thick for i in range(3)))
    o0, i0, o1, i1 = 0, n, 2 * n, 3 * n
    faces = []
    for k in range(n):
        k1 = (k + 1) % n
        faces += [(o0 + k, o0 + k1, i0 + k1, i0 + k), (o1 + k, i1 + k, i1 + k1, o1 + k1),
                  (o0 + k, o1 + k, o1 + k1, o0 + k1), (i0 + k, i0 + k1, i1 + k1, i1 + k)]
    s.add(verts, faces, colour)


def gear(s, centre, axis, r, teeth, thick, colour, spokes=4, hub="gold"):
    """A watch wheel: a toothed rim, spokes and a hub, lying across the axis."""
    outer, inner = [], []
    for k in range(teeth):
        outer += [r + 0.03, r + 0.03, r, r]
    inner = [r * 0.78] * len(outer)
    ring(s, centre, axis, outer, inner, thick, colour)
    u, v, a = frame_of(axis)
    for k in range(spokes):
        th = 2 * math.pi * (k + 0.5) / spokes
        d = [u[i] * math.cos(th) + v[i] * math.sin(th) for i in range(3)]
        p0 = tuple(centre[i] + d[i] * r * 0.15 for i in range(3))
        p1 = tuple(centre[i] + d[i] * r * 0.8 for i in range(3))
        s.beam(p0, p1, thick * 0.55, colour)
    s.cyl(tuple(centre[i] - a[i] * thick * 0.9 for i in range(3)), tuple(centre[i] + a[i] * thick * 0.9 for i in range(3)),
          r * 0.2, hub, sides=10, chamfer=0.006)


def holed_wall(s, x, y0, y1, z0, z1, holes, colour, rim, n=32):
    """A wall in the plane x (WALL thick) from y0 to y1 and z0 to z1, with round holes in a row: holes = [(y, z)] at HOLE_R,
    each in a square cell HOLE_CELL wide; the rest of the wall is plain boards. A brass rim round each hole, both faces."""
    c = HOLE_CELL / 2
    hy = holes[0][0]
    s.box((x, (y0 + hy - c) / 2, (z0 + z1) / 2), (WALL, hy - c - y0, z1 - z0), colour, chamfer=0.0)
    s.box((x, (hy + c + y1) / 2, (z0 + z1) / 2), (WALL, y1 - hy - c, z1 - z0), colour, chamfer=0.0)
    edges = [z0] + [e for _, z in holes for e in (z - c, z + c)] + [z1]
    for a, b in zip(edges[::2], edges[1::2]):
        if b - a > 1e-4:
            s.box((x, hy, (a + b) / 2), (WALL, 2 * c, b - a), colour, chamfer=0.0)
    for y, z in holes:
        verts, faces = [], []
        for side in (-0.5, 0.5):
            for k in range(n):
                th = 2 * math.pi * k / n
                cz, cy = math.cos(th), math.sin(th)
                sq = c / max(abs(cz), abs(cy))
                verts += [(x + side * WALL, y + cy * HOLE_R, z + cz * HOLE_R), (x + side * WALL, y + cy * sq, z + cz * sq)]
        for k in range(n):
            k1 = (k + 1) % n
            a, b = 2 * k, 2 * k1
            faces += [(a, b, b + 1, a + 1), (2 * n + a, 2 * n + a + 1, 2 * n + b + 1, 2 * n + b), (a, 2 * n + a, 2 * n + b, b)]
        s.add(verts, faces, colour)
        for side in (-1.0, 1.0):
            ring(s, (x + side * (WALL / 2 + 0.008), y, z), "x", [HOLE_R + 0.03] * 24, [HOLE_R] * 24, 0.016, rim)


def gather_case(name, step, open_roof_slot=False):
    """The case every gather machine shares, as the _frame shape, the bed's tread and the wheels and balance wheel parts."""
    walls, posts, roof, trim = case_colours(step)
    t = oak.Shape(name + "_frame")
    rim = "gold"
    holes = [(WHEEL_Y, z) for z in WHEEL_Z]
    for sx in (-1.0, 1.0):
        holed_wall(t, sx * (FACE - WALL / 2), 0.0, PLINTH, -HALF_Z + 0.06, HALF_Z - 0.06, holes, walls, rim)
    for sz in (-1.0, 1.0):     # the short ends of the plinth, under the bed's mouths
        t.box((0.0, PLINTH / 2, sz * (HALF_Z - 0.03)), (2 * HALF_X - 0.02, PLINTH, 0.06), walls, chamfer=0.0)
    if step == "plank":        # board seams on the walls
        for y in (0.06, 0.41):
            for sx in (-1.0, 1.0):
                t.box((sx * (FACE + 0.001), y, 0.0), (0.006, 0.012, 2 * HALF_Z - 0.14), "seam", chamfer=0.0)
    elif step in ("stone", "iron"):   # mortar courses along the walls, between and round the holes
        for sx in (-1.0, 1.0):
            for y in (WHEEL_Y - HOLE_CELL / 2, WHEEL_Y + HOLE_CELL / 2):
                t.box((sx * (FACE + 0.001), y, 0.0), (0.006, 0.014, 2 * HALF_Z - 0.14), "mortar", chamfer=0.0)
            for z in (-0.53, 0.53):
                t.box((sx * (FACE + 0.001), WHEEL_Y, z), (0.006, HOLE_CELL, 0.014), "mortar", chamfer=0.0)
    if step == "iron":         # iron straps at the plinth's corners and a row of rivets along its top
        for sx in (-1.0, 1.0):
            for sz in (-1.0, 1.0):
                t.box((sx * (HALF_X - 0.03), PLINTH / 2, sz * (HALF_Z - 0.03)), (0.065, PLINTH, 0.065), "iron_dark", chamfer=0.006)
            for k in range(9):
                t.cyl((sx * FACE, PLINTH - 0.04, -0.8 + k * 0.2), (sx * (FACE + 0.012), PLINTH - 0.04, -0.8 + k * 0.2), 0.016, "iron", sides=6, chamfer=0.0)
    # the axles' bearings: a brass boss in the middle of each hole's far side is the wheel's own hub, so nothing here
    # the bed: a frame on the plinth, low rails along both long edges, the tread between them
    half = oak.WIDTH / 2
    t.box((0.0, (PLINTH + BED_Y - 0.012) / 2, 0.0), (2 * half, BED_Y - 0.012 - PLINTH, 2 * HALF_Z), "seam", chamfer=0.0)
    for sx in (-1.0, 1.0):
        t.box((sx * (half - oak.RAIL / 2), BED_Y - 0.01, 0.0), (oak.RAIL, 0.1, 2 * HALF_Z), trim if step != "wood" else "frame", chamfer=0.01)
    bed = oak.tread(name + "_bed_tread", lambda u: ((0.0, BED_Y - oak.TOP, -HALF_Z + 2 * HALF_Z * u), (0.0, 0.0, 1.0)), 2, 0.0, 2.0)
    # the corner posts and the roof
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            px, pz = sx * (HALF_X - 0.075), sz * (ROOF_Z - 0.075)
            if step == "wood":
                t.cyl((px, PLINTH, pz), (px, ROOF_LOW, pz), 0.055, posts, sides=8)
            else:
                t.box((px, (PLINTH + ROOF_LOW) / 2, pz), (0.1, ROOF_LOW - PLINTH, 0.1), posts, chamfer=0.012)
            t.cyl((px, ROOF_LOW - 0.005, pz), (px, ROOF_LOW - 0.045, pz), 0.07, "gold", sides=10, chamfer=0.006)
    ry, rh = (ROOF_LOW + ROOF_TOP) / 2, ROOF_TOP - ROOF_LOW
    if open_roof_slot:
        for sx in (-1.0, 1.0):
            t.box((sx * (HALF_X + SLOT) / 2, ry, 0.0), (HALF_X - SLOT, rh, 2 * ROOF_Z), roof, chamfer=0.012)
    else:
        t.box((0.0, ry, 0.0), (2 * HALF_X, rh, 2 * ROOF_Z), roof, chamfer=0.012)
    for sz in (-1.0, 1.0):       # a trim along the roof's ends
        t.box((0.0, ROOF_LOW + 0.01, sz * (ROOF_Z - 0.015)), (2 * HALF_X - 0.01, 0.03, 0.03), trim, chamfer=0.0)
    if step == "iron":
        for sx in (-1.0, 1.0):
            for k in range(4):
                z = -0.45 + k * 0.3
                t.cyl((sx * (HALF_X - 0.05), ROOF_TOP, z), (sx * (HALF_X - 0.05), ROOF_TOP + 0.014, z), 0.018, "iron", sides=6, chamfer=0.0)
    # the balance wheel's bridge: a brass plate on two feet over the roof, the hairspring under the wheel
    bx, by, bz = BALANCE
    t.box((bx, ROOF_TOP + 0.012, bz), (0.36, 0.024, 0.1), "gold", chamfer=0.006)
    spiral = [(bx + math.cos(a) * (0.02 + 0.012 * a), ROOF_TOP + 0.03, bz + math.sin(a) * (0.02 + 0.012 * a)) for a in [k * 0.5 for k in range(16)]]
    for p0, p1 in zip(spiral, spiral[1:]):
        t.beam(p0, p1, 0.008, "silver")
    wheels = []
    for k, z in enumerate(WHEEL_Z):
        w = oak.Shape("%s_wheel_%d" % (name, k + 1))      # local: axle along x through the origin
        for sx in (-1.0, 1.0):
            gear(w, (sx * (FACE - WALL - 0.04), 0.0, 0.0), "x", WHEEL_R, 12 if k != 1 else 10, 0.03, WHEEL_COLOURS[k])
        w.cyl((-(FACE - WALL - 0.01), 0.0, 0.0), (FACE - WALL - 0.01, 0.0, 0.0), 0.018, "iron_dark", sides=8, chamfer=0.0)
        wheels.append(w)
    bal = oak.Shape(name + "_balance")                     # local: lying flat, its staff along y through the origin
    ring(bal, (0.0, 0.0, 0.0), "y", [BALANCE_R] * 28, [BALANCE_R - 0.025] * 28, 0.025, "gold")
    for k in range(2):
        th = math.pi * k / 2
        bal.beam((-math.cos(th) * (BALANCE_R - 0.02), 0.0, -math.sin(th) * (BALANCE_R - 0.02)),
                 (math.cos(th) * (BALANCE_R - 0.02), 0.0, math.sin(th) * (BALANCE_R - 0.02)), 0.014, "gold")
    for k in range(8):           # the little weight screws round the rim
        th = 2 * math.pi * k / 8
        bal.cyl((math.cos(th) * BALANCE_R, 0.0, math.sin(th) * BALANCE_R), (math.cos(th) * (BALANCE_R + 0.025), 0.0, math.sin(th) * (BALANCE_R + 0.025)), 0.012, "silver", sides=6, chamfer=0.0)
    bal.cyl((0.0, -0.04, 0.0), (0.0, 0.03, 0.0), 0.012, "iron_dark", sides=6, chamfer=0.0)
    return t, bed, wheels, bal


def gather_joints(name):
    """The joints every gather machine shares."""
    piv = {"%s_wheel_%d" % (name, k + 1): (0.0, WHEEL_Y, z) for k, z in enumerate(WHEEL_Z)}
    piv[name + "_balance"] = BALANCE
    return piv


def build_sawmill(name, step):
    """The sawmill at a step: the case, the guide posts on the roof, the arm and its blade."""
    t, bed, wheels, bal = gather_case(name, step, open_roof_slot=True)
    metal = "iron_dark" if step in ("stone", "iron") else "frame"
    for sx in (-1.0, 1.0):       # the two guide posts the arm slides on, brass capped
        t.cyl((sx * GUIDE_X, ROOF_TOP, 0.0), (sx * GUIDE_X, GUIDE_TOP, 0.0), 0.032, "iron", sides=8, chamfer=0.006)
        t.box((sx * GUIDE_X, ROOF_TOP + 0.03, 0.0), (0.12, 0.06, 0.16), metal, chamfer=0.01)
        t.lathe((sx * GUIDE_X, GUIDE_TOP, 0.0), (sx * GUIDE_X, GUIDE_TOP + 0.07, 0.0), [(0, 0.05), (0.5, 0.055), (1, 0.0)], "gold", sides=10)
    arm = oak.Shape(name + "_arm")                         # local: the blade's axle at the origin; slide it along local y
    arm.box((0.0, CROSS, 0.0), (2 * GUIDE_X + 0.04, 0.07, 0.1), metal, chamfer=0.012)
    for sx in (-1.0, 1.0):
        arm.cyl((sx * GUIDE_X, CROSS - 0.06, 0.0), (sx * GUIDE_X, CROSS + 0.06, 0.0), 0.058, "gold", sides=10, chamfer=0.01)
        arm.box((sx * 0.055, CROSS / 2, 0.0), (0.02, CROSS, 0.08), "iron" if step != "iron" else "iron_dark", chamfer=0.004)
        arm.cyl((sx * 0.045, 0.0, 0.0), (sx * 0.075, 0.0, 0.0), 0.045, "gold", sides=10, chamfer=0.006)
    arm.cyl((-0.08, 0.0, 0.0), (0.08, 0.0, 0.0), 0.022, "iron_dark", sides=8, chamfer=0.0)
    blade = oak.Shape(name + "_blade")                     # local: lying in the y-z plane round its axle along x
    teeth = 18
    outline = []
    for k in range(teeth):
        outline += [SAW_R, SAW_R * 0.88, SAW_R * 0.88]
    n = len(outline)
    verts = []
    for sgn in (-1.0, 1.0):
        for k, r in enumerate(outline):
            a = 2 * math.pi * k / n
            verts.append((sgn * 0.018, math.sin(a) * r, math.cos(a) * r))
    faces = [tuple(range(n)), tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)]
    blade.add(verts, faces, "silver")
    ring(blade, (0.0, 0.0, 0.0), "x", [SAW_R * 0.55] * 24, [SAW_R * 0.5] * 24, 0.04, "iron")
    blade.cyl((-0.04, 0.0, 0.0), (0.04, 0.0, 0.0), 0.08, "gold", sides=12, chamfer=0.01)
    return [t, bed, arm, blade] + wheels + [bal]


def sawmill_joints(name):
    piv = gather_joints(name)
    piv[name + "_arm"] = (0.0, SAW_UP, 0.0)
    piv[name + "_blade"] = (0.0, SAW_UP, 0.0)
    return piv, {name + "_blade": name + "_arm"}
