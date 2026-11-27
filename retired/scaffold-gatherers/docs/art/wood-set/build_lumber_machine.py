"""The lumber camp machine (lumber_camp, card lumber-machine-model FTT-337, his pick on FTT-282: "the lumber camp fishes trees").
Gather machines family (like the inside of a fancy watch): a low plinth whose side walls have a brass rimmed round hole showing
a wheel, a balance wheel on a brass bridge. On top, a crane that turns on a brass turntable: a tall curved rod like a fishing
rod. It casts its rope to a tree anywhere around the camp, hooks it with a grapple, reels it in through the air and stands it
on the chopping block; the axe beside the block swings flat and bites a log off the bottom at every chop; each log slides
down the chute to the belt. Tree finished: it casts again. Our own design (docs/design/gather-machines/lumber-machine.svg).

2 by 2 tiles: x and z from -1 to 1, everything inside at rest (turned towards a tree, the rod's tip reaches out past it).
The turntable is on the left, the block on the right, so from the game camera (south) the rod's curve is seen side on.
The chute runs from the block to the -z edge, at belt height.
Parts, each on its real joint:
  lumber_camp_frame      the plinth, the deck, the chopping block, the chute, the axe's post, the balance wheel's bridge,
                         a pile of logs and a lantern;
  lumber_camp_turn       the turntable, the mast and the curved rod; turns about local y (towards the tree it casts at).
                         At rest the rod points to +x and its tip (LUMBER_TIP) is right over the chopping block;
  lumber_camp_reel       the turn's child: the rope drum behind the mast, spins about local z;
  lumber_camp_rope       the turn's child at the rod's tip, hanging straight down ROPE_LONG: scale it along its local y to
                         pay the rope out, turn it about local z to cast it at a tree;
  lumber_camp_hook       the turn's child: the three pronged grapple, its origin at the rope's end (the tip, ROPE_LONG lower);
  lumber_camp_axe        the axe on its upright post beside the block; at rest its blade is bitten into the trunk's foot
                         (the block's middle, just above its top); it swings flat about local y, back by AXE_BACK degrees;
  lumber_camp_wheel      the brass wheel behind both side holes on one axle, spins about local x;
  lumber_camp_balance    the balance wheel on its bridge, swings about local y.
A caught tree is the game's own tree model, shrunk to CAUGHT_TALL, standing on the block (its foot at BLOCK_TOP), its top
in the grapple; each chop takes a log off its foot.

Loaded with exec by build_building_steps.py after build_gather_machines.py (case_colours, holed_wall, gear, ring, WALL,
WHEEL_Y, WHEEL_R, HOLE_CELL, PLINTH, BALANCE_R). Export and pictures: gather_headless.py -- lumber_camp.
"""
import math

CAMP_HALF = 1.0
CAMP_FACE = CAMP_HALF - 0.02
DECK_Y = PLINTH + 0.04
CAMP_TURN = (-0.45, DECK_Y, 0.0)        # the turntable's middle, on the deck at the left
TURN_R = 0.4
BLOCK = (0.5, 0.0)                      # the chopping block's middle (x, z), at the right: on the middle of the right tile, so
                                        # the chute ends square on a belt there
BLOCK_R, BLOCK_TOP = 0.2, DECK_Y + 0.16
ROPE_LONG = 0.3                         # the rope from the rod's tip down to the grapple, at rest
CAUGHT_TALL = 1.4                       # a caught tree standing on the block
LUMBER_TIP = (BLOCK[0], BLOCK_TOP + CAUGHT_TALL + ROPE_LONG + 0.08, BLOCK[1])     # the rod's tip at rest, over the block
REEL_AT = (CAMP_TURN[0] - 0.3, DECK_Y + 0.34, 0.0)    # the rope drum, behind the mast (its axle along z)
AXE_AT = (0.88, DECK_Y + 0.25, BLOCK[1])  # the axe's upright hinge, right of the block
AXE_BACK = 75.0                         # how far the axe swings back from the trunk (degrees, about local y)
LOG_WHEEL_Z = 0.4                      # the wheel's axle (along x) at WHEEL_Y, seen through one hole in each side wall
LUMBER_BALANCE = (-0.35, PLINTH + 0.13, -0.72)
LOG_LONG = 0.22                         # one chop, one log this long


