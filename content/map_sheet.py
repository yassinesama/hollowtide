"""Map sheet, first version (26 Nov, his words: "a tool that helps us create a map properly defined").

Two halves, one file:
  draw     a sheet (a small JSON of rules: size, the base clearing, each front's road widths, pockets, how many trees and rocks)
           becomes a drawing in the map designer's own format (content/maps/designs/<name>.map.json letters) and a picture.
  measure  any drawing (this one, or the abbey's) becomes numbers: room to build, trees and the camps they keep busy, rock deposits
           and how far they are, and per rift the road's length, the seconds each monster walks it, its narrowest point and how
           long a wall closes it near the base. With a second drawing the two are printed side by side.
The drawing is checked by the game's own builder (content/map_from_design.py build(), nothing written into content/).
Numbers of the game (speeds, wall price, camp cap, mines per deposit) are read from the content rows, none typed here.

Usage (from the repo root):
  make map-sheet-draw SHEET=content/maps/designs/two-gates.sheet.json      (writes the drawing beside the sheet, the picture in tmp/map-sheet/)
  make map-sheet-measure DESIGN="content/maps/designs/two-gates.map.json content/maps/designs/abbey-copy.map.json"
  python3 -I content/map_sheet.py waves content/maps/designs/two-gates.sheet.json   (only the drawing's waves from the sheet's calc
           block: its schedule, "nightScale" and "days"; then python3 -I content/safe_map.py two-gates)
"""
import heapq
import json
import math
import os
import random
import sys

CONTENT = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(CONTENT)
PICTURES = os.path.join(ROOT, "tmp", "map-sheet")   # throwaway output goes under tmp/ (git ignores it)
sys.path.insert(0, CONTENT)

LOW = set(".Tsicu")


def rows_of(name):
    with open(os.path.join(CONTENT, name + ".json")) as f:
        return json.load(f)


# ----- draw -----

def superellipse(x, y, cx, cy, a, b):
    return abs((x - cx) / a) ** 4 + abs((y - cy) / b) ** 4


class Canvas:
    def __init__(self, W, H, seed):
        self.W, self.H, self.rng = W, H, random.Random(seed)
        self.g = [["#"] * W for _ in range(H)]
        self.region = {}                                  # (c, r) -> the name of what carved it
        self.edge_seen = set()                            # the road edge tiles fill_wood_in_sight has offered trees (road_edge), whatever the rock did since
        self.ph = [self.rng.uniform(0, 6.28) for _ in range(8)]

    def x(self, c): return c - self.W / 2 + 0.5
    def y(self, r): return self.H / 2 - r - 0.5
    def col(self, x): return int(math.floor(x + self.W / 2))
    def row(self, y): return int(math.floor(self.H / 2 - y))

    def wob(self, t, k, amp):
        """A gentle seeded wobble so edges are not ruler straight."""
        return amp * (math.sin(t * 0.21 + self.ph[k]) + 0.6 * math.sin(t * 0.47 + self.ph[k + 1])) / 1.6

    def put(self, c, r, ch, region=None, only=None):
        if 1 <= c < self.W - 1 and 1 <= r < self.H - 1 and (only is None or self.g[r][c] in only):
            self.g[r][c] = ch
            if region:
                self.region[(c, r)] = region

    def blob(self, cx, cy, a, b, region):
        for r in range(self.H):
            for c in range(self.W):
                if superellipse(self.x(c), self.y(r), cx, cy, a + self.wob(r, 0, 1.2), b + self.wob(c, 2, 1.2)) <= 1:
                    self.put(c, r, ".", region)

    def corridor(self, x0, y0, x1, y1, width, region):
        n = int(max(abs(x1 - x0), abs(y1 - y0))) * 2 + 1
        for i in range(n + 1):
            px, py = x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n
            for dx in range(-width, width + 1):
                for dy in range(-width, width + 1):
                    if dx * dx + dy * dy <= (width / 2) ** 2:
                        self.put(self.col(px + dx), self.row(py + dy), ".", region)


def road_shape(sheet, side):
    """(centre y at x, width at x) of one front's road, from the base clearing's edge out to its rift."""
    f, sign = sheet["fronts"][side], (1 if side == "east" else -1)
    x0, x1 = sheet["bowl"]["halfWidth"] - 2, sheet["width"] / 2 - 14
    span = x1 - x0

    def centre(ax):
        t = min(1.0, max(0.0, (ax - x0 - f["mouthRun"]) / (span - f["mouthRun"])))
        return f["bend"] * (1 - math.cos(2 * math.pi * t)) / 2

    def width(ax):
        d = ax - x0
        if d < f["mouthRun"]:
            return f["mouth"]
        taper = min(1.0, (d - f["mouthRun"]) / 8)
        w = f["mouth"] + (f["road"] - f["mouth"]) * taper
        nd = abs(ax - f["neckAt"])
        if nd < 10:
            w = min(w, f["neck"] + (f["road"] - f["neck"]) * max(0.0, (nd - 3) / 7))
        return w
    return sign, x0, x1, centre, width


def draw(sheet, with_waves=True):
    return draw_canvas(sheet, with_waves)[0]


def road_edge(cv, keep):
    """The tiles of the keepout (keepout_tiles) that a tree may stand on: open ground within three tiles of rock or high ground. A road
    wider than the wood-in-sight rule's lane leaves open tiles that only its outer edge can serve, so the edge may hold trees, the middle
    never (fill_wood_in_sight puts them there and records them in cv.edge_seen; the test of the drawing holds the keepout minus those)."""
    wall = lambda c, r: any(cv.g[r + j][c + i] in "#^" for i in range(-3, 4) for j in range(-3, 4) if 0 < r + j < cv.H and 0 < c + i < cv.W)
    return {(c, r) for c, r in keep if cv.g[r][c] == "." and wall(c, r)}


