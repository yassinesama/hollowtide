#!/usr/bin/env python3
"""How long a boss or the shield giant lives under the reference stone base (FTT-139, card boss-life), worked out from the rows.

The reference base is the well built stone base of docs/briefs/RESULT-upgrades.md: 10 arrow towers, 6 volley towers and 4 ballista
masts, all at their Stone step, all fed stone arrows. Half of the towers reach the monster at once (HALF_REACH). A tower's damage per
second on a monster is: its feed's damage, times the step's damageScale, times what the monster's class takes (the tower's vs table with
the feed's on top, as check.multiplier reads it), times its shots a second times the step's rateScale. Not counted: armour (none of
these monsters has any), the shield's front and back arc, a hero's help, the dragon's breath on the towers.

No monster is named here. The monsters looked at are read from the abbey's night rows and enemies.json (roles()): a row marked
"boss" in enemies.json that the nights send, and any other monster of BIG_LIFE or more that they send (the shield giant). A marked
boss that comes alone on every night it appears (one boss row of its kind, or the after the last night pool) is a BOSS and lives
WANTED_SECONDS at the kind's own life. Any other one (several at once, or not marked) is a MINI boss: it may live no longer than a
boss. A monster the towers barely hurt (enemies.json takes.towers under 1, the necromancer: the hero kills it) is left out, it is not
measured by the stone base.

The night rows carry multipliers on purpose (a boss row's hpScale, the map's nightlyStrength a night). They are not hidden: nights()
gives the real seconds of every boss row of every night with its multipliers, and the check prints them.

Run: python3 -I content/boss_life.py      prints one line per monster, then one per boss row of each night, then the rules
Check: content/audit.py (make content-check) calls problems(folder) on the base files and on every ring's merged view, and prints
nights(folder) as notes. check.py calls problems(folder) too.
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
BIG_LIFE = 500           # a monster not marked boss with this much life or more, sent by the nights, is watched as a mini boss
MAP = "maps/abbey.json"


def roles(folder):
    """{monster: "boss" or "mini"} from the abbey's night rows and enemies.json (see the top of the file)."""
    enemies = _load(folder, "enemies.json")
    waves = _load(folder, MAP)["waves"]
    sent = {}                               # the most of a kind in one night (a kind sent in any wave row, big or not)
    for night in waves["nights"]:
        per = {}
        if night.get("boss"):
            per[night["boss"]] = 1
        for b in night.get("bosses", []):
            per[b["enemy"]] = per.get(b["enemy"], 0) + 1
        for group in ("perRift", "total"):
            for r in night.get(group, []):
                per[r["enemy"]] = per.get(r["enemy"], 0) + int(r.get("count", 1))
        for rows in night.get("byRift", {}).values():
            for r in rows:
                per[r["enemy"]] = per.get(r["enemy"], 0) + int(r.get("count", 1))
        for name, n in per.items():
            sent[name] = max(sent.get(name, 0), n)
    for b in waves.get("afterLastNight", {}).get("bossPool", []):
        sent.setdefault(b["enemy"], 1)
    out = {}
    for name, n in sent.items():
        e = enemies.get(name)
        if e is None:
            out[name] = "unknown"
        elif float((e.get("takes") or {}).get("towers", 1.0)) < 1.0:
            continue                        # the towers barely hurt it: the hero kills it, the stone base does not measure it
        elif e.get("boss"):
            out[name] = "boss" if n == 1 else "mini"
        elif float(e["hp"]) >= BIG_LIFE:
            out[name] = "mini"
    return out


