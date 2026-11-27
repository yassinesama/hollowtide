"""The refiners as one belt line (27 Nov, card FTT-402 refiner-rich-look). His words, through the lead: "refiners are ONE belt
wide where items go in and out", "only one entry tile and one exit tile connect, straight across, one belt wide; everything
else is decoration", "make the entry and exit clearly read as belt openings, and the decoration clearly not", the ballista's
level of detail and moving parts that show the work. His pictures: docs/art/reference/his-sawmill-reference-a and -b.

THE CONTRACT FOR WORLD, MAP AND CONTENT (the same for every kind built here):
  - Footprint: 1 tile across the belt, 2 tiles along it. Game coordinates: x right, y up, z north; origin on the ground in
    the middle of the 1 by 2 footprint, so x -0.5..0.5 and z -1..1. Decoration (the side yard, the pulley, eaves) hangs over
    the sides as look only; nothing connects there.
  - Entry: the middle of the north short end, (0, 0.24, 1). Exit: the middle of the south short end, (0, 0.24, -1). Both are
    a straight belt's mouth: band at belt height 0.24, 0.8 wide, the belt's own side beams (0.4 to 0.49 off the middle, top
    0.285), so a straight belt laid on the tile north and the tile south meets it with no step and no gap. As content: "in"
    north, "out" south. Turn the model for other directions.
  - Item path: level at y 0.24 along x 0, from z 1 to z -1 (along -z), worked at the kind's WORK point (z only).
  - Files in unity/Assets/Hollowtide/Art/Feel/refiners: <kind>_line.glb (wood step), _plank, _stone, _iron. Same parts at
    the same joints in all four steps (the export refuses otherwise). Parts (P = <kind>_line):
      P_frame      the building, never moves
      P_tread      the band, 2 m long; scroll it like a belt's band (V runs the way items ride, 2 per 2 m)
    and each kind's moving parts, listed in MOVES below with their joints in the joints function.

Loaded with exec after the wood-set builders and build_refiners.py's belt sizes (line_headless.py does it): oak, Shape, gear,
ring come from them.
"""
import math
import random

from mathutils import Vector

_belts = dict(globals())
exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/belts/build_belts.py").read(), _belts)
BELT_TOP, DECK = _belts["TOP"], _belts["DECK"]
BEAM_IN, BEAM_OUT, BEAM_LOW, BEAM_TOP = _belts["BEAM_IN"], _belts["BEAM_OUT"], _belts["BEAM_LOW"], _belts["BEAM_TOP"]

HZ = 1.0                       # half the length: the mouths at z +HZ (in) and -HZ (out)
STEPS_ALL = ("wood", "plank", "stone", "iron")
WORK = {"sawmill": 0.0}
FILE = {k: k + "_line" for k in WORK}

# the sawmill (his pictures: a log cabin over the belt, the great blade standing through the roof's ridge, a fenced yard)
HOUSE_Z = 0.56                 # the cabin covers z -HOUSE_Z..HOUSE_Z; the belt runs open before and after it
WALL_X = 0.47                  # the log walls' middle line
LOG_R = 0.052
COURSES = 6                    # logs in a wall, from the beams' top
EAVE_Y = BEAM_TOP + 2 * LOG_R * COURSES + 0.01     # the top of the walls: 0.92
EAVE_X = 0.64                  # the roof's lower edge, over the walls
RIDGE_Y = 1.34
LINTEL_Y = 0.78                # the mouths' lintels: clear of a log riding (top 0.66)
SAW_R = 0.56
SAW = (0.0, 1.16, WORK["sawmill"])  # the blade's axle (along x): its lowest tooth at 0.6 bites the log's top (0.66), its top stands 0.38 over the ridge
CARRIAGE = (0.0, BEAM_TOP, 0.5)     # the log carriage at the start of its run
CARRIAGE_TRAVEL = 0.9               # it slides along -z this far, pushing the log under the blade, then back
CHUTE_TOP = (-0.52, 0.56, -0.18)    # the slab chute: from the west wall's window down into the yard
CHUTE_FOOT = (-0.98, 0.1, -0.18)
SLAB_MOVE = tuple(b - a for a, b in zip(CHUTE_TOP, CHUTE_FOOT))
PULLEY = (0.62, 0.42, 0.3)          # the drive wheel outside the east side, its belt up to the blade's axle
PULLEY_R = 0.2
YARD = (-1.38, -0.56, -0.92, 0.92)  # the side yard, look only: x from, x to, z from, z to

