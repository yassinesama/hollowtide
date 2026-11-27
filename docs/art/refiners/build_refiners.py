"""The four refiners with two lanes (27 Nov, card FTT-396 refiner-lane-models; his words: buildings and belts are one system,
"you clearly see a wood going through the belt, through the refiner and out without losing a step", "same for mason, arrow
maker etc"). The sawmill, the mason, the forge and the arrow maker, each 2 tiles wide and 1 deep, one lane per tile.

THE CONTRACT FOR WORLD (card FTT-372), the same for all four:
  - Game coordinates: x right, y up, z north. Origin: the middle of the 2 by 1 footprint, on the ground. x from -1 to 1,
    z from -0.5 to 0.5. No turn needed: the in side is the back (north, +z), the out side is the front (south, -z), as in
    content ("in" north, "out" south).
  - Lane 1 runs along x = -0.5, lane 2 along x = +0.5. Each lane is a straight belt through the building: its band at
    belt height (0.24), 0.8 wide, its side beams exactly where a straight belt's are (0.4 to 0.49 off the lane's middle,
    up to 0.285), so a straight belt on the tile behind and on the tile in front meets it with no step and no gap.
  - Item path, per lane, level all the way at y 0.24 (what rides sits on the band): enters at (lane x, 0.24, 0.5), is
    worked at the kind's work points (WORK below, z only, the same for both lanes), leaves at (lane x, 0.24, -0.5).
    Nothing is hidden: every point of the path is seen from the play camera.
  - Lane 2's tools are there in every step, idle until the iron step opens the second cutter (FTT-369): world leaves
    every part ending in _2 still below iron.
  - Files in unity/Assets/Hollowtide/Art/Feel/refiners: <file>.glb (wood), <file>_plank, <file>_stone, <file>_iron, with
    <file> = sawmill_lanes, mason_lanes, forge_lanes or combiner_lanes. Parts, named the same in all four steps:
      <file>_frame                 the case, never moves
      <file>_tread_1, _tread_2     the lane's band; scroll it like a belt's band (V runs the way items ride)
      <file>_wheel_1, _wheel_2     a brass wheel in the outer wall's round hole; spins about local x while its lane works
    and each kind's tools, one per lane (N = 1 or 2), with their joints in JOINTS below:
      sawmill   _arm_N    slides down local y by SAW_TRAVEL for a cut, then back up
                _blade_N  the arm's child, on its axle; spins about local x
      mason     _stamp_N  slides down local y by STAMP_TRAVEL onto the stone, then back up
      forge     _fire_N   the glowing coals in the lane's furnace arch (glow it, never moves)
                _hammer_N swings about local x: HAMMER_DOWN degrees brings the head down on the band, 0 is up
                _smoke    an empty at the chimney's top, where the smoke leaves (one for both lanes)
      combiner  _press_N  slides down local y by PRESS_TRAVEL (puts the head on the stick), then back up
                _feather_N spins about local x (fletches the arrow on its way out)
                _tip_<stone|iron|fire|stun>_N  the sign arrow's tip over lane N: show the one that lane makes
  Every step has the same parts at the same joints (the export refuses otherwise).

Loaded with exec after the wood-set builders (build_wood_set.py ... build_building_steps.py, as gather_headless.py loads
them): oak, Shape, gear, ring, holed_wall, case_colours, step_wall, TIPS come from them; the belt's own sizes and pieces
(band, beams, sleeper) come from docs/art/belts/build_belts.py, loaded in a namespace of its own.
"""
import math
import random

_belts = dict(globals())
exec(open("/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/belts/build_belts.py").read(), _belts)
BELT_TOP, DECK = _belts["TOP"], _belts["DECK"]
BEAM_IN, BEAM_OUT, BEAM_LOW, BEAM_TOP = _belts["BEAM_IN"], _belts["BEAM_OUT"], _belts["BEAM_LOW"], _belts["BEAM_TOP"]