def rod_curve(t):
    """The rod's middle line in the turn's own frame (origin at CAMP_TURN): from its butt low at the back, up past the mast
    and bending over to the tip, a quadratic curve."""
    p0, p1 = (-0.24, 0.22, 0.0), (-0.12, 2.35, 0.0)
    p2 = (LUMBER_TIP[0] - CAMP_TURN[0], LUMBER_TIP[1] - CAMP_TURN[1], 0.0)
    return tuple((1 - t) ** 2 * p0[i] + 2 * t * (1 - t) * p1[i] + t * t * p2[i] for i in range(3))


def lumber_case(name, step):
    """The plinth with its two holed side walls, the deck, the block, the chute, the axe's post, the balance's bridge."""
    walls, posts, roof, trim = case_colours(step)
    t = oak.Shape(name + "_frame")
    for sx in (-1.0, 1.0):
        holed_wall(t, sx * (CAMP_FACE - WALL / 2), 0.0, PLINTH, -CAMP_HALF + 0.06, CAMP_HALF - 0.06, [(WHEEL_Y, LOG_WHEEL_Z)], walls, "gold")
    for sz in (-1.0, 1.0):
        t.box((0.0, PLINTH / 2, sz * (CAMP_HALF - 0.04)), (2 * CAMP_FACE, PLINTH, 0.08), walls, chamfer=0.0)
    deck = {"wood": "frame", "plank": "plank", "stone": "cut_stone", "iron": "cut_stone"}[step]
    n = 8
    for k in range(n):            # the deck: boards (or slabs) across x
        z = -CAMP_HALF + (k + 0.5) * 2 * CAMP_HALF / n
        t.box((0.0, PLINTH + 0.02, z), (2 * CAMP_FACE + 0.02, 0.04, 2 * CAMP_HALF / n - 0.014), deck if k % 2 else posts, chamfer=0.0)
    t.box((0.0, PLINTH - 0.01, 0.0), (2 * CAMP_FACE - 0.04, 0.04, 2 * CAMP_HALF - 0.04), "seam", chamfer=0.0)
    if step in ("stone", "iron"):
        for sx in (-1.0, 1.0):
            for y in (WHEEL_Y - HOLE_CELL / 2, WHEEL_Y + HOLE_CELL / 2):
                t.box((sx * (CAMP_FACE + 0.001), y, 0.0), (0.006, 0.014, 2 * CAMP_HALF - 0.14), "mortar", chamfer=0.0)
    if step == "iron":            # iron corner straps and rivets along the deck's edge
        for sx in (-1.0, 1.0):
            for sz in (-1.0, 1.0):
                t.box((sx * (CAMP_HALF - 0.035), PLINTH / 2, sz * (CAMP_HALF - 0.035)), (0.07, PLINTH + 0.02, 0.07), "iron_dark", chamfer=0.006)
            for k in range(9):
                z = -0.8 + k * 0.2
                t.cyl((sx * CAMP_FACE, PLINTH - 0.04, z), (sx * (CAMP_FACE + 0.012), PLINTH - 0.04, z), 0.016, "iron", sides=6, chamfer=0.0)
    # the turntable's fixed base: a dark ring the brass turntable sits in
    t.cyl((CAMP_TURN[0], DECK_Y - 0.01, CAMP_TURN[2]), (CAMP_TURN[0], DECK_Y + 0.02, CAMP_TURN[2]), TURN_R + 0.05, "iron_dark", sides=24, chamfer=0.0)
    # the chopping block: a fat round of tree trunk, bark round its side and the pale cut on top, two iron hoops
    bx, bz = BLOCK
    t.cyl((bx, DECK_Y, bz), (bx, BLOCK_TOP - 0.012, bz), BLOCK_R, "bark", sides=12, chamfer=0.0)
    t.cyl((bx, BLOCK_TOP - 0.013, bz), (bx, BLOCK_TOP, bz), BLOCK_R - 0.02, "cut", sides=12, chamfer=0.0)
    for y in (DECK_Y + 0.04, BLOCK_TOP - 0.04):
        t.cyl((bx, y - 0.012, bz), (bx, y + 0.012, bz), BLOCK_R + 0.008, "iron_dark" if step != "iron" else "gold", sides=12, chamfer=0.0)
    # the chute: the logs drop off the block's front and slide down to the belt at the -z edge, rails each side
    c0, c1 = (DECK_Y + 0.02, bz - BLOCK_R + 0.02), (oak.TOP + 0.02, -CAMP_HALF + 0.025)
    t.ramp(c0[1], c0[0], c1[1], c1[0], 0.34, 0.03, "slat" if step != "iron" else "iron_dark", x=bx)
    for sx in (-1.0, 1.0):
        t.beam((bx + sx * 0.18, c0[0] + 0.05, c0[1]), (bx + sx * 0.18, c1[0] + 0.05, c1[1]), 0.03, trim if step != "wood" else "bark")
    # the axe's upright post and its brass collars; the axe turns on it
    ax, ay, az = AXE_AT
    post = "bark" if step == "wood" else ("table" if step == "plank" else "iron_dark")
    t.cyl((ax, DECK_Y, az), (ax, ay + 0.2, az), 0.045, post, sides=8, chamfer=0.008)
    for y in (ay - 0.05, ay + 0.05):
        t.cyl((ax, y - 0.015, az), (ax, y + 0.015, az), 0.06, "gold", sides=10, chamfer=0.0)
    t.lathe((ax, ay + 0.2, az), (ax, ay + 0.26, az), [(0, 0.05), (1, 0.0)], "gold", sides=8)
    # the balance wheel's bridge and hairspring (gather_case's)
    lx, ly, lz = LUMBER_BALANCE
    for dx in (-0.16, 0.16):
        t.box((lx + dx, (PLINTH + ly - 0.04) / 2, lz), (0.04, ly - 0.04 - PLINTH, 0.04), "gold", chamfer=0.004)
    t.box((lx, ly - 0.048, lz), (0.36, 0.024, 0.1), "gold", chamfer=0.006)
    spiral = [(lx + math.cos(a) * (0.02 + 0.012 * a), ly - 0.03, lz + math.sin(a) * (0.02 + 0.012 * a)) for a in [k * 0.5 for k in range(16)]]
    for p0, p1 in zip(spiral, spiral[1:]):
        t.beam(p0, p1, 0.008, "silver")
    # a pile of cut logs on the deck's right, waiting (the camp's look: wood)
    for k, (z, y) in enumerate(((0.62, 0.0), (0.78, 0.0), (0.7, 0.13))):    # along x, at the back right
        x0, x1 = 0.25, 0.65
        t.cyl((x0, DECK_Y + 0.065 + y, z), (x1, DECK_Y + 0.065 + y, z), 0.065, "bark", sides=8, chamfer=0.01)
        for x in (x0 - 0.002, x1 + 0.002):
            t.cyl((x, DECK_Y + 0.065 + y, z), (x + (0.004 if x > 0.4 else -0.004), DECK_Y + 0.065 + y, z), 0.05, "cut", sides=8, chamfer=0.0)
    lantern(t, (-0.84, DECK_Y + 0.42, 0.82), size=1.2)
    return t


