"""The main base (the Hearthfire), fourth round (18 Nov, Yassine through design): one stepped tower that stands on the ground
and narrows as it rises, the fire burning at its very top. Footprint the sim's 6 by 6 tiles. One file a level, the same part
names in all three: hearthfire_base_1.glb, hearthfire_base_2.glb, hearthfire_base_3.glb.

Low, so the player sees what stands behind it (Yassine, playing): the foot is only as tall as a door needs (2.5 m) and the
same size at every level so the doors never move. Each tier above is much narrower than the one under it, so the ground
behind shows past its sides; where two meet there is a timber belt, a short plank apron stepping in, and corner posts
standing proud. Every tier has a lit window on each face (a small door on the south face), two lanterns hanging at opposite
corners.
- Level 1: the foot in boards, one short wooden tier, the fire bowl on its plank deck behind a rail (fire about 4 m).
- Level 2: stone comes in: pale stone panels in warm timber framing on the foot and the tiers, a second tier, the fire on a
  stone pedestal behind a low parapet (fire about 5.8 m).
- Level 3: a third tier strapped in iron, four little pinnacles with pennants at the step under it, and a stone crown with
  merlons round the fire (fire about 7.2 m, under round three's level 2).

Doors: 3 a side, on tiles 0, 2 and 4 of each side counted clockwise, so the building turns into itself a quarter turn (a
pinwheel). Tiles 1, 3 and 5 are solid wall. A doorway is round at the top (an arch); behind it a dark alcove of its own,
1 m deep from the wall's face, the building's short belt running in and ending at the dark back.
Part names, only for the 12 door bays (side n, e, s, w; k 0, 2, 4):
- hearthfire_frame: the foot's corner posts and the timber belt on top of it
- hearthfire_foot_n, _e, _s, _w: one side of the foot each (its walls, arches, alcoves, lanterns), so world's see through
  can fade the sides facing away from the camera (the camera looking north: n, e and w)
- hearthfire_upper: everything above the foot (tiers, aprons, deck or crown, the fire bowl), its own part so world can fade it
  when it hides something behind
- hearthfire_wall_<side><k>: an arched board plug filling the doorway, if world wants the bay shut for good
- hearthfire_bay_<side><k>: the sill and the short belt's frame in the alcove, from the wall's face 1 m inward
- hearthfire_bay_<side><k>_tread: that short belt's moving band (oak_tread, like every belt); items run inward
- hearthfire_door_<side><k>: a plain arched plank door in a slot inside the wall. Its pivot is the bottom middle of the
  opening. Round 4: it slides straight DOWN along its local y into a slot under the sill: closed 0, half way -1.05, open
  -2.1 (DOOR_OPEN). The foot is too low now to swallow it above.
- hearthfire_fire (empty): the middle of the fire bowl, where the fire effect and the light go
- hearthfire_flame: the static flames in the bowl

Bays: on the north side (+z) k runs west to east (x -2.5 to 2.5); east (+x) north to south (z 2.5 to -2.5); south (-z) east to
west (x 2.5 to -2.5); west (-x) south to north (z -2.5 to 2.5). So going round clockwise seen from above.

Run in Blender after build_wood_set.py and build_towers.py (NO_BUILD = True), soft_glow.py for bevels, lanterns and glow.
"""
import math
import os

import bpy

N_BAYS = 6
DOOR_BAYS = (0, 2, 4)           # the tiles of each side with a door, counted clockwise
HALF_FOOT = 3.0                 # the base's half width: 6 tiles of 1 m
FACE = HALF_FOOT - 0.05         # the outer face of the walls
WALL = 0.4                      # the ground floor wall's thickness
OPEN_W, OPEN_H = 0.92, 2.1      # a doorway: a belt is 0.9 wide; 2.1 high at the arch's top is the belt and about 2 m over it
ARCH_R = OPEN_W / 2
SPRING = OPEN_H - ARCH_R        # where the arch starts
DOOR_OPEN = -OPEN_H             # a door slides DOWN this far into a slot under the sill to be open (round 4: the foot is too low to swallow it above)
G = OPEN_H + 0.38               # the foot's height: the doorway, the beam over it, and the timber belt; no more
SLOT = FACE - WALL / 2          # the door's slot, in the middle of the wall
STUB = 1.0                      # the short belt in the alcove, from the wall's outer face inward
BACK = FACE + 0.05 - STUB       # the alcove's back wall (z on the north side)
SIDES = (("n", 0.0), ("e", 90.0), ("s", 180.0), ("w", 270.0))
TA, HA1, HA = 1.7, 0.85, 1.3    # tier A: half width, height at level 1 (short, wood), height from level 2
TB, HB = 1.15, 1.2              # tier B (levels 2 and 3)
TC, HC = 0.75, 1.0              # tier C (level 3)
WOOD = "table"                  # the hall's boards: the wood set's warm orange, not the pale plank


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


