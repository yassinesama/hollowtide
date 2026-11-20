#!/usr/bin/env python3
"""Map detail (10 Nov, DESIGN.md "Ground texture and map detail"): small props scattered over a map by zone, the worn cart
track along each monster road, and the ground zones World textures by. Works on a map in one metre tiles and fills three
keys World reads (agreed with shift-world):

- "props": {"kinds": [...], "items": [[kindIndex, x, y, yawDegrees, scale], ...]}, the props drawn instanced, blocking
  nothing. Art/Models/props/prop_<kind>.glb is each kind's model.
- "tracks": [{"id", "points", "width"}], the summer road from each rift to the fire, painted into the ground.
- "groundZones": [{"zone", "polygon"}], zones "high" (plateaus), "floor" (beltOnly), "shore" (round each lake), "scree"
  (along the cliff feet, canyon maps only) and "rift" (round each rift); where they overlap, the later one wins.

A map with "canyon": true also gets the sandstone props (CANYON_KINDS) along its cliff feet and in its lakes.

Seeded by the map's name, so the same map gets the same detail. Never on water, rock, a tree, an ore or stone node, a
prebuilt building, belt or wall, the middle of a road or the fire's own ground.

hand_maps.py calls add() on every map it writes. For maps written elsewhere (the generated ones):
    python3 -I -B content/detail.py <map stem> [<map stem> ...]
"""
import importlib.util
import json
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def _load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


terrain = _load("terrain")

KINDS = ["grass_tuft", "grass_tuft_tall", "flowers_yellow", "flowers_white", "flowers_blue", "pebbles", "boulder_small",
         "stump", "fallen_log", "bush", "reeds", "bones", "dead_tree"]
# Zone: (props a tile, [(kind, weight)]). Round each rift the blight (Yassine, 10 Nov: "we are the nature side", dead soil
# like Warcraft 3's): only dead trees, bones and skulls, dark rocks, no grass, flowers or bushes. Reeds only on shores.
# Round the fire the most flowers and grass.
MIX = {
    "rift": (0.16, [("bones", 30), ("dead_tree", 12), ("pebbles", 25), ("boulder_small", 10)]),
    "hearth": (0.32, [("flowers_yellow", 14), ("flowers_white", 12), ("flowers_blue", 10), ("grass_tuft", 30), ("grass_tuft_tall", 10), ("bush", 3)]),
    "shore": (0.40, [("reeds", 55), ("grass_tuft_tall", 20), ("pebbles", 8), ("flowers_white", 4)]),
    "woods_edge": (0.20, [("grass_tuft_tall", 22), ("bush", 12), ("stump", 8), ("fallen_log", 4), ("grass_tuft", 16), ("flowers_white", 4)]),
    "floor": (0.06, [("pebbles", 40), ("grass_tuft", 40), ("bones", 4), ("boulder_small", 3)]),
    "open": (0.12, [("grass_tuft", 32), ("grass_tuft_tall", 10), ("flowers_yellow", 6), ("flowers_white", 5), ("flowers_blue", 4),
                    ("pebbles", 6), ("boulder_small", 2), ("bush", 4), ("stump", 2), ("fallen_log", 1)]),
}
BLIGHT = 25.0        # metres round a rift that are dead soil, a ragged edge 20 to 30
FIRE_HALF = 3.0       # metres: half the fire's side (buildings.json hearthfire "tiles": 6, 17 Nov); roads end on the middle of a side
HEARTH_REACH = 22.0  # metres round the fire with the most flowers
RIFT_PORTAL = 5.0    # the portal itself stays bare
SHORE_REACH = 2.5    # metres from water
EDGE_REACH = 2.5     # metres from a tree
FIRE_BARE = 5.0      # metres round the fire's middle
ROAD_BARE = 1        # tiles either side of a road's middle
SCALE = {"dead_tree": (0.9, 1.2), "fallen_log": (0.8, 1.1), "boulder_small": (0.5, 0.85)}
# Props that look like rock stay this far from any rock or ore node (11 Nov: a detail boulder beside the poor iron passed for
# a mine spot, "No rocks in reach"). A prop must never look like a resource.
ROCKY = {"boulder_small", "pebbles", "sand_boulders", "sand_slab", "sand_stack", "sand_stack_tall", "sand_arch", "scree"}
ROCK_CLEAR = 4.0
# The canyon (11 Nov, DESIGN.md "The valley as a canyon"), on a map with "canyon": true: sandstone at the foot of every cliff
# of a floor (a beltOnly zone traced by the plateau), a few stacks standing in the lakes, one arch on each floor, and a
# "scree" ground zone along the feet. Kind: (chance per 2 m of cliff, metres out from the foot, scale range).
CANYON_KINDS = ["sand_stack_tall", "sand_stack", "sand_boulders", "sand_slab", "sand_arch", "scree"]
CANYON_FOOT = [("scree", 0.55, (0.6, 1.6), (0.8, 1.3)), ("sand_boulders", 0.18, (1.5, 2.5), (0.8, 1.2)),
               ("sand_slab", 0.04, (1.2, 2.0), (0.9, 1.1)), ("sand_stack", 0.1, (2.5, 3.5), (0.85, 1.15)),
               ("sand_stack_tall", 0.06, (3.0, 4.0), (0.9, 1.1))]
