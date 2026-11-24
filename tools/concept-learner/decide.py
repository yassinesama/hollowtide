#!/usr/bin/env python3
"""The first decision point of the shapes comparison (design, 24 Nov): after 20 rounds a shape is dropped when its two draws are BOTH
below the best shape by more than the gap between its own two draws, and by at least 2 percent. No more drawing time for a loser.

Usage: python3 decide.py <rounds> <night> <shape tag> [<shape tag> ...]     reads proofs/shape-n<night>-<tag>-draw<0|1>.json
A draw's score is the higher of the centre's and the best copy's test score at the point <rounds> after its start (as saturation.py).
The best shape is the one with the highest mean of its two draws; its mean is the mark the others are held against.
Prints one line per shape and, last, "keep: <tags>" (the shapes that go on to saturation).
"""
import json, os, sys

def at(path, rounds):
    if not os.path.exists(path): return None
    pts = sorted(json.load(open(path))["points"], key=lambda p: p["round"])
    want = pts[0]["round"] + rounds
    p = next((x for x in pts if x["round"] == want), None)
    if p is None: return None
    other = (p.get("bestCopy") or p.get("centre") or {}).get("score")
    return max(p["score"], other if isinstance(other, (int, float)) else p["score"])

def main(rounds, night, tags):
    here = os.environ.get("DECIDE_HERE") or os.path.dirname(os.path.abspath(__file__)); got = {}
    for t in tags:
        s = [at(os.path.join(here, "proofs", f"shape-n{night}-{t}-draw{d}.json"), rounds) for d in (0, 1)]
        if None in s: print(f"decide: {t}: a draw has no point at round {rounds} of its run: kept"); got[t] = None
        else: got[t] = s
    full = {t: s for t, s in got.items() if s}
    if not full: print("keep: " + " ".join(tags)); return
    best = max(full, key=lambda t: sum(full[t]) / 2); mark = sum(full[best]) / 2; keep = []
    for t in tags:
        s = got[t]
        if s is None: keep.append(t); continue
        gap = abs(s[0] - s[1]); need = max(gap, 0.02 * abs(mark)); lost = t != best and max(s) < mark - need
        print(f"decide: {t}: draws {s[0]:.1f} and {s[1]:.1f} (own gap {gap:.1f}); the best shape {best} stands at {mark:.1f}; "
              + (f"DROPPED: both draws are more than {need:.1f} below" if lost else "kept"))
        if not lost: keep.append(t)
    print("keep: " + " ".join(keep))

if __name__ == "__main__":
    if len(sys.argv) < 4: print(__doc__); sys.exit(2)
    main(int(sys.argv[1]), sys.argv[2], sys.argv[3:])
