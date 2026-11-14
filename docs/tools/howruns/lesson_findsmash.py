"""Lesson of 14 Nov night for docs/how-the-game-runs.html: the winter slowdown, from a wrong guess to a measured fix, each step with its data engineering twin.

Facts: docs/DESIGN.md, "14 Nov: performance is tracked always" and "14 Nov night: the slowdown measured, and his fix"; his perf file
~/Library/Logs/hollowtide/runs/2026-11-14-184056-valley.perf.jsonl (page docs/perf/2026-11-14-184056-valley.html); shift-game-design's brief.
The after numbers of the full fix are placeholders until shift-sim sends them: set AFTER below and rebuild.
"""
import html

E = html.escape
BG, CARD, DIM, LINE, TXT, WHITE = "#0f1216", "#1c2128", "#39414c", "#6b7480", "#aab2bc", "#e6e8eb"
RED, GREEN, AMBER, BLUE, TEAL, PURPLE = "#d04a3a", "#2fa35a", "#d9a441", "#4b8fc9", "#2fb59a", "#9b7be0"
FONT = "-apple-system,Helvetica,Arial,sans-serif"

# Measured by shift-sim (sim b72dfa1, .NET, roamers at the two rifts): the enemies part of the rules step, ms a tick.
ENEMIES = (1000, 2000, 4000)
BEFORE = (14.2, 27.8, 55.6)          # whole map scan, about 400 things built
AFTER_HIS = (0.56, 1.06, 2.15)       # about 930 built, his size, away from the rifts
AFTER_BIG = (1.19, 2.18, 4.23)       # about 2800 built, reaching within the roamers' sight of the rifts
CROWD = (0.9, 1.9, 4.2)              # crowd spacing, now the biggest part, linear


def S(body, w=200, h=110):
    return f'<svg viewBox="0 0 {w} {h}" class="dr" role="img"><rect width="{w}" height="{h}" rx="6" fill="{BG}"/>{body}</svg>'


def t(x, y, s, c=TXT, size=8, anchor="middle", weight=400):
    return f'<text x="{x:.1f}" y="{y:.1f}" fill="{c}" font-size="{size}" font-weight="{weight}" text-anchor="{anchor}" font-family="{FONT}">{E(str(s))}</text>'


def r(x, y, w, h, c, stroke=None, rx=3, op=1.0):
    s = f' stroke="{stroke}" stroke-width="1.2"' if stroke else ""
    return f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{c}"{s} opacity="{op}"/>'


def ln(x1, y1, x2, y2, c=LINE, w=1.3, dash=False):
    d = ' stroke-dasharray="3 2"' if dash else ""
    return f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{c}" stroke-width="{w}"{d} stroke-linecap="round"/>'


def ar(x1, y1, x2, y2, c=LINE, w=1.3, dash=False):
    import math
    a = math.atan2(y2 - y1, x2 - x1)
    h1 = (x2 - 5 * math.cos(a - 0.45), y2 - 5 * math.sin(a - 0.45))
    h2 = (x2 - 5 * math.cos(a + 0.45), y2 - 5 * math.sin(a + 0.45))
    return ln(x1, y1, x2, y2, c, w, dash) + f'<polygon points="{x2:.1f},{y2:.1f} {h1[0]:.1f},{h1[1]:.1f} {h2[0]:.1f},{h2[1]:.1f}" fill="{c}"/>'


def dot(x, y, rad=3, c=RED):
    return f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{rad}" fill="{c}"/>'


def cross(x, y, s=5, c=RED):
    return ln(x - s, y - s, x + s, y + s, c, 2.2) + ln(x + s, y - s, x - s, y + s, c, 2.2)


def tip(text, pop):
    return f'<span class="tip " tabindex="0">{text}<span class="pop">{pop}</span></span>'


# ---------------- drawings ----------------

def g_symptom():
    b = ln(20, 92, 190, 92, DIM) + ln(20, 20, 20, 92, DIM)
    b += r(130, 22, 60, 70, "#1a2140") + t(160, 32, "winter", BLUE, 7.5)
    pts = [(20, 80), (60, 78), (100, 74), (130, 64), (150, 44), (170, 30), (190, 24)]
    b += f'<polyline points="{" ".join(f"{x},{y}" for x, y in pts)}" fill="none" stroke="{RED}" stroke-width="2"/>'
    b += t(70, 62, "time per step", RED, 7.5)
    b += r(24, 14, 74, 16, CARD, LINE, 4) + t(61, 25, "guess: the tests", TXT, 7.5) + cross(61, 22, 9)
    b += t(105, 104, "machine 57 to 74% idle all along", AMBER, 7.5, weight=700)
    return S(b)


