"""Walking on a map, tile by tile, the way a ground enemy would: shared by check.py and mapgen.py.

Everything here is in tiles, the map's own unit. A tile is known by its centre, always a number and a half: the tile
holding (3.2, -0.7) is (3.5, -0.5). The sim walks the same grid, and a polygon holds a tile when it holds the tile's
centre, so what is solid here is what is solid there.

What blocks a walker:
- "mountains" and "forest" polygons, always;
- "water" polygons in summer (in winter a lake with "freezes" is ice and can be walked);
- a tree, on its own tile;
- the cliff edge of a "plateau": the top is ground, but you only get on or off it on a ramp tile, one whose centre is
  within RAMP_REACH of one of its "ramps" (short segments lying on the edge).

Load it with load_terrain() from a script run with python3 -I (which does not put the script's folder on the import path).
"""

import math
from collections import deque


RAMP_REACH = 0.75  # old two metre tiles, the sim's reach of a ramp


def scale(m):
    """Tiles per old two metre tile: 2 on a map in one metre tiles ("tileMetres": 1, the grid halved on 8 Nov), else 1.
    Every distance tuned in old tiles is multiplied by this."""
    return 2 if m.get("tileMetres") == 1 else 1


def tree_cells(n):
    """The tiles a tree blocks, the sim's rule: the tile holding its centre and every tile whose centre is within its
    radius (one tile for an old tree on a centre, the four round its corner for a grown one)."""
    x, y = n["pos"]
    r = n["radius"]
    out = {on_tile(x, y)}
    for i in range(int(math.floor(x - r)), int(math.ceil(x + r)) + 1):
        for j in range(int(math.floor(y - r)), int(math.ceil(y + r)) + 1):
            if math.hypot(i + 0.5 - x, j + 0.5 - y) <= r + 1e-9:
                out.add((i + 0.5, j + 0.5))
    return out


def tile(v):
    """The centre of the tile holding this coordinate."""
    return math.floor(v) + 0.5


def on_tile(x, y):
    """The tile holding this point."""
    return tile(x), tile(y)


def inside(poly, x, y):
    """Point in polygon, the even-odd rule."""
    hit = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            hit = not hit
        j = i
    return hit


def seg_dist(px, py, a, b):
    """Distance from a point to a segment."""
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    L = dx * dx + dy * dy
    t = 0.0 if L == 0 else max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / L))
    return math.hypot(px - ax - t * dx, py - ay - t * dy)


def bbox(poly):
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    return min(xs), min(ys), max(xs), max(ys)


def cells_in(poly, hw, hh):
    """The tiles whose centre is inside a polygon, clipped to the map."""
    x0, y0, x1, y1 = bbox(poly)
    out = set()
    for i in range(max(int(math.floor(x0)), int(-hw)), min(int(math.ceil(x1)), int(hw))):
        for j in range(max(int(math.floor(y0)), int(-hh)), min(int(math.ceil(y1)), int(hh))):
            if inside(poly, i + 0.5, j + 0.5):
                out.add((i + 0.5, j + 0.5))
    return out


class Terrain:
    def __init__(self, m):
        self.m = m
        self.hw, self.hh = m["width"] / 2, m["height"] / 2
        self.rock = set()
        for key in ("mountains", "forest"):
            for r in m.get(key, []):
                self.rock |= cells_in(r["polygon"], self.hw, self.hh)
        # A tree blocks walkers on its own tile (Yassine, 2026-11-04). Kept apart from rock so checks can tell them apart.
        self.k = scale(m)
        self.trees = set()
        for n in m.get("nodes", []):
            if n.get("kind") == "woods" and n.get("amount", 1) > 0:
                self.trees |= tree_cells(n)
        self.water = set()
        self.ice = set()
        self.fords = set()
        for w in m.get("water", []):
            c = cells_in(w["polygon"], self.hw, self.hh)
            self.water |= c
            if w.get("freezes", False):
                self.ice |= c
            # A ford tile is water a walker can cross (8 Nov evening, the river on Mountain hold).
            self.fords |= {tuple(f) for f in w.get("fords", [])}
        self.plateau_of = {}
        self.ramp_tiles = set()
        for i, p in enumerate(m.get("plateaus", [])):
            for c in cells_in(p["polygon"], self.hw, self.hh):
                self.plateau_of[c] = i
            for a, b in p.get("ramps", []):
                box = bbox([a, b])
                for x in range(int(math.floor(box[0] - 1)), int(math.ceil(box[2] + 1))):
                    for y in range(int(math.floor(box[1] - 1)), int(math.ceil(box[3] + 1))):
                        if seg_dist(x + 0.5, y + 0.5, a, b) <= RAMP_REACH * self.k:
                            self.ramp_tiles.add((x + 0.5, y + 0.5))

    def blocked(self, season, extra=frozenset()):
        b = self.rock | self.trees | set(extra)
        b |= (self.water if season == "summer" else (self.water - self.ice)) - self.fords
        return b

    def step_ok(self, a, b):
        """A step between two heights is a cliff unless one of the tiles is a ramp tile (the sim's rule)."""
        return self.plateau_of.get(a, -1) == self.plateau_of.get(b, -1) or a in self.ramp_tiles or b in self.ramp_tiles

    def flood(self, start, season, extra=frozenset()):
        """Every cell a walker can reach from start; with the parent of each, for a path back."""
        blocked = self.blocked(season, extra)
        start = on_tile(*start)
        if start in blocked:
            return {}
        parent = {start: None}
        todo = deque([start])
        while todo:
            c = todo.popleft()
            x, y = c
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if n in parent or n in blocked or abs(n[0]) > self.hw or abs(n[1]) > self.hh:
                    continue
                if not self.step_ok(c, n):
                    continue
                parent[n] = c
                todo.append(n)
        return parent

    def reaches(self, seen, pos, slack=None):
        """A thing at pos counts as reached when an open tile within slack tiles of it is reached (1.5 old tiles)."""
        if slack is None:
            slack = 1.5 * self.k
        px, py = pos
        for i in range(int(math.floor(px - slack)), int(math.ceil(px + slack))):
            for j in range(int(math.floor(py - slack)), int(math.ceil(py + slack))):
                if (i + 0.5, j + 0.5) in seen and math.hypot(i + 0.5 - px, j + 0.5 - py) <= slack:
                    return True
        return False

    def path(self, seen, goal):
        """The cells from the flood's start to goal (nearest reached cell), start first."""
        g = on_tile(*goal)
        if g not in seen:
            best = min(seen, key=lambda c: (c[0] - goal[0]) ** 2 + (c[1] - goal[1]) ** 2)
            g = best
        out = []
        while g is not None:
            out.append(g)
            g = seen[g]
        return out[::-1]


def simplify(cells, step=3):
    """Fewer points for drawing: every step-th cell plus the ends."""
    if len(cells) <= 2:
        return [list(c) for c in cells]
    pts = cells[::step]
    if pts[-1] != cells[-1]:
        pts.append(cells[-1])
    return [list(c) for c in pts]