def keepout_tiles(cv):
    """The tiles of every road, doorway and rift clearing with a one tile margin: nothing is placed on them."""
    out = set()
    for (c, r), name in cv.region.items():
        if name.endswith(" road") or name.endswith(" door") or name.endswith(" rift"):   # a rift's clearing is bare earth (check.py)
            out |= {(c + i, r + j) for i in (-1, 0, 1) for j in (-1, 0, 1)}
    return out


def settle_rock(cv, sheet, rifts):
    """Every map opens its bare rock floor as field (check.py check_bare_rock, bare_rock.open_map: his "yes all" of 22 Nov), and that
    moves the rock's edge, in places by a peak's footprint. Done here, on the carved ground and before anything is placed, so the trees,
    the rocks and the ground he builds on are laid on the edge the game will keep, not cut by it afterwards. The game's own
    function does it; the rock it leaves is written back into the rows (a peak footprint may add rock on flat ground, never on high)."""
    import bare_rock
    import map_from_design as MFD
    design = {"version": 1, "name": sheet["name"], "width": cv.W, "height": cv.H, "base": [0, 0], "rifts": rifts,
              "rows": ["".join(r) for r in cv.g]}
    try:
        _name, m, _len = MFD.build(design)
    except SystemExit:
        print("draw: the carved ground is refused by the builder (lines above); the rock edge is left as drawn", file=sys.stderr)
        return
    bare_rock.open_map(m, bare_rock.road_tracks(m))
    rock, _w, _h = bare_rock.map_rock(m)
    for r in range(cv.H):
        for c in range(cv.W):
            now = (c, cv.H - 1 - r) in rock
            if cv.g[r][c] == "#" and not now:
                cv.g[r][c] = "."
            elif cv.g[r][c] == "." and now:
                cv.g[r][c] = "#"


def things_touching(cv, tiles):
    """The groves and ore patches (8 way connected tiles of one letter) that have a tile in `tiles`, as lists of (column, row)."""
    seen, out = set(), []
    for c0, r0 in sorted(tiles):
        if (c0, r0) in seen:
            continue
        ch, patch, todo = cv.g[r0][c0], [], [(c0, r0)]
        seen.add((c0, r0))
        while todo:
            c, r = todo.pop()
            patch.append((c, r))
            for i in (-1, 0, 1):
                for j in (-1, 0, 1):
                    n = (c + i, r + j)
                    if n not in seen and 0 <= n[1] < cv.H and 0 <= n[0] < cv.W and cv.g[n[1]][n[0]] == ch:
                        seen.add(n)
                        todo.append(n)
        out.append(patch)
    return out


def settle_with_things(cv, design, rounds=6):
    """The same opening of bare rock, now with the trees and rocks on the map: the game's build (hand_maps.write) will run open_map on
    exactly this map with its roads walked round the trees, so it is run here on the same until it changes nothing. Rock it adds over a
    tree or a patch of stone or ore takes that thing away; the wood in sight is filled again after."""
    import bare_rock
    import map_from_design as MFD
    for _ in range(rounds):
        design["rows"] = ["".join(r) for r in cv.g]
        try:
            _name, m, _len = MFD.build(design)
        except SystemExit:
            print("draw: the drawing is refused by the builder (lines above)", file=sys.stderr)
            return
        # trees and ore in ground nobody can walk to (opening bare rock can leave a flat pocket shut in by rock) go whole
        import terrain
        t = terrain.Terrain(m)
        seen = t.flood(m["hearthfire"]["pos"], "summer")
        lost = {(c, r) for r in range(cv.H) for c in range(cv.W) if cv.g[r][c] in "Tsicu" and not t.reaches(seen, (c - cv.W / 2 + 0.5, cv.H / 2 - r - 0.5))}
        # a grove must be one piece, tree to tree in steps of two tiles (check.py check_groves): the builder drops a tree whose four
        # tiles are not all open, which can cut a grove; such a grove goes whole
        groves, at = {}, {}
        for n in m["nodes"]:
            if n["kind"] == "woods":
                gid = n["id"].rsplit("_", 1)[0]
                groves.setdefault(gid, set()).add(tuple(n["pos"]))
                at[tuple(n["pos"])] = (int(math.floor(n["pos"][0] + cv.W / 2)), int(math.floor(cv.H / 2 - n["pos"][1])))
        for gid, pos in groves.items():
            start = next(iter(pos))
            seen_g, todo = {start}, [start]
            while todo:
                x, y = todo.pop()
                for dx in (-2, 0, 2):
                    for dy in (-2, 0, 2):
                        q = (x + dx, y + dy)
                        if q in pos and q not in seen_g:
                            seen_g.add(q)
                            todo.append(q)
            if len(seen_g) != len(pos):
                lost |= {at[q] for q in pos if cv.g[at[q][1]][at[q][0]] == "T"}
        if lost:
            for patch in things_touching(cv, lost):
                for c, r in patch:
                    cv.g[r][c] = "."
            fill_wood_in_sight(cv, design)
            continue
        opened, filled, _necks = bare_rock.open_map(m, bare_rock.road_tracks(m))
        if not opened and not filled:
            return
        rock, _w, _h = bare_rock.map_rock(m)
        hit = {(c, r) for r in range(cv.H) for c in range(cv.W) if cv.g[r][c] in "Tsicu" and (c, cv.H - 1 - r) in rock}
        for patch in things_touching(cv, hit):   # a grove or a patch of ore the new rock cuts is taken away whole, never left in pieces
            for c, r in patch:
                cv.g[r][c] = "."
        for r in range(cv.H):
            for c in range(cv.W):
                now = (c, cv.H - 1 - r) in rock
                if cv.g[r][c] == "#" and not now:
                    cv.g[r][c] = "."
                elif cv.g[r][c] == "." and now:
                    cv.g[r][c] = "#"
        fill_wood_in_sight(cv, design)
    print("draw: the rock edge did not settle in the rounds given", file=sys.stderr)