MOVES = {
    "sawmill": [
        ("blade", "spins about local x (the axle along x), fast while working"),
        ("carriage", "slides along local z from 0 to -CARRIAGE_TRAVEL (0.9) pushing the log under the blade, then back"),
        ("slab", "slides by SLAB_MOVE (-0.46, -0.46, 0) down the chute into the yard, then hides and starts again"),
        ("pulley", "spins about local x while working (drives the blade by its belt)"),
        ("dust", "an empty at the cut, where the sawdust flies from"),
    ],
}


def line_path(z0=HZ, z1=-HZ):
    """The belt line: from the entry (north) to the exit (south), along -z."""
    return lambda u: ((0.0, 0.0, z0 + (z1 - z0) * u), (0.0, 0.0, -1.0))


def slab(s, centre, axes, half, colour):
    """A board of any slant: centre, three unit axes (u along, v across, w thickness) and the half sizes along them."""
    c = Vector(centre)
    u, v, w = (Vector(a).normalized() * h for a, h in zip(axes, half))
    verts = [tuple(c + su * u + sv * v + sw * w) for su in (-1, 1) for sv in (-1, 1) for sw in (-1, 1)]
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    s.add(verts, faces, colour)


def step_colours(step):
    """What the case is made of at each step."""
    return {
        "wood": {"log": "bark", "end": "cut", "board": ("table", "frame"), "roof": ("frame", "peg"), "post": "bark", "trim": "peg", "metal": "iron_dark"},
        "plank": {"log": "table", "end": "plank", "board": ("plank", "slat"), "roof": ("table", "seam"), "post": "table", "trim": "seam", "metal": "iron_dark"},
        "stone": {"log": "table", "end": "plank", "board": ("plank", "slat"), "roof": ("stone_dark", "stone"), "post": "cut_stone_dark", "trim": "mortar", "metal": "iron_dark"},
        "iron": {"log": "frame", "end": "cut", "board": ("table", "frame"), "roof": ("iron_dark", "iron"), "post": "iron_dark", "trim": "iron_dark", "metal": "iron"},
    }[step]


# ---------------------------------------------------------------- the belt line, shared by every kind

def line_belt(t, name, step):
    """The belt through the building: side beams and bed the whole 2 m, sleepers, straps at the open ends, and the band."""
    path = line_path()
    for sign in (-1.0, 1.0):
        a, b = sorted((sign * BEAM_IN, sign * BEAM_OUT))
        t.sweep(path, 2, a, b, BEAM_LOW, BEAM_TOP, "frame", chamfer=0.022)
    t.sweep(path, 2, -BEAM_IN, BEAM_IN, BEAM_LOW + 0.03, BELT_TOP - 0.008, "peg", chamfer=0.0)
    for z in (0.78, 0.3, -0.3, -0.78):
        t.cyl((-0.5, 0.045, z), (0.5, 0.045, z), 0.052, "bark", sides=7, chamfer=0.0, cap_colour="cut")
    for z in (0.8, -0.8):              # an iron strap over each beam, as on every belt tile
        for sign in (-1.0, 1.0):
            x = sign * (BEAM_IN + BEAM_OUT) / 2
            t.box((x, BEAM_TOP - 0.1, z), (BEAM_OUT - BEAM_IN + 0.014, 0.21, 0.04), "iron_dark", chamfer=0.004)
    return _belts["deck_tread"](name + "_tread", path, 2, 0.0, 2.0)


