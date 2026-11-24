#!/usr/bin/env python3
"""His question of 24 Nov on wall pieces: "losing wall pieces is actually ok. But it should be avoided because it leads to losing the
game right. But it is also impossible to not lose any I believe. So how can we weight that correctly?" MEASURED here, nothing changed.

Usage: python3 walls.py [rows file, default out/wall-rows.jsonl]     (rows: one per game and night, written by the mode night-rows)
What it prints, with the count behind every number:
 1. how often pieces are lost, and how often nothing comes through when they are;
 2. the share of nights lost (this night; the next) by how many pieces fell, by the monsters let in, by the seconds the road stood open,
    by the price of the pieces lost;
 3. a fit of "this night is lost" and "the next night is lost" on those numbers together (each on a log scale, with the night's number
    beside them so a later night being harder is not counted for the walls): the weight of each, its noise from drawing the GAMES again
    300 times, and how much worse the fit gets when one of them is left out ("adds nothing" = no worse);
 4. where today's term (60 a piece, capped at 3 pieces a night) disagrees with what was measured.
"""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
NAMES = [("walls_lost", "pieces lost"), ("bot_LostWood", "price of the pieces lost, in wood"), ("bot_RoadOpen", "seconds a way in stood open"),
         ("bot_RoadClear", "seconds the monsters' own road met no wall"), ("bot_LetIn", "monsters let in over fallen pieces")]

def fit(X, y, ridge=1e-2, steps=60):
    w = np.zeros(X.shape[1])
    for _ in range(steps):
        p = 1 / (1 + np.exp(-np.clip(X @ w, -30, 30))); g = X.T @ (p - y) + ridge * w
        H = (X * (p * (1 - p))[:, None]).T @ X + ridge * np.eye(X.shape[1]); w -= np.linalg.solve(H, g)
    p = 1 / (1 + np.exp(-np.clip(X @ w, -30, 30))); ll = float(np.sum(y * np.log(p + 1e-12) + (1 - y) * np.log(1 - p + 1e-12)))
    return w, ll

def design(rows, cols):
    X = np.array([[math.log1p(r.get(c, 0) or 0) for c in cols] + [r["night"]] for r in rows], float)
    mu, sd = X.mean(0), X.std(0); sd[sd == 0] = 1
    return np.hstack([(X - mu) / sd, np.ones((len(rows), 1))])

def rate(rows, key, cuts, y):
    out = []
    for lo, hi, word in cuts:
        sel = [r for r in rows if lo <= (r.get(key, 0) or 0) <= hi]
        if sel: out.append(f"{word}: {100 * sum(y(r) for r in sel) / len(sel):.0f}% of {len(sel)}")
    return "; ".join(out)