def all_sides(t, build):
    """build(s) draws on the north side (+z); copies turned to the four sides go into t."""
    for _, deg in SIDES:
        s = Shape("tmp")
        build(s)
        add_shape(t, turn_shape(s, deg))


def bay_u(k):
    return -2.5 + k


def arch_outline(u, w, spring, n=8):
    """A doorway's outline (x, y): up the left jamb, round the arch, down the right jamb, along the bottom."""
    r = w / 2
    pts = [(u - r, 0.0), (u - r, spring)]
    for i in range(1, n):
        a = math.pi - math.pi * i / n
        pts.append((u + r * math.cos(a), spring + r * math.sin(a)))
    return pts + [(u + r, spring), (u + r, 0.0)]


# ---------------------------------------------------------------- per bay parts, built on the north side then turned

def bay_wall(name, k, level):
    """Upright boards filling a doorway, arch and all, a little back from the face, with a rail across."""
    s = Shape(name)
    u = bay_u(k)
    s.prism(arch_outline(u, OPEN_W + 0.02, SPRING), FACE - WALL + 0.02, FACE - 0.02, WOOD)
    for j in range(1, 4):
        x = u - OPEN_W / 2 + j * OPEN_W / 4
        top = SPRING + math.sqrt(max(0.0, ARCH_R ** 2 - (x - u) ** 2)) - 0.03
        s.box((x, top / 2, FACE - 0.015), (0.02, top, 0.012), "peg", chamfer=0.0)
    s.box((u, OPEN_H * 0.5, FACE - 0.01), (OPEN_W - 0.04, 0.1, 0.03), "frame", chamfer=0.0)
    return s


def bay_fittings(name, k, level):
    """A stone sill in the doorway and the short belt's frame in the alcove, items running inward."""
    s = Shape(name)
    u = bay_u(k)
    s.box((u, 0.015, FACE - WALL / 2), (OPEN_W, 0.03, WALL), "cut_stone_dark", chamfer=0.0)
    zc = FACE + 0.05 - STUB / 2
    if "frame_along" in globals():                 # the high detail belt frame (docs/art/belts/build_belts.py), its joint plate at the face
        f = Shape("tmp")
        frame_along(f, oak.straight(), 1, ends=(True, False), hubs=())
        legs(f, oak.straight(), 0.5)
        f.v = [roty(q, 180.0) for q in f.v]
        add_shape(s, f, (u, 0.0, zc))
        return s
    for sx in (-1.0, 1.0):
        s.box((u + sx * 0.405, oak.TOP, zc), (0.09, 0.1, STUB), "frame", chamfer=0.0)
        for zz in (zc - 0.3, zc + 0.3):
            s.box((u + sx * 0.33, (oak.TOP - 0.05) / 2, zz), (0.06, oak.TOP - 0.05, 0.06), "frame", chamfer=0.0)
    s.box((u, oak.TOP - 0.03, zc), (0.72, 0.04, STUB), "seam", chamfer=0.0)
    return s


def bay_tread(name, k):
    t = oak.tread(name, oak.straight(-STUB / 2, STUB / 2), 1, 0.0, STUB)
    t.v = [roty(p, 180.0) for p in t.v]            # items run inward
    zc = FACE + 0.05 - STUB / 2
    t.v = [(p[0] + bay_u(k), p[1], p[2] + zc) for p in t.v]
    return t


