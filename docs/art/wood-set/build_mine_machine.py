"""The mine machine (mine, card mine-machine-model FTT-338, his pick on FTT-282: "the nodding pick"). Gather machines family
(like the inside of a fancy watch): a low plinth whose side walls have a brass rimmed round hole showing a wheel, a balance
wheel on a brass bridge. On top, the deposit (a mound of rock in a stone basin) and a long beam on an A frame, like a seesaw:
a counterweight on its short end, a big pick on its long end over the rock. The wheels slowly wind the beam up (how high the
pick is shows the progress), then it lets go: one hit, one rock jumps into the hopper and slides down the chute to the belt.
Same machine on stone, coal, iron, copper and silver: the mound is its own part so the game can tint it. Our own design
(docs/design/gather-machines/mine-machine.svg).

2 by 2 tiles: x and z from -1 to 1, everything inside. The beam lies along x so the game camera (south) sees it nod. The
hopper and the chute are on the right tile's middle (game x 0.5): the chute ends square on a belt there at the -z edge.
Parts, each on its real joint:
  mine_frame      the plinth, the deck, the A frame, the stone basin, the hopper and chute, the balance wheel's bridge, a lantern;
  mine_rock       the deposit: a mound of rock in the basin (the game tints it by what the mine digs);
  mine_hammer     the beam with the counterweight and the pick, on its axle (MINE_PIVOT, along z); at rest the pick is down,
                  biting the rock; turning it about local z by +HAMMER_LIFT degrees lifts the pick (the game's "_hammer" job
                  in OakMotion.cs does that: up slowly, down fast);
  mine_wheel      the brass wheel behind both side holes on one axle, spins about local x;
  mine_balance    the balance wheel on its bridge, swings about local y.

Loaded with exec by build_building_steps.py after build_gather_machines.py and build_lumber_machine.py (case_colours,
holed_wall, gear, ring, WALL, WHEEL_Y, HOLE_CELL, PLINTH; CAMP_HALF, CAMP_FACE, DECK_Y, lumber_wheel and lumber_balance). Export and pictures: gather_headless.py -- mine.
"""
import math
import random

MINE_PIVOT = (-0.12, 1.42, 0.12)       # the beam's axle on top of the A frame
MOUND = (0.5, 0.15)                     # the deposit's middle (x, z), on the right tile
MOUND_R, MOUND_TOP = 0.34, DECK_Y + 0.22
BEAM_FRONT, BEAM_BACK = 0.74, 0.66      # the beam's arms out from the axle: to the pick (+x) and to the counterweight (-x)
BEAM_REST = -12.0                       # the beam's tilt at rest, the pick down on the rock (degrees about z; + lifts the pick)
HAMMER_LIFT = 35.0                      # how far the game lifts it before each hit (OakMotion's _hammer reach)
HOPPER = (0.5, -0.5)                    # the hopper the rock jumps into, then the chute to the -z edge
MINE_WHEEL_Z = 0.45
MINE_BALANCE = (-0.5, PLINTH + 0.13, -0.66)


