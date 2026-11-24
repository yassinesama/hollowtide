"""Lesson of 23 Nov for docs/how-the-game-runs.html: how we teach a bot to play, idea by idea, each with its data engineering twin.

Facts: docs/DESIGN.md entries of 23 Nov 2026 (the network decides what, scripts decide how; reward tiers; action masking; coverage;
the economy planner; stages; every fault becomes a small test), tools/concept-learner (Chooser.cs, Learn.cs, Program.cs Reward),
and the measured numbers of that day: tools/concept-learner/out/bench.txt and bench-time.txt (timed bench), the concept learner's
reports (1,048 games a minute on 10 threads; 2 fed arrow towers kill 19 of 88 runners; the fire mended for 3,030 damage on a life
of 500), shift-audit's quick lane (build 18 s, test game 6 s, fault tests 16 s).
"""
import html
import re

from lesson_findsmash import (AMBER, BLUE, CARD, DIM, GREEN, LINE, PURPLE, RED, TEAL, TXT, WHITE, S, ar, cross, dot, ln, r, t, tip)

import lesson_methods
import lesson_search

E = html.escape


def box(x, y, w, h, label, col, sub=None):
    b = r(x, y, w, h, CARD, col, 4) + t(x + w / 2, y + (h / 2 if sub is None else h / 2 - 3) + 3, label, WHITE, 7.5, weight=700)
    if sub:
        b += t(x + w / 2, y + h / 2 + 8, sub, TXT, 6.5)
    return b


# 1 learning by playing
def g_loop():
    b = box(10, 14, 52, 26, "play", GREEN, "1,048 games/min") + box(74, 14, 52, 26, "score", AMBER, "each game") + box(138, 14, 52, 26, "keep best", PURPLE, "12 of 48")
    b += ar(62, 27, 72, 27) + ar(126, 27, 136, 27)
    b += ln(164, 40, 164, 62, LINE) + ln(164, 62, 36, 62, LINE) + ar(36, 62, 36, 42, LINE)
    b += t(100, 58, "mix the best, play again", TXT, 7)
    b += t(100, 84, "nobody tells it how to play", WHITE, 8, weight=700) + t(100, 98, "it only learns what scored well", TXT, 7.5)
    return S(b)


def d_loop():
    b = t(100, 12, "tuning a job by sweeping its settings", TXT, 7.5)
    for i in range(8):
        good = i in (2, 5)
        b += r(14 + i * 22, 22, 16, 30, GREEN if good else CARD, GREEN if good else DIM, 2, 1 if good else 0.8)
    b += t(100, 66, "run every setting, read the run time", TXT, 7.5) + t(100, 80, "keep the best two, try around them", GREEN, 7.5, weight=700)
    b += t(100, 98, "a sweep, repeated", TXT, 7)
    return S(b)


# ---------------- shapes shared by a game drawing and its data twin ----------------

def lines(rows):
    """Text lines under a shape: (y, text, colour, size, bold)."""
    return "".join(t(100, y, s, c, size, weight=700 if bold else 400) for y, s, c, size, bold in rows)


def tree(top, topsub, kids, kidsub, mid, foot):
    """One box on top that picks one of three boxes below."""
    b = box(60, 8, 80, 24, top, AMBER, topsub)
    for i, n in enumerate(kids):
        x = 12 + i * 62
        b += box(x, 56, 52, 24, n, PURPLE, kidsub) + ar(100, 32, x + 26, 54, LINE, 1)
    return S(b + lines([(46, mid, TXT, 7, False), (96, foot, WHITE, 7.5, True)]))


def two_into_one(a, asub, b2, bsub, out, foot):
    """Two sources feeding one reader."""
    b = box(10, 12, 84, 34, a, BLUE, asub) + box(106, 12, 84, 34, b2, GREEN, bsub)
    b += ar(52, 46, 90, 70, LINE, 1) + ar(148, 46, 110, 70, LINE, 1) + box(60, 70, 80, 24, out, AMBER)
    return S(b + lines([(106, foot, TXT, 7.5, False)]))


