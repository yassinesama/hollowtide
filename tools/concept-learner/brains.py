#!/usr/bin/env python3
"""Every brain of a shapes run is kept, with one index (his order of 24 Nov: "keep the brains with their score and how many rounds").

  python3 brains.py record <weights file> <run name, shape-<tag>-d<draw>> <night>
      after each round: the round's CENTRE (the weights that play) goes, gzip, to out/brains/<tag>-d<draw>/round-NNN.json.gz, with one
      row of facts beside it: games played, that round's training best and mean, the nudge size (mean spread over the open weights)
      and how far the centre moved this round (the length of the move, and that length against the mean nudge).
  python3 brains.py index <night>
      rewrites proofs/brains.csv, a row per brain kept; at the rounds that have a test point the row also carries the test score,
      the nights held by night in both settings, the mean night it falls and the wall pieces lost.
  python3 brains.py load <tag> <draw> <round> <weights file to copy the frame from> <out file>
      a full weights file whose centre is that kept brain (for a test point or a film of any round).
"""
import csv, glob, gzip, json, math, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
def folder(tag, draw): return os.path.join(HERE, "out", "brains", f"{tag}-d{draw}")
def split(name):
    m = re.match(r"shape-(.+)-d(\d)$", name)
    if not m: raise SystemExit(f"not a shapes run name: {name}")
    return m.group(1), int(m.group(2))

def record(state, name, night):
    tag, draw = split(name); d = json.load(open(state)); r = d["generation"]; f = folder(tag, draw); os.makedirs(f, exist_ok=True)
    mean = d["mean"]; spread = d["spread"]; open_ = [k for k, v in spread.items() if v > 0]
    prev = os.path.join(f, f"round-{r - 1:03d}.json.gz"); move = None
    if os.path.exists(prev):
        p = json.load(gzip.open(prev, "rt"))["mean"]; move = math.sqrt(sum((mean[k] - p.get(k, 0.0)) ** 2 for k in mean))
    nudge = sum(spread[k] for k in open_) / len(open_) if open_ else 0.0
    with gzip.open(os.path.join(f, f"round-{r:03d}.json.gz"), "wt") as g: json.dump({"round": r, "night": int(night), "mean": mean}, g)
    h = d["history"][-1] if d.get("history") else {}
    row = {"shape": tag, "draw": draw, "round": r, "games": d.get("games"), "trainBest": h.get("top"), "trainMean": h.get("mean"),
           "trainBestHeld": h.get("topHeld"), "trainMeanHeld": h.get("meanHeld"), "openWeights": len(open_), "nudge": round(nudge, 5),
           "move": None if move is None else round(move, 4),
           # the move against what one copy's own nudge is long (the mean nudge times the root of the open weights): 1 = the centre went as far as a copy is thrown
           "moveAgainstNudge": None if move is None or nudge == 0 else round(move / (nudge * math.sqrt(len(open_))), 3)}
    rows = os.path.join(f, "rows.jsonl"); kept = [json.loads(l) for l in open(rows)] if os.path.exists(rows) else []
    kept = [x for x in kept if x["round"] != r] + [row]
    with open(rows, "w") as o:
        for x in sorted(kept, key=lambda x: x["round"]): o.write(json.dumps(x) + "\n")

def index(night):
    night = int(night); out = []
    for f in sorted(glob.glob(os.path.join(HERE, "out", "brains", "*", "rows.jsonl"))):
        rows = [json.loads(l) for l in open(f)]
        if not rows: continue
        tag, draw = rows[0]["shape"], rows[0]["draw"]; curve = os.path.join(HERE, "proofs", f"shape-n{night}-{tag}-draw{draw}.json")
        pts = {p["round"]: p for p in json.load(open(curve))["points"]} if os.path.exists(curve) else {}
        for x in rows:
            p = pts.get(x["round"])
            if p:
                for k, col in (("together", "full"), ("base", "alone")):
                    falls = [night + 1 if v == 99 or v > night else v for v in p["held"][k]]
                    x[col + "HeldByNight"] = " ".join(str(sum(1 for v in falls if v > n)) for n in range(1, night + 1))
                    x[col + "NightsHeld"] = sum(v - 1 for v in falls); x[col + "FallsOn"] = round(sum(falls) / len(falls), 2)
                x["testScore"] = p["score"]; x["wallPiecesLost"] = round(sum(n.get("piecesLost", 0) for n in p.get("togetherNights", [])), 1)
            out.append(x)
    cols = ["shape", "draw", "round", "games", "trainBest", "trainMean", "trainBestHeld", "trainMeanHeld", "openWeights", "nudge", "move", "moveAgainstNudge",
            "testScore", "fullNightsHeld", "aloneNightsHeld", "fullFallsOn", "aloneFallsOn", "wallPiecesLost", "fullHeldByNight", "aloneHeldByNight"]
    with open(os.path.join(HERE, "proofs", "brains.csv"), "w", newline="") as o:
        w = csv.DictWriter(o, fieldnames=cols, extrasaction="ignore"); w.writeheader(); w.writerows(out)

def load(tag, draw, rnd, frame, out):
    d = json.load(open(frame)); b = json.load(gzip.open(os.path.join(folder(tag, int(draw)), f"round-{int(rnd):03d}.json.gz"), "rt"))
    d["mean"] = b["mean"]; d["bestPolicy"] = b["mean"]; d["generation"] = b["round"]; json.dump(d, open(out, "w"))

if __name__ == "__main__":
    a = sys.argv[1:]
    if len(a) == 4 and a[0] == "record": record(a[1], a[2], a[3])
    elif len(a) == 2 and a[0] == "index": index(a[1])
    elif len(a) == 6 and a[0] == "load": load(*a[1:])
    else: print(__doc__); sys.exit(2)
