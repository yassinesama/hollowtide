#!/usr/bin/env python3
"""Build docs/bot-training.html: how each night gets designed, trained and tested without Yassine, and how the brain works.

Usage: build.py [<output html>]
One static dark page in the visual-review-page style (styles from ~/.claude/skills/visual-review-page/template.html).
Facts: docs/DESIGN.md entries of 23 Nov 2026; tools/concept-learner (the network, the reward, stages.json); the concept
learner's reports of that day. The night ladder below is shift-game-design's proposal except night 1, which he decided.
"""
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE = pathlib.Path.home() / ".claude/skills/visual-review-page/template.html"

# One colour per kind of step, used in the drawing, the chips and the bands.
YOU, WAVE, ECON, TRAIN, TEST, VERD, DONE, STOP = "#c9ced6", "#2fa35a", "#d9c23a", "#d04a8a", "#4b8fc9", "#d9822b", "#2fb59a", "#d04a3a"
FACTS, NET, SCRIPT = "#4b8fc9", "#d9822b", "#8e6bd1"
DARK_ON = {YOU, ECON, VERD}   # colours that need dark text on them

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
.night .top { flex-wrap:wrap; } .chips .tip { max-width:100%; } .chip { white-space:normal; overflow-wrap:anywhere; } .grp > * { min-width:0; }
@media (min-width:1001px) { .chips { position:relative; } .chips > .tip { position:static; } .chips > .tip > .pop { left:0; right:auto; width:min(420px, 100%); } }
@media (max-width:1000px) { .cols, .nights { grid-template-columns:1fr; } .band { grid-template-columns:96px 1fr; } .grp { grid-template-columns:1fr; } }
"""


def tip(shown, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{shown}<span class="pop">{pop}</span></span>'


def chip(label, pop, cls="", colour=None):
    sw = f'<i class="sw" style="background:{colour}"></i>' if colour else ""
    return tip(f'<b class="chip">{sw}{label}</b>', pop, cls)


def chips(items):
    """items: (label, tooltip) or (label, tooltip, colour). A chip's tooltip opens under the whole row of chips, so it never leaves the screen."""
    return '<div class="chips">' + "".join(chip(it[0], it[1], "", it[2] if len(it) > 2 else None) for it in items) + "</div>"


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

# ---------------- drawing: the network ----------------
INPUTS = ["the night, time to nightfall", "wood, planks, stone", "the fire's life", "what comes tonight", "supply against use, now", "supply once orders land",
          "the supply lines", "towers missing tonight", "towers missing tomorrow", "materials missing", "camps worth adding", "makers starved or blocked"]
NEEDS = [("towers", 0.92), ("supply", 0.78), ("income", 0.55), ("planks", 0.44), ("repair", 0.36), ("walls", 0.30), ("grow", 0.20), ("rebuild", 0.14), ("upgrade", 0.08)]
IX, HX, OX = 250, 560, 850


