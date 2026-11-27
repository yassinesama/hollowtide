"""Move the rifts of a drawn map further out, keeping everything else as drawn (26 Nov, card two-gates-room, his words on the two gates:
"the choke point where I add my walls is very close to the rift ... more ground between the rift and where he builds, about half again").
Each rift's clearing is stretched toward the base: the drawing's column at the rift is repeated N times just inside the rift, so the
clearing's outer end, and the rift in it, stand N tiles further out and the road from the rift to everything nearer the base is N tiles
longer. Trees in the repeated column are left out (a rift's clearing is bare earth). The canvas grows by the larger of the moves on both
sides, with plain rock on the side that moved less, so the base stays in the middle and no other cell moves relative to it.

Usage: python3 -I content/rift_out.py <design file> <side>=<tiles> [<side>=<tiles>]    e.g. rift_out.py content/maps/designs/two-gates.map.json west=7 east=8
The file is rewritten in place, so run it on a drawing as it stands in git, once; it adds "riftOut" to the drawing as a note of what was done.
Then rebuild the game's map from it: python3 -I content/safe_map.py <name>."""
import json
import math
import sys


def move_out(design, moves):
    """The drawing with each side's rift moved out by moves[side] tiles. Returns the new design (the old is not changed)."""
    W, H = design["width"], design["height"]
    by_side = {r["side"]: r for r in design["rifts"]}
    big = max(moves.values())
    col = {side: int(math.floor(by_side[side]["pos"][0] + W / 2)) for side in moves}   # the rift's column in the old rows
    west, east = moves.get("west", 0), moves.get("east", 0)
    rows = []
    for row in design["rows"]:
        out = "#" * (big - west)
        if "west" in col:
            out += row[:col["west"] + 1] + ("." if row[col["west"]] == "T" else row[col["west"]]) * west
            start = col["west"] + 1
        else:
            start = 0
        if "east" in col:
            out += row[start:col["east"]] + ("." if row[col["east"]] == "T" else row[col["east"]]) * east + row[col["east"]:]
        else:
            out += row[start:]
        rows.append(out + "#" * (big - east))
    new = dict(design, rows=rows, width=W + 2 * big, riftOut=moves)
    new["rifts"] = [dict(r, pos=[r["pos"][0] + (r["pos"][0] > 0 and 1 or -1) * moves.get(r["side"], 0), r["pos"][1]]) for r in design["rifts"]]
    assert all(len(r) == new["width"] for r in rows), "a row came out the wrong length"
    return new


def main():
    path = sys.argv[1]
    moves = {a.split("=")[0]: int(a.split("=")[1]) for a in sys.argv[2:]}
    if not moves or set(moves) - {"west", "east"}:
        sys.exit("rift_out: give west=<tiles> and/or east=<tiles>")
    with open(path) as f:
        design = json.load(f)
    if "riftOut" in design:
        sys.exit(f"rift_out: {path} was moved out already ({design['riftOut']}); take the drawing from git and run it once")
    new = move_out(design, moves)
    with open(path, "w") as f:
        json.dump(new, f, indent=0)
        f.write("\n")
    print(f"{path}: rifts moved out {moves}, canvas {design['width']} to {new['width']} wide, rifts at {[r['pos'] for r in new['rifts']]}")


if __name__ == "__main__":
    main()
