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
WORK = {"sawmill": 0.0, "mason": 0.1, "forge": 0.25, "combiner": 0.18}   # where each kind works an item, along z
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

# the mason: a stone house, a stamp on a stem through the ridge, worked by a rocking beam on the roof; a grinding wheel after
STAMP = (0.0, 0.96, WORK["mason"])  # the stamp's face at rest: clear of a stone riding (top 0.66)
STAMP_TRAVEL = 0.3                  # down onto the stone, then back
ROCKER = (0.46, 1.78, WORK["mason"])   # the rocking beam's pin on its post over the east roof; its west end holds the stem
ROCK_DOWN = 36.0                    # degrees about local z that bring the stem down by STAMP_TRAVEL
GRIND = (0.32, 0.43, -0.38)         # the grinding wheel beside the band after the stamp, its axle upright
GRIND_R = 0.13
# the forge: a brick house, the belt through a fire arch, then a helve hammer driven by a cam wheel; a chimney and bellows
ARCH_Z = (0.05, 0.45)               # the fire arch over the belt
ARCH_R, ARCH_SPRING = 0.42, 0.55
CHIMNEY = (-0.68, 1.95, WORK["forge"])
HAMMER = (0.4, 0.86, -0.32)         # the helve's pin (along z) on its post on the east beam; the head over x 0
HAMMER_DOWN = 31.0                  # degrees about local z that bring the head down onto the work (head bottom 0.9 to 0.68)
CAM = (0.72, 0.62, -0.32)           # the cam wheel under the helve's tail, outside the east side
CAM_R = 0.17
BELLOWS = (-1.12, 0.24, -0.2)       # the bellows' hinge (along z) in the yard; its top board lifts about it
BELLOWS_UP = 14.0
# the arrow maker: a plank house, a screw press over the shaft, then a feather wheel; an arrow sign over the entry
PRESS = (0.0, 1.0, WORK["combiner"])   # the press head's face at rest
PRESS_TRAVEL = 0.32
FEATHER = (0.0, 0.67, -0.38)        # the feather wheel's axle (along x): its vanes brush an arrow's top (0.45)
FEATHER_R = 0.16
SIGN = (0.24, 1.07, HOUSE_Z + 0.09)    # the sign arrow's tip over the entry, pointing east (+x)