def trim_thin_ground(cv):
    """Raised ground he can build on is 3 tiles wide or it is not there (terrain.USABLE_WIDTH, the game's rule; check.py refuses a map
    with a strip that holds a tower and is narrower). A sliver of high ground left where a ledge meets a road's pinch or a rift's clearing
    goes back to rock. The rule's own functions (terrain.too_thin, pieces, holds_tower) find the slivers; repeated until none is left."""
    import terrain
    while True:
        top = {(c, r) for r in range(cv.H) for c in range(cv.W) if cv.g[r][c] == "^"}
        thin = [g for g in terrain.pieces(terrain.too_thin(top)) if terrain.holds_tower(g)]
        if not thin:
            return
        for group in thin:
            for c, r in group:
                cv.g[r][c] = "#"


def fill_wood_in_sight(cv, design, trees=8, rounds=80):
    """check.py wants a tree in sight (clusters.NEAR tiles) from every open tile outside the clearings and the roads. The game's own
    function (clusters.far_from_trees) names the open tiles that have none; a grove goes on the nearest free ground to the first of them,
    again until none is left. The drawing and the canvas are changed."""
    import clusters
    import map_from_design as MFD
    import terrain
    keep = keepout_tiles(cv)
    for _ in range(rounds):
        design["rows"] = ["".join(r) for r in cv.g]
        _name, m, _len = MFD.build(design)
        t = terrain.Terrain(m)
        seen = t.flood(m["hearthfire"]["pos"], "summer")
        far = [p for p in clusters.far_from_trees(m, t) if t.reaches(seen, p)]   # a pocket nobody can walk to is filled by the build (hand_maps)
        if not far:
            return
        x, y = far[0]
        c0, r0 = cv.col(x), cv.row(y)
        # A grove goes beside the road, never on it. A road wider than the filler rule's lane leaves open tiles with no tree in sight
        # that only its outer edge can serve: the three outermost tiles against a cliff or rock wall may hold trees then (the middle never).
        edge = road_edge(cv, keep)
        cv.edge_seen |= edge   # the tiles a tree may stand on, as they were when it went there (opening rock later moves the rock they were near)
        spots = sorted(((c, r) for r in range(max(1, r0 - 11), min(cv.H - 1, r0 + 12)) for c in range(max(1, c0 - 11), min(cv.W - 1, c0 + 12))
                        if cv.g[r][c] == "." and ((c, r) not in keep or (c, r) in edge)), key=lambda p: (p in edge, math.hypot(p[0] - c0, p[1] - r0)))
        for c, r in spots:
            if grove(cv, c, r, trees, keep - edge) >= 3:
                break
        else:
            print(f"draw: no room for a grove near ({x}, {y})", file=sys.stderr)
            return
    print("draw: still open tiles with no tree in sight after the groves", file=sys.stderr)


def draw_canvas(sheet, with_waves=True):
    """The drawing and the canvas it was laid on (the canvas knows which tiles belong to a road or a doorway)."""
    W, H = sheet["width"], sheet["height"]
    cv = Canvas(W, H, sheet.get("seed", 1))
    b = sheet["bowl"]
    cv.blob(0, 0, b["halfWidth"], b["halfHeight"], "base")
    rifts = []
    for k, side in enumerate(("west", "east")):
        sign, x0, x1, centre, width = road_shape(sheet, side)
        ax = x0
        while ax <= x1:
            yc, w = centre(ax), width(ax) + cv.wob(ax, 4 + k, 1.0)
            for i in range(int(-w), int(w) + 1):
                yy = yc + i / 2
                if abs(yy - yc) <= w / 2:
                    cv.put(cv.col(sign * ax), cv.row(yy), ".", side + " road")
            ax += 0.5
        rx, ry = sign * (x1 + 2), centre(x1)
        cv.blob(rx, ry, 11, 11, side + " rift")
        rifts.append({"id": "rift_" + side, "side": side, "pos": [round(rx), round(ry)], "deadRadius": 10, "widthTiles": 12, "opensNight": 0})
        f = sheet["fronts"][side]
        # high ground along one side of the road (north unless it says south), a ramp at its base end
        for lg in f.get("ledges", [f["ledge"]] if f.get("ledge") else []):
            ns = -1 if lg.get("side") == "south" else 1
            for ax2 in range(lg["from"], lg["to"] + 1):
                edge = centre(ax2) + ns * width(ax2) / 2
                for d in range(0, lg["deep"] + 3):
                    c, r = cv.col(sign * ax2), cv.row(edge + ns * (1 + d))
                    if cv.g[r][c] != "#":
                        continue
                    if d >= lg["deep"]:
                        break
                    # the ramp opens toward the base only: its two rows nearest the road stay cliff, or monsters would walk up it round the wall
                    cv.put(c, r, "/" if ax2 < lg["from"] + lg["ramp"] and d >= 2 else "^", side + " ledge")
            for ax2 in range(lg["from"] - 4, lg["from"]):   # flat ground in front of the ramp, joined to the road
                edge = centre(ax2) + ns * width(ax2) / 2
                for d in range(-2, lg["deep"]):
                    cv.put(cv.col(sign * ax2), cv.row(edge + ns * (1 + d)), ".", side + " road", only="#")
    for p in sheet.get("pockets", []):
        cv.blob(p["at"][0], p["at"][1], p["half"][0], p["half"][1], p["name"])
        cv.corridor(p["at"][0], p["at"][1], p["door"][0], p["door"][1], p.get("doorWidth", 8), p["name"] + " door")
    settle_rock(cv, sheet, rifts)
    trim_thin_ground(cv)
    place_things(cv, sheet)
    design = {"version": 1, "name": sheet["name"], "title": sheet.get("title", sheet["name"]), "from": "map-sheet", "width": W, "height": H,
            "base": [0, 0], "rifts": rifts, "startPile": sheet.get("startPile", {"wood": 80}),
            "legend": {"#": "rock", ".": "flat", "^": "high", "/": "ramp", "T": "forest", "s": "stone", "i": "iron", "c": "coal", "u": "copper"},
            "rows": ["".join(r) for r in cv.g]}
    fill_wood_in_sight(cv, design)
    settle_with_things(cv, design)
    if "calc" in sheet and with_waves:   # the waves of the map follow the sheet's schedule (every night of the wave file must be in it)
        design["waves"], design["moons"] = waves_from_sheet(sheet)
    return design, cv


