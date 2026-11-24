#!/usr/bin/env python3
"""The one data file of the shapes comparison's page (design, 24 Nov): proofs/shapes-all-nights.json, written from the runs' own files
at every pass; nothing in it is typed by hand.

Usage: python3 export.py <night> <shape tag> [...]
Per shape and draw: the hidden layout, the weights open to the search, games and training seconds, every point (round, nights held per
night in both settings, the mean night it falls, wall pieces lost, points, the points by term, the step size and the distance the
centre moved in the rounds up to it), the best round by nights (judge.py), the saturation round, and, when their files exist, the 40
fresh seed result (out/shapes-confirm/<tag>-d<draw>.json), the films (out/film-shape-<tag>-<rounds>.log) and every drop with its
tests and verdict (out/shapes-drops/<tag>-d<draw>-*.json).
"""
import glob, json, os, re, subprocess, sys, time
from judge import series, key, shown

HERE = os.path.dirname(os.path.abspath(__file__))
def layout(tag): return {"none": "no hidden layer", "reduced": "12 hidden units, reduced inputs (masks-reduced.json)"}.get(tag, tag.replace("-", " then ") + " hidden units")

def main(night, tags):
    out = {"reference": "Iterative 12 (91 rounds): the brain trained stage by stage (nights 1 to 8), kept as the reference, never a start of these runs", "what": "the shapes comparison on all the written nights: fresh weights, the same recipe, pin and test seeds for every shape", "night": night,
           "written": time.strftime("%Y-%m-%d %H:%M"), "judge": "nights held first (test games, both settings), then the mean night it falls, then wall pieces lost, points last", "shapes": []}
    for t in tags:
        shape = {"shape": t, "name": shown(t), "layout": layout(t), "draws": []}
        sat = os.path.join(HERE, "out", f"saturation-{t}.txt")
        if os.path.exists(sat): shape["saturationLines"] = open(sat).read().splitlines()
        films = []
        for f in sorted(glob.glob(os.path.join(HERE, "out", f"film-shape-{t}-*.log"))):
            m = re.search(rf"film-shape-{re.escape(t)}-(\d+)(?:-d(\d))?[.]log$", f)
            if not m: continue
            text = open(f).read(); fm = re.search(r"films: 1 films added.*: (\S+[.]film)", text); rm = re.search(r"records: 1 records added.*: (\S+) [\d.]+ MB, end hash (\w+)", text)
            films.append({"rounds": int(m.group(1)), "try": int(m.group(2) or 0) + 1, "name": shown(t, int(m.group(1)), int(m.group(2) or 0)) + ": full game",
                          "film": fm.group(1) if fm else None, "record": rm.group(1) if rm else None, "endHash": rm.group(2) if rm else None})
        shape["films"] = films
        for d in range(8):
            curve = os.path.join(HERE, "proofs", f"shape-n{night}-{t}-draw{d}.json")
            if not os.path.exists(curve): continue
            c = json.load(open(curve)); pts = series(curve, night)
            rows = os.path.join(HERE, "out", "brains", f"{t}-d{d}", "rows.jsonl"); br = {}
            if os.path.exists(rows):
                for l in open(rows): x = json.loads(l); br[x["round"]] = x
            draw = {"draw": d, "try": d + 1, "name": shown(t, None, d), "recipe": c.get("recipe"), "pins": c.get("pins"), "points": []}
            last = br[max(br)] if br else {}
            draw["openWeights"] = last.get("openWeights"); draw["games"] = last.get("games")
            prev = None
            for p in pts:
                between = [br[r] for r in sorted(br) if (prev is None or r > prev) and r <= p["round"]]
                moves = [x["move"] for x in between if x.get("move") is not None]
                draw["points"].append({"round": p["round"], "nightsHeld": p["nights"], "fullGameHeldByNight": p["together"]["byNight"], "towersAloneHeldByNight": p["base"]["byNight"],
                                       "fullGameFallsOn": round(p["together"]["fallsOn"], 2), "towersAloneFallsOn": round(p["base"]["fallsOn"], 2), "games": p["together"]["games"],
                                       "wallPiecesLost": round(p["walls"], 1), "points": p["score"], "secondsTrained": p["seconds"], "errorGames": p["err"], "pointsByTerm": p["terms"],
                                       "stepSize": between[-1]["nudge"] if between else None, "distanceMoved": round(sum(moves), 4) if moves else None,
                                       "trainBest": between[-1].get("trainBest") if between else None, "trainMean": between[-1].get("trainMean") if between else None})
                prev = p["round"]
            trained = [p for p in pts if p["round"] > pts[0]["round"]] or pts
            best = max(trained, key=key); draw["bestRound"] = {"round": best["round"], "nightsHeld": best["nights"], "points": best["score"]}
            draw["lastRound"] = {"round": pts[-1]["round"], "nightsHeld": pts[-1]["nights"], "points": pts[-1]["score"]}
            conf = os.path.join(HERE, "out", "shapes-confirm", f"{t}-d{d}.json")
            if os.path.exists(conf): draw["fortyFreshSeeds"] = json.load(open(conf))
            fine = os.path.join(HERE, "proofs", f"shape-n{night}-{t}-fine-draw{d}.json")
            if os.path.exists(fine):
                fp = series(fine, night)
                rec = os.path.join(HERE, "out", f"shape-{t}-fine-d{d}-recipe.json")
                draw["finePhase"] = {"what": "small steps from the best round (every nudge at a quarter of the kept recipe's size, a twelfth after two rollbacks in a row; the centre moves 30 percent a round), every point accepted or rolled back on nights",
                                     "stepSize": json.load(open(rec)) if os.path.exists(rec) else None,
                                     "start": {"round": fp[0]["round"], "nightsHeld": fp[0]["nights"], "points": fp[0]["score"]}, "end": {"round": fp[-1]["round"], "nightsHeld": fp[-1]["nights"], "points": fp[-1]["score"]},
                                     "best": {"round": max(fp, key=key)["round"], "nightsHeld": max(fp, key=key)["nights"]},
                                     "points": [{"round": p["round"], "nightsHeld": p["nights"], "fullGameHeldByNight": p["together"]["byNight"], "towersAloneHeldByNight": p["base"]["byNight"], "wallPiecesLost": round(p["walls"], 1), "points": p["score"]} for p in fp]}
            draw["drops"] = [json.load(open(f)) for f in sorted(glob.glob(os.path.join(HERE, "out", "shapes-drops", f"{t}-d{d}-*.json")))]
            shape["draws"].append(draw)
        out["shapes"].append(shape)
    json.dump(out, open(os.path.join(HERE, "proofs", "shapes-all-nights.json"), "w"), indent=1)

if __name__ == "__main__":
    if len(sys.argv) < 3: print(__doc__); sys.exit(2)
    main(int(sys.argv[1]), sys.argv[2:])