def mouth(t, z, sign, step, c):
    """A belt opening: two posts on the beams, a lintel log, a brass arrow on the lintel pointing the way items ride, and
    the gable boards above. sign: +1 at the north (entry) end, -1 at the south (exit)."""
    for sx in (-1.0, 1.0):
        x = sx * (BEAM_OUT - 0.035)
        t.box((x, (BEAM_TOP + EAVE_Y) / 2, z), (0.085, EAVE_Y - BEAM_TOP, 0.085), c["post"], chamfer=0.016)
        t.box((x, BEAM_TOP + 0.03, z), (0.12, 0.06, 0.12), c["trim"], chamfer=0.01)
        t.box((x, LINTEL_Y - 0.09, z - sign * 0.045), (0.06, 0.05, 0.02), "gold", chamfer=0.004)     # a brass corner plate
    t.cyl((-EAVE_X + 0.04, LINTEL_Y + 0.05, z), (EAVE_X - 0.04, LINTEL_Y + 0.05, z), 0.055, c["log"], sides=8, chamfer=0.01, cap_colour=c["end"])
    # the arrow plate on the lintel's face, pointing down the belt (-z) as seen from outside
    fz = z + sign * 0.06
    t.box((0.0, LINTEL_Y + 0.05, fz), (0.3, 0.1, 0.012), c["board"][0], chamfer=0.004)
    # a brass arrow on the plate pointing down at the belt: "the belt goes in here"
    y, fz = LINTEL_Y + 0.05, fz + sign * 0.008
    face = (lambda pts: pts) if sign > 0 else (lambda pts: pts[::-1])
    t.add(face([(-0.012, y - 0.005, fz), (0.012, y - 0.005, fz), (0.012, y + 0.04, fz), (-0.012, y + 0.04, fz)]), [(0, 1, 2, 3)], "gold")
    t.add(face([(0.0, y - 0.045, fz), (0.035, y - 0.005, fz), (-0.035, y - 0.005, fz)]), [(0, 1, 2)], "gold")
    # the gable over the lintel: vertical boards up to the roof line
    for k in range(-5, 6):
        x = k * 0.11
        top = RIDGE_Y - (RIDGE_Y - EAVE_Y) * abs(x) / EAVE_X - 0.02
        if top - (LINTEL_Y + 0.1) > 0.04:
            t.box((x, (LINTEL_Y + 0.1 + top) / 2, z), (0.1, top - LINTEL_Y - 0.1, 0.03), c["board"][abs(k) % 2], chamfer=0.006)


def roof(t, step, c, slot=0.0):
    """A plank gable roof along z over the cabin, boards running down the slopes, a slot along the ridge (slot: its half
    width) where a blade stands through, ridge stubs at the ends."""
    z0, z1 = -HOUSE_Z - 0.12, HOUSE_Z + 0.12
    for sx in (-1.0, 1.0):
        top = Vector((sx * (slot + 0.01), RIDGE_Y, 0.0))
        low = Vector((sx * EAVE_X, EAVE_Y, 0.0))
        down = (low - top).normalized()
        normal = Vector((sx * -down.y, sx * down.x, 0.0)) * sx
        normal = normal if normal.y > 0 else -normal
        n = 9
        for k in range(n):
            za = z0 + (z1 - z0) * k / n
            zb = z0 + (z1 - z0) * (k + 1) / n
            mid = (top + low) / 2 + normal * (0.018 + 0.006 * (k % 2))
            mid.z = (za + zb) / 2
            slab(t, mid, (down, (0, 0, 1), normal), ((low - top).length / 2 + 0.03, (zb - za) / 2 - 0.006, 0.018), c["roof"][k % 2])
        # a purlin under the boards, resting on the gables
        p = top.lerp(low, 0.55) - normal * 0.03
        t.cyl((p.x, p.y, z0 + 0.02), (p.x, p.y, z1 - 0.02), 0.03, c["log"], sides=6, chamfer=0.0, cap_colour=c["end"])
    for z in (z0 - 0.01, z1 + 0.01):    # the ridge's end stubs with a brass cap
        t.box((0.0, RIDGE_Y + 0.03, z), (0.12, 0.08, 0.14), c["post"], chamfer=0.016)
        t.box((0.0, RIDGE_Y + 0.08, z), (0.07, 0.03, 0.09), "gold", chamfer=0.006)


