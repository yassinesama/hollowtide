"""The barracks (card barracks-model, his words of 26 Nov: "a pretty barracks" that shows how many are inside, with its upgrade
steps). A guard hall, 3 by 3 tiles (3 m a side), low and wide, in the gather machines' family where it fits: the door opens on
two visible brass wheels and a bell hangs from a small brass arm. No more mechanism than that: it is a hall, not a machine.
Our own design; the sketch: docs/design/barracks-garrison/index.html ("The barracks itself").

Front is -z (the camera's side, where the soldiers come out): a big double door, a brass wheel each side of it. The front wall
above and beside the door is the counting board, one piece per soldier inside, each its own part that world shows or hides:
  barracks_shield_01 to _10   ten round red shields in a row on a dark board above the door (warriors);
  barracks_bow_01 to _10      ten green bows standing on two dark boards, five each side of the door (archers);
  barracks_lantern_01 to _05  five lanterns hanging from a rail in the gable under the roof (mages).
An empty spot still shows its iron peg, so a missing soldier reads as an empty hook, not a hole.
Moving parts, each on its real joint:
  barracks_door_left, barracks_door_right   hinged at the door's sides, swing about y (outwards, towards -z);
  barracks_wheel_1, barracks_wheel_2        brass wheels on the front wall, spin about local z (they turn when the door opens);
  barracks_bell                             hangs from its arm on the east wall, swings about local x;
  barracks_banner                           on a pole at the back of the ridge, its joint at the pole's top (it may flap).
Belts may come in on the other three sides: the foot of those walls is plain.
Steps: wood (logs, thatch roof), plank (boards, shingles), stone (a stone foot under the boards, slate roof), iron (iron bands, an
iron bound door, a brass bell). The parts and joints are the same in every step.

Loaded with exec by build_building_steps.py (after build_gather_machines.py: ring, gear, oak, slab). The export and the pictures:
gather_headless.py -- barracks.
"""
import math
import random

HX, ZF, ZB = 1.3, -0.95, 1.3      # the hall: x from -HX to HX, z from ZF (the front face) to ZB
WALL_TOP, RIDGE = 1.4, 2.1         # the walls' top and the roof's ridge (the ridge runs along z, so the front is a gable)
EAVE_X, EAVE_Y = 1.45, 1.32        # the roof's lower edge
ROOF_Z0, ROOF_Z1 = -1.1, 1.45      # the roof's front and back edges
DOOR_X, DOOR_Y = 0.36, 0.9         # half the door's width, its height
DOOR_Z = ZF - 0.03                 # the doors' hinge line, just in front of the wall
SHIELD_Y, SHIELD_R, SHIELD_GAP = 1.2, 0.108, 0.25
BOW_Y, BOW_HALF, BOW_X0, BOW_GAP = 0.6, 0.26, 0.8, 0.115
LANTERN_Y, LANTERN_GAP = 1.7, 0.25         # the lanterns' hooks on the rail
WHEEL_AT, WHEEL_R = (0.56, 0.47), 0.11     # the brass wheels beside the door (x either side, y)
BELL = (1.36, 1.22, ZF + 0.2)              # the bell's joint at the end of its arm, off the east wall
BANNER = (0.0, 2.72, ZB + 0.06)            # the banner's joint at its pole's top


def barracks_colours(step):
    """(walls, trim, roof rows, door) of each step."""
    return {"wood": ("frame", "bark", ("straw", "reed"), "bark"),
            "plank": ("plank", "table", ("table", "clay"), "table"),
            "stone": ("plank", "table", ("stone_dark", "cut_stone_dark"), "table"),
            "iron": ("plank", "iron_dark", ("stone_dark", "coal"), "bark")}[step]


def sheet(s, a, b, z0, z1, thick, colour):
    """A flat roof board from a to b ((x, y) points) pushed along z from z0 to z1, thick across its slope."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    ln = math.hypot(dx, dy)
    nx, ny = -dy / ln * thick / 2, dx / ln * thick / 2
    flip = ny < 0                 # keep the faces turned outwards whichever way the board runs
    if flip:
        nx, ny = -nx, -ny
    verts = []
    for p in (a, b):
        for sn in (-1, 1):
            for z in (z0, z1):
                verts.append((p[0] + sn * nx, p[1] + sn * ny, z))
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    s.add(verts, [f[::-1] for f in faces] if flip else faces, colour)


def gable_x(y):
    """Half the gable's width at height y."""
    return HX * (RIDGE - y) / (RIDGE - WALL_TOP)


