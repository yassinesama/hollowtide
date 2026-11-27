"""The fishing machine (fishery, card fishing-model, his words: "a fishing spot with automated fishing"), the pond it fishes and
the fish. Gather machines family (like the inside of a fancy watch): a low plinth whose side walls have a brass rimmed round
hole showing the reel wheel, a balance wheel on a brass bridge, and the rod, the tall readable part, from the lumber machine
sketch (docs/design/gather-machines/png/lumber-machine.png: a rod that fishes its trees). Our own design.

2 by 2 tiles: x and z from -1 to 1. The pond is on the +z side: the rod leans out over it, its tip past the footprint (the only
part allowed out). The fish come down a chute to the -z edge, at belt height. One dip of the rod, one fish.
Parts, each on its real joint:
  fishery_frame          the plinth, the deck, the A frame holding the rod's axle, the chute, the balance wheel's bridge;
  fishery_rod            swings about local x on its axle (FISH_ROD): built up (ROD_UP above level), a dip is ROD_DIP down;
  fishery_line           the line, its float and hook, the rod's child at its tip; world keeps it hanging straight down;
  fishery_reel           the brass reel wheel inside the plinth, seen through both side holes, spins about local x;
  fishery_balance        the balance wheel on its bridge, swings about local y.
Props: item_fish (the fish riding the belt and hanging on the hook; one chunky shape, its own colours), pond (pond_frame, the bank
and reeds; pond_water, the water, its own part so it may ripple), 3 m across, centred on its joint.

Loaded with exec by build_building_steps.py after build_gather_machines.py (case_colours, holed_wall, gear, ring, WALL, WHEEL_Y,
HOLE_R, PLINTH, BALANCE_R and the balance wheel from gather_case's way). Export and pictures: gather_headless.py -- fishery.
"""
import math
import random

FISH_HALF = 1.0                     # half the footprint, both ways
FISH_FACE = FISH_HALF - 0.02
REEL_Z = -0.3                       # the reel's axle (along x) at WHEEL_Y, seen through one hole in each side wall
FISH_ROD = (0.0, 1.35, 0.45)        # the rod's axle (along x) on top of the A frame
ROD_UP, ROD_DIP = 28.0, 50.0        # the rod's rest angle above level, and how far a dip turns it down (degrees)
ROD_LONG, ROD_BACK = 2.0, 0.42      # the rod's length out from the axle over the pond, and behind it to the counterweight
ROD_TIP = (0.0, FISH_ROD[1] + ROD_LONG * math.sin(math.radians(ROD_UP)), FISH_ROD[2] + ROD_LONG * math.cos(math.radians(ROD_UP)))
LINE_LONG = 0.6                     # the line's length from the tip to the hook
FISH_BALANCE = (0.55, PLINTH + 0.13, -0.55)
POND_R = 1.5                        # the pond's outer edge (the bank), 3 m across; the water's edge is 0.25 m in


