"""The bot chapter's item "Other ways to learn, and why ours": seven methods in seven small pictures, then a table of what decided it.

Read from files: the recipe and Learn.cs (lesson_search.numbers), the threads (Program.cs), the choices (the newest saved brain), the
decision step (PlanBot.cs). No document compares the methods, so every mark in the table says it is our reasoning.
"""
import html
import json
import random
import re

from lesson_findsmash import AMBER, BLUE, CARD, DIM, GREEN, LINE, PURPLE, RED, TXT, WHITE, S, ar, cross, dot, ln, r, t, tip
from lesson_search import ROOT, cloud, numbers, ring

E = html.escape
OUR = " (Our reasoning.)"


def box(x, y, w, h, label, col):
    return r(x, y, w, h, CARD, col, 4) + t(x + w / 2, y + h / 2 + 3, label, WHITE, 8, weight=700)


def g_cem():
    b = ring(86, 46, 58, 36, DIM)
    for x, y in cloud(random.Random(2), 86, 46, 22, 26):
        b += dot(x, y, 2.2, GREEN if x > 100 and y < 52 else DIM)
    return S(b + dot(86, 46, 4, "#7a5a24") + ar(90, 45, 112, 39, AMBER, 1.8) + dot(116, 38, 5, AMBER) + t(100, 100, "a cloud, the best kept, the guess moves", TXT, 8))


def g_breed():
    def brain(x, y, cols):
        return "".join(r(x + i * 12, y, 10, 14, c, None, 2) for i, c in enumerate(cols))
    b = brain(14, 14, [BLUE] * 4) + brain(138, 14, [PURPLE] * 4) + ar(42, 32, 88, 54, LINE) + ar(158, 32, 112, 54, LINE)
    return S(b + brain(77, 58, [BLUE, PURPLE, AMBER, PURPLE]) + t(100, 84, "orange: changed at random", AMBER, 7.5) + t(100, 100, "two parents, one child", TXT, 8))


def g_dice():
    b = r(12, 24, 34, 34, CARD, WHITE, 5) + "".join(dot(x, y, 3, WHITE) for x, y in ((20, 32), (38, 32), (29, 41), (20, 50), (38, 50)))
    b += ar(50, 41, 70, 41, LINE) + box(74, 31, 48, 20, "wall", BLUE) + ar(126, 41, 142, 41, LINE) + box(146, 31, 44, 20, "good", GREEN)
    return S(b + ln(168, 54, 168, 74, GREEN) + ln(168, 74, 98, 74, GREEN) + ar(98, 74, 98, 54, GREEN) + t(133, 86, "wall: a little more likely", GREEN, 7.5) + t(100, 102, "the choice is rolled, then judged", TXT, 8))


def g_value():
    b = ""
    for i, (n, v) in enumerate((("camp", 62), ("tower", 80), ("wall", 35))):
        y = 14 + i * 22
        b += t(48, y + 11, n, WHITE, 8, "end") + r(54, y, v * 1.4, 15, GREEN if v == 80 else DIM, None, 2) + t(60 + v * 1.4, y + 11, str(v), WHITE, 8, "start", 700)
    return S(b + t(100, 100, "guess each choice's worth, take the best", TXT, 8))


def g_copy():
    b = box(12, 18, 74, 44, "", BLUE) + box(114, 18, 74, 44, "", PURPLE)
    for x, c in ((12, BLUE), (114, PURPLE)):
        b += r(x + 10, 30, 12, 12, c, None, 1) + r(x + 30, 44, 12, 12, c, None, 1) + r(x + 52, 28, 12, 12, c, None, 1)
    return S(b + ar(90, 40, 110, 40, LINE) + t(49, 76, "your base", BLUE, 8) + t(151, 76, "the bot's", PURPLE, 8) + t(100, 100, "do what the person did", TXT, 8))


def g_ahead():
    b = dot(18, 48, 5, AMBER)
    for i, y in enumerate((20, 48, 76)):
        b += ln(23, 48, 78, y, GREEN if i == 1 else DIM) + dot(82, y, 4, GREEN if i == 1 else DIM)
        for j, d in enumerate((-9, 9)):
            good = i == 1 and j == 0
            b += ln(86, y, 140, y + d, GREEN if good else DIM) + dot(144, y + d, 3, GREEN if good else DIM)
    return S(b + t(152, 42, "best end", GREEN, 8, "start", 700) + t(100, 102, "try the futures, then choose", TXT, 8))