def place_things(cv, sheet):
    """Groves and rock patches, region by region, spaced apart, never on the base's own ground or in a road's middle."""
    taken = {}   # what -> the spots already used by that kind: trees keep apart from trees, rocks from rocks (a rock beside a grove is fine)
    # Nothing stands on a road or in a doorway, or touches one: the tiles of both plus a one tile margin stay open to walk.
    keepout = keepout_tiles(cv)

    def free(c, r, w, h):
        return all(cv.g[r + j][c + i] == "." and (c + i, r + j) not in keepout for i in range(w) for j in range(h))

    def spots(region, margin):
        out = [(c, r) for (c, r), name in cv.region.items() if name == region and cv.g[r][c] == "." and (c, r) not in keepout]
        if region == "base":   # the rim only: the middle stays open to build, the two mouths stay open to walk
            bw, bh = sheet["bowl"]["halfWidth"], sheet["bowl"]["halfHeight"]
            out = [(c, r) for c, r in out if 0.45 <= superellipse(cv.x(c), cv.y(r), 0, 0, bw, bh) <= 0.92
                   and not (abs(cv.x(c)) > bw * 0.55 and abs(cv.y(r)) < max(f["mouth"] for f in sheet["fronts"].values()) / 2 + 3)]
        cv.rng.shuffle(out)
        return out

    for t in sheet.get("things", []):
        left = t["count"]
        for c, r in spots(t["region"], 2):
            if left == 0:
                break
            used = taken.setdefault(t["what"], [])
            if any(math.hypot(c - a, r - b2) < t.get("apart", 9) for a, b2 in used):
                continue
            if t["what"] == "T":
                n = grove(cv, c, r, t["trees"], keepout)
                if n >= t["trees"] * 0.7:
                    used.append((c, r))
                    left -= 1
            else:
                w, h = t.get("size", [2, 2])
                if r + h < cv.H - 1 and c + w < cv.W - 1 and free(c - 1, r - 1, w + 2, h + 2):
                    for i in range(w):
                        for j in range(h):
                            cv.g[r + j][c + i] = t["what"]
                    used.append((c, r))
                    left -= 1
        if left:
            print(f"draw: {left} of {t['count']} {t['what']} did not fit in {t['region']}", file=sys.stderr)


def grove(cv, c, r, trees, keepout):
    """A clump of trees grown from one spot. A tree is 2 by 2 tiles round an even corner (the builder's rule), so the clump is laid
    in 2 by 2 blocks. Returns how many were laid."""
    px, py = 2 * round(cv.x(c) / 2), 2 * round(cv.y(r) / 2)
    done, edge = set(), [(px, py)]
    while edge and len(done) < trees:
        p = edge.pop(cv.rng.randrange(len(edge)))
        if p in done:
            continue
        tiles = [(cv.col(p[0] + dx), cv.row(p[1] + dy)) for dx in (-0.5, 0.5) for dy in (-0.5, 0.5)]
        if not all(0 < a < cv.W - 1 and 0 < b < cv.H - 1 and cv.g[b][a] in ".T" and (a, b) not in keepout for a, b in tiles):
            continue
        if not done and any(cv.g[b][a] == "T" for a, b in tiles):
            return 0
        for a, b in tiles:
            cv.g[b][a] = "T"
        done.add(p)
        edge += [(p[0] + dx, p[1] + dy) for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2))]
    return len(done)


# ----- measure -----

