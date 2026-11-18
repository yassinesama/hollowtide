"""The main base (the Hearthfire) in the wood set style, from Yassine's pick concept-c-beacon-tower.png (18 Nov): a beacon tower
on a wide square stone base with the fire bowl burning on top. Three looks, one file each: hearthfire_base_1.glb (a low stone
base, a short timber tower, a small fire), hearthfire_base_2.glb (taller, a stone tower with a gallery), hearthfire_base_3.glb
(the full beacon: two galleries, banners, lit windows, the huge bowl). Footprint the sim's 6 by 6 tiles at every level.

Every side has 6 bays, one per tile, so a belt arriving straight on the grid meets one bay. A bay is either a door or plain
wall; world shows one of the two sets per bay. Part names, the same in all three files (side n, e, s, w; k 0 to 5):
- hearthfire_frame: everything that does not change
- hearthfire_wall_<side><k>: the stone that fills the bay when it is not a door
- hearthfire_bay_<side><k>: a door bay's fittings: the roll box over the opening, its gear and chains, and the short belt
  frame behind the door (part of the building, from the wall's face 1 m inward; its outer end meets the player's belt)
- hearthfire_bay_<side><k>_tread: that short belt's moving band (oak_tread, like every belt); items run inward
- hearthfire_door_<side><k>: the roll up door, hanging from its roll box. Closed = scale 1; it rolls up by scaling its local
  y toward 0.06 (its pivot is the top of the opening), half way = 0.5
- hearthfire_fire (empty): the middle of the fire bowl, where the fire effect and the light go
- hearthfire_flame: the static flames in the bowl (world may flicker or turn them, as it did the crystal)

Bays: on the north side (+z) k runs west to east (x -2.5 to 2.5); east (+x) north to south (z 2.5 to -2.5); south (-z) east to
west (x 2.5 to -2.5); west (-x) south to north (z -2.5 to 2.5). So going round clockwise seen from above.

Run in Blender after build_wood_set.py and build_towers.py (NO_BUILD = True).
"""
import math
import os

import bpy

N_BAYS = 6
HALF_FOOT = 3.0                 # the base's half width: 6 tiles of 1 m
WALL = 0.5                      # the outer wall's thickness
OPEN_W, OPEN_H = 0.8, 0.66      # a door opening
STUB = 1.0                      # the short belt behind the door, from the wall's outer face inward
SIDES = (("n", 0.0), ("e", 90.0), ("s", 180.0), ("w", 270.0))
H_BASE = {1: 0.95, 2: 1.2, 3: 1.25}


