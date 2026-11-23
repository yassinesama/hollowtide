"""His bot concepts page (23 Nov, card concepts-page): one dark page, one row per concept of a plan bot.

    python3 -I tools/headless/concepts_page.py <data.json> <page.html>
The data is what make bots-concepts JSON=<file> writes (plan-concepts --json): per concept what it is, how often it acted, the nights
held with it switched off, what it earned (ConceptCredit: kills, damage dealt and taken, health mended, what it spent) and a few of its
decisions in the first game. make bots-concepts-page runs both. Uses docs/review.css and review.js for the tooltips (the page sits in docs/).
"""
import html
import json
import sys

# How each concept is made: its function in tools/headless/PlanBot.cs and when the loop runs it (plain words, for the tooltips).
HOW = {
    "rebuild": ("RebuildWrecks and ReplaceLost", "every second by day, before any new building: a wreck is rebuilt first; every 5 s a lost tower or junction is placed again"),
    "repair": ("Repair", "every 5 s by day and dusk: the most hurt thing under 60 percent is mended whole; the hero walks to a far one"),
    "upgrade": ("Upgrade, and the plan's upgrade moves", "every 5 s by day: spare planks while a move waits, spare wood once the plan is done"),
    "grow": ("Grow", "every 5 s by day once the plan is done, and from the plan's growFrom day"),
    "spare": ("Spare", "every 10 s by day while the plan runs and 300 wood or more lie in the pile"),
    "counter": ("Counter, and CounterFocus", "on each tower the plan builds, and on each ballista's aim every 5 s"),
    "aim": ("Aim", "every 5 s: each new tower of ours gets its aim"),
    "stone": ("Stone", "every 3 s by day, from the day before wood burners come"),
    "stonearrows": ("StoneArrows", "every 3 s by day, from the day before wood burners come"),
    "junctions": ("Junctions", "on each belt the plan lays into something already fed"),
    "overflow": ("End and Overflow", "on each belt the plan lays into the overflow junction"),
    "belts": ("Belts", "every 5 s: stuck camps and hungry towers"),
    "camps": ("Camps", "on each lumber camp the plan builds"),
    "depot": ("Depot", "inside Belts, every 10 s by day with 150 wood in the pile"),
    "sight": ("Sight, and Blind on every new tower", "every 5 s, and before each tower is placed"),
    "offroad": ("OffTheRoad", "at dusk when the hero goes to stand, and when he walks to a repair"),
}
COLS = [  # key, head, tip, colour
    ("lost", "nights lost", "Nights held with this concept switched off, against the full bot, over the same seeds. Example: 36 held, 12 without it: 24 lost.", "#e0524d"),
    ("acts", "acts", "How many times it did something over these games (each action logged under its name).", "#8aa0b8"),
    ("kills", "kills", "Monsters killed by the buildings this concept made or changed. A tower both placed by the plan and upgraded counts half to each.", "#e8a33d"),
    ("dealt", "damage dealt", "Damage those buildings dealt to monsters, shared the same way.", "#d9783a"),
    ("taken", "damage taken", "Damage those buildings and walls took for the base: hits that did not land on the fire.", "#6f8fd6"),
    ("mended", "health mended", "Hit points of our buildings and walls this concept mended by day.", "#2fa35a"),
    ("spent", "spent", "Wood, planks and stone this concept's own function paid from the pile.", "#a08060"),
]
ROWS_EXTRA = {"plan": "The plan's own moves (not a concept): the buildings and walls it lays as written.", "start": "The start set (not a concept): the buildings the map gives at the start."}


def esc(s):
    return html.escape(str(s), quote=True)


