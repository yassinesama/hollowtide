#!/usr/bin/env python3
"""One table of the shapes comparison at a number of rounds (his order of 24 Nov: "Compare the diff architecture"): architecture
against architecture only, every row at the same number of rounds, never against round 0 or another brain. Judged as judge.py says:
nights first, points last and always shown.

Usage: python3 table.py <rounds> <night> <shape tag> [...]      reads proofs/shape-n<night>-<tag>-draw<0|1>.json
Rows best first. For the full game and the towers alone: in how many of the test games each night is held (night 1 first) and the
mean night a game falls on (a game that holds them all counts as night+1); then nights held in all, wall pieces lost, the points of
the average brain (the centre, what a point plays), the seconds of play a round.
"POINTS AND NIGHTS DISAGREE": against the same run's point before, one went up and the other down.
Then the BREAKDOWN of the points of each row by term, per kind of game (towers alone, hero drill, full game), largest first, with the
share of that kind's total and the points per night held; a term marked ROSE went up since the run's point before while the nights
held did not.
"""
import os, sys
from judge import at, key, shown

def main(rounds, night, tags):
    here = os.environ.get("DECIDE_HERE") or os.path.dirname(os.path.abspath(__file__)); rows = []
    for t in tags:
        for d in range(8):
            path = os.path.join(here, "proofs", f"shape-n{night}-{t}-draw{d}.json")
            r = at(path, rounds, night)
            if r: rows.append((t, d, r, at(path, rounds - 10, night) if rounds >= 10 else None))
    print(f"table at {rounds} rounds, nights 1 to {night}, each shape with its tries (games holding each night, night 1 first; a game that holds them all counts as falling on night {night + 1}):")
    if not rows: print("table: no shape has a point at that round yet"); return
    # design, 24 Nov (two tries of one shape differed by 35 nights, more than the shapes among themselves): no ranking with fewer than
    # 4 tries a shape. Each shape is shown as the SPREAD of its tries; a difference between two shapes is said only when every try of
    # one is above every try of the other, or when the gap between their middles is larger than the wider of their two spreads.
    by = {}
    for t, d, r, b in rows: by.setdefault(t, []).append(r["nights"])
    def mid(v): v = sorted(v); n = len(v); return v[n // 2] if n % 2 else (v[n // 2 - 1] + v[n // 2]) / 2
    for t in tags:
        if t in by: print(f"table: spread: {shown(t, rounds)}: {len(by[t])} tries, nights held lowest {min(by[t])}, middle {mid(by[t]):g}, highest {max(by[t])} ({' '.join(map(str, sorted(by[t])))})")
    ready = [t for t in tags if t in by and len(by[t]) >= 4]
    if len(ready) < 2: print(f"table: NO RANKING: fewer than two shapes have 4 tries at {rounds} rounds ({', '.join(f'{shown(t)} {len(by[t])}' for t in tags if t in by)}); the rows below are tries, not a ranking")
    else:
        said = False
        for i, a in enumerate(ready):
            for b2 in ready[i + 1:]:
                hi, lo = (a, b2) if mid(by[a]) >= mid(by[b2]) else (b2, a)
                clear = min(by[hi]) > max(by[lo]) or mid(by[hi]) - mid(by[lo]) > max(max(by[hi]) - min(by[hi]), max(by[lo]) - min(by[lo]))
                if clear: said = True; print(f"table: DIFFERENCE SHOWN: {shown(hi)} above {shown(lo)} (middles {mid(by[hi]):g} and {mid(by[lo]):g}; tries {sorted(by[hi])} against {sorted(by[lo])})")
        if not said: print("table: no difference shown between any two shapes with 4 tries: the tries of one shape differ as much as the shapes")
    rows.sort(key=lambda x: (tags.index(x[0]), x[1]))
    for t, d, r, b in rows:
        fg, ta = r["together"], r["base"]; of = fg["games"] * night * 2
        line = (f"table: {shown(t, rounds, d)} | nights held {r['nights']} of {of} | full game: {' '.join(map(str, fg['byNight']))}, falls on night {fg['fallsOn']:.2f}"
                f" | towers alone: {' '.join(map(str, ta['byNight']))}, falls on night {ta['fallsOn']:.2f} | wall pieces lost {r['walls']:.1f} | points {r['score']:.1f} | {r['secondsARound']:.0f} s a round")
        if r["err"]: line += f" | {r['err']} error games"
        if b and rounds > 10 or (b and b["round"] != r["round"]):
            dn, dp = r["nights"] - b["nights"], r["score"] - b["score"]
            line += f" | since its point before: nights {dn:+d}, points {dp:+.1f}"
            if (dn > 0 and dp < 0) or (dn < 0 and dp > 0): line += " | POINTS AND NIGHTS DISAGREE"
        print(line)
    for t, d, r, b in rows:
        for kind, word, held in (("base", "towers alone", r["base"]["held"]), ("hero", "hero drill", None), ("together", "full game", r["together"]["held"])):
            terms = r["terms"].get(kind) or {}
            if not terms: continue
            total = sum(terms.values()); parts = []
            for name, v in sorted(terms.items(), key=lambda kv: -kv[1]):
                s = f"{name} {v:+.0f} ({100 * v / total:.0f}%" if total else f"{name} {v:+.0f} ("
                if held: s += f", {v / (held / r['base']['games']):.1f} a night held"
                s += ")"
                if b and (b["terms"].get(kind) or {}).get(name) is not None and v - b["terms"][kind][name] > 0.5 and r["nights"] <= b["nights"]: s += " ROSE"
                parts.append(s)
            print(f"breakdown: {shown(t, rounds, d)}, {word}, total {total:.0f} a game: " + "; ".join(parts))

if __name__ == "__main__":
    if len(sys.argv) < 4: print(__doc__); sys.exit(2)
    main(int(sys.argv[1]), int(sys.argv[2]), sys.argv[3:])
