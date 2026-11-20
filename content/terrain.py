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


def slope_tiles(m):
    """Every tile the sim draws as a slope (rules 84, sim 7ce3d814): a plateau's "slope" from its foot to its top, across the length
    of its ramp segment, and nothing past it; a plateau with no slope keeps the old short ramp band (within 1.5 m of the segment)."""
    out = set()
    for p in m.get("plateaus", []):
        sl = p.get("slope")
        for a, b in p.get("ramps", []):
            ab = (b[0] - a[0], b[1] - a[1])
            ln = math.hypot(*ab)
            if ln < 1e-3:
                continue
            if sl and "foot" in sl and "top" in sl:
                run = math.dist(sl["foot"], sl["top"])
                n = ((sl["foot"][0] - sl["top"][0]) / run, (sl["foot"][1] - sl["top"][1]) / run)   # from the top down to the foot
                reach = run
            else:
                n, reach = None, 1.5
            for x in range(int(min(a[0], b[0]) - reach - 2), int(max(a[0], b[0]) + reach + 2)):
                for y in range(int(min(a[1], b[1]) - reach - 2), int(max(a[1], b[1]) + reach + 2)):
                    c = (x + 0.5, y + 0.5)
                    raw = ((c[0] - a[0]) * ab[0] + (c[1] - a[1]) * ab[1]) / (ln * ln)
                    if n is not None:
                        down = (c[0] - a[0]) * n[0] + (c[1] - a[1]) * n[1]
                        if 0 <= raw <= 1 and 0 <= down <= reach:
                            out.add(c)
                    else:
                        t = max(0.0, min(1.0, raw))
                        if math.dist(c, (a[0] + ab[0] * t, a[1] + ab[1] * t)) <= 1.5:
                            out.add(c)
    return out


# 19 Nov late (Yassine, on the abbey: beside a ramp "you left space to build ... too small to have tower + belt to feed them (3
# meshes, it has only 2). It shouldn't build smtg like that"): a tower is 2 tiles wide and the belt that feeds it 1, so building
# ground is 3 tiles wide or it is not there. A strip is narrower when its tiles sit in no 3 by 3 block of the same ground.
USABLE_WIDTH = 3      # tiles: a tower (2) and the belt beside it (1)
TOWER_WIDTH = 2       # a thin piece that still holds a tower spot is a trap: he builds there and cannot feed it


def too_thin(cells, width=USABLE_WIDTH):
    """The tiles of this ground that lie in no width by width block of it."""
    wide = set()
    for (x, y) in cells:
        block = [(x + i, y + j) for i in range(width) for j in range(width)]
        if all(c in cells for c in block):
            wide.update(block)
    return cells - wide


def pieces(cells):
    """The tiles grouped into pieces that touch by a side, biggest first, each sorted."""
    left, out = set(cells), []
    while left:
        start = left.pop()
        group, todo = [start], [start]
        while todo:
            x, y = todo.pop()
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if n in left:
                    left.discard(n)
                    group.append(n)
                    todo.append(n)
        out.append(sorted(group))
    return sorted(out, key=lambda g: (-len(g), g))


def holds_tower(group):
    """Whether a tower's 2 by 2 footprint fits on these tiles."""
    cells = set(group)
    return any(all((x + i, y + j) in cells for i in range(TOWER_WIDTH) for j in range(TOWER_WIDTH)) for x, y in cells)


def raised_ground(m, t=None):
    """Per plateau, the raised tiles he can build on: its top, less rock, water and the slope tiles of its ramps."""
    t = t or Terrain(m)
    off = t.rock | t.water | slope_tiles(m)
    out = [set() for _ in m.get("plateaus", [])]
    for c, i in t.plateau_of.items():
        if c not in off:
            out[i].add(c)
    return out


def thin_strips(m):
    """Every piece of raised building ground narrower than USABLE_WIDTH tiles that still holds a tower spot, as
    (plateau id, its tiles). Teeth of one tile along a slanted or wavy rim hold no tower and are left alone."""
    out = []
    for p, cells in zip(m.get("plateaus", []), raised_ground(m)):
        out += [(p["id"], g) for g in pieces(too_thin(cells)) if holds_tower(g)]
    return out


def say_tiles(group, most=8):
    """A piece of ground in words: how many tiles, the box they fill (tile edges), and the first few tile centres."""
    xs, ys = [c[0] for c in group], [c[1] for c in group]
    box = f"x {min(xs) - 0.5:g} to {max(xs) + 0.5:g}, y {min(ys) - 0.5:g} to {max(ys) + 0.5:g}"
    some = ", ".join(f"({x:g}, {y:g})" for x, y in group[:most]) + (f" and {len(group) - most} more" if len(group) > most else "")
    return f"{len(group)} tiles in {box}: {some}"


