"""A playable map from a hand drawn design (18 Nov, Yassine designs maps on shift-sound's page). The design file is
content/maps/designs/<name>.map.json:
  {"version": 1, "name": "my-map", "width": W, "height": H, "rows": [H strings of W letters, row 0 is the north edge],
   "base": [x, y], "rifts": [{"id", "pos": [x, y], "deadRadius", "widthTiles"?, "opensNight"?}],
   "keep": {"waves": "<map>"}?, "waves"?, "moons"?, "startPile"?, "startLevel"?}
Tiles are 1 m, origin at the centre, y north: the tile in column c of row r has its centre at x = -W/2 + c + 0.5,
y = H/2 - r - 0.5. Letters: "#" rock, "." flat, "^" plateau top, "/" ramp (a plateau tile you can walk on and off by),
"T" a tree, "s" stone (one quarry per patch), "i" iron, "c" coal, "u" copper (one node per patch).
Writes content/maps/<name>.json and prints each rift's walking and flying seconds; on a refusal it exits 1 with one plain
line per reason and leaves any older map file as it was.
Usage: python3 -I content/map_from_design.py content/maps/designs/<name>.map.json"""
import heapq
import json
import math
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
LETTERS = {"#", ".", "^", "/", "T", "s", "i", "c", "u"}
ORES = {"s": "quarry", "i": "iron", "c": "coal", "u": "copper"}
RUNNER, BAT = 4.5, 5.0          # metres a second: the runner walks, the bat flies
BASE = 6                        # the base is 6 by 6 tiles
TREE_WOOD = 40                  # wood in one tree, as the hand made maps
ORE_PER_TILE = 60               # stone or ore in a patch, per tile


def refuse(reasons):
    for r in reasons:
        print(r)
    sys.exit(1)


def patches(cells):
    """Connected groups (4 way) of a set of (col, row)."""
    left, out = set(cells), []
    while left:
        start = left.pop()
        group, todo = {start}, [start]
        while todo:
            c, r = todo.pop()
            for n in ((c + 1, r), (c - 1, r), (c, r + 1), (c, r - 1)):
                if n in left:
                    left.discard(n)
                    group.add(n)
                    todo.append(n)
        out.append(group)
    return out


def outline(group, X, Y):
    """The outline of a group of tiles as one polygon in metres, or None when the group has a hole (two loops)."""
    edges = {}
    for c, r in group:
        x0, y1 = X(c), Y(r)
        x1, y0 = x0 + 1, y1 - 1
        if (c, r - 1) not in group:
            edges[(x1, y1)] = (x0, y1)      # north side, walked west
        if (c - 1, r) not in group:
            edges[(x0, y1)] = (x0, y0)      # west side, walked south
        if (c, r + 1) not in group:
            edges[(x0, y0)] = (x1, y0)      # south side, walked east
        if (c + 1, r) not in group:
            edges[(x1, y0)] = (x1, y1)      # east side, walked north
    start = min(edges)
    loop, p = [start], edges[start]
    seen = 1
    while p != start:
        loop.append(p)
        p = edges[p]
        seen += 1
    if seen != len(edges):
        return None
    pts = [loop[i] for i in range(len(loop)) if not _straight(loop[i - 1], loop[i], loop[(i + 1) % len(loop)])]
    return [list(q) for q in pts]


def _straight(a, b, c):
    return (b[0] - a[0]) * (c[1] - b[1]) == (b[1] - a[1]) * (c[0] - b[0])


def walk(m):
    """Shortest walk in metres from each rift to the base, 8 way on a half metre grid, never cutting a rock corner."""
    W, H, st = m["width"], m["height"], 0.5
    nx, ny = int(W / st), int(H / st)
    rects = [mt["polygon"] for mt in m["mountains"]] + [p["polygon"] for p in m["plateaus"]]

    def inside(poly, x, y):
        c, j = False, len(poly) - 1
        for i in range(len(poly)):
            (xi, yi), (xj, yj) = poly[i], poly[j]
            if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
                c = not c
            j = i
        return c
    blocked = [[any(inside(p, -W / 2 + (i + 0.5) * st, -H / 2 + (j + 0.5) * st) for p in rects) for j in range(ny)] for i in range(nx)]
    cell = lambda p: (min(nx - 1, int((p[0] + W / 2) / st)), min(ny - 1, int((p[1] + H / 2) / st)))
    s = cell(m["hearthfire"]["pos"])
    dist, heap = {s: 0.0}, [(0.0,) + s]
    moves = [(dx, dy, math.hypot(dx, dy) * st) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if dx or dy]
    while heap:
        d, i, j = heapq.heappop(heap)
        if d > dist[(i, j)]:
            continue
        for dx, dy, c in moves:
            a, b = i + dx, j + dy
            if 0 <= a < nx and 0 <= b < ny and not blocked[a][b] and not (dx and dy and (blocked[i + dx][j] or blocked[i][j + dy])):
                if d + c < dist.get((a, b), 1e18):
                    dist[(a, b)] = d + c
                    heapq.heappush(heap, (d + c, a, b))
    return {r["id"]: dist.get(cell(r["pos"])) for r in m["rifts"]}


