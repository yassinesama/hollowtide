"""21 Nov (Yassine on night6-jump: "that delta from day 5 and 6 isn't normal ... reduce so it grows slowly in difficulty and
combination"). Reshapes the abbey's hand made nights in its wave design file, the one source of the abbey's nights:

1. One new kind a night. FIRST_NIGHT says the night each kind first comes; a kind is taken out of every night and day before
   it, and the day of its first night gets one scout (the day before that night, as before). A row that followed a kind that
   is gone keeps its time and walks alone.
2. The crowd grows slowly. A night's weight is the life of all its monsters, bosses left out (a husk weighs 5 runners).
   Nights up to KEEP_UNTIL keep the weight they have (his bases hold them); every later night weighs STEP times the one
   before. Only the runner rows are resized, all by the same factor, so the shape of the night (who comes when) stays.

Bosses, moons, timings and the other kinds' counts are left as they are. The audit (content/audit.py, waves) fails a night
whose count or weight is more than 1.6 times the night before, or that brings more than one new kind.
Run: python3 -I content/slow_nights.py [--dry], then python3 -I content/safe_map.py abbey"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
DESIGN = os.path.join(HERE, "maps", "abbey-waves-design.json")
STEP = 1.3          # each night weighs this much more than the one before (the audit's ceiling is 1.6)
KEEP_UNTIL = 3      # nights 1 to 3 keep their weight: his bases and the strong bot hold them
# One new kind a night (runners from night 1). Moved from 19 Nov's order: the clogger from night 3 (it came beside the
# exploder), the ram from night 6 (beside the catapult), the catapult from 6, the drakeling from 7 (one night after the rams).
FIRST_NIGHT = {"bat": 1, "bone_archer": 2, "exploder": 3, "shield_husk": 4, "husk": 5, "bone_clogger": 6,
               "bone_drakeling": 7, "carrion_kite": 8, "skeleton_catapult": 9, "ram_carrier": 10}
# 22 Nov, stone-must: the drakelings come on night 7 with their tanks (content/stone_must.py) and the ram takes their night 10.
RIFTS = ("rift_a", "rift_b")
CLOGGER_PAIR = 2    # a pair of cloggers walks with the leading group of each night from its first night (content/new_kinds_waves.py)


def load(path):
    with open(path) as f:
        return json.load(f)


ENEMIES = load(os.path.join(HERE, "enemies.json"))


def is_boss(kind):
    return bool(ENEMIES.get(kind, {}).get("boss"))


def weight(rows):
    return sum(ENEMIES[r["enemy"]]["hp"] * r.get("count", 0) for r in rows if not is_boss(r["enemy"]))


def night_rows(w):
    return [r for rift in RIFTS for r in w.get(rift, [])]


def allowed(kind, n):
    return is_boss(kind) or FIRST_NIGHT.get(kind, 1) <= n


def prune(rows, n):
    """Rows of kinds that have not come yet go; a row that followed one of them keeps its time and walks alone."""
    keep = [r for r in rows if allowed(r["enemy"], n)]
    kinds = {r["enemy"] for r in keep}
    for r in keep:
        if r.get("follows") and r["follows"] not in kinds:
            del r["follows"]
            r.setdefault("delaySeconds", 0)
    return keep


def add_new_kinds(w, n):
    rows = w.setdefault("rift_b", [])
    kinds = {r["enemy"] for r in night_rows(w)}
    if n >= FIRST_NIGHT["bone_clogger"] and "bone_clogger" not in kinds:
        lead = "shield_husk" if "shield_husk" in kinds else "bone_archer"
        rows.append({"enemy": "bone_clogger", "count": CLOGGER_PAIR, "groups": 1, "secondsApart": 0, "follows": lead})
    day = w.setdefault("day", {}).setdefault("rift_b", [])
    for kind, first in FIRST_NIGHT.items():
        if n == first and first > 1 and not any(r["enemy"] == kind for r in day):
            day.append({"enemy": kind, "count": 1, "groups": 1, "delaySeconds": 90})


def resize_runners(w, target):
    rows = night_rows(w)
    runners = [r for r in rows if r["enemy"] == "runner"]
    have = weight(runners)
    room = target - weight([r for r in rows if r["enemy"] != "runner"])
    if not runners or room <= 0:
        raise SystemExit(f"night {w['night']}: the other kinds already weigh {weight(rows) - have}, over the target {target:.0f}")
    k = room / have
    for r in runners:
        r["count"] = max(1, int(round(r["count"] * k)))


def reshape(d):
    waves = sorted(d["waves"], key=lambda w: w["night"])
    before = {w["night"]: weight(night_rows(w)) for w in waves}
    base = before[KEEP_UNTIL]
    for w in waves:
        n = w["night"]
        for rift in RIFTS:
            if rift in w:
                w[rift] = prune(w[rift], n)
            if rift in w.get("day", {}):
                w["day"][rift] = [r for r in w["day"][rift] if allowed(r["enemy"], n)]
        add_new_kinds(w, n)
        resize_runners(w, before[n] if n <= KEEP_UNTIL else base * STEP ** (n - KEEP_UNTIL))
    return waves


def show(waves, title):
    print(title)
    seen = set()
    for w in waves:
        rows = night_rows(w)
        kinds = {r["enemy"] for r in rows if not is_boss(r["enemy"])}
        new = sorted(kinds - seen)
        seen |= kinds
        print(f"  night {w['night']:2}: {sum(r['count'] for r in rows if not is_boss(r['enemy'])):5} monsters, weight {weight(rows):6}, new: {', '.join(new) or '-'}")


def main():
    d = load(DESIGN)
    show(sorted(d["waves"], key=lambda w: w["night"]), "before")
    d["waves"] = reshape(d)
    show(d["waves"], "after")
    if "--dry" not in sys.argv:
        with open(DESIGN, "w") as f:
            f.write(json.dumps(d, indent=1, ensure_ascii=False) + "\n")
        print(f"written {DESIGN}")


if __name__ == "__main__":
    main()
