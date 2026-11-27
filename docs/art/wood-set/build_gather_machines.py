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
    """Two unit vectors across an axis ("x", "y" or "z"), and the axis itself, in game coordinates."""
    if axis == "z":       # the same turn as the other two (u cross v is minus the axis), so ring's faces turn outwards
        return (0.0, 1.0, 0.0), (1.0, 0.0, 0.0), (0.0, 0.0, 1.0)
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


def gather_case(name, step, open_roof_slot=False, roof_on=True, balance=BALANCE):
    """The case every gather machine shares, as the _frame shape, the bed's tread and the wheels and balance wheel parts.
    roof_on False leaves out the posts and the roof (a machine that builds its own upper works); the balance wheel stands
    on a brass bridge just under `balance`, its joint."""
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
    for sx in ((-1.0, 1.0) if roof_on else ()):
        for sz in (-1.0, 1.0):
            px, pz = sx * (HALF_X - 0.075), sz * (ROOF_Z - 0.075)
            if step == "wood":
                t.cyl((px, PLINTH, pz), (px, ROOF_LOW, pz), 0.055, posts, sides=8)
            else:
                t.box((px, (PLINTH + ROOF_LOW) / 2, pz), (0.1, ROOF_LOW - PLINTH, 0.1), posts, chamfer=0.012)
            t.cyl((px, ROOF_LOW - 0.005, pz), (px, ROOF_LOW - 0.045, pz), 0.07, "gold", sides=10, chamfer=0.006)
    ry, rh = (ROOF_LOW + ROOF_TOP) / 2, ROOF_TOP - ROOF_LOW
    if not roof_on:
        pass
    elif open_roof_slot:
        for sx in (-1.0, 1.0):
            t.box((sx * (HALF_X + SLOT) / 2, ry, 0.0), (HALF_X - SLOT, rh, 2 * ROOF_Z), roof, chamfer=0.012)
    else:
        t.box((0.0, ry, 0.0), (2 * HALF_X, rh, 2 * ROOF_Z), roof, chamfer=0.012)
    for sz in ((-1.0, 1.0) if roof_on else ()):       # a trim along the roof's ends
        t.box((0.0, ROOF_LOW + 0.01, sz * (ROOF_Z - 0.015)), (2 * HALF_X - 0.01, 0.03, 0.03), trim, chamfer=0.0)
    if step == "iron" and roof_on:
        for sx in (-1.0, 1.0):
            for k in range(4):
                z = -0.45 + k * 0.3
                t.cyl((sx * (HALF_X - 0.05), ROOF_TOP, z), (sx * (HALF_X - 0.05), ROOF_TOP + 0.014, z), 0.018, "iron", sides=6, chamfer=0.0)
    # the balance wheel's bridge: a brass plate under the wheel, the hairspring between them
    bx, by, bz = balance
    t.box((bx, by - 0.048, bz), (0.36, 0.024, 0.1), "gold", chamfer=0.006)
    spiral = [(bx + math.cos(a) * (0.02 + 0.012 * a), by - 0.03, bz + math.sin(a) * (0.02 + 0.012 * a)) for a in [k * 0.5 for k in range(16)]]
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


def gather_joints(name, balance=BALANCE):
    """The joints every gather machine shares."""
    piv = {"%s_wheel_%d" % (name, k + 1): (0.0, WHEEL_Y, z) for k, z in enumerate(WHEEL_Z)}
    piv[name + "_balance"] = balance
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


