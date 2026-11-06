"""Where can a grove stand on a map, growing away from the fire? Prints tile centres, nearest the fire first.

Usage: python3 -I -B find_grove_room.py <map stem> <min distance> <max distance> [trees]

A spot counts when no tree lands on rock, water, a road or a prebuilt piece and groves.stands_clear holds against every node
that is not a filler tree. Filler trees may be cleared by the new grove, so they do not count.
"""
import importlib.util
import json
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def load_module(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


terrain = load_module("terrain")
groves = load_module("groves")
FILLER = re.compile(r"_wood_|_loose_|^woods_light_")  # the light groves are the ones being placed


def prebuilt_tiles(m):
    """Tiles under prebuilt buildings, belts and walls, with one tile of room round each."""
    pre = m.get("prebuilt", {})
    pts = [b["pos"] for b in pre.get("buildings", [])] + [s["pos"] for s in pre.get("splitters", [])]
    for line in pre.get("belts", []):
        for a, b in zip(line, line[1:]):
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1]))) or 1
            pts += [(a[0] + (b[0] - a[0]) * s / steps, a[1] + (b[1] - a[1]) * s / steps) for s in range(steps + 1)]
    for w in pre.get("walls", []):
        steps = int(max(abs(w["from"][0] - w["to"][0]), abs(w["from"][1] - w["to"][1]))) or 1
        pts += [(w["from"][0] + (w["to"][0] - w["from"][0]) * s / steps, w["from"][1] + (w["to"][1] - w["from"][1]) * s / steps) for s in range(steps + 1)]
    return {(math.floor(x) + 0.5 + dx, math.floor(y) + 0.5 + dy) for x, y in pts for dx in (-1, 0, 1) for dy in (-1, 0, 1)}


def main():
    stem, lo, hi = sys.argv[1], float(sys.argv[2]), float(sys.argv[3])
    size = int(sys.argv[4]) if len(sys.argv) > 4 else groves.CAMP_TREES
    with open(os.path.join(HERE, "maps", stem + ".json")) as f:
        m = json.load(f)
    t = terrain.Terrain(m)
    fire = m["hearthfire"]["pos"]
    solid = t.rock | t.water | set(t.plateau_of)
    road = set()
    for season in ("summer", "winter"):
        s = t.flood(fire, season)
        for r in m["rifts"]:
            road |= set(t.path(s, r["pos"]))
    road = {(x + dx, y + dy) for x, y in road for dx in (-2, -1, 0, 1, 2) for dy in (-2, -1, 0, 1, 2)}
    keep = [n for n in m["nodes"] if not FILLER.search(n["id"])]
    blocked = prebuilt_tiles(m)
    found = []
    for i in range(-int(hi) - 1, int(hi) + 1):
        for j in range(-int(hi) - 1, int(hi) + 1):
            c = (fire[0] + i + 0.5 - (fire[0] % 1), fire[1] + j + 0.5 - (fire[1] % 1))
            d = math.dist(c, fire)
            if not lo <= d <= hi:
                continue
            grove = groves.nodes("x", c[0], c[1], size, 40, 1.0, turn=groves.away(c[0], c[1], fire))
            trees = [tuple(n["pos"]) for n in grove]
            if any(p in solid or p in road or p in blocked for p in trees):
                continue
            if not groves.stands_clear(grove, keep):
                continue
            if any(abs(p[0]) > m["width"] / 2 - 1 or abs(p[1]) > m["height"] / 2 - 1 for p in trees):
                continue
            found.append((round(d, 1), c, sum(1 for n in m["nodes"] if FILLER.search(n["id"]) and tuple(n["pos"]) in trees)))
    for d, c, cleared in sorted(found):
        print(d, c, "filler trees on it", cleared)
    print(len(found), "spots")


if __name__ == "__main__":
    main()
