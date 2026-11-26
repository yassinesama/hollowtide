"""The barracks, 3 by 3 tiles (3 m a side), in its two steps (card step-models, 26 Nov): until now level 1 was the KayKit blue
hex model and the stone step the same model tinted. Both are now in the oak family, so the step reads on sight.

wood:  a log hall on the north half (log walls, a board roof, a door and two lit windows facing south), a training yard in front
       (a straw dummy with a target, a spear rack) and a flag pole with a red banner at the hall's east end.
stone: the same hall in cut stone on a flagstone floor, a slate roof, an iron strapped door, two small turrets with merlons on
       the hall's south corners, a red banner on the east turret, low stone walls along the yard's sides.

One part only, barracks_frame, the same in both steps; nothing moves (soldiers are drawn by the game). South is -z, the camera.
Run in Blender after build_wood_set.py, soft_glow.py, build_towers.py, build_levels.py, build_missiles.py, build_arrow_tower.py,
build_plank.py and build_building_steps.py (NO_BUILD = True; the step kit is used: step_floor, step_wall, step_roof, slab).
barracks_headless.py writes barracks.glb and barracks_stone.glb and the pictures.
"""
import math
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


def gables(s, colour, logs):
    """The two triangles under the roof at the east and west ends."""
    for x in (-HX, HX):
        if logs:
            for k in range(4):
                y0 = WALL + k * 0.17
                f = 1 - (k + 0.5) / 4.4
                half = (Z1 - Z0) / 2 * f
                s.cyl((x, y0 + 0.08, MID - half), (x, y0 + 0.08, MID + half), 0.085, "frame" if k % 2 else "bark", sides=8, chamfer=0.0)
        else:
            s.add([(x - 0.08, WALL, Z0), (x - 0.08, WALL, Z1), (x - 0.08, RIDGE - 0.04, MID),
                   (x + 0.08, WALL, Z0), (x + 0.08, WALL, Z1), (x + 0.08, RIDGE - 0.04, MID)],
                  [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], colour)


def roof(s, step):
    """Two roof halves from the ridge (along x) down past the walls."""
    x0, x1 = -HX - 0.18, HX + 0.18
    eave = WALL - 0.08
    for z_out in (Z0 - 0.22, Z1 + 0.22):
        hi, lo = (RIDGE, MID), (eave, z_out)
        if step == "stone":
            step_roof(s, x0, x1, hi, lo, "stone")
        else:       # rough boards, bark and frame in turn
            n = round((x1 - x0) / 0.26)
            w = (x1 - x0) / n
            for k in range(n):
                x = x0 + (k + 0.5) * w
                slab(s, (x, hi[0], hi[1]), (x, lo[0], lo[1]), w - 0.02, 0.05, "frame" if k % 2 else "bark")
    ridge = "cut_stone_dark" if step == "stone" else "peg"
    s.box((0.0, RIDGE + 0.03, MID), (x1 - x0 + 0.04, 0.08, 0.14), ridge, chamfer=0.01)


def front(s, step):
    """The door in the middle of the south face and a lit window on each side of it."""
    z = Z0 - 0.1
    s.box((0.0, 0.36, z), (0.42, 0.72, 0.05), "peg", chamfer=0.01)
    straps = "iron_dark" if step == "stone" else "frame"
    for y in (0.2, 0.52):
        s.box((0.0, y, z - 0.03), (0.46, 0.05, 0.02), straps, chamfer=0.0)
    s.box((0.0, 0.76, z - 0.01), (0.56, 0.08, 0.08), "cut_stone_dark" if step == "stone" else "frame", chamfer=0.0)
    for x in (-0.75, 0.75):
        s.box((x, 0.56, z + 0.02), (0.28, 0.3, 0.02), "flame_light", chamfer=0.0)
        s.box((x, 0.56, z - 0.005), (0.03, 0.3, 0.03), "frame", chamfer=0.0)
        s.box((x, 0.38, z - 0.02), (0.36, 0.05, 0.07), "cut_stone_dark" if step == "stone" else "frame", chamfer=0.0)
        s.box((x, 0.73, z - 0.01), (0.36, 0.05, 0.05), "cut_stone_dark" if step == "stone" else "frame", chamfer=0.0)


def red_banner(s, x, y, z):
    """A red banner with a gold stripe hanging on a south face (-z) from a bar at height y."""
    s.box((x, y + 0.03, z - 0.04), (0.42, 0.05, 0.05), "frame", chamfer=0.0)
    s.prism([(x - 0.15, y), (x + 0.15, y), (x + 0.15, y - 0.52), (x, y - 0.64), (x - 0.15, y - 0.52)], z - 0.035, z - 0.015, "pot_red")
    s.box((x, y - 0.1, z - 0.04), (0.3, 0.04, 0.008), "gold", chamfer=0.0)
    s.lump((x, y - 0.3, z - 0.04), 0.055, (1.0, 1.0, 0.15), "gold", random.Random(int(x * 100)))


