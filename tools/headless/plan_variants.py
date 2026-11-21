"""The average and the lazy bot made from the strong plan (21 Nov, his ask "also some others but verify they make sense").

average: the same opening, every second tower left out (with its camp and belt), waits longer for money and lets fewer moves go first; from day 2 it grows the fire when it can.
lazy: the first 12 moves only (a camp or two, a tower or two), then it stops building; it only gathers, mends and stands.

    python3 -I tools/headless/plan_variants.py <strong.json> <out folder>
"""
import json
import os
import sys

TOWERS = {"arrow_tower", "volley_tower", "ballista_mast", "catapult", "tesla_tower"}


def main():
    strong = json.load(open(sys.argv[1]))
    out = sys.argv[2]
    moves = strong["moves"]
    towers = [m["id"] for m in moves if m["do"] == "build" and m["kind"] in TOWERS]
    drop = set(towers[1::2])
    feeders = {m["from"] for m in moves if m["do"] == "link" and m["to"] in drop}
    drop |= feeders
    avg = [m for m in moves if m.get("id") not in drop and m.get("from") not in drop and m.get("to") not in drop]
    json.dump(dict(strong, name="average", moves=avg, wait=60, ahead=2, growFrom=2), open(os.path.join(out, "average.json"), "w"), indent=1)
    json.dump(dict(strong, name="lazy", moves=moves[:12], wait=60, ahead=1, growFrom=0, spendSpare=False), open(os.path.join(out, "lazy.json"), "w"), indent=1)
    json.dump(dict(strong, name="strong"), open(os.path.join(out, "strong.json"), "w"), indent=1)
    print(f"strong {len(moves)} moves, {len(towers)} towers; average {len(avg)} moves; lazy 12 moves")


if __name__ == "__main__":
    main()
