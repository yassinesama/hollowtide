#!/usr/bin/env python3
"""One table of the shapes comparison at a number of rounds (design, 24 Nov, his order "Compare the diff architecture"):
architecture against architecture only, every row at the same number of rounds, never against round 0 or another brain.

Usage: python3 table.py <rounds> <night> <shape tag> [...]      reads proofs/shape-n<night>-<tag>-draw<0|1>.json
A row per shape and draw that has a point at that round: for the full game and for the towers alone, in how many of the test games
each night is held (night 1 first), the mean night the game falls on (a game that holds every night counts as night+1), the score of
the average brain (the centre, what a point plays), and the seconds of play a round.
"""
import json, os, sys

def row(path, rounds, night):
    if not os.path.exists(path): return None
    pts = sorted(json.load(open(path))["points"], key=lambda p: p["round"])
    p = next((x for x in pts if x["round"] == pts[0]["round"] + rounds), None)
    if p is None: return None
    out = {"score": p["score"], "spr": (p.get("seconds") or 0) / rounds if rounds else 0, "err": len(p.get("errorGames") or [])}
    for k in ("together", "base"):
        falls = [night + 1 if f == 99 or f > night else f for f in p["held"][k]]
        out[k] = ([sum(1 for f in falls if f > n) for n in range(1, night + 1)], sum(falls) / len(falls), len(falls))
    return out

def main(rounds, night, tags):
    here = os.environ.get("DECIDE_HERE") or os.path.dirname(os.path.abspath(__file__)); n = 0
    print(f"table at {rounds} rounds, nights 1 to {night} (games holding each night, night 1 first; a game that holds them all counts as falling on night {night + 1}):")
    for t in tags:
        for d in (0, 1):
            r = row(os.path.join(here, "proofs", f"shape-n{night}-{t}-draw{d}.json"), rounds, night)
            if r is None: continue
            n += 1; fg, ta = r["together"], r["base"]
            print(f"table: {t.replace('-', ' then ')} draw {d} | full game of {fg[2]}: {' '.join(map(str, fg[0]))}, falls on night {fg[1]:.2f} | towers alone: {' '.join(map(str, ta[0]))}, falls on night {ta[1]:.2f}"
                  f" | score {r['score']:.1f} | {r['spr']:.0f} s a round" + (f" | {r['err']} error games" if r["err"] else ""))
    if n == 0: print("table: no shape has a point at that round yet")

if __name__ == "__main__":
    if len(sys.argv) < 4: print(__doc__); sys.exit(2)
    main(int(sys.argv[1]), int(sys.argv[2]), sys.argv[3:])