def network_drawing():
    iy = lambda i: 40 + i * 35
    hy = lambda i: 62 + i * 31.5
    oy = lambda i: 62 + i * 42
    edge = lambda x1, y1, x2, y2, c: f'<line x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}" stroke="{c}" stroke-width="0.6" opacity="0.28"/>'
    s = ""
    for i in range(len(INPUTS)):
        s += "".join(edge(IX, iy(i), OX, oy(o), FACTS) for o in range(len(NEEDS))) + "".join(edge(IX, iy(i), HX, hy(h), NET) for h in range(12))
    for h in range(12):
        s += "".join(edge(HX, hy(h), OX, oy(o), NET) for o in range(len(NEEDS)))
    for i, name in enumerate(INPUTS):
        s += f'<circle cx="{IX}" cy="{iy(i)}" r="9" fill="{FACTS}"/><text x="{IX - 16}" y="{iy(i) + 4}" fill="#e6e8eb" font-size="13" text-anchor="end">{name}</text>'
    s += "".join(f'<circle cx="{HX}" cy="{hy(h)}" r="9" fill="{NET}"/>' for h in range(12))
    for o, (name, score) in enumerate(NEEDS):
        s += f'<circle cx="{OX}" cy="{oy(o)}" r="11" fill="{SCRIPT}"/><text x="{OX + 20}" y="{oy(o) + 5}" fill="#e6e8eb" font-size="14" font-weight="700">{name}</text>'
        s += f'<rect x="{OX + 95}" y="{oy(o) - 7}" width="{score * 130:.0f}" height="14" rx="3" fill="{SCRIPT}" opacity="0.85"/>'
    s += f'<text x="{IX}" y="16" fill="{FACTS}" font-size="14" font-weight="700" text-anchor="middle">facts and computed answers in</text>'
    s += f'<text x="{HX}" y="38" fill="{NET}" font-size="14" font-weight="700" text-anchor="middle">12 hidden units</text>'
    s += f'<text x="{OX + 60}" y="34" fill="{SCRIPT}" font-size="14" font-weight="700" text-anchor="middle">a score per need</text>'
    s += f'<text x="{OX + 160}" y="{oy(0) - 14}" fill="#aab2bc" font-size="12" text-anchor="middle">example scores</text>'
    s += f'<text x="{OX + 95}" y="{oy(len(NEEDS) - 1) + 30}" fill="#aab2bc" font-size="13">highest score acts first</text>'
    return f'<svg viewBox="0 0 1100 470" class="pic" role="img" aria-label="The neural network">{s}</svg>'


NET_CHIPS = [
    ("Blue: direct weights", "One number per fact per need. They read like advice, so the bot can print what it would tell a player.", FACTS),
    ("Orange: combinations", "12 hidden units between facts and needs learn that two things together matter, such as a tank coming while wood is low.", NET),
    ("Purple: the needs", "The network never picks a place. It ranks needs; a script per need builds the right thing at the right spot.", SCRIPT),
    ("Computed answers", "Beside raw numbers it gets what a script can work out exactly: towers missing tonight, what one more camp nets before the night. It keeps the judgment, not the arithmetic."),
    ("Hidden choices", "A need that cannot act right now is hidden before the network is asked (no camp spot left, no storage belt for a sawmill)."),
]


# ---------------- the real weights: every input against every need ----------------
WEIGHTS = HERE.parents[2] / "tools/concept-learner/out/best-chooser.json"
MATERIALS = ("wood", "plank", "stone")
NEED_NAMES = ("towers", "supply", "walls", "income", "planks", "repair", "rebuild", "grow", "upgrade")
# (group, [(key in the weights file, plain words)])
INPUT_GROUPS = [
    ("The moment", [("always", "its own leaning, whatever happens"), ("night", "which night it is"), ("to night", "time left before the night"), ("dusk", "it is dusk"), ("nightfall", "the night has started"),
                    ("fire", "the fire's life"), ("hurt", "buildings badly hurt")]),
    ("In the pile", [("wood", "wood in the pile"), ("planks", "planks in the pile"), ("stone", "stone in the pile")]),
    ("What comes", [("runners", "a crowd of runners tonight"), ("tank", "a tank by the next night"), ("burners", "wood burners from tomorrow"), ("boss", "a boss next night")]),
    ("Supply, per material", [(f"{kind}:{m}", f"{m}: {words}") for m in MATERIALS for kind, words in
                              (("supply", "supply against use now"), ("projected", "supply once orders land"), ("lands", "minutes until orders stand"), ("covers", "minutes the stock covers"))]),
    ("Towers", [("towers", "towers standing"), ("towers:ready", "towers holding shots"), ("towers:fighting", "towers shooting"), ("towers:ask", "towers tonight asks for"),
                ("towers:firstshot", "time for a new tower to get its first shots")]),
    ("Supply lines", [("lines", "supply lines"), ("line:balance:worst", "worst line: makers give over towers use"), ("line:balance:mean", "average line: makers give over towers use"),
                      ("line:full:worst", "worst line: towers full"), ("line:full:mean", "average line: towers full"),
                      ("line:stuck:worst", "worst line: makers blocked"), ("line:stuck:mean", "average line: makers blocked")]),
    ("Last night", [("night:empty:worst", "longest a tower stood empty"), ("night:empty:mean", "average time towers stood empty"), ("night:ammo", "ammo used"), ("night:dealt", "damage by towers"),
                    ("night:walls:taken", "damage the walls took"), ("night:walls:lost", "wall pieces lost"), ("night:repair", "repair cost")]),
    ("The plan's arithmetic", [("plan:camps", "camps still worth adding"), ("plan:camp:net", "what one more camp nets before the night"),
                               ("plan:towers:best", "fed towers reachable with the best plan"), ("plan:towers:none", "fed towers reachable with no more camps")]),
    ("How far each need is met", [(f"need:{n}", f"{n}: how far it is met") for n in NEED_NAMES]),
    ("What acted today", [(f"acted:need:{n}", f"{n} acted today") for n in NEED_NAMES]),
    ("Spots left", [(f"spots:{n}", f"{n}: spots left") for n in NEED_NAMES]),
]