def bay_door(name, level):
    """A plain door of upright planks with a round top, built standing on its pivot (the bottom middle of the doorway, in the
    wall's slot). A little wider than the doorway, so its edges run hidden in the jambs."""
    s = Shape(name)
    w = OPEN_W + 0.06
    s.prism(arch_outline(0.0, w, SPRING), -0.04, 0.04, "peg")
    for j in range(1, 5):                          # the joints between planks, front and back
        x = -w / 2 + j * w / 5
        top = SPRING + math.sqrt(max(0.0, (w / 2) ** 2 - x ** 2)) - 0.03
        for z in (0.041, -0.041):
            s.box((x, top / 2, z), (0.018, top - 0.02, 0.006), "bark", chamfer=0.0)
    return s


def bays(level):
    shapes, piv, ch = [], {}, {}
    for side, deg in SIDES:
        for k in DOOR_BAYS:
            tag = "%s%d" % (side, k)
            shapes.append(turn_shape(bay_wall("hearthfire_wall_" + tag, k, level), deg))
            shapes.append(turn_shape(bay_fittings("hearthfire_bay_" + tag, k, level), deg))
            shapes.append(turn_shape(bay_tread("hearthfire_bay_" + tag + "_tread", k), deg))
            shapes.append(turn_shape(bay_door("hearthfire_door_" + tag, level), deg))
            piv["hearthfire_door_" + tag] = roty((bay_u(k), 0.0, SLOT), deg)
    for s in shapes:
        piv.setdefault(s.name, (0.0, 0.0, 0.0))
    return shapes, piv, ch


# ---------------------------------------------------------------- small pieces

def banner(s, x, y, z, long=0.9, wide=0.34, colour="pot_red", trim="gold"):
    """A banner hanging flat on a north face (+z) from a short pole at height y."""
    s.box((x, y + 0.03, z + 0.05), (wide + 0.12, 0.05, 0.05), "frame", chamfer=0.0)
    s.prism([(x - wide / 2, y), (x + wide / 2, y), (x + wide / 2, y - long), (x, y - long - 0.16), (x - wide / 2, y - long)], z + 0.01, z + 0.03, colour)
    s.box((x, y - 0.1, z + 0.035), (wide, 0.05, 0.008), trim, chamfer=0.0)
    s.lump((x, y - long * 0.5, z + 0.035), 0.07, (1.0, 1.0, 0.15), trim, oak_rng(int(x * 100 + y * 10)))


def oak_rng(seed):
    import random
    return random.Random(seed)


def lit_window(s, x, y, z, w=0.3, h=0.5, frame="frame"):
    """A warm lit window on a north face (+z) with a wooden frame and a sill."""
    s.box((x, y, z + 0.005), (w, h, 0.02), "flame_light", chamfer=0.0)
    for sx in (-1.0, 1.0):
        s.box((x + sx * (w / 2 + 0.03), y, z + 0.02), (0.06, h + 0.06, 0.05), frame, chamfer=0.0)
    s.box((x, y + h / 2 + 0.04, z + 0.025), (w + 0.16, 0.08, 0.06), frame, chamfer=0.0)
    s.box((x, y - h / 2 - 0.04, z + 0.04), (w + 0.12, 0.06, 0.09), "cut_stone_dark", chamfer=0.0)
    s.box((x, y, z + 0.02), (0.035, h, 0.03), frame, chamfer=0.0)


def square_rail(t, half, y, high=0.4, colour="frame", gap=1.0):
    """A plank railing round a square of this half width standing at height y."""
    def side(s):
        n = max(2, int(round(2 * half / gap)))
        for i in range(n + 1):
            x = -half + i * 2 * half / n
            s.box((x, y + high / 2, half), (0.07, high, 0.07), colour, chamfer=0.0)
        s.box((0.0, y + high, half), (2 * half + 0.07, 0.06, 0.09), "table", chamfer=0.0)
        s.box((0.0, y + high * 0.45, half), (2 * half, 0.04, 0.04), "table", chamfer=0.0)
    all_sides(t, side)


def battlements(t, half, y, n, colour="cut_stone", dark="cut_stone_dark", skip_corners=0.0):
    """A low stone parapet round a square with merlons on it."""
    def side(s):
        s.box((0.0, y + 0.2, half - 0.1), (2 * half, 0.4, 0.2), colour, chamfer=0.0)
        s.box((0.0, y + 0.42, half - 0.1), (2 * half + 0.02, 0.05, 0.24), dark, chamfer=0.0)
        for i in range(n):
            x = -half + (i + 0.5) * 2 * half / n
            if abs(x) > half - skip_corners:
                continue
            s.box((x, y + 0.6, half - 0.1), (2 * half / n * 0.5, 0.32, 0.22), colour, chamfer=0.0)
    all_sides(t, side)