def d_symptom():
    b = r(14, 40, 60, 30, CARD, LINE, 5) + t(44, 58, "nightly job", WHITE, 8, weight=700)
    b += f'<path d="M74,48 C110,10 140,20 120,52" fill="none" stroke="{AMBER}" stroke-width="1.6"/>' + ar(122, 46, 118, 54, AMBER)
    b += t(132, 18, "restart it again", AMBER, 7.5)
    b += r(120, 66, 70, 30, CARD, DIM, 5, 0.6) + t(155, 80, "metrics", TXT, 7.5) + t(155, 90, "nobody read them", RED, 7)
    return S(b)


def g_measure():
    b = ""
    for i in range(5):
        b += r(10, 14 + i * 12, 56, 9, CARD, DIM, 2) + t(38, 21 + i * 12, "{ t, frame, sim }" if i == 0 else "{ ... }", TXT, 6)
    b += t(38, 84, "a perf file per run", TXT, 7.5) + t(38, 94, "every 5 s", TXT, 7)
    b += ar(68, 40, 84, 40, LINE)
    b += r(86, 26, 40, 30, "#000", LINE, 3) + t(106, 38, "F4", WHITE, 8, weight=700) + t(106, 49, "in game", TXT, 6.5)
    b += ar(128, 40, 142, 40, LINE)
    b += r(144, 14, 50, 60, CARD, BLUE, 4)
    for i, (hgt, c) in enumerate(((20, BLUE), (30, BLUE), (38, RED))):
        b += r(150 + i * 14, 66 - hgt, 10, hgt, c, None, 1)
    b += t(169, 86, "dashboard", BLUE, 7.5, weight=700)
    return S(b)


def d_measure():
    b = r(10, 34, 44, 26, CARD, LINE, 4) + t(32, 50, "run", WHITE, 8, weight=700)
    b += ar(56, 47, 74, 47, LINE)
    b += r(76, 22, 56, 50, CARD, DIM, 3)
    for i in range(4):
        b += ln(76, 32 + i * 10, 132, 32 + i * 10, DIM, 0.8)
    b += t(104, 29, "run_metrics", TXT, 6.5) + t(104, 84, "one row per run", TXT, 7)
    b += ar(134, 47, 150, 47, LINE) + r(152, 22, 42, 50, CARD, BLUE, 4) + t(173, 84, "dashboard", BLUE, 7.5, weight=700)
    for i, (hgt, c) in enumerate(((16, BLUE), (26, BLUE), (34, RED))):
        b += r(158 + i * 11, 66 - hgt, 8, hgt, c, None, 1)
    return S(b)


def g_replay():
    b = r(8, 14, 62, 22, CARD, LINE, 4) + t(39, 28, "his command log", WHITE, 7.5)
    b += r(8, 44, 62, 22, CARD, LINE, 4) + t(39, 58, "his real save", WHITE, 7.5)
    b += r(8, 74, 62, 22, CARD, AMBER, 4) + t(39, 88, "the exact version", AMBER, 7.5)
    for y in (25, 55, 85):
        b += ar(72, y, 112, 55, LINE)
    b += r(114, 36, 80, 38, CARD, GREEN, 5) + t(154, 52, "his game, again", GREEN, 8, weight=700) + t(154, 64, "same numbers", TXT, 7)
    return S(b)


def d_replay():
    b = r(8, 20, 66, 24, CARD, LINE, 4) + t(41, 35, "event log", WHITE, 8)
    b += r(8, 60, 66, 24, CARD, LINE, 4) + t(41, 75, "prod snapshot", WHITE, 8)
    b += ar(76, 32, 112, 50, LINE) + ar(76, 72, 112, 56, LINE)
    b += r(114, 34, 80, 38, CARD, GREEN, 5) + t(154, 50, "the incident,", GREEN, 8, weight=700) + t(154, 62, "reproduced", GREEN, 8, weight=700)
    b += t(100, 102, "not a toy dataset", TXT, 7.5)
    return S(b)