LANES = (-0.5, 0.5)            # lane 1, lane 2: the lane's middle line along x
HZ = 0.5                       # half the depth: the mouths at z +HZ (in) and -HZ (out)
CHEEK_LOW, CHEEK_TOP = BEAM_TOP + 0.005, 0.62       # the low outer walls, standing on the outer beams
CHEEK_Z = 0.34                 # they cover z -CHEEK_Z..CHEEK_Z, the mouths stay open
CHEEK_X = BEAM_OUT + 0.5 - WALL / 2                 # the outer walls' middle (0.965), their outer face at the footprint's edge
HOLE_Y = (CHEEK_LOW + CHEEK_TOP) / 2 + 0.005
WHEEL_X = 0.86                 # the lane wheels' middle, just inside the outer walls
POST_Z = HZ - 0.06             # the four corner posts and the two middle ones stand at z +-POST_Z
GANTRY = 1.3                   # the top rails and the cross beam the tools hang from
STEPS_ALL = ("wood", "plank", "stone", "iron")

# where each kind works an item, along z (the same in both lanes); the item enters at +HZ and leaves at -HZ
WORK = {"sawmill": {"blade": 0.0}, "mason": {"stamp": 0.0}, "forge": {"fire": 0.22, "hammer": -0.2},
        "combiner": {"press": 0.12, "feather": -0.3}}
FILE = {k: k + "_lanes" for k in WORK}

# the sawmill
SAW_R = 0.3
SAW_UP = 1.02                  # the blade's axle with the arm up: its lowest tooth 0.72, clear of a log (top 0.66)
SAW_TRAVEL = SAW_UP - (BELT_TOP + SAW_R + 0.01)     # down for a cut, the lowest tooth just over the band: 0.47
CROSS = 0.38                   # the arm's crosshead, this far above the blade's axle
ROD_FOOT = SAW_UP - SAW_TRAVEL + CROSS - 0.05       # the guide rods' lower ends: the crosshead's lowest point
# the mason
STAMP_UP = 0.8                 # the stamp's face at rest, clear of a stone (top 0.66)
STAMP_TRAVEL = 0.36            # down onto the stone: the face at 0.44
# the forge
ARCH_Z = (0.04, 0.4)           # the furnace arch over each lane, from z to z
ARCH_R, ARCH_SPRING = 0.4, 0.5   # the arch's radius (to its ribs' middle) and where it springs from its legs: clear 0.81 over an item's edge
HAMMER_AXLE = (0.9, -0.44)     # (y, z) of the hammer's axle, along x, at the front
HAMMER_DOWN = 38.0
CHIMNEY = (0.0, 1.95, 0.22)
# the arrow maker
PRESS_UP = 1.38                # the plunger's top at rest; its face 0.6 lower (0.78), clear of what rides
PRESS_TRAVEL = 0.3
FEATHER_R = 0.15
FEATHER_Y = BELT_TOP + 0.24 + FEATHER_R      # the wheel's axle: its vanes brush the item's top
SIGN_Y = GANTRY + 0.3


def lane_path(lx):
    """A lane as a belt path: from the back (+z) to the front (-z), along -z."""
    return lambda u: ((lx, 0.0, HZ - 2 * HZ * u), (0.0, 0.0, -1.0))


def beams_colour(step):
    return {"wood": "frame", "plank": "table", "stone": "cut_stone_dark", "iron": "iron_dark"}[step]


def post(s, x, z, y0, y1, step, colour, r=0.05):
    if step == "wood":
        s.cyl((x, y0, z), (x, y1, z), r, colour, sides=8)
    else:
        s.box((x, (y0 + y1) / 2, z), (2 * r - 0.01, y1 - y0, 2 * r - 0.01), colour, chamfer=0.01)