def measure(design):
    import map_from_design as MFD
    rows, W, H = design["rows"], design["width"], design["height"]
    at = lambda c, r: rows[r][c] if 0 <= r < H and 0 <= c < W else "#"
    try:
        _name, m, _len = MFD.build(design)        # the game's own builder: refuses a drawing the game could not load
    except SystemExit:
        # a drawing the builder refuses for another reason (the abbey copy: a plateau with a hole) is still measured; its trees and
        # rocks are counted by the builder's own function, never a copy of it
        print(f"measure: the builder refuses {design['name']} (lines above); measured anyway", file=sys.stderr)
        m = {"nodes": MFD.resource_nodes(rows, W, H)}
    cell = lambda p: (int(math.floor(p[0] + W / 2)), int(math.floor(H / 2 - p[1])))
    level = lambda ch: 0 if ch in LOW else (1 if ch == "/" else (2 if ch == "^" else -1))

    def step_ok(a, b):
        la, lb = level(at(*a)), level(at(*b))
        return lb >= 0 and abs(la - lb) <= 1       # low and high meet only through a ramp

    fire = cell(design.get("base", [0, 0]))
    dist, prev, heap = {fire: 0.0}, {}, [(0.0, fire)]
    while heap:
        d, c = heapq.heappop(heap)
        if d > dist[c]:
            continue
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                n = (c[0] + dx, c[1] + dy)
                if n == c or not step_ok(c, n) or (dx and dy and (at(c[0] + dx, c[1]) == "#" or at(c[0], c[1] + dy) == "#")):
                    continue
                nd = d + math.hypot(dx, dy)
                if nd < dist.get(n, 1e18):
                    dist[n], prev[n] = nd, c
                    heapq.heappush(heap, (nd, n))

    # how far each low tile is from rock or a cliff (in tiles): the road's half width there
    clear, q = {}, []
    for r in range(-1, H + 1):
        for c in range(-1, W + 1):
            if at(c, r) not in LOW:
                clear[(c, r)] = 0
                q.append((c, r))
    i = 0
    while i < len(q):
        c = q[i]
        i += 1
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                n = (c[0] + dx, c[1] + dy)
                if n not in clear and 0 <= n[0] < W and 0 <= n[1] < H:
                    clear[n] = clear[c] + 1
                    q.append(n)

    def front(p):
        """Every low tile as far from the fire as p (within one tile) and joined to it: the line a wall would follow there."""
        d0, seen, todo = int(dist[p]), {p}, [p]
        while todo:
            c = todo.pop()
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    n = (c[0] + dx, c[1] + dy)
                    if n not in seen and n in dist and at(*n) in LOW and d0 <= dist[n] < d0 + 1:
                        seen.add(n)
                        todo.append(n)
        return seen

    enemies, buildings, limits = rows_of("enemies"), rows_of("buildings"), rows_of("limits")
    wall = buildings["walls"]
    line = limits["wallLine"]
    per_rift, gates, paths = [], set(), []
    for rf in design["rifts"]:
        c = cell(rf["pos"])
        if c not in dist:
            per_rift.append((rf, None))
            continue
        path = [c]
        while path[-1] != fire:
            path.append(prev[path[-1]])
        paths.append(path)
        low = [p for p in path if at(*p) in LOW and math.dist(p, c) > rf.get("deadRadius", 10) + 2]
        near = [p for p in low if line["nearFrom"] <= dist[p] <= line["nearTo"]] or low
        far = [p for p in low if dist[p] > line["farFrom"]]
        gate = min(near, key=lambda p: len(front(p)))
        neck = min(far, key=lambda p: len(front(p))) if far else None
        gates |= front(gate)
        per_rift.append((rf, (path, gate, neck)))

    # inside the walls: what the fire still reaches once every near wall is shut
    inside, todo = {fire}, [fire]
    while todo:
        c = todo.pop()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):   # straight steps only: a wall line one tile thick has no diagonal leak
            n = (c[0] + dx, c[1] + dy)
            if n not in inside and n in dist and n not in gates and step_ok(c, n):
                inside.add(n)
                todo.append(n)
    is_in = lambda pos: cell(pos) in inside

    out = {"size": f"{W} by {H}", "open ground, tiles": sum(ch in LOW for row in rows for ch in row),
           "room to build inside the near walls, flat tiles": sum(1 for c in inside if at(*c) == "."),
           "high ground, tiles": sum(ch == "^" for row in rows for ch in row)}
    trees = [n for n in m["nodes"] if n["kind"] == "woods"]
    safe = [n for n in trees if is_in(n["pos"])]
    cap = buildings["lumber_camp"]["maxByLevel"]
    per_camp = buildings["lumber_camp"]["treesPerCamp"]
    out["trees (all / inside the near walls)"] = f"{len(trees)} / {len(safe)}"
    out[f"camps the inside trees keep busy ({per_camp} trees a camp; the fire allows {cap[0]}, {cap[1]}, {cap[2]})"] = f"{len(safe) / per_camp:.1f}"
    for kind, label in (("quarry", "stone"), ("iron", "iron"), ("coal", "coal"), ("copper", "copper")):
        ns = sorted((dist.get(cell(n["pos"]), 1e9), is_in(n["pos"])) for n in m["nodes"] if n["kind"] == kind)
        out[f"{label} deposits: inside / outside the near walls (walk from the fire)"] = (
            f"{sum(i for _d, i in ns)} / {sum(not i for _d, i in ns)} (" + ", ".join(f"{d:.0f}{'' if i else ' out'}" if d < 1e8 else "cut off" for d, i in ns) + ")") if ns else "none"
    out[f"copper a second at most, all deposits ({limits['minesPerDeposit']} mines each)"] = (
        f"{sum(1 for n in m['nodes'] if n['kind'] == 'copper') * limits['minesPerDeposit'] / rows_of('nodes')['copper']['secondsPerItem']:.2f}")
    reach = buildings["ballista_mast"]["range"]
    for rf, got in per_rift:
        rid = rf["id"]
        if got is None:
            out[f"{rid}"] = "no road"
            continue
        path, gate, neck = got
        road = [p for p in path if dist[p] > dist[gate]]
        price = lambda n: f"{n * wall['palisade']['costPerTile']['wood']} wood, or in stone {n * wall['stone']['costPerTile']['block']} blocks more"
        out[f"{rid}: road from the rift to the near wall, tiles"] = f"{len(road)}"
        out[f"{rid}: seconds on that road (runner / husk / ox)"] = " / ".join(f"{len(road) / enemies[k]['speed']:.0f}" for k in ("runner", "husk", "rift_ox"))
        out[f"{rid}: the near wall really shuts the road"] = "yes" if cell(rf["pos"]) not in inside else "NO, a way round it stays open"
        out[f"{rid}: near wall (tiles long, tiles from the fire, price)"] = f"{len(front(gate))} long at {dist[gate]:.0f}; {price(len(front(gate)))}"
        if neck:
            out[f"{rid}: far wall at the narrowest point"] = f"{len(front(neck))} long at {dist[neck]:.0f}; {price(len(front(neck)))}"
        mids = []                                   # the road's middle: monsters keep to it (limits trackStepPct)
        for p in road[::3]:
            fr = front(p)
            mids.append((sum(c for c, _r in fr) / len(fr), sum(r for _c, r in fr) / len(fr)))
        high = sum(1 for r in range(H) for c in range(W) if rows[r][c] == "^" and any(math.dist((c, r), p) <= reach for p in mids))
        out[f"{rid}: high ground tiles within a ballista's reach ({reach}) of the road's middle"] = f"{high}"
        out[f"{rid}: a bat flies, s"] = f"{math.dist(rf['pos'], design.get('base', [0, 0])) / enemies['bat']['speed']:.0f}"
    out["_paths"] = paths
    out["_walls"] = [sorted(front(g[1])) for _rf, g in per_rift if g] + [sorted(front(g[2])) for _rf, g in per_rift if g and g[2]]
    return out