def dummy(s, x, z, step):
    """A straw training dummy on a post, a round target on its chest."""
    post = "table" if step == "stone" else "frame"
    s.cyl((x, 0.0, z), (x, 1.0, z), 0.04, post, sides=6, chamfer=0.0)
    s.cyl((x - 0.28, 0.78, z), (x + 0.28, 0.78, z), 0.03, post, sides=6, chamfer=0.0)
    s.lump((x, 0.62, z), 0.17, (0.9, 1.4, 0.8), "straw", random.Random(5))
    s.lump((x, 0.98, z), 0.1, (1.0, 1.0, 1.0), "straw", random.Random(7))
    for r, c, dz in ((0.13, "pot_red", 0.0), (0.09, "silver", 0.01), (0.045, "pot_red", 0.02)):
        s.cyl((x, 0.62, z - 0.13 - dz), (x, 0.62, z - 0.14 - dz), r, c, sides=12, chamfer=0.0)


def spear_rack(s, x, z, step):
    """Two posts, a rail, four spears leaning on it with iron heads."""
    wood = "table" if step == "stone" else "frame"
    for dx in (-0.3, 0.3):
        s.cyl((x + dx, 0.0, z), (x + dx, 0.62, z), 0.035, wood, sides=6, chamfer=0.0)
    s.cyl((x - 0.36, 0.56, z), (x + 0.36, 0.56, z), 0.03, wood, sides=6, chamfer=0.0)
    for k in range(4):
        sx = x - 0.24 + k * 0.16
        s.cyl((sx, 0.0, z - 0.18), (sx, 0.92, z + 0.04), 0.018, "peg", sides=5, chamfer=0.0)
        s.lathe((sx, 0.92, z + 0.04), (sx, 1.06, z + 0.07), [(0, 0.035), (1, 0.0)], "iron", sides=4, smooth=False)
    s.box((x, 0.03, z - 0.18), (0.7, 0.05, 0.08), wood, chamfer=0.0)


def turret(s, x, z, top):
    """A small square stone turret with four merlons."""
    w = 0.52
    oak.masonry(s, x, z, w, w, 0.06, top, course=0.22, block=w / 2)
    s.box((x, top + 0.03, z), (w + 0.08, 0.06, w + 0.08), "cut_stone", chamfer=0.015)
    for dx, dz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        s.box((x + dx * 0.19, top + 0.17, z + dz * 0.19), (0.14, 0.22, 0.14), "cut_stone", chamfer=0.012)


def build_barracks(step):
    """[barracks_frame] for "wood" or "stone"."""
    s = Shape(NAME + "_frame")
    if step == "stone":
        step_floor(s, 1.45, 0.06, "stone")
        oak.masonry(s, 0.0, MID, 2 * HX, Z1 - Z0, 0.06, WALL)
        gables(s, "cut_stone", logs=False)
        roof(s, "stone")
        front(s, "stone")
        for x in (-HX + 0.1, HX - 0.1):
            turret(s, x, Z0 - 0.05, 1.55)
        red_banner(s, HX - 0.1, 1.4, Z0 - 0.31)
        for x in (-1.38, 1.38):
            step_wall(s, (x, -1.35), (x, -0.4), 0.34, "stone", thick=0.14)
        dummy(s, -0.65, -0.75, step)
        spear_rack(s, 0.7, -0.85, step)
        return [s]
    rng = random.Random(11)
    for x in (-HX, HX):
        for z in (Z0, Z1):
            s.lump((x, 0.04, z), 0.14, (1.0, 0.5, 1.0), "stone" if (x > 0) == (z > 1) else "stone_dark", rng)
    log_walls(s)
    gables(s, None, logs=True)
    roof(s, "wood")
    front(s, "wood")
    # the flag pole at the hall's east end, the banner facing south
    px, pz = HX + 0.12, Z0 - 0.15
    s.cyl((px, 0.0, pz), (px, 2.3, pz), 0.045, "frame", sides=8, chamfer=0.0)
    s.lathe((px, 2.3, pz), (px, 2.38, pz), [(0, 0.06), (1, 0.0)], "peg", sides=6, smooth=False)
    s.prism([(px, 2.24), (px - 0.62, 2.14), (px - 0.5, 1.98), (px - 0.62, 1.82), (px, 1.78)], pz - 0.012, pz + 0.012, "pot_red")
    dummy(s, -0.65, -0.75, step)
    spear_rack(s, 0.7, -0.85, step)
    return [s]