def resource_nodes(rows, W, H):
    """The trees, stone and ore a drawing makes, as map nodes. One home for the counting: build() uses it, and so does the map sheet
    tool (content/map_sheet.py) when it measures a drawing the builder refuses for another reason (a plateau with a hole)."""
    X = lambda c: -W / 2 + c
    Y = lambda r: H / 2 - r
    at = lambda c, r: rows[r][c] if 0 <= r < H and 0 <= c < W else "#"
    tile = lambda p: (int(math.floor(p[0] + W / 2)), int(math.floor(H / 2 - p[1])))
    cells = {ch: {(c, r) for r in range(H) for c in range(W) if rows[r][c] == ch} for ch in LETTERS}
    # A tree is 2 by 2 m in the game, centred on a tile corner: each T tile snaps to the 2 m lattice, one tree per lattice
    # point, and each patch of T is one grove (woods_<n>_<k>, as check.py names groves).
    nodes = []
    for k, group in enumerate(patches(cells["T"]), 1):
        spots = sorted({(2 * round((X(c) + 0.5) / 2), 2 * round((Y(r) - 0.5) / 2)) for c, r in group})
        # a tree covers the four tiles round its corner: none of them may be rock, plateau, stone or ore (18 Nov, shift-sound:
        # the abbey turned into a design has trees on 1 m tiles beside rock, and the snap moved some onto it)
        spots = [(x, y) for x, y in spots if all(at(*tile((x + dx, y + dy))) in (".", "T") for dx in (-0.5, 0.5) for dy in (-0.5, 0.5))]
        nodes += [{"id": f"woods_{k}_{i + 1}", "kind": "woods", "pos": [x, y], "radius": 1.0, "amount": TREE_WOOD, "purity": 1.0}
                  for i, (x, y) in enumerate(spots)]
    for ch, kind in ORES.items():
        for k, group in enumerate(patches(cells[ch]), 1):
            cx = sum(X(c) + 0.5 for c, r in group) / len(group)
            cy = sum(Y(r) - 0.5 for c, r in group) / len(group)
            nodes.append({"id": f"{kind}_{k}", "kind": kind, "pos": [round(cx), round(cy)],
                          "radius": round(max(1.0, math.sqrt(len(group) / math.pi)), 2), "amount": ORE_PER_TILE * len(group), "purity": 1.0})
    rocks = [n for n in nodes if n["kind"] != "woods"]
    nodes = [n for n in nodes if n["kind"] != "woods" or all(math.dist(n["pos"], o["pos"]) >= n["radius"] + o["radius"] for o in rocks)]
    return nodes