# ----- calc: the calculator, per night and per side -----

def split_night(src, shares, boss_side, night_scale=1.0):
    """One night of a wave file shared out between the sides: every row of the night, its count times the side's share times night_scale
    (the sheet's "nightScale", 1.0 when not written; the day rows are not scaled by it) rounded, the
    day rows the same way. A row some other row follows keeps at least one monster on each side that has a share (or the follower would
    wait for nobody). The boss rows go whole to boss_side; a row that follows a boss kind keeps following it on boss_side and loses its
    follows words on the other side (nothing there to keep pace with).
    Returns {"night", "byRift": {rift_<side>: rows}, "bosses": [...], "day": {"byRift": {...}}}."""
    bigger = max(shares, key=lambda k: (shares[k], k == "east"))
    home = lambda enemy: boss_side if isinstance(boss_side, str) else boss_side.get(enemy, bigger)   # a dict names the side of each boss kind; the rest walk with the bigger share
    bosses = {b["enemy"]: home(b["enemy"]) for b in src.get("bosses", [])}
    rows_of = lambda block: [r for rs in block.get("byRift", {}).values() for r in rs]
    out = {"night": src["night"], "byRift": {}, "bosses": [dict(b, rift="rift_" + home(b["enemy"])) for b in src.get("bosses", [])]}
    for key, block in (("byRift", src), ("day", src.get("day") or {})):
        rows = rows_of(block)
        led = {r["follows"] for r in rows if r.get("follows")}
        per_side = {side: [] for side in shares}
        scale = night_scale if key == "byRift" else 1.0
        for r in rows:
            for side, share in shares.items():
                count = round(r.get("count", 0) * share * scale)
                if r["enemy"] in led and r.get("count", 0) > 0:
                    count = max(1, count)
                if count <= 0:
                    continue
                row = dict(r, count=count, groups=max(1, min(int(r.get("groups", 1)), count)))   # never more groups than monsters
                if row["groups"] == 1 and "secondsApart" in row:
                    row["secondsApart"] = 0   # the check: secondsApart means nothing with one group
                if r.get("follows") in bosses and side != bosses[r["follows"]]:
                    for word in ("follows", "leaves", "breakOffTiles"):   # no boss on this side to keep pace with: it goes at its own pace
                        row.pop(word, None)
                per_side[side].append(row)
        by = {"rift_" + side: rs for side, rs in per_side.items()}
        if key == "byRift":
            out["byRift"] = by
        elif rows:
            out["day"] = {"byRift": by}
    return out


def boss_side_of(sides):
    """The side that carries a night's boss: the sheet's bossSide, else the larger share (east on a tie). A night with two bosses on two
    sides names them: "bossSides": {"rift_ox": "west", "skull_colossus": "east"} (a boss kind not named walks with the larger share)."""
    if sides.get("bossSides"):
        return dict(sides["bossSides"])
    return sides.get("bossSide") or max((k for k in sides if k not in ("bossSide", "bossSides")), key=lambda k: (sides[k], k == "east"))


def schedule_of(spec):
    """{night: {side: share}} and {night: boss side} from the sheet's calc block."""
    schedule = {int(n): sides for n, sides in spec["schedule"].items()}
    boss_side = {n: boss_side_of(sides) for n, sides in schedule.items()}
    return {n: {k: v for k, v in sides.items() if k not in ("bossSide", "bossSides")} for n, sides in schedule.items()}, boss_side


def with_day(night, day_spec):
    """The night with the sheet's own day rows for it (26 Nov, card two-gates-harder, his words: "a few flying monsters during the day to
    bother and challenge the player; and archers poking during the day, blue archers first, then red ones"). day_spec is the sheet's
    "days" entry for that night: "swap" {enemy: enemy} renames the day rows the wave file gave, "add" [rows] puts each row on every side
    that has the night. A night with no entry is returned as it was."""
    if not day_spec:
        return night
    sides = list(night["byRift"])
    day = {rift: [dict(r) for r in night.get("day", {}).get("byRift", {}).get(rift, [])] for rift in sides}
    swap = day_spec.get("swap", {})
    for rift in sides:
        for r in day[rift]:
            r["enemy"] = swap.get(r["enemy"], r["enemy"])
        day[rift] += [dict(r) for r in day_spec.get("add", [])]
    return dict(night, day={"byRift": day})


def side_nights(wave_nights, schedule, side, boss_side, night_scale=1.0):
    """The night rows one side of the map gets (what the calculator reads for that side): split_night's rows of that side only, the
    boss rows only when the boss is that side's (the calculator measures the crowd; the bosses are printed apart, see calc). A side not in the schedule for a night gets no row."""
    out = []
    for n in sorted(schedule):
        if not schedule[n].get(side):
            continue
        night = split_night(wave_nights[n], schedule[n], boss_side[n], night_scale)
        out.append({"night": n, "byRift": {"rift_" + side: night["byRift"].get("rift_" + side, [])},
                    "bosses": []})   # the crowd only: a boss is one body no split can balance, calc prints it apart
    return out


