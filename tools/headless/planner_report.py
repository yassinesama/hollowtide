#!/usr/bin/env python3
"""The planner's measures for each personality in a tournament run, on one map (13 Nov evening, DESIGN.md "the bot ... must plan").

usage: planner_report.py <run folder> <map>
Per personality, the mean over its games: nights reached, planks in the pile at dusk of day 1, tower damage per tower (damage by every tower
and catapult source, divided by the most towers and catapults standing at any dusk), walls built and walls never touched, tower empty seconds at
night, buildings idle for want of a connection at each dusk (the mean over dusks), planner seconds and computer seconds per game.
"""
import json
import os
import statistics
import sys
from collections import defaultdict

TOWERS = ("arrow_tower", "catapult", "frost_tower", "flame_tower")


def main():
    folder, game_map = sys.argv[1], sys.argv[2]
    games = [json.loads(l) for l in open(os.path.join(folder, "games.jsonl")) if l.strip()]
    nights = [json.loads(l) for l in open(os.path.join(folder, "nights.jsonl")) if l.strip()]
    most_towers = defaultdict(int)
    not_connected = defaultdict(list)
    for n in nights:
        if n["map"] != game_map:
            continue
        key = (n["personality"], n["seed"])
        standing = n.get("standing_at_dusk") or {}
        most_towers[key] = max(most_towers[key], sum(v for k, v in standing.items() if k in TOWERS))
        if "not_connected_at_dusk" in n:
            not_connected[key].append(n["not_connected_at_dusk"])
    by = defaultdict(list)
    for g in games:
        if g["map"] == game_map and "error" not in g:
            by[g["personality"]].append(g)
    for who, gs in sorted(by.items()):
        def mean(f):
            return statistics.mean(f(g) for g in gs)
        def per_tower(g):
            dmg = sum(v for k, v in g["damage_by"].items() if k.split("/")[0] in TOWERS)
            return dmg / max(1, most_towers[(who, g["seed"])])
        nightsr = [g["last_night"] for g in gs]
        print(f"{who}: {len(gs)} games, nights mean {statistics.mean(nightsr):.2f} median {statistics.median(nightsr)}, "
              f"planks at dusk 1 mean {mean(lambda g: g.get('planks_at_dusk_1', 0)):.1f}, tower damage per tower {mean(per_tower):.0f}, "
              f"walls built {mean(lambda g: g.get('walls_built', 0)):.1f} never touched {mean(lambda g: g.get('walls_never_touched', 0)):.1f}, "
              f"tower empty s at night {mean(lambda g: g['tower_empty_seconds_at_night']):.0f}, "
              f"not connected at dusk {mean(lambda g: statistics.mean(not_connected[(who, g['seed'])] or [0])):.1f}, "
              f"planner s {mean(lambda g: g.get('planner_seconds', 0)):.1f}, computer s {mean(lambda g: g['computer_seconds']):.1f}")


if __name__ == "__main__":
    main()
