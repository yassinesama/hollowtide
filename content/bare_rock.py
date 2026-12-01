"""Bare rock floor (22 Nov, card grey-floor; his shot: "where the rocks were taken off" the ground is a flat grey floor he wants as green
field to build on). The world (unity WorldGame.Terrain.cs, rules of 19 Nov) draws every rock cell as a flat grey slab 0.5 m high and stands
a big peak, 3 blocks (6 m) wide, on one 2 m block in nine: a block all rock, its corner cell at least 3 cells from open ground (rounded
depth/2 >= 2), on rows gy % 3 == 0 and columns (gx + gy // 3) % 3 == 0. The small rocks are off. So a rock cell no peak's footprint covers
is bare grey floor: it reads as a grey car park, not a mountain. This copies that rule.

bare(rock, w, h): the bare cells of a set of rock cells (i, j) on a w by h grid, j counted from the bottom row (the world's way).
Usage: python3 -I content/bare_rock.py <map> [--show x0 x1 y0 y1]   (metres, north up; "B" bare, "#" under a peak, "." open)"""
import heapq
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


CLEAR_CAP = 20   # metres: how far from a monster road the rock is looked for when its clearance is measured (the map check's corridor)


def road_clearance(tracks, rock, w, h):
    """The cells where rock may not be added because it would narrow a monster road: for each point along a road (every metre), the
    disk of cells closer to it than its nearest rock cell (up to CLEAR_CAP metres). Rock already stands outside every disk, so adding
    rock outside them never lowers the clearance of any point of any road."""
    by_row = {}
    for i, j in rock:
        by_row.setdefault(j, []).append(i)
    out = set()
    for tr in tracks:
        pts = tr["points"]
        for (ax, ay), (bx, by) in zip(pts, pts[1:]):
            n = max(1, int(((bx - ax) ** 2 + (by - ay) ** 2) ** 0.5))
            for k in range(n + 1):
                x, y = ax + (bx - ax) * k / n + w / 2, ay + (by - ay) * k / n + h / 2
                best = float(CLEAR_CAP)
                for j in range(max(0, int(y) - CLEAR_CAP), min(h, int(y) + CLEAR_CAP + 1)):
                    for i in by_row.get(j, ()):
                        d = ((i + 0.5 - x) ** 2 + (j + 0.5 - y) ** 2) ** 0.5
                        if d < best:
                            best = d
                r = int(best) + 1
                out.update((i, j) for i in range(int(x) - r, int(x) + r + 1) for j in range(int(y) - r, int(y) + r + 1)
                           if ((i + 0.5 - x) ** 2 + (j + 0.5 - y) ** 2) ** 0.5 < best)
    return out


def cuts(rock, patch):
    """True when taking the patch out of the rock would cut a rock mass in two."""
    return len(groups(rock - patch)) > len(groups(rock))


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