def lumber_turn(name, step):
    """The turntable, the mast and the curved rod with its line guides; local origin on the turntable's middle."""
    r = oak.Shape(name + "_turn")
    deck = {"wood": "frame", "plank": "plank", "stone": "cut_stone_dark", "iron": "iron_dark"}[step]
    r.cyl((0.0, 0.0, 0.0), (0.0, 0.06, 0.0), TURN_R - 0.02, deck, sides=24, chamfer=0.01)
    ring(r, (0.0, 0.04, 0.0), "y", [TURN_R + (0.025 if k % 2 else 0.0) for k in range(48)], [TURN_R - 0.05] * 48, 0.04, "gold")
    pole = "bark" if step == "wood" else ("table" if step == "plank" else "iron_dark")
    # the mast: two legs each side, braced, holding the rod where it passes
    hold = rod_curve(0.27)
    for sz in (-1.0, 1.0):        # the legs straddle the rod's plane (x, y), so the rod's curve shows from the south
        for dx in (-0.2, 0.2):
            r.beam((hold[0] + dx, 0.06, sz * 0.22), (hold[0], hold[1], sz * 0.09), 0.055, pole)
        r.beam((hold[0] - 0.12, 0.5, sz * 0.17), (hold[0] + 0.12, 0.5, sz * 0.17), 0.035, pole)
        r.cyl((hold[0], hold[1], sz * 0.05), (hold[0], hold[1], sz * 0.13), 0.05, "gold", sides=10, chamfer=0.008)
    r.cyl((hold[0], hold[1], -0.14), (hold[0], hold[1], 0.14), 0.018, "iron_dark", sides=8, chamfer=0.0)
    # the rod: a tapered pole along the curve, brass ferrules with line guides
    n = 14
    pts = [rod_curve(k / n) for k in range(n + 1)]
    for k, (p0, p1) in enumerate(zip(pts, pts[1:])):
        f0, f1 = k / n, (k + 1) / n
        r.lathe(p0, p1, [(0, 0.05 - 0.032 * f0), (1, 0.05 - 0.032 * f1)], pole, sides=8)
    for f in (0.45, 0.65, 0.85):
        p, q = rod_curve(f - 0.015), rod_curve(f + 0.015)
        r.lathe(p, q, [(0, 0.04 - 0.02 * f), (0.5, 0.046 - 0.02 * f), (1, 0.04 - 0.02 * f)], "gold", sides=8)
        m = rod_curve(f)
        r.cyl(m, (m[0], m[1] + 0.06, m[2]), 0.014, "silver", sides=6, chamfer=0.0)
    tip = pts[-1]
    r.lathe(tip, (tip[0], tip[1] - 0.06, tip[2]), [(0, 0.03), (1, 0.012)], "gold", sides=8)     # the tip's brass pulley housing
    r.cyl((tip[0], tip[1] - 0.03, -0.03), (tip[0], tip[1] - 0.03, 0.03), 0.03, "silver", sides=10, chamfer=0.0)
    # the rope's way from the drum up the rod to the tip, over each guide
    way = [(REEL_AT[0] - CAMP_TURN[0], REEL_AT[1] - CAMP_TURN[1] + 0.1, 0.0)] + [tuple(rod_curve(f)[i] + (0.0, 0.065, 0.0)[i] for i in range(3)) for f in (0.45, 0.65, 0.85)] + [(tip[0], tip[1], 0.0)]
    for p0, p1 in zip(way, way[1:]):
        r.beam(p0, p1, 0.008, "rope")
    # the drum's brackets
    rx, ry, rz = REEL_AT[0] - CAMP_TURN[0], REEL_AT[1] - CAMP_TURN[1], REEL_AT[2] - CAMP_TURN[2]
    for sz in (-1.0, 1.0):
        r.beam((rx + 0.08, 0.06, sz * 0.16), (rx, ry, sz * 0.16), 0.035, pole)
        r.beam((rx - 0.06, 0.06, sz * 0.16), (rx, ry, sz * 0.16), 0.035, pole)
    return r


