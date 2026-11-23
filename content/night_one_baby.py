"""The abbey's night 1 as baby monsters (his yes 23 Nov, docs/DESIGN.md: "for now, but we might tweak the wave"). Night 1 sends only
from rift_b (the south rift): 12 baby runners at 0 s, 10 blue archers at 25 s, then 16 baby runners and 8 blue archers together at
50 s; no runner, no bat, no boss. Its day roamers send baby runners in place of runners (same count and timing); the day bats stay.
Nights 2 and on are untouched. Writes content/maps/abbey-waves-design.json; build the map after with content/safe_map.py abbey.
Usage: python3 -I content/night_one_baby.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
DESIGN = os.path.join(HERE, "maps", "abbey-waves-design.json")


def row(enemy, count, delay):
    return {"enemy": enemy, "count": count, "groups": 1, "secondsApart": 0, "delaySeconds": delay}


NIGHT = [row("runner_baby", 12, 0), row("bone_archer_blue", 10, 25), row("runner_baby", 16, 50), row("bone_archer_blue", 8, 50)]


def main():
    with open(DESIGN) as f:
        d = json.load(f)
    n1 = next(w for w in d["waves"] if w["night"] == 1)
    n1["rift_a"], n1["rift_b"] = [], NIGHT
    for side in ("rift_a", "rift_b"):
        for r in n1.get("day", {}).get(side, []):
            if r["enemy"] == "runner":
                r["enemy"] = "runner_baby"
    with open(DESIGN, "w") as f:
        json.dump(d, f, indent=1)
        f.write("\n")
    print("night 1:", json.dumps(n1))


if __name__ == "__main__":
    main()
