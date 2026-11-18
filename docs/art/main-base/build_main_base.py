"""The main base (the Hearthfire), second round (18 Nov, Yassine through design): one family growing a storey a level, the fire
bowl burning on top at every level. Footprint the sim's 6 by 6 tiles. One file a level, the same part names in all three:
hearthfire_base_1.glb, hearthfire_base_2.glb, hearthfire_base_3.glb.

- Level 1: a small WOODEN tower: a tall timber hall (the ground floor with the doors), a plank deck with a railing on its
  roof, a small timber tower on the deck carrying the fire bowl.
- Level 2: the same plus one storey of stone and wood: a stone foot with a half timbered storey over it, lit windows,
  banners, battlements round its roof, the fire on a stone pedestal. The deck round it is a walkway.
- Level 3: the same plus another storey of stone, wood and iron: iron strapped stone, a tiled roof, four small turrets with
  pointed roofs and pennants at the corners like a castle, the fire on the roof's flat top.

The ground floor is tall on purpose: a door opening shows the belt and 2 m of height above it, so the belt inside reads
from the game's camera. Every side has 6 bays, one per tile. A bay is either a door or plain wall; world shows one set.
Part names (side n, e, s, w; k 0 to 5):
- hearthfire_frame: everything that does not change
- hearthfire_wall_<side><k>: the boards that fill the bay when it is not a door
- hearthfire_bay_<side><k>: a door bay's fittings: the sill and the short belt frame behind the door (part of the building,
  from the wall's face 2 m inward; its outer end meets the player's belt)
- hearthfire_bay_<side><k>_tread: that short belt's moving band (oak_tread, like every belt); items run inward
- hearthfire_door_<side><k>: a plain plank door in a slot inside the wall. Its pivot is the bottom middle of the opening.
  It slides straight up along its local y: closed +0, half way +1.05, open +2.1 (DOOR_OPEN), where the wall above hides it.
- hearthfire_fire (empty): the middle of the fire bowl, where the fire effect and the light go
- hearthfire_flame: the static flames in the bowl

Bays: on the north side (+z) k runs west to east (x -2.5 to 2.5); east (+x) north to south (z 2.5 to -2.5); south (-z) east to
west (x 2.5 to -2.5); west (-x) south to north (z -2.5 to 2.5). So going round clockwise seen from above.

Run in Blender after build_wood_set.py and build_towers.py (NO_BUILD = True).
"""
import math
import os

import bpy

N_BAYS = 6
HALF_FOOT = 3.0                 # the base's half width: 6 tiles of 1 m
FACE = HALF_FOOT - 0.05         # the outer face of the walls
WALL = 0.4                      # the ground floor wall's thickness
OPEN_W, OPEN_H = 0.92, 2.1      # a door opening: a belt is 0.9 wide; 2.1 high is the belt and about 2 m over it
DOOR_OPEN = OPEN_H              # how far a door slides up to be open
G = OPEN_H + 2.4                # the ground floor's height: the wall over the openings is tall enough to swallow an open door
SLOT = FACE - WALL / 2          # the door's slot, in the middle of the wall
STUB = 2.0                      # the short belt behind the door, from the wall's outer face inward (two tiles, so it reads inside)
SIDES = (("n", 0.0), ("e", 90.0), ("s", 180.0), ("w", 270.0))
S2, H2 = 2.2, 2.6               # storey 2: half width, height (levels 2 and 3)
S3, H3 = 1.45, 2.2              # storey 3: half width, height (level 3)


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


# ---------------------------------------------------------------- per bay parts, built on the north side then turned

def bay_wall(name, k, level):
    """Upright boards filling a bay's opening, a little back from the face, with a rail across."""
    s = Shape(name)
    u = bay_u(k)
    s.box((u, OPEN_H / 2, FACE - WALL / 2 - 0.02), (OPEN_W + 0.02, OPEN_H, WALL - 0.04), "plank", chamfer=0.0)
    for j in range(1, 4):
        s.box((u - OPEN_W / 2 + j * OPEN_W / 4, OPEN_H / 2, FACE - 0.035), (0.02, OPEN_H - 0.04, 0.012), "seam", chamfer=0.0)
    s.box((u, OPEN_H * 0.55, FACE - 0.025), (OPEN_W - 0.04, 0.1, 0.03), "frame", chamfer=0.0)
    return s


