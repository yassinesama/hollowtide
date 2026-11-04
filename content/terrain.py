"""Walking on a map, on a 1 metre grid, the way a ground enemy would: shared by check.py and mapgen.py.

What blocks a walker:
- "mountains" and "forest" polygons, always;
- "water" polygons in summer (in winter a lake with "freezes" is ice and can be walked);
- the cliff edge of a "plateau": the top is ground, but you only get on or off it within 1 metre of one of its "ramps"
  (short segments lying on the edge).

Load it with load_terrain() from a script run with python3 -I (which does not put the script's folder on the import path).
"""

import math
from collections import deque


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
    """The grid cells (whole metre points) inside a polygon, clipped to the map."""
    x0, y0, x1, y1 = bbox(poly)
    out = set()
    for x in range(max(int(math.floor(x0)), int(-hw)), min(int(math.ceil(x1)), int(hw)) + 1):
        for y in range(max(int(math.floor(y0)), int(-hh)), min(int(math.ceil(y1)), int(hh)) + 1):
            if inside(poly, x + 0.01, y + 0.01):
                out.add((x, y))
    return out


def tree_points(x, y, r, hw, hh):
    """The 1 m points a tree at (x, y) blocks: the sim's 2 m path cell holding its centre, plus any 2 m cell whose
    centre is within r (shift-sim 2e49f21), each as the four 1 m points inside it."""
    hwi, hhi = int(hw), int(hh)
    ci, cj = int(math.floor((x + hwi) / 2)), int(math.floor((y + hhi) / 2))
    out = set()
    for i in range(ci - 1, ci + 2):
        for j in range(cj - 1, cj + 2):
            mx, my = -hwi + 2 * i + 1, -hhi + 2 * j + 1
            if (i, j) == (ci, cj) or math.hypot(mx - x, my - y) <= r:
                x0, y0 = -hwi + 2 * i, -hhi + 2 * j
                out |= {(x0, y0), (x0 + 1, y0), (x0, y0 + 1), (x0 + 1, y0 + 1)}
    return out


class Terrain:
    def __init__(self, m):
        self.m = m
        self.hw, self.hh = m["width"] / 2, m["height"] / 2
        self.rock = set()
        for key in ("mountains", "forest"):
            for r in m.get(key, []):
                self.rock |= cells_in(r["polygon"], self.hw, self.hh)
        # Trees block walkers (Yassine, 2026-11-04), the way the sim does it (shift-sim 2e49f21): its path grid is 2 m,
        # and a tree blocks the 2 m cell holding its centre plus any 2 m cell whose centre is within its radius. Here
        # each blocked 2 m cell blocks the four 1 m points inside it. Kept apart from rock so checks can tell them apart.
        self.trees = set()
        for n in m.get("nodes", []):
            if n.get("kind") == "woods" and n.get("amount", 1) > 0:
                self.trees |= tree_points(n["pos"][0], n["pos"][1], n["radius"], self.hw, self.hh)
        self.water = set()
        self.ice = set()
        for w in m.get("water", []):
            c = cells_in(w["polygon"], self.hw, self.hh)
            self.water |= c
            if w.get("freezes", False):
                self.ice |= c
        self.plateau_of = {}
        self.ramps = []
        for i, p in enumerate(m.get("plateaus", [])):
            for c in cells_in(p["polygon"], self.hw, self.hh):
                self.plateau_of[c] = i
            self.ramps.append([tuple(map(tuple, r)) for r in p.get("ramps", [])])

    def blocked(self, season, extra=frozenset()):
        b = self.rock | self.trees | set(extra)
        b |= self.water if season == "summer" else (self.water - self.ice)
        return b

    def step_ok(self, a, b):
        pa, pb = self.plateau_of.get(a, -1), self.plateau_of.get(b, -1)
        if pa == pb:
            return True
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        for p in (pa, pb):
            if p >= 0 and any(seg_dist(mx, my, r[0], r[1]) <= 1.0 for r in self.ramps[p]):
                return True
        return False

    def flood(self, start, season, extra=frozenset()):
        """Every cell a walker can reach from start; with the parent of each, for a path back."""
        blocked = self.blocked(season, extra)
        start = (round(start[0]), round(start[1]))
        if start in blocked:
            return {}
        parent = {start: None}
        todo = deque([start])
        hw, hh = int(self.hw), int(self.hh)
        while todo:
            c = todo.popleft()
            x, y = c
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if n in parent or n in blocked or abs(n[0]) > hw or abs(n[1]) > hh:
                    continue
                if not self.step_ok(c, n):
                    continue
                parent[n] = c
                todo.append(n)
        return parent

    def reaches(self, seen, pos, slack=3):
        """A thing at pos counts as reached when an open cell within slack metres of it is reached."""
        px, py = pos
        for x in range(int(math.floor(px - slack)), int(math.ceil(px + slack)) + 1):
            for y in range(int(math.floor(py - slack)), int(math.ceil(py + slack)) + 1):
                if (x, y) in seen and math.hypot(x - px, y - py) <= slack:
                    return True
        return False

    def path(self, seen, goal):
        """The cells from the flood's start to goal (nearest reached cell), start first."""
        g = (round(goal[0]), round(goal[1]))
        if g not in seen:
            best = min(seen, key=lambda c: (c[0] - goal[0]) ** 2 + (c[1] - goal[1]) ** 2)
            g = best
        out = []
        while g is not None:
            out.append(g)
            g = seen[g]
        return out[::-1]


def simplify(cells, step=6):
    """Fewer points for drawing: every step-th cell plus the ends."""
    if len(cells) <= 2:
        return [list(c) for c in cells]
    pts = cells[::step]
    if pts[-1] != cells[-1]:
        pts.append(cells[-1])
    return [list(c) for c in pts]
