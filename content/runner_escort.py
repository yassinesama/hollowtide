"""22 Nov, card runner-escort (his call in docs/DESIGN.md): runners stop being only a rush of their own. From night 4 each night's
runner waves take three shapes, using core's rules 96 ("follows" a kind, "leaves" "with" or "after" it):

- the first wave (0 s) stays a rush of its own, as before;
- the next waves walk WITH the big ones at their pace and charge 10 tiles from the base: the second with the tanks (shield husks),
  the third with the biggest walker of the night (an ox, a colossus or an ember drake, else the tanks);
- the last wave comes AFTER the biggest one: it waits at the portal until that one reaches the walls or dies, then rushes the
  hole it made.

Nights 1 to 3 (the opening) and RUSH_NIGHTS keep every wave a plain rush, the occasional pure runner night he asked to keep.
Only the four main runner rows (0, 25, 50 and 75 s) are touched; counts and times stay, so each night keeps its weight.
Run: python3 -I content/runner_escort.py [--dry], then python3 -I content/safe_map.py abbey. A second run changes nothing."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
DESIGN = os.path.join(HERE, "maps", "abbey-waves-design.json")
FIRST = 4
RUSH_NIGHTS = {6, 9}
MAIN = (0, 25, 50, 75)                       # the seconds of a night's main runner waves
TANK = "shield_husk"
BIG = ("rift_ox", "skull_colossus", "ember_drake", TANK, "husk")   # the biggest walker of a night, first found wins


def main_rows(rows):
    return sorted((r for r in rows if r["enemy"] == "runner" and r.get("delaySeconds") in MAIN
                   and r.get("follows") in (None,) + BIG and r.get("leaves") != "start"), key=lambda r: r["delaySeconds"])


def reshape(w):
    rows = w.get("rift_b", [])
    runners = main_rows(rows)
    for r in runners:                        # back to a plain rush, so a second run starts from the same place
        for k in ("follows", "leaves", "breakOffTiles"):
            r.pop(k, None)
    n = w["night"]
    if n < FIRST or n in RUSH_NIGHTS or len(runners) < 3:
        return "rush"
    kinds = {r["enemy"] for r in rows}
    big = next((k for k in BIG if k in kinds), None)
    tank = TANK if TANK in kinds else big
    if big is None:
        return "rush (no big one)"
    shapes = [None, ("with", tank), ("with", big), ("after", big)] if len(runners) >= 4 else [None, ("with", tank), ("after", big)]
    for r, shape in zip(runners, shapes):
        if shape:
            r["leaves"], r["follows"] = shape
    return ", ".join(f"{r['count']} " + (f"{r['leaves']} {r['follows']}" if r.get("leaves") else "rush") for r in runners)


def main():
    with open(DESIGN) as f:
        d = json.load(f)
    for w in sorted(d["waves"], key=lambda w: w["night"]):
        print(f"night {w['night']:2}: {reshape(w)}")
    if "--dry" not in sys.argv:
        with open(DESIGN, "w") as f:
            f.write(json.dumps(d, indent=1, ensure_ascii=False) + "\n")
        print(f"written {DESIGN}")


if __name__ == "__main__":
    main()
