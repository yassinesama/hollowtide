#!/usr/bin/env python3
"""What caused a drop (his order of 24 Nov: "let's analyse the cause of a reduction in points"; design's four tests).

Usage: python3 drop.py <label> <night> <stage> <hidden> <commit> <good weights file> <bad weights file> <curve file> <good round> <bad round> [masks file]
  label: <shape tag>-d<draw>-<bad round>, the name of the result out/shapes-drops/<label>.json (export.py puts it in the page's file).
Everything is played on the 8 test seeds (out/wide-seeds) in both settings, on the run's own commit, each test point a turn of the lock.
 (a) STEP TEST: the brains 0, 25, 50, 75, 100 percent of the way from the good centre to the bad one. A smooth slide = many small wrong
     steps; most of the fall in the first quarter = the step is too big; a middle better than both ends = overshoot.
 (b) NOISE TEST: from the good centre, 8 random steps at the run's nudge size (the good file's own spreads), at half and at a quarter:
     how far nights and points move by luck alone.
 (c) TERMS: the points by term of the two measured points of the curve, the difference, largest first, per kind of game.
 (d) THE GAME: both brains on seed 1, full game, night by night (what stood, wood, towers fed), and the first night that differs.
The verdict is worked out from (a) and (b) by the rules printed with it; (c) and (d) are beside it for the reader.
"""
import json, os, random, re, subprocess, sys
from judge import facts, points

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "out")

def play(pin, commit, state_obj, tag, night, stage, hidden, masks):
    """One test point of a weights object on the test seeds; gives judge.facts of it."""
    name = f"droptest-{tag}"; json.dump(state_obj, open(os.path.join(OUT, name + ".json"), "w"))
    curve = os.path.join(HERE, "proofs", name + ".json")
    if os.path.exists(curve): os.remove(curve)
    seeds = open(os.path.join(OUT, "wide-seeds")).read().strip()
    cmd = ["bash", os.path.join(HERE, "pinned.sh"), pin, "proof-point", "--name", name, "--night", str(night), "--state", name, "--file", name, "--stage", str(stage),
           "--camp-cap", "0", "--hidden", str(hidden), "--fresh", "no", "--seeds", seeds] + (["--masks", masks] if masks else [])
    r = subprocess.run(cmd, env={**os.environ, "COMMIT": commit}, capture_output=True, text=True)
    if not os.path.exists(curve): raise SystemExit(f"the test point {tag} did not play: {r.stdout[-400:]} {r.stderr[-400:]}")
    f = facts(points(curve)[-1], night); os.remove(curve); os.remove(os.path.join(OUT, name + ".json"))
    return {"nightsHeld": f["nights"], "points": f["score"], "fullGameHeldByNight": f["together"]["byNight"], "towersAloneHeldByNight": f["base"]["byNight"],
            "fullGameFallsOn": round(f["together"]["fallsOn"], 2), "towersAloneFallsOn": round(f["base"]["fallsOn"], 2), "wallPiecesLost": round(f["walls"], 1), "errorGames": f["err"]}

def with_centre(frame, mean):
    d = dict(frame); d["mean"] = mean; d["bestPolicy"] = mean; return d

def nights_lines(pin, commit, state_obj, tag, night, stage, hidden, masks, seed="1"):
    name = f"droptest-{tag}"; json.dump(state_obj, open(os.path.join(OUT, name + ".json"), "w"))
    cmd = ["bash", os.path.join(HERE, "pinned.sh"), pin, "eval", "--seeds", str(seed), "--nights", str(night), "--hero", "fight", "--record", "no", "--state", name, "--stage", str(stage),
           "--camp-cap", "0", "--hidden", str(hidden)] + (["--masks", masks] if masks else [])
    r = subprocess.run(cmd, env={**os.environ, "COMMIT": commit}, capture_output=True, text=True); os.remove(os.path.join(OUT, name + ".json"))
    return [l.strip() for l in r.stdout.splitlines() if re.match(r"\s+night \d+:", l) or re.match(r"\s+seed \d+:", l)]