def bay_fittings(name, k, level):
    """A stone sill in the opening and the short belt's frame behind it, items running inward."""
    s = Shape(name)
    u = bay_u(k)
    s.box((u, 0.015, FACE - WALL / 2), (OPEN_W, 0.03, WALL), "cut_stone_dark", chamfer=0.0)
    zc = FACE + 0.05 - STUB / 2
    for sx in (-1.0, 1.0):
        s.box((u + sx * 0.405, oak.TOP, zc), (0.09, 0.1, STUB), "frame", chamfer=0.0)
        for zz in (zc - 0.75, zc, zc + 0.75):
            s.box((u + sx * 0.33, (oak.TOP - 0.05) / 2, zz), (0.06, oak.TOP - 0.05, 0.06), "frame", chamfer=0.0)
    s.box((u, oak.TOP - 0.03, zc), (0.72, 0.04, STUB), "seam", chamfer=0.0)
    return s


def bay_tread(name, k):
    t = oak.tread(name, oak.straight(-STUB / 2, STUB / 2), 2, 0.0, STUB)
    t.v = [roty(p, 180.0) for p in t.v]            # items run inward
    zc = FACE + 0.05 - STUB / 2
    t.v = [(p[0] + bay_u(k), p[1], p[2] + zc) for p in t.v]
    return t


def bay_door(name, level):
    """A plain door of upright planks, built standing on its pivot (the bottom middle of the opening, in the wall's slot)."""
    s = Shape(name)
    colour = "peg"                                 # dark, so a shut door stands out from the pale boards of a plain bay
    w = OPEN_W + 0.06                              # a little wider than the opening, its edges run in the jambs
    s.box((0.0, OPEN_H / 2, 0.0), (w, OPEN_H, 0.08), colour, chamfer=0.0)
    for j in range(1, 5):                          # the joints between planks, front and back
        for z in (0.041, -0.041):
            s.box((-w / 2 + j * w / 5, OPEN_H / 2, z), (0.018, OPEN_H - 0.02, 0.006), "bark", chamfer=0.0)
    return s


def bays(level):
    shapes, piv, ch = [], {}, {}
    for side, deg in SIDES:
        for k in range(N_BAYS):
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


# ---------------------------------------------------------------- the ground floor: a tall timber hall (every level)

