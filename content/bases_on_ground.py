"""Which of his saved bases (content/his-bases) lose a piece when the abbey's ground changes: every tower, building, wall and trap
whose tiles now lie on a slope, on rock, under a tree, or on another height than in the abbey map of a git commit (default HEAD).
Belts are not saved in a base. Usage: python3 -I content/bases_on_ground.py [<commit, default HEAD>]"""
import glob
import json
import math
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import terrain  # noqa: E402

SIDES = {k: b.get("tiles", 1) for k, b in json.load(open(os.path.join(HERE, "buildings.json"))).items() if isinstance(b, dict)}


def ground(m):
    t = terrain.Terrain(m)
    return t, terrain.slope_tiles(m)


def tiles_of(piece):
    """The tile centres a saved piece stands on."""
    if "from" not in piece:
        s = SIDES.get(piece["kind"], 1)
        px, py = (piece["x"], piece["y"]) if "x" in piece else piece.get("pos") or piece["near"]   # "near": a piece placed by the night maker near this spot
        x0, y0 = px - s / 2, py - s / 2
        return [(math.floor(x0 + i) + 0.5, math.floor(y0 + j) + 0.5) for i in range(s) for j in range(s)]
    (ax, ay), (bx, by) = piece["from"], piece["to"]
    n = max(1, int(round(max(abs(bx - ax), abs(by - ay)))))
    out = set()
    for k in range(n):
        px, py = ax + (bx - ax) * (k + 0.5) / n, ay + (by - ay) * (k + 0.5) / n
        if ax == bx and ax == int(ax):   # a wall along a tile edge: the two tiles beside it
            out |= {(ax - 0.5, math.floor(py) + 0.5), (ax + 0.5, math.floor(py) + 0.5)}
        elif ay == by and ay == int(ay):
            out |= {(math.floor(px) + 0.5, ay - 0.5), (math.floor(px) + 0.5, ay + 0.5)}
        else:
            out.add((math.floor(px) + 0.5, math.floor(py) + 0.5))
    return sorted(out)


def why(c, new, old):
    t, slope = new
    ot, oslope = old
    if c in t.rock and c not in ot.rock:
        return "now rock"
    if c in t.trees and c not in ot.trees:
        return "now under a tree"
    if c in slope and c not in oslope:
        return "now on a ramp's slope"
    if t.plateau_of.get(c, -1) != ot.plateau_of.get(c, -1):
        return "now raised ground" if c in t.plateau_of else "now low ground"
    return None


def main():
    ref = sys.argv[1] if len(sys.argv) > 1 else "HEAD"
    old_m = json.loads(subprocess.run(["git", "-C", HERE, "show", f"{ref}:content/maps/abbey.json"], capture_output=True, text=True, check=True).stdout)
    new_m = json.load(open(os.path.join(HERE, "maps", "abbey.json")))
    new, old = ground(new_m), ground(old_m)
    for f in sorted(glob.glob(os.path.join(HERE, "his-bases", "n*.json")), key=lambda p: int(os.path.basename(p)[1:-5])):
        base = json.load(open(f))
        hits = []
        for group in ("towers", "walls", "traps", "others"):
            for p in base.get(group, []):
                reasons = {why(c, new, old) for c in tiles_of(p)} - {None}
                if reasons:
                    at = (p["x"], p["y"]) if "x" in p else (p.get("pos") or p.get("near"))
                    where = f"from {p['from']} to {p['to']}" if "from" in p else f"at x {at[0]:g}, y {at[1]:g}"
                    hits.append(f"{p['kind'].replace('_', ' ')} {where} ({', '.join(sorted(reasons))})")
        name = os.path.basename(f)[:-5]
        print(f"{name}: " + ("unchanged" if not hits else f"{len(hits)} piece(s): " + "; ".join(hits)))


if __name__ == "__main__":
    main()