CANYON_BIG = {"sand_stack_tall", "sand_stack", "sand_arch"}
CANYON_RAMP_CLEAR = 3.0    # metres a big piece stays off a ramp mouth (shift-world, 11 Nov), plus its own size
CANYON_ROAD_CLEAR = 3.0    # metres a big piece stays off a road's middle
CANYON_SCREE = 2.5         # metres of scree out from the cliff foot
CANYON_LAKE_STACKS = 2


def _near(cells, x, y, reach):
    r = int(math.ceil(reach))
    for i in range(-r, r + 1):
        for j in range(-r, r + 1):
            if (x + i, y + j) in cells and math.hypot(i, j) <= reach:
                return True
    return False


def _line_cells(a, b):
    n = max(1, int(math.ceil(max(abs(a[0] - b[0]), abs(a[1] - b[1])))))
    return {terrain.on_tile(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n + 1)}


def _inside_any(polys, x, y):
    return any(terrain.inside(p, x, y) for p in polys)


def _grown(poly, by):
    """A polygon pushed out from its middle by `by` metres (good enough for the lakes' rounded shapes)."""
    cx = sum(p[0] for p in poly) / len(poly)
    cy = sum(p[1] for p in poly) / len(poly)
    out = []
    for x, y in poly:
        d = math.hypot(x - cx, y - cy) or 1.0
        out.append([round(x + (x - cx) / d * by, 2), round(y + (y - cy) / d * by, 2)])
    return out


def _seg_dist(p, a, b):
    ax, ay, bx, by = a[0], a[1], b[0], b[1]
    dx, dy = bx - ax, by - ay
    t = max(0.0, min(1.0, ((p[0] - ax) * dx + (p[1] - ay) * dy) / ((dx * dx + dy * dy) or 1.0)))
    return math.hypot(p[0] - ax - dx * t, p[1] - ay - dy * t)


def cliff_edges(m):
    """The floor edges that are cliffs: both ends on a plateau's outline, not on the map's edge, no ramp on them. Each as
    (a, b, inward normal)."""
    verts = {tuple(p) for pl in m.get("plateaus", []) for p in pl["polygon"]}
    ramps = [r for pl in m.get("plateaus", []) for r in pl.get("ramps", [])]
    hw, hh = m["width"] / 2, m["height"] / 2
    out = []
    for z in m.get("beltOnly", []):
        poly = z["polygon"]
        for i in range(len(poly)):
            a, b = tuple(poly[i]), tuple(poly[(i + 1) % len(poly)])
            if a not in verts or b not in verts:
                continue
            if (abs(a[0]) >= hw and abs(b[0]) >= hw) or (abs(a[1]) >= hh and abs(b[1]) >= hh):
                continue
            if any(_seg_dist(((r[0][0] + r[-1][0]) / 2, (r[0][1] + r[-1][1]) / 2), a, b) < 0.5 for r in ramps):
                continue
            length = math.dist(a, b)
            nx, ny = -(b[1] - a[1]) / length, (b[0] - a[0]) / length
            mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            if not terrain.inside(poly, mid[0] + nx * 0.2, mid[1] + ny * 0.2):
                nx, ny = -nx, -ny
            out.append((a, b, (nx, ny), z["id"]))
    return out, ramps