def waves_from_sheet(sheet):
    """(waves, moons) for the map the sheet makes: the wave file's nights shared out between the two sides by the sheet's schedule, its
    strength, moons and growth after the last night kept (the growth's boss pool alternates east and west)."""
    spec = sheet["calc"]
    with open(os.path.join(CONTENT, "maps", spec["waves"] + ".json")) as f:
        wave_map = json.load(f)
    wv = wave_map["waves"]
    schedule, boss_side = schedule_of(spec)
    sides = [s for s in ("east", "west") if any(s in v for v in schedule.values())]
    nights = []
    for src in sorted(wv["nights"], key=lambda n: n["night"]):
        if src["night"] not in schedule:
            raise SystemExit(f"map sheet: night {src['night']} of {spec['waves']} is not in the sheet's schedule")
        night = split_night(src, schedule[src["night"]], boss_side[src["night"]], float(spec.get("nightScale", 1.0)))
        nights.append(with_day(night, spec.get("days", {}).get(str(src["night"]))))
    waves = dict(wv, nights=nights)
    if "afterLastNight" in wv:
        after = dict(wv["afterLastNight"])
        after["bossPool"] = [dict(b, rift="rift_" + sides[k % len(sides)]) for k, b in enumerate(after.get("bossPool", []))]
        waves["afterLastNight"] = after
    return waves, wave_map.get("moons", {})


def calc(sheet):
    """Per night and per side the calculator's three answers (content/economy_time.py: pay, kill, deliver; 1.0 is the limit), counting
    only that side's towers, on the drawing the sheet makes, with the waves of the wave file the sheet names. Returns
    ({(night, side): {"pay", "kill", "deliver"}}, boss lines). The road each side's monsters walk is read from the built map by the
    game's own walk (economy_time.roads), not by the walk in measure."""
    import boss_life
    import economy as E
    import economy_time as ET
    import map_from_design as MFD
    spec = sheet["calc"]
    schedule, boss_side = schedule_of(spec)
    wave_file = os.path.join("maps", spec["waves"] + ".json")
    with open(os.path.join(CONTENT, wave_file)) as f:
        wave_map = json.load(f)
    wv = wave_map["waves"]
    wave_nights = {n["night"]: n for n in wv["nights"]}
    _name, built, _len = MFD.build(draw(sheet, with_waves=False))   # the ground only: the waves below are the wave file's own, so a schedule of a few nights can be tried
    rows = E.load_rows(CONTENT, spec["waves"])
    last = max(schedule)
    a = ET.parser().parse_args(["--nights", f"1-{last}", "--fire", spec.get("fire", ET.parser().get_default("fire"))])
    rows["map"] = dict(built, waves=dict(wv, nights=[wave_nights[n] for n in sorted(wave_nights)]), moons=wave_map.get("moons", {}))
    _folder, rows, ctx, _nights, items, _run = ET.prepare(a, rows)
    results = {}
    results_abbey = abbey_numbers(spec, sorted(schedule))
    for side, base_text in spec["base"].items():
        side_rows = dict(rows, map=dict(rows["map"], waves=dict(wv, nights=side_nights(wave_nights, schedule, side, boss_side, float(spec.get("nightScale", 1.0))))))
        side_ctx = dict(ctx, rows=side_rows)
        base = ET.parse_base(base_text)
        for n in sorted(schedule):
            if not schedule[n].get(side):
                continue
            nt = ET.Night(side_ctx, n, base, items)
            results[(n, side)] = {"pay": nt.pay, "kill": nt.kill[0], "deliver": nt.deliver_share(), "abbey": results_abbey[n]}
    bosses = boss_lines(spec, wave_nights, wv, schedule, boss_side)
    return results, bosses


def boss_lines(spec, wave_nights, wv, schedule, boss_side):
    """One line per boss row of each night of the schedule: which side carries it, and how many seconds it lives under THAT side's towers
    (the sheet's side base, its tower counts; the abbey's reference base gives 20 s to a lone boss, the two gates side base more, wanted)."""
    import boss_life
    strength = float(wv.get("nightlyStrength", 1.0))
    enemies = boss_life._load(CONTENT, "enemies.json")
    lines = []
    for n in sorted(schedule):
        for b in split_night(wave_nights[n], schedule[n], boss_side[n])["bosses"]:
            enemy = enemies.get(b["enemy"])
            if enemy is None or float((enemy.get("takes") or {}).get("towers", 1.0)) < 1.0:
                continue
            side = b["rift"].replace("rift_", "")
            base = {k: v for k, v in _tower_counts(spec["base"][side]).items() if k in boss_life.BASE}
            sec = boss_life.seconds_to_kill(CONTENT, b["enemy"], base) * float(b.get("hpScale", 1.0)) * strength ** (n - 1)
            lines.append(f"boss: night {n} {b['enemy']} x{float(b.get('hpScale', 1.0)):g} comes from the {side} rift, lives {sec:.1f} s under the {side} side base")
    return lines


def _tower_counts(text):
    import economy_time as ET
    return {k: v for k, v in ET.parse_base(text).items() if isinstance(v, (int, float))}


def abbey_numbers(spec, nights):
    """{night: {"kill", "deliver"}} of the abbey itself on its own waves and its own full base (spec compare.base, default the
    calculator's), the yardstick the two gates map is held against (design call on FTT-147: each side, each night, 0.8 to 1.2 times
    the abbey's number for that night)."""
    import economy_time as ET
    a = ET.parser().parse_args(["--nights", f"1-{max(nights)}"])
    base_text = (spec.get("compare") or {}).get("base") or a.base
    _folder, _rows, ctx, _nights, items, _run = ET.prepare(a)
    waves = ctx["rows"]["map"]["waves"]   # the crowd only, as the two gates sides are counted: the boss is printed apart
    crowd = [dict(night, bosses=[], **({"boss": None} if "boss" in night else {})) for night in waves["nights"]]
    ctx = dict(ctx, rows=dict(ctx["rows"], map=dict(ctx["rows"]["map"], waves=dict(waves, nights=crowd))))
    base = ET.parse_base(base_text)
    out = {}
    for n in nights:
        nt = ET.Night(ctx, n, base, items)
        out[n] = {"kill": nt.kill[0], "deliver": nt.deliver_share()}
    return out