def frustum(t, a0, y0, a1, y1, colour):
    """A square frustum, half width a0 at y0 to a1 at y1, closed top and bottom."""
    sq = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    t.add([(x * a0, y0, z * a0) for x, z in sq] + [(x * a1, y1, z * a1) for x, z in sq],
          [(k, (k + 1) % 4, 4 + (k + 1) % 4, 4 + k) for k in range(4)] + [(4, 5, 6, 7), (3, 2, 1, 0)], colour)


def bowl(t, y, r):
    """The fire bowl: an iron dish on a wooden ring with iron straps."""
    t.lathe((0.0, y, 0.0), (0.0, y + r * 0.75, 0.0), [(0, r * 0.45), (0.5, r * 0.85), (1, r)], "iron_dark", sides=10, smooth=False)
    t.lathe((0.0, y + r * 0.72, 0.0), (0.0, y + r * 0.78, 0.0), [(0, r * 0.92), (1, r * 0.92)], "coal", sides=10, smooth=False)
    t.lathe((0.0, y - 0.12, 0.0), (0.0, y + 0.02, 0.0), [(0, r * 0.6), (1, r * 0.6)], "frame", sides=10, smooth=False)
    for k in range(5):
        a = 2 * math.pi * k / 5
        t.beam((r * 0.5 * math.sin(a), y + 0.02, r * 0.5 * math.cos(a)), (r * 1.02 * math.sin(a), y + r * 0.76, r * 1.02 * math.cos(a)), 0.05, "iron")


def flames(r):
    f = Shape("hearthfire_flame")           # built round the fire's middle (its pivot)
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        x, z = r * 0.45 * math.sin(a), r * 0.45 * math.cos(a)
        f.lathe((x, 0.0, z), (x, r * 1.1, z), [(0, r * 0.32), (0.4, r * 0.26), (1, 0)], "flame", sides=6, smooth=False)
    f.lathe((0.0, 0.0, 0.0), (0.0, r * 1.7, 0.0), [(0, r * 0.55), (0.5, r * 0.4), (1, 0)], "flame", sides=7, smooth=False)
    f.lathe((0.0, 0.0, 0.0), (0.0, r * 1.15, 0.0), [(0, r * 0.38), (1, 0)], "flame_light", sides=7, smooth=False)
    return f


# ---------------------------------------------------------------- the foot: the ground floor with the doors (every level)

def stones(s, x0, x1, y0, y1, z, seed, n=5):
    """A few grey blocks showing through a pale plastered panel, on a north face (+z)."""
    r = oak_rng(seed)
    for _ in range(n):
        w, h = r.uniform(0.16, 0.26), r.uniform(0.09, 0.13)
        x, y = r.uniform(x0 + w, x1 - w), r.uniform(y0 + h, y1 - h)
        s.box((x, y, z + 0.008), (w, h, 0.02), "cut_stone", chamfer=0.0)