def canyon(m, rng, t, taken, road, nodes, items, counts):
    """Sandstone along the cliff feet, stacks in the lakes and an arch on each floor (see CANYON_FOOT). Appends to items
    and returns the scree strips, one quad per cliff edge."""
    base = len(KINDS)
    edges, ramps = cliff_edges(m)
    hw, hh = m["width"] / 2, m["height"] / 2

    def free(x, y, big, size):
        c = terrain.on_tile(x, y)
        if not (-hw < x < hw and -hh < y < hh) or c in taken or c in t.water:
            return False
        if any(math.dist((x, y), n["pos"]) < n["radius"] + ROCK_CLEAR + size for n in nodes):
            return False
        clear = (CANYON_RAMP_CLEAR + size) if big else 1.5
        if any(_seg_dist((x, y), r[0], r[-1]) < clear for r in ramps):
            return False
        return not (big and _near(road, c[0], c[1], CANYON_ROAD_CLEAR + size))

    def put(kind, x, y, yaw, lo_hi):
        items.append([base + CANYON_KINDS.index(kind), round(x, 2), round(y, 2), int(yaw) % 360, round(rng.uniform(*lo_hi), 2)])
        counts[kind] += 1

    scree, arch_spots = [], {}
    for a, b, (nx, ny), zid in edges:
        length = math.dist(a, b)
        scree.append([list(a), list(b), [round(b[0] + nx * CANYON_SCREE, 2), round(b[1] + ny * CANYON_SCREE, 2)],
                      [round(a[0] + nx * CANYON_SCREE, 2), round(a[1] + ny * CANYON_SCREE, 2)]])
        along = -math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))   # a prop's x axis along the cliff
        for k in range(int(length // 2) + 1):
            u = (k + rng.uniform(0, 1)) * 2 / max(length, 0.01)
            if u > 1:
                break
            px, py = a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u
            for kind, chance, (o0, o1), lo_hi in CANYON_FOOT:
                if rng.random() >= chance:
                    continue
                o = rng.uniform(o0, o1)
                x, y = px + nx * o, py + ny * o
                big = kind in CANYON_BIG
                if free(x, y, big, 1.2 if big else 0.0):
                    put(kind, x, y, along + rng.uniform(-25, 25) if kind != "scree" else rng.randrange(360), lo_hi)
                break
            o = rng.uniform(4.0, 5.0)   # a spot for the floor's arch, its span along the cliff
            x, y = px + nx * o, py + ny * o
            if free(x, y, True, 2.5):
                arch_spots.setdefault(zid, []).append((x, y, along))
    for zid in sorted(arch_spots):
        x, y, yaw = rng.choice(arch_spots[zid])
        put("sand_arch", x, y, yaw, (0.95, 1.05))
    for w in m.get("water", []):   # a few stacks standing in each lake, well off its shore
        if w.get("kind") == "river":
            continue
        xs, ys = [p[0] for p in w["polygon"]], [p[1] for p in w["polygon"]]
        placed = 0
        for _ in range(200):
            if placed >= CANYON_LAKE_STACKS:
                break
            x, y = rng.uniform(min(xs), max(xs)), rng.uniform(min(ys), max(ys))
            if not all(terrain.on_tile(x + dx, y + dy) in t.water for dx, dy in ((0, 0), (3, 0), (-3, 0), (0, 3), (0, -3))):
                continue
            put(rng.choice(["sand_stack", "sand_stack_tall"]), x, y, rng.randrange(360), (0.85, 1.1))
            placed += 1
    return scree


def centre_path(t, m, start, goal):
    """19 Nov (Yassine wants the dirt trace in the middle of the path, not along the monsters' route, which hugs the rock): the
    walk from start to goal that keeps furthest from rock, trees and water, each step costing more the closer it runs to them."""
    import heapq
    hw, hh = m["width"] / 2, m["height"] / 2
    blocked = t.blocked("summer")
    inside = lambda c: -hw < c[0] < hw and -hh < c[1] < hh
    # clearance: steps to the nearest blocked cell or the map's edge
    clear, todo = {}, []
    for x in range(int(-hw), int(hw)):
        for y in range(int(-hh), int(hh)):
            c = (x + 0.5, y + 0.5)
            if c in blocked or x in (int(-hw), int(hw) - 1) or y in (int(-hh), int(hh) - 1):
                clear[c] = 0
                todo.append(c)
    for c in todo:
        for d in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + d[0], c[1] + d[1])
            if inside(n) and n not in clear:
                clear[n] = clear[c] + 1
                todo.append(n)
    s = (math.floor(start[0]) + 0.5, math.floor(start[1]) + 0.5)
    g = (math.floor(goal[0]) + 0.5, math.floor(goal[1]) + 0.5)
    best, prev, heap = {s: 0.0}, {s: None}, [(0.0, s)]
    while heap:
        cost, c = heapq.heappop(heap)
        if c == g:
            break
        if cost > best[c]:
            continue
        for d in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + d[0], c[1] + d[1])
            if not inside(n) or n in blocked or not t.step_ok(c, n):
                continue
            nc = cost + 1 + 6.0 / (1 + clear.get(n, 0)) ** 2
            if nc < best.get(n, 1e18):
                best[n], prev[n] = nc, c
                heapq.heappush(heap, (nc, n))
    if g not in prev:
        return []
    out, c = [], g
    while c is not None:
        out.append(c)
        c = prev[c]
    return out[::-1]   # start first, like terrain.path