def place_of(c):
    """The lower left cell (bx, by) of the one peak place whose 6 by 6 footprint holds cell c (the places tile the ground: one every
    6 m each way, a band's places a block along from the band below's), or None for a cell no place holds."""
    for by in range(c[1] - 3, c[1] + 3):
        for bx in range(c[0] - 3, c[0] + 3):
            gx, gy = bx // 2, by // 2
            if bx % 2 or by % 2 or gy % 3 or (gx + gy // 3) % 3:
                continue
            if bx - 2 <= c[0] <= bx + 3 and by - 2 <= c[1] <= by + 3:
                return bx, by
    return None


def footprint(place):
    """The 6 by 6 cells a peak on the place (bx, by) covers."""
    bx, by = place
    return {(i, j) for i in range(bx - 2, bx + 4) for j in range(by - 2, by + 4)}


# The bare cells nothing may fix (his yes, 26 Nov, card no-grey-floor), as boxes in metres (x0, x1, y0, y1, why), a cell inside when
# x0 <= x < x1 and y0 <= y < y1. The map check lets these stand and nothing else. The world card draws such rock as low rocks.
KEPT_BARE = {"abbey": [
    (6, 8, -22, -14, "the rock strip beside the east ramp that anchors the ends of his walls: the ramp and its sides must not change"),
    (-26, -20, 2, 6, "rock the wall leak check puts back so a rift cannot walk round his walls; a peak would narrow the west road"),
    (-24, -18, 12, 14, "rock the wall leak check puts back so a rift cannot walk round his walls; a peak would narrow the west road"),
    (34, 38, -34, -32, "opening it moves rift_b's walk by 1.8 m, past WALK_SLACK; a peak would narrow its road")],
    "mountain-hold": [
    (16, 22, -1, 5, "the rock outcrop east of the start palisade: opening it opens a way round the walls the map starts with (audit.py wall_holes)")],
    "two-gates": [
    (-103, -85, -14, -10, "the south wall of the west rift's clearing: opening it moves the middle of the road's pinned end past what check.py allows"),
    (83, 101, -12, -10, "the south wall of the east rift's clearing: opening it moves the middle of the road's pinned end past what check.py allows")]}


def bare_unlisted(m, name):
    """The bare cells of a map that no KEPT_BARE box of that map lists, as (column, row) cells (map_rock's), and the grid's w and h."""
    rock, w, h = map_rock(m)
    stem = name[:-5] if name.endswith(".json") else name
    boxes = KEPT_BARE.get("abbey" if stem in ("abbey-hard", "abbey-tutorial", "abbey-start") else stem, [])   # 30 Nov: the same ground as the abbey
    left = {c for c in bare(rock, w, h)
            if not any(x0 <= c[0] - w / 2 + 0.5 < x1 and y0 <= c[1] - h / 2 + 0.5 < y1 for x0, x1, y0, y1, _why in boxes)}
    return left, w, h


def load(name):
    """A module of this folder, loaded by its path (the maker runs with -I, so nothing here is on the path)."""
    import importlib.util
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def road_tracks(m):
    """The monster roads a built map will be given (detail.add lays each one down the middle of its corridor), for open_map's tracks. A
    map with no game file of its own yet (a drawn map) cannot read them from one, so they are laid here on a copy: the same detail.add,
    the same seeded result, so the roads the opening was measured against are the roads the map check measures."""
    import copy
    scratch = copy.deepcopy(m)
    load("detail").add(scratch)
    return scratch["tracks"]


def walks(m, rock, w, h):
    """Metres each rift walks to the fire round this rock: 8 way steps over cells that are not rock, no cutting a rock corner. As
    {rift id: metres}, -1 for a rift that cannot reach it (content/rift_paths.py prints these)."""
    cell = lambda x, y: (int(x + w / 2), int(y + h / 2))
    fire = cell(*(m["hearthfire"]["pos"] if isinstance(m["hearthfire"], dict) else m["hearthfire"]))
    dist = {fire: 0.0}
    q = [(0.0, fire)]
    while q:
        d, c = heapq.heappop(q)
        if d > dist.get(c, 1e9):
            continue
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                n = (c[0] + dx, c[1] + dy)
                if n == c or not (0 <= n[0] < w and 0 <= n[1] < h) or n in rock:
                    continue
                if dx and dy and ((c[0] + dx, c[1]) in rock or (c[0], c[1] + dy) in rock):
                    continue
                nd = d + (1.414 if dx and dy else 1.0)
                if nd < dist.get(n, 1e9):
                    dist[n] = nd
                    heapq.heappush(q, (nd, n))
    return {r.get("id"): round(dist.get(cell(*(r.get("pos") or r.get("position"))), -1), 1) for r in m.get("rifts", [])}


WALK_SLACK = 1.0   # metres a rift's walk to the fire may move when bare floor is opened (his yes, 26 Nov: under 1 m is fine)


def same_walks(now, was):
    """True when every rift's walk is as long as it was, to within WALK_SLACK metres (a rift that could not reach the fire still cannot)."""
    return now.keys() == was.keys() and all(now[k] == was[k] if was[k] < 0 or now[k] < 0 else abs(now[k] - was[k]) < WALK_SLACK for k in was)


def road_centred(m, tracks, w, h):
    """A test of a rock, for open_map: the two ends of each monster road stay as near the middle of their path as check.py wants. The
    road is laid again on the new rock (detail.add) and finds its new middle, except the first and last END_ZONE metres, which stay
    pinned to the rift and the fire: a rim opened beside them leaves them off the middle, and check.py (terrain.track_verdict) allows
    only MIDDLE_SHARE of a road's metres more than MIDDLE_OFF off. Each probe is a metre of an end as laid on the rock before; across
    it (terrain.across's measure, cliffs and water counted as walls) the walls are measured on the changed rock. Returns a function of
    a rock giving, per road, how many probes are off the middle."""
    terrain = load("terrain")
    t = terrain.Terrain(m)
    shut = t.water   # water and raised ground's edges are walls too (terrain.across), on top of the rock this test changes
    roads = []
    for tr in tracks:
        pts = terrain.dense([tuple(p) for p in tr["points"]])
        probes = []
        for i in list(range(1, min(END_ZONE, len(pts) - 1))) + list(range(max(END_ZONE, len(pts) - END_ZONE), len(pts) - 1)):
            if terrain.in_bend(pts, i):
                continue
            (ax, ay), (bx, by) = pts[i - 1], pts[i + 1]
            ln = ((bx - ax) ** 2 + (by - ay) ** 2) ** 0.5 or 1.0
            probes.append((pts[i], (-(by - ay) / ln, (bx - ax) / ln), t.plateau_of.get(terrain.on_tile(*pts[i]), -1)))
        roads.append(probes)

    def reach(rock, p, d, floor):
        for k in range(1, int(terrain.MIDDLE_REACH / terrain.MIDDLE_STEP) + 1):
            x, y = p[0] + d[0] * k * terrain.MIDDLE_STEP, p[1] + d[1] * k * terrain.MIDDLE_STEP
            if abs(x) >= w / 2 or abs(y) >= h / 2:
                return k * terrain.MIDDLE_STEP
            i, j = int(x + w / 2), int(y + h / 2)
            c = (i - w / 2 + 0.5, j - h / 2 + 0.5)
            if (i, j) in rock or c in shut or t.plateau_of.get(c, -1) != floor:
                return k * terrain.MIDDLE_STEP
        return None

    def off_middle(rock):
        out = []
        for probes in roads:
            offs = [abs(one - other) / 2 for p, d, floor in probes for one, other in [(reach(rock, p, d, floor), reach(rock, p, (-d[0], -d[1]), floor))]
                    if one is not None and other is not None]
            out.append(sum(o > terrain.MIDDLE_OFF for o in offs))
        return out
    return off_middle


END_ZONE = 8      # metres at each end of a monster road that road_centred watches
ROAD_OFF = 0      # probes of one road's ends that may go off its middle when they were not (the check allows about 4 of 40, and a pinned end is off for several metres at once)


def walls_leaks(m, blocked, w, h, wall_sets):
    """The (set number, rift id) pairs where the rift reaches the fire past that set's walls over cells that are not blocked (a quick copy
    of wall_leak.leaks and of audit.py's wall_holes on the cells: four way steps, a wall is the edge between two cells). wall_sets: dicts
    with a "walls" list, his played bases or [the map's own "prebuilt"]. Opening bare rock may not add a pair to the ones there already
    are: a way round the walls would open, and the blocks a rift's route needs to stay out of them would have to come back as rock, a
    thin line of it nobody can cover with a peak."""
    cell = lambda p: (int(p[0] + w / 2), int(p[1] + h / 2))
    fire, out = cell(m["hearthfire"]["pos"]), set()
    for k, walls_of in enumerate(wall_sets):
        walls = set()   # a wall from (x, y) to (x, y + n) parts the tiles either side of the line x along its whole length (and the same across)
        for piece in walls_of["walls"]:
            (ax, ay), (bx, by) = piece["from"], piece["to"]
            for i in range(int(round(max(abs(bx - ax), abs(by - ay))))):
                if ax == bx:
                    y = min(ay, by) + i + 0.5
                    walls.add(frozenset({cell((ax - 0.5, y)), cell((ax + 0.5, y))}))
                else:
                    x = min(ax, bx) + i + 0.5
                    walls.add(frozenset({cell((x, ay - 0.5)), cell((x, ay + 0.5))}))
        for r in m["rifts"]:
            start = cell(r["pos"])
            seen, todo = {start}, [start]
            while todo and fire not in seen:
                c = todo.pop()
                for n in ((c[0] + 1, c[1]), (c[0] - 1, c[1]), (c[0], c[1] + 1), (c[0], c[1] - 1)):
                    if n in seen or n in blocked or not (0 <= n[0] < w and 0 <= n[1] < h) or frozenset({c, n}) in walls:
                        continue
                    seen.add(n)
                    todo.append(n)
            if fire in seen:
                out.add((k, r["id"]))
    return out


def fixed_cells(m, w, h, tracks, rock):
    """The cells where no rock may be added: where it would narrow a monster road (road_clearance), on raised ground and
    its slopes, on stone, ore and the groves he drew, under what the map starts with, and round the fire and the rifts."""
    cell = lambda x, y: (int(x + w / 2), int(y + h / 2))
    out = road_clearance(tracks, rock, w, h)

    def box(x, y, r):
        i, j = cell(x, y)
        out.update((i + a, j + b) for a in range(-r, r + 1) for b in range(-r, r + 1))
    terrain = load("terrain")
    for x, y in set(terrain.Terrain(m).plateau_of) | terrain.slope_tiles(m):
        out.add(cell(x, y))
    for n in m.get("nodes", []):
        if n["kind"] != "woods" or not any(t in n["id"] for t in ("_wood_", "_loose_")):   # filler trees go when rock comes
            box(*n["pos"], int(n.get("radius", 1)) + 1)
    pre = m.get("prebuilt") or {}
    for key in ("buildings", "splitters", "units"):
        for p in pre.get(key, []):
            box(*p["pos"], 2)
    for belt in pre.get("belts", []):
        for p in belt:
            box(*p, 1)
    for wall in pre.get("walls", []):
        (ax, ay), (bx, by) = wall["from"], wall["to"]
        for k in range(int(max(abs(bx - ax), abs(by - ay))) + 1):
            t = k / max(1, max(abs(bx - ax), abs(by - ay)))
            box(ax + (bx - ax) * t, ay + (by - ay) * t, 2)
    box(*(m["hearthfire"]["pos"] if isinstance(m["hearthfire"], dict) else m["hearthfire"]), 3)
    for r in m.get("rifts", []):
        box(*(r.get("pos") or r.get("position")), 3)
    return out


def settle(rock, w, h, safe, no_fill=frozenset(), frozen=frozenset(), may_open=True, rounds=8):
    """His rule (26 Nov, card no-grey-floor): no bare grey rock floor on any map, none. The bare cells are taken one peak place at a
    time (the 6 by 6 square a peak would cover). Each place's bare cells are opened as field, unless that would cut a mountain in
    two; else the rock grows to the whole footprint, so a peak stands there, unless that would add rock where none may be (no_fill);
    else, last, they are opened even if that cuts the mountain, and if that is not safe either, each piece of them on its own. A
    change is made only when it leaves fewer bare cells, covers or removes the cells it was made for, and safe(rock) says it keeps
    what must stay (the rifts' walks). frozen: cells nothing may change, open or rock. may_open False: rock only ever grows (a map
    whose walls must keep holding). Again until a round changes nothing. Returns the rock and how many cells were opened, filled and
    left (the bare cells nothing could fix)."""
    opened = filled = 0
    for _ in range(rounds):
        bare_now = bare(rock, w, h)
        count = len(bare_now)
        by_place = {}
        for c in bare_now:
            by_place.setdefault(place_of(c), set()).add(c)
        changed = False

        def apply(how, cand, cells, n):
            nonlocal rock, count, opened, filled
            after = bare(cand, w, h)
            if len(after) >= count or cells & after or not safe(cand):
                return False
            rock, count = cand, len(after)
            opened, filled = opened + (n if how == "open" else 0), filled + (n if how == "fill" else 0)
            return True

        for place in sorted(by_place, key=lambda p: (p is None, p)):
            cells = by_place[place] & rock
            if not cells or cells & frozen:
                continue
            if may_open and not cuts(rock, cells) and apply("open", rock - cells, cells, len(cells)):
                changed = True
                continue
            grow = {c for c in footprint(place) - rock if 0 <= c[0] < w and 0 <= c[1] < h} if place is not None else set()
            if grow and not grow & (no_fill | frozen) and apply("fill", rock | grow, cells, len(grow)):
                changed = True
                continue
            if not may_open:
                continue
            if apply("open", rock - cells, cells, len(cells)):   # cuts the mountain
                changed = True
                continue
            for piece in sorted(groups(cells), key=min):
                if len(groups(cells)) > 1 and apply("open", rock - piece, piece, len(piece)):
                    changed = True
        if not changed:
            break
    return rock, opened, filled, len(bare(rock, w, h))


def open_map(m, tracks, frozen=frozenset()):
    """His rule (26 Nov, card no-grey-floor, after his "yes all" of 22 Nov that left the floor beside roads and the thin ridges): settle
    the rock of a built map (one metre tiles) so no bare grey floor is left, then write its rock back as rectangles of cells, the way the
    designer's builder does (the world and the sim read rock cell by cell). tracks: the monster roads to keep clear (the game's file's,
    since the map's own are laid later). Every rift's walk keeps its length to within WALK_SLACK. Says how many cells were opened,
    filled and left bare."""
    rock, w, h = map_rock(m)
    walk = walks(m, rock, w, h)
    off_middle = road_centred(m, tracks, w, h)
    was = off_middle(rock)
    centred = lambda r: all(n <= max(o, ROAD_OFF) for n, o in zip(off_middle(r), was))
    fixed = fixed_cells(m, w, h, tracks, rock)
    sets = [m["prebuilt"]] if (m.get("prebuilt") or {}).get("walls") else []   # the walls the map starts with must keep closing the fire
    t = load("terrain").Terrain(dict(m, mountains=[]))   # what no foot crosses besides the rock: thick forest, water but its fords, high ground (nothing climbs)
    still = {(int(x + w / 2 - 0.5), int(y + h / 2 - 0.5)) for x, y in t.rock | (t.water - t.fords) | set(t.plateau_of)}
    leaking = walls_leaks(m, rock | still, w, h, sets)
    closed = lambda r: walls_leaks(m, r | still, w, h, sets) <= leaking
    rock, opened, filled, left = settle(rock, w, h, lambda r: same_walks(walks(m, r, w, h), walk) and centred(r) and closed(r), fixed, frozen)
    m["mountains"] = rectangles(rock, w, h)
    return opened, filled, left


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