def lane_case(name, step):
    """The case: two straight belt lanes with their beams and bands, sleepers across both, the low outer walls with a wheel
    hole each, a low spine between the lanes, six posts, the top rails and the cross beam over the work spot."""
    walls, posts, roof, trim = case_colours(step)
    t = Shape(name + "_frame")
    beam = beams_colour(step)
    bed = {"wood": "peg", "plank": "seam", "stone": "mortar", "iron": "coal"}[step]
    for lx in LANES:
        path = lane_path(lx)
        for sign in (-1.0, 1.0):
            a, b = sorted((sign * BEAM_IN, sign * BEAM_OUT))
            t.sweep(path, 1, a, b, BEAM_LOW, BEAM_TOP, beam, chamfer=0.022)
        t.sweep(path, 1, -BEAM_IN, BEAM_IN, BEAM_LOW + 0.03, BELT_TOP - 0.008, bed, chamfer=0.0)
    for z in (-0.3, 0.3):      # two long log sleepers under both lanes, their cut ends showing
        t.cyl((-1.0, 0.045, z), (1.0, 0.045, z), 0.052, "bark" if step != "iron" else "iron_dark", sides=7, chamfer=0.0,
              cap_colour="cut" if step != "iron" else "iron")
    holes = [(HOLE_Y, 0.0)]
    for sx in (-1.0, 1.0):
        holed_wall(t, sx * CHEEK_X, CHEEK_LOW, CHEEK_TOP, -CHEEK_Z, CHEEK_Z, holes, walls, "gold")
        t.box((sx * CHEEK_X, CHEEK_TOP + 0.015, 0.0), (WALL + 0.02, 0.03, 2 * CHEEK_Z), trim if step != "wood" else "bark", chamfer=0.0)
    # the spine between the lanes: a low wall on the two inner beams, its ends square to the mouths
    t.box((0.0, (CHEEK_LOW + CHEEK_TOP) / 2, 0.0), (0.16, CHEEK_TOP - CHEEK_LOW, 2 * CHEEK_Z), walls, chamfer=0.01)
    t.box((0.0, CHEEK_TOP + 0.015, 0.0), (0.18, 0.03, 2 * CHEEK_Z), trim if step != "wood" else "bark", chamfer=0.0)
    if step == "plank":
        for sx in (-1.0, 0.0, 1.0):
            x = sx * (CHEEK_X + WALL / 2 + 0.001) if sx else 0.081
            for y in (0.4, 0.52):
                t.box((x, y, 0.0), (0.006, 0.012, 2 * CHEEK_Z - 0.04), "seam", chamfer=0.0)
    elif step in ("stone", "iron"):
        for sx in (-1.0, 1.0):
            for y in (HOLE_Y - HOLE_CELL / 2,):
                t.box((sx * (CHEEK_X + WALL / 2 + 0.001), y, 0.0), (0.006, 0.014, 2 * CHEEK_Z - 0.04), "mortar", chamfer=0.0)
            for z in (-0.25, 0.25):
                t.box((sx * (CHEEK_X + WALL / 2 + 0.001), HOLE_Y, z), (0.006, HOLE_CELL, 0.014), "mortar", chamfer=0.0)
    # the posts: four at the outer corners on the outer beams, two on the spine, brass collars at their feet
    for x in (-CHEEK_X, 0.0, CHEEK_X):
        for z in (-POST_Z, POST_Z):
            post(t, x, z, BEAM_TOP, GANTRY, step, posts)
            t.cyl((x, BEAM_TOP + 0.005, z), (x, BEAM_TOP + 0.04, z), 0.065, "gold", sides=10, chamfer=0.006)
        t.box((x, GANTRY + 0.035, 0.0), (0.09, 0.07, 2 * POST_Z + 0.09), roof, chamfer=0.012)     # a top rail along z
    for z in (-POST_Z, POST_Z):
        t.box((0.0, GANTRY + 0.035, z), (2 * CHEEK_X + 0.09, 0.06, 0.07), roof, chamfer=0.01)    # over the mouths, high
    if step == "iron":         # straps on the posts' feet and rivets along the top rails
        for x in (-CHEEK_X, 0.0, CHEEK_X):
            for z in (-POST_Z, POST_Z):
                t.box((x, BEAM_TOP + 0.2, z), (0.11, 0.05, 0.11), "iron", chamfer=0.006)
            for k in range(5):
                zz = -0.36 + k * 0.18
                t.cyl((x, GANTRY + 0.07, zz), (x, GANTRY + 0.085, zz), 0.016, "iron", sides=6, chamfer=0.0)
    treads = []
    for n, lx in enumerate(LANES, 1):
        tr = _belts["deck_tread"](name + "_tread_%d" % n, lane_path(lx), 1)
        treads.append(tr)
    wheels = []
    for n, lx in enumerate(LANES, 1):
        w = Shape("%s_wheel_%d" % (name, n))       # local: axle along x through the origin
        gear(w, (0.0, 0.0, 0.0), "x", WHEEL_R * 0.8, 10, 0.03, ("gold", "copper")[n - 1])
        wheels.append(w)
    return t, treads, wheels