def lumber_reel(name):
    """The rope drum: rope wound on a drum between two brass wheels; local origin on its axle (along z)."""
    w = oak.Shape(name + "_reel")
    for sz in (-1.0, 1.0):
        gear(w, (0.0, 0.0, sz * 0.12), "z", 0.1, 10, 0.025, "gold", spokes=4)
    w.cyl((0.0, 0.0, -0.1), (0.0, 0.0, 0.1), 0.075, "rope", sides=12, chamfer=0.0)
    w.cyl((0.0, 0.0, -0.19), (0.0, 0.0, 0.19), 0.016, "iron_dark", sides=8, chamfer=0.0)
    w.beam((0.0, 0.0, -0.17), (0.0, 0.09, -0.17), 0.022, "gold")        # a crank on its south end
    w.cyl((0.0, 0.09, -0.17), (0.0, 0.09, -0.22), 0.016, "cut", sides=6, chamfer=0.0)
    return w


def lumber_rope(name):
    """The rope hanging from the rod's tip, ROPE_LONG straight down; local origin at the tip."""
    p = oak.Shape(name + "_rope")
    p.cyl((0.0, 0.0, 0.0), (0.0, -ROPE_LONG, 0.0), 0.011, "rope", sides=5, chamfer=0.0)
    return p


def lumber_hook(name):
    """The grapple: a ring, a shank, three iron prongs curling up; local origin at the ring (the rope's end)."""
    h = oak.Shape(name + "_hook")
    ring(h, (0.0, -0.012, 0.0), "z", [0.025] * 12, [0.013] * 12, 0.012, "iron")
    h.cyl((0.0, -0.03, 0.0), (0.0, -0.12, 0.0), 0.016, "iron_dark", sides=6, chamfer=0.0)
    for k in range(3):
        th = 2 * math.pi * k / 3 + 0.5
        c, s = math.cos(th), math.sin(th)
        prong = [(0.0, -0.12), (0.05, -0.135), (0.09, -0.11), (0.1, -0.06)]
        for (r0, y0), (r1, y1) in zip(prong, prong[1:]):
            h.beam((c * r0, y0, s * r0), (c * r1, y1, s * r1), 0.018, "iron")
        h.lathe((c * 0.1, -0.065, s * 0.1), (c * 0.1, -0.03, s * 0.1), [(0, 0.012), (1, 0.0)], "silver", sides=5)
    return h