def g_rules():
    b = r(14, 14, 172, 64, "#0b0d10", DIM, 4)
    for i, c in enumerate(("if no camp: build a camp", "else if towers < 3: a tower", "else: a wall")):
        b += f'<text x="24" y="{34 + i * 16}" fill="{WHITE}" font-size="9" font-family="Menlo,monospace">{E(c)}</text>'
    return S(b + t(100, 100, "a person writes every rule", TXT, 8))


def facts():
    n = numbers()
    newest = json.loads((ROOT / "tools/concept-learner/proofs" / n["file"]).read_text())
    n["choices"] = None
    path = ROOT / newest["recipe"].get("stateFile", "")
    if path.is_file():
        keys = json.loads(path.read_text())["mean"]
        n["choices"] = len({k.split("|")[0] for k in keys if re.match(r"(need|hero):[a-z]+\|", k)})
    assert n["choices"], "the newest curve names no saved brain, so the choices cannot be counted"
    src = (ROOT / "tools/concept-learner/Program.cs").read_text()
    n["threads"] = int(re.search(r"int Threads = (\d+)", src).group(1))
    assert "it acts once a second" in (ROOT / "tools/headless/PlanBot.cs").read_text(), "the bot's decision step changed"
    return n


def methods(n):
    return [
        (g_cem, "Ours, cross-entropy: keep the best of a cloud", "The cross-entropy method. Copies are nudged around a best guess, the best are kept, and the guess moves toward them. Drawn step by step in idea 2. Data twin: a settings search that keeps the top results and tries around them."),
        (g_breed, "Genetic, evolution: breed and mutate", "Genetic algorithms make a child from two good brains and change a few numbers at random. Evolution strategies are closer still to ours: a cloud too, but every copy pulls the guess, by how well it scored. Ours keeps the top group and ignores the rest."),
        (g_dice, "Policy gradient: roll dice, favour what worked", "Policy gradient, the family of PPO. The brain gives each choice a chance, such as wall 30%, and rolls. A choice followed by a good score becomes a little more likely, say 32%. It learns from every choice in a game, with the maths of slopes (gradients). Data twin: a page that sends a little more traffic to the version that sells."),
        (g_value, "Value learning: guess each choice's worth", "Value learning, such as Q learning or DQN. It learns a number for how good each choice is right now, and picks the highest. Example: tower 80, camp 62, so a tower. Data twin: a query planner that estimates the cost of each plan and takes the cheapest."),
        (g_copy, "Imitation: copy a person's games", "Imitation. It learns to do what a person did in the same situation. Your own base on the abbey would be the teacher. It needs your games recorded as choices, and it copies your mistakes too. Data twin: a model trained on rows a person labelled."),
        (g_ahead, "Tree search: look ahead before each choice", "Monte Carlo tree search. Before each choice it plays several futures in the simulator and takes the one that ends best. No training, but every choice costs many played futures. Data twin: a dry run of several plans before running one."),
        (g_rules, "No learning: rules by hand", "A person writes what to do in each case. Our scripts that place and feed buildings work this way, and so did the older plan bots. Data twin: a long CASE WHEN."),
    ]


Y, H, N, O = "yes", "half", "no", "none"
MARK = {Y: ("&#10003;", GREEN), H: ("~", AMBER), N: ("&#10007;", RED), O: ("&middot;", TXT)}


