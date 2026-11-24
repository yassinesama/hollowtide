"""The bot chapter's item "How the weights are searched": one round of training in five small pictures.

Numbers come from the newest curve file's recipe (tools/concept-learner/proofs) and from the round itself (tools/concept-learner/Learn.cs);
the build stops when Learn.cs no longer holds the line a number is read from.
"""
import html
import json
import math
import pathlib
import random
import re

from lesson_findsmash import AMBER, BLUE, CARD, DIM, GREEN, LINE, PURPLE, RED, TXT, WHITE, S, ar, dot, ln, r, t, tip

ROOT = pathlib.Path(__file__).resolve().parents[3]
E = html.escape


def numbers():
    files = [(p, json.loads(p.read_text())) for p in (ROOT / "tools/concept-learner/proofs").glob("*.json")]
    newest = max((x for x in files if x[1].get("points") and isinstance(x[1]["recipe"]["weights"], int)), key=lambda x: x[0].stat().st_mtime)
    rec = newest[1]["recipe"]
    src = (ROOT / "tools/concept-learner/Learn.cs").read_text()

    def read(pattern):
        m = re.search(pattern, src)
        assert m, ("Learn.cs changed, this item reads: " + pattern)
        return m.group(1)
    night1 = next(d for _, d in files if d.get("night") == 1)
    a, b = night1["points"][0], night1["points"][-1]
    kinds = [k.rsplit(" x", 1) for k in rec["kinds"]]
    n = {"file": newest[0].name, "weights": rec["weights"], "pop": rec["population"], "seeds": rec["seedsPerRound"], "kinds": kinds,
         "keep": rec["population"] // int(read(r"elite = Math\.Max\(2, pop / (\d+)\)")), "floor": int(read(r"StartSpread\(\)\.Select\(x => x / (\d+)\)")),
         "new": float(read(r"st\.Mean\[i\] = ([\d.]+) \* m \+")), "secs": (b["seconds"] - a["seconds"]) / (b["round"] - a["round"])}
    n["each"] = n["seeds"] * len(kinds)
    n["games"] = n["pop"] * n["each"]
    return n


def cloud(rnd, cx, cy, width, count):
    return [(cx + rnd.gauss(0, width), cy + rnd.gauss(0, width * 0.7)) for _ in range(count)]


def ring(x, y, w, h, c):
    return f'<ellipse cx="{x}" cy="{y}" rx="{w}" ry="{h}" fill="none" stroke="{c}" stroke-width="1.3" stroke-dasharray="3 2"/>'