def build(design):
    why = []
    name = design.get("name", "")
    if not re.fullmatch(r"[a-z0-9-]+", name or ""):
        why.append(f"the name \"{name}\" must be lowercase letters, digits and hyphens")
    if name.endswith("-design"):
        why.append(f"the name \"{name}\" may not end in -design: that ending is kept for the wave page's files")
    W, H, rows = design.get("width"), design.get("height"), design.get("rows", [])
    if len(rows) != H or any(len(r) != W for r in rows):
        why.append(f"the drawing must be {H} rows of {W} letters; it has {len(rows)} rows")
        refuse(why)
    bad = sorted({ch for r in rows for ch in r} - LETTERS)
    if bad:
        why.append(f"unknown letters {' '.join(bad)}: use # . ^ / T s i c u")
    X = lambda c: -W / 2 + c
    Y = lambda r: H / 2 - r
    at = lambda c, r: rows[r][c] if 0 <= r < H and 0 <= c < W else "#"
    tile = lambda p: (int(math.floor(p[0] + W / 2)), int(math.floor(H / 2 - p[1])))
    cells = {ch: {(c, r) for r in range(H) for c in range(W) if rows[r][c] == ch} for ch in LETTERS}

    # Rock: one rectangle per run of rock in a row, runs stacked into taller rectangles when they line up.
    mountains, open_runs = [], {}
    for r in range(H + 1):
        runs, c = set(), 0
        while r < H and c < W:
            if rows[r][c] == "#":
                c0 = c
                while c < W and rows[r][c] == "#":
                    c += 1
                runs.add((c0, c))
            else:
                c += 1
        for key in list(open_runs):
            if key not in runs:
                (c0, c1), r0 = key, open_runs.pop(key)
                mountains.append({"id": f"rock_{len(mountains) + 1}", "passable": False,
                                  "polygon": [[X(c0), Y(r0)], [X(c0), Y(r)], [X(c1), Y(r)], [X(c1), Y(r0)]]})
        for key in runs:
            open_runs.setdefault(key, r)

    # Plateaus: each patch of ^ and / tiles, its outline, its ramps (a / side touching flat ground).
    plateaus = []
    for k, group in enumerate(patches(cells["^"] | cells["/"]), 1):
        poly = outline(group, X, Y)
        if poly is None:
            why.append(f"plateau {k} (around x {X(min(group)[0]):.0f}, y {Y(min(group)[1]):.0f}) has a hole in it")
            continue
        ramps = []
        for c, r in sorted(group & cells["/"]):
            for (dc, dr), side in (((0, -1), [[X(c), Y(r)], [X(c) + 1, Y(r)]]), ((0, 1), [[X(c), Y(r) - 1], [X(c) + 1, Y(r) - 1]]),
                                   ((-1, 0), [[X(c), Y(r)], [X(c), Y(r) - 1]]), ((1, 0), [[X(c) + 1, Y(r)], [X(c) + 1, Y(r) - 1]])):
                if at(c + dc, r + dr) in (".", "T", "s", "i", "c", "u"):
                    ramps.append(side)
        if not ramps:
            why.append(f"plateau {k} (around x {X(min(group)[0]):.0f}, y {Y(min(group)[1]):.0f}) has no ramp: put a / on its edge next to flat ground")
        plateaus.append({"id": f"plateau_{k}", "polygon": poly, "ramps": _merge(ramps), "height": 3})
    for c, r in cells["/"]:
        if not any(at(c + dc, r + dr) == "^" for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1))) and not any(at(c + dc, r + dr) == "/" for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1))):
            why.append(f"the ramp at x {X(c):.0f}, y {Y(r):.0f} touches no plateau")
    if len(plateaus) > 255:
        why.append("at most 255 plateaus on a map")

    nodes = resource_nodes(rows, W, H)

    # The base and the rifts.
    bx, by = design.get("base", [0, 0])
    for c in range(int(math.floor(bx - BASE / 2 + W / 2)), int(math.floor(bx + BASE / 2 + W / 2))):
        for r in range(int(math.floor(H / 2 - by - BASE / 2)), int(math.floor(H / 2 - by + BASE / 2))):
            if at(c, r) != ".":
                why.append(f"the base's 6 by 6 ground must be flat; x {X(c):.0f}, y {Y(r):.0f} is \"{at(c, r)}\"")
                break
        else:
            continue
        break
    rifts, zones = [], []
    for rf in design.get("rifts", []):
        c, r = tile(rf["pos"])
        if at(c, r) == "#":
            why.append(f"rift {rf['id']} stands on rock")
        rad = rf.get("deadRadius", 10)
        zones.append({"zone": "rift", "polygon": [[round(rf["pos"][0] + rad * math.cos(a * math.pi / 8), 2), round(rf["pos"][1] + rad * math.sin(a * math.pi / 8), 2)] for a in range(16)]})
        rifts.append({"id": rf["id"], "pos": list(rf["pos"]), "widthTiles": rf.get("widthTiles", 12), "opensNight": rf.get("opensNight", 0)})
        if rf.get("side"):
            rifts[-1]["side"] = rf["side"]   # the side the advice lines name ("an attack from the west")
    if not rifts:
        why.append("a map needs at least one rift")

    # Waves, moons and the start from the kept map.
    keep = {}
    kname = (design.get("keep") or {}).get("waves")
    if kname:
        kp = os.path.join(HERE, "maps", kname + ".json")
        if not os.path.exists(kp):
            why.append(f"keep: there is no map called {kname}")
        else:
            keep = json.load(open(kp))
            used = {rid for n in keep.get("waves", {}).get("nights", []) for rid in n.get("byRift", {})}
            used |= {b["rift"] for n in keep.get("waves", {}).get("nights", []) for b in n.get("bosses", [])}
            missing = sorted(used - {r["id"] for r in rifts})
            if missing:
                why.append(f"the {kname} waves come from {', '.join(sorted(used))}: name your rifts the same (missing {', '.join(missing)})")
    if design.get("waves"):
        own = design["waves"].get("nights", [])
        used = {rid for n in own for rid in n.get("byRift", {})} | {b["rift"] for n in own for b in n.get("bosses", [])}
        missing = sorted(used - {r["id"] for r in rifts})
        if missing:
            why.append(f"the drawing's own waves use rifts {', '.join(missing)} that it does not have")
    if why:
        refuse(why)

    m = {"lengthsIn": "tiles", "tileMetres": 1, "name": design.get("title", name), "width": W, "height": H, "origin": "centre",
         "maxRing": keep.get("maxRing", 2), "hearthfire": {"pos": [bx, by]}, "startRevealRadius": math.ceil(math.hypot(W, H) / 2),
         "fireClearTiles": 0, "blightMetres": keep.get("blightMetres", 10.0),
         "startLevel": design.get("startLevel", keep.get("startLevel", 1)), "startPile": design.get("startPile", keep.get("startPile", {"wood": 80})),
         "opensAtNight": keep.get("opensAtNight", False), "noWin": keep.get("noWin", True), "riftsAlwaysVisible": True,
         "nodes": nodes, "water": [], "forest": [], "mountains": mountains, "plateaus": plateaus, "rifts": rifts, "ruins": [],
         "groundZones": zones, "designedFrom": f"maps/designs/{name}.map.json"}
    for k in ("moons", "waves", "nodeKinds"):   # 1 Dec: "nodeKinds", the map's own tree and rock numbers (sim Sim.cs), live with no build
        if k in keep:
            m[k] = keep[k]
        if k in design:
            m[k] = design[k]   # a drawing that carries its own waves (the map sheet tool writes them from its schedule) wins over a kept map's
    lengths = walk(m)
    far = [f"rift {rid} has no walking road to the base" for rid, d in lengths.items() if d is None]
    if far:
        refuse(far)
    return name, m, lengths