def ground_floor(t, level):
    """Posts between the openings, a heavy beam over them, the plank wall up to the deck with lit windows, the dark hall
    inside with a warm back wall, the deck on top. Level 2 sets the posts on stone feet; level 3 adds iron straps."""
    t.box((0.0, 0.01, 0.0), (2 * HALF_FOOT - 0.1, 0.02, 2 * HALF_FOOT - 0.1), "clay", chamfer=0.0)   # the hall's floor, warm in the firelight
    def side(s):
        for k in range(N_BAYS + 1):                # the posts at the bay edges, through the wall
            u = -HALF_FOOT + k
            w = 1.0 - OPEN_W
            uc = u + (w / 2 if k == 0 else -w / 2 if k == N_BAYS else 0.0)
            s.box((uc, OPEN_H / 2, FACE - WALL / 2), (w, OPEN_H, WALL), "frame", chamfer=0.0)
            if level >= 2 and 0 < k < N_BAYS:      # a stone foot under the post, outside the slot
                s.box((u, 0.17, FACE + 0.02), (0.14, 0.34, 0.1), "cut_stone", chamfer=0.01)
        s.box((0.0, OPEN_H + 0.12, FACE - WALL / 2 + 0.02), (2 * HALF_FOOT, 0.24, WALL + 0.04), "frame", chamfer=0.0)   # the beam
        s.box((0.0, (OPEN_H + 0.24 + G) / 2, FACE - WALL / 2), (2 * HALF_FOOT, G - OPEN_H - 0.24, WALL), "plank", chamfer=0.0)
        for j in range(1, 8):                      # the board joints of the wall above
            s.box((0.0, OPEN_H + 0.24 + j * (G - OPEN_H - 0.24) / 8, FACE + 0.003), (2 * HALF_FOOT - 0.1, 0.02, 0.01), "seam", chamfer=0.0)
        for x in (-2.0, 0.0, 2.0):                 # upright timbers in the wall above, between windows
            s.box((x, (OPEN_H + G) / 2 + 0.1, FACE + 0.02), (0.12, G - OPEN_H - 0.25, 0.05), "frame", chamfer=0.0)
        for x in (-1.0, 1.0):
            lit_window(s, x, OPEN_H + 1.25, FACE + 0.01, 0.4, 0.6)
        for x in (-2.5, 2.5):
            banner(s, x, G - 0.25, FACE + 0.02, long=1.1, colour="pot_red")
        s.box((0.0, G - 0.06, FACE + 0.02), (2 * HALF_FOOT + 0.1, 0.12, 0.1), "frame", chamfer=0.0)   # the eaves beam
        if level >= 3:                             # iron straps: on the eaves beam and the corners
            s.box((0.0, G - 0.06, FACE + 0.075), (2 * HALF_FOOT + 0.1, 0.05, 0.012), "iron_dark", chamfer=0.0)
            s.box((0.0, OPEN_H + 0.12, FACE + 0.045), (2 * HALF_FOOT, 0.05, 0.012), "iron_dark", chamfer=0.0)
        # inside: the warm lit hall wall behind the openings, so a doorway is bright with the belt dark against it
        s.box((0.0, OPEN_H / 2, FACE - STUB - 0.3), (2 * (FACE - STUB - 0.3), OPEN_H, 0.06), "flame_light", chamfer=0.0)
    all_sides(t, side)
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):   # corner posts, just outside the bays
        x, z = cx * (FACE + 0.06), cz * (FACE + 0.06)
        t.box((x, G / 2, z), (0.22, G + 0.1, 0.22), "peg", chamfer=0.02)
        t.box((x, 0.2, z), (0.3, 0.4, 0.3), "cut_stone" if level >= 2 else "stone", chamfer=0.03)
        if level >= 3:
            for y in (1.2, 2.6, 4.0):
                t.box((x, y, z), (0.25, 0.08, 0.25), "iron_dark", chamfer=0.0)
    # the deck on the hall: a plank floor and its railing; above level 1 this is the walkway round storey 2
    t.box((0.0, G + 0.06, 0.0), (2 * HALF_FOOT + 0.12, 0.12, 2 * HALF_FOOT + 0.12), "table", chamfer=0.0)
    for j in range(-5, 6):
        t.box((j * 0.5, G + 0.125, 0.0), (0.02, 0.01, 2 * HALF_FOOT), "seam", chamfer=0.0)
    square_rail(t, HALF_FOOT - 0.02, G + 0.12)


# ---------------------------------------------------------------- what stands on the deck, per level

def wood_tower(t, y0):
    """Level 1: a small timber tower on the deck, four leaning posts with braces, a platform, a ladder. Returns its top."""
    top = y0 + 2.0
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        t.cyl((cx * 1.0, y0, cz * 1.0), (cx * 0.75, top, cz * 0.75), 0.11, "frame", sides=7, chamfer=0.0)
    for a, b in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
        pa = lambda f, c: (c[0] * (1.0 - 0.25 * f), y0 + (top - y0) * f, c[1] * (1.0 - 0.25 * f))
        t.beam(pa(0.05, a), pa(0.65, b), 0.06, "frame")
        t.beam(pa(0.05, b), pa(0.65, a), 0.06, "frame")
        t.beam(pa(0.67, a), pa(0.67, b), 0.07, "table")
        lash(t, [(p + q) / 2 for p, q in zip(pa(0.35, a), pa(0.35, b))], 0.07, 0.05)
    t.box((0.0, top, 0.0), (1.8, 0.12, 1.8), "table", chamfer=0.01)
    square_rail(t, 0.86, top + 0.06, high=0.28)
    lad = Shape("tmp")
    ladder(lad, 0.0, -1.35, -0.95, top - y0, 6)
    add_shape(t, lad, (0.0, y0, 0.0))
    for j in range(3):                          # a woodpile and a tub of arrows on the deck
        t.cyl((2.2, y0 + 0.1 + j * 0.13, 1.6), (2.2, y0 + 0.1 + j * 0.13, 2.4), 0.07, "bark", sides=6, chamfer=0.0)
    tub_of_arrows(t, -2.2, y0, 2.2, n=5)
    return top + 0.06