def walls(s, step):
    """The four walls and the two gables, the step's skin on them, and the dark door opening."""
    wall, trim, _, _ = barracks_colours(step)
    s.box((0.0, WALL_TOP / 2, (ZF + ZB) / 2), (2 * HX, WALL_TOP, ZB - ZF), wall, chamfer=0.0)
    for z0, z1 in ((ZF, ZF + 0.1), (ZB - 0.1, ZB)):
        s.prism([(HX, WALL_TOP), (-HX, WALL_TOP), (0.0, RIDGE)], z0, z1, wall)      # clockwise, so the faces turn outwards
    s.box((0.0, DOOR_Y / 2 + 0.02, ZF - 0.004), (2 * DOOR_X, DOOR_Y, 0.01), "coal", chamfer=0.0)     # the dark inside
    if step == "wood":            # logs laid along each wall, crossing at the corners; the front ones stop at the door
        n = 7
        r = WALL_TOP / n / 2
        for k in range(n):
            y = r + k * 2 * r
            c = "bark" if k % 2 else "frame"
            for z in (ZF + r, ZB):        # the front logs sit back, so the counters and wheels stand in front of them
                if z < 0 and y < DOOR_Y + 0.02:
                    for sx in (-1.0, 1.0):
                        s.cyl((sx * DOOR_X, y, z), (sx * (HX + 0.07), y, z), r, c, sides=8, chamfer=0.0)
                else:
                    s.cyl((-HX - 0.07, y, z), (HX + 0.07, y, z), r, c, sides=8, chamfer=0.0)
            for x in (-HX, HX):
                s.cyl((x, y + r * 0.5, ZF - 0.07), (x, y + r * 0.5, ZB + 0.07), r, "frame" if k % 2 else "bark", sides=8, chamfer=0.0)
        return
    foot = 0.45 if step in ("stone", "iron") else 0.0
    if foot:                      # a stone foot under the boards, split by the door at the front
        for x0, x1 in ((-HX - 0.04, -DOOR_X), (DOOR_X, HX + 0.04)):
            oak.masonry(s, (x0 + x1) / 2, ZF + 0.06, x1 - x0, 0.2, 0.0, foot, course=0.15, block=0.3)
        oak.masonry(s, 0.0, ZB - 0.06, 2 * HX + 0.08, 0.2, 0.0, foot, course=0.15, block=0.3)
        for x in (-HX + 0.06, HX - 0.06):
            oak.masonry(s, x, (ZF + ZB) / 2, 0.2, ZB - ZF + 0.08, 0.0, foot, course=0.15, block=0.3)
    # standing boards with dark seams, on the four faces (the front ones round the door)
    for face_z, sgn in ((ZF, -1.0), (ZB, 1.0)):
        n = 22
        w = 2 * HX / n
        for k in range(n):
            x = -HX + (k + 0.5) * w
            y0 = foot if not (face_z == ZF and abs(x) < DOOR_X) else DOOR_Y + 0.02
            s.box((x + w / 2, (y0 + WALL_TOP) / 2, face_z + sgn * 0.006), (0.012, WALL_TOP - y0, 0.012), "seam", chamfer=0.0)
    for x in (-HX, HX):
        n = 18
        w = (ZB - ZF) / n
        for k in range(n - 1):
            z = ZF + (k + 1) * w
            s.box((x + math.copysign(0.006, x), (foot + WALL_TOP) / 2, z), (0.012, WALL_TOP - foot, 0.012), "seam", chamfer=0.0)
    for sx in (-1.0, 1.0):        # corner posts
        for z in (ZF, ZB):
            s.box((sx * HX, (foot + WALL_TOP) / 2, z), (0.1, WALL_TOP - foot, 0.1), trim, chamfer=0.01)
    s.box((0.0, WALL_TOP - 0.03, ZF - 0.01), (2 * HX + 0.1, 0.07, 0.08), trim, chamfer=0.0)     # the plate under the gable
    if step == "iron":            # iron bands round the hall, rivets on them
        for y in (foot + 0.04, 0.98):
            for z in (ZF - 0.015, ZB + 0.015):
                for x0, x1 in (((-HX, -DOOR_X), (DOOR_X, HX)) if (z < 0 and y < DOOR_Y) else ((-HX, HX),)):
                    s.box(((x0 + x1) / 2, y, z), (x1 - x0, 0.06, 0.02), "iron_dark", chamfer=0.0)
            for x in (-HX - 0.015, HX + 0.015):
                s.box((x, y, (ZF + ZB) / 2), (0.02, 0.06, ZB - ZF), "iron_dark", chamfer=0.0)


