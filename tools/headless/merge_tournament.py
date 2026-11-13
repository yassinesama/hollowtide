#!/usr/bin/env python3
"""Joins tournament slices (tools/headless/out/<name>-<slice>/) into one folder: games.jsonl, nights.jsonl, runs.txt.

usage: merge_tournament.py <out folder> <slice folder> [<slice folder> ...]
Lines are copied as they are (each slice is already sorted); runs.txt lists each slice's own lines plus the total games.
"""
import json
import os
import sys


def main():
    out, slices = sys.argv[1], sys.argv[2:]
    os.makedirs(out, exist_ok=True)
    games, nights, runs = [], [], []
    for s in slices:
        with open(os.path.join(s, "games.jsonl")) as f:
            games += [l for l in f if l.strip()]
        with open(os.path.join(s, "nights.jsonl")) as f:
            nights += [l for l in f if l.strip()]
        with open(os.path.join(s, "runs.txt")) as f:
            runs += [l.rstrip("\n") for l in f if l.strip()]
    with open(os.path.join(out, "games.jsonl"), "w") as f:
        f.writelines(games)
    with open(os.path.join(out, "nights.jsonl"), "w") as f:
        f.writelines(nights)
    count = {}
    for l in games:
        g = json.loads(l)
        count[g["personality"]] = count.get(g["personality"], 0) + 1
    with open(os.path.join(out, "runs.txt"), "w") as f:
        f.write("\n".join(runs) + "\n")
        f.write(f"total: {len(games)} games, " + ", ".join(f"{k} {v}" for k, v in count.items()) + "\n")
    print(f"merged {len(slices)} slices: {len(games)} games, {len(nights)} night lines into {out}")


if __name__ == "__main__":
    main()
