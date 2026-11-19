"""19 Nov night (design: drakelings in the bats' rows, one per 4 bats; cloggers as a pair with the archers' escort; each with a day
scout the day before and its first sight advice; at most two new kinds a night). Nights 4 and 5 already bring two new kinds each,
so the clogger starts on night 3 (beside the exploder) and the drakeling on night 7 (nothing new there). Writes the abbey's wave
design: from its first night on, every archer row has a pair of cloggers walking with it, and every bat row a drakeling row
(a quarter of the bats, at least one) at the same moment; one scout of each in the day rows of its first night.
Run once: python3 -I content/new_kinds_waves.py, then the abbey through safe_map.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
CLOGGER_FROM, DRAKELING_FROM = 3, 7
p = os.path.join(HERE, "maps", "abbey-waves-design.json")
d = json.load(open(p))
for w in d["waves"]:
    n = w["night"]
    rows = w.get("rift_b", [])
    if any(r["enemy"] in ("bone_clogger", "bone_drakeling") for r in rows):
        continue
    add = []
    if n >= CLOGGER_FROM:
        if any(r["enemy"] == "bone_archer" and not r.get("follows") for r in rows):
            add.append({"enemy": "bone_clogger", "count": 2, "groups": 1, "secondsApart": 0, "follows": "bone_archer"})
    if n >= DRAKELING_FROM:
        for r in rows:
            if r["enemy"] == "bat":
                add.append({"enemy": "bone_drakeling", "count": max(1, r["count"] // 4), "groups": r.get("groups", 1),
                            "secondsApart": r.get("secondsApart", 0), "delaySeconds": r.get("delaySeconds", 0)})
    rows += add
    day = w.setdefault("day", {}).setdefault("rift_b", [])
    for kind, first in (("bone_clogger", CLOGGER_FROM), ("bone_drakeling", DRAKELING_FROM)):
        if n == first and not any(r["enemy"] == kind for r in day):
            day.append({"enemy": kind, "count": 1, "groups": 1, "delaySeconds": 90})
    if add:
        print(f"night {n}: " + ", ".join(f"{r['count']} {r['enemy']}" for r in add))
open(p, "w").write(json.dumps(d, indent=1, ensure_ascii=False) + "\n")