# 19 Nov (Yassine: "the trace of the path should be right in the middle of the path"). A road's dirt band is the map's "tracks".
# Measured the way world's groundmatch proof scene measures it (shift-audit, 20 Nov), so the maker and check.py can hold a map to
# it without Unity: at each inner point of a track, look across the track (square to the line through its two neighbours), out
# MIDDLE_STEP at a time up to MIDDLE_REACH each side, until the ground stops being open on the point's own floor (rock, water, a
# change of floor, the map's edge). A point with a wall on both sides is "between walls"; it is off the middle by half the
# difference of the two distances. A track passes when at most MIDDLE_SHARE of its points between walls are more than MIDDLE_OFF off.
MIDDLE_STEP, MIDDLE_REACH, MIDDLE_OFF, MIDDLE_SHARE = 0.5, 15.0, 1.5, 0.1


def _to_wall(t, p, d, floor, shut):
    """Metres from p along d to the first sample that is not open ground on this floor, or None within MIDDLE_REACH."""
    for k in range(1, int(MIDDLE_REACH / MIDDLE_STEP) + 1):
        x, y = p[0] + d[0] * k * MIDDLE_STEP, p[1] + d[1] * k * MIDDLE_STEP
        c = on_tile(x, y)
        if abs(x) >= t.hw or abs(y) >= t.hh or c in shut or t.plateau_of.get(c, -1) != floor:
            return k * MIDDLE_STEP
    return None


def across(t, pts, i, shut=None):
    """For inner point i of a track: (the unit direction across the track, metres to the wall that way, metres to the wall the
    other way), a distance None when no wall is in reach."""
    shut = (t.rock | t.water) if shut is None else shut
    (ax, ay), (bx, by) = pts[i - 1], pts[i + 1]
    ln = math.hypot(bx - ax, by - ay) or 1.0
    d = (-(by - ay) / ln, (bx - ax) / ln)
    floor = t.plateau_of.get(on_tile(*pts[i]), -1)
    return d, _to_wall(t, pts[i], d, floor, shut), _to_wall(t, pts[i], (-d[0], -d[1]), floor, shut)


def off_middle(m, pts, t=None):
    """Per inner point of a track that stands between walls: (its index, metres off the corridor's middle)."""
    t = t or Terrain(m)
    shut = t.rock | t.water
    out = []
    for i in range(1, len(pts) - 1):
        _, one, other = across(t, pts, i, shut)
        if one is not None and other is not None:
            out.append((i, abs(one - other) / 2))
    return out


def track_verdict(m, pts, t=None):
    """(points between walls, how many are more than MIDDLE_OFF off the middle, the worst in metres, whether the track passes)."""
    offs = [o for _, o in off_middle(m, pts, t)]
    bad = sum(o > MIDDLE_OFF for o in offs)
    return len(offs), bad, max(offs, default=0.0), bad <= MIDDLE_SHARE * len(offs)


def centred(m, pts, t=None):
    """The track with each point between walls moved onto its corridor's middle (the ends stay). A point that cannot be brought
    within MIDDLE_OFF (a bend, where "across" looks down the next stretch) is dropped when the line still runs over open ground
    without it; worst first, until the track passes or nothing more can go."""
    t = t or Terrain(m)
    shut = t.rock | t.water
    pts = [tuple(p) for p in pts]

    def is_open(p, floor):
        c = on_tile(*p)
        return abs(p[0]) < t.hw and abs(p[1]) < t.hh and c not in shut and t.plateau_of.get(c, -1) == floor

    def clear_run(a, b):
        floor = t.plateau_of.get(on_tile(*a), -1)
        n = max(1, int(math.dist(a, b) / MIDDLE_STEP))
        return all(is_open((a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n), floor) for k in range(n + 1))

    def settle(pts):
        for _ in range(12):
            moved = False
            for i in range(1, len(pts) - 1):
                d, one, other = across(t, pts, i, shut)
                if one is None or other is None or abs(one - other) <= MIDDLE_STEP:
                    continue
                shift = (one - other) / 2
                p = (round(pts[i][0] + d[0] * shift, 2), round(pts[i][1] + d[1] * shift, 2))
                if is_open(p, t.plateau_of.get(on_tile(*pts[i]), -1)) and clear_run(pts[i - 1], p) and clear_run(p, pts[i + 1]):
                    pts[i], moved = p, True
            if not moved:
                break
        return pts

    pts = settle(pts)
    while not track_verdict(m, pts, t)[3]:
        worst = sorted(off_middle(m, pts, t), key=lambda io: -io[1])
        for i, o in worst:
            if o > MIDDLE_OFF and clear_run(pts[i - 1], pts[i + 1]):
                pts = settle(pts[:i] + pts[i + 1:])
                break
        else:
            break
    return [list(p) for p in pts]


def simplify(cells, step=3):
    """Fewer points for drawing: every step-th cell plus the ends."""
    if len(cells) <= 2:
        return [list(c) for c in cells]
    pts = cells[::step]
    if pts[-1] != cells[-1]:
        pts.append(cells[-1])
    return [list(c) for c in pts]
