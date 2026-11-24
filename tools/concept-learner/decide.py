#!/usr/bin/env python3
"""The first decision point of the shapes comparison (design's rules of 24 Nov, 10:05).

Usage: python3 decide.py <rounds> <night> <shape tag> [<shape tag> ...]     reads proofs/shape-n<night>-<tag>-draw<0|1>.json
A draw's score is the test score of the AVERAGE brain (the centre, which is what a point plays) at the point <rounds> after its start.
The best shape is the one with the highest mean of its two draws. A shape is dropped only when BOTH its draws are below BOTH draws
of the best one; otherwise it stays.
All shapes may hold every night, so nights do not separate them: the table also gives, per draw, the score gained per second of
training and the wall pieces lost a game (full game, all nights), and says it when the gap between the two draws of one shape is as
large as the gap between shapes (then the ranking is inside the noise).
Prints the table, one "decide:" line per shape and, last, "keep: <tags>".
"""
import json, os, sys

def at(path, rounds):
    if not os.path.exists(path): return None
    pts = sorted(json.load(open(path))["points"], key=lambda p: p["round"])
    p = next((x for x in pts if x["round"] == pts[0]["round"] + rounds), None)
    if p is None: return None
    secs = p.get("seconds") or p.get("secondsTrained") or 0
    walls = sum(n.get("piecesLost", 0) for n in p.get("togetherNights", []))
    held = [sum(1 for f in p["held"][k] if f == 99 or f > len(p.get(k + "Nights", []))) for k in ("base", "together")]
    return {"score": p["score"], "start": pts[0]["score"], "secs": secs, "walls": walls, "held": held, "of": len(p["held"]["base"])}

def main(rounds, night, tags):
    here = os.environ.get("DECIDE_HERE") or os.path.dirname(os.path.abspath(__file__)); got = {}
    for t in tags:
        d = [at(os.path.join(here, "proofs", f"shape-n{night}-{t}-draw{i}.json"), rounds) for i in (0, 1)]
        got[t] = None if None in d else d
    full = {t: d for t, d in got.items() if d}
    for t, d in full.items():
        for i, x in enumerate(d):
            rate = (x["score"] - x["start"]) / x["secs"] if x["secs"] else float("nan")
            print(f"table: {t} draw {i}: score {x['score']:.1f} (from {x['start']:.1f}), {x['secs']:.0f} s trained, {rate:.3f} score a second, "
                  f"wall pieces lost a game {x['walls']:.1f}, all nights held towers alone {x['held'][0]} of {x['of']}, full game {x['held'][1]} of {x['of']}")
    if not full: print("keep: " + " ".join(tags)); return
    mean = {t: sum(x["score"] for x in d) / 2 for t, d in full.items()}
    best = max(mean, key=mean.get); floor = min(x["score"] for x in full[best]); keep = []
    own = max(abs(d[0]["score"] - d[1]["score"]) for d in full.values()); between = max(mean.values()) - min(mean.values())
    print(f"table: the widest gap between the two draws of one shape is {own:.1f}; the gap between the best and the worst shape's means is {between:.1f}"
          + (": THE DRAWS DIFFER AS MUCH AS THE SHAPES, the ranking is inside the noise" if own >= between else ""))
    for t in tags:
        d = got[t]
        if d is None: print(f"decide: {t}: a draw has no point at round {rounds} of its run: kept"); keep.append(t); continue
        s = [x["score"] for x in d]; lost = t != best and max(s) < floor
        print(f"decide: {t}: draws {s[0]:.1f} and {s[1]:.1f}, mean {mean[t]:.1f}; the best shape {best} has {full[best][0]['score']:.1f} and {full[best][1]['score']:.1f}; "
              + ("DROPPED: both its draws are below both of the best's" if lost else "kept"))
        if not lost: keep.append(t)
    print("keep: " + " ".join(keep))

if __name__ == "__main__":
    if len(sys.argv) < 4: print(__doc__); sys.exit(2)
    main(int(sys.argv[1]), sys.argv[2], sys.argv[3:])
