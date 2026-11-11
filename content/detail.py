#!/usr/bin/env python3
"""Map detail (10 Nov, DESIGN.md "Ground texture and map detail"): small props scattered over a map by zone, the worn cart
track along each monster road, and the ground zones World textures by. Works on a map in one metre tiles and fills three
keys World reads (agreed with shift-world):

- "props": {"kinds": [...], "items": [[kindIndex, x, y, yawDegrees, scale], ...]}, the props drawn instanced, blocking
  nothing. Art/Models/props/prop_<kind>.glb is each kind's model.
- "tracks": [{"id", "points", "width"}], the summer road from each rift to the fire, painted into the ground.
- "groundZones": [{"zone", "polygon"}], zones "high" (plateaus), "floor" (beltOnly), "shore" (round each lake) and "rift"
  (round each rift); where they overlap, the later one wins.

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
HEARTH_REACH = 22.0  # metres round the fire with the most flowers
RIFT_PORTAL = 5.0    # the portal itself stays bare
SHORE_REACH = 2.5    # metres from water
EDGE_REACH = 2.5     # metres from a tree
FIRE_BARE = 5.0      # metres round the fire's middle
ROAD_BARE = 1        # tiles either side of a road's middle
SCALE = {"dead_tree": (0.9, 1.2), "fallen_log": (0.8, 1.1), "boulder_small": (0.7, 1.3)}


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
        tracks.append({"id": "road_" + r["id"], "points": [[round(x, 2), round(y, 2)] for x, y in terrain.simplify(cells[::-1])], "width": 2})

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

    counts = {k: 0 for k in KINDS}
    items = []
    for x in range(-hw, hw):
        for y in range(-hh, hh):
            c = (x + 0.5, y + 0.5)
            if c in taken or math.dist(c, fire) < FIRE_BARE:
                continue
            if any(math.dist(c, n["pos"]) < n["radius"] + 1.0 for n in nodes):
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
            lo, hi = SCALE.get(kind, (0.8, 1.25))
            items.append([KINDS.index(kind), round(c[0] + rng.uniform(-0.4, 0.4), 2), round(c[1] + rng.uniform(-0.4, 0.4), 2),
                          rng.randrange(360), round(rng.uniform(lo, hi), 2)])
            counts[kind] += 1

    zones = [{"zone": "high", "polygon": p["polygon"]} for p in m.get("plateaus", [])]
    zones += [{"zone": "floor", "polygon": p} for p in floors]
    zones += [{"zone": "shore", "polygon": _grown(w["polygon"], SHORE_REACH + 1.0)} for w in m.get("water", []) if w.get("kind") != "river"]
    zones += [{"zone": "rift", "polygon": b} for b in blights]
    m["props"] = {"kinds": KINDS, "items": items}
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