def table_rows(n):
    secs = "written in Learn.cs"
    return [
        ("What decided it", None, None),
        ("Fine with a score that comes late", f"Our score is worked out after the whole game ({secs}), long after a choice. A tower built at second 60 is only proved at night. Methods that learn choice by choice must guess which one earned it." , (Y, Y, H, H, Y, H, Y)),
        ("Enough for our small brain", f'{n["weights"]:,} numbers rank {n["choices"]} choices, read from the saved brain. The bot acts once a second of game. Every method can handle that, so this one does not separate them.', (Y,) * 7),
        ("Fast on this Mac, no graphics card", f'{n["threads"]} games run at once (Program.cs). Measured, docs/bot-method.md: the network takes 0.0% of a round, so a graphics card would change nothing. Looking ahead must play many futures for each choice.', (Y, Y, Y, Y, Y, N, Y)),
        ("Same brain, same score", "Training repeats bit for bit (docs/bot-method.md), so two versions compare fairly. Methods that roll dice while training score the same brain differently from game to game. Looking ahead usually draws its futures at random.", (Y, Y, N, H, Y, N, Y)),
        ("Few settings to tune", f'Ours: {n["pop"]} copies, the best {n["keep"]} kept, {n["new"]:.0%} of the new guess, and the width of the cloud. The gradient and value methods have several more, such as how big each learning step is. Hand rules are all settings.', (Y, H, N, N, H, H, N)),
        ("Readable, and easy to nudge by hand", "Each weight has a name, so the bot prints advice, and a weight can be nudged by hand once (lean.json and the lean mode in Learn.cs). A brain of the same shape trained another way could be read too.", (Y, Y, Y, H, Y, N, Y)),
        ("Finds its own way to play", "It can find a play nobody wrote or showed it.", (Y, Y, Y, Y, N, Y, N)),
        ("What ours costs", None, None),
        ("Learns from single choices in a game", "Ours only sees the final score of a game. If 1 of 50 choices was bad, it is not told which.", (N, N, Y, Y, Y, O, O)),
        ("Needs few games", f'Ours plays {n["games"]} games a round. The gradient and value methods reuse each game more, but need many too. Looking ahead plays its games at every choice instead.', (N, N, H, H, Y, N, Y)),
        ("Works with a much bigger brain", "Nudging millions of numbers blindly finds little; a slope tells each number which way to move.", (N, N, Y, Y, Y, O, O)),
    ]


CSS = """
.seven { display:grid; grid-template-columns:repeat(4,1fr); gap:10px; } .seven .tx { font-size:14px; margin:6px 0 0; } .seven > div { min-width:0; } .seven .tip { display:block; } .seven a { color:#e6e8eb; }
.why { border-collapse:collapse; width:100%; margin-top:14px; font-size:14px; } .why td, .why th { padding:4px 3px; text-align:center; border-bottom:1px solid #2d343d; } .why td:first-child, .why th:first-child { text-align:left; }
.why .m { font-size:17px; font-weight:800; } .why .g td { color:#aab2bc; font-size:12px; font-weight:800; text-transform:uppercase; padding-top:12px; } .why .ours { background:#24303a; }
@media (max-width:1000px) { .seven { grid-template-columns:repeat(2,1fr); } } @media (max-width:600px) { .seven { grid-template-columns:1fr; } }
"""


def item(number):
    n = facts()
    ms = methods(n)
    cells = ""
    for i, (draw, line, more) in enumerate(ms, 1):
        link = ' <a href="#bot-search">See it step by step</a>' if i == 1 else ""
        cells += f'<div>{draw()}<p class="tx">{tip(f"<b>{i}.</b> {E(line)}", E(more))}{link}</p></div>'
    rows = "<tr><th></th>" + "".join(f'<th{" class=ours" if i == 1 else ""}>{i}</th>' for i in range(1, 8)) + "</tr>"
    for label, why, marks in table_rows(n):
        if marks is None:
            rows += f'<tr class="g"><td colspan="8">{E(label)}</td></tr>'
            continue
        rows += "<tr><td>" + tip(E(label), E(why + OUR.replace("Our", "The marks are our"))) + "</td>" + "".join(
            f'<td{" class=ours" if i == 0 else ""}><span class="m" style="color:{MARK[m][1]}">{MARK[m][0]}</span></td>' for i, m in enumerate(marks)) + "</tr>"
    notes = [
        ("How it was really chosen: the older learner already used it, and no comparison is written down.", "Learn.cs says the learning has the same shape as tools/learner. We found no comparison in docs/bot-method.md, STATE.md or Learn.cs. So the table explains why it fits, it is not a measured contest."),
        ("When we would switch: a much bigger brain, or choices on every step of the game.", "Then learning from each choice would pay for its maths, and method 3 is the usual next one." + OUR),
    ]
    return (f'<div class="par" id="bot-methods"><span class="q"><span class="num">{number}</span>Other ways to learn, and why ours</span><div class="seven">{cells}</div>'
            f'<table class="why">{rows}</table><p class="tx">&#10003; yes, ~ partly, &#10007; no, &middot; no learning at all. The column numbers are the pictures. The marks are our reasoning, not measured.</p>'
            f'<div class="notes3">{"".join(tip(E(a), E(b)) for a, b in notes)}</div></div>')