def vbars(title, vals, labels, col, foot):
    """Upright bars in percent; the last one, past the need, is greyed."""
    b = t(100, 11, title, TXT, 7)
    for i, (v, lab) in enumerate(zip(vals, labels)):
        x = 22 + i * 34
        b += r(x, 84 - v * 0.6, 22, v * 0.6, col if i < len(vals) - 1 else DIM, None, 2) + t(x + 11, 80 - v * 0.6, f"{v}%", WHITE, 7, weight=700)
        b += t(x + 11, 94, lab, TXT, 6)
    return S(b + lines([foot]))


def choice(title, a, asub, averb, b2, bsub, bverb, foot):
    """The same thing worth doing in one case and not in the other."""
    b = t(100, 11, title, TXT, 6.8) + box(10, 20, 84, 44, a, GREEN, asub) + box(106, 20, 84, 44, b2, RED, bsub)
    b += t(52, 78, averb, GREEN, 8, weight=700) + t(148, 78, bverb, RED, 8, weight=700)
    return S(b + lines([(100, foot, TXT, 7, False)]))


def chain(steps, rows):
    """Five small boxes in a row, joined by arrows."""
    b = ""
    for i, (n, c) in enumerate(steps):
        x = 6 + i * 39
        b += r(x, 18, 34, 24, CARD, c, 3) + t(x + 17, 33, n, WHITE, 6.2, weight=700)
        if i:
            b += ar(x - 5, 30, x - 1, 30, LINE, 1)
    return S(b + lines(rows))


def hbars(title, rows3, unit, rows):
    """Three lying bars, a value at the end of each."""
    b = t(100, 11, title, TXT, 7.5)
    for i, (n, s, c) in enumerate(rows3):
        y = 22 + i * 20
        b += t(64, y + 9, n, TXT, 6.8, "end") + r(68, y, s * 2.4, 13, c, None, 2) + t(72 + s * 2.4, y + 10, f"{s} {unit}", WHITE, 7.5, "start", 700)
    return S(b + lines(rows))


def stairs(title, st, rows):
    """Three steps that grow: (name, small line or None, colour)."""
    b = t(100, 11, title, TXT, 7.5)
    for i, (n, sub, c) in enumerate(st):
        x, top = 8 + i * 64, 22 + (2 - i) * 10
        b += r(x, top, 58, 30 + i * 10, CARD, c, 3) + t(x + 29, top + (14 if sub else 18), n, WHITE, 7.5, weight=700)
        if sub:
            b += t(x + 29, top + 25, sub, TXT, 6.2)
    return S(b + lines(rows))


def strip(title, label, legend, kept, foot):
    """Work in equal pieces with a check after each, and what is kept between them."""
    b = t(100, 11, title, TXT, 7.5)
    for i in range(4):
        x = 10 + i * 46
        b += r(x, 20, 30, 22, CARD, GREEN, 3) + t(x + 15, 34, label, WHITE, 7, weight=700) + r(x + 32, 24, 10, 14, CARD, AMBER, 2)
    b += t(100, 54, legend, TXT, 6.8) + box(30, 62, 140, 22, kept, PURPLE)
    return S(b + lines([(100, foot, WHITE, 7.5, True)]))


# 2 what and how
def g_hier():
    return tree("the network", "what matters now", ["towers", "supply", "walls"], "a script", "picks one need", "each script knows where and how to build")


def d_hier():
    return tree("the scheduler", "which job, when", ["extract", "load", "report"], "job code", "starts one job", "the scheduler never writes the SQL itself")


# 3 one neuron
def g_neuron():
    rows = [("towers missing 1.0", "x 0.9", GREEN, 20), ("runners come 1", "x 0.4", GREEN, 48), ("wood is low 0.5", "x -0.3", RED, 76)]
    b = ""
    for lab, w, col, y in rows:
        b += dot(72, y, 4, BLUE) + t(66, y + 3, lab, TXT, 6.5, "end") + ln(76, y, 138, 48, col, 1.6) + t(100, (y + 48) / 2 - 6, w, col, 7, weight=700)
    b += dot(144, 48, 7, PURPLE) + t(170, 44, "towers", WHITE, 7.5, weight=700) + t(170, 55, "1.15", AMBER, 9, weight=700)
    b += t(100, 100, "0.9 + 0.4 - 0.15 = 1.15: one score for one need", TXT, 7)
    return S(b)


