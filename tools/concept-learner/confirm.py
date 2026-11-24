#!/usr/bin/env python3
"""A shape's end (design, 24 Nov): the BEST round by nights of each draw (judge.py, among the trained points) and its LAST round are
both played on 40 FRESH seeds (101 to 140: none of the 8 test seeds, never used to pick the round), full game and towers alone, so a
lucky best point is not the winner.

Usage: python3 confirm.py <night> <stage> <hidden> <commit> <shape tag> <draw> [masks file]
Writes out/shapes-confirm/<tag>-d<draw>.json (export.py puts it in the page's file).
"""
import json, os, re, subprocess, sys
from judge import series, key

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "out"); SEEDS = "101-140"

def forty(pin, commit, tag, draw, rnd, night, stage, hidden, masks):
    name = f"confirm-{tag}-d{draw}"
    subprocess.run(["python3", os.path.join(HERE, "brains.py"), "load", tag, str(draw), str(rnd), os.path.join(OUT, f"proof-shape-{tag}-d{draw}.json"), os.path.join(OUT, name + ".json")], check=True)
    cmd = ["bash", os.path.join(HERE, "pinned.sh"), pin, "seed-classes", "--seeds", SEEDS, "--nights", str(night), "--state", name, "--stage", str(stage), "--camp-cap", "0", "--hidden", str(hidden)] + (["--masks", masks] if masks else [])
    t = subprocess.run(cmd, env={**os.environ, "COMMIT": commit}, capture_output=True, text=True).stdout; os.remove(os.path.join(OUT, name + ".json"))
    res = {"round": rnd, "seeds": SEEDS}
    for kind, word in (("base alone", "towersAlone"), ("together", "fullGame")):
        i = t.find(f"seed classes, {kind}")
        if i < 0: res[word] = {"error": "the block is not in the output: " + t[-300:]}; continue
        j = t.find("one seed per different game", i); blk = t[i:j if j > 0 else None]; falls = []
        for seeds, f in re.findall(r"seeds ([0-9,]+): falls on (\w+)", blk): falls += [night + 1 if f == "none" else int(f)] * len(seeds.split(","))
        threw = len(re.findall(r"threw|error game", blk))
        res[word] = {"games": len(falls), "heldByNight": [sum(1 for f in falls if f > n) for n in range(1, night + 1)], "nightsHeld": sum(f - 1 for f in falls),
                     "fallsOn": round(sum(falls) / len(falls), 2) if falls else None, "holdEveryNight": sum(1 for f in falls if f > night), "linesThatSayThrew": threw}
    return res

def main(night, stage, hidden, commit, tag, draw, masks=None):
    night, draw = int(night), int(draw); pts = series(os.path.join(HERE, "proofs", f"shape-n{night}-{tag}-draw{draw}.json"), night)
    trained = [p for p in pts if p["round"] > pts[0]["round"]]; best = max(trained, key=key); last = pts[-1]; pin = f"confirm-{tag}"
    out = {"what": "40 fresh seeds (101 to 140), never used to pick a round", "best": forty(pin, commit, tag, draw, best["round"], night, stage, hidden, masks)}
    out["best"]["onTheTestSeeds"] = {"nightsHeld": best["nights"], "points": best["score"]}
    out["last"] = out["best"] if last["round"] == best["round"] else forty(pin, commit, tag, draw, last["round"], night, stage, hidden, masks)
    if last["round"] != best["round"]: out["last"]["onTheTestSeeds"] = {"nightsHeld": last["nights"], "points": last["score"]}
    os.makedirs(os.path.join(OUT, "shapes-confirm"), exist_ok=True); json.dump(out, open(os.path.join(OUT, "shapes-confirm", f"{tag}-d{draw}.json"), "w"), indent=1)
    print(f"confirm: {tag} draw {draw}: best round {best['round']} on 40 fresh seeds: full game holds every night in {out['best']['fullGame'].get('holdEveryNight')} of {out['best']['fullGame'].get('games')}, falls on night {out['best']['fullGame'].get('fallsOn')}; towers alone {out['best']['towersAlone'].get('holdEveryNight')}, night {out['best']['towersAlone'].get('fallsOn')}; last round {last['round']}: full game night {out['last']['fullGame'].get('fallsOn')}, towers alone night {out['last']['towersAlone'].get('fallsOn')}")

if __name__ == "__main__":
    if len(sys.argv) < 7: print(__doc__); sys.exit(2)
    main(*sys.argv[1:])