def roof(s, step):
    """Two roof halves from the ridge down past the walls: thatch, shingles or slate in rows."""
    _, trim, rows, _ = barracks_colours(step)
    for sx in (-1.0, 1.0):
        top, low = (0.0, RIDGE + 0.04), (sx * EAVE_X, EAVE_Y)
        if step == "wood":        # a thick thatch, its lower edge cut straight, a darker row along it
            sheet(s, top, low, ROOF_Z0, ROOF_Z1, 0.16, "straw")
            k = 0.86
            sheet(s, (top[0] + (low[0] - top[0]) * k, top[1] + (low[1] - top[1]) * k + 0.05), (low[0], low[1] + 0.05),
                  ROOF_Z0 - 0.01, ROOF_Z1 + 0.01, 0.1, "reed")
            continue
        sheet(s, (top[0], top[1] - 0.04), (low[0], low[1] - 0.04), ROOF_Z0, ROOF_Z1, 0.04, "seam")   # the deck under the tiles
        n, m = 6, 9               # rows of shingles or slates, each overlapping the one under it, every other row shifted
        tile = (ROOF_Z1 - ROOF_Z0) / m
        for k in range(n):
            a = [top[i] + (low[i] - top[i]) * k / n for i in (0, 1)]
            b = [top[i] + (low[i] - top[i]) * (k + 1.15) / n for i in (0, 1)]
            b = [min(abs(b[0]), EAVE_X) * sx, b[1]]
            shift = tile / 2 if k % 2 else 0.0
            edges = sorted({ROOF_Z0, ROOF_Z1} | {ROOF_Z0 + shift + j * tile for j in range(m + 1) if ROOF_Z0 < ROOF_Z0 + shift + j * tile < ROOF_Z1})
            for j, (z0, z1) in enumerate(zip(edges, edges[1:])):
                sheet(s, (a[0], a[1] + 0.03 * (n - k) / n), tuple(b), z0 + 0.012, z1 - 0.012, 0.05, rows[(j + k) % 2])
    ridge = "straw" if step == "wood" else trim
    s.box((0.0, RIDGE + 0.09, (ROOF_Z0 + ROOF_Z1) / 2), (0.16, 0.1, ROOF_Z1 - ROOF_Z0 + 0.02), ridge, chamfer=0.01)
    for z in (ROOF_Z0, ROOF_Z1):  # verge boards along the gables' edges
        for sx in (-1.0, 1.0):
            sheet(s, (0.0, RIDGE + 0.1), (sx * EAVE_X, EAVE_Y - 0.02), z - 0.03, z + 0.03, 0.08, "bark" if step == "wood" else trim)