def g_finding():
    scale = 170 / 75.0
    b = t(10, 14, "one rules step, his save, by day", TXT, 7.5, "start")
    b += r(10, 22, 67.6 * scale, 18, RED, None, 2) + t(14, 34, "FindSmash 67.6 ms", WHITE, 8, "start", 700)
    b += r(10 + 67.6 * scale, 22, (71.4 - 67.6) * scale, 18, TEAL, None, 0)
    b += ln(10 + 50 * scale, 16, 10 + 50 * scale, 46, AMBER, 1.6, True) + t(10 + 50 * scale, 54, "budget 50 ms", AMBER, 7.5, weight=700)
    b += t(10 + 71.4 * scale, 54, "71.4", TXT, 7.5)
    b += r(10, 66, max(1.0, 0.03 * scale), 14, BLUE, None, 0) + t(16, 77, "belts 0.03 ms, suspected all day", BLUE, 7.5, "start")
    b += t(100, 100, "one function = 94.7% of the step", RED, 8, weight=700)
    return S(b)


def g_join():
    b = t(10, 12, "enemies", RED, 7.5, "start") + t(190, 12, "his built things", TXT, 7.5, "end")
    cols, rows = 16, 8
    for i in range(rows):
        b += dot(16, 22 + i * 10, 2.6, RED)
        for j in range(cols):
            b += r(30 + j * 10, 19 + i * 10, 7, 7, "#2a2f37" if (i + j) % 7 else "#4a3a28", None, 1)
    b += ar(24, 22, 186, 22, AMBER, 1.0)
    b += t(100, 104, "every enemy x every built thing, 20 times a second", AMBER, 7, weight=700)
    return S(b)


def d_join():
    b = r(8, 18, 50, 76, CARD, LINE, 3) + t(33, 14, "A: 1383 rows", RED, 7.5)
    b += r(142, 18, 50, 76, CARD, LINE, 3) + t(167, 14, "B: 875 rows", TXT, 7.5)
    for i in range(6):
        for j in range(6):
            b += ln(58, 26 + i * 12, 142, 26 + j * 12, "#4a3a28", 0.6)
    b += t(100, 102, "nested loop join, no index", AMBER, 7.5, weight=700)
    return S(b)


def g_pile():
    b = f'<ellipse cx="100" cy="66" rx="80" ry="30" fill="#2a1f33"/>' + dot(100, 66, 9, PURPLE) + t(100, 69, "rift", WHITE, 6.5)
    import random
    rnd = random.Random(3)
    for _ in range(110):
        a, d = rnd.random() * 6.283, 14 + rnd.random() * 58
        x, y = 100 + d * __import__("math").cos(a), 66 + d * 0.38 * __import__("math").sin(a)
        b += dot(x, y, 1.6, RED)
    b += t(100, 16, "noon, day 7: 1290 alive on dead soil", RED, 7.5, weight=700)
    b += t(100, 28, "dawn burns them only off it", TXT, 7)
    return S(b)


def d_pile():
    b = ""
    for i, hgt in enumerate((14, 24, 36, 50, 66, 80)):
        b += r(24 + i * 26, 92 - hgt, 18, hgt, RED, None, 2)
    b += t(100, 104, "rows only ever added", TXT, 7.5)
    b += t(100, 14, "no retention, no purge", AMBER, 8, weight=700)
    return S(b)


def g_bucket():
    b = ""
    for i in range(6):
        for j in range(9):
            near = 2 <= i <= 4 and 3 <= j <= 5
            b += r(18 + j * 19, 8 + i * 15, 17, 13, "#1f3a2b" if near else "#1c2128", GREEN if near else None, 1)
    b += dot(18 + 4 * 19 + 8.5, 8 + 3 * 15 + 6.5, 3.4, RED)
    b += t(100, 104, "ask only the 9 squares around it", GREEN, 7.5, weight=700)
    return S(b)


def d_bucket():
    b = r(10, 20, 56, 64, CARD, LINE, 3) + t(38, 16, "index on cell", TXT, 7.5)
    for i in range(6):
        b += ln(10, 30 + i * 9, 66, 30 + i * 9, DIM, 0.6)
    b += r(10, 48, 56, 9, "#1f3a2b", GREEN, 1)
    b += ar(68, 52, 124, 52, GREEN) + t(96, 46, "lookup", GREEN, 7.5, weight=700)
    b += r(126, 36, 66, 32, CARD, GREEN, 4) + t(159, 50, "a few rows", GREEN, 8, weight=700) + t(159, 61, "not 875", TXT, 7)
    b += t(100, 102, "full scan becomes a seek", TXT, 7.5)
    return S(b)


