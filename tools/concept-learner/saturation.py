#!/usr/bin/env python3
"""The saturation rule of the shapes comparison (logged in docs/DESIGN.md, 24 Nov).

Usage: python3 saturation.py <curve of draw 0> <curve of draw 1> <curve of draw 2>
Each curve is a proofs/*.json file of one draw of the same shape, tested every 10 rounds on the same test seeds.

A draw's score at a point is the higher of the centre's and the best copy's test score.
Noise = the mean gap between the three draws at the same round (the highest minus the lowest, averaged over the rounds all three
have), never counted under 1 percent of the score.
A draw is saturated at the first point after which 3 points in a row bring no new best by more than the noise, and never before
round 40 of its run. A shape is done when its three draws are.
Prints one line per draw and exits 0 when the shape is done, 1 when not.
"""
import json, sys

def scores(path):
    d = json.load(open(path)); pts = sorted(d["points"], key=lambda p: p["round"])
    out = []
    for p in pts:
        other = (p.get("bestCopy") or p.get("centre") or {}).get("score")
        out.append((p["round"], max(p["score"], other if isinstance(other, (int, float)) else p["score"])))
    return out

def main(paths):
    draws = [scores(p) for p in paths]
    start = min(d[0][0] for d in draws if d)
    by_round = {}
    for d in draws:
        for r, s in d: by_round.setdefault(r, []).append(s)
    gaps = [max(v) - min(v) for v in by_round.values() if len(v) == len(draws)]
    top = max(s for d in draws for _, s in d)
    noise = max(sum(gaps) / len(gaps) if gaps else 0.0, 0.01 * abs(top))
    done = True
    for i, d in enumerate(draws):
        sat = None; best = float("-inf"); quiet = 0; best_round = None
        for r, s in d:
            if s > best + noise: best = s; best_round = r; quiet = 0
            else: quiet += 1
            if quiet >= 3 and r - start >= 40: sat = best_round; break
        print(f"draw {i}: {len(d)} points, best {best:.1f} at round {best_round}, noise {noise:.1f}: " + (f"saturated at round {sat}" if sat is not None else "not saturated yet"))
        done = done and sat is not None
    print("shape done" if done else "shape not done")
    return 0 if done else 1

if __name__ == "__main__":
    if len(sys.argv) < 3: print(__doc__); sys.exit(2)
    sys.exit(main(sys.argv[1:]))
