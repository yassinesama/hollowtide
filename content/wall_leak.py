"""Does a rift reach the fire past a played base's walls, and through which cells that were rock on another version of the map?
Usage: python3 -I content/wall_leak.py <map.json> <base.json> [old map.json]
Walls are edges between tiles (a wall from (x, y) to (x, y+1) parts the tiles either side of the line x)."""
import importlib.util
import json
from collections import deque
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("terrain", os.path.join(HERE, "terrain.py"))
t = importlib.util.module_from_spec(spec)
spec.loader.exec_module(t)


def flood(m, walls, start):
    T = t.Terrain(m)
    blocked = T.blocked("summer")
    hw, hh = m["width"] / 2, m["height"] / 2
    seen = {start: None}
    todo = deque([start])   # breadth first, so the route back is the shortest one (a depth first trail wanders, 19 Nov night)
    while todo:
        c = todo.popleft()
        for d in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + d[0], c[1] + d[1])
            if n in seen or n in blocked or abs(n[0]) > hw or abs(n[1]) > hh:
                continue
            if frozenset({c, n}) in walls or not T.step_ok(c, n):
                continue
            seen[n] = c
            todo.append(n)
    return seen


def wall_edges(base):
    edges = set()
    for w in base["walls"]:
        (ax, ay), (bx, by) = w["from"], w["to"]
        if ax == bx:
            y = min(ay, by) + 0.5
            edges.add(frozenset({(ax - 0.5, y), (ax + 0.5, y)}))
        else:
            x = min(ax, bx) + 0.5
            edges.add(frozenset({(x, ay - 0.5), (x, ay + 0.5)}))
    return edges


def leaks(m, base, old=None):
    """Per rift: (reaches the fire, the cells of its route that were rock on the old map)."""
    walls = wall_edges(base)
    fire = m["hearthfire"]["pos"]
    f = (math.floor(fire[0]) + 0.5, math.floor(fire[1]) + 0.5)
    old_rock = t.Terrain(old).rock if old else set()
    out = {}
    for r in m["rifts"]:
        s = (math.floor(r["pos"][0]) + 0.5, math.floor(r["pos"][1]) + 0.5)
        seen = flood(m, walls, s)
        route, q = [], f if f in seen else None
        while q is not None:
            route.append(q)
            q = seen[q]
        out[r["id"]] = (f in seen, [c for c in route if c in old_rock])
    return out


if __name__ == "__main__":
    m = json.load(open(sys.argv[1]))
    base = json.load(open(sys.argv[2]))
    old = json.load(open(sys.argv[3])) if len(sys.argv) > 3 else None
    for rid, (reach, through) in leaks(m, base, old).items():
        print(f"{rid}: {'REACHES the fire past the walls' if reach else 'held by the walls'}" + (f", through old rock at {through}" if through else ""))