def print_calc(results, bosses, band=(0.8, 1.2)):
    """One row per night and side: the three answers (OVER at 1.0 or more), and kill and deliver as a multiple of the abbey's own number
    that night (flagged OUT when outside the band)."""
    print("| night | side | pay | kill | deliver | kill / abbey | deliver / abbey |")
    print("|---|---|---|---|---|---|---|")
    out_of_band = []
    for (n, side), r in sorted(results.items()):
        cells = " | ".join(f"{r[k]:.2f}" + (" OVER" if r[k] >= 1 else "") for k in ("pay", "kill", "deliver"))
        ratios = []
        for k in ("kill", "deliver"):
            ab = r.get("abbey", {}).get(k)
            if not ab:
                ratios.append("-")
                continue
            x = r[k] / ab
            bad = not band[0] <= x <= band[1]
            if bad:
                out_of_band.append((n, side, k))
            ratios.append(f"{x:.2f}" + (" OUT" if bad else ""))
        print(f"| {n} | {side} | {cells} | {ratios[0]} | {ratios[1]} |")
    over = [(n, side) for (n, side), r in sorted(results.items()) if max(r[k] for k in ("pay", "kill", "deliver")) >= 1]
    print("nights over 1.0: " + (", ".join(f"night {n} {side}" for n, side in over) if over else "none"))
    print(f"outside {band[0]} to {band[1]} times the abbey: " + (", ".join(f"night {n} {side} {k}" for n, side, k in out_of_band) if out_of_band else "none"))
    for line in bosses:
        print(line)


def picture(design, paths, walls, path):
    from PIL import Image, ImageDraw
    S = 6
    col = {"#": (52, 52, 56), ".": (86, 128, 70), "^": (150, 160, 96), "/": (196, 172, 110), "T": (28, 78, 40), "s": (190, 190, 190),
           "i": (176, 92, 40), "c": (20, 20, 20), "u": (224, 140, 50)}
    W, H = design["width"], design["height"]
    im = Image.new("RGB", (W * S, H * S + 26), (24, 24, 26))
    d = ImageDraw.Draw(im)
    for r, row in enumerate(design["rows"]):
        for c, ch in enumerate(row):
            d.rectangle([c * S, r * S, c * S + S - 1, r * S + S - 1], fill=col[ch])
    for wl in walls:
        for c, r in wl:
            d.rectangle([c * S + 1, r * S + 1, c * S + S - 2, r * S + S - 2], fill=(240, 240, 240))
    for p in paths:
        d.line([(c * S + S // 2, r * S + S // 2) for c, r in p], fill=(235, 225, 150), width=2)
    bx, by = design.get("base", [0, 0])
    fc, fr = bx + W / 2, H / 2 - by
    d.rectangle([(fc - 3) * S, (fr - 3) * S, (fc + 3) * S, (fr + 3) * S], fill=(210, 60, 40))
    for rf in design["rifts"]:
        c, r = rf["pos"][0] + W / 2, H / 2 - rf["pos"][1]
        d.ellipse([(c - 5) * S, (r - 5) * S, (c + 5) * S, (r + 5) * S], fill=(128, 60, 170))
        d.text(((c - 5) * S, (r + 6) * S), rf["id"], fill=(255, 255, 255))
    x = 6
    for ch, label in (("#", "rock"), (".", "grass"), ("^", "high ground"), ("/", "ramp"), ("T", "trees"), ("s", "stone"), ("i", "iron"), ("c", "coal"), ("u", "copper")):
        d.rectangle([x, H * S + 7, x + 12, H * S + 19], fill=col[ch], outline=(200, 200, 200))
        d.text((x + 16, H * S + 7), label, fill=(230, 230, 230))
        x += 30 + 7 * len(label)
    d.text((x, H * S + 7), "red: your fire   purple: rift   yellow: monsters' road   white: where a wall closes it", fill=(230, 230, 230))
    im.save(path)


def main():
    cmd, args = sys.argv[1], sys.argv[2:]
    if cmd == "draw":
        sheet = json.load(open(args[0]))
        design = draw(sheet)
        out = os.path.join(os.path.dirname(os.path.abspath(args[0])), sheet["name"] + ".map.json")
        with open(out, "w") as f:
            json.dump(design, f, indent=0)
        got = measure(design)
        os.makedirs(PICTURES, exist_ok=True)
        shot = os.path.join(PICTURES, sheet["name"] + ".png")
        picture(design, got["_paths"], got["_walls"], shot)
        print(f"wrote {out}")
        print(f"picture {shot}")
        args = [out] + args[1:]
    if cmd == "waves":   # only the waves and moons of the drawing beside the sheet, the rest of it (a later riftOut, say) kept as it is
        sheet = json.load(open(args[0]))
        out = os.path.join(os.path.dirname(os.path.abspath(args[0])), sheet["name"] + ".map.json")
        with open(out) as f:
            design = json.load(f)
        design["waves"], design["moons"] = waves_from_sheet(sheet)
        with open(out, "w") as f:
            json.dump(design, f, indent=0)
        print(f"wrote the waves of {out}")
        return
    if cmd == "calc":
        results, bosses = calc(json.load(open(args[0])))
        print_calc(results, bosses)
        return
    designs = [json.load(open(a)) for a in args]
    got = [measure(dz) for dz in designs]
    for g in got:
        g.pop("_paths", None)
        g.pop("_walls", None)
    keys = list(got[0])
    for g in got[1:]:
        keys += [k for k in g if k not in keys]
    print("| what | " + " | ".join(dz["name"] for dz in designs) + " |")
    print("|---|" + "---|" * len(designs))
    for k in keys:
        print(f"| {k} | " + " | ".join(str(g.get(k, "-")) for g in got) + " |")


if __name__ == "__main__":
    main()