def case_joints(name):
    piv = {}
    for n, lx in enumerate(LANES, 1):
        piv["%s_wheel_%d" % (name, n)] = (math.copysign(WHEEL_X, lx), HOLE_Y, 0.0)
    return piv


def cross_beam(t, z, step, metal):
    """A beam across both lanes at the gantry's height, over a work point, carried by the side rails."""
    t.box((0.0, GANTRY - 0.03, z), (2 * CHEEK_X, 0.08, 0.1), metal, chamfer=0.012)


def metal_of(step):
    return "iron_dark" if step in ("stone", "iron") else "frame"


# ---------------------------------------------------------------- the sawmill

def build_sawmill_lanes(name, step):
    t, treads, wheels = lane_case(name, step)
    metal = metal_of(step)
    tools = []
    for n, lx in enumerate(LANES, 1):
        for sz in (-1.0, 1.0):     # the arm's two guide rods hang from the beams over the mouths, clear of the blade
            t.cyl((lx, GANTRY + 0.005, sz * POST_Z), (lx, ROD_FOOT, sz * POST_Z), 0.022, "iron", sides=8, chamfer=0.0)
            t.cyl((lx, ROD_FOOT + 0.03, sz * POST_Z), (lx, ROD_FOOT - 0.01, sz * POST_Z), 0.035, "gold", sides=10, chamfer=0.006)
        arm = Shape("%s_arm_%d" % (name, n))       # local: the blade's axle at the origin; slide along local y
        arm.box((0.0, CROSS, 0.0), (0.08, 0.06, 2 * POST_Z + 0.06), metal, chamfer=0.01)   # the crosshead from rod to rod
        for sz in (-1.0, 1.0):
            arm.cyl((0.0, CROSS - 0.05, sz * POST_Z), (0.0, CROSS + 0.05, sz * POST_Z), 0.04, "gold", sides=10, chamfer=0.006)
        for sx in (-1.0, 1.0):
            arm.box((sx * 0.045, CROSS / 2, 0.0), (0.02, CROSS, 0.07), "iron" if step != "iron" else "iron_dark", chamfer=0.004)
            arm.cyl((sx * 0.035, 0.0, 0.0), (sx * 0.065, 0.0, 0.0), 0.04, "gold", sides=10, chamfer=0.006)
        arm.cyl((-0.07, 0.0, 0.0), (0.07, 0.0, 0.0), 0.02, "iron_dark", sides=8, chamfer=0.0)
        blade = Shape("%s_blade_%d" % (name, n))   # local: in the y-z plane round its axle along x
        outline = []
        for k in range(16):
            outline += [SAW_R, SAW_R * 0.87, SAW_R * 0.87]
        m = len(outline)
        verts = [(sgn * 0.016, math.sin(2 * math.pi * k / m) * r, math.cos(2 * math.pi * k / m) * r)
                 for sgn in (-1.0, 1.0) for k, r in enumerate(outline)]
        blade.add(verts, [tuple(range(m)), tuple(range(m, 2 * m))] + [(k, (k + 1) % m, m + (k + 1) % m, m + k) for k in range(m)], "silver")
        ring(blade, (0.0, 0.0, 0.0), "x", [SAW_R * 0.55] * 24, [SAW_R * 0.5] * 24, 0.036, "iron")
        blade.cyl((-0.035, 0.0, 0.0), (0.035, 0.0, 0.0), 0.07, "gold", sides=12, chamfer=0.01)
        tools += [arm, blade]
    # the sign on top: a round blade badge on the middle top rail
    t.cyl((0.0, GANTRY + 0.07, 0.0), (0.0, GANTRY + 0.28, 0.0), 0.025, metal, sides=8, chamfer=0.0)
    ring(t, (0.0, GANTRY + 0.42, 0.0), "z", [0.15, 0.13] * 9, [0.05] * 18, 0.03, "silver")
    return [t] + treads + tools + wheels