def add(m):
    """Fills m["props"], m["tracks"] and m["groundZones"] (a map in one metre tiles). Returns a one-line summary."""
    t = terrain.Terrain(m)
    rng = random.Random("detail:" + m.get("name", ""))
    hw, hh = int(m["width"] / 2), int(m["height"] / 2)
    fire = m["hearthfire"]["pos"]
    rifts = [r["pos"] for r in m.get("rifts", [])]
    blight = m.get("blightMetres", BLIGHT)   # a smaller map may ask for less dead soil (the valley, 15 m)
    blights = []
    for r in rifts:   # a ragged blob round each rift, the same shape every run
        rr = random.Random(f"blight:{m.get('name', '')}:{r[0]}:{r[1]}")
        blights.append([[round(r[0] + blight * rr.uniform(0.8, 1.2) * math.cos(2 * math.pi * k / 16), 2),
                         round(r[1] + blight * rr.uniform(0.8, 1.2) * math.sin(2 * math.pi * k / 16), 2)] for k in range(16)])
    # Living filler trees inside the blight die: they stay wood nodes (still cut for wood), drawn dead ("look": "dead").
    # Resource groves the player needs are left alive.
    dead = 0
    for n in m["nodes"]:
        if n["kind"] == "woods" and ("_wood_" in n["id"] or "_loose_" in n["id"]) and _inside_any(blights, *n["pos"]):
            n["look"] = "dead"
            dead += 1

    # The roads first: the track and the bare middle.
    tracks, road = [], set()
    seen = t.flood(tuple(fire), "summer")
    for r in m.get("rifts", []):
        cells = t.path(seen, r["pos"])
        if not cells:
            continue
        road |= set(cells)
        cells = centre_path(t, m, fire, r["pos"]) or cells   # the trace runs down the middle of the corridor
        # 17 Nov (sim, design): the fire is 6 tiles wide; the track stops at its edge and ends on the middle of the nearest side,
        # not along a row of the base 2.5 m off its centre line.
        pts = terrain.simplify(cells[::-1])
        inside = lambda p: abs(p[0] - fire[0]) < FIRE_HALF and abs(p[1] - fire[1]) < FIRE_HALF
        cut = next((i for i, p in enumerate(pts) if inside(p)), len(pts))
        pts = pts[:cut]
        if pts:
            lx, ly = pts[-1]
            sides = [(fire[0] + FIRE_HALF, fire[1]), (fire[0] - FIRE_HALF, fire[1]), (fire[0], fire[1] + FIRE_HALF), (fire[0], fire[1] - FIRE_HALF)]
            pts.append(min(sides, key=lambda s: math.hypot(s[0] - lx, s[1] - ly)))
        # 20 Nov (world's groundmatch proof: 15 of the abbey's 43 points between walls more than 1.5 m off the middle, worst 3.8 m;
        # the walk above keeps away from walls but stands on tile centres and cuts bends): each point between walls is moved onto
        # its corridor's middle, measured the way the proof measures it (terrain.centred; check.py holds every map to it)
        pts = terrain.centred(m, pts, t)
        tracks.append({"id": "road_" + r["id"], "points": [[round(x, 2), round(y, 2)] for x, y in pts], "width": 2})

    # What takes no prop.
    taken = set(t.rock) | set(t.water) | set(t.trees)
    for c in list(road):
        for i in range(-ROAD_BARE, ROAD_BARE + 1):
            for j in range(-ROAD_BARE, ROAD_BARE + 1):
                taken.add((c[0] + i, c[1] + j))
    pre = m.get("prebuilt", {})
    sides = {}
    with open(os.path.join(HERE, "buildings.json")) as f:
        sides = {k: b.get("tiles", 1) for k, b in json.load(f).items() if isinstance(b, dict)}
    for b in pre.get("buildings", []):
        h = sides.get(b["kind"], 1) / 2 + 0.5
        for i in range(int(math.floor(b["pos"][0] - h)), int(math.ceil(b["pos"][0] + h))):
            for j in range(int(math.floor(b["pos"][1] - h)), int(math.ceil(b["pos"][1] + h))):
                taken.add((i + 0.5, j + 0.5))
    for line in pre.get("belts", []):
        for a, b in zip(line, line[1:]):
            taken |= _line_cells(a, b)
    for w in pre.get("walls", []):
        for c in _line_cells(w["from"], w["to"]):
            for i in (-1, 0, 1):
                for j in (-1, 0, 1):
                    taken.add((c[0] + i, c[1] + j))
    nodes = [n for n in m["nodes"] if n["kind"] != "woods"]
    floors = [z["polygon"] for z in m.get("beltOnly", [])]

    counts = {k: 0 for k in KINDS + CANYON_KINDS}
    items = []
    for x in range(-hw, hw):
        for y in range(-hh, hh):
            c = (x + 0.5, y + 0.5)
            if c in taken or math.dist(c, fire) < FIRE_BARE:
                continue
            near_node = min((math.dist(c, n["pos"]) - n["radius"] for n in nodes), default=1e9)
            if near_node < 1.0:
                continue
            rd = min((math.dist(c, r) for r in rifts), default=1e9)
            if rd < RIFT_PORTAL:
                continue
            if _inside_any(blights, *c):
                zone = "rift"
            elif math.dist(c, fire) < HEARTH_REACH:
                zone = "hearth"
            elif _near(t.water, c[0], c[1], SHORE_REACH):
                zone = "shore"
            elif _near(t.trees, c[0], c[1], EDGE_REACH):
                zone = "woods_edge"
            elif floors and _inside_any(floors, *c):
                zone = "floor"
            else:
                zone = "open"
            rate, mix = MIX[zone]
            if rng.random() >= rate:
                continue
            kind = rng.choices([k for k, _ in mix], [w for _, w in mix])[0]
            if kind in ROCKY and near_node < ROCK_CLEAR + 0.6:   # the prop may sit 0.4 off the tile middle
                continue
            lo, hi = SCALE.get(kind, (0.8, 1.25))
            items.append([KINDS.index(kind), round(c[0] + rng.uniform(-0.4, 0.4), 2), round(c[1] + rng.uniform(-0.4, 0.4), 2),
                          rng.randrange(360), round(rng.uniform(lo, hi), 2)])
            counts[kind] += 1

    scree = canyon(m, rng, t, taken, road, nodes, items, counts) if m.get("canyon") else []

    zones = [{"zone": "high", "polygon": p["polygon"]} for p in m.get("plateaus", [])]
    zones += [{"zone": "floor", "polygon": p} for p in floors]
    zones += [{"zone": "shore", "polygon": _grown(w["polygon"], SHORE_REACH + 1.0)} for w in m.get("water", []) if w.get("kind") != "river"]
    zones += [{"zone": "scree", "polygon": q} for q in scree]
    zones += [{"zone": "rift", "polygon": b} for b in blights]
    # 19 Nov night (Yassine: the small rocks that pave the path or ring the mountains "just take them off"): no decor rock
    kinds = KINDS + (CANYON_KINDS if m.get("canyon") else [])
    items = [it for it in items if kinds[it[0]] not in ROCKY]
    m["props"] = {"kinds": kinds, "items": items}
    m["tracks"] = tracks
    m["groundZones"] = zones
    top = ", ".join(f"{k} {v}" for k, v in sorted(counts.items(), key=lambda kv: -kv[1])[:4])
    return f"{len(items)} props ({top}), {len(tracks)} tracks, {len(zones)} ground zones, {dead} trees dead in the blight"


def main():
    sys.path.insert(0, HERE)
    mapgen = _load("mapgen")
    hand = None
    for stem in sys.argv[1:]:
        path = os.path.join(HERE, "maps", stem + ".json")
        with open(path) as f:
            m = json.load(f)
        if m.get("tileMetres") != 1:
            sys.exit(f"{stem}: not in one metre tiles")
        say = add(m)
        if "prebuilt" in m:
            hand = hand or _load("hand_maps")
            text = hand.dump_prebuilt(m)
        else:
            text = mapgen.dump(m)
        with open(path, "w") as f:
            f.write(text)
        print(f"{stem}: {say}")


if __name__ == "__main__":
    main()