def main(label, night, stage, hidden, commit, good_file, bad_file, curve, good_round, bad_round, masks=None):
    night, good_round, bad_round = int(night), int(good_round), int(bad_round)
    good, bad = json.load(open(good_file)), json.load(open(bad_file)); pin = "droptest"
    os.makedirs(os.path.join(OUT, "shapes-drops"), exist_ok=True); res_path = os.path.join(OUT, "shapes-drops", label + ".json")
    done = json.load(open(res_path)) if os.path.exists(res_path) else {}   # a run that was stopped goes on: the parts already played are kept
    res = {"label": label, "goodRound": good_round, "badRound": bad["generation"], "measuredBadRound": bad_round, "commit": commit, "night": night,
           "note": None if bad["generation"] == bad_round else f"the weights kept of the bad side are those of round {bad['generation']}, not of the measured point at round {bad_round} (that round's file was not kept)"}
    def save(): json.dump(res, open(res_path, "w"), indent=1)
    keys = list(good["mean"].keys())
    # (a) the step test
    res["stepTest"] = done.get("stepTest", []) if len(done.get("stepTest", [])) == 5 else []
    for pct in (() if res["stepTest"] else (0, 25, 50, 75, 100)):
        m = {k: good["mean"][k] + (bad["mean"].get(k, good["mean"][k]) - good["mean"][k]) * pct / 100 for k in keys}
        res["stepTest"].append({"percent": pct, **play(pin, commit, with_centre(good, m), f"step{pct}", night, stage, hidden, masks)}); save()
    # (b) the noise test
    res["noiseTest"] = list(done.get("noiseTest", []))
    for scale in (1.0, 0.5, 0.25):
        if any(x["stepSize"] == scale for x in res["noiseTest"]): continue
        rng = random.Random(20261124 + int(scale * 100)); got = []   # each size has its own draws, so a size played later does not depend on the ones before
        for i in range(8):
            # only the weights the run itself searches: open in the good file and present in the bad one (a shape with no hidden layer has no hidden weights)
            m = {k: good["mean"][k] + (rng.gauss(0, 1) * good["spread"].get(k, 0) * scale if good["spread"].get(k, 0) > 0 and k in bad["mean"] else 0) for k in keys}
            got.append(play(pin, commit, with_centre(good, m), f"noise{scale}-{i}", night, stage, hidden, masks))
        res["noiseTest"].append({"stepSize": scale, "nightsHeld": [g["nightsHeld"] for g in got], "points": [g["points"] for g in got]}); save()
    # (c) the terms that moved between the two measured points
    pts = {p["round"]: p for p in points(curve)}
    if good_round in pts and bad_round in pts:
        res["terms"] = {}
        for kind in ("base", "hero", "together"):
            a, b = pts[good_round]["terms"].get(kind, {}), pts[bad_round]["terms"].get(kind, {})
            res["terms"][kind] = sorted(({"term": t, "good": a.get(t, 0), "bad": b.get(t, 0), "moved": round(b.get(t, 0) - a.get(t, 0), 1)} for t in set(a) | set(b)), key=lambda x: -abs(x["moved"]))
        res["termsNote"] = "per test game, summed over its nights; the curve does not keep the terms night by night"
    # (d) the game itself, seed 1, full game, night by night
    # the seed whose full game lost the most nights between the two measured points (seed 1 showed nothing on the old drop: both brains held there)
    seeds = [x for part in open(os.path.join(OUT, "wide-seeds")).read().strip().split(",") for x in ([part] if "-" not in part else [str(i) for i in range(int(part.split("-")[0]), int(part.split("-")[1]) + 1)])]
    worst = "1"
    if good_round in pts and bad_round in pts:
        fa, fb = pts[good_round]["held"]["together"], pts[bad_round]["held"]["together"]
        lost = [(min(a, night + 1) - min(b, night + 1), sd) for a, b, sd in zip(fa, fb, seeds)]
        if lost and max(lost)[0] > 0: worst = max(lost)[1]
    g, b = (nights_lines(pin, commit, with_centre(good, x["mean"]), w, night, stage, hidden, masks, worst) for x, w in ((good, "good"), (bad, "bad")))
    diff = next((i for i, (x, y) in enumerate(zip(g, b)) if re.sub(r"reward [\d.-]+", "", x) != re.sub(r"reward [\d.-]+", "", y)), None)
    res["game"] = {"seed": int(worst), "why": "the test seed whose full game lost the most nights between the two points", "good": g, "bad": b, "firstLineThatDiffers": None if diff is None else {"good": g[diff], "bad": b[diff]}}
    # the verdict, by rule
    s = res["stepTest"]; n0, n100 = s[0]["nightsHeld"], s[-1]["nightsHeld"]; fall = n0 - n100
    luck = res["noiseTest"][0]; lucky_drop = sum(n0 - x for x in luck["nightsHeld"]) / 8; worst = n0 - min(luck["nightsHeld"])
    mid_best = max(x["nightsHeld"] for x in s[1:-1])
    if fall <= 0: verdict = "no drop on the slide: the bad point's fall is not in these weights (noise of the test, or the kept file is of another round)"
    elif mid_best > max(n0, n100): verdict = "overshoot: a brain between the two is better than both ends"
    elif (n0 - s[1]["nightsHeld"]) >= 0.6 * fall: verdict = "step too big: most of the fall is in the first quarter of the way"
    else: verdict = "many small wrong steps: the slide is smooth"
    res["verdict"] = {"byRule": verdict, "fallOnTheSlide": fall, "aRandomStepAtFullSizeLosesOnAverage": round(lucky_drop, 1), "theWorstOfEightLoses": worst,
                      "rules": "no fall on the slide = not in the weights; a middle better than both ends = overshoot; 60 percent or more of the fall in the first quarter = step too big; else many small wrong steps. Beside it: what one random step at the run's own nudge size loses (if that alone is as large as the fall, luck explains it and the nudge is too large for this spot).",
                      "luckExplainsIt": worst >= fall and fall > 0}
    save(); find = subprocess.run(f'find "{OUT}/proof-src/{pin}" -type l -delete; find "{OUT}/proof-src/{pin}" -delete', shell=True)
    print(json.dumps(res["verdict"], indent=1)); print("step test:", [(x["percent"], x["nightsHeld"], x["points"]) for x in s]); print("noise:", [(x["stepSize"], x["nightsHeld"]) for x in res["noiseTest"]])

if __name__ == "__main__":
    if len(sys.argv) < 11: print(__doc__); sys.exit(2)
    main(*sys.argv[1:])