def sawmill_lanes_joints(name):
    piv = case_joints(name)
    ch = {}
    z = WORK["sawmill"]["blade"]
    for n, lx in enumerate(LANES, 1):
        piv["%s_arm_%d" % (name, n)] = (lx, SAW_UP, z)
        piv["%s_blade_%d" % (name, n)] = (lx, SAW_UP, z)
        ch["%s_blade_%d" % (name, n)] = "%s_arm_%d" % (name, n)
    return piv, ch


# ---------------------------------------------------------------- the mason

def build_mason_lanes(name, step):
    t, treads, wheels = lane_case(name, step)
    metal = metal_of(step)
    z = WORK["mason"]["stamp"]
    cross_beam(t, z, step, metal)
    tools = []
    for n, lx in enumerate(LANES, 1):
        t.box((lx, GANTRY - 0.1, z), (0.2, 0.06, 0.2), "gold", chamfer=0.008)            # the guide the stamp's rod runs in
        st = Shape("%s_stamp_%d" % (name, n))      # local: its face (the bottom) at the origin; slide along local y
        st.cyl((0.0, 0.2, 0.0), (0.0, 0.75, 0.0), 0.035, "iron", sides=8, chamfer=0.0)
        st.box((0.0, 0.1, 0.0), (0.36, 0.2, 0.4), "cut_stone" if step != "stone" else "stone_dark", chamfer=0.02)
        st.box((0.0, 0.17, 0.0), (0.38, 0.04, 0.42), "iron_dark" if step != "iron" else "iron", chamfer=0.006)
        st.box((0.0, 0.025, 0.0), (0.3, 0.05, 0.34), "iron", chamfer=0.008)                  # the iron face that squares the stone
        st.box((0.0, 0.22, 0.0), (0.16, 0.05, 0.16), "gold", chamfer=0.006)
        tools.append(st)
    # the sign on top: a squared block on the middle top rail
    t.cyl((0.0, GANTRY + 0.07, 0.0), (0.0, GANTRY + 0.25, 0.0), 0.025, metal, sides=8, chamfer=0.0)
    t.box((0.0, GANTRY + 0.36, 0.0), (0.22, 0.2, 0.22), "block", chamfer=0.02)
    return [t] + treads + tools + wheels


def mason_lanes_joints(name):
    piv = case_joints(name)
    for n, lx in enumerate(LANES, 1):
        piv["%s_stamp_%d" % (name, n)] = (lx, STAMP_UP, WORK["mason"]["stamp"])
    return piv, {}


# ---------------------------------------------------------------- the forge