def _merge(sides):
    """Ramp sides on one line that touch become one ramp."""
    lines = {}
    for s in sides:
        a, b = sorted([tuple(s[0]), tuple(s[1])])
        upright = a[0] == b[0]
        key = (upright, a[0] if upright else a[1])          # the line it lies on
        lines.setdefault(key, []).append((a, b))
    out = []
    for (upright, _), segs in sorted(lines.items()):
        segs.sort()
        cur = list(segs[0])
        for a, b in segs[1:]:
            if a == cur[1]:
                cur[1] = b
            else:
                out.append(cur)
                cur = [a, b]
        out.append(cur)
    return [[list(a), list(b)] for a, b in out]


def main():
    design = json.load(open(sys.argv[1]))
    name, m, lengths = build(design)
    import importlib.util   # -I leaves this folder off sys.path, so the menu words (FTT-267) are loaded by path
    spec = importlib.util.spec_from_file_location("menu_words", os.path.join(HERE, "menu_words.py"))
    words = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(words)
    words.apply(name, m)
    path = os.path.join(HERE, "maps", name + ".json")
    old = open(path).read() if os.path.exists(path) else None
    tmp = path + ".new"
    with open(tmp, "w") as f:
        json.dump(m, f, indent=1)
    os.replace(tmp, path)
    out = subprocess.run([sys.executable, "-I", os.path.join(HERE, "check.py")], capture_output=True, text=True)
    bad = sorted({re.sub(r"^(base files|ring \d+ view): ", "", line.strip()) for line in out.stdout.splitlines() if name + ".json" in line})
    if out.returncode != 0 and bad:
        if old is None:
            os.remove(path)
        else:
            with open(tmp, "w") as f:
                f.write(old)
            os.replace(tmp, path)
        refuse(bad)
    fx, fy = m["hearthfire"]["pos"]
    for r in m["rifts"]:
        crow = math.hypot(r["pos"][0] - fx, r["pos"][1] - fy)
        print(f"{r['id']}: walk {lengths[r['id']]:.0f} m, {lengths[r['id']] / RUNNER:.0f} s for a runner; fly {crow:.0f} m, {crow / BAT:.0f} s for a bat")
    print(f"wrote maps/{name}.json")


if __name__ == "__main__":
    main()
