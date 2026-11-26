"""The barracks, 3 by 3 tiles (3 m a side), in the oak family (card step-models, 26 Nov); until then it was the KayKit blue hex
model. It has no upgrade step (his words on FTT-021, 26 Nov: forget about upgrading the barrack), so one model only; the stone
step it had is in retired/barracks-stone-step.

A log hall on the north half (log walls, a board roof, a door and two lit windows facing south), a training yard in front
(a straw dummy with a target, a spear rack) and a flag pole with a red banner at the hall's east end.

One part only, barracks_frame; nothing moves (soldiers are drawn by the game). South is -z, the camera.
Run in Blender after build_wood_set.py, soft_glow.py, build_towers.py, build_levels.py, build_missiles.py, build_arrow_tower.py,
build_plank.py and build_building_steps.py (NO_BUILD = True; the step kit's slab is used).
barracks_headless.py writes barracks.glb and the pictures.
"""
import random

NAME = "barracks"
HX, Z0, Z1 = 1.3, 0.05, 1.25        # the hall: x from -HX to HX, z from Z0 (its south face) to Z1
WALL, RIDGE = 0.92, 1.62            # wall top and roof ridge
MID = (Z0 + Z1) / 2


def log_walls(s):
    """Walls of round logs laid along their side, the ends crossing at the corners."""
    n = 6
    r = WALL / n / 2
    for k in range(n):
        y = r + k * 2 * r
        c = "bark" if k % 2 else "frame"
        for z in (Z0, Z1):
            s.cyl((-HX - 0.08, y, z), (HX + 0.08, y, z), r, c, sides=8, chamfer=0.0)
        for x in (-HX, HX):
            s.cyl((x, y + r * 0.5, Z0 - 0.08), (x, y + r * 0.5, Z1 + 0.08), r, "frame" if k % 2 else "bark", sides=8, chamfer=0.0)


def gables(s):
    """The two log triangles under the roof at the east and west ends."""
    for x in (-HX, HX):
        for k in range(4):
            y0 = WALL + k * 0.17
            f = 1 - (k + 0.5) / 4.4
            half = (Z1 - Z0) / 2 * f
            s.cyl((x, y0 + 0.08, MID - half), (x, y0 + 0.08, MID + half), 0.085, "frame" if k % 2 else "bark", sides=8, chamfer=0.0)


def roof(s):
    """Two roof halves of rough boards (bark and frame in turn) from the ridge (along x) down past the walls."""
    x0, x1 = -HX - 0.18, HX + 0.18
    eave = WALL - 0.08
    for z_out in (Z0 - 0.22, Z1 + 0.22):
        hi, lo = (RIDGE, MID), (eave, z_out)
        n = round((x1 - x0) / 0.26)
        w = (x1 - x0) / n
        for k in range(n):
            x = x0 + (k + 0.5) * w
            slab(s, (x, hi[0], hi[1]), (x, lo[0], lo[1]), w - 0.02, 0.05, "frame" if k % 2 else "bark")
    s.box((0.0, RIDGE + 0.03, MID), (x1 - x0 + 0.04, 0.08, 0.14), "peg", chamfer=0.01)


def front(s):
    """The door in the middle of the south face and a lit window on each side of it."""
    z = Z0 - 0.1
    s.box((0.0, 0.36, z), (0.42, 0.72, 0.05), "peg", chamfer=0.01)
    for y in (0.2, 0.52):
        s.box((0.0, y, z - 0.03), (0.46, 0.05, 0.02), "frame", chamfer=0.0)
    s.box((0.0, 0.76, z - 0.01), (0.56, 0.08, 0.08), "frame", chamfer=0.0)
    for x in (-0.75, 0.75):
        s.box((x, 0.56, z + 0.02), (0.28, 0.3, 0.02), "flame_light", chamfer=0.0)
        s.box((x, 0.56, z - 0.005), (0.03, 0.3, 0.03), "frame", chamfer=0.0)
        s.box((x, 0.38, z - 0.02), (0.36, 0.05, 0.07), "frame", chamfer=0.0)
        s.box((x, 0.73, z - 0.01), (0.36, 0.05, 0.05), "frame", chamfer=0.0)


def dummy(s, x, z):
    """A straw training dummy on a post, a round target on its chest."""
    s.cyl((x, 0.0, z), (x, 1.0, z), 0.04, "frame", sides=6, chamfer=0.0)
    s.cyl((x - 0.28, 0.78, z), (x + 0.28, 0.78, z), 0.03, "frame", sides=6, chamfer=0.0)
    s.lump((x, 0.62, z), 0.17, (0.9, 1.4, 0.8), "straw", random.Random(5))
    s.lump((x, 0.98, z), 0.1, (1.0, 1.0, 1.0), "straw", random.Random(7))
    for r, c, dz in ((0.13, "pot_red", 0.0), (0.09, "silver", 0.01), (0.045, "pot_red", 0.02)):
        s.cyl((x, 0.62, z - 0.13 - dz), (x, 0.62, z - 0.14 - dz), r, c, sides=12, chamfer=0.0)


def spear_rack(s, x, z):
    """Two posts, a rail, four spears leaning on it with iron heads."""
    for dx in (-0.3, 0.3):
        s.cyl((x + dx, 0.0, z), (x + dx, 0.62, z), 0.035, "frame", sides=6, chamfer=0.0)
    s.cyl((x - 0.36, 0.56, z), (x + 0.36, 0.56, z), 0.03, "frame", sides=6, chamfer=0.0)
    for k in range(4):
        sx = x - 0.24 + k * 0.16
        s.cyl((sx, 0.0, z - 0.18), (sx, 0.92, z + 0.04), 0.018, "peg", sides=5, chamfer=0.0)
        s.lathe((sx, 0.92, z + 0.04), (sx, 1.06, z + 0.07), [(0, 0.035), (1, 0.0)], "iron", sides=4, smooth=False)
    s.box((x, 0.03, z - 0.18), (0.7, 0.05, 0.08), "frame", chamfer=0.0)


def build_barracks():
    """[barracks_frame]."""
    s = Shape(NAME + "_frame")
    rng = random.Random(11)
    for x in (-HX, HX):
        for z in (Z0, Z1):
            s.lump((x, 0.04, z), 0.14, (1.0, 0.5, 1.0), "stone" if (x > 0) == (z > 1) else "stone_dark", rng)
    log_walls(s)
    gables(s)
    roof(s)
    front(s)
    # the flag pole at the hall's east end, the banner facing south
    px, pz = HX + 0.12, Z0 - 0.15
    s.cyl((px, 0.0, pz), (px, 2.3, pz), 0.045, "frame", sides=8, chamfer=0.0)
    s.lathe((px, 2.3, pz), (px, 2.38, pz), [(0, 0.06), (1, 0.0)], "peg", sides=6, smooth=False)
    s.prism([(px, 2.24), (px - 0.62, 2.14), (px - 0.5, 1.98), (px - 0.62, 1.82), (px, 1.78)], pz - 0.012, pz + 0.012, "pot_red")
    dummy(s, -0.65, -0.75)
    spear_rack(s, 0.7, -0.85)
    return [s]