def fishery_case(name, step):
    """The plinth with its two holed side walls, the deck, the reel inside, the balance wheel's bridge."""
    walls, posts, roof, trim = case_colours(step)
    t = oak.Shape(name + "_frame")
    for sx in (-1.0, 1.0):
        holed_wall(t, sx * (FISH_FACE - WALL / 2), 0.0, PLINTH, -FISH_HALF + 0.06, FISH_HALF - 0.06, [(WHEEL_Y, REEL_Z)], walls, "gold")
    for sz in (-1.0, 1.0):
        t.box((0.0, PLINTH / 2, sz * (FISH_HALF - 0.04)), (2 * FISH_FACE, PLINTH, 0.08), walls, chamfer=0.0)
    deck = {"wood": "frame", "plank": "plank", "stone": "cut_stone", "iron": "cut_stone"}[step]
    n = 8
    for k in range(n):            # the deck: boards (or slabs) across x
        z = -FISH_HALF + (k + 0.5) * 2 * FISH_HALF / n
        t.box((0.0, PLINTH + 0.02, z), (2 * FISH_FACE + 0.02, 0.04, 2 * FISH_HALF / n - 0.014), deck if k % 2 else posts, chamfer=0.0)
    t.box((0.0, PLINTH - 0.01, 0.0), (2 * FISH_FACE - 0.04, 0.04, 2 * FISH_HALF - 0.04), "seam", chamfer=0.0)
    if step in ("stone", "iron"):
        for sx in (-1.0, 1.0):
            for y in (WHEEL_Y - HOLE_CELL / 2, WHEEL_Y + HOLE_CELL / 2):
                t.box((sx * (FISH_FACE + 0.001), y, 0.0), (0.006, 0.014, 2 * FISH_HALF - 0.14), "mortar", chamfer=0.0)
    if step == "iron":            # iron corner straps and rivets along the deck's edge
        for sx in (-1.0, 1.0):
            for sz in (-1.0, 1.0):
                t.box((sx * (FISH_HALF - 0.035), PLINTH / 2, sz * (FISH_HALF - 0.035)), (0.07, PLINTH + 0.02, 0.07), "iron_dark", chamfer=0.006)
            for k in range(9):
                z = -0.8 + k * 0.2
                t.cyl((sx * FISH_FACE, PLINTH - 0.04, z), (sx * (FISH_FACE + 0.012), PLINTH - 0.04, z), 0.016, "iron", sides=6, chamfer=0.0)
    # the A frame: two legs each side of the rod, braced, brass hubs on the axle
    rx, ry, rz = FISH_ROD
    leg = "bark" if step == "wood" else ("table" if step == "plank" else "iron_dark")
    for sx in (-1.0, 1.0):
        for dz in (-0.32, 0.32):
            t.beam((sx * 0.3, PLINTH + 0.04, rz + dz), (sx * 0.17, ry, rz), 0.07, leg)
        t.beam((sx * 0.27, PLINTH + 0.4, rz - 0.22), (sx * 0.27, PLINTH + 0.4, rz + 0.22), 0.045, leg)
        t.cyl((sx * 0.13, ry, rz), (sx * 0.23, ry, rz), 0.07, "gold", sides=12, chamfer=0.01)
    t.cyl((-0.25, ry, rz), (0.25, ry, rz), 0.022, "iron_dark", sides=8, chamfer=0.0)
    # the line's way down from the axle to the reel: a guide eye on the deck, the line through it
    t.cyl((0.0, PLINTH + 0.04, REEL_Z), (0.0, PLINTH + 0.1, REEL_Z), 0.03, "gold", sides=10, chamfer=0.0)
    t.beam((0.0, PLINTH + 0.1, REEL_Z), (0.0, ry - 0.06, rz), 0.008, "holy_light")
    # the chute the fish slide down to the belt at the -z edge, rails each side
    c0, c1 = (PLINTH + 0.06, -0.55), (oak.TOP + 0.02, -FISH_HALF + 0.025)
    t.ramp(c0[1], c0[0], c1[1], c1[0], 0.34, 0.03, "slat" if step != "iron" else "iron_dark")
    for sx in (-1.0, 1.0):
        t.beam((sx * 0.18, c0[0] + 0.05, c0[1]), (sx * 0.18, c1[0] + 0.05, c1[1]), 0.03, trim if step != "wood" else "bark")
    t.crate(0.0, PLINTH + 0.04, -0.4, 0.42, 0.3, 0.14, "frame" if step == "wood" else posts)
    # the balance wheel's bridge and hairspring (gather_case's)
    bx, by, bz = FISH_BALANCE
    for dx in (-0.16, 0.16):
        t.box((bx + dx, (PLINTH + by - 0.04) / 2, bz), (0.04, by - 0.04 - PLINTH, 0.04), "gold", chamfer=0.004)
    t.box((bx, by - 0.048, bz), (0.36, 0.024, 0.1), "gold", chamfer=0.006)
    spiral = [(bx + math.cos(a) * (0.02 + 0.012 * a), by - 0.03, bz + math.sin(a) * (0.02 + 0.012 * a)) for a in [k * 0.5 for k in range(16)]]
    for p0, p1 in zip(spiral, spiral[1:]):
        t.beam(p0, p1, 0.008, "silver")
    return t


def fishery_rod(name, step):
    """The rod, built up at ROD_UP; local origin on its axle. A tapered pole out over the pond with brass ferrules and line
    guides, a counterweight behind the axle, a toothed brass quadrant on its hub (it turns with the rod)."""
    r = oak.Shape(name + "_rod")
    a = math.radians(ROD_UP)
    d = (0.0, math.sin(a), math.cos(a))
    at = lambda s: tuple(d[i] * s for i in range(3))
    pole = "bark" if step == "wood" else ("table" if step == "plank" else "iron_dark")
    r.lathe(at(-ROD_BACK), at(ROD_LONG), [(0, 0.045), (0.2, 0.042), (0.6, 0.03), (1, 0.016)], pole, sides=8)
    for s in (0.5, 1.0, 1.5):
        r.lathe(at(s - 0.03), at(s + 0.03), [(0, 0.036), (0.5, 0.04), (1, 0.034)], "gold", sides=8)
        r.cyl(tuple(at(s)[i] + (0.0, 0.035, 0.0)[i] for i in range(3)), tuple(at(s)[i] + (0.0, 0.06, 0.0)[i] for i in range(3)), 0.016, "silver", sides=6, chamfer=0.0)
    r.lathe(at(ROD_LONG - 0.02), at(ROD_LONG + 0.04), [(0, 0.024), (1, 0.0)], "gold", sides=8)
    r.lump(at(-ROD_BACK - 0.05), 0.1, (1.0, 1.0, 1.0), "gold" if step == "iron" else "copper", random.Random(3))
    r.cyl((-0.11, 0.0, 0.0), (0.11, 0.0, 0.0), 0.06, "gold", sides=12, chamfer=0.01)
    ring(r, (0.0, 0.0, 0.0), "x", [0.2 + (0.03 if k % 4 < 2 else 0.0) for k in range(32)], [0.16] * 32, 0.03, "gold")
    for k in range(4):
        th = math.pi * k / 4
        r.beam((0.0, -math.sin(th) * 0.16, -math.cos(th) * 0.16), (0.0, math.sin(th) * 0.16, math.cos(th) * 0.16), 0.02, "gold")
    return r