def nights(folder, map_file=MAP):
    """[(night, monster, hpScale, strength, seconds)] for every boss row of the nights of map_file (the abbey's by default): the real
    seconds it lives under the reference stone base with the row's hpScale and the night's strength (nightlyStrength to the night
    minus 1) on top. The map sheet tool passes the wave file its sheet names."""
    waves = _load(folder, map_file)["waves"]
    enemies = _load(folder, "enemies.json")
    s = float(waves.get("nightlyStrength", 1.0))
    out = []
    for night in waves["nights"]:
        n = night["night"]
        rows = [(night["boss"], 1.0)] if night.get("boss") else []
        rows += [(b["enemy"], float(b.get("hpScale", 1.0))) for b in night.get("bosses", [])]
        for name, scale in rows:
            e = enemies.get(name)
            if e is None or float((e.get("takes") or {}).get("towers", 1.0)) < 1.0:
                continue
            out.append((n, name, scale, s ** (n - 1), seconds_to_kill(folder, name) * scale * s ** (n - 1)))
    return out


def report(folder, map_file=MAP):
    """One plain line per boss row of each night, with its multipliers."""
    return [f"boss life: night {n} {name} x{scale:g} (night strength x{strength:.2f}) lives {sec:.1f} s under the reference stone base"
            for n, name, scale, strength, sec in nights(folder, map_file)]


def _load(folder, name):
    with open(os.path.join(folder, name)) as f:
        return json.load(f)


def base_dps(folder, enemy, base=None):
    """Damage a second the whole reference base (or the tower counts of base, {tower: count}) does to this monster when HALF_REACH of it reaches."""
    buildings = _load(folder, "buildings.json")
    total = 0.0
    for tower_name, count in (base or BASE).items():
        tower = buildings[tower_name]
        feed = tower["feeds"][AMMO]
        step = next(t for t in tower["tiers"] if t["name"] == STEP)
        vs = dict(tower.get("vs") or {}, **(feed.get("vs") or {}))
        takes = float(vs.get(enemy.get("class"), 1.0))
        shots = float(feed["shotsPerSecond"]) * float(step.get("rateScale", 1.0))
        total += count * float(feed["damage"]) * float(step.get("damageScale", 1.0)) * takes * shots
    return total * HALF_REACH


def seconds_to_kill(folder, name, base=None):
    enemies = _load(folder, "enemies.json")
    limits = _load(folder, "limits.json")
    enemy = enemies[name]
    life = float(enemy["hp"]) * float(limits.get("enemyHpScale", 1))
    return life / base_dps(folder, enemy, base)


def problems(folder):
    """One line per break: a boss that does not live about WANTED_SECONDS at its own life, a mini boss that lives longer than a boss, a
    mini boss with more life than a boss. The nights' own multipliers are reported by nights(), not judged here."""
    out = []
    enemies = _load(folder, "enemies.json")
    kinds = roles(folder)
    for name, role in sorted(kinds.items()):
        if role == "unknown":
            out.append(f"boss life: {name} is sent by the abbey's night rows but is not in enemies.json")
            continue
        s = seconds_to_kill(folder, name)
        if role == "boss" and abs(s - WANTED_SECONDS) > SLACK_SECONDS:
            out.append(f"boss life: boss {name} lives {s:.1f} s under the reference stone base, wanted {WANTED_SECONDS:g} s give or take {SLACK_SECONDS:g}")
        if role == "mini" and s > WANTED_SECONDS + SLACK_SECONDS:
            out.append(f"boss life: mini boss {name} lives {s:.1f} s, longer than a boss ({WANTED_SECONDS:g} s)")
    boss_hp = [float(enemies[k]["hp"]) for k, v in kinds.items() if v == "boss"]
    for name, role in sorted(kinds.items()):
        if role == "mini" and boss_hp and float(enemies[name]["hp"]) > min(boss_hp):
            out.append(f"boss life: mini boss {name} has {enemies[name]['hp']} life, more than a boss with {min(boss_hp):g}")
    return out


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else HERE
    enemies = _load(folder, "enemies.json")
    kinds = roles(folder)
    for name, role in sorted(kinds.items()):
        if role == "unknown":
            continue
        e = enemies[name]
        dps = base_dps(folder, e)
        print(f"{role:4s} {name:15s} hp {e['hp']:6.0f}  class {e['class']:8s}  base {dps:6.1f} a second  lives {e['hp'] / dps:5.1f} s")
    for line in report(folder):
        print(line)
    bad = problems(folder)
    for line in bad:
        print(line)
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
