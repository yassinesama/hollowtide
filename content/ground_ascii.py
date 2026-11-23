"""Print a map's ground as letters, one per tile, to read the edges around a spot (22 Nov, card level1-slope).
"#" rock, "^" raised ground (a plateau), "/" a ramp's slope, "~" water, "." low ground, "W" a wall piece, "*" the marked points.
Usage: python3 -I content/ground_ascii.py <map> x0 x1 y0 y1 [x,y ...]   (metres, north up; tiles are 1 m on the abbey)"""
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


def polys(rows):
    for r in rows or []:
        p = r.get("polygon") if isinstance(r, dict) else r
        if p:
            yield p


def main():
    name, x0, x1, y0, y1 = sys.argv[1], *map(float, sys.argv[2:6])
    marks = [tuple(map(float, a.split(","))) for a in sys.argv[6:]]
    m = json.load(open(os.path.join(HERE, "maps", f"{name}.json")))
    rock, water, high = list(polys(m.get("mountains"))), list(polys(m.get("water"))), list(polys(m.get("plateaus")))
    ramps = [r for p in m.get("plateaus", []) for r in p.get("ramps", []) or []]
    slopes = [p.get("slope") for p in m.get("plateaus", []) if p.get("slope")]
    walls = [w for w in m.get("prebuilt", {}).get("walls", [])] if isinstance(m.get("prebuilt"), dict) else []
    print(f"{name}: x {x0:g} to {x1:g} (left to right), y {y1:g} (top) to {y0:g}; plateaus {[p.get('id') for p in m.get('plateaus', [])]}")
    print("ramps:", ramps, "slopes:", slopes)
    y = y1 - 0.5
    while y > y0:
        line, x = "", x0 + 0.5
        while x < x1:
            ch = "."
            if any(inside(p, x, y) for p in water): ch = "~"
            if any(inside(p, x, y) for p in high): ch = "^"
            if any(inside(p, x, y) for p in rock): ch = "#"
            for w in walls:
                (ax, ay), (bx, by) = w["from"], w["to"]
                if min(ax, bx) - 0.5 <= x <= max(ax, bx) + 0.5 and min(ay, by) - 0.5 <= y <= max(ay, by) + 0.5: ch = "W"
            if any(abs(mx - x) < 0.5 and abs(my - y) < 0.5 for mx, my in marks): ch = "*"
            line += ch
            x += 1
        print(f"{y:6.1f} {line}")
        y -= 1


if __name__ == "__main__":
    main()