def build_forge_lanes(name, step):
    t, treads, wheels = lane_case(name, step)
    metal = metal_of(step)
    brick = {"wood": "clay", "plank": "clay", "stone": "cut_stone", "iron": "cut_stone_dark"}[step]
    brick_dark = {"wood": "clay_dark", "plank": "clay_dark", "stone": "cut_stone_dark", "iron": "iron_dark"}[step]
    z0, z1 = ARCH_Z
    zm = (z0 + z1) / 2
    fires = []
    for n, lx in enumerate(LANES, 1):
        # the furnace arch over the lane: two brick legs on the beams and a round rib at its front and its back, with iron
        # bars between the ribs; the top stays open, so the ore in the fire is seen from above
        for sx in (-1.0, 1.0):
            t.box((lx + sx * ARCH_R, (BEAM_TOP + ARCH_SPRING) / 2, zm), (0.08, ARCH_SPRING - BEAM_TOP, z1 - z0), brick, chamfer=0.01)
        arc = [(lx + math.cos(math.pi * i / 10) * ARCH_R, ARCH_SPRING + math.sin(math.pi * i / 10) * ARCH_R) for i in range(11)]
        for z in (z0 + 0.04, z1 - 0.04):
            for i, (a, b) in enumerate(zip(arc, arc[1:])):
                t.beam((a[0], a[1], z), (b[0], b[1], z), 0.08, brick if i % 2 else brick_dark)
        for deg in (45.0, 90.0, 135.0):
            x, y = lx + math.cos(math.radians(deg)) * ARCH_R, ARCH_SPRING + math.sin(math.radians(deg)) * ARCH_R
            t.box((x, y, zm), (0.03, 0.03, z1 - z0 - 0.04), "iron_dark" if step != "iron" else "iron", chamfer=0.0)
        fire = Shape("%s_fire_%d" % (name, n))     # local: the arch's middle at spring height; glows on the legs' inner faces
        for sx in (-1.0, 1.0):
            fire.box((sx * (ARCH_R - 0.05), -0.08, 0.0), (0.02, 0.3, z1 - z0 - 0.04), "flame", chamfer=0.0)
            for dz in (-0.1, 0.0, 0.1):
                fire.lathe((sx * (ARCH_R - 0.08), -0.2, dz), (sx * (ARCH_R - 0.08), 0.12 + 0.05 * (dz == 0.0), dz),
                           [(0, 0.045), (0.3, 0.05), (1, 0)], "flame_light", sides=6, smooth=False)
        fires.append(fire)
    # the chimney on the spine between the two arches, the smoke leaves at its top; a flue from each arch's crown
    cx, cy, cz = CHIMNEY
    t.cyl((cx, CHEEK_TOP, cz), (cx, cy, cz), 0.11, brick, sides=10, chamfer=0.0)
    t.cyl((cx, cy - 0.02, cz), (cx, cy + 0.06, cz), 0.15, brick_dark, sides=10, chamfer=0.01)
    for lx in LANES:
        t.beam((lx * 0.75, ARCH_SPRING + ARCH_R - 0.02, cz), (cx, ARCH_SPRING + ARCH_R + 0.2, cz), 0.1, brick_dark)
    # the hammers' axle bearings on the front posts, and the anvil plate the item passes over
    hy, hz = HAMMER_AXLE
    t.box((0.0, hy, hz), (2 * CHEEK_X, 0.06, 0.06), metal, chamfer=0.008)
    hammers = []
    for n, lx in enumerate(LANES, 1):
        h = Shape("%s_hammer_%d" % (name, n))      # local: its axle along x at the origin; the head reaches back (+z)
        h.cyl((-0.09, 0.0, 0.0), (0.09, 0.0, 0.0), 0.035, "gold", sides=10, chamfer=0.006)
        h.beam((0.0, 0.0, 0.0), (0.0, 0.0, 0.3), 0.045, metal)
        h.box((0.0, -0.06, 0.32), (0.16, 0.16, 0.12), "iron_dark" if step != "iron" else "iron", chamfer=0.015)
        h.box((0.0, -0.13, 0.32), (0.17, 0.03, 0.13), "silver", chamfer=0.004)
        hammers.append(h)
    return [t] + treads + fires + hammers + wheels, [name + "_smoke"]


def forge_lanes_joints(name):
    piv = case_joints(name)
    hy, hz = HAMMER_AXLE
    for n, lx in enumerate(LANES, 1):
        piv["%s_fire_%d" % (name, n)] = (lx, ARCH_SPRING, sum(ARCH_Z) / 2)
        piv["%s_hammer_%d" % (name, n)] = (lx, hy, hz)
    piv[name + "_smoke"] = (CHIMNEY[0], CHIMNEY[1] + 0.06, CHIMNEY[2])
    return piv, {}


# ---------------------------------------------------------------- the arrow maker