def log_wall(t, x, z0, z1, y0, courses, c, window=None, rng=None):
    """A wall of logs along z at x, their cut ends standing out past the corners; window: (z0, z1, from course, to course)."""
    for k in range(courses):
        y = y0 + LOG_R + 2 * LOG_R * k
        r = LOG_R * (0.94 + 0.08 * ((k * 5) % 3) / 2)
        spans = [(z0 - 0.07, z1 + 0.07)]
        if window and window[2] <= k < window[3]:
            spans = [(z0 - 0.07, window[0]), (window[1], z1 + 0.07)]
        for a, b in spans:
            t.cyl((x, y, a), (x, y, b), r, c["log"], sides=8, chamfer=0.008, cap_colour=c["end"])


def rail_fence(t, a, b, c, gate=None):
    """A yard fence from a to b (x, z): square posts and two rails, rails left out across a gate (from, to along the run)."""
    va, vb = Vector((a[0], 0.0, a[1])), Vector((b[0], 0.0, b[1]))
    run = (vb - va).length
    n = max(1, round(run / 0.46))
    for k in range(n + 1):
        p = va.lerp(vb, k / n)
        lean = 0.012 * ((k * 3) % 3 - 1)
        t.box((p.x, 0.27, p.z), (0.06, 0.54, 0.06), c["post"], chamfer=0.012, turn=lean)
        t.box((p.x, 0.555, p.z), (0.045, 0.03, 0.045), c["post"], chamfer=0.012)
    for k in range(n):
        if gate and gate[0] <= k < gate[1]:
            continue
        p, q = va.lerp(vb, k / n), va.lerp(vb, (k + 1) / n)
        for y in (0.22, 0.42):
            sag = 0.008 * (k % 2)
            t.beam((p.x, y - sag, p.z), (q.x, y + sag, q.z), 0.04, c["board"][1])


# ---------------------------------------------------------------- the sawmill