def pictures(n):
    rnd = random.Random(4)
    one = ""
    for i in range(5):
        for j in range(19):
            v = rnd.gauss(0, 1)
            one += dot(14 + j * 9.6, 16 + i * 13, 1.4 + min(2.6, abs(v) * 1.4), GREEN if v > 0 else RED)
    one += t(100, 92, "one dot, one number", TXT, 8) + t(100, 104, "green pushes up, red pushes down", TXT, 7.5)
    pts = cloud(rnd, 100, 46, 26, n["pop"] - 2)
    pts = [(min(190, max(10, x)), min(80, max(10, y))) for x, y in pts]
    two = ring(100, 46, 66, 38, DIM) + "".join(dot(x, y, 2.2, BLUE) for x, y in pts) + dot(100, 46, 5, AMBER)
    two += t(100, 99, "orange: the best guess. blue: the copies", TXT, 7.5)
    three = ""
    for i, (kind, weight) in enumerate(n["kinds"]):
        y = 14 + i * 24
        three += t(8, y + 11, kind, WHITE, 7.5, "start")
        for j in range(n["seeds"]):
            three += r(86 + j * 20, y, 15, 15, CARD, GREEN, 2)
        three += t(86 + n["seeds"] * 20 + 6, y + 11, "x" + weight, AMBER if weight != "1" else TXT, 8, "start", 700)
    three += t(100, 100, f'{n["each"]} games, then one score', WHITE, 8, weight=700)
    best = sorted(pts, key=lambda p: math.hypot(p[0] - 132, p[1] - 34))[:n["keep"]]
    cx, cy = sum(p[0] for p in best) / len(best), sum(p[1] for p in best) / len(best)
    four = "".join(dot(x, y, 2.2, GREEN if (x, y) in best else DIM) for x, y in pts) + dot(100, 46, 4, "#7a5a24")
    nx, ny = 100 + n["new"] * (cx - 100), 46 + n["new"] * (cy - 46)
    four += ar(100, 46, nx - 4, ny + 2, AMBER, 1.6) + dot(nx, ny, 5, AMBER) + ring(round(nx), round(ny), 50, 30, AMBER)
    four += t(100, 99, "green: kept. orange moves toward them", TXT, 7.5)
    five = ""
    for i, (x, w, y) in enumerate(((36, 26, 58), (100, 19, 46), (164, 14, 34))):
        five += ring(x, y, w, w * 0.8, AMBER) + dot(x, y, 4, AMBER) + "".join(dot(a, b, 1.6, BLUE) for a, b in cloud(rnd, x, y, w / 2.4, 10))
        if i:
            five += ar(x - 40 + i * 4, y + 9, x - w - 3, y + 3, LINE)
    five += t(36, 99, "round 1", TXT, 7.5) + t(100, 99, "round 2", TXT, 7.5) + t(164, 99, "round 3", TXT, 7.5)
    heavy = [k for k, w in n["kinds"] if w == "2"]
    kind_words = {"together": "the full game"}
    frac = {3: "a third", 2: "half", 4: "a quarter"}[n["floor"]]
    count = "one score" if not heavy else f"{kind_words.get(heavy[0], heavy[0])} counts double"
    secs = n["secs"]
    return [
        (one, f'The brain is a list of {n["weights"]:,} numbers.', "Each number says how much one fact pushes one choice up or down. Training only changes this list, never the rules of the game. Count read from " + n["file"] + "."),
        (two, f'A round makes {n["pop"]} copies, each nudged a little.', f'Every number of a copy is moved at random around the best guess so far. If the guess is 0.90, a copy may hold 0.75 and another 1.10. Not random from nothing. 2 of the {n["pop"]} are not nudged: the best guess itself, and the best copy found so far, which must prove itself again.'),
        (three, f'Each copy plays {n["each"]} games, with no dice on its choices.', f'{len(n["kinds"])} kinds of game, {n["seeds"]} games of each, and {count}. Every copy of the round plays the same {n["seeds"]} starts, so the scores can be compared. The starts are new each round.'),
        (four, f'The best {n["keep"]} are kept, and the guess moves toward their average.', f'The new guess is {n["new"]:.0%} the average of the best {n["keep"]} and {1 - n["new"]:.0%} the old guess, so one lucky round cannot pull it away. Example: old 1.00, average of the best 2.00, new guess {1 + n["new"]:.2f}. The cloud gets as wide as the best {n["keep"]} are spread, mixed with the old width.'),
        (five, f'Repeat: {n["games"]} games a round, about {"a minute" if 50 <= secs <= 70 else f"{secs:.0f} seconds"} on night 1.', f'{n["pop"]} copies times {n["each"]} games is {n["games"]}. Measured on the night 1 run: {secs:.0f} seconds a round; later nights take longer. The cloud tends to narrow, but never below {frac} of its first width, so it keeps trying new things. The drawing shows the idea, not measured widths.'),
    ]


CSS = """
.five { display:grid; grid-template-columns:repeat(5,1fr); gap:10px; } .five .tx { font-size:14px; margin:6px 0 0; } .five > div { min-width:0; } .five .tip { display:block; }
@media (max-width:1000px) { .five { grid-template-columns:repeat(2,1fr); } } @media (max-width:600px) { .five { grid-template-columns:1fr; } }
.notes3 { margin:12px 0 0; } .notes3 > * { display:block; margin:6px 0; } .par[id] { scroll-margin-top:10px; }
"""


def item(number):
    n = numbers()
    cells = "".join(f'<div>{S(d)}<p class="tx">{tip(f"<b>{i}.</b> {E(line)}", E(more))}</p></div>' for i, (d, line, more) in enumerate(pictures(n), 1))
    notes = [
        ("It explores by changing the brain, not by rolling dice on its choices.", "Your words were \"randomness to the brain's response\": that is the other family, where the same brain sometimes picks a choice at random. Researchers call ours searching in parameter space (the brain's numbers) and the other one action space (the choices). Ours: a copy whose number for walls is higher always likes walls more, the whole game long."),
        ("The same brain on the same game always gets the same score, so versions are compared fairly.", "If copy A gets 700 and copy B 650 on the same starts, the difference is the brain, not luck in its choices. tools/concept-learner/same-twice.sh checks it: two trainings with one recipe must end with the same numbers."),
        ("Data engineering twin: a settings search that keeps the top results and tries around them.", f'Run a job with {n["pop"]} settings, keep the fastest {n["keep"]}, take new settings around their average, run again. The method has a name: the cross-entropy method.'),
    ]
    return (f'<div class="par" id="bot-search"><span class="q"><span class="num">{number}</span>How the weights are searched</span><div class="five">{cells}</div>'
            f'<div class="notes3">{"".join(tip(E(a), E(b)) for a, b in notes)}</div></div>')