def boards(s):
    """The dark boards the counters stand out on, with an iron peg for every spot (seen when that one is out)."""
    z = ZF - 0.02
    s.box((0.0, SHIELD_Y, z), (10 * SHIELD_GAP + 0.06, 2 * SHIELD_R + 0.07, 0.03), "coal", chamfer=0.0)
    for k in range(10):
        x = (k - 4.5) * SHIELD_GAP
        s.cyl((x, SHIELD_Y, z - 0.015), (x, SHIELD_Y, z - 0.045), 0.02, "iron", sides=6, chamfer=0.0)
    for sx in (-1.0, 1.0):
        x0, x1 = BOW_X0 - 0.06, BOW_X0 + 4 * BOW_GAP + 0.06
        s.box((sx * (x0 + x1) / 2, BOW_Y, z), (x1 - x0, 2 * BOW_HALF + 0.08, 0.03), "coal", chamfer=0.0)
        for k in range(5):
            x = sx * (BOW_X0 + k * BOW_GAP)
            s.cyl((x, BOW_Y + BOW_HALF - 0.02, z - 0.015), (x, BOW_Y + BOW_HALF - 0.02, z - 0.045), 0.016, "iron", sides=6, chamfer=0.0)
    s.box((0.0, LANTERN_Y - 0.16, ZF - 0.005), (5 * LANTERN_GAP + 0.08, 0.3, 0.02), "coal", chamfer=0.0)
    s.cyl((-2.4 * LANTERN_GAP, LANTERN_Y + 0.02, ZF - 0.06), (2.4 * LANTERN_GAP, LANTERN_Y + 0.02, ZF - 0.06), 0.022, "iron_dark", sides=8, chamfer=0.0)
    for sx in (-1.0, 1.0):
        s.beam((sx * 2.4 * LANTERN_GAP, LANTERN_Y + 0.02, ZF - 0.06), (sx * 2.4 * LANTERN_GAP, LANTERN_Y + 0.02, ZF), 0.03, "iron_dark")


def fixtures(s, step):
    """The door's frame and step, the wheels' brass rims, the bell's arm, the banner's pole."""
    _, trim, _, _ = barracks_colours(step)
    z = ZF - 0.03
    for sx in (-1.0, 1.0):        # the door frame
        s.box((sx * (DOOR_X + 0.04), DOOR_Y / 2 + 0.02, z), (0.07, DOOR_Y + 0.04, 0.06), trim, chamfer=0.006)
    s.box((0.0, DOOR_Y + 0.06, z), (2 * DOOR_X + 0.15, 0.08, 0.07), trim, chamfer=0.006)
    s.box((0.0, 0.025, ZF - 0.2), (2 * DOOR_X + 0.3, 0.05, 0.36), "cut_stone" if step != "wood" else "stone_dark", chamfer=0.01)
    for sx in (-1.0, 1.0):        # each wheel sits in a dark round pit with a brass rim
        x, y = sx * WHEEL_AT[0], WHEEL_AT[1]
        s.cyl((x, y, ZF - 0.005), (x, y, ZF - 0.025), WHEEL_R + 0.05, "coal", sides=20, chamfer=0.0)
        ring(s, (x, y, ZF - 0.03), "z", [WHEEL_R + 0.075] * 24, [WHEEL_R + 0.045] * 24, 0.02, "gold")
        s.beam((x - sx * 0.04, y, ZF - 0.06), (sx * (DOOR_X + 0.05), y, ZF - 0.06), 0.022, "gold")     # the link to the door
    bx, by, bz = BELL             # the bell's arm: a brass bracket off the east wall with a scroll under it
    s.box((HX + 0.01, by + 0.04, bz), (0.03, 0.16, 0.08), "gold", chamfer=0.004)
    s.beam((HX + 0.01, by + 0.08, bz), (bx, by + 0.02, bz), 0.03, "gold")
    s.beam((HX + 0.01, by - 0.1, bz), (bx - 0.04, by + 0.02, bz), 0.02, "gold")
    s.cyl((bx, by + 0.02, bz - 0.03), (bx, by + 0.02, bz + 0.03), 0.018, "iron_dark", sides=6, chamfer=0.0)
    px, py, pz = BANNER           # the banner's pole on the back gable, a brass knob on top
    s.cyl((px, RIDGE - 0.1, pz), (px, py + 0.04, pz), 0.035, "frame" if step == "wood" else "iron_dark", sides=8, chamfer=0.0)
    s.lathe((px, py + 0.04, pz), (px, py + 0.12, pz), [(0, 0.05), (0.5, 0.055), (1, 0.0)], "gold", sides=10)