def build_sawmill_line(name, step):
    c = step_colours(step)
    t = Shape(name + "_frame")
    tread = line_belt(t, name, step)
    rng = random.Random(7)
    # the cabin: a log wall on the west with the slab window, an open east side on posts with a log rail (the work is seen
    # from there), the open mouths at both ends, a plank roof with the blade's slot
    if step in ("stone", "iron"):
        for sx in (-1.0, 1.0):     # a stone footing under the walls
            t.box((sx * WALL_X, BEAM_TOP + 0.06, 0.0), (0.12, 0.12, 2 * HOUSE_Z + 0.1), "cut_stone", chamfer=0.02)
            for k in range(4):
                t.box((sx * (WALL_X + 0.061), BEAM_TOP + 0.06, -HOUSE_Z + 0.14 + k * 0.28), (0.004, 0.11, 0.008), "mortar", chamfer=0.0)
    y0 = BEAM_TOP + (0.12 if step in ("stone", "iron") else 0.0)
    courses = COURSES - (1 if step in ("stone", "iron") else 0)
    log_wall(t, -WALL_X, -HOUSE_Z, HOUSE_Z, y0, courses, c, window=(CHUTE_TOP[2] - 0.13, CHUTE_TOP[2] + 0.13, 1, 4))
    log_wall(t, WALL_X, -HOUSE_Z, HOUSE_Z, LINTEL_Y - 0.02, 2, c)           # the east side: two top logs on posts
    for z in (-HOUSE_Z + 0.05, 0.0, HOUSE_Z - 0.05):
        t.box((WALL_X, (BEAM_TOP + LINTEL_Y) / 2, z), (0.08, LINTEL_Y - BEAM_TOP, 0.08), c["post"], chamfer=0.014)
    t.cyl((WALL_X + 0.02, 0.5, -HOUSE_Z), (WALL_X + 0.02, 0.5, HOUSE_Z), 0.03, c["board"][1], sides=6, chamfer=0.0)
    for z, sign in ((HOUSE_Z, 1.0), (-HOUSE_Z, -1.0)):
        mouth(t, z, sign, step, c)
    roof(t, step, c, slot=0.035)
    if step == "iron":         # iron straps round the wall corners and a riveted ridge
        for sx in (-1.0, 1.0):
            for z in (-HOUSE_Z, HOUSE_Z):
                t.box((sx * WALL_X, (y0 + EAVE_Y) / 2, z), (0.13, EAVE_Y - y0, 0.02), "iron", chamfer=0.004)
    # the blade's bearings: two iron hangers from the purlins down to the axle, and its axle out through the east side
    sx_, sy_, sz_ = SAW
    for sx in (-1.0, 1.0):
        t.beam((sx * 0.09, sy_, sz_), (sx * 0.3, RIDGE_Y - 0.12, sz_), 0.04, c["metal"])
        t.cyl((sx * 0.07, sy_, sz_), (sx * 0.11, sy_, sz_), 0.05, "gold", sides=10, chamfer=0.008)
    t.cyl((WALL_X - 0.03, sy_, sz_), (WALL_X + 0.03, sy_, sz_), 0.07, "gold", sides=10, chamfer=0.008)     # the bearing in the east rail
    # the carriage's rails: iron bars on the beams' tops through the cabin
    for sx in (-1.0, 1.0):
        x = sx * (BEAM_IN + BEAM_OUT) / 2
        t.box((x, BEAM_TOP + 0.01, 0.0), (0.03, 0.02, 2 * HOUSE_Z + 0.2), "iron", chamfer=0.004)
    # the slab chute: two side boards and a floor from the west window down into the yard
    a, b = Vector(CHUTE_TOP), Vector(CHUTE_FOOT)
    along = (b - a).normalized()
    up = Vector((-along.y, along.x, 0.0))
    up = up if up.y > 0 else -up
    mid = (a + b) / 2
    slab(t, mid - up * 0.03, (along, (0, 0, 1), up), ((b - a).length / 2 + 0.04, 0.12, 0.012), c["board"][0])
    for sz in (-1.0, 1.0):
        slab(t, mid + Vector((0, 0, sz * 0.12)) + up * 0.01, (along, up, (0, 0, 1)), ((b - a).length / 2 + 0.04, 0.05, 0.01), c["board"][1])
    t.box((CHUTE_FOOT[0] + 0.05, CHUTE_FOOT[1] / 2, CHUTE_FOOT[2]), (0.05, CHUTE_FOOT[1] + 0.02, 0.05), c["post"], chamfer=0.01)
    sawmill_yard(t, step, c, rng)
    # the drive: the big pulley outside the east side on a trestle, a leather belt up to the blade's small pulley
    px, py, pz = PULLEY
    for sz in (-1.0, 1.0):
        t.beam((px + 0.08, 0.0, pz + sz * 0.16), (px + 0.08, py + 0.02, pz), 0.05, c["post"])
        t.beam((px - 0.06, 0.0, pz + sz * 0.16), (px - 0.06, py + 0.02, pz), 0.05, c["post"])
    t.cyl((px - 0.1, py, pz), (px + 0.12, py, pz), 0.02, c["metal"], sides=6, chamfer=0.0)
    for sz in (-1.0, 1.0):     # the belt's two runs, from the big wheel's rim to the small pulley's
        t.beam((px, py + sz * 0.0 + 0.0, pz + sz * PULLEY_R), (px, sy_, sz_ + sz * 0.07), 0.022, "clay_dark")
    # the blade
    blade = Shape(name + "_blade")     # local: the axle along x through the origin
    outline = []
    for k in range(24):
        outline += [SAW_R, SAW_R * 0.9, SAW_R * 0.9]
    m = len(outline)
    verts = [(sgn * 0.012, math.sin(2 * math.pi * k / m) * r, math.cos(2 * math.pi * k / m) * r) for sgn in (-1.0, 1.0) for k, r in enumerate(outline)]
    blade.add(verts, [tuple(range(m)), tuple(range(2 * m - 1, m - 1, -1))] + [(k, (k + 1) % m, m + (k + 1) % m, m + k) for k in range(m)], "silver")
    ring(blade, (0.0, 0.0, 0.0), "x", [SAW_R * 0.62] * 32, [SAW_R * 0.56] * 32, 0.03, "iron")
    for k in range(6):         # six holes' worth of spokes: dark bars from hub to ring
        th = 2 * math.pi * k / 6
        blade.beam((0.0, math.sin(th) * 0.07, math.cos(th) * 0.07), (0.0, math.sin(th) * SAW_R * 0.57, math.cos(th) * SAW_R * 0.57), 0.026, "iron")
    blade.cyl((-0.06, 0.0, 0.0), (0.06, 0.0, 0.0), 0.08, "gold", sides=12, chamfer=0.012)
    blade.cyl((-0.07, 0.0, 0.0), (WALL_X + 0.1, 0.0, 0.0), 0.022, "iron_dark", sides=8, chamfer=0.0)       # the axle
    blade.cyl((WALL_X + 0.06, 0.0, 0.0), (WALL_X + 0.13, 0.0, 0.0), 0.075, "copper", sides=10, chamfer=0.01)  # its belt pulley
    # the carriage: two sleds on the rails with uprights and iron dogs gripping the log's sides, clear of the blade's plane
    carriage = Shape(name + "_carriage")     # local: on the beams' top at the run's start
    for sx in (-1.0, 1.0):
        x = sx * (BEAM_IN + BEAM_OUT) / 2
        carriage.box((x, 0.04, 0.0), (0.07, 0.05, 0.36), c["board"][1], chamfer=0.012)
        for dz in (-0.12, 0.12):
            carriage.box((x, 0.2, dz), (0.05, 0.34, 0.05), c["post"], chamfer=0.01)
        carriage.box((x, 0.38, 0.0), (0.06, 0.05, 0.32), c["board"][0], chamfer=0.01)
        carriage.box((x - sx * 0.1, 0.3, 0.0), (0.2, 0.04, 0.06), c["metal"], chamfer=0.006)           # the dog's arm
        carriage.lathe((x - sx * 0.2, 0.3, 0.0), (x - sx * 0.27, 0.27, 0.0), [(0, 0.03), (1, 0.0)], "iron", sides=4, smooth=False)
        for dz in (-0.12, 0.12):
            carriage.cyl((x, -0.005, dz), (x, 0.015, dz), 0.025, "gold", sides=8, chamfer=0.0)
    # the slab sliding down the chute: a bark-sided offcut
    sl = Shape(name + "_slab")         # local: at the chute's top
    slab(sl, (0.0, 0.03, 0.0), (along, up, (0, 0, 1)), (0.16, 0.02, 0.08), "cut")
    slab(sl, Vector((0.0, 0.03, 0.0)) + up * 0.022, (along, up, (0, 0, 1)), (0.16, 0.006, 0.08), "bark")
    # the big pulley: spokes, rim, a crank handle
    pulley = Shape(name + "_pulley")   # local: its axle along x through the origin
    ring(pulley, (0.0, 0.0, 0.0), "x", [PULLEY_R] * 20, [PULLEY_R * 0.8] * 20, 0.05, c["board"][0])
    for k in range(5):
        th = 2 * math.pi * k / 5
        pulley.beam((0.0, 0.0, 0.0), (0.0, math.sin(th) * PULLEY_R * 0.82, math.cos(th) * PULLEY_R * 0.82), 0.03, c["log"])
    pulley.cyl((-0.04, 0.0, 0.0), (0.04, 0.0, 0.0), 0.05, "gold", sides=10, chamfer=0.008)
    pulley.cyl((0.04, 0.0, PULLEY_R * 0.7), (0.15, 0.0, PULLEY_R * 0.7), 0.016, "cut", sides=6, chamfer=0.0)
    return [t, tread, blade, carriage, sl, pulley], [name + "_dust"]


