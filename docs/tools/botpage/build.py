#!/usr/bin/env python3
"""Build docs/bot-training.html: how each night gets designed, trained and tested without Yassine, and how the brain works.

Usage: build.py [<output html>]
One static dark page in the visual-review-page style (styles from ~/.claude/skills/visual-review-page/template.html).
Facts: docs/DESIGN.md entries of 23 Nov 2026; tools/concept-learner (the network, the reward, stages.json); the concept
learner's reports of that day. The night ladder below is shift-game-design's proposal except night 1, which he decided.
"""
import base64
import functools
import html
import json
import pathlib
import subprocess
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = pathlib.Path.home() / ".claude/skills/visual-review-page/template.html"

import reward
from brain import brain_section, describe, out_words, reward_band
from kit import BUILDINGS, DARK_ON, DONE, ECON, FACTS, NET, SCRIPT, STOP, TEST, TRAIN, VERD, WAVE, YOU, chip, chips, tip

CSS_EXTRA = """
.wide { background:#1c2128; border-radius:10px; padding:10px 14px; } svg.pic { width:100%; display:block; }
.sw { display:inline-block; width:12px; height:12px; border-radius:3px; margin-right:7px; vertical-align:-1px; }
.cols { display:grid; grid-template-columns:1fr 1fr; gap:12px; } .col2 { background:#1c2128; border-radius:10px; padding:10px 14px; }
.col2 h4 { margin:0 0 6px; font-size:16px; } .col2 .chips { margin-top:4px; }
.nights { display:grid; grid-template-columns:repeat(3,1fr); gap:10px; }
.night { display:block; box-sizing:border-box; background:#1c2128; border-radius:10px; padding:10px 12px; border-left:6px solid; min-width:0; }
.night .top { display:flex; align-items:baseline; gap:8px; } .night .n { font-size:30px; font-weight:800; line-height:1; }
.night .les { font-size:16px; font-weight:700; } .night .row { display:block; margin-top:6px; } .night .lab { display:block; font-size:12px; color:#aab2bc; }
.st { font-size:11px; font-weight:800; border-radius:8px; padding:1px 8px; margin-left:auto; white-space:nowrap; }
.st.ok { background:#2fa35a; color:#fff; } .st.prop { background:#d08e12; color:#14171c; }
.band { grid-template-columns:150px 1fr; } .head .big { font-size:30px; } .mid h2 { font-size:18px; }
.grp { display:grid; grid-template-columns:150px 1fr; gap:6px 10px; align-items:center; margin-top:8px; font-size:14px; } .grp .chips { margin:0; }
.scroll { overflow-x:auto; margin-top:8px; } .wt { border-collapse:separate; border-spacing:2px; font-size:12px; min-width:760px; width:100%; }
.wt th { text-align:left; font-weight:600; padding:2px 6px; white-space:nowrap; } .wt th.lv { text-align:center; border-radius:5px 5px 0 0; }
.wt td.w { text-align:center; border-radius:3px; padding:2px 0; color:#fff; font-variant-numeric:tabular-nums; }
.wt .grp2 td { color:#aab2bc; font-size:12px; font-weight:700; padding:8px 0 1px 6px; text-transform:uppercase; }
.jump { display:flex; flex-wrap:wrap; gap:8px; margin:0 0 14px; } .jump a { background:#4b8fc9; color:#fff; border-radius:999px; padding:5px 14px; font-size:15px; font-weight:700; text-decoration:none; }
.nline { display:grid; grid-template-columns:34px repeat(3,0.9fr) 1.2fr 1fr 1.2fr 0.9fr; gap:4px 12px; align-items:end; background:#14171c; border-radius:8px; padding:6px 10px; margin-top:6px; box-sizing:border-box; }
.nline .c { min-width:0; font-size:15px; } .nline .lab { display:block; font-size:12px; color:#aab2bc; } .nline .nn { font-size:26px; font-weight:800; line-height:1; align-self:center; } .nline .no { color:#8b939d; }
.nline .fired { display:block; color:#aab2bc; font-size:12px; } .nline .tw { white-space:nowrap; margin-right:8px; } .nline img { vertical-align:-6px; } .nline > .pop { left:0; right:auto; width:min(520px, 100%); box-sizing:border-box; }
.dot { display:inline-block; width:12px; height:12px; border-radius:50%; border:2px solid; margin-right:4px; box-sizing:border-box; }
.night .top { flex-wrap:wrap; } .chips .tip { max-width:100%; } .chip { white-space:normal; overflow-wrap:anywhere; } .grp > * { min-width:0; }
@media (min-width:1001px) { .chips { position:relative; } .chips > .tip { position:static; } .chips > .tip > .pop { left:0; right:auto; width:min(420px, 100%); } }
@media (max-width:1000px) { .cols, .nights { grid-template-columns:1fr; } .band { grid-template-columns:96px 1fr; } .grp { grid-template-columns:1fr; } .nline { grid-template-columns:1fr 1fr; } .nline > .pop { width:auto; } .nline .nn { grid-column:1 / -1; } }
"""


# ---------------- drawing: the loop for one night ----------------

def sbox(x, y, colour, title, lines, w=230, h=96):
    fg = "#14171c" if colour in DARK_ON else "#fff"
    s = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="10" fill="#1c2128" stroke="{colour}" stroke-width="2.5"/>'
    s += f'<rect x="{x}" y="{y}" width="{w}" height="30" rx="10" fill="{colour}"/><rect x="{x}" y="{y + 18}" width="{w}" height="12" fill="{colour}"/>'
    s += f'<text x="{x + w / 2}" y="{y + 21}" fill="{fg}" font-size="15" font-weight="700" text-anchor="middle">{title}</text>'
    for i, ln in enumerate(lines):
        s += f'<text x="{x + w / 2}" y="{y + 54 + i * 19}" fill="#e6e8eb" font-size="13.5" text-anchor="middle">{ln}</text>'
    return s