def d_neuron():
    code = ["SELECT need,", "  0.9 * towers_missing", "+ 0.4 * runners_come", "- 0.3 * wood_low AS score", "ORDER BY score DESC"]
    b = r(10, 10, 180, 74, "#0b0d10", DIM, 4)
    for i, c in enumerate(code):
        b += f'<text x="18" y="{25 + i * 12}" fill="{AMBER if "score" in c else WHITE}" font-size="8" font-family="Menlo,monospace">{E(c).replace(" ", chr(160))}</text>'
    b += t(100, 100, "a weighted score per row, highest first", TXT, 7.5)
    return S(b)


# 4 hidden layer
def g_hidden():
    b = ""
    for i in range(4):
        b += dot(30, 20 + i * 22, 4, BLUE)
    for j in range(3):
        b += dot(100, 30 + j * 24, 5, AMBER)
    for k in range(3):
        b += dot(170, 30 + k * 24, 5, PURPLE)
    for i in range(4):
        for j in range(3):
            b += ln(34, 20 + i * 22, 95, 30 + j * 24, AMBER, 0.5)
    for j in range(3):
        for k in range(3):
            b += ln(105, 30 + j * 24, 165, 30 + k * 24, AMBER, 0.5)
    b += t(30, 104, "facts", BLUE, 7, weight=700) + t(100, 104, "12 hidden units", AMBER, 7, weight=700) + t(170, 104, "needs", PURPLE, 7, weight=700)
    b += t(100, 12, "a unit fires on a mix: a tank comes AND wood is low", TXT, 6.5)
    return S(b)


def d_hidden():
    b = box(10, 14, 56, 22, "tank_comes", BLUE) + box(10, 46, 56, 22, "wood_low", BLUE)
    b += ar(66, 25, 96, 40, LINE, 1) + ar(66, 57, 96, 44, LINE, 1)
    b += box(98, 30, 92, 24, "tank_and_low_wood", AMBER)
    b += t(100, 78, "a derived column built from two others", WHITE, 7.5, weight=700) + t(100, 92, "the model can now weigh the pair", TXT, 7.5)
    return S(b)


# 5 facts plus computed answers
def g_facts():
    return two_into_one("raw numbers", "wood 110, 4 min left", "computed", "one more camp: +175", "the network", "it learns the judgment, not the arithmetic")


def d_facts():
    return two_into_one("raw table", "scan every row", "summary table", "kept up to date", "the report", "compute once what every reader needs")


# 6 action masking
def g_mask():
    needs = [("towers", True), ("supply", True), ("income", False), ("walls", True)]
    b = t(100, 12, "before the network is asked", TXT, 7.5)
    for i, (n, ok) in enumerate(needs):
        x = 12 + i * 46
        b += r(x, 22, 40, 26, CARD, GREEN if ok else RED, 4, 1 if ok else 0.6) + t(x + 20, 38, n, WHITE if ok else TXT, 7.5, weight=700)
        if not ok:
            b += cross(x + 20, 35, 9, RED)
    b += t(100, 66, "income: 0 camp spots left, so it is hidden", RED, 7.5, weight=700)
    b += t(100, 82, "the highest score among the rest acts", TXT, 7.5) + t(100, 98, "it is never punished for the impossible", TXT, 7)
    return S(b)


def d_mask():
    b = box(10, 14, 60, 26, "a write", BLUE, "ship_date < order_date") + ar(70, 27, 96, 27, RED) + box(98, 14, 56, 26, "constraint", RED, "refused")
    b += cross(172, 27, 7, RED)
    b += t(100, 62, "the bad row never reaches the table", WHITE, 7.5, weight=700)
    b += t(100, 78, "so nothing downstream has to cope with it", TXT, 7.5) + t(100, 96, "check before, not after", TXT, 7)
    return S(b)


# 7 reward and gaming the metric
def g_reward():
    tiers = [("lost", 110, RED), ("held", 410, AMBER), ("held clean", 710, GREEN), ("clean and safe", 810, TEAL)]
    b = t(100, 11, "points for a night", TXT, 7.5)
    for i, (n, v, c) in enumerate(tiers):
        y = 18 + i * 15
        b += r(70, y, v / 810 * 120, 11, c, None, 2) + t(66, y + 8, n, TXT, 6.5, "end")
    b += t(100, 88, "it once held night 1 by mending the fire:", RED, 7, weight=700) + t(100, 100, "3,030 damage taken on a life of 500", RED, 7, weight=700)
    return S(b)