# The fletcher (combiner, card fletcher-model, his pick "fletcher B": the full line). Two lines in one tall open frame, read from
# -z (in) to +z (out), the way pieces ride:
#   the lower line, on the bed: the stick blade (combiner_stick_blade) turns each piece of wood into a stick at z STICK_Z;
#   the upper line, a narrow track high in the frame from the -z end to UPPER_END: the head hammer (combiner_hammer) swings
#   down on each mineral there and makes heads, which slide down a chute to the press;
#   the join press (combiner_press) comes straight down on the lower line at PRESS_Z and puts a head on the stick;
#   the feather wheel (combiner_feather_wheel) turns at FEATHER_Z and the arrow rides out;
#   on top, a sign arrow whose tip is one of four parts (combiner_tip_stone, _iron, _fire, _stun): world shows the one it makes.
UPPER_Y = 1.2          # the upper track's top
UPPER_END = 0.12       # where the upper track ends and its chute drops to the press
UPPER_HALF = 0.2       # half the upper track's tread width
TOP_Y = 1.5            # the top beams
STICK_Z, STICK_R = -0.5, 0.2
HAMMER = (0.0, 1.56, -0.18)      # the hammer's axle (along x): the head hangs at -z from it over the upper track
PRESS_Z, PRESS_TRAVEL = 0.38, 0.3
FEATHER_Z, FEATHER_R = 0.74, 0.17
SIGN_Y = 1.82                    # the sign arrow's shaft, lying along z on a mast over the press
SIGN_TIP = (0.0, SIGN_Y, 0.42)   # the tip parts' joint: the tip's base on the shaft
FLETCHER_BALANCE = (0.0, TOP_Y + 0.13, -0.84)   # on a bridge over the -z end's top beam
TIPS = {"stone": "stone", "iron": "iron_dark", "fire": "flame", "stun": "crystal"}


