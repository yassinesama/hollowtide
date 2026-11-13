#!/usr/bin/env python3
"""The night each personality reaches, per map: median, 10th to 90th percentile, best (with its seed), and the enemy that most often ended it.

usage: summarize_tournament.py <run folder> [<run folder> ...]
Reads games.jsonl in each folder; last_night is the night a game fell on, or the last night it played.
"""
import collections
import json
import os
import sys


def pct(values, p):
    """The p-th percentile by nearest rank (no interpolation: every value printed is a night a game really reached)."""
    s = sorted(values)
    k = max(0, min(len(s) - 1, int(round(p / 100 * len(s) + 0.5)) - 1))
    return s[k]


def main():
    for folder in sys.argv[1:]:
        games = [json.loads(l) for l in open(os.path.join(folder, "games.jsonl")) if l.strip()]
        by = collections.defaultdict(list)
        killers = collections.defaultdict(collections.Counter)
        order = []
        for g in games:
            key = (g["personality"], g["map"])
            if g["personality"] not in order:
                order.append(g["personality"])
            by[key].append((g["last_night"], g["seed"]))
            if g.get("killed_by"):
                killers[g["personality"]][g["killed_by"]] += 1
        maps = sorted({m for _, m in by})
        print(f"{folder}: {len(games)} games")
        for p in order:
            parts = []
            for m in maps:
                rows = by.get((p, m))
                if not rows:
                    continue
                nights = [n for n, _ in rows]
                best = max(rows)
                parts.append(f"{m} median {pct(nights, 50)} p10-p90 {pct(nights, 10)}-{pct(nights, 90)} best {best[0]} (seed {best[1]}) n={len(rows)}")
            top = killers[p].most_common(1)
            print(f"  {p:12} " + " | ".join(parts) + (f" | ended by {top[0][0]} {top[0][1]}x" if top else ""))


if __name__ == "__main__":
    main()