def d_reward():
    b = box(10, 12, 84, 30, "target", AMBER, "rows loaded per day") + box(106, 12, 84, 30, "what happened", RED, "duplicates loaded")
    b += ar(94, 27, 104, 27, RED)
    b += t(100, 62, "a number people are paid on gets gamed", WHITE, 7.5, weight=700)
    b += t(100, 78, "measure the result you want (distinct, correct)", TXT, 7.5) + t(100, 94, "and close each loophole when it shows", TXT, 7.5)
    return S(b)


# 8 coverage
def g_cover():
    return vbars("100 runners come: how much of the wave is covered", [30, 55, 80, 100, 100], ["arrows", "+1 volley", "+2 volley", "+3 volley", "+4 volley"], GREEN,
                 (106, "first volley +25, second +25, third +20, fourth 0", AMBER, 7, True))


def d_cover():
    return vbars("workers added to drain a queue", [40, 75, 95, 100, 100], ["1", "2", "3", "4", "5"], BLUE,
                 (106, "past what the load needs, a worker adds nothing", TXT, 7, False))


# 9 payback
def g_pay():
    return choice("one more lumber camp: 45 wood + 10 belt pieces = 65", "4 minutes left", "brings 240, net +175", "build it",
                  "1 minute left", "brings 60, net -5", "keep the wood", "the script counts it; the bot gets the answer")


def d_pay():
    return choice("building an index costs 10 minutes", "1,000 lookups ahead", "saves hours", "build it",
                  "3 lookups ahead", "costs more than it saves", "just scan", "worth it only if enough use comes before the end")


# 10 fault to test
def g_test():
    return chain([("lost game", RED), ("find why", AMBER), ("tiny scene", BLUE), ("test fails", RED), ("fix", GREEN)],
                 [(60, "a tower with no arrows: the fire, one camp,", TXT, 7, False), (71, "a road, one tower to build. Not a whole game.", TXT, 7, False),
                  (90, "build 18 s, test game 6 s, fault tests 16 s", GREEN, 7.5, True), (102, "this morning each waited 10 minutes", TXT, 6.5, False)])


def d_test():
    return chain([("bad report", RED), ("find why", AMBER), ("5 rows", BLUE), ("test fails", RED), ("fix", GREEN)],
                 [(62, "the smallest rows that show the bug,", TXT, 7.5, False), (74, "kept as a test that runs on every change", TXT, 7.5, False),
                  (96, "the bug cannot come back unseen", WHITE, 7.5, True)])


# 11 the bot as a measuring tool
def g_bench():
    return hbars("10 runners held at a wall: seconds to clear", [("2 arrow towers", 48, RED), ("2 ballistas", 28, AMBER), ("2 volleys", 14, GREEN)], "s",
                 [(92, "the wall takes 550, 235 and 125 damage", TXT, 7, False), (104, "numbers decide the wave, not a feeling", WHITE, 7.5, True)])


def d_bench():
    return hbars("a load test before sizing the cluster", [("4 workers", 48, RED), ("8 workers", 28, AMBER), ("16 workers", 14, GREEN)], "min",
                 [(98, "measure first, then choose", WHITE, 7.5, True)])


# 12 stages
def g_stage():
    return stairs("what the bot may build, opened step by step", [("stage 1", "wood, arrow towers", GREEN), ("stage 2", "planks, volley", AMBER), ("later", "stone, the rest", DIM)],
                  [(84, "and one night at a time: night 1 first", WHITE, 7.5, True), (98, "then night 2 forces the volley", TXT, 7, False)])


def d_stage():
    return stairs("moving a pipeline to a new system", [("1 table", None, GREEN), ("5 tables", None, AMBER), ("all", None, DIM)],
                  [(84, "prove the small case, then widen", WHITE, 7.5, True), (98, "a failure tells you exactly what broke", TXT, 7, False)])


# 13 how a training run is organised
def g_run():
    return strip("training never starts over by itself", "4 min", "green: train on new games. amber: test on 4 kept apart",
                 "the weights are saved and carried on", "a fresh start only when the choices change")


def d_run():
    return strip("a long job that saves where it is", "batch", "green: process a batch. amber: check on held back rows",
                 "a checkpoint after every batch", "a crash or a pause loses nothing")