def weight_cell(w):
    """A cell coloured by the weight: green pushes the need up, red pushes it down, stronger colour for a bigger push."""
    strength = min(1.0, abs(w) / 2.0)
    r_, g_, b_ = (47, 163, 90) if w >= 0 else (208, 74, 58)
    bg = f"rgba({r_},{g_},{b_},{0.12 + 0.88 * strength:.2f})"
    return f'<td class="w" style="background:{bg}">{w:+.1f}</td>'


def weights_table():
    """Rows are the inputs, columns the needs, each cell the saved direct weight. Empty when the weights file is not there."""
    if not WEIGHTS.exists():
        return ""
    import json
    d = json.loads(WEIGHTS.read_text())
    head = "<tr><th></th>" + "".join(f'<th class="lv" style="background:{SCRIPT};color:#fff">{n}</th>' for n in NEED_NAMES) + "</tr>"
    rows, shown = [head], 0
    for title, items in INPUT_GROUPS:
        body = ""
        for key, words in items:
            if f"need:{NEED_NAMES[0]}|{key}" not in d:
                continue
            body += f"<tr><th>{words}</th>" + "".join(weight_cell(d.get(f"need:{n}|{key}", 0.0)) for n in NEED_NAMES) + "</tr>"
            shown += 1
        if body:
            rows.append(f'<tr class="grp2"><td colspan="{len(NEED_NAMES) + 1}">{title}</td></tr>{body}')
    legend = chips([
        ("One input, one number", "Wood, planks and stone are three separate inputs, not a sum. All inputs together are one list of numbers, each brought to about 0 to 1 so a weight means the same on each."),
        ("One weight per input per need", "A need's score is every input times its weight, added up, plus what the 12 hidden units add. Green pushes the need up, red pushes it down, a stronger colour pushes harder."),
        ("Read a row", "A row shows what one input does to all the needs. Example: if 'towers holding shots' is red under towers, having fed towers lowers the wish for more."),
        ("Read a column", "A column is one need's recipe: what makes it want to act."),
        ("A snapshot", "These are the weights as saved when this page was built. They move with every round of training, and they come from a try run, not yet a proof run."),
    ])
    return (f'<h3>What goes in, and how hard it pushes each need</h3><p class="sub">{shown} inputs, 9 needs, the real saved weights.</p>'
            f'<div class="wide">{legend}<div class="scroll"><table class="wt">{"".join(rows)}</table></div></div>')


# ---------------- training curves: one graph per standard run ----------------
PROOFS = HERE.parents[2] / "tools/concept-learner/proofs"
# (field in a curve point, label, colour, line width, tooltip)
CURVE_LINES = [
    ("score", "All three together", "#e6e8eb", 3.2, "The test score: the four test games played the three ways, mixed as in training (base alone 1, hero drill 1, everything together 2)."),
    ("base", "Base alone", WAVE, 2, "The hero does not attack: the base must hold by itself."),
    ("hero", "Hero drill", VERD, 2, "The hero with walls and repairs only, on a map with no tower."),
    ("together", "Everything together", TEST, 2, "The real game: the base and the hero."),
]