def arrow(pts, colour="#aab2bc", dash=False):
    d = "M" + " L".join(f"{x},{y}" for x, y in pts)
    extra = ' stroke-dasharray="6 5"' if dash else ""
    return f'<path d="{d}" fill="none" stroke="{colour}" stroke-width="2.5" marker-end="url(#ah)"{extra}/>'


STEPS = [
    (YOU, "1 Your card for the night", ["the lesson, the answer tower,", "what unlocks, the targets"]),
    (WAVE, "2 Draft the wave", ["monsters the answer tower", "is made to beat"]),
    (WAVE, "3 Tune it on the bench", ["the answer wins clean,", "one tower fewer loses"]),
    (ECON, "4 Check the economy", ["can a good player afford it,", "is the ceiling respected"]),
    (TRAIN, "5 Train", ["from the kept weights,", "nights 1 to this one"]),
    (TEST, "6 Test", ["4 unseen games, your bar,", "every earlier rule still green"]),
    (VERD, "7 Verdict", ["brain, body or wave"]),
    (DONE, "8 Night report", ["replay and numbers,", "then the next night"]),
]
XS = [20, 290, 560, 830]


def loop_drawing():
    s = '<defs><marker id="ah" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="#aab2bc"/></marker></defs>'
    for i, (col, title, lines) in enumerate(STEPS[:4]):
        s += sbox(XS[i], 20, col, title, lines)
        if i:
            s += arrow([(XS[i] - 40, 68), (XS[i] - 2, 68)])
    s += arrow([(945, 116), (945, 178)])
    for i, (col, title, lines) in enumerate(STEPS[4:]):
        x = XS[3 - i]
        s += sbox(x, 180, col, title, lines)
        if i:
            s += arrow([(x + 270, 228), (x + 232, 228)])
    # the three ways back, and the way out
    s += arrow([(405, 276), (405, 322), (945, 322), (945, 278)], TRAIN, True) + f'<text x="675" y="316" fill="{TRAIN}" font-size="13" text-anchor="middle">brain or body: fix, then train again</text>'
    s += arrow([(360, 180), (360, 150), (675, 150), (675, 118)], WAVE, True) + f'<text x="520" y="143" fill="{WAVE}" font-size="13" text-anchor="middle">wave: retune the counts</text>'
    s += arrow([(310, 276), (310, 366), (150, 366)], STOP, True) + f'<rect x="20" y="346" width="130" height="40" rx="8" fill="#1c2128" stroke="{STOP}" stroke-width="2.5"/>'
    s += f'<text x="85" y="371" fill="{STOP}" font-size="14" font-weight="700" text-anchor="middle">ask you</text>'
    s += f'<text x="330" y="386" fill="{STOP}" font-size="13">outside your limits, or stuck after 3 tries</text>'
    return f'<svg viewBox="0 0 1100 400" class="pic" role="img" aria-label="The loop that designs one night">{s}</svg>'


LOOP_CHIPS = [
    ("Draft: by arithmetic", "The coverage arithmetic reads the monsters' and towers' own rows and proposes a wave that needs exactly the answer you named, for example 3 volley towers. No number is typed by hand.", WAVE),
    ("Tune: by measuring", "The bench plays the wave against 1, 2, 3, 4 towers behind the wall and times each group. Counts and spacing move until the answer wins clean and one tower fewer loses. Night 1 was tuned this way.", WAVE),
    ("Economy: two anchors", "The planner checks that a good balanced player can pay for the answer and ends with a little to spare, and that a pure economy player does not run away. If the wave fits but the wood does not, that is a lever only you move.", ECON),
    ("Train: nothing forgotten", "Training carries on from the weights it has, on all nights up to this one, so earlier nights are replayed every game. A fresh start needs your word.", TRAIN),
    ("Test: on games it never saw", "4 games kept apart from training. Your bar is checked per night, and every balance rule from earlier nights must still be green.", TEST),
    ("Verdict: brain, body or wave", "Brain: the network chose badly though the scripts could do it. Body: a script could not do what was asked, so it gets a small failing test and a fix. Wave: no play can pass, so the counts are retuned.", VERD),
    ("New facts when the brain is blind", "When the verdict is brain and nothing the network sees could have told it, a script computes the missing answer and feeds it in as a new fact, like towers missing tonight or what one more camp nets before the night. That is how the smart features get added without you.", VERD),
    ("Ask you", "It stops and asks when a fix would need something outside the limits you gave (a tower's damage, a price, a new monster), when two of your rules cannot both hold, or after 3 tuning rounds that still miss the night's target.", STOP),
]