# 14 one brain, several jobs
def g_heads():
    return tree("one brain", "the same facts", ["base needs", "hero jobs", "sword or bow"], "an output", "every output reads all the facts", "the hero sees the towers, the towers see the hero")


def d_heads():
    return tree("one cleaned layer", "built once", ["sales tables", "stock tables", "finance tables"], "an output", "every output reads the same clean data", "fix a source once and every output gains")


# 15 who earned the win
def g_credit():
    return two_into_one("the towers", "killed 40", "the hero", "killed 16", "one score", "who earned it? train some games with the hero silent")


def d_credit():
    return two_into_one("the email", "opened", "the advert", "clicked", "one sale", "who caused it? switch one off and measure")


# 16 learning new without forgetting old
def g_forget():
    return stairs("each new night is added, none is dropped", [("night 1", "still played", GREEN), ("night 2", "still played", AMBER), ("night 3", "the new one", RED)],
                  [(84, "every training game replays the earlier nights", WHITE, 7.5, True), (98, "so night 3 cannot quietly lose night 1", TXT, 7, False)])


def d_forget():
    return stairs("a pipeline that keeps growing", [("report 1", "still checked", GREEN), ("report 2", "still checked", AMBER), ("report 3", "the new one", RED)],
                  [(84, "old reports are rerun on every change", WHITE, 7.5, True), (98, "so a new one cannot quietly break them", TXT, 7, False)])


# 17 apart or together
def g_apart():
    return choice("a brain for the base and the hero: two ways", "one brain, trained together", "each learns what the other does", "our way",
                  "two brains, joined later", "each learned beside a partner who changed", "they clash", "if apart: freeze one, then train the other")


def d_apart():
    return choice("two services that must work together", "one contract, tested together", "drift shows the same day", "safe",
                  "built apart, joined at the end", "the interfaces have drifted", "painful", "integrate early and often")