def tip(shown, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{shown}<span class="pop">{pop}</span></span>'


def num(v):
    return f"{v:,.0f}".replace(",", " ")


def bar(v, top, colour):
    w = 0 if top <= 0 else max(2, round(100 * v / top)) if v > 0 else 0
    return f'<span class="bar"><span style="width:{w}%;background:{colour}"></span></span>'


def main():
    d = json.load(open(sys.argv[1]))
    rows = []
    for c in d["concepts"]:
        cr = c["credit"]
        spent = cr.get("wood", 0) + cr.get("planks", 0) + cr.get("stone", 0)
        known = c.get("known", True)
        lost = d["held"] - c["heldWithout"] if known and "heldWithout" in c else None
        rows.append(dict(name=c["name"], what=c["what"], known=known, lost=lost, acts=c.get("acts", 0), kills=cr["kills"], dealt=cr["dealt"], taken=cr["taken"],
                         mended=cr["mended"], spent=spent, cr=cr, test=c.get("test", ""), examples=c.get("examples", []), worst=c.get("worstWithout")))
    for k, what in ROWS_EXTRA.items():
        cr = d[k]
        rows.append(dict(name=k, what=what, known=None, lost=None, acts=None, kills=cr["kills"], dealt=cr["dealt"], taken=cr["taken"], mended=cr["mended"],
                         spent=cr.get("wood", 0) + cr.get("planks", 0) + cr.get("stone", 0), cr=cr, test="", examples=[], worst=None))
    tops = {k: max([r[k] or 0 for r in rows] + [0]) for k, *_ in COLS}

    out = []
    for r in rows:
        name = r["name"]
        if r["known"] is None:
            label = tip(f'<b class="extra">{esc(name)}</b>', esc(r["what"]))
        else:
            fn, when = HOW.get(name, ("", ""))
            label = tip(f'<b>{esc(name)}</b>', f'<b>{esc(name)}</b>: {esc(r["what"])}.<br><br><b>How it is made</b>: the function {esc(fn)} in the plan bot; it runs {esc(when)}.'
                        + (f'<br><br><b>Its test</b>: {esc(r["test"])}.' if r["test"] else ""))
        cells = []
        for k, head, _, colour in COLS:
            v = r[k]
            if r["known"] is False:
                cells.append('<td class="off">this bot does not know it</td>' if k == "lost" else '<td class="off"></td>')
                continue
            if v is None:
                cells.append('<td class="dim">.</td>')
                continue
            if k == "lost":
                pop = f'{d["held"]} nights held with it, {d["held"] - v} without it (worst seed {r["worst"]}), over {d["seeds"]} seeds of nights 1 to {d["nights"]}.'
                shown = f'<b>{v}</b>' if v != 0 else '0'
            elif k == "acts":
                ex = "".join(f"<br>{esc(e)}" for e in r["examples"])
                pop = f'{num(v)} actions over the {d["seeds"]} games.' + (f'<br><br><b>Its first decisions in game 1</b>:{ex}' if ex else '<br><br>No decision in game 1.')
                shown = num(v)
            elif k == "spent":
                cr = r["cr"]
                pop = f'wood {num(cr.get("wood", 0))}, planks {num(cr.get("planks", 0))}, stone {num(cr.get("stone", 0))} over the {d["seeds"]} games.'
                shown = num(v)
            else:
                pop = f'{num(v)} over the {d["seeds"]} games, {num(v / max(1, d["seeds"]))} a game.'
                shown = num(v)
            cls = "right" if k in ("mended", "spent") else ""
            cells.append(f'<td>{tip(f"<span class=n>{shown}</span>{bar(max(0, v), tops[k], colour)}", pop, cls)}</td>')
        out.append(f'<tr class="{"extrarow" if r["known"] is None else ""}"><td class="name">{label}</td>{"".join(cells)}</tr>')

    heads = "".join(f'<th>{tip(esc(h), esc(t), "right" if k in ("mended", "spent") else "")}</th>' for k, h, t, _ in COLS)
    seeds = " ".join(f'<span class="seed">{n}</span>' for n in d["heldBySeed"])
    page = f"""<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Bot concepts</title><link rel="stylesheet" href="review.css"><style>
body {{ background:#14171c; color:#e6e8eb; font:15px/1.4 -apple-system, Helvetica, Arial, sans-serif; margin:18px; }}
h1 {{ font-size:22px; margin:0 0 6px; }} .sub {{ color:#9aa4b0; margin-bottom:14px; }}
.big {{ font-size:28px; font-weight:800; color:#2fa35a; }} .seed {{ display:inline-block; min-width:22px; text-align:center; background:#2d343d; border-radius:6px; margin:0 2px; font-weight:700; }}
table {{ border-collapse:collapse; width:100%; max-width:1100px; }} th {{ text-align:left; font-size:13px; color:#9aa4b0; padding:6px 6px; border-bottom:1px solid #2d343d; }}
td {{ padding:5px 6px; border-bottom:1px solid #20252c; vertical-align:middle; }} td.name b {{ font-size:15px; }}
.n {{ display:inline-block; min-width:44px; font-variant-numeric:tabular-nums; }} .bar {{ display:inline-block; width:70px; height:8px; background:#20252c; border-radius:4px; vertical-align:middle; margin-left:4px; }}
.bar > span {{ display:block; height:8px; border-radius:4px; }} td.off {{ color:#6b7480; font-size:13px; }} td.dim {{ color:#3b434d; }}
.extra {{ color:#9aa4b0; }} tr.extrarow td {{ background:#181c22; }}
@media (max-width:700px) {{ .bar {{ width:36px; }} .n {{ min-width:30px; }} body {{ margin:8px; font-size:14px; }} th, td {{ padding:4px 3px; }} }}
</style></head><body>
<h1>What each concept of the {esc(d["bot"])} bot is worth</h1>
<div class="sub">{tip("abbey", "Today's abbey map, as of this run.")}, {d["seeds"]} seeds, nights 1 to {d["nights"]}: held <span class="big">{d["held"]}</span> nights {tip(seeds, "Nights held on each seed, in seed order.")}</div>
<table><tr><th>concept</th>{heads}</tr>{"".join(out)}</table>
<p class="sub">Hover or tap any word or number for what it means and the numbers behind it. Credit: each building is credited to the concepts that placed or changed it.</p>
<script src="review.js"></script></body></html>"""
    for bad in ("—", "–"):
        assert bad not in page, "a long dash slipped in"
    open(sys.argv[2], "w").write(page)
    print(sys.argv[2])


if __name__ == "__main__":
    main()
