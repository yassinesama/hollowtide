"""Groves of a map nearest its fire: name, trees, centre, distance, and a free 3 by 3 camp spot at the grove's edge facing the fire.
Usage: python3 -I content/groves_near.py <map name> [how many]"""
import json
import math
import os
import re
import sys
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
m = json.load(open(os.path.join(HERE, "maps", sys.argv[1] + ".json")))
fire = m["hearthfire"]["pos"]
groves = defaultdict(list)
for n in m["nodes"]:
    if n["kind"] == "woods":
        groves[re.sub(r"_\d+$", "", n["id"])].append(n["pos"])
taken = {tuple(p) for v in groves.values() for p in v}
pre = [b["pos"] for b in m.get("prebuilt", {}).get("buildings", [])]


def centre(v):
    return (sum(p[0] for p in v) / len(v), sum(p[1] for p in v) / len(v))


sys.path.insert(0, HERE)
import terrain  # noqa: E402

T = terrain.Terrain(m)
hard = T.rock | T.trees | set(T.plateau_of) | T.ramp_tiles


def camp_spot(v):
    """The free lumber camp spot (2 by 2, on a tile corner) touching the grove (a tree within 2.5 m) nearest the fire."""
    best = None
    for x in range(int(min(p[0] for p in v)) - 4, int(max(p[0] for p in v)) + 5):
        for y in range(int(min(p[1] for p in v)) - 4, int(max(p[1] for p in v)) + 5):
            tiles = {(x - 0.5, y - 0.5), (x + 0.5, y - 0.5), (x - 0.5, y + 0.5), (x + 0.5, y + 0.5)}
            if tiles & hard or any(math.dist((x, y), b) < 3 for b in pre) or math.dist((x, y), fire) < 6:
                continue
            if not any(math.dist((x, y), p) <= 2.5 for p in v):
                continue
            d = math.dist((x, y), fire)
            if best is None or d < best[0]:
                best = (d, [x, y])
    return best and best[1]


rows = sorted(groves.items(), key=lambda kv: math.dist(fire, centre(kv[1])))
for name, v in rows[: int(sys.argv[2]) if len(sys.argv) > 2 else 10]:
    c = centre(v)
    claimed = any(math.dist(c, p) < 6 for p in pre)
    print(f"{name}: {len(v)} trees, centre ({c[0]:.1f}, {c[1]:.1f}), {math.dist(fire, c):.1f} m from the fire, camp spot {camp_spot(v)}{', a start camp is there' if claimed else ''}")
