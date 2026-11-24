#!/usr/bin/env python3
"""The saturation rule of the shapes comparison (design, 24 Nov; nights first since his order of that day).

Usage: python3 saturation.py <night> <curve of draw 0> <curve of draw 1> [...]
Each curve is one draw of the same shape, tested every 10 rounds on the same test seeds. A draw is followed on two numbers: the
nights held (test games, both settings) and the points of the average brain.
Noise, for each number = the mean gap between the draws at the same round, never under 1 night held, never under 1 percent of the points.
A draw is SATURATED at the first point after which 3 points in a row bring a new best on NEITHER number by more than its noise, and
never before round 40 of its run. A shape is done when all its draws are.
Prints one line per draw and exits 0 when the shape is done, 1 when not.
"""
import sys
from judge import series

def main(night, paths):
    draws = [series(p, night) for p in paths]; start = min(d[0]["round"] for d in draws if d); noise = {}
    for what, floor in (("nights", 1.0), ("score", 0.01 * abs(max(x["score"] for d in draws for x in d)))):
        by = {}
        for d in draws:
            for x in d: by.setdefault(x["round"], []).append(x[what])
        gaps = [max(v) - min(v) for v in by.values() if len(v) == len(draws)]
        noise[what] = max(sum(gaps) / len(gaps) if gaps else 0.0, floor)
    done = True
    for i, d in enumerate(draws):
        sat = None; best = {"nights": float("-inf"), "score": float("-inf")}; quiet = 0; at = None
        for x in d:
            gained = False
            for what in ("nights", "score"):
                if x[what] > best[what] + noise[what]: best[what] = x[what]; gained = True
            if gained: quiet = 0; at = x["round"]
            else: quiet += 1
            if quiet >= 3 and x["round"] - start >= 40: sat = at; break
        print(f"draw {i}: {len(d)} points, best nights held {best['nights']:.0f} and points {best['score']:.1f}, last gain at round {at}, noise {noise['nights']:.1f} nights and {noise['score']:.1f} points: "
              + (f"saturated at round {sat}" if sat is not None else "not saturated yet"))
        done = done and sat is not None
    print("shape done" if done else "shape not done")
    return 0 if done else 1

if __name__ == "__main__":
    if len(sys.argv) < 4: print(__doc__); sys.exit(2)
    sys.exit(main(int(sys.argv[1]), sys.argv[2:]))