def sawmill_yard(t, step, c, rng):
    """The side yard (look only, his pictures): a packed earth floor, a rail fence with a gate, a log pile with sawn ends,
    a stack of fresh planks, a chopping stump with an axe, sawdust at the chute's foot."""
    x0, x1, z0, z1 = YARD
    t.box(((x0 + x1) / 2, 0.006, (z0 + z1) / 2), (x1 - x0, 0.012, z1 - z0), "sand_foot", chamfer=0.0)
    rail_fence(t, (x0 + 0.04, z1 - 0.04), (x0 + 0.04, z0 + 0.04), c)
    rail_fence(t, (x0 + 0.04, z1 - 0.04), (x1 - 0.02, z1 - 0.04), c)
    rail_fence(t, (x0 + 0.04, z0 + 0.04), (x1 - 0.02, z0 + 0.04), c, gate=(0, 1))
    # the log pile at the back of the yard: logs along x on two bearers, cut ends to the south, pegs at the sides
    for z in (0.32, 0.78):
        t.box((-0.97, 0.04, z), (0.66, 0.07, 0.07), c["post"], chamfer=0.012)
    r = 0.07
    for row, xs in enumerate(((-1.22, -1.07, -0.92, -0.77), (-1.145, -0.995, -0.845), (-1.07, -0.92))):
        for k, x in enumerate(xs):
            y = 0.075 + r + row * r * 1.73
            d = 0.03 * ((k + row) % 3 - 1)
            t.cyl((x, y, 0.24 + d), (x, y, 0.86 + d), r - 0.004 * ((k + row) % 2), "bark", sides=8, chamfer=0.008, cap_colour="cut")
            for zz in (0.24 + d, 0.86 + d):
                t.cyl((x, y, zz - 0.004), (x, y, zz + 0.004), r * 0.55, "slat", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):
        t.box((-0.97 + sx * 0.34, 0.2, 0.55), (0.05, 0.36, 0.05), c["post"], chamfer=0.012)
    # the plank stack by the gate: layers crossing, the top ones pale and fresh
    for layer in range(5):
        y = 0.03 + layer * 0.045
        for k in range(3):
            if layer % 2 == 0:
                t.box((-1.0 + (k - 1) * 0.11, y, -0.5), (0.1, 0.035, 0.42), "plank" if layer > 2 else "slat", chamfer=0.006)
            else:
                t.box((-1.0, y, -0.5 + (k - 1) * 0.13), (0.42, 0.035, 0.1), "slat" if layer > 2 else "plank", chamfer=0.006)
    # the stump and its axe near the gate
    t.lathe((-0.72, 0.0, -0.78), (-0.72, 0.2, -0.78), [(0, 0.14), (0.15, 0.12), (1, 0.11)], "bark", sides=9, smooth=False)
    t.cyl((-0.72, 0.195, -0.78), (-0.72, 0.205, -0.78), 0.1, "cut", sides=9, chamfer=0.0)
    t.box((-0.7, 0.26, -0.78), (0.015, 0.09, 0.13), "silver", chamfer=0.004)
    t.beam((-0.7, 0.24, -0.82), (-0.62, 0.48, -0.95), 0.03, "cut")
    # sawdust and offcuts at the chute's foot
    for k in range(6):
        t.lump((CHUTE_FOOT[0] - 0.08 + rng.uniform(-0.1, 0.1), 0.02, CHUTE_FOOT[2] + rng.uniform(-0.14, 0.14)), 0.06, (1.0, 0.35, 1.0),
               "sand_cream", rng)
    for k in range(3):
        slab(t, (CHUTE_FOOT[0] - 0.15 + k * 0.07, 0.05 + k * 0.02, CHUTE_FOOT[2] - 0.05 + k * 0.05), ((1, 0.1 * k, 0.3), (0, 1, 0), (0, 0, 1)),
             (0.15, 0.02, 0.07), "cut" if k % 2 else "bark")


def sawmill_line_joints(name):
    return {name + "_blade": SAW, name + "_carriage": CARRIAGE, name + "_slab": CHUTE_TOP, name + "_pulley": PULLEY,
            name + "_dust": (0.0, BELT_TOP + 0.42, WORK["sawmill"])}, {}


BUILDERS = {"sawmill": (build_sawmill_line, sawmill_line_joints)}


def line_step(kind, step):
    """(shapes, empties, pivots, children) of a refiner line at a step; the parts are named after the kind's file."""
    name = FILE[kind]
    build, joints = BUILDERS[kind]
    shapes, empties = build(name, step)
    piv, ch = joints(name)
    return shapes, empties, piv, ch