def roty(p, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return (c * p[0] + s * p[2], p[1], -s * p[0] + c * p[2])


def turn_shape(s, deg):
    s.v = [roty(p, deg) for p in s.v]
    return s


def add_shape(t, s, offset=(0.0, 0.0, 0.0)):
    """Merge s into t, moved by offset."""
    n0 = len(t.v)
    t.v.extend((p[0] + offset[0], p[1] + offset[1], p[2] + offset[2]) for p in s.v)
    t.f.extend(tuple(i + n0 for i in f) for f in s.f)
    t.colour.extend(s.colour)
    t.smooth.extend(s.smooth)


def bay_u(k):
    return -2.5 + k


# ---------------------------------------------------------------- per bay parts, built on the north side then turned

def bay_wall(name, k, level):
    """The stone plug filling a bay's opening, flush with the wall."""
    s = Shape(name)
    u, z = bay_u(k), HALF_FOOT - 0.05 - WALL / 2
    s.box((u, OPEN_H / 2, z), (OPEN_W + 0.02, OPEN_H, WALL - 0.02), "cut_stone", chamfer=0.0)
    s.box((u, OPEN_H * 0.5, HALF_FOOT - 0.05 + 0.005), (OPEN_W * 0.6, 0.04, 0.012), "cut_stone_dark", chamfer=0.0)   # a mortar line
    return s


def bay_fittings(name, k, level):
    """The roll box over the opening with its gear and chains, guides at the jambs, and the short belt's frame."""
    s = Shape(name)
    u, face = bay_u(k), HALF_FOOT - 0.05
    iron = "iron_dark"
    wood = "frame" if level < 3 else "peg"
    s.box((u, OPEN_H + 0.1, face + 0.06), (OPEN_W + 0.12, 0.2, 0.16), wood, chamfer=0.0)         # the roll box
    for sx in (-1.0, 1.0):
        s.cyl((u + sx * (OPEN_W / 2 + 0.06), OPEN_H + 0.1, face + 0.06), (u + sx * (OPEN_W / 2 + 0.09), OPEN_H + 0.1, face + 0.06),
              0.1, iron, sides=8, chamfer=0.0)
        s.box((u + sx * (OPEN_W / 2 + 0.015), OPEN_H / 2, face + 0.02), (0.03, OPEN_H, 0.04), iron, chamfer=0.0)   # the guides
    s.lathe((u, OPEN_H + 0.1, face + 0.14), (u, OPEN_H + 0.1, face + 0.17), [(0, 0.11), (1, 0.11)], iron, sides=8, smooth=False)  # gear
    for j in range(4):
        a = j * math.pi / 4
        s.box((u, OPEN_H + 0.1, face + 0.155), (0.26 * abs(math.cos(a)) + 0.03, 0.26 * abs(math.sin(a)) + 0.03, 0.02), iron, chamfer=0.0)
    s.cyl((u + 0.13, OPEN_H + 0.1, face + 0.15), (u + 0.13, OPEN_H - 0.25, face + 0.08), 0.012, iron, sides=4, chamfer=0.0)   # chain
    # the short belt's frame, from the wall's face inward, items going inward (-z here)
    zc = face + 0.05 - STUB / 2
    for sx in (-1.0, 1.0):
        s.box((u + sx * 0.405, oak.TOP + 0.0, zc), (0.09, 0.1, STUB), "frame", chamfer=0.0)
        for zz in (zc - 0.3, zc + 0.3):
            s.box((u + sx * 0.33, (oak.TOP - 0.05) / 2, zz), (0.06, oak.TOP - 0.05, 0.06), "frame", chamfer=0.0)
    s.box((u, oak.TOP - 0.03, zc), (0.72, 0.04, STUB), "seam", chamfer=0.0)
    return s


def bay_tread(name, k):
    t = oak.tread(name, oak.straight(-0.5, 0.5), 1)
    t.v = [roty(p, 180.0) for p in t.v]            # items run inward
    zc = HALF_FOOT - 0.05 + 0.05 - STUB / 2
    t.v = [(p[0] + bay_u(k), p[1], p[2] + zc) for p in t.v]
    return t


def bay_door(name, level):
    """The roll up door, built hanging from its pivot (the top of the opening, on the wall's face): slats with iron bands."""
    s = Shape(name)
    n = 6
    for j in range(n):
        y0 = -OPEN_H * j / n
        s.box((0.0, y0 - OPEN_H / n / 2, 0.0), (OPEN_W - 0.02, OPEN_H / n - 0.012, 0.05), "table" if j % 2 else "plank", chamfer=0.0)
    for x in (-0.25, 0.25):
        s.box((x, -OPEN_H / 2, 0.03), (0.04, OPEN_H - 0.02, 0.012), "iron_dark", chamfer=0.0)
    s.box((0.0, -OPEN_H + 0.04, 0.03), (OPEN_W - 0.02, 0.05, 0.02), "iron_dark", chamfer=0.0)       # the bottom bar
    s.box((0.0, -OPEN_H + 0.12, 0.045), (0.16, 0.04, 0.03), "iron", chamfer=0.0)                    # the handle
    if level == 3:
        s.box((0.0, -OPEN_H * 0.45, 0.04), (0.16, 0.16, 0.012), "pot_red", chamfer=0.0)
    return s


def bays(level):
    shapes, piv, ch = [], {}, {}
    face = HALF_FOOT - 0.05
    for side, deg in SIDES:
        for k in range(N_BAYS):
            tag = "%s%d" % (side, k)
            shapes.append(turn_shape(bay_wall("hearthfire_wall_" + tag, k, level), deg))
            shapes.append(turn_shape(bay_fittings("hearthfire_bay_" + tag, k, level), deg))
            shapes.append(turn_shape(bay_tread("hearthfire_bay_" + tag + "_tread", k), deg))
            d = turn_shape(bay_door("hearthfire_door_" + tag, level), deg)
            shapes.append(d)
            piv["hearthfire_door_" + tag] = roty((bay_u(k), OPEN_H, face + 0.03), deg)
    for s in shapes:
        piv.setdefault(s.name, (0.0, 0.0, 0.0))
    return shapes, piv, ch


# ---------------------------------------------------------------- the base and the tower

def base_shell(t, level):
    """The square stone base: piers between the openings, a band over them, a cornice, the deck on top, a warm lit hall
    behind the openings."""
    H = H_BASE[level]
    face = HALF_FOOT - 0.05
    t.box((0.0, 0.06, 0.0), (2 * HALF_FOOT + 0.1, 0.12, 2 * HALF_FOOT + 0.1), "cut_stone_dark", chamfer=0.03)   # the plinth
    for side, deg in SIDES:
        parts = Shape("tmp")
        for k in range(N_BAYS + 1):         # piers at the bay edges, the corners half width
            u = -HALF_FOOT + k
            w = (1.0 - OPEN_W) / (1 if 0 < k < N_BAYS else 2)
            uc = u if 0 < k < N_BAYS else u + (w / 2 if k == 0 else -w / 2)
            parts.box((uc, OPEN_H / 2 + 0.06, face - WALL / 2), (w, OPEN_H + 0.12, WALL), "cut_stone" if k % 2 else "cut_stone_dark", chamfer=0.0)
            if 0 < k < N_BAYS and level >= 2:      # a buttress on every other pier
                if k % 2 == 0:
                    parts.box((u, 0.4, face + 0.09), (0.18, 0.8, 0.2), "cut_stone_dark", chamfer=0.02)
        parts.box((0.0, (OPEN_H + 0.12 + H) / 2, face - WALL / 2), (2 * HALF_FOOT, H - OPEN_H - 0.12, WALL), "cut_stone", chamfer=0.0)
        for k in range(N_BAYS):             # coursed blocks on the band over the openings
            parts.box((bay_u(k) + (0.25 if k % 2 else -0.25), OPEN_H + 0.2 + (H - OPEN_H - 0.2) / 2, face + 0.006),
                      (0.42, H - OPEN_H - 0.28, 0.012), "cut_stone_dark", chamfer=0.0)
        parts.box((0.0, H + 0.04, face + 0.03), (2 * HALF_FOOT + 0.06, 0.08, 0.12), "cut_stone_dark", chamfer=0.0)   # the cornice
        # inside: a dark floor and the warm lit hall wall behind the openings
        parts.box((0.0, 0.13, face - WALL - (STUB - WALL) / 2 - 0.02), (2 * HALF_FOOT - 2 * WALL, 0.02, STUB - WALL + 0.06), "clay_dark", chamfer=0.0)
        parts.box((0.0, OPEN_H / 2 + 0.1, face - STUB - 0.06), (2 * HALF_FOOT - 2 * STUB, OPEN_H + 0.2, 0.06), "flame_light", chamfer=0.0)
        add_shape(t, turn_shape(parts, deg))
    # the deck over the hall (the hall's roof), flagstones
    t.box((0.0, H - 0.08, 0.0), (2 * HALF_FOOT - 0.1, 0.16, 2 * HALF_FOOT - 0.1), "cut_stone_dark", chamfer=0.0)
    oak.flagstones(t, 0.0, 0.0, 2 * HALF_FOOT - 0.2, 2 * HALF_FOOT - 0.2, H + 0.02, 0.03, 6, 6)
    return H


def railing(t, r, y, posts=12, colour="frame", high=0.3):
    pts = []
    for k in range(posts):
        a = 2 * math.pi * (k + 0.5) / posts
        x, z = r * math.sin(a), r * math.cos(a)
        t.box((x, y + high / 2, z), (0.06, high, 0.06), colour, chamfer=0.0)
        pts.append((x, z))
    for a, b in zip(pts, pts[1:] + pts[:1]):
        t.beam((a[0], y + high, a[1]), (b[0], y + high, b[1]), 0.05, "table")


def gallery(t, r, y, posts=12):
    t.lathe((0.0, y - 0.1, 0.0), (0.0, y, 0.0), [(0, r), (1, r)], "table", sides=posts, smooth=False)
    t.lathe((0.0, y - 0.16, 0.0), (0.0, y - 0.1, 0.0), [(0, r - 0.05), (1, r - 0.05)], "frame", sides=posts, smooth=False)
    for k in range(posts // 2):             # brackets under the gallery
        a = 2 * math.pi * (k + 0.25) / (posts // 2)
        t.beam((0.0 + (r - 0.55) * math.sin(a), y - 0.6, (r - 0.55) * math.cos(a)), ((r - 0.1) * math.sin(a), y - 0.12, (r - 0.1) * math.cos(a)), 0.06, "frame")
    railing(t, r - 0.06, y, posts)


def bowl(t, y, r):
    """The fire bowl: an iron dish on a wooden ring with iron straps."""
    t.lathe((0.0, y, 0.0), (0.0, y + r * 0.75, 0.0), [(0, r * 0.45), (0.5, r * 0.85), (1, r)], "iron_dark", sides=10, smooth=False)
    t.lathe((0.0, y + r * 0.72, 0.0), (0.0, y + r * 0.78, 0.0), [(0, r * 0.92), (1, r * 0.92)], "coal", sides=10, smooth=False)
    t.lathe((0.0, y - 0.12, 0.0), (0.0, y + 0.02, 0.0), [(0, r * 0.6), (1, r * 0.6)], "frame", sides=10, smooth=False)
    for k in range(5):
        a = 2 * math.pi * k / 5
        p0 = (r * 0.5 * math.sin(a), y + 0.02, r * 0.5 * math.cos(a))
        p1 = (r * 1.02 * math.sin(a), y + r * 0.76, r * 1.02 * math.cos(a))
        t.beam(p0, p1, 0.05, "iron")


def flames(r):
    f = Shape("hearthfire_flame")           # built round the fire's middle (its pivot)
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        x, z = r * 0.45 * math.sin(a), r * 0.45 * math.cos(a)
        f.lathe((x, 0.0, z), (x, r * 1.1, z), [(0, r * 0.32), (0.4, r * 0.26), (1, 0)], "flame", sides=6, smooth=False)
    f.lathe((0.0, 0.0, 0.0), (0.0, r * 1.7, 0.0), [(0, r * 0.55), (0.5, r * 0.4), (1, 0)], "flame", sides=7, smooth=False)
    f.lathe((0.0, 0.0, 0.0), (0.0, r * 1.15, 0.0), [(0, r * 0.38), (1, 0)], "flame_light", sides=7, smooth=False)
    return f


def windows(t, r, y, n, high=0.3):
    for k in range(n):
        a = 2 * math.pi * (k + 0.5) / n
        x, z = r * math.sin(a), r * math.cos(a)
        t.box((x, y, z), (0.12, high, 0.12), "flame_light", chamfer=0.0, turn=a)
        t.box((x * 1.02, y + high / 2 + 0.03, z * 1.02), (0.18, 0.06, 0.1), "cut_stone_dark", chamfer=0.0, turn=a)


def banners(t, r, y, n):
    for k in range(n):
        a = 2 * math.pi * k / n
        x, z = r * math.sin(a), r * math.cos(a)
        t.prism([(-0.13, 0.0), (0.13, 0.0), (0.13, -0.5), (0.0, -0.66), (-0.13, -0.5)], -0.01, 0.01, "pot_red")
        last = t.v[-10:]
        t.v[-10:] = [(x + roty(p, math.degrees(a))[0], y + p[1], z + roty(p, math.degrees(a))[2]) for p in last]
        t.box((x, y + 0.02, z), (0.32, 0.04, 0.04), "frame", chamfer=0.0, turn=a)


def tower(t, level, H):
    """What stands on the base deck; returns the fire's middle height and the bowl's radius."""
    if level == 1:                  # a short timber tower: four posts, braces, plank skirts, a platform, a small bowl
        top = H + 1.9
        for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            t.box((cx * 0.95, H + 0.05, cz * 0.95), (0.3, 0.1, 0.3), "stone", chamfer=0.02)
            t.cyl((cx * 0.95, H, cz * 0.95), (cx * 0.7, top, cz * 0.7), 0.1, "frame", sides=7, chamfer=0.0)
        for i, (a, b) in enumerate((((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1)))):
            pa = lambda f, c: (c[0] * (0.95 - 0.25 * f), H + (top - H) * f, c[1] * (0.95 - 0.25 * f))
            t.beam(pa(0.05, a), pa(0.6, b), 0.06, "frame")
            t.beam(pa(0.05, b), pa(0.6, a), 0.06, "frame")
            t.beam(pa(0.62, a), pa(0.62, b), 0.07, "table")
            mid = [(p + q) / 2 for p, q in zip(pa(0.33, a), pa(0.33, b))]
            lash(t, mid, 0.07, 0.05)
        t.box((0.0, top, 0.0), (1.7, 0.12, 1.7), "table", chamfer=0.01)
        railing(t, 0.82, top + 0.06, posts=8, high=0.24)
        lad = Shape("tmp")
        ladder(lad, 0.0, -1.25, -0.92, top - H, 5)
        add_shape(t, lad, (0.0, H, 0.0))                            # the ladder starts on the deck
        r = 0.45
        bowl(t, top + 0.06, r)
        # a woodpile and a tub of arrows on the deck, the store of the hall made visible
        for j in range(3):
            t.cyl((1.6, H + 0.1 + j * 0.13, 1.4 - 0.4), (1.6, H + 0.1 + j * 0.13, 1.4 + 0.3), 0.07, "bark", sides=6, chamfer=0.0)
        tub_of_arrows(t, -1.7, H, 1.6, n=5)
        return top + 0.06 + r * 0.7, r
    # levels 2 and 3: a stone stage on the deck, then a tapering stone tower of eight faces with galleries
    # the sloped stone skirt rising from the walls' top toward the tower, as in the picture
    skirt = 0.45 if level == 2 else 0.6
    a0, a1 = HALF_FOOT - 0.12, 2.35       # half widths at its foot and top, a square frustum built point by point
    sq = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    t.add([(x * a0, H, z * a0) for x, z in sq] + [(x * a1, H + skirt, z * a1) for x, z in sq],
          [(k, (k + 1) % 4, 4 + (k + 1) % 4, 4 + k) for k in range(4)] + [(4, 5, 6, 7)], "cut_stone_dark")
    for k in range(4):              # ribs down the skirt's corners
        a = math.pi / 4 + k * math.pi / 2
        c0, c1 = (HALF_FOOT - 0.12) * math.sqrt(2), 2.35 * math.sqrt(2)
        t.beam((c0 * math.sin(a), H + 0.02, c0 * math.cos(a)), (c1 * math.sin(a), H + skirt, c1 * math.cos(a)), 0.16, "cut_stone")
    H = H + skirt
    stage_h, stage_r = (0.55, 2.2) if level == 2 else (0.75, 2.3)
    t.lathe((0.0, H, 0.0), (0.0, H + stage_h, 0.0), [(0, stage_r), (1, stage_r - 0.2)], "cut_stone", sides=8, smooth=False, angle=math.pi / 8)
    t.lathe((0.0, H + stage_h, 0.0), (0.0, H + stage_h + 0.05, 0.0), [(0, stage_r - 0.15), (1, stage_r - 0.15)], "cut_stone_dark", sides=8, smooth=False, angle=math.pi / 8)
    y0 = H + stage_h + 0.05
    tall, r0, r1 = (2.3, 1.45, 1.15) if level == 2 else (3.6, 1.7, 1.1)
    t.lathe((0.0, y0, 0.0), (0.0, y0 + tall, 0.0), [(0, r0), (1, r1)], "cut_stone", sides=8, smooth=False, angle=math.pi / 8)
    for f in (0.3, 0.62) if level == 3 else (0.45,):      # dark courses round the tower
        rr = r0 + (r1 - r0) * f
        t.lathe((0.0, y0 + tall * f, 0.0), (0.0, y0 + tall * f + 0.05, 0.0), [(0, rr + 0.02), (1, rr + 0.02)], "cut_stone_dark", sides=8, smooth=False, angle=math.pi / 8)
    gallery(t, stage_r - 0.1, y0 + 0.05, posts=16)        # the walk round the tower's foot
    if level == 2:
        windows(t, r0 * 0.93, y0 + 0.75, 4)
        banners(t, r0 * 0.88 + 0.05, y0 + tall * 0.8, 4)
        top = y0 + tall
        gallery(t, r1 + 0.35, top, posts=12)
        r = 0.7
    else:
        windows(t, r0 * 0.95, y0 + 0.8, 8, high=0.34)
        windows(t, (r0 + r1) / 2, y0 + tall * 0.72, 4)
        banners(t, r0 * 0.9 + 0.04, y0 + tall * 0.55, 4)
        gallery(t, (r0 + r1) / 2 + 0.4, y0 + tall * 0.47, posts=14)
        top = y0 + tall
        gallery(t, r1 + 0.45, top, posts=12)
        # timber framing over the top storey, as in the picture
        for k in range(8):
            a = 2 * math.pi * k / 8 + math.pi / 8
            t.beam((r1 * 0.98 * math.sin(a), top - 0.7, r1 * 0.98 * math.cos(a)), (r1 * 1.0 * math.sin(a), top, r1 * 1.0 * math.cos(a)), 0.07, "frame")
        r = 1.05
    t.lathe((0.0, top, 0.0), (0.0, top + 0.12, 0.0), [(0, r1 + 0.1), (1, r1)], "cut_stone_dark", sides=8, smooth=False, angle=math.pi / 8)
    bowl(t, top + 0.12, r)
    return top + 0.12 + r * 0.7, r


def build_base(level):
    t = Shape("hearthfire_frame")
    H = base_shell(t, level)
    fire_y, r = tower(t, level, H)
    shapes, piv, ch = bays(level)
    fl = flames(r)
    shapes = [t, fl] + shapes
    piv.update({"hearthfire_frame": (0.0, 0.0, 0.0), "hearthfire_fire": (0.0, fire_y, 0.0), "hearthfire_flame": (0.0, fire_y, 0.0)})
    return shapes, piv, ch, ["hearthfire_fire"]


def build_main_base(level, export_dir=None):
    shapes, piv, ch, empties = build_base(level)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties=empties)
    if export_dir:
        oak.export(os.path.join(export_dir, "hearthfire_base_%d.glb" % level), obs)
    print("hearthfire_base", level, "tris", tris(obs))
    return obs, piv, ch