def curve_chart(d):
    pts = d.get("points", [])
    if not pts:
        return ""
    W, H, L, R, T, B = 1100, 330, 64, 24, 18, 52
    xmax = max(20, pts[-1]["round"])
    top = max(max(p.get(f, 0) for p in pts for f, *_ in CURVE_LINES), 100)
    ymax = (int(top / 100) + 1) * 100
    X = lambda rnd: L + (W - L - R) * rnd / xmax
    Y = lambda v: T + (H - T - B) * (1 - v / ymax)
    s = ""
    for v in range(0, ymax + 1, max(100, ymax // 5 // 100 * 100)):
        s += f'<line x1="{L}" x2="{W - R}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" stroke="#2d343d"/><text x="{L - 8}" y="{Y(v) + 4:.1f}" fill="#aab2bc" font-size="12" text-anchor="end">{v}</text>'
    for p in pts:
        x = X(p["round"])
        s += f'<line x1="{x:.1f}" x2="{x:.1f}" y1="{T}" y2="{H - B}" stroke="#232932"/>'
        s += f'<text x="{x:.1f}" y="{H - B + 16}" fill="#e6e8eb" font-size="12" text-anchor="middle">{p["round"]}</text>'
        s += f'<text x="{x:.1f}" y="{H - B + 31}" fill="#aab2bc" font-size="11" text-anchor="middle">{p.get("seconds", 0) / 60:.0f} min</text>'
    for field, _, colour, width, _ in CURVE_LINES:
        have = [(X(p["round"]), Y(p[field])) for p in pts if field in p]
        if len(have) > 1:
            s += f'<polyline points="{" ".join(f"{a:.1f},{b:.1f}" for a, b in have)}" fill="none" stroke="{colour}" stroke-width="{width}" stroke-linejoin="round"/>'
        s += "".join(f'<circle cx="{a:.1f}" cy="{b:.1f}" r="{width + 1.5}" fill="{colour}"/>' for a, b in have)
    sat = d.get("saturatedAt")
    if sat is not None:
        s += f'<line x1="{X(sat):.1f}" x2="{X(sat):.1f}" y1="{T}" y2="{H - B}" stroke="{ECON}" stroke-width="2" stroke-dasharray="6 5"/><text x="{X(sat) + 6:.1f}" y="{T + 12}" fill="{ECON}" font-size="12">flat from here</text>'
    s += f'<text x="{L}" y="{H - 4}" fill="#aab2bc" font-size="12">rounds of training, and minutes of training time under each test point</text>'
    return f'<svg viewBox="0 0 {W} {H}" class="pic" role="img" aria-label="Training curve">{s}</svg>'


def curve_block(path):
    import json
    d = json.loads(path.read_text())
    pts = d.get("points", [])
    if not pts:
        return ""
    rec, last = d.get("recipe", {}), pts[-1]
    title = f'Night {d.get("night", "?")}: {path.stem.replace("-", " ")}'
    state = "flat from round " + str(d["saturatedAt"]) if d.get("saturatedAt") is not None else "still running or not flat yet"
    out_sizes = ", ".join(f'x{h["scale"]}: {"held" if h.get("falls", 0) >= 99 else "falls on night " + str(h["falls"])}, {h.get("towers", "?")} towers' for h in last.get("heldOut", []))
    info = [(lab, pop, col) for _, lab, col, _, pop in CURVE_LINES] + [
        (f'Round {last["round"]}: {last["score"]:.0f}', f'Last test point: after {last["round"]} rounds, {last.get("games", 0):,} games and {last.get("seconds", 0) / 60:.0f} minutes of training. Score at the start: {pts[0]["score"]:.0f}.'),
        ("Saturation: " + state, "The curve counts as flat at the first test point after which the score gains less than 2 percent of its range over the next two points. That point plus a quarter becomes the standard training amount."),
        ("Other wave sizes", "The same brain on waves it never trained on, at the last test point: " + (out_sizes or "not measured") + "."),
        ("The recipe", f'Game numbers {rec.get("content", "?")}, bot code {rec.get("code", "?")}, {rec.get("population", "?")} versions a round, {rec.get("seedsPerRound", "?")} games each per kind, weights: {rec.get("weights", "?")}, day 1 lasts {rec.get("day1Seconds", "?")} s. Run it again and you get the same curve.'),
    ]
    result = d.get("result") or ""
    return (f'<div class="wide" style="margin-bottom:12px"><div class="line"><b>{title}</b><span class="lab">{result}</span></div>'
            f'{curve_chart(d)}{chips(info)}</div>')


def curves_section():
    files = sorted(PROOFS.glob("*.json")) if PROOFS.exists() else []
    blocks = "".join(curve_block(f) for f in files)
    if not blocks:
        return ""
    return ('<h3>How training went</h3><p class="sub">One graph per standard run. The bot is tested at the same rounds every time, on games it never trained on.</p>' + blocks)


def band(colour, big, name, title, body):
    fg = "#14171c" if colour in DARK_ON else "#fff"
    return f'<section class="band" style="border-color:{colour}"><div class="head" style="background:{colour};color:{fg}"><div class="big">{big}</div><div class="nm">{name}</div></div><div class="mid"><h2>{title}</h2>{body}</div></section>'


def group(rows):
    return '<div class="grp">' + "".join(f"<b>{label}</b>{chips(items)}" for label, items in rows) + "</div>"


REWARD = group([
    ("Paid today: the tiers", [("Night lost", "Up to about 110 points in small steps (tower kills, tower damage, the fire's lowest life), so there is a slope to climb before the first win."),
                               ("Night held", "Plus 300."),
                               ("Held clean", "Plus 300 more: no damage to the fire in the whole game so far, and no wall piece lost that night."),
                               ("Clean and fast", "Among clean nights, up to 30 for a shorter fight.")]),
    ("Paid today: the rest", [("Each tower costs", "Every tower standing is charged a fifth of its price. This took the bot from 18 towers to 2 on night 1."),
                              ("Wood banked", "Wood that reached the pile that day, and wood left at the end."),
                              ("Planks ready", "Planks made by the dawn after a clean night, or already spent on a plank tower."),
                              ("Fire, hero, walls", "Damage to the fire costs most (up to 80). Damage to the hero costs less (up to 15), his death 60. Wall damage and lost pieces cost a little. The hero's own damage earns, under what towers earn.")]),
    ("Decided, not built yet", [("Safer", "Closed wall lines still standing between the monsters and the base; a line with one piece gone counts as down. It will count more than speed."),
                                ("Towers missing", "Closing the count of towers missing tonight, then for the next night, capped at the need. It replaces the flat charge per tower and waits for the coverage arithmetic."),
                                ("Economy carries the night", "Makers gave at least what the towers used; a few points when the flow grows and per upgrade that works."),
                                ("Losses and repairs", "A tower or wall lost costs by its price; repairing or rebuilding quickly earns a good part back. A maker that delivers nothing is a small minus."),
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
    css = TEMPLATE.read_text().split("<style>")[1].split("</style>")[0] + CSS_EXTRA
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
<div class="wide">{loop_drawing()}{loop_legend}</div>
{curves_section()}
<h3>You give this once, the rest runs alone</h3>
{cols}
<h3>The nine nights, one card each</h3>
<p class="sub">You agreed the cards on 23 Nov, with fire moved before the ox. Night 1 is tuned; the others get their counts from the loop.</p>
{nights}
<h3>What keeps it correct</h3>
{chips(GUARDS)}
<h3>Your calls</h3>
{question_cards()}
<h3>The brain it trains</h3>
<div class="wide">{network_drawing()}{chips(NET_CHIPS)}</div>
{weights_table()}
{band(ECON, "+", "The reward", "The same every night; only the computed targets change.", REWARD)}
<details><summary>Where this comes from</summary><ul>
<li>Your decisions: docs/DESIGN.md, entries of 23 Nov 2026.</li>
<li>The network, the reward and the stages: tools/concept-learner.</li>
<li>The scripts, the bench and the small tests: tools/headless and make bots-test.</li>
<li>The ideas explained one by one, with their data engineering twins: docs/how-the-game-runs.html.</li>
</ul></details>
</main></body></html>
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
