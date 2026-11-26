"""Bare rock floor (22 Nov, card grey-floor; his shot: "where the rocks were taken off" the ground is a flat grey floor he wants as green
field to build on). The world (unity WorldGame.Terrain.cs, rules of 19 Nov) draws every rock cell as a flat grey slab 0.5 m high and stands
a big peak, 3 blocks (6 m) wide, on one 2 m block in nine: a block all rock, its corner cell at least 3 cells from open ground (rounded
depth/2 >= 2), on rows gy % 3 == 0 and columns (gx + gy // 3) % 3 == 0. The small rocks are off. So a rock cell no peak's footprint covers
is bare grey floor: it reads as a grey car park, not a mountain. This copies that rule.

bare(rock, w, h): the bare cells of a set of rock cells (i, j) on a w by h grid, j counted from the bottom row (the world's way).
Usage: python3 -I content/bare_rock.py <map> [--show x0 x1 y0 y1]   (metres, north up; "B" bare, "#" under a peak, "." open)"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def inside(poly, x, y):
    n, hit = len(poly), False
    for i in range(n):
        (ax, ay), (bx, by) = poly[i], poly[(i + 1) % n]
        if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
            hit = not hit
    return hit


def map_rock(m):
    """A built map's rock cells (i, j), cell centre at (-w/2 + i + 0.5, -h/2 + j + 0.5); with w and h."""
    w, h = int(m["width"] * m.get("tileMetres", 1)), int(m["height"] * m.get("tileMetres", 1))
    ox, oy = -w / 2, -h / 2
    rock = set()
    for r in m.get("mountains", []):
        p = r["polygon"] if isinstance(r, dict) else r
        xs, ys = [q[0] for q in p], [q[1] for q in p]
        for j in range(max(0, int(min(ys) - oy) - 1), min(h, int(max(ys) - oy) + 2)):
            for i in range(max(0, int(min(xs) - ox) - 1), min(w, int(max(xs) - ox) + 2)):
                if inside(p, ox + i + 0.5, oy + j + 0.5):
                    rock.add((i, j))
    return rock, w, h