def build_fletcher(name, step):
    t, bed, wheels, bal = gather_case(name, step, roof_on=False, balance=FLETCHER_BALANCE)
    walls, posts, roof, trim = case_colours(step)
    metal = "iron_dark" if step in ("stone", "iron") else "frame"
    # the frame: four corner posts and two middle ones up to the top beams, a beam along each long side, cross beams
    def post(x, z, y0, y1):
        if step == "wood":
            t.cyl((x, y0, z), (x, y1, z), 0.05, posts, sides=8)
        else:
            t.box((x, (y0 + y1) / 2, z), (0.09, y1 - y0, 0.09), posts, chamfer=0.01)
    px = HALF_X - 0.07
    for sx in (-1.0, 1.0):
        for z in (-HALF_Z + 0.07, UPPER_END, HALF_Z - 0.07):
            post(sx * px, z, PLINTH, TOP_Y)
            t.cyl((sx * px, PLINTH + 0.005, z), (sx * px, PLINTH + 0.04, z), 0.065, "gold", sides=10, chamfer=0.006)
        t.box((sx * px, TOP_Y + 0.035, 0.0), (0.09, 0.07, 2 * HALF_Z - 0.04), roof, chamfer=0.012)
    for z in (-HALF_Z + 0.07, HALF_Z - 0.07):
        t.box((0.0, TOP_Y + 0.035, z), (2 * px, 0.06, 0.07), roof, chamfer=0.01)
    # the upper track: a deck between the posts, its tread narrow, low rails, its chute down to the press
    deck_z0, deck_z1 = -HALF_Z + 0.03, UPPER_END
    t.box((0.0, UPPER_Y - 0.05, (deck_z0 + deck_z1) / 2), (2 * (UPPER_HALF + 0.1), 0.08, deck_z1 - deck_z0), walls, chamfer=0.01)
    for z in (-HALF_Z + 0.07, UPPER_END):        # narrow, so the lower line shows past it from above; carried on two cross beams
        t.box((0.0, UPPER_Y - 0.12, z), (2 * px, 0.06, 0.07), roof, chamfer=0.008)
    for sx in (-1.0, 1.0):
        t.box((sx * (UPPER_HALF + 0.03), UPPER_Y + 0.02, (deck_z0 + deck_z1) / 2), (0.06, 0.07, deck_z1 - deck_z0), trim, chamfer=0.008)
    upper = oak.tread(name + "_upper_tread", lambda u: ((0.0, UPPER_Y - oak.TOP, deck_z0 + (deck_z1 - deck_z0) * u), (0.0, 0.0, 1.0)), 1, 0.0, 1.1)
    upper.v = [(x * UPPER_HALF / (oak.WIDTH / 2 - oak.RAIL), y, z) for x, y, z in upper.v]
    t.ramp(UPPER_END, UPPER_Y - 0.01, PRESS_Z - 0.12, 0.92, 0.2, 0.025, "iron")      # the chute the heads slide down
    for sx in (-1.0, 1.0):
        t.ramp(UPPER_END, UPPER_Y + 0.04, PRESS_Z - 0.12, 0.97, 0.02, 0.06, trim, x=sx * 0.11)
    # the hammer's post and bearing beside the upper track
    t.box((0.3, (UPPER_Y + HAMMER[1]) / 2, HAMMER[2]), (0.07, HAMMER[1] - UPPER_Y + 0.1, 0.07), metal, chamfer=0.008)
    t.cyl((0.27, HAMMER[1], HAMMER[2]), (0.38, HAMMER[1], HAMMER[2]), 0.05, "gold", sides=10, chamfer=0.006)
    # the stick blade's hanger under the upper deck
    for sx in (-1.0, 1.0):
        t.box((sx * 0.06, (UPPER_Y - 0.09 + BED_Y + STICK_R + 0.02) / 2, STICK_Z), (0.02, UPPER_Y - 0.09 - (BED_Y + STICK_R + 0.02), 0.07), "iron", chamfer=0.004)
        t.cyl((sx * 0.05, BED_Y + STICK_R + 0.02, STICK_Z), (sx * 0.08, BED_Y + STICK_R + 0.02, STICK_Z), 0.04, "gold", sides=10, chamfer=0.006)
    # the press's gantry: two posts on the bed's rails and a head beam, a brass guide round the plunger
    for sx in (-1.0, 1.0):
        post(sx * 0.37, PRESS_Z, BED_Y, TOP_Y)
    t.box((0.0, TOP_Y - 0.04, PRESS_Z), (0.82, 0.08, 0.1), metal, chamfer=0.01)
    t.cyl((0.0, TOP_Y - 0.1, PRESS_Z), (0.0, TOP_Y + 0.02, PRESS_Z), 0.06, "gold", sides=10, chamfer=0.006)
    # the feather wheel's hanger from a cross beam
    t.box((0.0, TOP_Y - 0.04, FEATHER_Z), (2 * px, 0.07, 0.08), metal, chamfer=0.01)
    for sx in (-1.0, 1.0):
        t.box((sx * 0.07, (TOP_Y - 0.08 + BED_Y + FEATHER_R + 0.03) / 2, FEATHER_Z), (0.02, TOP_Y - 0.08 - (BED_Y + FEATHER_R + 0.03), 0.07), "iron", chamfer=0.004)
    # the sign: a mast on the press's head beam, a fat arrow lying along z pointing out (+z), feathers at its tail
    t.cyl((0.0, TOP_Y, PRESS_Z - 0.1), (0.0, SIGN_Y, PRESS_Z - 0.1), 0.03, metal, sides=8, chamfer=0.0)
    t.cyl((0.0, SIGN_Y, -0.4), (0.0, SIGN_Y, SIGN_TIP[2] + 0.01), 0.045, "cut", sides=8, chamfer=0.01)
    t.box((0.0, SIGN_Y, -0.29), (0.3, 0.014, 0.22), "plank", chamfer=0.0)       # the feathers, crossed
    t.box((0.0, SIGN_Y, -0.29), (0.014, 0.3, 0.22), "plank", chamfer=0.0)
    tips = []
    for kind, colour in TIPS.items():
        tip = oak.Shape("%s_tip_%s" % (name, kind))      # local: its base at the origin, pointing +z
        tip.lathe((0.0, 0.0, 0.0), (0.0, 0.0, 0.3), [(0, 0.06), (0.05, 0.13), (1, 0)], colour, sides=8, smooth=False)
        tips.append(tip)
    # the moving tools
    blade = oak.Shape(name + "_stick_blade")              # local: round its axle along x; spin about local x
    outline = []
    for k in range(14):
        outline += [STICK_R, STICK_R * 0.86, STICK_R * 0.86]
    n = len(outline)
    verts = [(sgn * 0.016, math.sin(2 * math.pi * k / n) * r, math.cos(2 * math.pi * k / n) * r) for sgn in (-1.0, 1.0) for k, r in enumerate(outline)]
    blade.add(verts, [tuple(range(n)), tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], "silver")
    blade.cyl((-0.05, 0.0, 0.0), (0.05, 0.0, 0.0), 0.05, "gold", sides=10, chamfer=0.006)
    hammer = oak.Shape(name + "_hammer")                  # local: the axle along x; swing about local x, the head comes down
    hammer.cyl((0.0, 0.0, 0.0), (0.3, 0.0, 0.0), 0.022, "iron_dark", sides=8, chamfer=0.0)
    hammer.beam((0.0, 0.0, 0.0), (0.0, 0.02, -0.3), 0.05, metal)
    hammer.box((0.0, -0.06, -0.34), (0.17, 0.15, 0.16), "iron" if step != "iron" else "iron_dark", chamfer=0.02)
    hammer.box((0.0, -0.06, -0.34), (0.19, 0.04, 0.18), "gold", chamfer=0.006)
    press = oak.Shape(name + "_press")                    # local: the plunger's top at the origin; slide along local y
    press.cyl((0.0, 0.0, 0.0), (0.0, -0.42, 0.0), 0.03, "iron", sides=8, chamfer=0.0)
    press.box((0.0, -0.47, 0.0), (0.2, 0.1, 0.16), "iron_dark" if step != "iron" else "iron", chamfer=0.015)
    press.box((0.0, -0.4, 0.0), (0.12, 0.04, 0.12), "gold", chamfer=0.006)
    feather = oak.Shape(name + "_feather_wheel")          # local: round its axle along x; spin about local x
    feather.cyl((-0.08, 0.0, 0.0), (0.08, 0.0, 0.0), 0.04, "gold", sides=10, chamfer=0.006)
    for k in range(6):
        th = 2 * math.pi * k / 6
        d = (0.0, math.sin(th), math.cos(th))
        e = (0.0, math.cos(th), -math.sin(th))
        p = lambda r, w: (0.0, d[1] * r + e[1] * w, d[2] * r + e[2] * w)
        feather.beam(p(0.03, 0.0), p(FEATHER_R * 0.55, 0.0), 0.02, "frame")
        verts = [(sx * 0.012, *p(r, w)[1:]) for sx in (-1.0, 1.0) for r, w in ((FEATHER_R * 0.35, 0.0), (FEATHER_R, -0.05), (FEATHER_R, 0.04))]
        feather.add(verts, [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], "petal_white")
    return [t, bed, upper, blade, hammer, press, feather] + tips + wheels + [bal]