def main(path):
    rows = [json.loads(l) for l in open(path)]
    games = sorted({(r["brain"], r["setting"], r["seed"]) for r in rows})
    lost_now = lambda r: 1 if r["falls_on"] == r["night"] else 0
    held = [r for r in rows if r["falls_on"] != r["night"]]            # nights that were held: is the NEXT one lost?
    lost_next = lambda r: 1 if r["falls_on"] == r["night"] + 1 else 0
    print(f"wall pieces, measured: {len(rows)} nights of {len(games)} games ({len({g[0] for g in games})} brains, both settings; {sum(map(lost_now, rows))} nights lost, {len(held)} held, {sum(map(lost_next, held))} of them with the next night lost)")
    for b in sorted({g[0] for g in games}): print(f"  {b}: {sum(1 for g in games if g[0] == b)} games, {sum(1 for r in rows if r['brain'] == b)} nights")
    hit = [r for r in rows if r["walls_lost"] > 0]; quiet = [r for r in hit if (r.get("bot_LetIn", 0) or 0) == 0 and r["core_damage"] == 0]
    print(f"1. pieces are lost on {len(hit)} of {len(rows)} nights ({100 * len(hit) / len(rows):.0f}%); on {len(quiet)} of those ({100 * len(quiet) / max(1, len(hit)):.0f}%) no monster came through and the fire took nothing; of the nights with pieces lost {100 * sum(map(lost_now, hit)) / max(1, len(hit)):.0f}% are lost, of the nights with none {100 * sum(map(lost_now, [r for r in rows if r['walls_lost'] == 0])) / max(1, len(rows) - len(hit)):.0f}%")
    print("2. nights LOST, by:")
    cuts = {"walls_lost": [(0, 0, "none"), (1, 3, "1 to 3"), (4, 9, "4 to 9"), (10, 9999, "10 or more")],
            "bot_LetIn": [(0, 0, "none"), (1, 9, "1 to 9"), (10, 49, "10 to 49"), (50, 9999, "50 or more")],
            "bot_RoadOpen": [(0, 0, "never"), (1, 30, "up to 30 s"), (31, 9999, "longer")],
            "bot_RoadClear": [(0, 0, "never"), (1, 30, "up to 30 s"), (31, 9999, "longer")],
            "bot_LostWood": [(0, 0, "nothing"), (0.01, 50, "up to 50 wood"), (50.01, 200, "50 to 200"), (200.01, 1e9, "more")]}
    for c, word in NAMES:
        print(f"   {word}: this night: {rate(rows, c, cuts[c], lost_now)}"); print(f"   {' ' * len(word)}  the next night (after a night held): {rate(held, c, cuts[c], lost_next)}")
    cols = [c for c, _ in NAMES]; rng = np.random.default_rng(20261124)
    for title, data, y in (("this night is lost", rows, lost_now), ("the next night is lost (after a night held)", held, lost_next)):
        Y = np.array([y(r) for r in data], float); X = design(data, cols); w, ll = fit(X, Y)
        gid = [(r["brain"], r["setting"], r["seed"]) for r in data]; ug = sorted(set(gid)); idx = {g: [i for i, x in enumerate(gid) if x == g] for g in ug}; boots = []
        for _ in range(300):
            pick = [i for g in rng.choice(len(ug), len(ug)) for i in idx[ug[g]]]
            if 0 < Y[pick].sum() < len(pick): boots.append(fit(X[pick], Y[pick])[0])
        sd = np.std(np.array(boots), 0) if boots else np.zeros_like(w)
        print(f"3. fit: {title}: {len(data)} nights, {int(Y.sum())} lost; weights for one standard step of each number (plus = more of it goes with losing), with the noise over games:")
        for i, (c, word) in enumerate(NAMES):
            keep = [j for j in range(X.shape[1]) if j != i]; _, ll0 = fit(X[:, keep], Y)
            sure = "clear" if abs(w[i]) > 2 * sd[i] else "inside the noise"
            print(f"   {word}: {w[i]:+.2f} (noise {sd[i]:.2f}: {sure}); left out, the fit gets {ll - ll0:.1f} worse" + (" : ADDS NOTHING once the others are in" if ll - ll0 < 2 else ""))
        print(f"   the night's own number: {w[len(cols)]:+.2f} (noise {sd[len(cols)]:.2f})")
    term = lambda r: 60 * min(3, r["walls_lost"])
    full = [r for r in rows if r["walls_lost"] >= 3]; harmless = [r for r in full if (r.get("bot_LetIn", 0) or 0) == 0 and r["core_damage"] == 0 and not lost_now(r) and not (r["falls_on"] == r["night"] + 1)]
    small = [r for r in rows if 0 < r["walls_lost"] < 3]; small_bad = [r for r in small if (r.get("bot_LetIn", 0) or 0) > 0]
    capped = [r for r in rows if r["walls_lost"] > 3]
    print(f"4. today's term (60 a piece, at most 3 pieces a night = 180): it takes its full 180 on {len(full)} nights; on {len(harmless)} of them ({100 * len(harmless) / max(1, len(full)):.0f}%) nothing came through, the fire took nothing and neither that night nor the next was lost")
    print(f"   it takes 60 or 120 on {len(small)} nights; on {len(small_bad)} of them ({100 * len(small_bad) / max(1, len(small)):.0f}%) monsters did come through")
    print(f"   beyond 3 pieces it sees nothing: {len(capped)} nights lost more than 3 pieces (up to {max(r['walls_lost'] for r in rows)}); among them the night is lost in {100 * sum(map(lost_now, capped)) / max(1, len(capped)):.0f}%, against {100 * sum(map(lost_now, [r for r in rows if r['walls_lost'] == 3])) / max(1, sum(1 for r in rows if r['walls_lost'] == 3)):.0f}% at exactly 3")

if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "out", "wall-rows.jsonl"))