def ground_floor(t, level):
    """The tower's foot. Solid wall on tiles 1, 3, 5 of each side, arched doorways with their own dark alcoves on tiles 0, 2,
    4, a heavy beam over them, then the wall up to the first timber belt with lit windows. Level 1 is all boards; from
    level 2 the walls are pale stone panels in a timber frame and the arches are ringed in stone; level 3 adds iron."""
    stone = level >= 2
    mat = "sand_cream" if stone else WOOD
    trim = "cut_stone" if stone else "frame"
    def side(s):
        for k in range(N_BAYS):
            u = bay_u(k)
            if k not in DOOR_BAYS:                 # a plain wall tile
                if k == N_BAYS - 1:                # the corner tile: the next side's tile 0 doorway and alcove run behind it,
                    s.box((u, OPEN_H / 2, FACE), (1.0, OPEN_H, 0.03), mat, chamfer=0.0)   # so only a skin
                else:
                    s.box((u, OPEN_H / 2, FACE - WALL / 2), (1.0, OPEN_H, WALL), mat, chamfer=0.0)
                if stone:
                    stones(s, u - 0.5, u + 0.5, 0.1, OPEN_H - 0.1, FACE + 0.003, 31 * k + level, 3)
                else:
                    for j in (-0.25, 0.0, 0.25):
                        s.box((u + j, OPEN_H / 2, FACE + 0.003), (0.02, OPEN_H - 0.05, 0.01), "peg", chamfer=0.0)
                continue
            r, side_w = ARCH_R, (1.0 - OPEN_W) / 2
            for sx in (-1.0, 1.0):                 # the thin jambs, and the wall in the arch's corners
                s.box((u + sx * (0.5 - side_w / 2), OPEN_H / 2, FACE - WALL / 2), (side_w, OPEN_H, WALL), mat, chamfer=0.0)
                arc = [(u + sx * r * math.cos(math.pi / 2 * i / 6), SPRING + r * math.sin(math.pi / 2 * i / 6)) for i in range(7)]
                pts = [(u + sx * 0.5, SPRING)] + arc + [(u + sx * 0.5, OPEN_H + 0.01)]
                if sx > 0:
                    pts = list(reversed(pts))
                s.prism(pts, FACE - WALL, FACE, mat)
            for i in range(9):                     # the arch's ring of blocks on the face
                a = math.pi * (i + 0.5) / 9
                c, n = math.cos(a), math.sin(a)
                s.beam((u + r * c, SPRING + r * n, FACE + 0.02), (u + (r + 0.13) * c, SPRING + (r + 0.13) * n, FACE + 0.02), 0.12, trim)
            for sx in (-1.0, 1.0):                 # the jamb trims down to the ground
                s.box((u + sx * (r + 0.06), SPRING / 2, FACE + 0.02), (0.12, SPRING, 0.05), trim, chamfer=0.0)
                if stone:
                    s.box((u + sx * (r + 0.06), 0.17, FACE + 0.04), (0.16, 0.34, 0.09), "cut_stone_dark", chamfer=0.01)
            # the dark alcove behind the doorway: floor, sides, back, ceiling; the belt runs in and ends at the back
            deep = FACE - WALL - BACK
            mid = (FACE - WALL + BACK) / 2
            s.box((u, 0.012, mid), (0.84, 0.02, deep + 0.02), "coal", chamfer=0.0)
            for sx in (-1.0, 1.0):
                s.box((u + sx * 0.42, OPEN_H / 2, mid), (0.02, OPEN_H, deep + 0.02), "coal_light", chamfer=0.0)
            s.box((u, OPEN_H / 2, BACK - 0.03), (0.86, OPEN_H, 0.06), "coal", chamfer=0.0)
            s.box((u, OPEN_H + 0.03, mid), (0.86, 0.06, deep + 0.02), "coal_light", chamfer=0.0)
        s.box((0.0, OPEN_H + 0.12, FACE - WALL / 2 + 0.02), (2 * HALF_FOOT, 0.24, WALL + 0.04), "frame", chamfer=0.0)   # the beam
        y_lo = OPEN_H + 0.24
        s.box((0.0, (y_lo + G) / 2, FACE - WALL / 2), (2 * HALF_FOOT, G - y_lo, WALL), mat, chamfer=0.0)
        if "lantern" in globals():                 # lanterns on brackets on the wall tiles between the doors (soft_glow.py)
            for k in (1, 3):
                lantern(s, (bay_u(k), 1.55, FACE + 0.22), arm=(0.0, -0.2), size=1.2)
        if level >= 3:                             # iron straps on the beam over the doors
            s.box((0.0, OPEN_H + 0.12, FACE + 0.045), (2 * HALF_FOOT, 0.05, 0.012), "iron_dark", chamfer=0.0)
    walls = []
    for name, deg in SIDES:                        # each side's walls (alcoves included) its own part, for world's see through
        w = Shape("hearthfire_foot_" + name)
        side(w)
        walls.append(turn_shape(w, deg))
    corner_posts(t, FACE + 0.06, 0.0, G, level, feet=True)
    return walls


