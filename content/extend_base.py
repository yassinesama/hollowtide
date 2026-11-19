"""19 Nov night (design): his base past night 6 does not exist yet, so grow the night 6 base the way he grew it on nights 1 to 6
(02:06 run: towers 5, 7, 8, 9, 11, 11, mostly ballistas; on night 6 seven towers raised to stone and walls begun in plank and ironbound;
base level 3 from night 4). Each night past 6: one tower more in his mix (ballista, arrow, ballista, volley, ballista, arrow) by his plateau
group, two towers one level up (wood to stone, then stone to iron, the oldest first), four wooden wall pieces to stone. Provisional until he
plays that far. Writes n7.json to n12.json beside n6.json; tools/headless style-night plays them (README there).
Usage: python3 -I content/extend_base.py [folder with n6.json; default docs/playtest/his-bases]"""
import copy
import json
import os
import sys

SCR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "docs", "playtest", "his-bases")
ADD = {7: "ballista_mast", 8: "arrow_tower", 9: "ballista_mast", 10: "volley_tower", 11: "ballista_mast", 12: "arrow_tower"}
base = json.load(open(f"{SCR}/n6.json"))
plateau = [t for t in base["towers"] if t["y"] < -20]
near = [round(sum(t["x"] for t in plateau) / len(plateau)), round(sum(t["y"] for t in plateau) / len(plateau))]
cur = copy.deepcopy(base)
for n in range(7, 13):
    cur["night"] = n
    cur["towers"].append({"kind": ADD[n], "near": near, "level": 0})
    ups = 0
    for want in (0, 1):   # the oldest wooden ones first, then stone to iron
        for t in cur["towers"]:
            if ups < 2 and t["level"] == want:
                t["level"] += 1
                ups += 1
    walls = 0
    for w in cur["walls"]:
        if walls < 4 and w["kind"] in ("palisade", "plank"):
            w["kind"] = "stone"
            walls += 1
    cur["extended"] = f"his night 6 base grown {n - 6} nights at his own pace (provisional)"
    json.dump(cur, open(f"{SCR}/n{n}.json", "w"))
    lv = sorted((t["kind"], t["level"]) for t in cur["towers"])
    print(f"night {n}: {len(cur['towers'])} towers, levels {[l for _, l in lv].count(0)} wood / {[l for _, l in lv].count(1)} stone / {[l for _, l in lv].count(2)} iron, "
          f"stone walls {sum(1 for w in cur['walls'] if w['kind'] == 'stone')}, wooden {sum(1 for w in cur['walls'] if w['kind'] in ('palisade', 'plank'))}")
