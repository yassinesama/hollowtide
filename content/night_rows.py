"""The abbey's hand-set nights (23 Nov): each night listed here has its night rows written whole into
content/maps/abbey-waves-design.json; nights not listed are left alone. Build the map after with content/safe_map.py abbey.
Usage: python3 -I content/night_rows.py

Night 1 (his yes 23 Nov, "for now, but we might tweak the wave"; design's bench once the blue archer hit only walls: 10 and 8
archers broke a wall piece and put the fire out with 2 towers, with 6 and 4 two towers win, fire untouched, no wall piece lost):
baby runners and blue archers from rift_b; its day roamers are baby runners, the day bats stay.
Night 2 (design for him, to review, 23 Nov: the old night 2 could not be held, 8 fed volley towers lost the fire on the bench):
70 full runners in three rushes from rift_b, no hound, no archers; its day roamers unchanged."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
DESIGN = os.path.join(HERE, "maps", "abbey-waves-design.json")


def row(enemy, count, delay):
    return {"enemy": enemy, "count": count, "groups": 1, "secondsApart": 0, "delaySeconds": delay}


# night: (rift_b rows, {day roamer kind: kind it becomes}, the day's rift_b roamers whole or None to keep them)
NIGHTS = {
    # 23 Nov late: with the blue archer's fire arrows gone 1 fed arrow tower held it clean; the babies go 12 to 18 and 14 to 22
    1: ([row("runner_baby", 18, 0), row("bone_archer_blue", 6, 25), row("runner_baby", 22, 50), row("bone_archer_blue", 4, 50)],
        {"runner": "runner_baby"}, None),
    # the day before night 2 (design for him, to review: no flyers on nights 1 to 3, red archers come with night 3): 6 baby runners
    2: ([row("runner", 20, 0), row("runner", 25, 30), row("runner", 25, 60)], {}, [{"enemy": "runner_baby", "count": 6, "groups": 3}]),
    # provisional, not benched yet: counts scaled from night 2, the bench waits for the tower spots fix (the concept learner, design's
    # decision for him, 23 Nov). Exploders sent at 45 s, not the 70 s sent: at 70 s they reached the wall at 95 s with nothing behind
    # them, which the map check refuses (a breach nobody uses); at 45 s the last runner rush at 60 s follows them in
    3: ([row("runner", 24, 0), row("runner", 28, 30), row("runner", 28, 60), row("bone_archer", 4, 40), row("exploder", 4, 45)], {}, None),
    # provisional, not benched yet, as night 3; his card "a big one needs a big bolt": the 2 armoured husks, the ballista their answer.
    # No bat, no shield husk, no bone dragon (domes are night 7's card, the sky night 8's, where the dragon can come back)
    4: ([row("runner", 28, 0), row("runner", 32, 30), row("runner", 32, 60), row("bone_archer", 6, 40), row("exploder", 6, 45),
         row("husk", 2, 80)], {}, None),
}


# design for him, to review (23 Nov): no flyer on nights 1 to 3, by day or by night; a flying kind is one whose row says "flies"
NO_FLYING_DAYS_BEFORE_NIGHT = 4


def flying_kinds():
    with open(os.path.join(HERE, "enemies.json")) as f:
        return {k for k, r in json.load(f).items() if isinstance(r, dict) and r.get("flies")}


def main():
    with open(DESIGN) as f:
        d = json.load(f)
    flyers = flying_kinds()
    for w in d["waves"]:
        if w["night"] < NO_FLYING_DAYS_BEFORE_NIGHT:   # 23 Nov: the night's own rows too ("by day or by night")
            for side in ("rift_a", "rift_b"):
                w[side] = [r for r in w.get(side, []) if r["enemy"] not in flyers]
            for side, rows in w.get("day", {}).items():
                w["day"][side] = [r for r in rows if r["enemy"] not in flyers]
    for night, (rows, day_swap, day_rows) in NIGHTS.items():
        w = next(w for w in d["waves"] if w["night"] == night)
        w["rift_a"], w["rift_b"] = [], rows
        if day_rows is not None:
            w["day"] = {"rift_a": [], "rift_b": day_rows}
        for side in ("rift_a", "rift_b"):
            for r in w.get("day", {}).get(side, []):
                r["enemy"] = day_swap.get(r["enemy"], r["enemy"])
        print(f"night {night}:", json.dumps(w))
    with open(DESIGN, "w") as f:
        json.dump(d, f, indent=1)
        f.write("\n")


if __name__ == "__main__":
    main()