def build_combiner_lanes(name, step):
    t, treads, wheels = lane_case(name, step)
    metal = metal_of(step)
    zp, zf = WORK["combiner"]["press"], WORK["combiner"]["feather"]
    cross_beam(t, zp, step, metal)
    cross_beam(t, zf, step, metal)
    tools = []
    for n, lx in enumerate(LANES, 1):
        t.cyl((lx, GANTRY - 0.1, zp), (lx, GANTRY + 0.02, zp), 0.055, "gold", sides=10, chamfer=0.006)     # the plunger's guide
        for sx in (-1.0, 1.0):     # the feather wheel's hanger
            t.box((lx + sx * 0.07, (GANTRY - 0.07 + FEATHER_Y) / 2, zf), (0.02, GANTRY - 0.07 - FEATHER_Y, 0.06), "iron", chamfer=0.004)
        pr = Shape("%s_press_%d" % (name, n))      # local: the plunger's top at the origin; slide along local y
        pr.cyl((0.0, 0.0, 0.0), (0.0, -0.53, 0.0), 0.028, "iron", sides=8, chamfer=0.0)
        pr.box((0.0, -0.56, 0.0), (0.22, 0.08, 0.2), "iron_dark" if step != "iron" else "iron", chamfer=0.015)
        pr.box((0.0, -0.5, 0.0), (0.12, 0.04, 0.12), "gold", chamfer=0.006)
        fe = Shape("%s_feather_%d" % (name, n))    # local: round its axle along x; spin about local x
        fe.cyl((-0.08, 0.0, 0.0), (0.08, 0.0, 0.0), 0.035, "gold", sides=10, chamfer=0.006)
        for k in range(6):
            th = 2 * math.pi * k / 6
            d = (0.0, math.sin(th), math.cos(th))
            e = (0.0, math.cos(th), -math.sin(th))
            p = lambda r, w: (0.0, d[1] * r + e[1] * w, d[2] * r + e[2] * w)
            fe.beam(p(0.03, 0.0), p(FEATHER_R * 0.55, 0.0), 0.018, "frame")
            verts = [(sx * 0.012, *p(r, w)[1:]) for sx in (-1.0, 1.0) for r, w in ((FEATHER_R * 0.35, 0.0), (FEATHER_R, -0.045), (FEATHER_R, 0.035))]
            fe.add(verts, [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], "petal_white")
        tools += [pr, fe]
        # the lane's sign arrow on a mast from the cross beam, pointing out (-z), feathers at its tail
        t.cyl((lx, GANTRY + 0.01, zp), (lx, SIGN_Y, zp), 0.022, metal, sides=8, chamfer=0.0)
        t.cyl((lx, SIGN_Y, 0.36), (lx, SIGN_Y, -0.2), 0.035, "cut", sides=8, chamfer=0.01)
        t.box((lx, SIGN_Y, 0.28), (0.22, 0.012, 0.16), "plank", chamfer=0.0)
        t.box((lx, SIGN_Y, 0.28), (0.012, 0.22, 0.16), "plank", chamfer=0.0)
        for kind, colour in TIPS.items():
            tip = Shape("%s_tip_%s_%d" % (name, kind, n))     # local: its base at the origin, pointing -z
            tip.lathe((0.0, 0.0, 0.0), (0.0, 0.0, -0.15), [(0, 0.04), (0.05, 0.065), (1, 0)], colour, sides=8, smooth=False)
            tools.append(tip)
    return [t] + treads + tools + wheels


def combiner_lanes_joints(name):
    piv = case_joints(name)
    zp, zf = WORK["combiner"]["press"], WORK["combiner"]["feather"]
    for n, lx in enumerate(LANES, 1):
        piv["%s_press_%d" % (name, n)] = (lx, PRESS_UP, zp)
        piv["%s_feather_%d" % (name, n)] = (lx, FEATHER_Y, zf)
        for kind in TIPS:
            piv["%s_tip_%s_%d" % (name, kind, n)] = (lx, SIGN_Y, -0.19)
    return piv, {}


BUILDERS = {"sawmill": (build_sawmill_lanes, sawmill_lanes_joints), "mason": (build_mason_lanes, mason_lanes_joints),
            "forge": (build_forge_lanes, forge_lanes_joints), "combiner": (build_combiner_lanes, combiner_lanes_joints)}


def refiner_step(kind, step):
    """(shapes, empties, pivots, children) of a refiner at a step; the parts are named after the step's file."""
    name = FILE[kind]          # the same part names in every step's file, as every building has
    build, joints = BUILDERS[kind]
    made = build(name, step)
    shapes, empties = made if isinstance(made, tuple) else (made, [])
    piv, ch = joints(name)
    return shapes, empties, piv, ch