MOVES = {
    "sawmill": [
        ("blade", "spins about local x (the axle along x), fast while working"),
        ("carriage", "slides along local z from 0 to -CARRIAGE_TRAVEL (0.9) pushing the log under the blade, then back"),
        ("slab", "slides by SLAB_MOVE (-0.46, -0.46, 0) down the chute into the yard, then hides and starts again"),
        ("pulley", "spins about local x while working (drives the blade by its belt)"),
        ("dust", "an empty at the cut, where the sawdust flies from"),
    ],
    "mason": [
        ("stamp", "slides down local y by STAMP_TRAVEL (0.3) onto the stone, then back up"),
        ("rocker", "swings about local z by +ROCK_DOWN (36 degrees, game axes) as the stamp goes down (its west end follows the stem), back as it rises"),
        ("grind", "spins about local y (an upright axle) while working, squaring the block's side"),
        ("chips", "an empty where the stamp meets the stone, where the stone chips fly from"),
    ],
    "forge": [
        ("fire", "the glowing coals and flames in the arch: glow and flicker it, never moves"),
        ("hammer", "swings about local z by HAMMER_DOWN (31 degrees) to strike, then back; 0 is up"),
        ("cam", "spins about local z while working (its lobes lift the helve's tail)"),
        ("bellows", "the top board turns about local z by BELLOWS_UP (14 degrees) and back, pumping"),
        ("smoke", "an empty at the chimney's top"),
        ("sparks", "an empty where the hammer strikes"),
    ],
    "combiner": [
        ("press", "slides down local y by PRESS_TRAVEL (0.32) to set the head on the shaft, then back up"),
        ("handle", "the press's child: spins about local y while the press goes down"),
        ("feather", "spins about local x while working (fletches the arrow on its way out)"),
        ("tip_stone, tip_iron, tip_fire, tip_stun", "the sign arrow's tip over the entry: show the one the line makes, hide the rest"),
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


WALL_COLOURS = {"stone": ("cut_stone", "cut_stone_dark"), "brick": ("clay", "clay_dark"), "plank": ("table", "frame")}


def block_wall(t, x, z0, z1, y0, y1, kind, window=None):
    """A wall along z at x of laid blocks (stone or brick, courses offset by half a block) or of upright boards (plank);
    window: (z0, z1) left open from 0.1 over its foot to 0.18 under its top."""
    a, b = WALL_COLOURS[kind]
    if kind == "plank":
        n = round((z1 - z0) / 0.11)
        for k in range(n):
            z = z0 + (k + 0.5) * (z1 - z0) / n
            if window and window[0] < z < window[1]:
                t.box((x, y0 + 0.05, z), (0.05, 0.1, (z1 - z0) / n - 0.008), (a, b)[k % 2], chamfer=0.006)
                t.box((x, y1 - 0.09, z), (0.05, 0.18, (z1 - z0) / n - 0.008), (a, b)[k % 2], chamfer=0.006)
                continue
            t.box((x, (y0 + y1) / 2, z), (0.05, y1 - y0, (z1 - z0) / n - 0.008), (a, b)[k % 2], chamfer=0.006)
        for y in (y0 + 0.08, y1 - 0.06):
            t.box((x + math.copysign(0.03, x), y, (z0 + z1) / 2), (0.02, 0.05, z1 - z0), "frame", chamfer=0.004)
        return
    hb, lb = (0.1, 0.2) if kind == "stone" else (0.07, 0.15)
    t.box((x, (y0 + y1) / 2, (z0 + z1) / 2), (0.08, y1 - y0, z1 - z0), "mortar", chamfer=0.0)
    rows = max(1, round((y1 - y0) / hb))
    h = (y1 - y0) / rows
    for r in range(rows):
        y = y0 + (r + 0.5) * h
        z = z0 - (lb / 2 if r % 2 else 0.0)
        k = 0
        while z < z1 - 0.01:
            za, zb = max(z, z0), min(z + lb, z1)
            mid = (za + zb) / 2
            open_ = window and window[0] < mid < window[1] and y0 + 0.1 < y < y1 - 0.18
            if zb - za > 0.03 and not open_:
                t.box((x, y, mid), (0.1, h - 0.014, zb - za - 0.014), (a, b)[(k + r) % 2], chamfer=0.012)
            z += lb
            k += 1


def cabin(t, step, c, wall, window=None, slot=0.0, roofing=None):
    """The house over the belt every kind shares: a wall on the west (log, stone, brick or plank; window: a hole in it), an
    open east side on posts under a top rail so the work is seen, the two belt mouths, the plank roof (slot: an opening
    along the ridge for what stands through it; roofing: the kind's own two roof colours for the wood and plank steps, so the
    four houses tell apart at a glance), a stone footing from the stone step, iron straps on the iron step."""
    if roofing and step in ("wood", "plank"):
        c = dict(c, roof=roofing)
    footing = step in ("stone", "iron")
    if footing:
        for sx in (-1.0, 1.0):
            t.box((sx * WALL_X, BEAM_TOP + 0.06, 0.0), (0.12, 0.12, 2 * HOUSE_Z + 0.1), "cut_stone", chamfer=0.02)
            for k in range(4):
                t.box((sx * (WALL_X + 0.061), BEAM_TOP + 0.06, -HOUSE_Z + 0.14 + k * 0.28), (0.004, 0.11, 0.008), "mortar", chamfer=0.0)
    y0 = BEAM_TOP + (0.12 if footing else 0.0)
    if wall == "log":
        log_wall(t, -WALL_X, -HOUSE_Z, HOUSE_Z, y0, COURSES - (1 if footing else 0), c,
                 window=(window[0], window[1], 1, 4) if window else None)
    else:
        block_wall(t, -WALL_X, -HOUSE_Z + 0.04, HOUSE_Z - 0.04, y0, EAVE_Y, wall, window)
    log_wall(t, WALL_X, -HOUSE_Z, HOUSE_Z, LINTEL_Y - 0.02, 2, c)           # the east side: two top logs on posts
    for z in (-HOUSE_Z + 0.05, 0.0, HOUSE_Z - 0.05):
        t.box((WALL_X, (BEAM_TOP + LINTEL_Y) / 2, z), (0.08, LINTEL_Y - BEAM_TOP, 0.08), c["post"], chamfer=0.014)
    t.cyl((WALL_X + 0.02, 0.5, -HOUSE_Z), (WALL_X + 0.02, 0.5, HOUSE_Z), 0.03, c["board"][1], sides=6, chamfer=0.0)
    for z, sign in ((HOUSE_Z, 1.0), (-HOUSE_Z, -1.0)):
        mouth(t, z, sign, step, c)
    roof(t, step, c, slot=slot)
    if step == "iron":
        for sx in (-1.0, 1.0):
            for z in (-HOUSE_Z, HOUSE_Z):
                t.box((sx * WALL_X, (y0 + EAVE_Y) / 2, z), (0.13, EAVE_Y - y0, 0.02), "iron", chamfer=0.004)


def barrel(t, at, r, high, step, colour="frame"):
    """A bellied barrel standing on at, two hoops."""
    x, y, z = at
    t.lathe((x, y, z), (x, y + high, z), [(0, r * 0.86), (0.5, r), (1, r * 0.86)], colour, sides=10, smooth=False)
    for f in (0.18, 0.82):
        rr = r * (0.86 + 0.14 * (1 - abs(f - 0.5) * 2)) + 0.006
        t.cyl((x, y + high * f - 0.012, z), (x, y + high * f + 0.012, z), rr, "iron_dark", sides=10, chamfer=0.0)


def yard_floor(t, c, gate=(0, 1)):
    """The side yard's packed earth floor and its rail fence (look only, it connects to nothing)."""
    x0, x1, z0, z1 = YARD
    t.box(((x0 + x1) / 2, 0.006, (z0 + z1) / 2), (x1 - x0, 0.012, z1 - z0), "sand_foot", chamfer=0.0)
    rail_fence(t, (x0 + 0.04, z1 - 0.04), (x0 + 0.04, z0 + 0.04), c)
    rail_fence(t, (x0 + 0.04, z1 - 0.04), (x1 - 0.02, z1 - 0.04), c)
    rail_fence(t, (x0 + 0.04, z0 + 0.04), (x1 - 0.02, z0 + 0.04), c, gate=gate)


# ---------------------------------------------------------------- the sawmill

def build_sawmill_line(name, step):
    c = step_colours(step)
    t = Shape(name + "_frame")
    tread = line_belt(t, name, step)
    rng = random.Random(7)
    cabin(t, step, c, "log", window=(CHUTE_TOP[2] - 0.13, CHUTE_TOP[2] + 0.13), slot=0.035)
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
    yard_floor(t, c)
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


# ---------------------------------------------------------------- the mason

def build_mason_line(name, step):
    c = step_colours(step)
    t = Shape(name + "_frame")
    tread = line_belt(t, name, step)
    rng = random.Random(11)
    cabin(t, step, c, "stone", slot=0.05, roofing=("stone_dark", "stone"))
    sx_, sy_, sz_ = STAMP
    # the stamp's guide: two posts on the beams and a crosshead the stem runs through, under the ridge
    for sx in (-1.0, 1.0):
        x = sx * (BEAM_IN + BEAM_OUT) / 2
        t.box((x, (BEAM_TOP + 1.26) / 2, sz_), (0.07, 1.26 - BEAM_TOP, 0.07), c["post"], chamfer=0.014)
    t.box((0.0, 1.24, sz_), (0.98, 0.07, 0.09), c["log"], chamfer=0.014)
    t.cyl((0.0, 1.2, sz_), (0.0, 1.3, sz_), 0.06, "gold", sides=10, chamfer=0.008)
    # the rocker's fork post on the east roof slope, braced to the east top rail
    rx, ry, rz = ROCKER
    for dz in (-0.06, 0.06):
        t.box((rx, (1.0 + ry) / 2, rz + dz), (0.06, ry - 1.0 + 0.05, 0.035), c["post"], chamfer=0.01)
    t.cyl((rx, ry, rz - 0.09), (rx, ry, rz + 0.09), 0.025, "gold", sides=8, chamfer=0.0)
    # the grinding wheel's iron stand on the east beam
    gx, gy, gz = GRIND
    t.cyl((gx + 0.06, BEAM_TOP, gz), (gx + 0.06, gy - 0.03, gz), 0.03, c["metal"], sides=8, chamfer=0.0)
    t.box((gx + 0.03, gy - 0.03, gz), (0.08, 0.03, 0.05), c["metal"], chamfer=0.004)
    mason_yard(t, step, c, rng)
    # the stamp: an iron-shod stone block on a stem with a stirrup at its top
    st = Shape(name + "_stamp")       # local: its face (the bottom) at the origin
    st.box((0.0, 0.12, 0.0), (0.34, 0.2, 0.34), "cut_stone_dark" if step != "stone" else "stone_dark", chamfer=0.025)
    st.box((0.0, 0.02, 0.0), (0.3, 0.04, 0.3), "iron", chamfer=0.008)
    for y in (0.07, 0.19):
        st.box((0.0, y, 0.0), (0.36, 0.03, 0.36), "iron_dark", chamfer=0.004)
    st.cyl((0.0, 0.22, 0.0), (0.0, ROCKER[1] - sy_, 0.0), 0.035, "iron", sides=8, chamfer=0.0)
    st.cyl((0.0, 0.5, 0.0), (0.0, 0.56, 0.0), 0.06, "gold", sides=10, chamfer=0.006)      # a collar
    st.box((0.0, ROCKER[1] - sy_ + 0.02, 0.0), (0.08, 0.05, 0.06), c["metal"], chamfer=0.006)
    # the rocking beam: from the stem's top to a counterweight over the east eave
    rk = Shape(name + "_rocker")      # local: its pin (along z) at the origin
    rk.box((-0.04, 0.0, 0.0), (0.98, 0.07, 0.07), c["log"], chamfer=0.014)
    rk.box((-0.46, -0.0, 0.0), (0.05, 0.1, 0.1), c["metal"], chamfer=0.006)
    rk.box((0.4, -0.06, 0.0), (0.16, 0.16, 0.16), "stone", chamfer=0.03)                  # the counterweight
    rk.box((0.4, -0.06, 0.0), (0.17, 0.03, 0.17), "iron_dark", chamfer=0.004)
    rk.cyl((0.0, 0.0, -0.05), (0.0, 0.0, 0.05), 0.04, "gold", sides=10, chamfer=0.006)
    # the grinding wheel
    gr = Shape(name + "_grind")       # local: its axle upright through the origin
    gr.cyl((0.0, -0.03, 0.0), (0.0, 0.03, 0.0), GRIND_R, "stone", sides=14, chamfer=0.012)
    gr.cyl((0.0, -0.032, 0.0), (0.0, -0.01, 0.0), GRIND_R + 0.006, "iron_dark", sides=14, chamfer=0.0)
    gr.cyl((0.0, -0.05, 0.0), (0.0, 0.05, 0.0), 0.025, "gold", sides=8, chamfer=0.0)
    for k in range(4):
        th = math.pi * k / 2
        gr.box((math.cos(th) * GRIND_R * 0.6, 0.032, math.sin(th) * GRIND_R * 0.6), (0.02, 0.006, 0.02), "stone_dark", chamfer=0.0)
    return [t, tread, st, rk, gr], [name + "_chips"]


def mason_yard(t, step, c, rng):
    """The stone yard (look only): rough boulders waiting, a pallet of dressed blocks, a work block with mallet and chisel,
    stone chips."""
    yard_floor(t, c)
    for x, z, r in ((-1.15, 0.65, 0.17), (-0.86, 0.72, 0.13), (-1.2, 0.3, 0.12), (-0.95, 0.42, 0.1), (-1.1, 0.05, 0.09)):
        t.lump((x, r * 0.7, z), r, (1.0, 0.75, 1.0), "stone", rng)
    t.box((-1.0, 0.035, -0.45), (0.5, 0.05, 0.4), c["board"][1], chamfer=0.006)                  # the pallet
    for x, z, lay in ((-1.12, -0.55, 0), (-0.88, -0.55, 0), (-1.12, -0.33, 0), (-0.88, -0.33, 0), (-1.0, -0.44, 1)):
        t.box((x, 0.06 + 0.1 + lay * 0.2, z), (0.22, 0.19, 0.2), "block", chamfer=0.02)
    t.box((-0.75, 0.13, 0.05), (0.2, 0.26, 0.2), "cut_stone", chamfer=0.02)                     # the work block
    t.cyl((-0.82, 0.27, 0.0), (-0.65, 0.31, 0.12), 0.014, "cut", sides=6, chamfer=0.0)
    t.box((-0.82, 0.29, 0.0), (0.07, 0.07, 0.1), c["log"], chamfer=0.012)
    t.cyl((-0.7, 0.27, -0.05), (-0.62, 0.33, -0.08), 0.01, "iron", sides=5, chamfer=0.0)
    for k in range(7):
        t.lump((-0.72 + rng.uniform(-0.12, 0.12), 0.015, 0.05 + rng.uniform(-0.15, 0.15)), 0.03, (1.0, 0.5, 1.0), "cut_stone", rng)


def mason_line_joints(name):
    return {name + "_stamp": STAMP, name + "_rocker": ROCKER, name + "_grind": GRIND,
            name + "_chips": (0.0, BELT_TOP + 0.42, WORK["mason"])}, {}


# ---------------------------------------------------------------- the forge

def build_forge_line(name, step):
    c = step_colours(step)
    t = Shape(name + "_frame")
    tread = line_belt(t, name, step)
    rng = random.Random(5)
    brick = "brick" if step in ("wood", "plank") else "stone"
    cabin(t, step, c, brick, roofing=("clay", "clay_dark"))
    b0, b1 = WALL_COLOURS[brick]
    z0, z1 = ARCH_Z
    zm = (z0 + z1) / 2
    # the fire arch over the belt: brick legs on the beams, round ribs at its ends, iron bars between them
    for sx in (-1.0, 1.0):
        t.box((sx * ARCH_R, (BEAM_TOP + ARCH_SPRING) / 2, zm), (0.09, ARCH_SPRING - BEAM_TOP, z1 - z0), b0, chamfer=0.012)
    arc = [(math.cos(math.pi * i / 10) * ARCH_R, ARCH_SPRING + math.sin(math.pi * i / 10) * ARCH_R) for i in range(11)]
    for z in (z0 + 0.04, z1 - 0.04):
        for i, (a, b) in enumerate(zip(arc, arc[1:])):
            t.beam((a[0], a[1], z), (b[0], b[1], z), 0.08, (b0, b1)[i % 2])
    for deg in (40.0, 70.0, 110.0, 140.0):
        x, y = math.cos(math.radians(deg)) * ARCH_R, ARCH_SPRING + math.sin(math.radians(deg)) * ARCH_R
        t.box((x, y, zm), (0.03, 0.03, z1 - z0 - 0.04), "iron_dark", chamfer=0.0)
    # the hood from the arch's crown to the chimney, and the chimney itself in the yard against the west wall
    cx, cy, cz = CHIMNEY
    t.beam((0.0, ARCH_SPRING + ARCH_R - 0.03, zm), (cx + 0.1, 0.84, cz), 0.13, b1)     # under the roof, out through the wall
    t.box((cx, cy / 2, cz), (0.26, cy, 0.26), b0, chamfer=0.02)
    for k in range(int(cy / 0.14)):
        t.box((cx - 0.131, 0.07 + k * 0.14, cz), (0.004, 0.012, 0.25), "mortar", chamfer=0.0)
    t.box((cx, cy + 0.03, cz), (0.32, 0.06, 0.32), b1, chamfer=0.012)
    # the helve's post and bearing on the east beam, the anvil plates beside the band under the head, the cam's trestle
    hx, hy, hz = HAMMER
    t.box((hx + 0.045, (BEAM_TOP + hy) / 2, hz), (0.08, hy - BEAM_TOP, 0.12), c["post"], chamfer=0.014)
    for dz in (-0.07, 0.07):
        t.box((hx, hy, hz + dz), (0.1, 0.1, 0.025), c["metal"], chamfer=0.006)
    for sx in (-1.0, 1.0):
        t.box((sx * (BEAM_IN + BEAM_OUT) / 2, BEAM_TOP + 0.02, hz), (0.11, 0.04, 0.22), "iron_dark", chamfer=0.006)
    kx, ky, kz = CAM
    for dz in (-0.1, 0.1):
        t.beam((kx - 0.08, 0.0, kz + dz), (kx, ky, kz + dz), 0.05, c["post"])
        t.beam((kx + 0.12, 0.0, kz + dz), (kx, ky, kz + dz), 0.05, c["post"])
    t.cyl((kx, ky, kz - 0.13), (kx, ky, kz + 0.13), 0.022, c["metal"], sides=6, chamfer=0.0)
    forge_yard(t, step, c, rng)
    # the fire: coals on the legs' inner faces and flames licking up, glowing
    fire = Shape(name + "_fire")       # local: the arch's middle at spring height
    for sx in (-1.0, 1.0):
        fire.box((sx * (ARCH_R - 0.055), -0.1, 0.0), (0.02, 0.32, z1 - z0 - 0.05), "flame", chamfer=0.0)
        for dz in (-0.12, 0.0, 0.12):
            fire.lathe((sx * (ARCH_R - 0.08), -0.22, dz), (sx * (ARCH_R - 0.1), 0.1 + 0.06 * (dz == 0.0), dz),
                       [(0, 0.045), (0.3, 0.05), (1, 0)], "flame_light", sides=6, smooth=False)
        for k in range(4):
            fire.lump((sx * (ARCH_R - 0.07), -0.24, -0.15 + k * 0.1), 0.035, (1.0, 0.7, 1.0), ("coal", "flame")[k % 2], rng)
    # the helve hammer: an oak beam from its pin to the head over the band, a short tail over the cam
    h = Shape(name + "_hammer")        # local: its pin (along z) at the origin; built up, the head at x -0.4
    tilt = math.radians(16.7)
    head = Vector((-0.4 * math.cos(tilt), 0.4 * math.sin(tilt), 0.0))
    tail = Vector((0.3 * math.cos(tilt), -0.3 * math.sin(tilt), 0.0))
    h.beam(tuple(head), tuple(tail), 0.07, c["log"])
    h.cyl((0.0, 0.0, -0.08), (0.0, 0.0, 0.08), 0.04, "gold", sides=10, chamfer=0.006)
    h.box(tuple(head + Vector((0.0, -0.02, 0.0))), (0.15, 0.18, 0.17), "iron_dark", chamfer=0.016)
    h.box(tuple(head + Vector((0.0, -0.1, 0.0))), (0.16, 0.03, 0.18), "silver", chamfer=0.004)
    for d in (-0.08, 0.08):
        h.box(tuple(head + Vector((d * 0.6 + 0.12, 0.03, 0.0))), (0.02, 0.1, 0.1), "iron", chamfer=0.003)
    h.box(tuple(tail), (0.08, 0.05, 0.1), "iron", chamfer=0.006)
    # the cam wheel: a hub with four lobes that catch the tail
    cam = Shape(name + "_cam")         # local: its axle along z through the origin
    ring(cam, (0.0, 0.0, 0.0), "z", [CAM_R] * 20, [CAM_R * 0.75] * 20, 0.05, c["board"][0])
    for k in range(4):
        th = math.pi * k / 2
        cam.beam((0.0, 0.0, 0.0), (math.cos(th) * CAM_R * 0.8, math.sin(th) * CAM_R * 0.8, 0.0), 0.03, c["log"])
        cam.box((math.cos(th + 0.3) * CAM_R * 1.05, math.sin(th + 0.3) * CAM_R * 1.05, 0.0), (0.06, 0.06, 0.07), "iron_dark", chamfer=0.01)
    cam.cyl((0.0, 0.0, -0.05), (0.0, 0.0, 0.05), 0.045, "gold", sides=10, chamfer=0.008)
    cam.cyl((0.0, CAM_R * 0.6, 0.05), (0.0, CAM_R * 0.6, 0.15), 0.015, "cut", sides=6, chamfer=0.0)     # a crank peg
    # the bellows' top board, hinged at its back
    bl = Shape(name + "_bellows")      # local: the hinge (along z) at the origin, the board reaching east
    bl.box((0.2, 0.0, 0.0), (0.4, 0.025, 0.26), c["board"][0], chamfer=0.006)
    bl.box((0.4, 0.04, 0.0), (0.03, 0.08, 0.04), c["log"], chamfer=0.006)                     # the handle
    bl.lathe((0.05, -0.06, 0.0), (0.36, -0.06, 0.0), [(0, 0.1), (0.6, 0.09), (1, 0.05)], "clay_dark", sides=6, smooth=False)
    return [t, tread, fire, h, cam, bl], [name + "_smoke", name + "_sparks"]


def forge_yard(t, step, c, rng):
    """The forge yard (look only): a coal bin, an ore heap, a quench barrel, an anvil on a stump with tongs, a rack of bars,
    the bellows' bottom board and nozzle to the chimney."""
    yard_floor(t, c)
    t.crate(-1.1, 0.0, 0.62, 0.38, 0.32, 0.16, c["board"][1])                                   # the coal bin
    for k in range(9):
        t.lump((-1.1 + rng.uniform(-0.13, 0.13), 0.16 + rng.uniform(0, 0.05), 0.62 + rng.uniform(-0.11, 0.11)), 0.05,
               (1.0, 0.8, 1.0), ("coal", "coal_light")[k % 2], rng)
    for k in range(7):                                                                            # the ore heap
        t.lump((-0.82 + rng.uniform(-0.1, 0.1), 0.06 + rng.uniform(0, 0.05), 0.68 + rng.uniform(-0.1, 0.1)), 0.07,
               (1.0, 0.8, 1.0), ("rust", "stone_dark")[k % 2], rng)
    barrel(t, (-1.2, 0.0, -0.6), 0.11, 0.26, step)                                                # the quench barrel
    t.cyl((-1.2, 0.235, -0.6), (-1.2, 0.24, -0.6), 0.095, "crystal", sides=10, chamfer=0.0)
    t.lathe((-0.85, 0.0, -0.55), (-0.85, 0.2, -0.55), [(0, 0.12), (1, 0.1)], "bark", sides=9, smooth=False)   # the stump
    t.box((-0.85, 0.24, -0.55), (0.1, 0.08, 0.2), "iron_dark", chamfer=0.01)                     # the anvil
    t.box((-0.85, 0.29, -0.53), (0.14, 0.03, 0.26), "iron", chamfer=0.008)
    t.lathe((-0.85, 0.29, -0.66), (-0.85, 0.29, -0.76), [(0, 0.025), (1, 0)], "iron", sides=4, smooth=False)
    t.cyl((-0.92, 0.32, -0.5), (-0.7, 0.36, -0.42), 0.008, "iron_dark", sides=4, chamfer=0.0)    # the tongs
    t.cyl((-0.92, 0.32, -0.52), (-0.7, 0.37, -0.46), 0.008, "iron_dark", sides=4, chamfer=0.0)
    for sz in (-1.0, 1.0):                                                                        # the rack of bars
        t.box((-1.28, 0.2, -0.1 + sz * 0.15), (0.04, 0.4, 0.04), c["post"], chamfer=0.008)
    t.box((-1.28, 0.38, -0.1), (0.05, 0.04, 0.36), c["post"], chamfer=0.008)
    for k in range(4):
        t.cyl((-1.25, 0.02, -0.2 + k * 0.06), (-1.3, 0.37, -0.2 + k * 0.06), 0.012, "iron", sides=4, chamfer=0.0)
    bx, by, bz = BELLOWS
    t.box((bx + 0.2, by - 0.13, bz), (0.42, 0.025, 0.26), c["board"][0], chamfer=0.006)          # the bottom board
    for sz in (-1.0, 1.0):
        t.box((bx + 0.2, (by - 0.14) / 2, bz + sz * 0.1), (0.36, by - 0.14, 0.04), c["post"], chamfer=0.006)
    t.cyl((bx + 0.42, by - 0.08, bz), (CHIMNEY[0] - 0.13, 0.2, CHIMNEY[2] - 0.05), 0.02, "copper", sides=6, chamfer=0.0)


def forge_line_joints(name):
    hx, hy, hz = HAMMER
    return {name + "_fire": (0.0, ARCH_SPRING, sum(ARCH_Z) / 2), name + "_hammer": HAMMER, name + "_cam": CAM,
            name + "_bellows": BELLOWS, name + "_smoke": (CHIMNEY[0], CHIMNEY[1] + 0.06, CHIMNEY[2]),
            name + "_sparks": (0.0, BELT_TOP + 0.3, hz)}, {}


# ---------------------------------------------------------------- the arrow maker

def build_combiner_line(name, step):
    c = step_colours(step)
    t = Shape(name + "_frame")
    tread = line_belt(t, name, step)
    rng = random.Random(3)
    cabin(t, step, c, "plank", window=(-0.35, -0.05), slot=0.04, roofing=("straw", "sand_gold"))
    px, py, pz = PRESS
    # the press frame: two posts on the beams, a nut beam under the ridge the screw turns in
    for sx in (-1.0, 1.0):
        x = sx * (BEAM_IN + BEAM_OUT) / 2
        t.box((x, (BEAM_TOP + 1.22) / 2, pz), (0.07, 1.22 - BEAM_TOP, 0.07), c["post"], chamfer=0.014)
        t.box((x, 0.6, pz), (0.09, 0.05, 0.09), c["metal"], chamfer=0.006)
    t.box((0.0, 1.2, pz), (0.98, 0.08, 0.1), c["log"], chamfer=0.014)
    t.cyl((0.0, 1.15, pz), (0.0, 1.26, pz), 0.06, "gold", sides=10, chamfer=0.008)
    # the feather wheel's bearings on two posts
    fx, fy, fz = FEATHER
    for sx in (-1.0, 1.0):
        x = sx * (BEAM_IN + BEAM_OUT) / 2
        t.box((x, (BEAM_TOP + fy + 0.04) / 2, fz), (0.06, fy + 0.04 - BEAM_TOP, 0.06), c["post"], chamfer=0.012)
        t.cyl((x - sx * 0.035, fy, fz), (x - sx * 0.065, fy, fz), 0.04, "gold", sides=10, chamfer=0.006)
    t.cyl((-0.42, fy, fz), (0.42, fy, fz), 0.016, c["metal"], sides=6, chamfer=0.0)
    # the sign over the entry: an arrow shaft along the north gable with fletching at its west end; the tip is a part
    sx_, sy_, sz_ = SIGN
    t.cyl((sx_ - 0.56, sy_, sz_), (sx_, sy_, sz_), 0.028, "cut", sides=8, chamfer=0.006)
    for a in (0.0, math.pi / 2):
        t.box((sx_ - 0.5, sy_ + 0.0, sz_), (0.12, 0.1 * math.cos(a) + 0.01, 0.1 * math.sin(a) + 0.01), "petal_white", chamfer=0.0)
    for dx in (-0.25, 0.05):
        t.cyl((sx_ + dx, sy_ + 0.02, sz_ - 0.02), (sx_ + dx, sy_ + 0.1, sz_ - 0.05), 0.008, "rope", sides=4, chamfer=0.0)
    combiner_yard(t, step, c, rng)
    # the press: a head on a screw, the handle on top as its child
    pr = Shape(name + "_press")       # local: the head's face at the origin
    pr.box((0.0, 0.05, 0.0), (0.24, 0.1, 0.22), "iron_dark" if step != "iron" else "iron", chamfer=0.016)
    pr.box((0.0, 0.0, 0.0), (0.12, 0.02, 0.12), "gold", chamfer=0.004)
    pr.lathe((0.0, 0.1, 0.0), (0.0, 0.72, 0.0), [(0, 0.03), (1, 0.03)], "iron", sides=8, smooth=False)
    for k in range(10):                # the screw's thread
        pr.cyl((0.0, 0.14 + k * 0.055, 0.0), (0.0, 0.16 + k * 0.055, 0.0), 0.04, "iron_dark", sides=8, chamfer=0.0)
    hd = Shape(name + "_handle")      # local: the screw's top at the origin
    hd.cyl((-0.26, 0.0, 0.0), (0.26, 0.0, 0.0), 0.018, c["log"], sides=6, chamfer=0.0)
    for sx in (-1.0, 1.0):
        hd.lump((sx * 0.27, 0.0, 0.0), 0.035, (1.0, 1.0, 1.0), "gold", rng)
    hd.cyl((0.0, -0.03, 0.0), (0.0, 0.03, 0.0), 0.045, "gold", sides=10, chamfer=0.006)
    # the feather wheel: six white vanes on spokes
    fe = Shape(name + "_feather")     # local: its axle along x through the origin
    fe.cyl((-0.08, 0.0, 0.0), (0.08, 0.0, 0.0), 0.04, "gold", sides=10, chamfer=0.006)
    for k in range(6):
        th = 2 * math.pi * k / 6
        d = (0.0, math.sin(th), math.cos(th))
        e = (0.0, math.cos(th), -math.sin(th))
        p = lambda r, w: (0.0, d[1] * r + e[1] * w, d[2] * r + e[2] * w)
        fe.beam(p(0.03, 0.0), p(FEATHER_R * 0.55, 0.0), 0.02, c["log"])
        verts = [(sx * 0.014, *p(r, w)[1:]) for sx in (-1.0, 1.0) for r, w in ((FEATHER_R * 0.35, 0.0), (FEATHER_R, -0.05), (FEATHER_R, 0.04))]
        fe.add(verts, [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], "petal_white")
    tips = []
    for kind, colour in TIPS.items():
        tip = Shape("%s_tip_%s" % (name, kind))    # local: its base at the origin, pointing +x
        tip.lathe((0.0, 0.0, 0.0), (0.17, 0.0, 0.0), [(0, 0.05), (0.08, 0.075), (1, 0)], colour, sides=8, smooth=False)
        tips.append(tip)
    return [t, tread, pr, hd, fe] + tips, []


def combiner_yard(t, step, c, rng):
    """The fletcher's yard (look only): a straw target on an easel with arrows in it, a barrel of arrows, bundles of shafts,
    a basket of feathers, a sawhorse."""
    yard_floor(t, c)
    # the target: a straw disc with rings on a leaning easel, facing south
    tz = 0.55
    for dx in (-0.2, 0.2):
        t.beam((-0.95 + dx, 0.0, tz + 0.1), (-0.95 + dx * 0.5, 0.62, tz), 0.04, c["post"])
    t.beam((-0.95, 0.0, tz + 0.3), (-0.95, 0.55, tz + 0.02), 0.035, c["post"])
    t.cyl((-0.95, 0.42, tz - 0.03), (-0.95, 0.42, tz - 0.09), 0.22, "straw", sides=14, chamfer=0.01)
    for r, colour in ((0.16, "pot_red"), (0.11, "straw"), (0.06, "pot_red")):
        t.cyl((-0.95, 0.42, tz - 0.09), (-0.95, 0.42, tz - 0.095), r, colour, sides=14, chamfer=0.0)
    for dx, dy in ((0.03, 0.02), (-0.08, 0.07), (0.1, -0.06)):
        t.cyl((-0.95 + dx, 0.42 + dy, tz - 0.09), (-0.95 + dx * 1.3, 0.42 + dy * 1.3 + 0.03, tz - 0.36), 0.008, "cut", sides=4, chamfer=0.0)
        t.box((-0.95 + dx * 1.3, 0.42 + dy * 1.3 + 0.03, tz - 0.33), (0.004, 0.04, 0.05), "petal_white", chamfer=0.0)
    # the barrel of arrows
    barrel(t, (-1.18, 0.0, -0.2), 0.11, 0.26, step)
    for k in range(7):
        a = 2 * math.pi * k / 7
        x, z = -1.18 + math.cos(a) * 0.05, -0.2 + math.sin(a) * 0.05
        t.cyl((x, 0.12, z), (x + math.cos(a) * 0.05, 0.5, z + math.sin(a) * 0.05), 0.008, "cut", sides=4, chamfer=0.0)
        t.box((x + math.cos(a) * 0.048, 0.46, z + math.sin(a) * 0.048), (0.006, 0.07, 0.03), "petal_white", chamfer=0.0, turn=a)
    # bundles of shafts lying by the gate, roped
    for b, (bx, bz) in enumerate(((-0.9, -0.62), (-1.15, -0.66))):
        for k in range(7):
            x = bx + (k % 4 - 1.5) * 0.028
            y = 0.03 + (k // 4) * 0.026
            t.cyl((x, y, bz - 0.22), (x, y, bz + 0.22), 0.013, "cut", sides=5, chamfer=0.0)
        for z in (bz - 0.12, bz + 0.12):
            t.box((bx, 0.04, z), (0.13, 0.07, 0.02), "rope", chamfer=0.006)
    # the feather basket
    t.lathe((-0.75, 0.0, 0.05), (-0.75, 0.14, 0.05), [(0, 0.09), (1, 0.12)], "straw", sides=10, smooth=False)
    for k in range(6):
        t.box((-0.75 + rng.uniform(-0.07, 0.07), 0.17, 0.05 + rng.uniform(-0.07, 0.07)), (0.012, 0.08, 0.04), "petal_white", chamfer=0.0,
              turn=rng.uniform(0, 3))
    # the sawhorse with a shaft on it
    for sz in (-1.0, 1.0):
        t.beam((-0.78, 0.0, -0.18 + sz * 0.1), (-0.78, 0.3, -0.18), 0.03, c["post"])
        t.beam((-0.62, 0.0, -0.18 + sz * 0.1), (-0.62, 0.3, -0.18), 0.03, c["post"])
    t.box((-0.7, 0.31, -0.18), (0.3, 0.04, 0.05), c["log"], chamfer=0.008)


def combiner_line_joints(name):
    piv = {name + "_press": PRESS, name + "_handle": (PRESS[0], PRESS[1] + 0.74, PRESS[2]), name + "_feather": FEATHER}
    for kind in TIPS:
        piv["%s_tip_%s" % (name, kind)] = SIGN
    return piv, {name + "_handle": name + "_press"}


BUILDERS = {"sawmill": (build_sawmill_line, sawmill_line_joints), "mason": (build_mason_line, mason_line_joints),
            "forge": (build_forge_line, forge_line_joints), "combiner": (build_combiner_line, combiner_line_joints)}


def line_step(kind, step):
    """(shapes, empties, pivots, children) of a refiner line at a step; the parts are named after the kind's file."""
    name = FILE[kind]
    build, joints = BUILDERS[kind]
    shapes, empties = build(name, step)
    piv, ch = joints(name)
    return shapes, empties, piv, ch