def mine_case(name, step):
    """The plinth with its holed side walls, the deck, the A frame, the basin, the hopper and chute, the balance's bridge."""
    walls, posts, roof, trim = case_colours(step)
    t = oak.Shape(name + "_frame")
    for sx in (-1.0, 1.0):
        holed_wall(t, sx * (CAMP_FACE - WALL / 2), 0.0, PLINTH, -CAMP_HALF + 0.06, CAMP_HALF - 0.06, [(WHEEL_Y, MINE_WHEEL_Z)], walls, "gold")
    for sz in (-1.0, 1.0):
        t.box((0.0, PLINTH / 2, sz * (CAMP_HALF - 0.04)), (2 * CAMP_FACE, PLINTH, 0.08), walls, chamfer=0.0)
    deck = {"wood": "frame", "plank": "plank", "stone": "cut_stone", "iron": "cut_stone"}[step]
    n = 8
    for k in range(n):
        z = -CAMP_HALF + (k + 0.5) * 2 * CAMP_HALF / n
        t.box((0.0, PLINTH + 0.02, z), (2 * CAMP_FACE + 0.02, 0.04, 2 * CAMP_HALF / n - 0.014), deck if k % 2 else posts, chamfer=0.0)
    t.box((0.0, PLINTH - 0.01, 0.0), (2 * CAMP_FACE - 0.04, 0.04, 2 * CAMP_HALF - 0.04), "seam", chamfer=0.0)
    if step in ("stone", "iron"):
        for sx in (-1.0, 1.0):
            for y in (WHEEL_Y - HOLE_CELL / 2, WHEEL_Y + HOLE_CELL / 2):
                t.box((sx * (CAMP_FACE + 0.001), y, 0.0), (0.006, 0.014, 2 * CAMP_HALF - 0.14), "mortar", chamfer=0.0)
    if step == "iron":
        for sx in (-1.0, 1.0):
            for sz in (-1.0, 1.0):
                t.box((sx * (CAMP_HALF - 0.035), PLINTH / 2, sz * (CAMP_HALF - 0.035)), (0.07, PLINTH + 0.02, 0.07), "iron_dark", chamfer=0.006)
            for k in range(9):
                z = -0.8 + k * 0.2
                t.cyl((sx * CAMP_FACE, PLINTH - 0.04, z), (sx * (CAMP_FACE + 0.012), PLINTH - 0.04, z), 0.016, "iron", sides=6, chamfer=0.0)
    # the stone basin round the deposit: a low ring of blocks
    mx, mz = MOUND
    rim = "cut_stone_dark" if step != "wood" else "stone_dark"
    for k in range(12):
        th = 2 * math.pi * (k + 0.5) / 12
        t.box((mx + math.cos(th) * (MOUND_R + 0.05), DECK_Y + 0.05, mz + math.sin(th) * (MOUND_R + 0.05)), (0.1, 0.1, 0.17), rim, chamfer=0.01, turn=-th)
    t.cyl((mx, DECK_Y, mz), (mx, DECK_Y + 0.02, mz), MOUND_R + 0.02, "coal", sides=16, chamfer=0.0)
    # the A frame: two legs each side of the beam (front and back of it), braced, brass hubs on the axle
    px, py, pz = MINE_PIVOT
    leg = "bark" if step == "wood" else ("table" if step == "plank" else "iron_dark")
    for sz in (-1.0, 1.0):
        for dx in (-0.3, 0.3):
            t.beam((px + dx, DECK_Y, pz + sz * 0.24), (px, py, pz + sz * 0.11), 0.065, leg)
        t.beam((px - 0.2, DECK_Y + 0.42, pz + sz * 0.2), (px + 0.2, DECK_Y + 0.42, pz + sz * 0.2), 0.04, leg)
        t.cyl((px, py, pz + sz * 0.08), (px, py, pz + sz * 0.16), 0.065, "gold", sides=12, chamfer=0.01)
    t.cyl((px, py, pz - 0.18), (px, py, pz + 0.18), 0.02, "iron_dark", sides=8, chamfer=0.0)
    # a brass cog on the A frame's front legs, part of the winding train
    gear(t, (px - 0.05, DECK_Y + 0.42, pz - 0.24), "z", 0.09, 10, 0.025, "gold", spokes=4)
    # the hopper the rock jumps into, and the chute down to the belt at the -z edge, rails each side
    hx, hz = HOPPER
    hop = "slat" if step != "iron" else "iron_dark"
    for sx in (-1.0, 1.0):
        t.box((hx + sx * 0.17, DECK_Y + 0.1, hz + 0.05), (0.03, 0.2, 0.3), trim if step != "wood" else "bark", chamfer=0.0)
    t.box((hx, DECK_Y + 0.1, hz + 0.19), (0.37, 0.2, 0.03), trim if step != "wood" else "bark", chamfer=0.0)
    c0, c1 = (DECK_Y + 0.02, hz + 0.18), (oak.TOP + 0.02, -CAMP_HALF + 0.025)
    t.ramp(c0[1], c0[0], c1[1], c1[0], 0.34, 0.03, hop, x=hx)
    for sx in (-1.0, 1.0):
        t.beam((hx + sx * 0.18, c0[0] + 0.05, c0[1] - 0.1), (hx + sx * 0.18, c1[0] + 0.05, c1[1]), 0.03, trim if step != "wood" else "bark")
    # the balance wheel's bridge and hairspring
    lx, ly, lz = MINE_BALANCE
    for dx in (-0.16, 0.16):
        t.box((lx + dx, (PLINTH + ly - 0.04) / 2, lz), (0.04, ly - 0.04 - PLINTH, 0.04), "gold", chamfer=0.004)
    t.box((lx, ly - 0.048, lz), (0.36, 0.024, 0.1), "gold", chamfer=0.006)
    spiral = [(lx + math.cos(a) * (0.02 + 0.012 * a), ly - 0.03, lz + math.sin(a) * (0.02 + 0.012 * a)) for a in [k * 0.5 for k in range(16)]]
    for p0, p1 in zip(spiral, spiral[1:]):
        t.beam(p0, p1, 0.008, "silver")
    lantern(t, (-0.84, DECK_Y + 0.42, 0.84), size=1.2)
    return t


