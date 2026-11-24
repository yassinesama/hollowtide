"""22 Nov, card stone-must (Yassine: "from nights 7 or 8, I want the move to stone to be mandatory ... by having multiple small
dragons protected by tanks so that they destroy wooden related stuff"). Adds to the abbey's wave design, from night 7, a fire
group on rift_b: shield husks as tanks, with bone drakelings and an ember drake walking at the husks' pace (sim rules 96, a row
that "follows" a kind and "leaves" "with" it) and breaking off 12 tiles from the base. Their fire burns anything of wood in
seconds (rules 64); stone and iron barely warm.

The arrow half of the card lives in buildings.json, read there (this script never writes ammo; 24 Nov, his "stone three times
wood" replaced the 22 Nov values).

Drakelings now first come on night 7, so the ram moves to night 10 (one new kind a night, slow_nights.py FIRST_NIGHT). Run:
python3 -I content/stone_must.py [--dry], then python3 -I content/slow_nights.py (prunes, scouts, resizes the runner rows so each
night keeps its weight), then python3 -I content/safe_map.py abbey. Run twice, it changes nothing the second time."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
DESIGN = os.path.join(HERE, "maps", "abbey-waves-design.json")
FIRST = 7
# night: (shield husks, bone drakelings, ember drakes)
FIRE_GROUP = {7: (2, 4, 1), 8: (3, 6, 1), 9: (3, 8, 1), 10: (4, 10, 2), 11: (4, 12, 2), 12: (5, 14, 2)}
LEAVES_AT = 40          # seconds into the night the tanks set off
BREAK_OFF = 12          # tiles from the base where the dragons leave the tanks and rush
def ours(r):
    """The rows this script owns, known by their shape, so a second run replaces them: the tanks leave at LEAVES_AT with nothing
    to follow (the abbey's other husk rows leave at 55 s), the dragons walk with the husks."""
    if r["enemy"] == "shield_husk":
        return r.get("delaySeconds") == LEAVES_AT and not r.get("follows")
    return r.get("follows") == "shield_husk" and r.get("leaves") == "with" and r["enemy"] in ("bone_drakeling", "ember_drake")


def rows_for(n):
    tanks, drakelings, drakes = FIRE_GROUP[n]
    escort = {"follows": "shield_husk", "leaves": "with", "breakOffTiles": BREAK_OFF, "groups": 1, "secondsApart": 0}
    return [
        {"enemy": "shield_husk", "count": tanks, "groups": 1, "secondsApart": 0, "delaySeconds": LEAVES_AT},
        dict(escort, enemy="bone_drakeling", count=drakelings),
        dict(escort, enemy="ember_drake", count=drakes),
    ]


def main():
    with open(DESIGN) as f:
        d = json.load(f)
    for w in d["waves"]:
        n = w["night"]
        rows = [r for r in w.get("rift_b", []) if not ours(r)]
        if n >= FIRST and n in FIRE_GROUP:
            rows += rows_for(n)
            print(f"night {n}: {FIRE_GROUP[n][0]} husks lead {FIRE_GROUP[n][1]} drakelings and {FIRE_GROUP[n][2]} ember drake(s)")
        w["rift_b"] = rows
    if "--dry" not in sys.argv:
        with open(DESIGN, "w") as f:
            f.write(json.dumps(d, indent=1, ensure_ascii=False) + "\n")
        print(f"written {DESIGN}")


if __name__ == "__main__":
    main()