STEPS = [
    ("A bot that learns by playing", g_loop, d_loop,
     "This is reinforcement learning. Nobody shows the bot how to play. It plays, each game gets a score, and the ways of playing that scored best are kept and mixed. We run 48 versions a round and keep the best quarter, about 1,048 games a minute on 10 processor cores. The method has a name: the cross-entropy method.",
     "A settings sweep for a slow job: run it with many settings, keep the best, try around them, repeat.",
     "Reinforcement learning: learning from a score, with no examples of right answers. Round: 48 versions each play the same games. A graphics card would not help: the time goes in playing the games, and the network is tiny."),
    ("The network decides what, scripts decide how", g_hier, d_hier,
     "This is hierarchical reinforcement learning. The network only ranks 8 needs (towers, supply, walls, income, repair, rebuild, grow, upgrade). A script per need knows where and how: a lumber camp only by 4 trees of its own, out of archers' reach; a tower always fed from a shared belt. The first version let the network place every building itself, about 50 free choices, and it learned nothing useful.",
     "A scheduler decides which job runs and when. It never writes the job's SQL. Two layers, two kinds of knowledge.",
     "Also called a high level policy with scripted low level controllers. Yassine's words: we have to box the execution because it has too much liberty."),
    ("A neuron is one weighted sum", g_neuron, d_neuron,
     "Each need has one neuron. It multiplies every fact by a weight and adds up. Towers missing 1.0 times 0.9, plus runners coming 1 times 0.4, minus low wood 0.5 times 0.3, gives 1.15. The highest score acts first. Learning means finding good weights.",
     "A scoring query: a weighted sum of columns, ordered by score.",
     "A weight is how much one fact pushes one need up or down. Because each weight reads like advice, the bot prints what it would tell a player."),
    ("A hidden layer learns combinations", g_hidden, d_hidden,
     "One sum per need cannot say that two facts together mean something. So 12 extra neurons sit in the middle. Each fires on a mix, such as a tank coming while wood is low, and the needs read them too. That middle part starts at zero, so nothing learned before is lost.",
     "A derived column built from two others, so the model can weigh the pair and not only each one.",
     "Hidden layer: neurons between the inputs and the outputs. Ours has 12 units; the whole network is a few thousand numbers."),
    ("Give it facts, and the answers a script can compute", g_facts, d_facts,
     "The network sees plain numbers: wood in the pile, supply against use, towers ready. It also gets exact answers a script works out for it, such as what one more lumber camp nets before the night. A small network learns arithmetic slowly and roughly; a script does it at once. The network keeps the judgment.",
     "A summary table kept up to date beside the raw table: readers get the computed number, not a scan each time.",
     "In machine learning this is called feature engineering. Rule of thumb: compute what can be computed, learn what is judgment."),
    ("Hide what cannot be done", g_mask, d_mask,
     "This is action masking. Before the network chooses, each script says whether its action is possible. With no camp spot left, more income is hidden and the next need acts. The network is never punished for an impossible choice, and the number of spots left is one more fact it sees.",
     "A constraint that refuses a bad row before it is written, so nothing downstream has to cope with it.",
     "On the abbey the income script finds 14 camp spots in all, then says no."),
    ("What you pay for is what you get", g_reward, d_reward,
     "The reward is the bot's only teacher, so it has tiers: a lost night earns little, a held night more, a night held clean (fire untouched, no wall piece lost) more again. Before the tiers were right the bot held night 1 by mending the fire non stop, taking 3,030 damage on a life of 500. It did exactly what the score paid for. That hole in the rules was real, and it is closed now.",
     "A target on rows loaded per day gets met with duplicates. Measure the result you want, and close each loophole when it shows.",
     "Reward shaping: small points on the way (towers that fired, damage dealt, an economy that grows) so there is a slope to climb before the first win. Losses cost points; a wall broken by a boss made to break walls costs less."),
    ("Coverage, with shrinking returns", g_cover, d_cover,
     "Before a night the scripts work out how much killing power the wave needs and how much the standing towers already give. The first tower that fills the gap earns a lot, the next less, and past full coverage nothing. So the bot learns to add the first volley against a swarm, not a tenth arrow tower.",
     "Workers added to drain a queue: the first ones change everything, and past what the load needs one more adds nothing.",
     "Also called marginal gain or diminishing returns. The percentages in the drawing show the idea; the real ones come from the monsters' and towers' own rows."),
    ("Payback: build early only if it pays before the night", g_pay, d_pay,
     "A lumber camp costs 45 wood plus its belt, about 65 in all, and gives 1 wood a second. With 4 minutes left it brings 240, a gain of 175. With 1 minute left it brings 60, a loss of 5. A script plays the day forward on paper for 0, 1, 2 or more camps and keeps the count that leaves the most fed towers at nightfall.",
     "An index costs time to build. It pays only if enough lookups come before the table is dropped.",
     "A build order calculation. Before it existed the bot built 12 camps on day 1: they delivered nothing, so the wood is low signal never dropped."),
    ("Every fault becomes a small test first", g_test, d_test,
     "When the bot loses we find why, rebuild the situation small, write a test that fails on today's bot, fix the script, and check that the test still fails on the version before. Then it trains again. The tests run on every bot change in seconds, so a fix cannot be undone unseen.",
     "The smallest rows that show a bug, kept as a test in the pipeline's checks.",
     "Test first: Yassine's rule of 23 Nov. One group of tests per concept, a few combined ones."),
    ("The bot measures the game", g_bench, d_bench,
     "The bot is a measuring tool for balance. A bench puts towers behind a wall and times each kind on the same crowd. On 10 runners held at a wall: 2 arrow towers need 48 seconds, 2 ballistas 28, 2 volleys 14, and the wall takes 550, 235 and 125 damage. Night 1 was then designed so that 2 arrow towers win it clean and 1 loses.",
     "A load test before sizing a cluster: measure, then choose.",
     "Each loss ends with a verdict: brain (the network chose badly), body (a script could not do it) or wave (no play can pass). A wave verdict is Yassine's to decide."),
    ("One stage, one night at a time", g_stage, d_stage,
     "The bot starts with a small world: wood and arrow towers only, and only night 1. When that is held properly the next stage opens: the sawmill, planks, the volley tower, and night 2 with its swarm. A bot dropped into the whole game at once learns almost nothing.",
     "Moving a pipeline one table at a time: prove the small case, then widen.",
     "In machine learning this is called curriculum learning."),
    ("How a training run is organised", g_run, d_run,
     "There is no fixed number of rounds. Training runs in chunks and never stops by itself. A round is 48 versions playing the same new games. After every chunk the best version is tested on 4 games it never trained on. The weights are saved after each round and the next chunk carries on from them. It starts from fresh weights only when the list of choices changes, because old weights mean nothing for new choices. It ends when the goal is reached.",
     "A long job that works in batches, saves a checkpoint after each, and is checked on rows it never used.",
     "The 4 test games are the held back set: a good test is then not memory. The spread of tries is never allowed to shrink under a third of its start, so it keeps exploring. Chunks are short so builds and tests get their turn between them."),
    ("One brain, several jobs", g_heads, d_heads,
     "The base (what to build) and the hero (where to stand, sword or bow) are different jobs, but they depend on each other: a hero holding the gate means one tower less. So they share one network: the same facts go in, and there is one group of outputs per job. This is called multi task learning, and the groups of outputs are called heads. Because the facts are shared, what one job learns about the situation helps the others.",
     "One cleaned layer of data feeding several sets of tables: clean a source once and every output gains.",
     "Multi task learning: one model, several jobs. Head: the outputs of one job. Our network has the building needs and the hero's needs side by side, ranked together."),
    ("Who earned the win?", g_credit, d_credit,
     "When the night is held, the score does not say whether the towers or the hero earned it. This is the credit assignment problem. If it is not handled, the brain leans on whichever is easiest, here the hero, and the base stays weak. Three habits fix it: one shared score for the team, a small score of their own for each (tower damage, hero damage), and some training games with the hero not attacking, so the base must also hold alone.",
     "Two campaigns and one sale: to know which one worked, switch one off and measure.",
     "Our mix: some games in each round have the towers alone, some have the hero fighting. A night held clean by the base scores more than the same night carried by the hero."),
    ("Learning the new without forgetting the old", g_forget, d_forget,
     "A network trained only on the new thing overwrites what it knew: train on night 3 alone and it can lose night 1. This is called catastrophic forgetting. The cure is rehearsal: every training game replays the earlier nights, and every test checks them again. Weights are kept between changes, and a clean run from fresh weights proves each night at the end.",
     "A growing pipeline: old reports are rerun on every change so a new one cannot quietly break them.",
     "Also called continual learning. Our balance rules do the same job on the game's numbers: every earlier night's rule must stay green."),
    ("Train apart or together?", g_apart, d_apart,
     "You can train two brains apart and join them, but each learned beside a partner that has since changed, so they clash: the hero expects towers that are not there. Trained together in one brain, each learns what the other really does. If parts must be trained apart, the usual way is to train one, freeze it, then train the other against it, and swap. Researchers call the joint way centralised training.",
     "Two services built apart and joined at the end have drifted interfaces. Integrate early and often.",
     "Words: multi agent reinforcement learning when there are several learners; fine tuning when a trained brain is trained further; freezing when part of it is held still. For our small case one brain is simpler and enough."),
]