def shield(name, step):
    """A round red shield facing -z, a gold rim and boss; local origin at its centre on the wall side."""
    p = oak.Shape(name)
    p.lathe((0.0, 0.0, 0.0), (0.0, 0.0, -0.05), [(0, SHIELD_R), (0.6, SHIELD_R - 0.004), (1, SHIELD_R - 0.03)], "pot_red", sides=18)
    ring(p, (0.0, 0.0, -0.03), "z", [SHIELD_R + 0.012] * 24, [SHIELD_R - 0.015] * 24, 0.045, "gold")
    p.lathe((0.0, 0.0, -0.05), (0.0, 0.0, -0.09), [(0, 0.042), (0.6, 0.036), (1, 0.0)], "gold", sides=12)
    p.box((0.0, 0.0, -0.051), (0.03, 2 * SHIELD_R - 0.04, 0.008), "iron" if step == "iron" else "pot_red", chamfer=0.0)
    return p


def bow(name):
    """A green bow standing on the board, bulging -x, its string along y; local origin on the string's middle."""
    p = oak.Shape(name)
    pts = []
    for k in range(9):
        t = -1 + k / 4
        pts.append((-0.06 * (1 - t * t), t * BOW_HALF, -0.03))
    for a, b in zip(pts, pts[1:]):
        p.beam(a, b, 0.042, "leaf")
    p.box((-0.06, 0.0, -0.03), (0.05, 0.08, 0.05), "gold", chamfer=0.006)     # the grip
    for y in (-1.0, 1.0):
        p.cyl((0.0, y * BOW_HALF, -0.05), (0.0, y * BOW_HALF, -0.01), 0.02, "gold", sides=6, chamfer=0.0)
    p.beam((0.0, -BOW_HALF, -0.03), (0.0, BOW_HALF, -0.03), 0.01, "holy_light")
    return p


def lantern_part(name, step):
    """A lantern hanging from its hook: local origin at the hook on the rail."""
    p = oak.Shape(name)
    p.cyl((0.0, 0.0, 0.0), (0.0, -0.05, 0.0), 0.01, "iron_dark", sides=6, chamfer=0.0)
    p.lathe((0.0, -0.1, 0.0), (0.0, -0.04, 0.0), [(0, 0.075), (1, 0.015)], "iron_dark", sides=4, smooth=False, angle=45.0)
    p.box((0.0, -0.17, 0.0), (0.1, 0.14, 0.1), "flame_light", chamfer=0.0)
    for dx in (-1, 1):
        for dz in (-1, 1):
            p.box((dx * 0.05, -0.17, dz * 0.05), (0.016, 0.15, 0.016), "iron_dark" if step != "iron" else "gold", chamfer=0.0)
    p.box((0.0, -0.25, 0.0), (0.12, 0.025, 0.12), "iron_dark", chamfer=0.0)
    return p


def door(name, side, step):
    """One door leaf, hinged at its outer edge: local origin on the hinge at the floor, the leaf towards the middle."""
    _, trim, _, colour = barracks_colours(step)
    p = oak.Shape(name)
    w = DOOR_X - 0.005
    sx = -side                    # the left door (side -1) reaches +x from its hinge
    n = 3
    for k in range(n):
        x = sx * (k + 0.5) * w / n
        p.box((x, DOOR_Y / 2 + 0.03, 0.0), (w / n - 0.012, DOOR_Y - 0.01, 0.04), colour, chamfer=0.006)
    for y in (0.2, DOOR_Y - 0.15):  # cross battens, iron straps at the iron step
        p.box((sx * w / 2, y, -0.025), (w - 0.02, 0.07, 0.02), "iron_dark" if step == "iron" else trim, chamfer=0.0)
        if step == "iron":
            for k in range(3):
                p.cyl((sx * (0.06 + k * 0.12), y, -0.035), (sx * (0.06 + k * 0.12), y, -0.045), 0.012, "iron", sides=6, chamfer=0.0)
    if step == "iron":
        p.box((sx * w / 2, DOOR_Y / 2 + 0.03, -0.025), (0.05, DOOR_Y - 0.4, 0.02), "iron_dark", chamfer=0.0)
    ring(p, (sx * (w - 0.07), 0.48, -0.035), "z", [0.045] * 16, [0.03] * 16, 0.014, "gold")       # the ring handle
    for y in (0.2, DOOR_Y - 0.15):
        p.cyl((0.0, y - 0.05, 0.0), (0.0, y + 0.05, 0.0), 0.022, "iron_dark", sides=8, chamfer=0.0)
    return p