def g_after():
    top = 60.0
    b = t(10, 12, "enemies part of the rules step, ms a tick", TXT, 7.5, "start")
    for i, (n, before, after) in enumerate(zip(ENEMIES, BEFORE, AFTER_HIS)):
        y = 22 + i * 26
        b += t(36, y + 9, f"{n}", TXT, 7.5, "end")
        b += r(40, y, before / top * 150, 9, RED, None, 1) + t(44 + before / top * 150, y + 8, f"{before}", RED, 7.5, "start", 700)
        b += r(40, y + 11, max(1.0, after / top * 150), 9, GREEN, None, 1) + t(44 + after / top * 150, y + 19, f"{after}", GREEN, 7.5, "start", 700)
    b += t(100, 104, "enemies on the left; red before, green after (his size)", TXT, 7)
    return S(b)


def d_after():
    b = r(10, 22, 80, 54, CARD, RED, 4) + t(50, 36, "query plan", TXT, 7.5) + t(50, 52, "before", RED, 9, weight=700) + t(50, 66, "full scan", TXT, 7)
    b += r(110, 22, 80, 54, CARD, GREEN, 4) + t(150, 36, "query plan", TXT, 7.5) + t(150, 52, "after", GREEN, 9, weight=700) + t(150, 66, "index seek", TXT, 7)
    b += t(100, 96, "same query, same data, timed both ways", TXT, 7.5)
    return S(b)


# ---------------- the lesson ----------------

STEPS = [
    ("The symptom, and a wrong first guess", g_symptom, d_symptom,
     "His long game got slow in winter. My first guess was that the background tests were eating the machine, so I stopped them. They were not: the machine was 57 to 74 percent idle the whole time.",
     "Restarting a job on a hunch instead of reading its metrics.",
     "The tests were stopped for nothing; the slowdown stayed. A guess costs a round trip; a number would have pointed elsewhere from the start."),
    ("No numbers existed, so we added them", g_measure, d_measure,
     "Always on measurements: a perf file beside every run (frame time, time per part of the rules step, memory, counts, every 5 s), an F4 panel in the game, and a dashboard drawn from the file.",
     "Observability: a metrics table with one row per pipeline run, and a dashboard on top.",
     "His run's page: docs/perf/2026-11-14-184056-valley.html. Its verdict: the rules cannot keep up, the rules thread 101 percent busy, mostly enemies thinking."),
    ("Reproduce on his real game", g_replay, d_replay,
     "We replayed his real game from its command log, and read his real save with the exact version that wrote it.",
     "Reproducing an incident from the event log and a production snapshot, instead of a toy dataset.",
     "A test map with a few enemies would have looked fine. Only his save had 1383 enemies on dead soil."),
    ("The finding: one function", lambda: g_finding() + g_join(), d_join,
     "On his save (day 7, by day, 1383 enemies alive at the two rifts), one rules step took 71.4 ms against a budget of 50. One function, FindSmash, was 67.6 ms of it: 94.7 percent. Each idle enemy asked \"is something of his near me?\" by walking every wall, building and belt tile on the map, 20 times a second: 1383 x 875 = 1.2 million checks a tick, about 56 ns each. Belts, suspected all day, cost 0.03 ms.",
     "A nested loop join: every row of one table checked against every row of another, with no index. The cost is the product of both sizes, so it grows faster than either.",
     "1383 x 875 = 1,210,125 checks; at 56 ns each that is 67.8 ms, which matches the 67.6 measured. Double the enemies and the built things and the cost is 4 times, not 2."),
    ("Why so many rows", g_pile, d_pile,
     "Monsters standing on dead soil survive the day, and nothing thins them out. At noon on day 7, 1290 were alive round the two rifts.",
     "A table nobody ever purges.",
     "Still open, his to decide: march the pile at dusk, cap it per rift, or both."),
    ("The fix was already in the game", g_bucket, d_bucket,
     "Towers find enemies near them with a square map: the map is cut into squares, each square lists what stands in it. FindSmash now asks only the tiles within an enemy's sight, through the tile maps the game already keeps, behind a coarse map with one flag per 8 by 8 tile block (\"a structure stands here\"), remade when the layout changes. It gives the same answer as the full scan at all 3475 spots of a test.",
     "Use the index or the partition you already have: a full scan becomes a lookup.",
     "His words: \"Do we not have that map built that we use for the tower? Can we not reuse something like that?\" Yes. The cost no longer follows how much he has built, only what stands near the enemies."),
    ("Measure again", g_after, d_after,
     "The same measurement after the fix, by shift-sim: at 1000, 2000 and 4000 enemies the enemies part went from 14.2, 27.8 and 55.6 ms a tick to 0.56, 1.06 and 2.15, about 25 times less. With a base three times bigger reaching the rifts: 1.19, 2.18 and 4.23. On his own save the before was 67.6 ms with 1383 roamers.",
     "Time the same query on the same data with both plans.",
     "Measured by shift-sim on sim b72dfa1, .NET, roamers at the two rifts. The biggest part is now crowd spacing, 0.9, 1.9 and 4.2 ms: it grows in a straight line with the enemies, not with enemies times buildings."),
]