GIVE = [
    ("A card per night", "One line each: the lesson, which tower is the answer and how many, what unlocks, boss or not. The nine cards below are my proposal for you to edit."),
    ("Your bar", "Already given: fire untouched, no wall piece lost (a wall broken by a wall breaker boss does not count), the hero not doing most of the killing, towers fed all night."),
    ("Two economy anchors", "Per night: what a good balanced player has left, and how far a pure economy player may get. Night 1: 200 to 300 wood left; stone reachable on day 2 only with no towers."),
    ("The levers I may move alone", "My proposal: wave counts and spacing, which monsters of the night's own list, reward weights inside the tiers, script fixes with their tests. Never alone: a tower's or monster's numbers, prices, day length, a new monster or building."),
    ("When to stop and ask", "Outside those limits, two rules in conflict, or 3 tuning rounds without meeting the target."),
]
ALONE = [
    ("The wave's counts and timing", "Drafted by arithmetic, tuned on the bench, written into the map by the map session."),
    ("The reward", "The same tiers every night: lost, held, held clean, safer. Per night only the targets change, and they are computed: towers missing tonight, then for the next night, then the materials for them."),
    ("Training and testing", "About 2,300 games per 4 minute chunk. Retraining night 1 from kept weights after a reward change took one chunk; from nothing it took 123 rounds."),
    ("Script fixes", "Each fault found in a lost game becomes a small failing test, then a fix. The bot's best version is replayed before any script change is kept."),
    ("The night report", "The replay in your game, the numbers per test game, the balance rules green or red, and what was changed and why, in the design log."),
]

# ---------------- the nine nights ----------------
# (night, season colour, lesson, monsters, answer, unlocks, pass when, decided?, detail)
SUMMER, AUTUMN, WINTER = "#2fa35a", "#d9822b", "#4b8fc9"
NIGHTS = [
    (1, SUMMER, "Feed your towers", "baby runners, blue archers", "2 fed arrow towers and the wall", "lumber camp, belts, arrow tower, wooden wall",
     "2 arrow towers win clean, 1 loses", True, "Decided by you and tuned on the bench: 12 baby runners, then 6 blue archers, then 14 baby runners with 4 blue archers. The bot holds it to your bar with 2 towers."),
    (2, SUMMER, "A crowd needs a blast", "full size runners in big groups", "volley towers", "sawmill, planks, volley tower",
     "volleys win clean, arrow towers alone lose", False, "Your words: night 2 forces the volley with a swarm. Counts not tuned yet: the bench says 40 runners together beat any number of arrow towers and 3 volleys hold them."),
    (3, SUMMER, "They shoot back", "red archers, exploders", "arrow towers out front, repairs", "braced arrow tower",
     "towers survive the night, walls are mended by day", False, "My proposal. Red archers attack towers and exploders blow holes in walls: the marksman tower placed ahead picks them off, and repairing becomes part of the day."),
    (4, AUTUMN, "A big one needs a big bolt", "armoured husks, a few runners", "ballistas", "ballista",
     "ballistas stop the husks before the wall", False, "My proposal. The ballista is single target since today, so it is the answer to few big monsters and nothing else."),
    (5, AUTUMN, "Wood burns", "fire monsters: an ember drake, drakelings", "stone walls", "mine, mason, stone walls",
     "no wall burns down", False, "Moved here by you: fire comes before the ox. Fire monsters burn wooden walls, so this is the night that asks for stone."),
    (6, AUTUMN, "Walls will fall", "rift ox boss, husks", "several wall lines, ballistas on the ox", "nothing new",
     "the ox breaks a wall and the base still holds", False, "The first wall breaker boss: a wall it breaks counts lightly in the reward, and the lesson is to have more than one line."),
    (7, WINTER, "Break the dome", "shield husks, archers under the dome", "ballistas and the catapult", "catapult, stone arrows",
     "the dome carriers die before they reach the wall", False, "A dome stops every shot except the ballista's, and the catapult's stone cracks it. Open: you find the catapult very strong beside the volley; the bench will measure it before this night is tuned."),
    (8, WINTER, "The sky and the mother", "bats in flocks, carrion kites, rift mother boss", "arrow towers by the camps, catapults on the boss, volleys on her runners", "forge, iron arrows",
     "no camp is lost to flyers, the boss dies before the fire", False, "Flyers skip the road and go for the camps. The mother keeps giving birth to runners, so she needs both the boss killer and the crowd killer."),
    (9, WINTER, "The last winter night", "necromancer, skeleton catapults, all of the above", "everything learned", "nothing new",
     "the base arrives here: holding it is a bonus", False, "Your goal for the bot: arrive at night 9. Losing on it still counts."),
]


def night_card(n, colour, lesson, monsters, answer, unlocks, passes, decided, detail):
    status = '<span class="st ok">tuned</span>' if decided else '<span class="st prop">agreed, to tune</span>'
    rows = "".join(f'<span class="row"><span class="lab">{lab}</span>{val}</span>' for lab, val in
                   (("New monsters (the earlier ones may come too)", monsters), ("The answer", answer), ("Unlocks", unlocks), ("Passes when", passes)))
    return tip(f'<span class="top"><span class="n" style="color:{colour}">{n}</span><span class="les">{lesson}</span>{status}</span>{rows}', detail.replace("My proposal. ", ""), "night").replace(
        'class="tip night', f'style="border-color:{colour}" class="tip night')


GUARDS = [
    ("Unseen test games", "The bot is always judged on 4 games it never trained on, so a good result is not memory."),
    ("Like for like", "Every number is stamped with the game version and the day's length. Today a before and after were compared across a 120 s and a 180 s day; that cannot happen again."),
    ("Your rules as tests", "Each balance rule you give is one entry with your words, a measure and a range. They run on every change of the game's numbers, so a later tweak that breaks night 1 shows at once."),
    ("Two measures must agree", "The arithmetic and the bench both say how many towers a wave needs. If they differ by more than one tower, that is a fault to find, not a number to patch."),
    ("Nothing forgotten", "Weights are kept, and every game replays the earlier nights, so learning night 3 cannot quietly lose night 1."),
    ("A clean run proves each night", "Kept weights are for quick tries. A night counts as done only when a run from fresh weights, with fixed seeds and a written recipe, reaches the same bar. The same recipe always gives the same brain."),
    ("A guard before each script change", "The bot's best version is replayed on the test games before a script fix is kept. Today it caught a fix that made the fight 210 s instead of 60."),
    ("Every change written down", "What moved, by how much and why, goes in the design log, with the game version."),
    ("You judge by looking", "Each night ends with its replay in your game and one small table. Nothing is called done from numbers alone."),
]