def fishery_line(name):
    """The line hanging from the rod's tip, a red and white float, the hook with its bait; local origin at the tip."""
    p = oak.Shape(name + "_line")
    p.beam((0.0, 0.0, 0.0), (0.0, -LINE_LONG, 0.0), 0.01, "holy_light")
    p.lathe((0.0, -0.22, 0.0), (0.0, -0.3, 0.0), [(0, 0.0), (0.3, 0.045), (1, 0.045)], "pot_red", sides=10)
    p.lathe((0.0, -0.3, 0.0), (0.0, -0.36, 0.0), [(0, 0.045), (0.6, 0.04), (1, 0.0)], "holy_light", sides=10)
    hook = [(0.0, -LINE_LONG), (0.0, -LINE_LONG - 0.06)] + [(0.035 - 0.035 * math.cos(t), -LINE_LONG - 0.06 - 0.035 * math.sin(t)) for t in (0.8, 1.6, 2.4, 3.14)] + [(0.07, -LINE_LONG - 0.03)]
    for (x0, y0), (x1, y1) in zip(hook, hook[1:]):
        p.beam((0.0, y0, x0), (0.0, y1, x1), 0.014, "iron")
    return p


def fishery_reel(name):
    """The reel: a brass wheel behind each side hole on one axle, a drum of line between them; local origin on the axle."""
    w = oak.Shape(name + "_reel")
    for sx in (-1.0, 1.0):
        gear(w, (sx * (FISH_FACE - WALL - 0.04), 0.0, 0.0), "x", WHEEL_R, 12, 0.03, "gold", spokes=5)
    w.cyl((-(FISH_FACE - WALL - 0.01), 0.0, 0.0), (FISH_FACE - WALL - 0.01, 0.0, 0.0), 0.018, "iron_dark", sides=8, chamfer=0.0)
    w.cyl((-0.25, 0.0, 0.0), (0.25, 0.0, 0.0), 0.08, "holy_light", sides=12, chamfer=0.0, cap_colour="gold")
    return w


def fishery_balance(name):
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


def build_fishery(name, step):
    """[frame, rod, line, reel, balance] at a step."""
    return [fishery_case(name, step), fishery_rod(name, step), fishery_line(name), fishery_reel(name), fishery_balance(name)]


def fishery_joints(name):
    return ({name + "_rod": FISH_ROD, name + "_line": ROD_TIP, name + "_reel": (0.0, WHEEL_Y, REEL_Z),
             name + "_balance": FISH_BALANCE}, {name + "_line": name + "_rod"})


def fish_shape(s, at=(0.0, 0.0, 0.0)):
    """A chunky fish lying along z, nose to +z, on its belly; its lowest point at at's height."""
    x, y, z = at
    y += 0.07
    s.lathe((x, y, z - 0.17), (x, y, z + 0.17), [(0, 0.02), (0.2, 0.06), (0.55, 0.075), (0.85, 0.055), (1, 0.0)], "pot_teal", sides=10)
    s.lathe((x, y - 0.03, z - 0.12), (x, y - 0.03, z + 0.13), [(0, 0.015), (0.5, 0.05), (1, 0.0)], "silver", sides=8)
    tail = [(y, z - 0.16), (y + 0.09, z - 0.27), (y + 0.02, z - 0.23), (y - 0.06, z - 0.27)]
    verts = [(x + dx, py, pz) for dx in (-0.012, 0.012) for py, pz in tail]
    s.add(verts, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "flame")
    fin = [(y + 0.06, z - 0.04), (y + 0.12, z - 0.08), (y + 0.07, z + 0.06)]
    verts = [(x + dx, py, pz) for dx in (-0.01, 0.01) for py, pz in fin]
    s.add(verts, [(2, 1, 0), (3, 4, 5), (1, 4, 3, 0), (2, 5, 4, 1), (0, 3, 5, 2)], "flame")
    for sx in (-1.0, 1.0):
        s.cyl((x + sx * 0.05, y + 0.02, z + 0.1), (x + sx * 0.062, y + 0.02, z + 0.1), 0.018, "holy_light", sides=8, chamfer=0.0)
        s.cyl((x + sx * 0.062, y + 0.02, z + 0.104), (x + sx * 0.066, y + 0.02, z + 0.104), 0.009, "coal", sides=6, chamfer=0.0)


