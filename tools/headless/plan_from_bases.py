"""His saved abbey bases (content/his-bases/n1..n7) turned into one base plan for the plan bot (tools/headless/PlanBot.cs).

21 Nov (bots, his ask "bots that play the game well enough"): night 1's base first, then what each later night added (new buildings,
tower upgrades, new or stronger wall lines). His belts were not saved, so the links are guessed: each tower is fed by the nearest free
camp within 15 m (a new camp beside it otherwise is not invented: the search adds those), a camp near a sawmill goes into it and the
sawmill into the fire, every other camp and every mine into the fire. Makers needing a chain (mason, combiner, forge...) are left out.
What the map already has at the start (prebuilt) is left out.

    python3 -I tools/headless/plan_from_bases.py [last night, default 7] > plan.json
"""
import json
import math
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOWERS = {"arrow_tower", "volley_tower", "ballista_mast", "catapult", "tesla_tower"}
KEEP = {"lumber_camp", "sawmill", "mine"}
STEP_UP = ["palisade", "plank", "stone", "reinforced"]


def key(kind, x, y):
    return (kind, round(x * 2), round(y * 2))


def wall_lines(pieces):
    """One-tile pieces merged into straight lines of one kind; a gate's pieces make their own line with a gate in its middle."""
    by = {}
    for p in pieces:
        kind = p["kind"]
        gate = kind.startswith("gate")
        base = "palisade" if kind == "gate" else kind[5:] if gate else kind
        (ax, ay), (bx, by_) = p["from"], p["to"]
        if (ax, ay) > (bx, by_):
            ax, ay, bx, by_ = bx, by_, ax, ay
        by.setdefault((base, gate, "v" if ax == bx else "h"), []).append((ax, ay, bx, by_))
    lines = []
    for (base, gate, d), segs in sorted(by.items()):
        segs.sort(key=lambda s: (s[0], s[1]) if d == "v" else (s[1], s[0]))
        cur = None
        for s in segs:
            if cur and cur[2] == s[0] and cur[3] == s[1] and (cur[0] == s[0] if d == "v" else cur[1] == s[1]):
                cur = (cur[0], cur[1], s[2], s[3])
            else:
                if cur:
                    lines.append((base, gate, cur))
                cur = s
        if cur:
            lines.append((base, gate, cur))
    return lines


def main():
    last = int(sys.argv[1]) if len(sys.argv) > 1 else 7
    m = json.load(open(os.path.join(ROOT, "content", "maps", "abbey.json")))
    pre = {key(b["kind"], *b["pos"]) for b in m["prebuilt"]["buildings"]}
    pre_walls = {(w["from"][0], w["from"][1], w["to"][0], w["to"][1]) for w in m["prebuilt"]["walls"]}
    moves, have, wall_kind = [], {}, {}
    camps_free, n = [], 0

    def new_id(prefix):
        nonlocal n
        n += 1
        return f"{prefix}{n}"

    prev_levels = {}
    for night in range(1, last + 1):
        base = json.load(open(os.path.join(ROOT, "content", "his-bases", f"n{night}.json")))
        added = []
        for o in base["others"]:
            k = key(o["kind"], o["x"], o["y"])
            if o["kind"] in KEEP and k not in have and k not in pre:
                added.append(o)
        for o in sorted(added, key=lambda o: ["lumber_camp", "mine", "sawmill"].index(o["kind"])):
            i = new_id({"lumber_camp": "camp", "mine": "mine", "sawmill": "saw"}[o["kind"]])
            have[key(o["kind"], o["x"], o["y"])] = i
        towers, ups = [], []
        for t in base["towers"]:
            if "near" in t:
                continue  # an added tower of the extended bases (nights 8 to 12) has no spot of his
            k = key(t["kind"], t["x"], t["y"])
            if k in pre:
                continue
            if k not in have:
                i = new_id("tower")
                have[k] = i
                towers.append((i, t))
            for _ in range(t["level"] - prev_levels.get(k, 0)):
                ups.append({"do": "upgrade", "of": have[k]})
            prev_levels[k] = max(t["level"], prev_levels.get(k, 0))
        # each camp is linked the moment it is planned: to the tower it feeds (nearest within 15 m), a sawmill within 6 m, or the fire.
        # Economy first (camps into the fire or a sawmill, mines), then wood towers with their camp, then plank towers.
        saws = [(have[key(o["kind"], o["x"], o["y"])], o) for o in added if o["kind"] == "sawmill"]
        econ, feeds = [], []
        for o in added:
            if o["kind"] == "sawmill":
                continue
            i = have[key(o["kind"], o["x"], o["y"])]
            b_ = {"do": "build", "id": i, "kind": o["kind"], "x": o["x"], "y": o["y"], "rot": o.get("rot", 0)}
            if o["kind"] == "mine":
                econ.append([b_, {"do": "link", "from": i, "to": "fire"}])
                continue
            fed = [(ti, t) for ti, t in towers if not t.get("_fed") and math.hypot(o["x"] - t["x"], o["y"] - t["y"]) <= 15]
            if fed:
                ti, t = min(fed, key=lambda f: math.hypot(o["x"] - f[1]["x"], o["y"] - f[1]["y"]))
                t["_fed"] = True
                planks = t["kind"] != "arrow_tower"
                feeds.append((planks, [b_, {"do": "build", "id": ti, "kind": t["kind"], "x": t["x"], "y": t["y"], "rot": t.get("rot", 0)}, {"do": "link", "from": i, "to": ti}]))
                continue
            near = [(si, so) for si, so in saws if math.hypot(so["x"] - o["x"], so["y"] - o["y"]) <= 6]
            grp = [b_]
            if near:
                si, so = near[0]
                if not so.get("_built"):
                    so["_built"] = True
                    grp += [{"do": "build", "id": si, "kind": "sawmill", "x": so["x"], "y": so["y"], "rot": so.get("rot", 0)}, {"do": "link", "from": si, "to": "fire"}]
                grp.append({"do": "link", "from": i, "to": si})
            else:
                grp.append({"do": "link", "from": i, "to": "fire"})
            econ.append(grp)
        for g in econ:
            moves.extend(g)
        for planks, g in sorted(feeds, key=lambda f: f[0]):
            moves.extend(g)
        for ti, t in towers:
            if not t.get("_fed"):
                moves.append({"do": "build", "id": ti, "kind": t["kind"], "x": t["x"], "y": t["y"], "rot": t.get("rot", 0)})
        moves.extend(ups)
        for kind, gate, (ax, ay, bx, by) in wall_lines(base["walls"]):
            if (ax, ay, bx, by) in pre_walls:
                continue
            w = {"do": "wall", "kind": kind, "a": [ax, ay], "b": [bx, by]}
            old = wall_kind.get((ax, ay, bx, by))
            if old == kind:
                continue
            steps = STEP_UP[STEP_UP.index(old) + 1: STEP_UP.index(kind) + 1] if old in STEP_UP and kind in STEP_UP else [kind]
            for s in steps:
                moves.append(dict(w, kind=s))
            if gate and old is None:
                moves[-1]["gate"] = True
            wall_kind[(ax, ay, bx, by)] = kind
    print(json.dumps({"name": f"his-bases-n1-n{last}", "moves": moves}, indent=1))


if __name__ == "__main__":
    main()
