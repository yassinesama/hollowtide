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
    # Red archers on night 3, armoured husks on night 4. Breaches start on night 5.
    3: ([row("runner", 22, 0), row("runner", 24, 30), row("runner", 26, 60), row("bone_archer", 4, 40)], {}, None),
    4: ([row("runner", 24, 0), row("runner", 28, 30), row("runner", 32, 60), row("bone_archer", 5, 40),
         row("husk", 2, 0)], {}, None),
    # his "Go up to night 6" (23 Nov), provisional, not benched: counts from design for him, to review. No boss (both rift oxen
    # leave this night), no bats; the drakelings are the first flyer after the flyer-free nights. 24 Nov (design): the husks leave
    # at 5 s on nights 5 and 6, not 80 s, which brought them to the wall after the fight (58.7 s of road, content/road_time.py)
    5: ([row("runner", 30, 0), row("runner", 36, 30), row("runner", 40, 60), row("bone_archer", 7, 40), row("exploder", 4, 45),
         row("bone_drakeling", 3, 50), row("husk", 3, 5)], {}, None),
    # as night 5: one rift ox, its runners at 30 s go with it and those at 60 s come after it ("leaves" "with" and "after"; a bare
    # "follows" means keeping under a dome). No shield husk, bone clogger or bats
    6: ([row("runner", 32, 0), dict(row("runner", 40, 30), leaves="with", follows="rift_ox"),
         dict(row("runner", 46, 60), leaves="after", follows="rift_ox"),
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
    # As night 8 a bit bigger, the new threat two skeleton catapults; the necromancer uses the Abbey night 9 health scale. The catapults alone reach
    # the wall at 168 s with nothing behind them, which the map check refuses, so the old night 9's 3 runners that follow them stay
    # 28 Nov (FTT-400, his answer): the necromancer 15000 to 12000 life (hpScale 0.5 to 0.4). The upgrade calculator still has the towers
    # only plan lose night 9 (its edge is near 10000), so night 9 stays a boss night the hero helps with (OPEN_FOR_HIM in test_upgrade_plans.py).
    9: ([dict(row("runner", 3, 80), follows="skeleton_catapult"),
row("runner", 38, 0), dict(row("runner", 48, 30), follows="shield_husk", leaves="with"),
         dict(row("runner", 52, 60), follows="shield_husk", leaves="after"), dict(row("bone_archer", 13, 40), follows="shield_husk"),
         row("exploder", 11, 45), row("husk", 5, 45), row("shield_husk", 5, 20), row("bone_drakeling", 9, 50),
         row("bat", 7, 30), row("bat", 7, 70), row("carrion_kite", 5, 80), row("skeleton_catapult", 2, 80),
         {"enemy": "necromancer", "count": 1, "hpScale": 0.4}, {"enemy": "ember_drake", "count": 1, "hpScale": 1.0}], {}, None),
    # 26 Nov (design, FTT-110 follow up). First night10-soften (ebe6d39a) cut the four runner groups of nights 10 to 12 to x0.38, x0.5
    # and x0.63 so every night stayed within 1.6 times the one before; design reversed it the same night (the cut was too deep against his
    # 25 Nov scale-up and his words that monsters die too fast): the runner groups are as he tuned them again. What stays: the two cloggers
    # first come on night 11, not night 10, so night 10 has one new kind (the ram carriers). Night 10 is still 2.38 times night 9, the
    # one check failure left, explained on FTT-110. The softened version is one revert of this commit away (counts and life per night on
    # the card night10-question). Night 9 is as it was.
    # night 10: the two cloggers leave (they first come on night 11), the runner groups are as he tuned them
    10: ([{"enemy": "runner", "count": 54, "groups": 1, "secondsApart": 0, "delaySeconds": 0},
          {"enemy": "runner", "count": 80, "groups": 1, "secondsApart": 0, "delaySeconds": 25, "leaves": "with", "follows": "shield_husk"},
          {"enemy": "runner", "count": 102, "groups": 1, "secondsApart": 0, "delaySeconds": 50, "leaves": "with", "follows": "skull_colossus"},
          {"enemy": "runner", "count": 127, "groups": 1, "secondsApart": 0, "delaySeconds": 75, "leaves": "after", "follows": "skull_colossus"},
          {"enemy": "bat", "count": 24, "groups": 2, "delaySeconds": 30, "secondsApart": 6},
          {"enemy": "shield_husk", "count": 8, "groups": 1, "delaySeconds": 55, "secondsApart": 0},
          {"enemy": "carrion_kite", "count": 12, "groups": 2, "delaySeconds": 80, "secondsApart": 6},
          {"enemy": "skeleton_catapult", "count": 4, "groups": 1, "delaySeconds": 80, "secondsApart": 0},
          {"enemy": "bone_archer", "count": 30, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "ram_carrier", "count": 8, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "runner", "count": 4, "groups": 1, "delaySeconds": 80, "follows": "skeleton_catapult", "secondsApart": 0},
          {"enemy": "exploder", "count": 12, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "skull_colossus", "count": 1, "hpScale": 1.0},
          {"enemy": "bone_drakeling", "count": 6, "groups": 2, "secondsApart": 6, "delaySeconds": 30},
          {"enemy": "shield_husk", "count": 4, "groups": 1, "secondsApart": 0, "delaySeconds": 40},
          {"follows": "shield_husk", "leaves": "with", "breakOffTiles": 12, "groups": 1, "secondsApart": 0, "enemy": "bone_drakeling", "count": 10},
          {"follows": "shield_husk", "leaves": "with", "breakOffTiles": 12, "groups": 1, "secondsApart": 0, "enemy": "ember_drake", "count": 2}], {}, None),
    # night 11: the cloggers are first seen here, the runner groups are as he tuned them
    11: ([{"enemy": "runner", "count": 86, "groups": 1, "secondsApart": 0, "delaySeconds": 0},
          {"enemy": "runner", "count": 126, "groups": 1, "secondsApart": 0, "delaySeconds": 25, "leaves": "with", "follows": "shield_husk"},
          {"enemy": "runner", "count": 160, "groups": 1, "secondsApart": 0, "delaySeconds": 50, "leaves": "with", "follows": "ember_drake"},
          {"enemy": "runner", "count": 200, "groups": 1, "secondsApart": 0, "delaySeconds": 75, "leaves": "after", "follows": "ember_drake"},
          {"enemy": "bat", "count": 24, "groups": 2, "delaySeconds": 30, "secondsApart": 6},
          {"enemy": "shield_husk", "count": 8, "groups": 1, "delaySeconds": 55, "secondsApart": 0},
          {"enemy": "carrion_kite", "count": 12, "groups": 2, "delaySeconds": 80, "secondsApart": 6},
          {"enemy": "skeleton_catapult", "count": 4, "groups": 1, "delaySeconds": 80, "secondsApart": 0},
          {"enemy": "bone_archer", "count": 30, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "ram_carrier", "count": 8, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "runner", "count": 7, "groups": 1, "delaySeconds": 80, "follows": "skeleton_catapult", "secondsApart": 0},
          {"enemy": "exploder", "count": 12, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "bone_hound", "count": 4, "hpScale": 0.4},
          {"enemy": "rift_mother", "count": 1, "hpScale": 1.5},
          {"enemy": "bone_drakeling", "count": 6, "groups": 2, "secondsApart": 6, "delaySeconds": 30},
          {"enemy": "bone_clogger", "count": 2, "groups": 1, "secondsApart": 0, "follows": "shield_husk"},
          {"enemy": "shield_husk", "count": 4, "groups": 1, "secondsApart": 0, "delaySeconds": 40},
          {"follows": "shield_husk", "leaves": "with", "breakOffTiles": 12, "groups": 1, "secondsApart": 0, "enemy": "bone_drakeling", "count": 12},
          {"follows": "shield_husk", "leaves": "with", "breakOffTiles": 12, "groups": 1, "secondsApart": 0, "enemy": "ember_drake", "count": 2}], {}, None),
    # night 12: the runner groups are as he tuned them
    12: ([{"enemy": "runner", "count": 125, "groups": 1, "secondsApart": 0, "delaySeconds": 0},
          {"enemy": "runner", "count": 184, "groups": 1, "secondsApart": 0, "delaySeconds": 25, "leaves": "with", "follows": "shield_husk"},
          {"enemy": "runner", "count": 233, "groups": 1, "secondsApart": 0, "delaySeconds": 50, "leaves": "with", "follows": "rift_ox"},
          {"enemy": "runner", "count": 291, "groups": 1, "secondsApart": 0, "delaySeconds": 75, "leaves": "after", "follows": "rift_ox"},
          {"enemy": "bat", "count": 24, "groups": 2, "delaySeconds": 30, "secondsApart": 6},
          {"enemy": "shield_husk", "count": 8, "groups": 1, "delaySeconds": 55, "secondsApart": 0},
          {"enemy": "carrion_kite", "count": 12, "groups": 2, "delaySeconds": 80, "secondsApart": 6},
          {"enemy": "skeleton_catapult", "count": 4, "groups": 1, "delaySeconds": 80, "secondsApart": 0},
          {"enemy": "bone_archer", "count": 30, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "ram_carrier", "count": 8, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "runner", "count": 11, "groups": 1, "delaySeconds": 80, "follows": "skeleton_catapult", "secondsApart": 0},
          {"enemy": "exploder", "count": 12, "groups": 1, "delaySeconds": 55, "follows": "shield_husk", "secondsApart": 0},
          {"enemy": "skull_colossus", "count": 1, "hpScale": 1.0},
          {"enemy": "rift_ox", "count": 1, "hpScale": 2.0},
          {"enemy": "bone_drakeling", "count": 6, "groups": 2, "secondsApart": 6, "delaySeconds": 30},
          {"enemy": "bone_clogger", "count": 2, "groups": 1, "secondsApart": 0, "follows": "shield_husk"},
          {"enemy": "shield_husk", "count": 5, "groups": 1, "secondsApart": 0, "delaySeconds": 40},
          {"follows": "shield_husk", "leaves": "with", "breakOffTiles": 12, "groups": 1, "secondsApart": 0, "enemy": "bone_drakeling", "count": 14},
          {"follows": "shield_husk", "leaves": "with", "breakOffTiles": 12, "groups": 1, "secondsApart": 0, "enemy": "ember_drake", "count": 2}], {}, None),
}


# 25 Nov target balance (his "make the necessary choices so that we actually get those numbers"): the night rows of nights 4 to 9 above
# are the shape of the night, these multipliers are its size. Counts of the night's own rows are multiplied and rounded; bosses, the
# day rows, the catapults (night 9's new threat stays 2) and the 3 runners that follow them are left alone (bosses are the rows with an
# hpScale; FTT-361 keeps them so: his accepted boss lives, 27 Nov). Chosen with content/economy_time.py on his 18:23 base (21 arrow, 12 volley, 7 ballista, 6 camps, 4 on the belt) with armour 3
# on the armoured kinds: kill 0.52 0.69 0.85 0.92 1.32 2.94 on nights 4 to 9 become 0.61 0.91 1.07 1.27 1.32 2.94 (tmp/target-balance/clock.sh).
# Nights 1 to 3 untouched, nights 8 and 9 stay as they are: night 8 is already 1.32 and night 9 2.94, inside the shape asked for.
# 27 Nov (FTT-361 waves-fit-upgrades, his "size the wave in proportion to what can be done with upgrades"): the multipliers are now the
# size factors of content/upgrade_plans.py times the ones before (3: x1.42, 4: x1.40, 5: x2.35, 6: x1.15, 7: x1.48, 8: x1.06;
# found in a few passes, since the catapults and the shield giants are not scaled the same way). Nights 5, 6, 8 and 10 to 12 are held, with a
# tenth to spare, by every plan that spends the same on upgrades (towers only, workshops only, mixed), and the base with neither upgrade
# falls short. Nights 3, 4 and 7 climb as fast as the content check's step rule lets them (1.6 times the night before) and are still held
# without upgrades. Night 9 is decided by its bosses (the towers-only plan loses it with any size of rows): open for him. Bosses keep their accepted life (his 27 Nov: the 22k ox of a scaled boss was not what he accepted).
SCALE = {3: 1.42, 4: 1.68, 5: 5.54, 6: 2.16, 7: 2.48, 8: 1.48}


def scale_rows(night, rows):
    f = SCALE.get(night)
    for r in rows if f else []:
        if "hpScale" not in r and r["enemy"] != "skeleton_catapult" and r.get("follows") != "skeleton_catapult":
            r["count"] = max(1, round(r["count"] * f))


# 26 Nov (FTT-294, his "add fewer of them but way more tanky"): the shield giant has three times its life, so a night sends a third as
# many as its rows say, at least one. FTT-294 cut them in the design file only, so this file wrote them back whole on its next run
# (found 27 Nov, FTT-361); the cut lives here now, after the night's size factor.
GIANT_SHARE = {"shield_husk": 1 / 3}


def thin_giants(rows):
    for r in rows:
        if r["enemy"] in GIANT_SHARE:
            r["count"] = max(1, round(r["count"] * GIANT_SHARE[r["enemy"]]))
    return rows


# 26 Nov (FTT-074, his "heavy runners", armour 4, life 80): from night 8 a share of each night's runner groups are heavy runners in
# armour instead, the group's total count unchanged (stone arrows and stone volleys start to matter; wood gets weaker). Start shares,
# to tune by play. The 3 runners that follow the catapults stay plain.
HEAVY_SHARE = {8: 0.2, 9: 0.3, 10: 0.4, 11: 0.4, 12: 0.4}

# 26 Nov (FTT-274, his yes: "Scamp 40/0 nights 2-6, Raider 70/2 nights 5-9"): the runner ladder has four steps, scamp (baby runner),
# runner, raider (half armoured, no helmet) and heavy runner. A share of each runner group is swapped for the scamp on nights 2 to 6
# and for the raider on nights 5 to 9, the group's total count unchanged. Each share is taken from the group's original count.
LADDER_SHARE = {"scamp": {2: 0.3, 3: 0.3, 4: 0.3, 5: 0.3, 6: 0.3},
                "raider": {5: 0.3, 6: 0.3, 7: 0.3, 8: 0.3, 9: 0.3},
                "heavy_runner": HEAVY_SHARE}


def split_heavy(night, rows):
    out = []
    for r in rows:
        if r["enemy"] == "runner" and r.get("follows") != "skeleton_catapult":
            parts = [(kind, round(r["count"] * shares[night])) for kind, shares in LADDER_SHARE.items() if night in shares]
            parts = [(kind, n) for kind, n in parts if n]
            if parts:
                left = r["count"] - sum(n for _, n in parts)
                if left > 0:
                    out.append(dict(r, count=left))
                out += [dict(r, enemy=kind, count=n) for kind, n in parts]
                continue
        out.append(r)
    return out


# 26 Nov (FTT-213, his pick on FTT-158: hoard rat, war drummer, wraith). The rat comes on night 6 (the only night before 12 with no new
# kind: a small, fast raider of the stocks, counts grow a little each night). The wraith comes on night 12, the
# last night and the only other one with no new kind of its own. 26 Nov (his order, drummer-earlier): the drummer comes from night 8, with the
# shield husks' first big nights (the drummer walks in the shield husks' pack: a bare "follows" keeps
# it under their dome; content/audit.py DECIDED_STEPS carries that night's two new kinds). Added after the night's own counts are
# scaled, so these are the final counts. Start numbers, to tune by play and with the calculator.
NEW_KINDS = {
    6: [{"enemy": "hoard_rat", "count": 6, "groups": 2, "secondsApart": 8, "delaySeconds": 35}],
    7: [{"enemy": "hoard_rat", "count": 8, "groups": 2, "secondsApart": 8, "delaySeconds": 35}],
    8: [{"enemy": "hoard_rat", "count": 10, "groups": 2, "secondsApart": 8, "delaySeconds": 35},
         {"enemy": "war_drummer", "count": 2, "groups": 1, "secondsApart": 0, "delaySeconds": 55, "follows": "shield_husk"}],
    9: [{"enemy": "hoard_rat", "count": 12, "groups": 2, "secondsApart": 8, "delaySeconds": 35},
         {"enemy": "war_drummer", "count": 2, "groups": 1, "secondsApart": 0, "delaySeconds": 55, "follows": "shield_husk"}],
    10: [{"enemy": "hoard_rat", "count": 14, "groups": 2, "secondsApart": 8, "delaySeconds": 35},
         {"enemy": "war_drummer", "count": 3, "groups": 1, "secondsApart": 0, "delaySeconds": 55, "follows": "shield_husk"}],
    11: [{"enemy": "hoard_rat", "count": 16, "groups": 2, "secondsApart": 8, "delaySeconds": 35},
         {"enemy": "war_drummer", "count": 3, "groups": 1, "secondsApart": 0, "delaySeconds": 55, "follows": "shield_husk"}],
    12: [{"enemy": "hoard_rat", "count": 18, "groups": 2, "secondsApart": 8, "delaySeconds": 35},
         {"enemy": "war_drummer", "count": 3, "groups": 1, "secondsApart": 0, "delaySeconds": 55, "follows": "shield_husk"},
         {"enemy": "wraith", "count": 12, "groups": 2, "secondsApart": 6, "delaySeconds": 45}],
}


def add_new_kinds(night, rows):
    return rows + [dict(r) for r in NEW_KINDS.get(night, [])]


# his "Go up to night 6" (23 Nov, design for him): the days before nights 4 to 6 send only monsters met by then; rows of other
# kinds leave, the counts of what stays unchanged
DAY_KINDS = {3: {"runner", "bone_archer"}, 4: {"runner", "bone_archer", "husk"}, 5: {"runner", "bone_archer", "exploder", "husk"},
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
        scale_rows(night, rows)
        rows = thin_giants(add_new_kinds(night, split_heavy(night, rows)))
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