def wheel(name):
    """A brass wheel on the front wall, lying across z (it faces the camera); local origin on its axle."""
    p = oak.Shape(name)
    gear(p, (0.0, 0.0, 0.0), "z", WHEEL_R, 11, 0.035, "gold", spokes=5, hub="copper")
    return p


def bell(name, step):
    """The bell hanging from its arm: local origin on its pin; swing it about local x."""
    p = oak.Shape(name)
    metal = "gold" if step == "iron" else "copper"
    p.cyl((0.0, 0.0, 0.0), (0.0, -0.04, 0.0), 0.018, "iron_dark", sides=6, chamfer=0.0)
    p.lathe((0.0, -0.04, 0.0), (0.0, -0.21, 0.0), [(0, 0.03), (0.15, 0.05), (0.6, 0.06), (0.9, 0.085), (1, 0.09)], metal, sides=14)
    p.lathe((0.0, -0.2, 0.0), (0.0, -0.25, 0.0), [(0, 0.02), (1, 0.025)], "iron_dark", sides=8)
    return p


def banner(name, step):
    """A red swallow tailed banner flying from its pole's top towards +x, a gold stripe; local origin at the pole's top."""
    p = oak.Shape(name)
    p.prism([(0.04, 0.0), (0.62, 0.0), (0.5, -0.17), (0.62, -0.34), (0.04, -0.34)], -0.012, 0.012, "pot_red")
    p.prism([(0.1, -0.13), (0.5, -0.13), (0.5, -0.21), (0.1, -0.21)], -0.016, 0.016, "gold")
    p.cyl((0.0, 0.02, 0.0), (0.0, -0.36, 0.0), 0.012, "iron_dark", sides=6, chamfer=0.0)
    return p


def build_barracks(name, step):
    """[frame, doors, wheels, bell, banner, the counters] at a step."""
    s = oak.Shape(name + "_frame")
    walls(s, step)
    roof(s, step)
    boards(s)
    fixtures(s, step)
    parts = [s, door(name + "_door_left", -1, step), door(name + "_door_right", 1, step),
             wheel(name + "_wheel_1"), wheel(name + "_wheel_2"), bell(name + "_bell", step), banner(name + "_banner", step)]
    parts += [shield("%s_shield_%02d" % (name, k + 1), step) for k in range(10)]
    parts += [bow("%s_bow_%02d" % (name, k + 1)) for k in range(10)]
    parts += [lantern_part("%s_lantern_%02d" % (name, k + 1), step) for k in range(5)]
    return parts


def bow_x(k):
    """The k-th bow's x: numbered left to right as seen from the front (game x grows to the viewer's right)."""
    order = [-(BOW_X0 + j * BOW_GAP) for j in range(4, -1, -1)] + [BOW_X0 + j * BOW_GAP for j in range(5)]
    return order[k]


def barracks_joints(name):
    """Every part's joint. The counters are numbered left to right as seen from the front."""
    piv = {name + "_door_left": (-DOOR_X, 0.0, DOOR_Z), name + "_door_right": (DOOR_X, 0.0, DOOR_Z),
           name + "_wheel_1": (-WHEEL_AT[0], WHEEL_AT[1], ZF - 0.06), name + "_wheel_2": (WHEEL_AT[0], WHEEL_AT[1], ZF - 0.06),
           name + "_bell": BELL, name + "_banner": BANNER}
    for k in range(10):
        piv["%s_shield_%02d" % (name, k + 1)] = ((k - 4.5) * SHIELD_GAP, SHIELD_Y, ZF - 0.05)
        piv["%s_bow_%02d" % (name, k + 1)] = (bow_x(k), BOW_Y, ZF - 0.04)
    for k in range(5):
        piv["%s_lantern_%02d" % (name, k + 1)] = ((k - 2) * LANTERN_GAP, LANTERN_Y, ZF - 0.06)
    return piv, {}
