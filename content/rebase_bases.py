"""19 Nov evening (design: rebuild his style bases under the new tower prices, with the income he had each day and his placement
habits). Writes content/his-bases-priced/n<N>.json from content/his-bases/n<N>.json. A tower the new prices put out of reach
that night becomes arrow towers worth the same wood beside its spot (30 wood each): a volley before planks flow (nights 1 and 2,
old 90 wood, so 3 arrow towers), a ballista before night 3 (3 arrow towers). Later volleys and ballistas stay where he put them.
Usage: python3 -I content/rebase_bases.py"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC, DST = os.path.join(HERE, "his-bases"), os.path.join(HERE, "his-bases-priced")
SWAP = {"volley_tower": 2, "ballista_mast": 2}   # up to this night the kind becomes arrow towers (planks flow by night 3)
ARROWS_FOR = {"volley_tower": 3, "ballista_mast": 3}
OFFSETS = [(0, 0), (2, 0), (0, 2), (-2, 0), (0, -2), (2, 2), (-2, 2), (2, -2), (-2, -2), (4, 0), (0, 4), (-4, 0)]

sys.path.insert(0, HERE)
import check as _check  # noqa: E402
import terrain as _terrain  # noqa: E402

_m = json.load(open(os.path.join(HERE, "maps", "abbey.json")))
_T = _terrain.Terrain(_m)
_slope = _check.slope_tiles(_m)


def fits(x, y):
    """A 2 by 2 tower spot on one level, off any slope and off rock and trees."""
    tiles = [(x - 0.5, y - 0.5), (x + 0.5, y - 0.5), (x - 0.5, y + 0.5), (x + 0.5, y + 0.5)]
    levels = {_T.plateau_of.get(c, -1) for c in tiles}
    return len(levels) == 1 and not any(c in _slope or c in _T.rock or c in _T.trees for c in tiles)


os.makedirs(DST, exist_ok=True)
for f in sorted(os.listdir(SRC)):
    if not f.endswith(".json"):
        continue
    L = json.load(open(os.path.join(SRC, f)))
    night = L.get("night", int(f[1:-5]))
    taken = {(t["x"], t["y"]) for t in L["towers"] if "x" in t}
    out = []
    for t in L["towers"]:
        if t["kind"] in SWAP and night <= SWAP[t["kind"]] and "x" in t:
            taken.discard((t["x"], t["y"]))
            placed = 0
            for dx, dy in OFFSETS:
                spot = (t["x"] + dx, t["y"] + dy)
                if spot in taken or not fits(*spot):
                    continue
                out.append(dict(t, kind="arrow_tower", x=spot[0], y=spot[1]))
                taken.add(spot)
                placed += 1
                if placed == ARROWS_FOR[t["kind"]]:
                    break
        else:
            out.append(t)
    L["towers"] = out
    json.dump(L, open(os.path.join(DST, f), "w"), indent=1)
    kinds = {}
    for t in out:
        kinds[t["kind"]] = kinds.get(t["kind"], 0) + 1
    print(f"{f}: {kinds}")