def storey_two(t, y0):
    """Levels 2 and 3: a stone foot, a half timbered storey over it, lit windows, banners, battlements round its roof.
    Returns its roof's height."""
    y1 = y0 + H2
    t.box((0.0, y0 + 0.5, 0.0), (2 * S2 + 0.08, 1.0, 2 * S2 + 0.08), "cut_stone", chamfer=0.02)
    t.box((0.0, y0 + 1.0 + (H2 - 1.0) / 2, 0.0), (2 * S2, H2 - 1.0, 2 * S2), "sand_cream", chamfer=0.0)
    def side(s):
        for j in range(4):                      # courses in the stone foot
            s.box((0.0, y0 + 0.12 + j * 0.25, S2 + 0.045), (2 * S2, 0.02, 0.01), "cut_stone_dark", chamfer=0.0)
        s.box((0.0, y0 + 1.04, S2 + 0.02), (2 * S2 + 0.1, 0.1, 0.06), "frame", chamfer=0.0)   # the sill beam
        s.box((0.0, y1 - 0.06, S2 + 0.02), (2 * S2 + 0.1, 0.12, 0.06), "frame", chamfer=0.0)  # the head beam
        n = 6
        for i in range(n + 1):                  # posts, and braces in the outer panels
            x = -S2 + i * 2 * S2 / n
            s.box((x, (y0 + 1.0 + y1) / 2, S2 + 0.02), (0.1, H2 - 1.0, 0.05), "frame", chamfer=0.0)
        for i in (0, n - 1):
            xa, xb = -S2 + i * 2 * S2 / n, -S2 + (i + 1) * 2 * S2 / n
            s.beam((xa, y0 + 1.1, S2 + 0.02), (xb, y1 - 0.12, S2 + 0.02), 0.06, "frame")
            s.beam((xb, y0 + 1.1, S2 + 0.02), (xa, y1 - 0.12, S2 + 0.02), 0.06, "frame")
        for x in (-S2 + 2 * S2 / n * 1.5, -S2 + 2 * S2 / n * 4.5):
            lit_window(s, x, y0 + 1.85, S2 + 0.02, 0.32, 0.55)
        banner(s, 0.0, y1 - 0.15, S2 + 0.03, long=1.0, colour="pot_teal", trim="gold")
    all_sides(t, side)
    t.box((0.0, y1 + 0.07, 0.0), (2 * S2 + 0.22, 0.14, 2 * S2 + 0.22), "cut_stone_dark", chamfer=0.0)   # the cornice
    t.box((0.0, y1 + 0.15, 0.0), (2 * S2, 0.03, 2 * S2), "cut_stone", chamfer=0.0)
    return y1 + 0.14