def corner_posts(t, at, y0, y1, level, feet=False, size=0.24):
    """Heavy timber posts at a tier's four corners, standing a little proud of its top with a cap."""
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x, z = cx * at, cz * at
        t.box((x, (y0 + y1 + 0.3) / 2, z), (size, y1 - y0 + 0.3, size), "peg", chamfer=0.02)
        t.box((x, y1 + 0.33, z), (size + 0.08, 0.07, size + 0.08), "frame", chamfer=0.01)
        if feet:
            t.box((x, y0 + 0.2, z), (size + 0.08, 0.4, size + 0.08), "cut_stone" if level >= 2 else "stone", chamfer=0.03)
        if level >= 3:
            for f in (0.25, 0.6):
                t.box((x, y0 + (y1 - y0) * f, z), (size + 0.03, 0.08, size + 0.03), "iron_dark", chamfer=0.0)


# ---------------------------------------------------------------- where two tiers meet, and the tiers

def collar(t, y, lo, hi, level, up=None):
    """The timber belt round the top of a tier of half width lo, and a short plank apron stepping in to the next tier of
    half width hi; up: the part the apron goes in (the belt stays in t). Returns the height the next tier starts at."""
    up = t if up is None else up
    t.box((0.0, y, 0.0), (2 * lo + 0.22, 0.22, 2 * lo + 0.22), "frame", chamfer=0.0)
    if level >= 3:
        def band(s):
            s.box((0.0, y, lo + 0.115), (2 * lo + 0.22, 0.06, 0.012), "iron_dark", chamfer=0.0)
        all_sides(t, band)
    t.box((0.0, y + 0.115, 0.0), (2 * lo + 0.1, 0.01, 2 * lo + 0.1), "table", chamfer=0.0)    # the plank floor of the step
    n = int(2 * lo / 0.36)
    for j in range(1, n):
        x = -lo + j * 2 * lo / n
        if abs(x) > hi + 0.1:                      # the seams between planks, only where the floor shows
            t.box((x, y + 0.122, 0.0), (0.025, 0.006, 2 * lo + 0.06), "seam", chamfer=0.0)
    frustum(up, hi + 0.16, y + 0.11, hi + 0.03, y + 0.27, "frame")   # a short timber skirt at the next tier's foot
    return y + 0.11


def small_door(s, x, y, z, w=0.36, h=0.6):
    """A small plank door with a little gabled hood, on a north face (+z), standing at height y."""
    s.box((x, y + h / 2, z + 0.01), (w, h, 0.03), "peg", chamfer=0.0)
    for j in (-1, 1):
        s.box((x + j * w / 6, y + h / 2, z + 0.027), (0.012, h - 0.04, 0.006), "bark", chamfer=0.0)
        s.box((x + j * (w / 2 + 0.04), y + h / 2, z + 0.03), (0.08, h + 0.08, 0.06), "frame", chamfer=0.0)
    s.lump((x + w * 0.3, y + h * 0.48, z + 0.04), 0.025, (1.0, 1.0, 0.6), "iron", oak_rng(3))
    s.box((x, y - 0.03, z + 0.08), (w + 0.2, 0.06, 0.16), "cut_stone_dark", chamfer=0.0)
    top = y + h + 0.06
    s.prism([(x - w / 2 - 0.12, top), (x + w / 2 + 0.12, top), (x, top + 0.2)], z + 0.02, z + 0.16, "table")


