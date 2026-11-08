"""Check that a straight belt or wall line on a Hollowtide map crosses only clear ground.

Usage: python3 unity/tools/line_clear.py unity/Assets/Hollowtide/Bridge/Resources/Content/maps/mountain-hold.json x1 y1 x2 y2 [x1 y1 x2 y2 ...]
Prints every tile along each line that a tree, rock, water, forest, a prebuilt building or wall,
or the 40 m build reach from the fire would block, then CLEAR or BLOCKED per line.
Run it on every belt= and wall= line of a picture run before asking for the grant, so a run is
never spent finding a tree. Checked against the game on 2026-11-08: it predicts the "forest"
refusal of a belt at y 15 on mountain hold, and clears the belt at y 8 and the wall at y 16 that
the game then laid.
"""
import json
import math
import sys

REACH = 40.0


def inside(p, poly):
    x, y = p
    hit = False
    for i in range(len(poly)):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % len(poly)]
        if (y1 > y) != (y2 > y) and x < (x2 - x1) * (y - y1) / (y2 - y1) + x1:
            hit = not hit
    return hit


def tiles(x1, y1, x2, y2):
    n = int(max(abs(x2 - x1), abs(y2 - y1)))
    for k in range(n + 1):
        t = k / n if n else 0
        yield (x1 + (x2 - x1) * t, y1 + (y2 - y1) * t)


def blockers(m, p):
    cx, cy = math.floor(p[0]) + 0.5, math.floor(p[1]) + 0.5
    out = []
    fire = m["hearthfire"]["pos"]
    if math.dist(p, fire) > REACH:
        out.append(f"out of reach ({math.dist(p, fire):.0f} m from fire)")
    # Every node holds the tiles whose centre is within its radius, and its own tile (the sim's NodeHolds):
    # trees, rocks and ore alike. Until 8 Nov this checked trees only and missed the copper under a sawmill.
    for n in m["nodes"]:
        nx, ny = n["pos"]
        same = math.floor(nx) == math.floor(p[0]) and math.floor(ny) == math.floor(p[1])
        if same or math.dist((cx, cy), (nx, ny)) <= n.get("radius", 1.0):
            out.append(("tree " if n["kind"] == "woods" else n["kind"] + " ") + n["id"])
    for key in ("mountains", "water", "forest"):
        for area in m.get(key, []):
            if inside((cx, cy), area["polygon"]):
                out.append(key + " " + area["id"])
    for b in m.get("prebuilt", {}).get("buildings", []):
        bx, by = b["pos"]
        if abs(cx - bx) <= 1.0 and abs(cy - by) <= 1.0:
            out.append("building " + b["kind"])
    for w in m.get("prebuilt", {}).get("walls", []):
        for q in tiles(*w["from"], *w["to"]):
            if math.floor(q[0]) == math.floor(p[0]) and math.floor(q[1]) == math.floor(p[1]):
                out.append("wall " + w["kind"])
                break
    return out


def main():
    m = json.load(open(sys.argv[1]))
    nums = [float(v) for v in sys.argv[2:]]
    for i in range(0, len(nums), 4):
        line = nums[i:i + 4]
        bad = [(p, b) for p in tiles(*line) for b in [blockers(m, p)] if b]
        for p, b in bad:
            print(f"  ({p[0]:.0f}, {p[1]:.0f}): {', '.join(b)}")
        print(f"line {line}: {'BLOCKED' if bad else 'CLEAR'}")


if __name__ == "__main__":
    main()
