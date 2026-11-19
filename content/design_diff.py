"""Compare two map designs (content/maps/designs format): every changed tile grouped into patches, each patch with its
place in metres (x, y; y north, origin at the centre), its size and what it changed from and to.
Usage: python3 -I content/design_diff.py <old design.json> <new design.json>"""
import json
import sys
from collections import Counter

def load(arg):
    if arg.startswith("map:"):   # a map of content turned into a design by the map designer's own from_map
        import importlib.util
        import os
        p = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "tools", "wavedesign", "mapdesign.py")
        spec = importlib.util.spec_from_file_location("mapdesign", p)
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        return mod.from_map(arg[4:])
    return json.load(open(arg))


a, b = load(sys.argv[1]), load(sys.argv[2])
W, H = b["width"], b["height"]
assert (a["width"], a["height"]) == (W, H), "the two designs differ in size"
changed = {(c, r): (a["rows"][r][c], b["rows"][r][c]) for r in range(H) for c in range(W) if a["rows"][r][c] != b["rows"][r][c]}
left, groups = set(changed), []
while left:
    start = left.pop()
    g, todo = {start}, [start]
    while todo:
        c, r = todo.pop()
        for n in ((c + 1, r), (c - 1, r), (c, r + 1), (c, r - 1)):
            if n in left:
                left.discard(n)
                g.add(n)
                todo.append(n)
    groups.append(g)
X = lambda c: -W / 2 + c + 0.5
Y = lambda r: H / 2 - r - 0.5
print(f"{len(changed)} tiles changed in {len(groups)} patches")
for g in sorted(groups, key=len, reverse=True):
    xs = [X(c) for c, r in g]
    ys = [Y(r) for c, r in g]
    kinds = Counter(changed[p] for p in g)
    what = ", ".join(f"{n} {o}>{w}" for (o, w), n in kinds.most_common())
    print(f"{len(g):4d} tiles, x {min(xs):.1f} to {max(xs):.1f}, y {min(ys):.1f} to {max(ys):.1f}: {what}")
for k in ("base", "rifts"):
    if a.get(k) != b.get(k):
        print(f"{k}: {a.get(k)} -> {b.get(k)}")
