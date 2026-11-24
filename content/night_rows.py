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
    # No bat, no shield husk, no bone dragon (domes are night 7's card, the sky night 8's, where the dragon can come back).
    # 24 Nov (design: the husks reach the wall with the 30 s runners): rift_b's road is 88 m (content/road_time.py), a husk walks it in
    # 58.7 s and a runner in 19.6 s, so the runners arrive at 49.6 s and matching them would need -9.1 s; the husks go at 0 s, 9 s after
    4: ([row("runner", 28, 0), row("runner", 32, 30), row("runner", 32, 60), row("bone_archer", 6, 40), row("exploder", 6, 45),
         row("husk", 2, 0)], {}, None),
    # his "Go up to night 6" (23 Nov), provisional, not benched: counts from design for him, to review. No boss (both rift oxen
    # leave this night), no bats; the drakelings are the first flyer after the flyer-free nights. 24 Nov (design): the husks leave
    # at 5 s on nights 5 and 6, not 80 s, which brought them to the wall after the fight (58.7 s of road, content/road_time.py)
    5: ([row("runner", 30, 0), row("runner", 36, 30), row("runner", 36, 60), row("bone_archer", 7, 40), row("exploder", 7, 45),
         row("bone_drakeling", 3, 50), row("husk", 3, 5)], {}, None),
    # as night 5: one rift ox, its runners at 30 s go with it and those at 60 s come after it ("leaves" "with" and "after"; a bare
    # "follows" means keeping under a dome). No shield husk, bone clogger or bats
    6: ([row("runner", 32, 0), dict(row("runner", 40, 30), leaves="with", follows="rift_ox"),
         dict(row("runner", 40, 60), leaves="after", follows="rift_ox"),
         row("bone_archer", 8, 40), row("exploder", 8, 45), row("bone_drakeling", 4, 50), row("husk", 4, 5),
         {"enemy": "rift_ox", "count": 1, "hpScale": 1.0}], {}, None),
    # 24 Nov, his "the loop goes to night 8", the waves design's (docs/DESIGN.md), provisional: the domes' night. Runners go with and
    # after the shield husks, the red archers keep under the dome (a bare "follows"), the ember drake the boss. No dragon, clogger, bats
    7: ([row("runner", 34, 0), dict(row("runner", 42, 30), follows="shield_husk", leaves="with"),
         dict(row("runner", 44, 60), follows="shield_husk", leaves="after"), dict(row("bone_archer", 10, 40), follows="shield_husk"),
         row("exploder", 8, 45), row("husk", 4, 45), row("shield_husk", 3, 20), row("bone_drakeling", 6, 50),
         {"enemy": "ember_drake", "count": 1, "hpScale": 1.0}], {}, None),
    # as night 7 plus the sky: bats, carrion kites, and two bosses, the rift mother and the ember drake
    8: ([row("runner", 36, 0), dict(row("runner", 44, 30), follows="shield_husk", leaves="with"),
         dict(row("runner", 48, 60), follows="shield_husk", leaves="after"), dict(row("bone_archer", 12, 40), follows="shield_husk"),
         row("exploder", 10, 45), row("husk", 4, 45), row("shield_husk", 4, 20), row("bone_drakeling", 8, 50),
         row("bat", 6, 30), row("bat", 6, 70), row("carrion_kite", 4, 80),
         {"enemy": "rift_mother", "count": 1, "hpScale": 1.0}, {"enemy": "ember_drake", "count": 1, "hpScale": 1.0}], {}, None),
    # 24 Nov (design, his rule of 21 Nov "each night a bit bigger, no jump"): the old night 9 sent 312 runners against night 8's 128.
    # As night 8 a bit bigger, the new threat two skeleton catapults; the necromancer stays at hpScale 0.2. The catapults alone reach
    # the wall at 168 s with nothing behind them, which the map check refuses, so the old night 9's 3 runners that follow them stay
    9: ([dict(row("runner", 3, 80), follows="skeleton_catapult"),
row("runner", 38, 0), dict(row("runner", 48, 30), follows="shield_husk", leaves="with"),
         dict(row("runner", 52, 60), follows="shield_husk", leaves="after"), dict(row("bone_archer", 13, 40), follows="shield_husk"),
         row("exploder", 11, 45), row("husk", 5, 45), row("shield_husk", 5, 20), row("bone_drakeling", 9, 50),
         row("bat", 7, 30), row("bat", 7, 70), row("carrion_kite", 5, 80), row("skeleton_catapult", 2, 80),
         {"enemy": "necromancer", "count": 1, "hpScale": 0.2}, {"enemy": "ember_drake", "count": 1, "hpScale": 1.0}], {}, None),
}


# his "Go up to night 6" (23 Nov, design for him): the days before nights 4 to 6 send only monsters met by then; rows of other
# kinds leave, the counts of what stays unchanged
DAY_KINDS = {4: {"runner", "bone_archer", "exploder", "husk"}, 5: {"runner", "bone_archer", "exploder", "husk"},
             6: {"runner", "bone_archer", "exploder", "husk", "bone_drakeling"},
             # 24 Nov: day 7 as day 6; day 8 adds the shield husk (met on night 7), and bats and kites (his order: only on day 8)
             7: {"runner", "bone_archer", "exploder", "husk", "bone_drakeling"},
             8: {"runner", "bone_archer", "exploder", "husk", "bone_drakeling", "shield_husk", "bat", "carrion_kite"},
             9: {"runner", "bone_archer", "exploder", "husk", "bone_drakeling", "shield_husk", "bat", "carrion_kite"}}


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
        if w["night"] in DAY_KINDS:
            for side, rows in w.get("day", {}).items():
                w["day"][side] = [r for r in rows if r["enemy"] in DAY_KINDS[w["night"]]]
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