def fletcher_joints(name):
    piv = gather_joints(name, FLETCHER_BALANCE)
    piv[name + "_stick_blade"] = (0.0, BED_Y + STICK_R + 0.02, STICK_Z)
    piv[name + "_hammer"] = HAMMER
    piv[name + "_press"] = (0.0, TOP_Y - 0.08, PRESS_Z)
    piv[name + "_feather_wheel"] = (0.0, BED_Y + FEATHER_R + 0.03, FEATHER_Z)
    for kind in TIPS:
        piv["%s_tip_%s" % (name, kind)] = SIGN_TIP
    return piv, {}


def fletcher_props():
    """What rides inside the fletcher, each its own small model lying along z, its middle on the ground: a stick, a head
    (one neutral grey: world tints it with the arrow item's tip colour) and a stick with its head."""
    stick = oak.Shape("combiner_stick")
    stick.cyl((0.0, 0.03, -0.3), (0.0, 0.03, 0.26), 0.028, "cut", sides=6, chamfer=0.0)
    head = oak.Shape("combiner_head")
    head.lathe((0.0, 0.05, -0.08), (0.0, 0.05, 0.08), [(0, 0.03), (0.1, 0.055), (1, 0)], "silver", sides=6, smooth=False)
    both = oak.Shape("combiner_stick_head")
    both.cyl((0.0, 0.03, -0.3), (0.0, 0.03, 0.2), 0.028, "cut", sides=6, chamfer=0.0)
    both.lathe((0.0, 0.03, 0.18), (0.0, 0.03, 0.34), [(0, 0.03), (0.1, 0.055), (1, 0)], "silver", sides=6, smooth=False)
    return [stick, head, both]
