#!/usr/bin/env python3
"""Writes ITERATIVE.md: how the brain "Iterative 12 (91 rounds)" was trained, stage by stage, read from the files (the curves in
proofs/, the weights file guard/brain-night8-passed.json, the night loop's log out/proof-n16.log), never from memory.
Usage: python3 iterative.py     (the log is untracked: lines from it are copied into the file so the file stands alone)
"""
import json, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
ORDER = ["night1-first", "nights1-2-oldwave", "nights1-2-saturation", "nights1-2-sawmill", "nights1-2-spots", "nights1-3", "nights1-3-economy", "nights1-3-economy-b",
         "nights1-4", "nights1-4-b", "nights1-5", "nights1-6", "nights1-7", "nights1-8", "nights1-8-pass-test"]

def short(s, n=110): s = str(s); return s if len(s) <= n else s[:n - 1] + "…"

def main():
    g = json.load(open(os.path.join(HERE, "guard", "brain-night8-passed.json"))); h = g["history"]
    out = ["# Iterative 12 (91 rounds): how this brain was trained", "",
           "Written by tools/concept-learner/iterative.py from the files: the curves in tools/concept-learner/proofs, the weights file tools/concept-learner/guard/brain-night8-passed.json and the night loop's log. Nothing here is from memory. This brain is the reference and the guards' brain; no run starts from it any more (his word of 24 Nov: train from blank on all nights).", "",
           f"In all: {g['generation']} rounds, {g['games']} games, {g['seconds'] / 3600:.1f} hours of play. 12 hidden units beside the direct weights. Every round: 48 copies of the brain, each with its weights nudged at random, play 3 training seeds (10000 and up) in three kinds of game (towers alone, hero drill, full game), with the wave's size and each monster kind scaled 0.75 to 1.5; the centre then moves toward the best quarter.", "",
           "## The stages", "", "One row per curve file kept. A stage went on from the weights of the stage before (never from blank after round 0).", "",
           "| Curve file | Nights trained | Rounds | Games at its end | Stage (kinds allowed) | Recipe of the nudges | Reward version | Script commits it played (code, content) |", "|---|---|---|---|---|---|---|---|"]
    for b in ORDER:
        p = os.path.join(HERE, "proofs", b + ".json")
        if not os.path.exists(p): continue
        d = json.load(open(p)); r = d.get("recipe") or {}; pts = d["points"]
        rec = "; ".join(x for x in (("fresh weights" if r.get("weights") == "fresh" else None), r.get("nudges"), ("floor: " + r["floor"]) if r.get("floor") else None, ("move: " + r["move"]) if r.get("move") else None,
                                    ("racing: " + short(r["race"], 60)) if r.get("race") else None, ("plays: " + r["plays"]) if r.get("plays") else None) if x) or "the first recipe: no mirrored pairs, no racing, the best copy of all rounds is what plays"
        pins = d.get("pins") or [{"fromRound": pts[0]["round"], "code": r.get("code"), "content": r.get("content")}]
        commits = "; ".join(f"from round {x.get('fromRound')}: {x.get('code')}, {short(x.get('content'), 40)}" for x in pins)
        out.append(f"| {b} | 1 to {d.get('night')} | {pts[0]['round']} to {pts[-1]['round']} | {pts[-1].get('games')} | {r.get('stage')} ({len(r.get('allow') or [])} kinds) | {rec} | {short(r.get('reward'), 60)} | {commits} |")
    out += ["", "Rounds with no curve file kept: 20 to 30 (between night1-first and nights1-2-oldwave) and 76 to 81 (between nights1-4 and nights1-4-b); their rounds are in the weights file's history below.", "",
            "## Training by round, from the weights file's own history", "", "The best copy of the round and the mean copy (points on the training seeds), and the nights held where the file has them.", "",
            "| Round | Best copy | Mean copy | Nights held, best | Nights held, mean | Raced |", "|---|---|---|---|---|---|"]
    for x in h:
        if x["gen"] in (1, 5, 10, 20, 30, 40, 50, 60, 65, 69, 72, 76, 81, 82, 83, 85, 90, 91):
            out.append(f"| {x['gen']} | {x['top']} | {x['mean']} | {round(x['topHeld'], 2) if x.get('topHeld') is not None else ''} | {x.get('meanHeld', '')} | {'yes' if x.get('raced') else 'no'} |")
    out += ["", "## Every lean, widening and return written into the weights file", "",
            "A lean adds a number to the centre of named weights once, by hand, with a reason. A widening puts the nudge size of named weights back to its start, once, because a script changed what an input means; the weights themselves are not touched.", "",
            "| At round | What | Kind | Weights | The script commit or reason |", "|---|---|---|---|---|"]
    for l in g.get("leans") or []:
        w = l.get("weights"); n = len(w) if isinstance(w, list) else w
        names = ", ".join(f"{x['weight'].replace('|', ' reading ')} {x['add']:+}" for x in w) if isinstance(w, list) and w and isinstance(w[0], dict) and "add" in w[0] else ""
        out.append(f"| {l.get('atRound')} | {l['id']} | {short(l.get('kind', 'lean on the centre'), 70)} | {n}{(': ' + names) if names else ''} | {short(l.get('commit') or l.get('why'), 200)} |")
    out += ["", f"Nudge scale in the file: {g.get('nudgeScale')} (1.0 = the recipe's size; a rollback halves it). The starting leans every blank brain also gets are in tools/concept-learner/base.json (\"leanings\"), the masks (which choice reads which inputs) in tools/concept-learner/masks.json.", ""]
    log = os.path.join(HERE, "out", "proof-n16.log")
    if os.path.exists(log):
        out += ["## The night loop's own lines: passes, restarts, rollbacks, widenings", "", "Copied from the loop's log, in order (the log itself is not in git).", ""]
        seen = []
        for l in open(log, errors="replace"):
            l = l.strip()
            if re.search(r"nights: (NIGHT \d+ PASSED|ROLLBACK|restart|restarted|started|loop restarted)|^REJECT|^accept:|^halve:|^widening \"|^lean \"", l) and l not in seen: seen.append(l); out.append("- " + short(l, 260))
        out.append("")
    out += ["## What to keep in mind from it (read off the rows above)", "",
            "- The recipe changed along the way: mirrored pairs and a floor of a third from round 72, racing from somewhere between round 76 and round 81 (the round 76 curve names it, the weights file's history shows it from round 81), the centre is what plays from the night 7 stage on; the small steps (a sixth then a twelfth, the centre moving 30 percent) were tried once at round 91 and their point was rolled back.",
            "- From round 82 on almost no round was kept: nights 5 to 8 were passed by the same weights as the scripts were fixed under them (the pins list of each stage shows the script commits changing while the round number stays).",
            "- Each later stage trained on a different reward version and on different script commits than the stage before; that is the main reason this brain cannot be compared round for round with a brain trained from blank on one commit.", ""]
    open(os.path.join(HERE, "ITERATIVE.md"), "w").write("\n".join(out))
    print(len(out), "lines written")

if __name__ == "__main__": main()
