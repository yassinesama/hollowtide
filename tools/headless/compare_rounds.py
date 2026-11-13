#!/usr/bin/env python3
"""Compares two tournament rounds for one personality on one map, seed by seed and on average.

usage: compare_rounds.py <round folder A> <round folder B> <personality> <map>
Reads games.jsonl in each folder. Per seed: night reached, stone arrow kills (every kills_by key with "stone" in it), tower dry seconds at
night, hero deaths, cause of loss. Then the mean and median of each for both rounds, and how many seeds got better, worse or stayed.
"""
import json
import os
import statistics
import sys


def load(folder, personality, game_map):
    rows = {}
    for line in open(os.path.join(folder, "games.jsonl")):
        if not line.strip():
            continue
        r = json.loads(line)
        if r["personality"] == personality and r["map"] == game_map:
            rows[r["seed"]] = r
    return rows


def stone(r):
    return sum(v for k, v in r.get("kills_by", {}).items() if "stone" in k)


METRICS = [("night", lambda r: r["last_night"]), ("stone", stone), ("dry_s", lambda r: r["tower_empty_seconds_at_night"]),
           ("hero_deaths", lambda r: r["hero_deaths"])]


def main():
    a_dir, b_dir, personality, game_map = sys.argv[1:5]
    a, b = load(a_dir, personality, game_map), load(b_dir, personality, game_map)
    seeds = sorted(set(a) & set(b))
    names = [m[0] for m in METRICS]
    print("seed  " + "  ".join(f"{n:>17}" for n in names) + "  cause A / cause B")
    better = worse = same = 0
    for s in seeds:
        cells = [f"{f(a[s]):>8} -> {f(b[s]):<6}" for _, f in METRICS]
        print(f"{s:>4}  " + "  ".join(cells) + f"  {a[s]['cause_of_loss']} / {b[s]['cause_of_loss']}")
        d = b[s]["last_night"] - a[s]["last_night"]
        better, worse, same = better + (d > 0), worse + (d < 0), same + (d == 0)
    for n, f in METRICS:
        va, vb = [f(a[s]) for s in seeds], [f(b[s]) for s in seeds]
        print(f"{n}: mean {statistics.mean(va):.2f} -> {statistics.mean(vb):.2f}, median {statistics.median(va)} -> {statistics.median(vb)}")
    print(f"{len(seeds)} seeds: night better on {better}, worse on {worse}, same on {same}")


if __name__ == "__main__":
    main()