# ---------------- training curves: one graph per standard run ----------------
PROOFS = HERE.parents[2] / "tools/concept-learner/proofs"
# (field in a curve point, label, colour, line width, tooltip)
CURVE_LINES = [
    ("score", "All three together", "#e6e8eb", 3.2, "The test score: the four test games played the three ways, mixed as in training (base alone 1, hero drill 1, everything together 2)."),
    ("base", "Base alone", WAVE, 2, "The hero does not attack: the base must hold by itself."),
    ("hero", "Hero drill", VERD, 2, "The hero with walls and repairs only, on a map with no tower."),
    ("together", "Everything together", TEST, 2, "The real game: the base and the hero."),
]


def by_brain(p, average):
    """The scores of one brain at a test point, or None: the average brain or the best copy. Newer points play the average and hold the best copy
    beside it ("bestCopy"); older ones play the best copy, some with the average beside it ("centre")."""
    played_average = "bestCopy" in p
    return p if average == played_average else p.get("bestCopy" if played_average else "centre")


def plays_average(d):
    """A curve's lines show the brain its last point plays, at every point that has it."""
    return "bestCopy" in d["points"][-1]


def curve_chart(d):
    pts = d.get("points", [])
    if not pts:
        return ""
    W, H, L, R, T, B = 1100, 330, 64, 24, 18, 52
    xmin = pts[0]["round"]
    xmax = max(xmin + 10, pts[-1]["round"])
    average = plays_average(d)
    line = [(p["round"], by_brain(p, average)) for p in pts]             # the solid lines
    other = [(p["round"], by_brain(p, not average)) for p in pts]        # the dashed one, the score only
    seen = [c[f] for _, c in line if c for f, *_ in CURVE_LINES if f in c] + [c["score"] for _, c in other if c]
    top = max(seen + [100])
    ymax = (int(top / 100) + 1) * 100
    low = min(seen + [0])      # a score can be below zero
    step = int(max(100, (ymax - low) // 5 // 100 * 100))
    ymin = int(low // step) * step
    X = lambda rnd: L + (W - L - R) * (rnd - xmin) / (xmax - xmin)
    Y = lambda v: T + (H - T - B) * (1 - (v - ymin) / (ymax - ymin))
    s = ""
    for v in range(ymin, ymax + 1, step):
        s += f'<line x1="{L}" x2="{W - R}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" stroke="{"#8b939d" if v == 0 and ymin < 0 else "#2d343d"}"/><text x="{L - 8}" y="{Y(v) + 4:.1f}" fill="#aab2bc" font-size="12" text-anchor="end">{v}</text>'
    for p in pts:
        x = X(p["round"])
        s += f'<line x1="{x:.1f}" x2="{x:.1f}" y1="{T}" y2="{H - B}" stroke="#232932"/>'
        s += f'<text x="{x:.1f}" y="{H - B + 16}" fill="#e6e8eb" font-size="12" text-anchor="middle">{p["round"]}</text>'
        s += f'<text x="{x:.1f}" y="{H - B + 31}" fill="#aab2bc" font-size="11" text-anchor="middle">{p.get("seconds", 0) / 60:.0f} min</text>'
    for field, _, colour, width, _ in CURVE_LINES:
        have = [(X(r), Y(c[field])) for r, c in line if c and field in c]
        if len(have) > 1:
            s += f'<polyline points="{" ".join(f"{a:.1f},{b:.1f}" for a, b in have)}" fill="none" stroke="{colour}" stroke-width="{width}" stroke-linejoin="round"/>'
        s += "".join(f'<circle cx="{a:.1f}" cy="{b:.1f}" r="{width + 1.5}" fill="{colour}"/>' for a, b in have)
    mid = [(X(r), Y(c["score"])) for r, c in other if c] if any(by_brain(p, True) for p in pts) else []      # the other brain's score, dashed
    if mid:
        s += f'<polyline points="{" ".join(f"{a:.1f},{b:.1f}" for a, b in mid)}" fill="none" stroke="#e6e8eb" stroke-width="2.4" stroke-dasharray="7 5"/>'
        s += "".join(f'<circle cx="{a:.1f}" cy="{b:.1f}" r="4" fill="#e6e8eb"/>' for a, b in mid)
    sat = d.get("saturatedAt")
    if sat is not None:
        s += f'<line x1="{X(sat):.1f}" x2="{X(sat):.1f}" y1="{T}" y2="{H - B}" stroke="{ECON}" stroke-width="2" stroke-dasharray="6 5"/><text x="{X(sat) + 6:.1f}" y="{T + 12}" fill="{ECON}" font-size="12">flat from here</text>'
    s += f'<text x="{L}" y="{H - 4}" fill="#aab2bc" font-size="12">rounds of training, and minutes of training time under each test point</text>'
    return f'<svg viewBox="0 0 {W} {H}" class="pic" role="img" aria-label="Training curve">{s}</svg>'


# ---------------- the last test point, one line per night ----------------
ICONS = HERE.parents[2] / "unity/Assets/Hollowtide/UI/Resources/Icons/Buildings"
KINDS = [("together", "Everything together", TEST), ("base", "Base alone", WAVE), ("hero", "Hero drill", VERD)]


@functools.lru_cache(None)
def icon(kind):
    """The building's own icon as a small picture inside the page, or its name when it has none."""
    name = BUILDINGS.get(kind, {}).get("displayName", kind.replace("_", " "))
    src = ICONS / f"{kind}.png"
    if not src.exists():
        return name
    with tempfile.TemporaryDirectory() as d:
        small = pathlib.Path(d) / "i.png"
        subprocess.run(["sips", "-Z", "48", str(src), "--out", str(small)], capture_output=True, check=True)
        data = base64.b64encode(small.read_bytes()).decode()
    return f'<img src="data:image/png;base64,{data}" alt="{name}" width="24" height="24">'


def dots(held, of, colour):
    return "".join(f'<i class="dot" style="background:{colour if i < held else "#14171c"};border-color:{colour}"></i>' for i in range(of))


def held_counts(p, kind, n):
    """(games of this kind still standing after night n, games, the night's record or None). Old curves only say on which night each game fell."""
    row = next((r for r in p.get(f"{kind}Nights", []) if r["night"] == n), None)
    if row:
        return row["held"], row["of"], row
    falls = p.get("held", {}).get(kind, [])
    return sum(f > n for f in falls), len(falls), None


def night_line(p, n, last):
    cells, pop = "", [f"Night {n}, at round {p['round']}."]
    for kind, label, colour in KINDS:
        held, of, _ = held_counts(p, kind, n)
        cells += f'<span class="c"><span class="lab">{label}</span><span>{dots(held, of, colour) or "not recorded"}</span></span>'
        pop.append(f"{label}: {held} of {of} test games still standing after this night.")
    row = held_counts(p, "together", n)[2]
    falls = p.get("held", {}).get("together", [99])
    fell = falls[0] <= n
    towers = weapons = secs = "not recorded"
    if row:
        means = "over" in row          # newer curves: means over the test games; older ones kept the first game only
        num = lambda v: f"{v:,.0f}" if v >= 100 or v == int(v) else f"{v:,.1f}"
        towers = " ".join(f'<span class="tw">{icon(k)} {num(c)}</span>' for k, c in row["towersByKind"].items()) or "none"
        fired = row.get("towersThatFiredByKind")
        if fired is not None and row["towersByKind"]:
            towers += f'<small class="fired">{num(sum(fired.values()))} fired</small>'
            pop.append(f"Towers that shot at least once: {num(sum(fired.values()))}. The longest a tower stood empty: {num(row['towerEmptySecondsWorst'])} s. Sawmills at dusk: {num(row['sawmillsAtDusk'])}.")
        if "wrongGoodsEntered" in row:      # wanted: 0
            wrong = row["wrongGoodsEntered"]
            if wrong:
                towers += f'<small class="fired" style="color:{STOP}">{num(wrong)} wrong goods</small>'
            first = f" First one: {html.escape(row['wrongGoodsFirst'])}." if row["wrongGoodsFirst"] else ""
            pop.append(f"Goods that went onto a belt to a tower that cannot take them: {num(wrong)} (wanted 0)" + (f", there for {num(row['wrongGoodsSeconds'])} s." if wrong else ".") + first)
        names = ", ".join(f'{num(c)} {BUILDINGS.get(k, {}).get("displayName", k).lower()}' for k, c in row["towersByKind"].items()) or "no tower"
        weapons = ", ".join(f'{k.replace("hero_", "").replace("_", " ")} {v:,.0f}' for k, v in row["heroDamageByWeapon"].items()) or "none"
        fell = row["held"] == 0 if means else fell
        secs = "lost" if fell else f'{row["secondsToClear"]:.0f} s'
        pop.append(f"{'Mean of the everything together games' if means else 'The first everything together game alone'}: {names}; the hero killed {num(row['heroKills'])}, the towers {num(row['towerKills'])}; "
                   f"the walls took {row['wallDamage']:,.0f} damage and lost {num(row['piecesLost'])} pieces.")
        pop.append(f"Fire damage this night, mean of the everything together games: {row['fireDamage']:.0f}.")
        pop.append("It was lost, so its seconds say nothing." if fell else "Seconds: from the first monster seen to the last one dead" + (", over the games that held." if means else " in that game."))
    else:
        if "towers" in p and last:
            towers = f'{p["towers"]:.0f}, base alone'
        pop.append("This older curve did not keep the towers by kind, the hero's damage or the seconds of each night.")
    wood = f'{p["woodLeft"]:.0f}' if last and "woodLeft" in p else "not recorded"
    if row and "woodAtNightfall" in row:
        wood = num(row["woodAtNightfall"])
        pop.append(f"Wood in the pile when the night began, mean of the everything together games" + ("." if last else f"; at the dawn after: {num(row['woodAtDawnAfter'])}."))
    elif last:
        pop.append("Wood: in the pile when this last night began, mean of the base alone games. It is not the wood left after the fight.")
    else:
        pop.append("Wood is only kept for the last night.")
    for lab, val in (("Towers", towers), ("Wood at nightfall", wood), ("Hero's damage", weapons), ("Time to clear", secs)):
        cells += f'<span class="c{" no" if val == "not recorded" else ""}"><span class="lab">{lab}</span><span>{val}</span></span>'
    return tip(f'<span class="c nn">{n}</span>{cells}', " ".join(pop), "nline")


def nights_table(d):
    p, top = d["points"][-1], d.get("night", 1)
    return (f'<p class="sub" style="margin:10px 0 4px">Each night at round {p["round"]}, played by the {"average brain" if "bestCopy" in p else "best copy"}: a full dot is a test game still standing.</p>'
            + "".join(night_line(p, n, n == top) for n in range(1, top + 1)) + red_rows(p))


def brains_chip(p):
    """The average brain of the training cloud beside the best copy, on the same test games."""
    avg, best, played = by_brain(p, True), by_brain(p, False), "average brain" if "bestCopy" in p else "best copy"
    title = f'Average brain {avg["score"]:.0f}, best copy {best["score"]:.0f}'
    what = (f"Solid lines and everything else here: the {played}. Dashed white line: the other one's score. Each round makes many copies of the brain around one average brain. "
            "Training moves that average; the best copy is the single best one so far, picked on 3 training games. ")
    if not ("held" in avg and "held" in best):
        return title, what + html.escape(p.get("bestCopy", p.get("centre", {})).get("same", "")), "#e6e8eb"
    n = lambda c, kind: f'{sum(f >= 99 for f in c["held"][kind])} of {len(c["held"][kind])}'
    parts = ". ".join(f'{label}: score {avg[k]:.0f} against {best[k]:.0f}, still standing after the last night {n(avg, k)} against {n(best, k)}' for k, label, _ in KINDS)
    return title, what + f"Average against best copy. {parts}.", "#e6e8eb"


def terms_rows(p):
    """The score of the last test point taken apart, one chip per term of reward.json, per kind of game."""
    names = {t["key"]: t for t in reward.REWARD["terms"]}
    out = ""
    for kind, label, _ in KINDS:
        terms = p.get("terms", {}).get(kind)
        if terms:
            items = [(f'{html.escape(names[k]["name"] if k in names else k)} {v:+,.{0 if abs(v) >= 1 else 1}f}', (reward.short(names[k]) + ". " if k in names else "This term is no longer in the reward list. ") + "Mean points per test game, over all its nights.",
                      DONE if v > 0 else STOP) for k, v in sorted(terms.items(), key=lambda kv: -abs(kv[1]))]
            out += f'<p class="sub" style="margin:10px 0 4px">Where the points came from, {label.lower()} ({p[kind]:,.0f}):</p>{chips(items)}'
    return out


RED_UNITS = {"maker-seconds": "idle seconds, camps and sawmills"}


def red_rows(p):
    """What stood built and did nothing, per kind of game, one red chip per row of the curve file."""
    out = ""
    for kind, label, _ in KINDS:
        red = p.get("red", {}).get(kind)
        if not red:
            continue
        items = [(f'Night {r["night"]}: {r["count"]:g} {r["unit"][:-1] if r["count"] == 1 else r["unit"]} {html.escape(r["reason"].split(" (")[0])}'
                  if r["unit"] not in RED_UNITS else f'Night {r["night"]}: {r["count"]:,.0f} {RED_UNITS[r["unit"]]}',
                  html.escape(r["reason"][0].upper() + r["reason"][1:]) + (". Every building's idle seconds added up: 3 camps idle for 24 s each make 72." if r["unit"] in RED_UNITS else ".")
                  + " Read from: " + html.escape(red["from"]) + ".", STOP) for r in red["rows"]]
        items = items or [("Nothing", "Everything built was working. Read from: " + html.escape(red["from"]) + ".", DONE)]
        out += f'<p class="sub" style="margin:10px 0 4px">Built and not working, {label.lower()}:</p>{chips(items)}'
    return out


def curve_block(path):
    d = json.loads(path.read_text())
    pts = d.get("points", [])
    if not pts:
        return ""
    rec, last = d.get("recipe", {}), pts[-1]
    title = f'Night {d.get("night", "?")}: {path.stem.replace("-", " ")}'
    state = "flat from round " + str(d["saturatedAt"]) if d.get("saturatedAt") is not None else "still running or not flat yet"
    paused = d.get("paused")
    if paused:
        state = "not known yet"
    stopped = d.get("stopped")
    if stopped:
        state = f"stopped at round {stopped['atRound']} before it was flat"
    out_sizes = ", ".join(f'x{h["scale"]}: {"held" if h.get("falls", 0) >= 99 else "falls on night " + str(h["falls"])}, {h.get("towers", "?")} towers' for h in last.get("heldOut", []))
    info = [(lab, pop, col) for _, lab, col, _, pop in CURVE_LINES] + [
        (f'Round {last["round"]}: {last["score"]:.0f}', f'Last test point: after {last["round"]} rounds, {last.get("games", 0):,} games and {last.get("seconds", 0) / 60:.0f} minutes of training. Score at the start: {(by_brain(pts[0], plays_average(d)) or pts[0])["score"]:.0f}.'),
        ("Saturation: " + state, "The curve counts as flat at the first test point after which the score gains less than 2 percent of its range over the next two points. That point plus a quarter becomes the standard training amount."),
        ("Other wave sizes", "The same brain on waves it never trained on, at the last test point: " + (out_sizes or "not measured") + "."),
        ("The recipe", f'Game numbers {rec.get("content", "?")}, bot code {rec.get("code", "?")}, {rec.get("population", "?")} versions a round, {rec.get("seedsPerRound", "?")} games each per kind, started from {rec.get("startedFrom", rec.get("weights", "?"))}, day 1 lasts {rec.get("day1Seconds", "?")} s. The best day for wood: {html.escape(str(rec.get("lostEarningsFrom", "not used in this run")))}. {("To save time: " + html.escape(rec["race"]) + ". ") if rec.get("race") else ""}Run it again and you get the same curve.'),
    ]
    if by_brain(last, True):
        info.append(brains_chip(last))
    pins = d.get("pins", [])
    said = (pins[-1] if pins else rec).get("reward", "").split(":")[0]
    now = reward.REWARD["version"].split(":")[0]
    if said and said != now:
        info.append((f"Scored with an older reward: {said}", f"The reward list further down is version {now}, which counts for the next run. Scores under two versions cannot be compared.", STOP))
    if pins:
        for a, b in zip(pins, pins[1:]):
            if a["reward"] != b["reward"]:
                info.append((f'The reward changed at round {b["fromRound"]}', f'Points before it were scored with {a["reward"].split(":")[0]}, from it with {b["reward"].split(":")[0]}. Part of any rise or fall there can come from the change alone.', STOP))
        info.append((f"Versions played: {len(pins)}", "Which versions this run played, from which round. " + " ".join(f'From round {p["fromRound"]}: bot code {p["code"]}, game numbers {p["content"]}, reward {p["reward"].split(":")[0]}, buildings of stage {p["stage"]}.' for p in pins)))
    camp = last.get("campFirst")
    if camp:
        built = "first thing the bot builds" in camp["rule"]      # his newer rule; older curves ask what it wants most
        info.append((f'Lumber camp {"built" if built else "wanted"} first: {camp["passes"]} of {camp["of"]} games', "Your rule: " + ("the first thing the bot builds on day 1 is a lumber camp." if built else "in the first seconds of day 1 the bot should want a lumber camp most.") + " One line per test game: " + html.escape("; ".join(camp["asks"])) + ".", DONE if camp["passes"] == camp["of"] else STOP))
    wide = last.get("wide")
    if wide:
        n = d.get("night", 1)
        info.append((f'More test games: night {n} held {wide["together"]["heldByNight"][-1]} of {wide["together"]["of"]}, base alone {wide["base"]["heldByNight"][-1]} of {wide["base"]["of"]}',
                     "The same brain on a wider set of test games, to see past the luck of 4. " + " ".join(
                         f'{lab}: still standing after each night from 1 to {n}: {", ".join(str(x) for x in wide[k]["heldByNight"])} of {wide[k]["of"]}; {wide[k]["distinct"]} of the {wide[k]["of"]} games differ from each other.' for k, lab, _ in KINDS if k in wide)))
    diff = last.get("distinctGames")
    if diff:
        info.append(("Games that differ", "How many of the 4 test games really played out differently. If all are the same game, 4 of 4 says no more than 1 of 1. " + ". ".join(f"{lab}: {diff[k]}" for k, lab, _ in KINDS if k in diff) + "."))
    did = last.get("needsDid")
    if did:
        rep = last.get("repairs", {})
        info.append(("What the base did", "How many things each choice did, counted from the bot log, mean per everything together game. " + ". ".join(f"{out_words(c)[0]}: {v:g}" for c, v in did.items()) + "."
                     + (f' Repair by day acted {rep["perGame"]:g} times a game, on walls {rep["ofWalls"]:g}; mending paid any other way is in the points under repair cost.' if rep else "")))
    eco = last.get("economyFirst")
    if eco:
        info.append((f'First camp at {", ".join(str(x) for x in sorted(set(eco["secondsToFirstCamp"])))} s of day 1',
                     f'Seconds of day 1 when the first lumber camp was ordered, one per test game: {", ".join(str(x) for x in eco["secondsToFirstCamp"])}. Camps after 60 s: {eco["campsAt60"]:g}, after 120 s: {eco["campsAt120"]:g}. '
                     f'Wood on day 1: {eco["woodByCampsDay1"]:g} from camps, {eco["woodByHeroHandsDay1"]:g} carried by the hero.'))
    for lean in rec.get("leans", []):
        if not isinstance(lean["weights"], list):      # not a push: the step size of some weights set back to its start
            what = [f'Inputs: names starting with {html.escape(", ".join(lean["inputsStartingWith"]))}.'] if lean.get("inputsStartingWith") else []
            what += [f'Choices: {html.escape(", ".join(out_words(c)[0] for c in lean["choicesStartingWith"]))}.'] if lean.get("choicesStartingWith") else []
            info.append((f'Set free by hand at round {lean["atRound"]}: {lean["weights"]:,} weights', f'What they stand for changed, so these {lean["weights"]:,} weights may move in big steps again, once. The weights themselves were not changed. {" ".join(what)} Why: {html.escape(lean["why"])}'))
            continue
        moved = [(*w["weight"].split("|"), w["add"], w["why"]) for w in lean["weights"]]
        info.append((f'Nudged by hand at round {lean["atRound"]}: {len(moved)} weights', "Done once, for your economy first wish, for you to review; training can still move them. "
                     + ". ".join(f"{out_words(o)[0]}, by {describe(i)[1].lower()}: {add:+g} ({html.escape(why)})" for o, i, add, why in moved) + "."))
    saws = [(lab, last[k + "FirstSawmill"]) for k, lab, _ in KINDS if k + "FirstSawmill" in last]
    if saws:
        info.append(("First sawmill", "When the first sawmill stood, one per test game. " + ". ".join(f"{lab}: {html.escape(', '.join(v))}" for lab, v in saws) + "."))
    if paused:
        info.insert(0, (f'Paused at round {paused["atRound"]}', html.escape(paused["why"]), STOP))
    if stopped:
        info.insert(0, (f'Stopped at round {stopped["atRound"]}', html.escape(stopped["why"]), STOP))
    result = d.get("result") or ""
    return (f'<div class="wide" style="margin-bottom:12px"><div class="line"><b>{title}</b><span class="lab">{result}</span></div>'
            f'{curve_chart(d)}{chips(info)}{nights_table(d)}{terms_rows(last)}</div>')


def curves_section():
    files = sorted(PROOFS.glob("*.json")) if PROOFS.exists() else []
    def order(f):
        d = json.loads(f.read_text())
        return d.get("night", 0), (d.get("points") or [{}])[0].get("round", 0)
    blocks = "".join(curve_block(f) for f in sorted(files, key=order))
    if not blocks:
        return ""
    return ('<h3 id="training">How training went</h3><p class="sub">One graph per standard run. The bot is tested at the same rounds every time, on games it never trained on.</p>' + blocks)


def band(colour, big, name, title, body):
    fg = "#14171c" if colour in DARK_ON else "#fff"
    return f'<section class="band" style="border-color:{colour}"><div class="head" style="background:{colour};color:{fg}"><div class="big">{big}</div><div class="nm">{name}</div></div><div class="mid"><h2>{title}</h2>{body}</div></section>'


def group(rows):
    return '<div class="grp">' + "".join(f"<b>{label}</b>{chips(items)}" for label, items in rows) + "</div>"


DECIDED = group([
    ("Decided, not built yet", [("Safer", "Closed wall lines still standing between the monsters and the base; a line with one piece gone counts as down. It will count more than speed."),
                                ("Economy carries the night", "Makers gave at least what the towers used; a few points when the flow grows and per upgrade that works."),
                                ("Losses and repairs", "A tower or wall lost costs by its price; repairing or rebuilding quickly earns a good part back."),
                                ("Bosses", "A wall broken by a wall breaker boss counts lightly, and a boss night held is worth more.")]),
])

QUESTIONS = [
    ("How strong should the hero be?", "Measure first", "He comes back into the bot's play in a simple form. The bench will show how much of each night he clears alone.",
     "You said he may be too strong and that the first wave changes if he fights. The bench measures the hero alone against each wave; you then set his numbers, and the waves are tuned with him in."),
    ("May I move those levers alone?", "Yes", "Wave counts, spacing, reward weights, script fixes. Stats, prices and new things stay yours.",
     "Yes: nights get designed while you do something else, and you review each night's replay. No: every wave change waits for you."),
    ("Same economy anchors every night?", "Yes", "A balanced player ends with a little to spare; pure economy is one step ahead, not more.",
     "Yes: I apply night 1's two anchors to every night with the night's main material. No: you give the two numbers per night."),
    ("The wood lever for day 1?", "Waits", "The trials are running: output rate, price, or lumber camps capped by the fire's level.",
     "Today the bot banks about 4,400 wood on day 1 against a target near 1,000. You pick the lever from the table when it is in."),
]


def question_cards():
    out = []
    for i, (q, pick, line, pop) in enumerate(QUESTIONS, 1):
        out.append(tip(f'<span class="qn">{i}</span><b class="qt">{q}</b><span class="pills"><span class="pill on">{pick}</span></span><span class="ql">{line}</span>', pop, "q right" if i % 3 == 0 else "q"))
    return '<div class="cards">' + "".join(out) + "</div>"


def build():
    brain_html, brain_css = brain_section()
    css = TEMPLATE.read_text().split("<style>")[1].split("</style>")[0] + CSS_EXTRA + brain_css
    loop_legend = chips(LOOP_CHIPS)
    cols = (f'<div class="cols"><div class="col2"><h4>What you give once</h4>{chips(GIVE)}</div>'
            f'<div class="col2"><h4>What then runs without you</h4>{chips(ALONE)}</div></div>')
    nights = '<div class="nights">' + "".join(night_card(*n) for n in NIGHTS) + "</div>"
    s = f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Nights on autopilot</title>
<style>{css}</style></head><body><main>
<h1>Designing each night without you</h1>
<p class="sub">How a night's wave, its reward, the training and the test can run alone, and what I need from you first. Hover or tap anything for the detail.</p>
<nav class="jump"><a href="#loop">The loop</a><a href="#training">How training went</a><a href="#nights">The nine nights</a><a href="#brain">The brain: inputs and choices</a><a href="#reward">The reward</a></nav>
<div class="wide" id="loop">{loop_drawing()}{loop_legend}</div>
{curves_section()}
<h3>You give this once, the rest runs alone</h3>
{cols}
<h3 id="nights">The nine nights, one card each</h3>
<p class="sub">You agreed the cards on 23 Nov, with fire moved before the ox. Night 1 is tuned; the others get their counts from the loop.</p>
{nights}
<h3>What keeps it correct</h3>
{chips(GUARDS)}
<h3>Your calls</h3>
{question_cards()}
<h3 id="brain">The brain it trains</h3>
{brain_html}
<div id="reward"></div>
{band(ECON, "+", "The reward", "The learner's own list of terms.", reward_band() + DECIDED)}
<details><summary>Where this comes from</summary><ul>
<li>Your decisions: docs/DESIGN.md, entries of 23 Nov 2026.</li>
<li>The network, the reward and the stages: tools/concept-learner.</li>
<li>The scripts, the bench and the small tests: tools/headless and make bots-test.</li>
<li>The ideas explained one by one, with their data engineering twins: docs/how-the-game-runs.html.</li>
</ul></details>
</main>{reward.JS}</body></html>
"""
    for bad in ("—", "–"):
        assert bad not in s, bad
    return s


def main():
    out = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else HERE.parents[1] / "bot-training.html"
    s = build()
    out.write_text(s)
    print("wrote", out, len(s) // 1024, "KB")


if __name__ == "__main__":
    main()