def after_table():
    head = "<tr><th>enemies</th><th>before: whole map scan, ~400 built</th><th>after: ~930 built, his size</th><th>after: ~2800 built, near the rifts</th><th>crowd spacing, now the biggest</th></tr>"
    rows = [f"<tr><td>{n}</td><td>{b:g}</td><td><b>{a:g}</b></td><td>{c:g}</td><td>{d:g}</td></tr>" for n, b, a, c, d in zip(ENEMIES, BEFORE, AFTER_HIS, AFTER_BIG, CROWD)]
    return f'<div class="tw"><table class="lt">{head}{"".join(rows)}</table></div>'


CSS = """
.ls { display:flex; flex-direction:column; gap:10px; margin:10px 0; }
.ls .par { margin:0; }
.ls .num { display:inline-flex; width:24px; height:24px; border-radius:7px; background:#e6e8eb; color:#14171c; font-weight:800; align-items:center; justify-content:center; margin-right:8px; flex:none; }
.ls .tx { font-size:14px; color:#dfe3e7; margin:6px 0 0; }
.lt { border-collapse:collapse; width:100%; font-size:14px; margin-top:8px; }
.lt th { text-align:left; color:#aab2bc; font-weight:600; padding:5px 8px; border-bottom:1px solid #39414c; }
.lt td { padding:5px 8px; border-bottom:1px solid #232932; }
.oneline { background:#1c2128; border-left:5px solid #2fa35a; border-radius:10px; padding:12px 14px; font-size:17px; font-weight:700; margin:10px 0; }
"""


def lesson():
    p = ['<h2 id="winter-slowdown">Why his winter game got slow, and how we found it</h2>',
         '<p class="lead">A lesson from 14 Nov night. A wrong guess, then numbers, then his real game replayed, then one hot loop found and fixed with a tool the game already had. Each step has its data engineering twin. Tap a title for the detail.</p>',
         '<div class="ls">']
    for i, (title, game, data, gtext, dtext, more) in enumerate(STEPS, 1):
        p.append(f'<div class="par">{tip(f"<span class=q><span class=num>{i}</span>{E(title)}</span>", E(more))}<div class="two">'
                 f'<div class="half"><b class="ht game">Game</b>{game()}<p class="tx">{E(gtext)}</p></div>'
                 f'<div class="half"><b class="ht data">Data</b>{data()}<p class="tx">{E(dtext)}</p></div></div>'
                 + (after_table() + '<p class="an">Measured by shift-sim (sim b72dfa1, .NET): the enemies part of one rules step, in ms a tick, roamers at the two rifts. The budget for the whole step is 50 ms.</p>' if i == 7 else "")
                 + '</div>')
    p.append('</div><div class="par"><span class=q>The same pattern, found by looking for it</span><p class="tx">Once we knew the shape (every one of these against every one of those, each tick), an audit looked for it on purpose and found three more, fixed next: fire walkers checked against every belt piece, icy walkers against every building, and the wall queue against every wall.</p><p class="an">Data twin: once one unindexed join hurt, grep the query log for the same plan.</p></div>')
    p.append('<div class="oneline">Measure, reproduce on real data, find the one hot loop, reuse what exists, measure again.</div>')
    p.append('<p class="an">Sources: docs/DESIGN.md, 14 Nov (performance is tracked always; the slowdown measured, and his fix); his perf file 2026-11-14-184056-valley.perf.jsonl. 71.4, 67.6 and 0.03 ms were measured on his save with .NET; 56 ns a check is 67.6 ms divided by the 1.2 million checks; the before and after table is the run by shift-sim on sim b72dfa1.</p>')
    return "".join(p)