def mine_rock(name):
    """The deposit: a mound of rocks in the basin, its top MOUND_TOP; built in place (no joint)."""
    r = oak.Shape(name + "_rock")
    rng = random.Random(23)
    mx, mz = MOUND
    r.lump((mx, DECK_Y + 0.02, mz), MOUND_R * 0.9, (1.0, 0.5, 1.0), "stone_dark", rng)
    for k in range(7):
        th = 2 * math.pi * (k + rng.random() * 0.4) / 7
        rr = MOUND_R * 0.68
        r.lump((mx + math.cos(th) * rr, DECK_Y + 0.06, mz + math.sin(th) * rr), 0.08 + 0.03 * rng.random(), (1.0, 0.7, 1.0), "stone" if k % 2 else "stone_dark", rng)
    r.lump((mx + 0.02, MOUND_TOP - 0.05, mz - 0.02), 0.08, (1.0, 0.7, 1.0), "stone", rng)
    return r


def mine_hammer(name, step):
    """The beam on its axle (local origin), at rest tilted BEAM_REST so the pick bites the rock: the counterweight on the back
    (-x) end, the pick hanging from the front (+x) end, brass bands, a chain hook at the back."""
    h = oak.Shape(name + "_hammer")
    a = math.radians(BEAM_REST)
    d = (math.cos(a), math.sin(a), 0.0)
    at = lambda s, up=0.0: (d[0] * s - math.sin(a) * up, d[1] * s + math.cos(a) * up, 0.0)
    beam = "bark" if step == "wood" else ("table" if step == "plank" else "iron_dark")
    h.lathe(at(-BEAM_BACK), at(BEAM_FRONT), [(0, 0.05), (0.5, 0.055), (1, 0.045)], beam, sides=8)
    for s in (-0.45, 0.3, 0.6):
        h.lathe(at(s - 0.025), at(s + 0.025), [(0, 0.06), (1, 0.06)], "gold", sides=8)
    h.cyl((0.0, 0.0, -0.075), (0.0, 0.0, 0.075), 0.07, "gold", sides=12, chamfer=0.01)
    # the counterweight: a heavy block on the back end
    cw = at(-BEAM_BACK + 0.08, -0.06)
    weight = {"wood": "stone_dark", "plank": "stone_dark", "stone": "cut_stone_dark", "iron": "iron_dark"}[step]
    h.box(cw, (0.2, 0.22, 0.22), weight, chamfer=0.02)
    h.box((cw[0], cw[1] + 0.12, cw[2]), (0.22, 0.03, 0.24), "gold" if step == "iron" else "iron_dark", chamfer=0.0)
    # the pick: a haft hanging straight down from the front end (as the beam tilts it), a two pointed iron head
    end = at(BEAM_FRONT - 0.04)
    tip_y = MOUND_TOP - MINE_PIVOT[1] + 0.01
    h.cyl((end[0], end[1] + 0.03, 0.0), (end[0], tip_y + 0.16, 0.0), 0.042, "cut" if step != "iron" else "iron_dark", sides=6, chamfer=0.0)
    head = [(-0.26, 0.05), (-0.09, 0.0), (0.09, 0.0), (0.26, 0.05)]
    for (x0, y0), (x1, y1) in zip(head, head[1:]):     # a curved head along the beam (x), so it reads from the south, both points biting down
        h.beam((end[0] + x0, tip_y + 0.16 + y0, 0.0), (end[0] + x1, tip_y + 0.16 + y1, 0.0), 0.07, "iron")
    for sx in (-1.0, 1.0):
        h.lathe((end[0] + sx * 0.26, tip_y + 0.2, 0.0), (end[0] + sx * 0.3, tip_y, 0.0), [(0, 0.04), (1, 0.0)], "silver", sides=6)
    h.box((end[0], tip_y + 0.16, 0.0), (0.11, 0.11, 0.11), "iron_dark", chamfer=0.006)
    return h


def build_mine_machine(name, step):
    """[frame, rock, hammer, wheel, balance] at a step."""
    return [mine_case(name, step), mine_rock(name), mine_hammer(name, step), lumber_wheel(name), lumber_balance(name)]   # the camp's wheel and balance, the same parts


def mine_joints(name):
    return ({name + "_hammer": MINE_PIVOT, name + "_wheel": (0.0, WHEEL_Y, MINE_WHEEL_Z), name + "_balance": MINE_BALANCE}, {})