def world_round(v):
    """C#'s Mathf.RoundToInt: halves go to the even number."""
    f = int(v // 1)
    d = v - f
    return f + 1 if d > 0.5 or (d == 0.5 and f % 2 == 1) else f


def depths(rock, w, h):
    """Rounds of 8 way growth from open ground into the rock, as the world counts them (None past 23)."""
    depth = {}
    edge = []
    for c in rock:
        if any(0 <= c[0] + dx < w and 0 <= c[1] + dy < h and (c[0] + dx, c[1] + dy) not in rock for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
            depth[c] = 1
            edge.append(c)
    front = edge
    for rnd in range(2, 24):
        nxt = []
        for c in front:
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    n = (c[0] + dx, c[1] + dy)
                    if n in rock and n not in depth:
                        depth[n] = rnd
                        nxt.append(n)
        front = nxt
    return depth


def bare(rock, w, h):
    depth = depths(rock, w, h)
    covered = set()
    for by in range(0, h, 2):
        for bx in range(0, w, 2):
            if not all((x, y) in rock for x in (bx, bx + 1) for y in (by, by + 1)):
                continue
            d = depth.get((bx, by))
            deep = 8 if d is None else min(world_round(d / 2), 8)
            gx, gy = bx // 2, by // 2
            if deep < 2 or (gx + gy // 3) % 3 != 0 or gy % 3 != 0:
                continue
            for j in range(by - 2, by + 4):
                for i in range(bx - 2, bx + 4):
                    covered.add((i, j))
    return {c for c in rock if c not in covered}


ROAD_BAND = 12   # metres either side of a monster road (the map's tracks) where bare rock may stay: it holds the road's width
FILL_BAND = 20   # metres either side of a monster road where no rock is added: the map check measures a road's corridor that far out


def road_cells(tracks, w, h, band):
    """The cells within band metres (a square) of the tracks' points."""
    road = set()
    for tr in tracks:
        pts = tr["points"]
        for (ax, ay), (bx, by) in zip(pts, pts[1:]):
            n = max(1, int(((bx - ax) ** 2 + (by - ay) ** 2) ** 0.5))
            for k in range(n + 1):
                i, j = int(ax + (bx - ax) * k / n + w / 2), int(ay + (by - ay) * k / n + h / 2)
                road |= {(i + di, j + dj) for di in range(-band, band + 1) for dj in range(-band, band + 1)}
    return road


def cuts(rock, patch):
    """True when taking the patch out of the rock would cut a rock mass in two."""
    return len(groups(rock - patch)) > len(groups(rock))


def leftover(m, keep_necks=True):
    """Bare grey floor nobody meant (the map check, 22 Nov): bare cells with room to build on (a 4 by 4 m square, at least 12 of its
    cells this bare floor, the rest open), off the map's border and more than ROAD_BAND from a monster road. As (x, y) cell centres.
    23 Nov, keep_necks: a patch whose opening would cut a ridge in two is meant (it holds the ridge whole) and is not counted."""
    out = leftover_cells(m)
    if not keep_necks or not out:
        return out
    rock, w, h = map_rock(m)
    cells = {(int(x + w / 2), int(y + h / 2)) for x, y in out}
    necks = set().union(*[g for g in groups(cells) if cuts(rock, g)] or [set()])
    return [p for p in out if (int(p[0] + w / 2), int(p[1] + h / 2)) not in necks]


def leftover_cells(m):
    rock, w, h = map_rock(m)
    b = bare(rock, w, h)
    road = road_cells(m.get("tracks", []), w, h, ROAD_BAND)
    free = lambda i, j: 0 <= i < w and 0 <= j < h
    out = []
    for i, j in b:
        if i in (0, w - 1) or j in (0, h - 1) or (i, j) in road:
            continue
        for i0 in range(i - 3, i + 1):
            for j0 in range(j - 3, j + 1):
                sq = [(i0 + a, j0 + c) for a in range(4) for c in range(4)]
                if all(free(*q) and (q in b or q not in rock) for q in sq) and sum(q in b for q in sq) >= 12:
                    out.append((i - w / 2 + 0.5, j - h / 2 + 0.5))
                    break
            else:
                continue
            break
    return sorted(out)


def groups(cells):
    """The 8 way connected groups of a set of cells."""
    left, out = set(cells), []
    while left:
        stack, g = [left.pop()], set()
        while stack:
            c = stack.pop()
            g.add(c)
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    n = (c[0] + dx, c[1] + dy)
                    if n in left:
                        left.remove(n)
                        stack.append(n)
        out.append(g)
    return out


def peak_footprint(c):
    """The 6 by 6 m footprint of the one peak place whose footprint holds cell c (the places tile the ground: one every 6 m each way)."""
    for by in range(c[1] - 3, c[1] + 3):
        for bx in range(c[0] - 3, c[0] + 3):
            gx, gy = bx // 2, by // 2
            if bx % 2 or by % 2 or gy % 3 or (gx + gy // 3) % 3:
                continue
            if bx - 2 <= c[0] <= bx + 3 and by - 2 <= c[1] <= by + 3:
                return {(i, j) for i in range(bx - 2, bx + 4) for j in range(by - 2, by + 4)}
    return set()


def road_tracks(m):
    """The monster roads a built map will be given (detail.add lays each one down the middle of its corridor), for open_map's tracks. A
    map with no game file of its own yet (a drawn map) cannot read them from one, so they are laid here on a copy: the same detail.add,
    the same seeded result, so the roads the opening was measured against are the roads the map check measures."""
    import copy
    import importlib.util

    def load(name):
        spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        return mod
    scratch = copy.deepcopy(m)
    load("detail").add(scratch)
    return scratch["tracks"]


def open_map(m, tracks):
    """His "yes all" (22 Nov): open the leftover bare floor of a built map (one metre tiles) as field, again until none is left, and
    write its rock back as rectangles of cells, the way the designer's builder does (the world and the sim read rock cell by cell).
    23 Nov: a patch whose opening would cut a mountain in two (a thin ridge has peaks only every 12 m, and the bare floor between them
    became a 12 m gap monsters walked through) is filled instead: the rock grows to the footprint of the peak place that holds it, so a
    peak stands there and the ridge stays whole. Within FILL_BAND of a road no rock is added (it would move the road's corridor): such a
    neck stays as it is, grey floor that holds the ridge (leftover does not count it). tracks: the monster roads to keep clear (the
    game's file's, since the map's own are laid later). Says how many cells were opened, filled and kept as necks."""
    w, h = int(m["width"] * m.get("tileMetres", 1)), int(m["height"] * m.get("tileMetres", 1))
    near_road = road_cells(tracks, w, h, FILL_BAND)
    opened = filled = 0
    kept = set()
    for _ in range(6):
        cells = {(int(x + w / 2), int(y + h / 2)) for x, y in leftover(dict(m, tracks=tracks), keep_necks=False)} - kept
        if not cells:
            break
        rock, _, _ = map_rock(m)
        for patch in groups(cells):
            if not cuts(rock, patch):
                rock -= patch
                opened += len(patch)
                continue
            grow = {c for p in patch for c in peak_footprint(p) if 0 <= c[0] < w and 0 <= c[1] < h} - rock
            if grow & near_road:
                kept |= patch
            else:
                rock |= grow
                filled += len(grow)
        m["mountains"] = rectangles(rock, w, h)
    return opened, filled, len(kept)


def rectangles(rock, w, h):
    """Rock cells (i, j from the bottom) as rectangles: runs along each row, stacked when they line up (map_from_design.build)."""
    out, open_runs = [], {}
    for j in range(h + 1):
        runs, i = set(), 0
        while j < h and i < w:
            if (i, j) in rock:
                i0 = i
                while i < w and (i, j) in rock:
                    i += 1
                runs.add((i0, i))
            else:
                i += 1
        for key in list(open_runs):
            if key not in runs:
                (i0, i1), j0 = key, open_runs.pop(key)
                x0, x1, y0, y1 = i0 - w / 2, i1 - w / 2, j0 - h / 2, j - h / 2
                out.append({"id": f"rock_{len(out) + 1}", "passable": False, "polygon": [[x0, y1], [x0, y0], [x1, y0], [x1, y1]]})
        for key in runs:
            open_runs.setdefault(key, j)
    return out


def main():
    name = sys.argv[1]
    m = json.load(open(os.path.join(HERE, "maps", f"{name}.json")))
    rock, w, h = map_rock(m)
    b = bare(rock, w, h)
    print(f"{name}: {len(b)} bare rock cells of {len(rock)}")
    if "--show" in sys.argv:
        k = sys.argv.index("--show")
        x0, x1, y0, y1 = map(int, sys.argv[k + 1:k + 5])
        for y in range(y1 - 1, y0 - 1, -1):
            j = int(y + h / 2)
            print(f"{y + 0.5:6.1f} " + "".join("B" if (int(x + w / 2), j) in b else "#" if (int(x + w / 2), j) in rock else "." for x in range(x0, x1)))


if __name__ == "__main__":
    main()