def storey_three(t, y0):
    """Level 3: iron strapped stone, arched lit windows, a tiled hipped roof whose flat top carries the fire. Returns the
    height the bowl stands on."""
    y1 = y0 + H3
    t.box((0.0, y0 + H3 / 2, 0.0), (2 * S3, H3, 2 * S3), "cut_stone", chamfer=0.0)
    def side(s):
        for j in range(1, 7):
            s.box((0.0, y0 + j * H3 / 7, S3 + 0.005), (2 * S3, 0.02, 0.01), "cut_stone_dark", chamfer=0.0)
        for y in (y0 + 0.3, y0 + H3 - 0.25):    # iron bands with rivets
            s.box((0.0, y, S3 + 0.02), (2 * S3 + 0.06, 0.1, 0.04), "iron_dark", chamfer=0.0)
            for i in range(7):
                s.lump((-S3 + 0.2 + i * (2 * S3 - 0.4) / 6, y, S3 + 0.045), 0.025, (1.0, 1.0, 0.6), "iron", oak_rng(i))
        lit_window(s, 0.0, y0 + 1.2, S3 + 0.01, 0.34, 0.7, frame="peg")
        s.lathe((0.0, y0 + 1.55, S3 + 0.03), (0.0, y0 + 1.55, S3 + 0.07), [(0, 0.23), (1, 0.23)], "peg", sides=8, smooth=False)   # the arch
    all_sides(t, side)
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):   # iron corner straps
        t.box((cx * S3, y0 + H3 / 2, cz * S3), (0.12, H3, 0.12), "iron_dark", chamfer=0.0)
    # the hipped roof: tiles of clay, iron ridges on the hips, eaves on timber
    t.box((0.0, y1 + 0.05, 0.0), (2 * S3 + 0.5, 0.1, 2 * S3 + 0.5), "frame", chamfer=0.0)
    ra, rb, rh = S3 + 0.32, 0.55, 1.3
    frustum(t, ra, y1 + 0.1, rb, y1 + 0.1 + rh, "clay_dark")
    for j in range(1, 5):                     # rows of tiles: thin steps on the slope
        f = j / 5
        a = ra + (rb - ra) * f
        frustum(t, a + 0.025, y1 + 0.1 + rh * f - 0.06, a, y1 + 0.1 + rh * f, "clay")
    for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        t.beam((cx * ra, y1 + 0.12, cz * ra), (cx * rb, y1 + 0.12 + rh, cz * rb), 0.07, "iron_dark")
    top = y1 + 0.1 + rh
    t.box((0.0, top + 0.06, 0.0), (2 * rb + 0.12, 0.12, 2 * rb + 0.12), "cut_stone_dark", chamfer=0.0)
    return top + 0.12


def turret(t, x, z, y0, r=0.4, high=2.1):
    """A small round turret with a pointed tiled roof, an iron spike and a pennant."""
    t.lathe((x, y0, z), (x, y0 + high, z), [(0, r + 0.04), (0.15, r), (1, r)], "cut_stone", sides=8, smooth=False)
    t.lathe((x, y0 + high, z), (x, y0 + high + 0.1, z), [(0, r + 0.08), (1, r + 0.08)], "cut_stone_dark", sides=8, smooth=False)
    t.lathe((x, y0 + high + 0.1, z), (x, y0 + high + 1.0, z), [(0, r + 0.14), (0.5, r * 0.55), (1, 0)], "clay_dark", sides=8, smooth=False)
    t.cyl((x, y0 + high + 0.9, z), (x, y0 + high + 1.5, z), 0.025, "iron_dark", sides=4, chamfer=0.0)
    t.prism([(x, y0 + high + 1.48), (x + 0.42, y0 + high + 1.38), (x, y0 + high + 1.26)], z - 0.01, z + 0.01, "pot_red")
    for a in (0.0, math.pi / 2, math.pi, 1.5 * math.pi):   # slit windows, lit
        t.box((x + (r + 0.005) * math.sin(a), y0 + high * 0.6, z + (r + 0.005) * math.cos(a)), (0.08, 0.3, 0.08), "flame_light", chamfer=0.0, turn=a)


def build_base(level):
    t = Shape("hearthfire_frame")
    ground_floor(t, level)
    y = G + 0.12
    if level == 1:
        top = wood_tower(t, y)
        r = 0.5
    else:
        y = storey_two(t, y)
        oak.flagstones(t, 0.0, 0.0, 2 * S2 - 0.3, 2 * S2 - 0.3, y + 0.04, 0.03, 5, 5)
        if level == 2:
            battlements(t, S2 + 0.02, y, 7)
            t.lathe((0.0, y, 0.0), (0.0, y + 0.55, 0.0), [(0, 0.85), (0.2, 0.75), (1, 0.7)], "cut_stone", sides=8, smooth=False, angle=math.pi / 8)
            top = y + 0.55
            r = 0.7
        else:
            battlements(t, S2 + 0.02, y, 7, skip_corners=0.6)
            for cx, cz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                turret(t, cx * (S2 - 0.3), cz * (S2 - 0.3), y)
            top = storey_three(t, y)
            r = 0.8
    bowl(t, top, r)
    fire_y = top + r * 0.7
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
    print("hearthfire_base", level, "tris", tris(obs), "fire y", round(piv["hearthfire_fire"][1], 2))
    return obs, piv, ch
