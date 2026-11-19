"""19 Nov evening (Yassine, night 3: "they'll explode a wall and then do nothing. We should have some runners tanking first,
explosion, runners + archers, explosion, runners etc."). Rewrites the abbey's night 3 and night 5 rift_b rows so each exploder group
is led by runners that soak the towers and followed, a second or two after its blast, by runners (and on night 3 archers) that use
the hole; no night ends on breakers. Counts per kind stay as they were. Timings on the abbey's road from rift b to the south wall
(87 m: runners 4.5 m/s 19 s, exploders 3.5 m/s 25 s, archers 3 m/s 29 s); check.py's check_breach holds the rule for every night.
Run once: python3 -I content/breach_rework.py, then hand_maps.py abbey (through safe_map.py)."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
p = os.path.join(HERE, "maps", "abbey-waves-design.json")
d = json.load(open(p))


def row(enemy, count, delay, groups=1, apart=0):
    return {"enemy": enemy, "count": count, "groups": groups, "secondsApart": apart, "delaySeconds": delay}


NEW = {
    3: [row("runner", 81, 0), row("runner", 117, 25), row("bat", 3, 30),
        row("exploder", 13, 30),                          # at the wall at 55 s, behind the 25 s runners (49 s)
        row("runner", 75, 38), row("bone_archer", 2, 28),  # at 57 s: through the hole
        row("runner", 75, 50),
        row("runner", 92, 75),                            # at 94 s: soak
        row("exploder", 13, 80),                          # at 105 s
        row("runner", 91, 88), row("bone_archer", 2, 78)],  # at 107 s: through, and the last to come
    5: None,
}
for w in d["waves"]:
    if w["night"] == 3:
        old = {}
        for r in w["rift_b"]:
            old[r["enemy"]] = old.get(r["enemy"], 0) + r["count"]
        new = {}
        for r in NEW[3]:
            new[r["enemy"]] = new.get(r["enemy"], 0) + r["count"]
        assert old == new, (old, new)
        w["rift_b"] = NEW[3]
    if w["night"] == 5:
        rows = w["rift_b"]
        last = next(r for r in rows if r["enemy"] == "runner" and r.get("delaySeconds") == 75 and not r.get("follows"))
        ex = next(r for r in rows if r["enemy"] == "exploder" and not r.get("follows"))
        assert ex["delaySeconds"] == 80 and ex.get("groups") == 2 and ex.get("secondsApart") == 6, ex
        # the 75 s runners split: the soak ahead of the exploders, then one group a couple of seconds behind each blast
        follow = last["count"] * 2 // 7
        last["count"] -= 2 * follow
        rows += [row("runner", follow, 88), row("runner", follow, 94)]
open(p, "w").write(json.dumps(d, indent=1, ensure_ascii=False) + "\n")
print("night 3 and night 5 rift_b rewritten")
