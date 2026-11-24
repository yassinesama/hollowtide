#!/usr/bin/env python3
"""The drop rule of the shapes comparison at 20 rounds (design, 24 Nov): judged as judge.py says (nights first, points last). The best
shape is the one whose two draws rank highest on average; a shape is dropped only when BOTH its draws rank below BOTH draws of the
best one. It also says when the two draws of one shape differ as much as the shapes do (then the ranking is inside the noise).

Usage: python3 decide.py <rounds> <night> <shape tag> [...]      prints one "decide:" line per shape and, last, "keep: <tags>"
"""
import os, sys
from judge import at, key

def main(rounds, night, tags):
    here = os.environ.get("DECIDE_HERE") or os.path.dirname(os.path.abspath(__file__)); got = {}
    for t in tags:
        d = [at(os.path.join(here, "proofs", f"shape-n{night}-{t}-draw{i}.json"), rounds, night) for i in (0, 1)]
        got[t] = None if None in d else d
    full = {t: d for t, d in got.items() if d}
    if not full: print("keep: " + " ".join(tags)); return
    mean = {t: (sum(x["nights"] for x in d) / 2, sum(x["fallsOn"] for x in d) / 2, -sum(x["walls"] for x in d) / 2, sum(x["score"] for x in d) / 2) for t, d in full.items()}
    best = max(mean, key=mean.get); floor = min(key(x) for x in full[best]); keep = []
    own = max(abs(d[0]["nights"] - d[1]["nights"]) for d in full.values()); between = max(m[0] for m in mean.values()) - min(m[0] for m in mean.values())
    print(f"decide: the widest gap between the two draws of one shape is {own} nights held; the gap between the best and the worst shape is {between:.1f}"
          + (": THE DRAWS DIFFER AS MUCH AS THE SHAPES, the ranking is inside the noise" if own >= between else ""))
    for t in tags:
        d = got[t]
        if d is None: print(f"decide: {t}: a draw has no point at round {rounds} of its run: kept"); keep.append(t); continue
        lost = t != best and max(key(x) for x in d) < floor
        print(f"decide: {t}: nights held {d[0]['nights']} and {d[1]['nights']} (points {d[0]['score']:.1f} and {d[1]['score']:.1f}); the best shape {best} has {full[best][0]['nights']} and {full[best][1]['nights']}; "
              + ("DROPPED: both its draws rank below both of the best's" if lost else "kept"))
        if not lost: keep.append(t)
    print("keep: " + " ".join(keep))

if __name__ == "__main__":
    if len(sys.argv) < 4: print(__doc__); sys.exit(2)
    main(int(sys.argv[1]), int(sys.argv[2]), sys.argv[3:])