CSS = lesson_search.CSS + lesson_methods.CSS


def lesson():
    p = ['<h2 id="bot-learning">How we teach a bot to play the game</h2>',
         '<p class="lead">Lessons from 23 Nov. A bot learns to hold the nights, and we use it to balance the game. Nineteen ideas, each with its data engineering twin. Tap a title for the detail.</p>',
         '<p class="lead">See the real brain, every input and every choice: <a href="bot-training.html#brain">the brain it trains</a>.</p>',
         '<div class="ls">']
    for k, (title, game, data, gtext, dtext, more) in enumerate(STEPS):
        if k == 1:
            p.append(lesson_search.item(2) + lesson_methods.item(3))      # right after the first idea
        i = k + 1 + 2 * (k > 0)
        slug = "bot-" + re.sub(r"[^a-z0-9]+", "-", title.lower()).strip("-")
        p.append(f'<div class="par" id="{slug}">{tip(f"<span class=q><span class=num>{i}</span>{E(title)}</span>", E(more))}<div class="two">'
                 f'<div class="half"><b class="ht game">Game</b>{game()}<p class="tx">{E(gtext)}</p></div>'
                 f'<div class="half"><b class="ht data">Data</b>{data()}<p class="tx">{E(dtext)}</p></div></div></div>')
    p.append('</div><div class="oneline">The network decides what, scripts decide how, and the score decides what it becomes: so be careful what you pay for.</div>')
    p.append('<p class="an">Sources: docs/DESIGN.md, entries of 23 Nov 2026; tools/concept-learner (the network, the reward, the timed bench in out/bench-time.txt); docs/bot-training.html for the full drawing of the training loop.</p>')
    return "".join(p)