def lumber_axe(name, step):
    """The axe lying flat, its blade bitten into the trunk's foot over the block; local origin on its post (upright)."""
    a = oak.Shape(name + "_axe")
    ax, ay, az = AXE_AT
    reach = ax - BLOCK[0] - 0.13            # the blade's edge stops at the trunk's foot
    a.cyl((0.0, -0.035, 0.0), (0.0, 0.035, 0.0), 0.05, "gold", sides=10, chamfer=0.006)
    a.beam((0.0, 0.0, 0.0), (-reach + 0.09, 0.0, 0.0), 0.034, "cut" if step != "iron" else "iron_dark")
    head = [(-reach + 0.1, 0.06), (-reach + 0.1, -0.06), (-reach, -0.1), (-reach, 0.1)]       # (x, z): narrow at the haft, wide at the edge
    verts = [(x, y, z) for y in (-0.016, 0.016) for x, z in head]
    a.add(verts, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "iron")
    a.box((-reach + 0.005, 0.0, 0.0), (0.012, 0.036, 0.2), "silver", chamfer=0.0)       # the bright edge
    a.lathe((-reach + 0.1, 0.0, 0.0), (-reach + 0.14, 0.0, 0.0), [(0, 0.03), (1, 0.03)], "iron_dark", sides=6)
    a.beam((0.0, 0.0, 0.0), (0.12, 0.0, 0.0), 0.05, "gold" if step == "iron" else "copper")      # the counterweight behind the post
    return a


def lumber_wheel(name):
    """The wheel: a brass wheel behind each side hole on one axle; local origin on the axle (along x)."""
    w = oak.Shape(name + "_wheel")
    for sx in (-1.0, 1.0):
        gear(w, (sx * (CAMP_FACE - WALL - 0.04), 0.0, 0.0), "x", WHEEL_R, 12, 0.03, "gold", spokes=5)
    w.cyl((-(CAMP_FACE - WALL - 0.01), 0.0, 0.0), (CAMP_FACE - WALL - 0.01, 0.0, 0.0), 0.018, "iron_dark", sides=8, chamfer=0.0)
    return w


def lumber_balance(name):
    """The balance wheel lying flat, as on the gather machines; local origin on its staff."""
    bal = oak.Shape(name + "_balance")
    ring(bal, (0.0, 0.0, 0.0), "y", [BALANCE_R] * 28, [BALANCE_R - 0.025] * 28, 0.025, "gold")
    for k in range(2):
        th = math.pi * k / 2
        bal.beam((-math.cos(th) * (BALANCE_R - 0.02), 0.0, -math.sin(th) * (BALANCE_R - 0.02)),
                 (math.cos(th) * (BALANCE_R - 0.02), 0.0, math.sin(th) * (BALANCE_R - 0.02)), 0.014, "gold")
    for k in range(8):
        th = 2 * math.pi * k / 8
        bal.cyl((math.cos(th) * BALANCE_R, 0.0, math.sin(th) * BALANCE_R), (math.cos(th) * (BALANCE_R + 0.025), 0.0, math.sin(th) * (BALANCE_R + 0.025)), 0.012, "silver", sides=6, chamfer=0.0)
    bal.cyl((0.0, -0.04, 0.0), (0.0, 0.03, 0.0), 0.012, "iron_dark", sides=6, chamfer=0.0)
    return bal


def build_lumber_machine(name, step):
    """[frame, turn, reel, rope, hook, axe, wheel, balance] at a step."""
    return [lumber_case(name, step), lumber_turn(name, step), lumber_reel(name), lumber_rope(name), lumber_hook(name),
            lumber_axe(name, step), lumber_wheel(name), lumber_balance(name)]


def lumber_joints(name):
    tip = LUMBER_TIP
    return ({name + "_turn": CAMP_TURN, name + "_reel": REEL_AT, name + "_rope": tip, name + "_hook": (tip[0], tip[1] - ROPE_LONG, tip[2]),
             name + "_axe": AXE_AT, name + "_wheel": (0.0, WHEEL_Y, LOG_WHEEL_Z), name + "_balance": LUMBER_BALANCE},
            {name + "_reel": name + "_turn", name + "_rope": name + "_turn", name + "_hook": name + "_turn"})