def fish_props():
    """[item_fish]: the fish as it rides the belt, its origin under its belly."""
    f = oak.Shape("item_fish")
    fish_shape(f)
    return [f]


def pond_props():
    """[pond_frame, pond_water]: a round pond 3 m across lying on the ground (the map is flat under it): a low muddy bank rising
    to a lip round the water, stones on it, three clumps of reeds and lily pads. Its origin in the middle at ground level."""
    rng = random.Random(21)
    bank = oak.Shape("pond_frame")
    n = 40
    water_r = POND_R - 0.25
    outer = [POND_R - 0.06 + 0.06 * math.sin(3 * k * 2 * math.pi / n) for k in range(n)]
    inner = [water_r - 0.05 + 0.05 * math.sin(5 * k * 2 * math.pi / n + 1) for k in range(n)]
    verts, faces = [], []
    for k in range(n):            # the bank: a ring sloping from the ground down to the water
        th = 2 * math.pi * k / n
        c, s = math.cos(th), math.sin(th)
        verts += [(c * outer[k], 0.005, s * outer[k]), (c * inner[k], 0.07, s * inner[k])]
    for k in range(n):
        k1 = (k + 1) % n
        faces.append((2 * k, 2 * k + 1, 2 * k1 + 1, 2 * k1))
    bank.add(verts, faces, "sand_foot")
    for k in range(9):            # stones on the bank
        th = 2 * math.pi * (k + rng.random() * 0.5) / 9
        rr = POND_R - 0.15
        bank.lump((math.cos(th) * rr, 0.05, math.sin(th) * rr), 0.08 + 0.04 * rng.random(), (1.0, 0.55, 1.0), "stone" if k % 2 else "stone_dark", rng)
    for th0 in (0.6, 2.6, 4.4):   # reeds: a clump of stalks with brown heads
        for j in range(5):
            th = th0 + (j - 2) * 0.07
            rr = water_r - 0.05 + 0.04 * (j % 2)
            x, z = math.cos(th) * rr, math.sin(th) * rr
            h = 0.5 + 0.2 * rng.random()
            lean = (rng.random() - 0.5) * 0.12
            bank.beam((x, 0.04, z), (x + lean, h, z + lean), 0.022, "reed")
            if j % 2 == 0:
                bank.lathe((x + lean * 0.9, h - 0.14, z + lean * 0.9), (x + lean, h - 0.02, z + lean), [(0, 0.025), (0.5, 0.035), (1, 0.02)], "bark", sides=6)
    water = oak.Shape("pond_water")
    wv = [(math.cos(2 * math.pi * k / n) * (inner[k] + 0.03), 0.05, math.sin(2 * math.pi * k / n) * (inner[k] + 0.03)) for k in range(n)]
    water.add(wv, [tuple(range(n - 1, -1, -1))], "lapis")
    deep = [(math.cos(2 * math.pi * k / n) * water_r * 0.6, 0.053, math.sin(2 * math.pi * k / n) * water_r * 0.6) for k in range(n)]
    water.add(deep, [tuple(range(n - 1, -1, -1))], "pot_teal")
    for k, (x, z, r) in enumerate(((-0.5, 0.35, 0.16), (0.55, -0.45, 0.12), (-0.2, -0.6, 0.1))):    # lily pads with a notch
        m = 12
        pad = [(x, 0.058, z)] + [(x + math.cos(2 * math.pi * j / m + 0.3) * r, 0.058, z + math.sin(2 * math.pi * j / m + 0.3) * r) for j in range(m)]
        water.add(pad, [(0, j + 2, j + 1) for j in range(m - 1)], "leaf")
    water.lump((-0.42, 0.068, 0.4), 0.04, (1.0, 0.6, 1.0), "petal_white", rng)
    for r0 in (0.3, 0.75):        # two pale rings on the water round the middle, so it reads as water from far
        ring(water, (0.25, 0.056, 0.2), "y", [r0 + 0.035] * 32, [r0] * 32, 0.005, "crystal_light")
    return [bank, water]
