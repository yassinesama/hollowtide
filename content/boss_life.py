#!/usr/bin/env python3
"""How long a boss or the shield giant lives under the reference stone base (FTT-139, card boss-life), worked out from the rows.

The reference base is the well built stone base of docs/briefs/RESULT-upgrades.md: 10 arrow towers, 6 volley towers and 4 ballista
masts, all at their Stone step, all fed stone arrows. Half of the towers reach the monster at once (HALF_REACH). A tower's damage per
second on a monster is: its feed's damage, times the step's damageScale, times what the monster's class takes (the tower's vs table with
the feed's on top, as check.multiplier reads it), times its shots a second times the step's rateScale. Not counted: armour (none of
these monsters has any), the shield's front and back arc, a hero's help, the dragon's breath on the towers.

Which is a boss and which a mini boss is read from the abbey's night rows, never typed here (roles()): a monster that comes as the
night's boss alone, every night it appears (bosses rows of one entry of its kind, or the after the last night pool), is a BOSS and
lives WANTED_SECONDS. One that comes several at once (two or more boss rows of its kind in a night, or an ordinary wave row with a
count above 1, the shield giant) is a MINI boss: it keeps its life, and may live no longer than a boss.

Run: python3 -I content/boss_life.py      prints one line per monster and the two rules
Check: check.py calls problems(folder) and fails the content check on any line it returns.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = {"arrow_tower": 10, "volley_tower": 6, "ballista_mast": 4}
AMMO = "stone_arrow"
STEP = "Stone"
HALF_REACH = 0.5
WANTED_SECONDS = 20.0
SLACK_SECONDS = 2.0
MONSTERS = ["rift_ox", "ember_drake", "rift_mother", "bone_dragon", "bone_hound", "skull_colossus", "shield_husk"]
MAP = "maps/abbey.json"


def roles(folder):
    """{monster: "boss" or "mini"} from the abbey's night rows: mini when it comes several at once on some night, boss when always alone."""
    waves = _load(folder, MAP)["waves"]
    most = {}
    for night in waves["nights"]:
        per = {}
        for b in night.get("bosses", []):
            per[b["enemy"]] = per.get(b["enemy"], 0) + 1
        for rows in night.get("byRift", {}).values():
            for r in rows:
                if r["enemy"] in MONSTERS:
                    per[r["enemy"]] = per.get(r["enemy"], 0) + int(r.get("count", 1))
        for name, n in per.items():
            most[name] = max(most.get(name, 0), n)
    for b in waves.get("afterLastNight", {}).get("bossPool", []):
        most.setdefault(b["enemy"], 1)
    return {name: ("boss" if most.get(name, 0) == 1 else "mini") for name in MONSTERS if name in most}


def _load(folder, name):
    with open(os.path.join(folder, name)) as f:
        return json.load(f)


def base_dps(folder, enemy):
    """Damage a second the whole reference base does to this monster when HALF_REACH of it reaches."""
    buildings = _load(folder, "buildings.json")
    total = 0.0
    for tower_name, count in BASE.items():
        tower = buildings[tower_name]
        feed = tower["feeds"][AMMO]
        step = next(t for t in tower["tiers"] if t["name"] == STEP)
        vs = dict(tower.get("vs") or {}, **(feed.get("vs") or {}))
        takes = float(vs.get(enemy.get("class"), 1.0))
        shots = float(feed["shotsPerSecond"]) * float(step.get("rateScale", 1.0))
        total += count * float(feed["damage"]) * float(step.get("damageScale", 1.0)) * takes * shots
    return total * HALF_REACH


def seconds_to_kill(folder, name):
    enemies = _load(folder, "enemies.json")
    limits = _load(folder, "limits.json")
    enemy = enemies[name]
    life = float(enemy["hp"]) * float(limits.get("enemyHpScale", 1))
    return life / base_dps(folder, enemy)


def problems(folder):
    """Two lines, one per rule: every boss and the shield giant lives about WANTED_SECONDS, and the hound has no more life than the ox."""
    out = []
    enemies = _load(folder, "enemies.json")
    kinds = roles(folder)
    for name in MONSTERS:
        if name not in enemies or name not in kinds:
            out.append(f"boss life: {name} is not in enemies.json or in the abbey's night rows")
            continue
        s = seconds_to_kill(folder, name)
        if kinds[name] == "boss" and abs(s - WANTED_SECONDS) > SLACK_SECONDS:
            out.append(f"boss life: boss {name} lives {s:.1f} s under the reference stone base, wanted {WANTED_SECONDS:g} s give or take {SLACK_SECONDS:g}")
        if kinds[name] == "mini" and s > WANTED_SECONDS + SLACK_SECONDS:
            out.append(f"boss life: mini boss {name} lives {s:.1f} s, longer than a boss ({WANTED_SECONDS:g} s)")
    if enemies["bone_hound"]["hp"] > enemies["rift_ox"]["hp"]:
        out.append(f"boss life: bone_hound has {enemies['bone_hound']['hp']} life, more than rift_ox with {enemies['rift_ox']['hp']}")
    return out


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else HERE
    enemies = _load(folder, "enemies.json")
    kinds = roles(folder)
    for name in MONSTERS:
        e = enemies[name]
        dps = base_dps(folder, e)
        print(f"{kinds.get(name, '?'):4s} {name:15s} hp {e['hp']:6.0f}  class {e['class']:8s}  base {dps:6.1f} a second  lives {e['hp'] / dps:5.1f} s")
    bad = problems(folder)
    for line in bad:
        print(line)
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