def tier(t, y0, half, high, level, stone, index, door=True, iron=False):
    """One tier of the tower: a square body of boards (wood) or pale stone panels in a timber frame, rails at its foot and
    head, uprights and braces, a lit window on each face and a small door on the south face, corner posts proud of the
    top, two lanterns hanging at opposite corners. Returns its top."""
    y1 = y0 + high
    mat = "sand_cream" if stone else WOOD
    t.box((0.0, y0 + high / 2, 0.0), (2 * half, high, 2 * half), mat, chamfer=0.0)
    def side(s, deg):
        f = half
        s.box((0.0, y0 + 0.21, f + 0.02), (2 * half, 0.08, 0.05), "frame", chamfer=0.0)
        s.box((0.0, y1 - 0.06, f + 0.02), (2 * half, 0.12, 0.05), "frame", chamfer=0.0)
        if half >= 1.5 and high >= 1.0:
            for x in (-half * 0.5, half * 0.5):
                s.box((x, (y0 + y1) / 2 + 0.15, f + 0.02), (0.1, high - 0.3, 0.05), "frame", chamfer=0.0)
            for sx in (-1.0, 1.0):
                s.beam((sx * half * 0.95, y0 + 0.3, f + 0.02), (sx * half * 0.55, y1 - 0.12, f + 0.02), 0.06, "frame")
        if stone:
            stones(s, -half, half, y0 + 0.3, y1 - 0.12, f, int(half * 100) + int(deg) + index, 4 if half > 1.5 else 3)
        else:
            n = max(3, int((high - 0.5) / 0.22))
            for j in range(1, n):
                s.box((0.0, y0 + 0.41 + j * (high - 0.53) / n, f + 0.003), (2 * half - 0.05, 0.02, 0.01), "peg", chamfer=0.0)
        if iron:                                   # iron bands with rivets
            for y in (y0 + 0.62, y1 - 0.3):
                s.box((0.0, y, f + 0.02), (2 * half + 0.04, 0.08, 0.03), "iron_dark", chamfer=0.0)
                for i in range(5):
                    s.lump((-half + 0.2 + i * (2 * half - 0.4) / 4, y, f + 0.04), 0.022, (1.0, 1.0, 0.6), "iron", oak_rng(i))
        if door and deg == 180.0:
            small_door(s, 0.0, y0 + 0.3, f, h=min(0.6, high - 0.62))
        else:
            lit_window(s, 0.0, y0 + 0.3 + (high - 0.42) * 0.5, f + 0.01, 0.24, min(0.42, high * 0.32))
    for _, deg in SIDES:
        s = Shape("tmp")
        side(s, deg)
        add_shape(t, turn_shape(s, deg))
    corner_posts(t, half + 0.02, y0, y1, level, size=0.2)
    if "lantern" in globals():
        pairs = ((-1, -1), (1, 1)) if index % 2 == 0 else ((1, -1), (-1, 1))
        for cx, cz in pairs:
            lantern(t, (cx * (half + 0.26), y1 - 0.32, cz * (half + 0.26)), arm=(-cx * 0.18, -cz * 0.18), size=1.0)
    return y1


# ---------------------------------------------------------------- the tops, per level

def top_deck(t, y, half, kind):
    """The flat top of the highest tier: planks with a rail (wood) or flagstones with a low parapet (stone)."""
    t.box((0.0, y + 0.06, 0.0), (2 * half + 0.22, 0.12, 2 * half + 0.22), "table" if kind == "wood" else "cut_stone_dark", chamfer=0.0)
    if kind == "wood":
        for j in range(-3, 4):
            t.box((j * half / 3.5, y + 0.125, 0.0), (0.02, 0.01, 2 * half), "seam", chamfer=0.0)
        square_rail(t, half + 0.08, y + 0.12, high=0.34, gap=0.6)
    else:
        oak.flagstones(t, 0.0, 0.0, 2 * half - 0.2, 2 * half - 0.2, y + 0.12, 0.03, 4, 4)
        battlements(t, half + 0.1, y + 0.1, 5)
    return y + 0.12


def pinnacle(t, x, z, y0, k=0.7):
    """A small stone pinnacle with a pointed clay roof, an iron spike and a little pennant."""
    t.box((x, y0 + 0.4 * k, z), (0.3 * k, 0.8 * k, 0.3 * k), "cut_stone", chamfer=0.015)
    t.box((x, y0 + 0.83 * k, z), (0.38 * k, 0.07 * k, 0.38 * k), "cut_stone_dark", chamfer=0.008)
    t.lathe((x, y0 + 0.86 * k, z), (x, y0 + 1.5 * k, z), [(0, 0.26 * k), (1, 0)], "clay_dark", sides=4, smooth=False, angle=0.785)
    t.cyl((x, y0 + 1.4 * k, z), (x, y0 + 1.95 * k, z), 0.02, "iron_dark", sides=4, chamfer=0.0)
    t.prism([(x, y0 + 1.93 * k), (x + 0.32 * k, y0 + 1.85 * k), (x, y0 + 1.75 * k)], z - 0.01, z + 0.01, "pot_red")
    t.box((x, y0 + 0.5 * k, z), (0.31 * k, 0.12 * k, 0.31 * k), "flame_light", chamfer=0.0)          # a lit slit band


