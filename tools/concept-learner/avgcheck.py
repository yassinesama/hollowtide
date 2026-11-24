#!/usr/bin/env python3
"""Is the single centre the noisy thing? (design's yes of 24 Nov to check it.) For a try of a shape: the centres of rounds 7, 8, 9
and 10 and the AVERAGE of those four, each tested on the 8 test seeds in both settings on the run's own commit. If the four single
rounds differ as much as two tries do and the average is as good as the best of them, a brain is read as that average from then on.

Usage: python3 avgcheck.py <night> <stage> <commit> <tag:draw:hidden[:masks file]> [...]     result: out/avg-check.json, a table on the way
"""
import gzip, json, os, sys
from drop import play
from judge import at

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "out")

def main(night, stage, commit, runs):
    night = int(night); path = os.path.join(OUT, "avg-check.json"); res = json.load(open(path)) if os.path.exists(path) else {}
    for spec in runs:
        tag, draw, hidden, *m = spec.split(":"); masks = m[0] if m else None; key = f"{tag}-d{draw}"
        frame = json.load(open(os.path.join(OUT, f"proof-shape-{tag}-d{draw}.json")))
        cen = {r: json.load(gzip.open(os.path.join(OUT, "brains", key, f"round-{r:03d}.json.gz"), "rt"))["mean"] for r in (7, 8, 9, 10)}
        avg = {k: sum(cen[r].get(k, 0.0) for r in cen) / 4 for k in cen[10]}
        got = res.setdefault(key, {})
        if "round 10" not in got:
            p = at(os.path.join(HERE, "proofs", f"shape-n{night}-{tag}-draw{draw}.json"), 10, night)   # measured already at the block's end
            got["round 10"] = {"nightsHeld": p["nights"], "points": p["score"], "fullGameFallsOn": round(p["together"]["fallsOn"], 2), "towersAloneFallsOn": round(p["base"]["fallsOn"], 2), "wallPiecesLost": round(p["walls"], 1)}
        for name, mean in (("round 7", cen[7]), ("round 8", cen[8]), ("round 9", cen[9]), ("average of 7 to 10", avg)):
            if name in got: continue
            d = dict(frame); d["mean"] = mean; d["bestPolicy"] = mean
            got[name] = play("avgcheck", commit, d, f"{key}-{name.replace(' ', '')}", night, stage, hidden, masks); json.dump(res, open(path, "w"), indent=1)
        single = [got[f"round {r}"]["nightsHeld"] for r in (7, 8, 9, 10)]
        print(f"avg-check: {key}: nights held, rounds 7 8 9 10: {' '.join(map(str, single))} (lowest {min(single)}, highest {max(single)}); the average of the four centres: {got['average of 7 to 10']['nightsHeld']}; points {' '.join(str(got[f'round {r}']['points']) for r in (7, 8, 9, 10))} | {got['average of 7 to 10']['points']}", flush=True)
    os.system(f'find "{OUT}/proof-src/avgcheck" -type l -delete; find "{OUT}/proof-src/avgcheck" -delete')

if __name__ == "__main__":
    if len(sys.argv) < 5: print(__doc__); sys.exit(2)
    main(sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:])