def crown(t, y, r):
    """Level 3's crown round the fire: a round stone drum with merlons capped in timber, an iron hoop, and the bowl in it.
    Returns the height the bowl stands on."""
    t.lathe((0.0, y, 0.0), (0.0, y + 0.55, 0.0), [(0, r + 0.32), (0.3, r + 0.22), (1, r + 0.22)], "cut_stone", sides=12, smooth=False)
    t.lathe((0.0, y + 0.55, 0.0), (0.0, y + 0.66, 0.0), [(0, r + 0.3), (1, r + 0.3)], "frame", sides=12, smooth=False)
    t.lathe((0.0, y + 0.36, 0.0), (0.0, y + 0.44, 0.0), [(0, r + 0.25), (1, r + 0.25)], "iron_dark", sides=12, smooth=False)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        x, z = (r + 0.18) * math.sin(a), (r + 0.18) * math.cos(a)
        t.box((x, y + 0.86, z), (0.24, 0.4, 0.2), "cut_stone", chamfer=0.02, turn=a)
        t.box((x, y + 1.09, z), (0.3, 0.06, 0.26), "table", chamfer=0.01, turn=a)
    return y + 0.5


def build_base(level):
    """Two parts besides the doors: hearthfire_frame is the foot (the ground floor and its timber belt), hearthfire_upper is
    everything above it (the tiers, the aprons, the deck, the crown and the fire bowl), so world can fade it alone when it
    hides something behind."""
    t = Shape("hearthfire_frame")
    up = Shape("hearthfire_upper")
    walls = ground_floor(t, level)
    y = collar(t, G, FACE + 0.06, TA, level, up)
    if level == 1:                                 # the foot and one short wooden tier with the fire on its deck
        y = tier(up, y, TA, HA1, level, False, 0, door=False)
        y = top_deck(up, y, TA, "wood")
        up.lathe((0.0, y, 0.0), (0.0, y + 0.1, 0.0), [(0, 0.55), (1, 0.5)], "frame", sides=8, smooth=False)
        top, r = y + 0.1, 0.5
    else:
        y = tier(up, y, TA, HA, level, True, 0)
        y = collar(up, y, TA, TB, level)
        y = tier(up, y, TB, HB, level, True, 1, door=False, iron=level >= 3)
        if level == 2:                             # the fire on a stone pedestal behind a low parapet
            y = top_deck(up, y, TB, "stone")
            up.lathe((0.0, y, 0.0), (0.0, y + 0.25, 0.0), [(0, 0.72), (0.25, 0.62), (1, 0.58)], "cut_stone", sides=8, smooth=False, angle=math.pi / 8)
            top, r = y + 0.25, 0.6
        else:                                      # a third tier, iron strapped, pinnacles at the step, the crown on top
            y = collar(up, y, TB, TC, level)
            for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                pinnacle(up, cx * (TB - 0.1), cz * (TB - 0.1), y + 0.1)
            y = tier(up, y, TC, HC, level, True, 2, door=False, iron=True)
            up.box((0.0, y + 0.06, 0.0), (2 * TC + 0.24, 0.12, 2 * TC + 0.24), "cut_stone_dark", chamfer=0.0)
            r = 0.55
            top = crown(up, y + 0.12, r)
    bowl(up, top, r)
    fire_y = top + r * 0.7
    shapes, piv, ch = bays(level)
    fl = flames(r)
    shapes = [t, up, fl] + walls + shapes
    for w in walls:
        piv[w.name] = (0.0, 0.0, 0.0)
    piv.update({"hearthfire_frame": (0.0, 0.0, 0.0), "hearthfire_upper": (0.0, 0.0, 0.0),
                "hearthfire_fire": (0.0, fire_y, 0.0), "hearthfire_flame": (0.0, fire_y, 0.0)})
    return shapes, piv, ch, ["hearthfire_fire"]


def build_main_base(level, export_dir=None):
    shapes, piv, ch, empties = build_base(level)
    obs = assemble(shapes, bpy.data.materials["oak"], piv, ch, empties=empties)
    if export_dir:
        oak.export(os.path.join(export_dir, "hearthfire_base_%d.glb" % level), obs)
    print("hearthfire_base", level, "tris", tris(obs), "fire y", round(piv["hearthfire_fire"][1], 2))
    return obs, piv, ch
