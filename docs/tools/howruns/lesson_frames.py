"""Lesson of 14 Nov night for docs/how-the-game-runs.html: what a frame computes, how its work grew in his game and why, and the fix.

Facts: his perf file ~/Library/Logs/hollowtide/runs/2026-11-14-192516-valley.perf.jsonl (19:24 quick build, sim c24b967), read
14 Nov: samples with fewer than 10 images left out, medians per 3 minute window; the breakdown lines (every 3 min); docs/DESIGN.md
"14 Nov night: objects are reused, never created and destroyed while playing"; shift-game-design's brief for the mechanisms and the fix.
The after numbers wait for the measured resume of his save: fill AFTER and rebuild.
"""
import html

from lesson_findsmash import (AMBER, BG, BLUE, CARD, DIM, GREEN, LINE, PURPLE, RED, TEAL, TXT, WHITE, S, ar, cross, dot, ln, r, t, tip)

E = html.escape

# medians per 3 minute window of his 19:24 run: (minute, frame ms, draw calls, enemies)
WINDOWS = [(0, 8.4, 567, 88), (3, 8.6, 329, 168), (6, 8.5, 803, 728), (9, 9.7, 1384, 1127), (12, 16.7, 2059, 1704),
           (15, 19.1, 2497, 2000), (18, 25.5, 3947, 2000), (21, 35.9, 5272, 2000), (24, 66.7, 6339, 2000)]
# breakdown lines: minute -> enabled renderers and the piles (missing = not in that line's top 15)
BD_MIN = [0.3, 3.3, 6.3, 9.3, 12.3, 15.3, 18.3, 21.3, 24.3]
RENDERERS = [362, 696, 750, 1252, 1221, 1442, 2132, 3417, 3593]
PILES = {
    "maker pieces": [None, None, None, 63, 183, 304, 410, 520, 600],
    "preview arrows": [None, 105, 141, 279, None, None, None, 672, None],
    "ammo rack parts": [12, None, 12, None, 76, 126, 191, 173, 239],
    "worker figure parts": [None, 36, 72, 90, 63, 108, 135, 135, 162],
}
GLOW = [230, 332, 368, 593, 809, 854, 1094, 1094, 1142]
# before: the last window of the run; after: the measured resume of his save (None until it arrives)
TABLE = [("frame, median ms", "66.7", None), ("draw calls, median", "6339", None), ("enabled renderers", "3593", None),
         ("Glow materials", "1142", None), ("memory in RAM (resident), peak MB", "1904", None), ("memory incl. compressed (top, 19:48), MB", "3234", None)]


def g_conveyor():
    b = t(10, 12, "one frame: the list of things to draw", TXT, 7.5, "start")
    cols = [BLUE, BLUE, AMBER, AMBER, AMBER, PURPLE, BLUE, BLUE]
    for i, c in enumerate(cols):
        x = 12 + i * 19
        b += r(x, 22, 15, 15, CARD, c, 2)
        if i and c != cols[i - 1]:
            b += ln(x - 2, 18, x - 2, 42, RED, 1.6) + t(x - 2, 50, "switch", RED, 6.5)
    b += ar(166, 30, 186, 30, LINE) + r(170, 52, 26, 24, CARD, LINE, 3) + t(183, 67, "card", WHITE, 7, weight=700)
    b += t(12, 66, "each box = 1 draw call", TXT, 7, "start") + t(12, 76, "red line = a setpass (new material)", RED, 7, "start")
    b += r(12, 86, 150, 8, "#1f3a2b", None, 2) + r(12, 86, 150, 8, "none", GREEN, 2) + t(12, 104, "budget: 16.7 ms a frame for 60 a second", GREEN, 7, "start")
    return S(b)


def d_conveyor():
    b = t(50, 12, "row by row", RED, 8, weight=700) + t(150, 12, "batched", GREEN, 8, weight=700)
    for i in range(5):
        y = 22 + i * 15
        b += r(10, y, 30, 10, CARD, LINE, 2) + t(25, y + 8, "row", TXT, 6.5) + ar(42, y + 5, 70, y + 5, RED, 1)
        b += t(84, y + 8, "INSERT", RED, 6.5)
    b += ln(100, 18, 100, 98, DIM)
    b += r(110, 30, 34, 50, CARD, LINE, 2) + t(127, 58, "rows", TXT, 7) + ar(146, 55, 170, 55, GREEN, 1.4) + t(182, 58, "COPY", GREEN, 7.5, weight=700)
    b += t(50, 104, "a new connection each time", TXT, 7) + t(150, 104, "one order", TXT, 7)
    return S(b)


def g_measured():
    top = 70.0
    b = t(10, 12, "his 19:24 game: frame time, median per 3 minutes", TXT, 7.5, "start")
    for i, (m, f, d, e) in enumerate(WINDOWS):
        x = 14 + i * 20
        h = f / top * 70
        b += r(x, 88 - h, 14, h, RED if f > 16.7 else GREEN, None, 1) + t(x + 7, 97, f"{m}", TXT, 6.5)
    y = 88 - 16.7 / top * 70
    b += ln(10, y, 192, y, AMBER, 1.2, True) + t(192, y - 3, "16.7 ms", AMBER, 6.5, "end")
    b += t(14 + 8 * 20 + 7, 88 - 66.7 / top * 70 - 3, "66.7", RED, 7, weight=700)
    b += t(100, 106, "minutes into the game", TXT, 6.5)
    return S(b)


def g_split():
    scale = 170 / 40.0
    b = t(10, 14, "one frame, minute 21 (median 35.9 ms)", TXT, 7.5, "start")
    b += r(10, 24, 4.5 * scale, 18, GREEN, None, 2) + r(10 + 4.5 * scale, 24, (35.9 - 4.5) * scale, 18, RED, None, 0)
    b += t(12, 56, "the game's own drawing code: about 4.5 ms", GREEN, 7.5, "start", 700)
    b += t(12, 68, "the rest: the engine sending 5272 orders", RED, 7.5, "start", 700)
    b += t(12, 80, "one at a time, nearly every one a new material", RED, 7, "start")
    b += t(12, 98, "rules thread: about 4 ms a step, fine", TEAL, 7.5, "start", 700)
    return S(b)


def d_split():
    scale = 170 / 40.0
    b = t(10, 14, "one API request, 36 ms", TXT, 7.5, "start")
    b += r(10, 24, 4 * scale, 18, GREEN, None, 2) + r(10 + 4 * scale, 24, 32 * scale, 18, RED, None, 0)
    b += t(12, 56, "the query itself: 4 ms", GREEN, 7.5, "start", 700)
    b += t(12, 68, "the rest: thousands of round trips", RED, 7.5, "start", 700)
    b += t(12, 80, "in the driver, one per row", RED, 7, "start")
    return S(b)


def line_chart(series, top, unit, xs=BD_MIN, xmax=25.0):
    b = ln(20, 90, 194, 90, DIM) + ln(20, 14, 20, 90, DIM) + t(18, 18, f"{top:g}", TXT, 6.5, "end") + t(18, 92, "0", TXT, 6.5, "end")
    X = lambda m: 20 + 174 * m / xmax
    Y = lambda v: 90 - 76 * v / top
    for name, ys, col in series:
        pts = [(X(x), Y(y)) for x, y in zip(xs, ys) if y is not None]
        b += f'<polyline points="{" ".join(f"{a:.1f},{c:.1f}" for a, c in pts)}" fill="none" stroke="{col}" stroke-width="1.8"/>'
        for a, c in pts:
            b += dot(a, c, 1.8, col)
    for m in (0, 5, 10, 15, 20, 25):
        b += t(X(m), 100, f"{m}", TXT, 6.5)
    b += t(194, 108, "minutes", TXT, 6.5, "end") + t(24, 10, unit, TXT, 6.5, "start")
    return b


def g_growth():
    cols = [AMBER, BLUE, PURPLE, TEAL]
    series = [("all renderers", RENDERERS, WHITE)] + [(n, v, c) for (n, v), c in zip(PILES.items(), cols)]
    b = line_chart(series, 3600, "enabled renderers")
    for i, (n, _, c) in enumerate(series):
        b += t(26, 22 + i * 9, n, c, 6.5, "start", 700)
    return S(b)


def d_growth():
    b = line_chart([("rows", [1, 2, 3.5, 5, 7, 9, 12, 16, 20], RED), ("orders", [4, 5, 6, 6.5, 7, 7, 7, 7, 7], GREEN)], 20, "rows")
    b += t(150, 30, "temp rows: grow with time", RED, 7, weight=700) + t(150, 76, "real orders: flat", GREEN, 7, weight=700)
    return S(b)


def g_maker():
    b = r(60, 30, 70, 46, CARD, STONE_C, 4) + t(95, 26, "maker", TXT, 7.5)
    for k in range(8):
        b += r(88 + k * 0.6, 50 - k * 0.6, 14, 10, AMBER, BG, 2, 0.9)
    b += t(95, 90, "a piece per item made, stacked on one spot", AMBER, 7, weight=700)
    b += r(132, 48, 60, 12, "#3a2f1c", "#8a6a34", 2) + cross(162, 54, 4)
    b += t(162, 40, "exit belt full", RED, 7)
    return S(b)


def g_preview():
    b = t(100, 12, "each frame: new arrows, new materials", TXT, 7.5)
    for k in range(5):
        b += ar(30 + k * 2, 40 + k * 2, 90 + k * 2, 40 + k * 2, PURPLE, 1.4)
    b += r(116, 28, 76, 44, CARD, BLUE, 4) + t(154, 44, "a panel", BLUE, 7.5) + t(154, 56, "mouse here", TXT, 7) + t(154, 66, "= clean up skipped", RED, 7)
    b += t(100, 92, "last frame's arrows stay, under the new ones", PURPLE, 7, weight=700)
    return S(b)


def g_parts():
    b = t(100, 12, "objects per thing, each its own material", TXT, 7.5)
    b += r(20, 26, 50, 50, CARD, LINE, 4) + t(45, 22 + 66, "tower rack", TXT, 7)
    for i in range(9):
        b += r(26 + (i % 3) * 14, 32 + (i // 3) * 14, 10, 10, BLUE, None, 1)
    b += t(45, 100, "9 objects", BLUE, 7.5, weight=700)
    b += dot(140, 34, 7, TEAL)
    for i, (x, y) in enumerate(((140, 50), (128, 48), (152, 48), (134, 66), (146, 66), (140, 58))):
        b += r(x - 4, y - 4, 8, 8, TEAL, None, 1)
    b += t(140, 100, "7 skinned parts", TEAL, 7.5, weight=700)
    return S(b)


def d_cleanup():
    code = ["void Frame() {", "  make temp objects", "  if (mouse over panel)", "      return;   // early", "  delete temp objects", "}"]
    b = r(10, 10, 180, 84, "#0b0d10", DIM, 4)
    for i, c in enumerate(code):
        col = RED if "return" in c else (DIM if "delete" in c else WHITE)
        b += f'<text x="18" y="{26 + i * 12}" fill="{col}" font-size="8" font-family="Menlo,monospace">{E(c).replace(" ", NBSP)}</text>'
    b += t(100, 104, "the clean up never runs on that path", RED, 7, weight=700)
    return S(b)


def g_rule():
    b = r(30, 14, 80, 80, CARD, LINE, 4) + t(70, 28, "CONTRACT.md", WHITE, 7.5, weight=700)
    for i in range(5):
        b += ln(40, 40 + i * 9, 100, 40 + i * 9, DIM, 0.8)
    b += t(70, 88, "MUST reuse objects", AMBER, 7, weight=700)
    b += r(128, 38, 60, 30, CARD, DIM, 4) + t(158, 52, "build checks", TXT, 7) + t(158, 62, "nothing", RED, 7.5, weight=700)
    b += ar(112, 54, 126, 54, DIM, 1.2, True)
    return S(b)


def d_rule():
    b = r(30, 14, 80, 80, CARD, LINE, 4) + t(70, 28, "coding standard", WHITE, 7.5, weight=700)
    for i in range(5):
        b += ln(40, 40 + i * 9, 100, 40 + i * 9, DIM, 0.8)
    b += r(128, 38, 60, 30, CARD, DIM, 4) + t(158, 52, "CI", TXT, 7) + t(158, 62, "no check", RED, 7.5, weight=700)
    b += t(100, 104, "a standard with no check is a wish", TXT, 7)
    return S(b)


def g_fix():
    b = t(100, 12, "a pool sized once, reused", TXT, 7.5)
    for i in range(8):
        on = i < 3
        b += r(14 + i * 22, 22, 18, 14, AMBER if on else CARD, AMBER, 2, 1 if on else 0.6)
    b += t(100, 48, "maker pieces: 64 in all, at most 2 a maker", AMBER, 7, weight=700)
    b += r(14, 58, 80, 24, CARD, BLUE, 4) + t(54, 73, "racks: 2 batches", BLUE, 7)
    b += r(106, 58, 80, 24, CARD, TEAL, 4) + t(146, 73, "worker: 1 mesh", TEAL, 7)
    b += t(100, 96, "preview: a list, 34 shared materials, no objects", PURPLE, 7, weight=700)
    b += t(100, 106, "the build fails if drawn objects keep growing", GREEN, 7, weight=700)
    return S(b)


def d_fix():
    b = r(10, 18, 56, 40, CARD, GREEN, 4) + t(38, 34, "connection", WHITE, 7) + t(38, 46, "pool", GREEN, 8, weight=700)
    b += r(72, 18, 56, 40, CARD, GREEN, 4) + t(100, 34, "batch", WHITE, 7) + t(100, 46, "writes", GREEN, 8, weight=700)
    b += r(134, 18, 56, 40, CARD, AMBER, 4) + t(162, 34, "alert on", WHITE, 7) + t(162, 46, "table growth", AMBER, 7.5, weight=700)
    b += t(100, 80, "same three ideas, a database's names", TXT, 7.5)
    return S(b)


def g_after():
    b = t(100, 14, "his same save, resumed on the fixed build", TXT, 7.5)
    b += r(20, 30, 70, 50, CARD, RED, 4) + t(55, 48, "before", RED, 8, weight=700) + t(55, 62, "66.7 ms", WHITE, 9, weight=700) + t(55, 74, "6339 calls", TXT, 7)
    b += r(110, 30, 70, 50, CARD, DIM, 4) + t(145, 48, "after", TXT, 8, weight=700) + t(145, 62, "waiting", TXT, 9, weight=700) + t(145, 74, "measured resume", TXT, 7)
    return S(b)


def d_after():
    b = r(20, 30, 70, 50, CARD, RED, 4) + t(55, 50, "before", RED, 8, weight=700) + t(55, 64, "load test", TXT, 7)
    b += r(110, 30, 70, 50, CARD, GREEN, 4) + t(145, 50, "after", GREEN, 8, weight=700) + t(145, 64, "same load test", TXT, 7)
    b += t(100, 98, "same data, same test, both builds", TXT, 7.5)
    return S(b)


STONE_C = "#9aa3ad"
NBSP = "\u00a0"   # keeps the indentation of the code drawing (SVG folds normal spaces)

STEPS = [
    ("What a frame computes", g_conveyor, d_conveyor,
     "The picture is redrawn about 60 times a second. For each frame the game walks its list of things to draw and sends each one to the graphics card as a draw call: one order, \"this shape, with this material, here\". Before an order with a different material the card must switch its settings, a setpass, the expensive kind. The rules run on their own thread, 20 steps a second; the picture on another. 60 a second leaves 16.7 ms a frame.",
     "One INSERT per row, each with a new connection, against one batched COPY.",
     "Draw call: one order to the graphics card. Setpass: the card changing material before an order. Batching: many of the same shape and material sent as one order."),
    ("What we measured in his game", lambda: g_measured() + g_split(), d_split,
     "His game on the 19:24 build. The rules were fine after the FindSmash fix: at most 4.7 ms a step with 2000 enemies. The frame was not: its median went from 8.4 ms in the first minutes to 35.9 ms at minute 21 and 66.7 ms at minute 24 (about 15 images a second), with single frames up to 400 ms. Draw calls went from about 570 to 6339 (median of the last 3 minutes, up to 6775), setpass calls almost as many (up to 6566). The game's own timed drawing code was only 2 to 4.6 ms: the rest was the engine pushing unbatched orders.",
     "The query was fast; the time went in the driver making thousands of round trips.",
     "Medians per 3 minute window of the perf file 2026-11-14-192516-valley.perf.jsonl, windows with fewer than 10 images left out. Memory in this run, two ways: the perf file's resident figure (what sits in RAM right now) peaked at 1.90 GB; the system tool top read 3.2 GB at 19:48 (3234 MB, which also counts memory the system compressed to save room)."),
    ("How much it grew", g_growth, d_growth,
     "Every 3 minutes the game lists what it draws. Enabled renderers: 362, 696, 750, 1252, 1221, 1442, 2132, 3417, 3593 in 24 minutes. By pile: maker pieces 63 to 600, preview arrows 105 to 672, ammo rack parts 12 to 239, worker figure parts 36 to 162. Glow materials 230 to 1142. Unnamed meshes 0.7 to 30 MB. Memory: 1.90 GB in RAM at its peak, 3.2 GB counting the part the system compressed. The factory had at most 139 buildings, and enemies stayed at 2000 from minute 15 while the frame kept slowing: the growth was not the factory.",
     "A table that grows with time, not with the business: rows nobody deletes, a connection or file handle leak.",
     "From the breakdown lines of the same file. A pile missing at one point was outside that line's top 15, not gone."),
    ("Why: three leaks", lambda: g_maker() + g_preview() + g_parts(), d_cleanup,
     "The maker pass (the small item shown travelling through a machine) added one waiting piece per item made and removed it only when the item left; with a full exit belt the pieces piled up on one spot, invisible under each other. The placement preview made a new object and a new material per piece, and its clean up was skipped whenever the mouse was over a panel, so last frame's arrows stayed. Racks and worker figures: 9 objects per tower rack, 7 skinned parts per figure, each with its own material.",
     "Temp objects never released because the clean up sits after an early return; an object per row instead of a column batch.",
     "Mechanisms from shift-game-design's brief and the code review of 14 Nov night."),
    ("The rule we already had", g_rule, d_rule,
     "The contract already said it: reuse, never create or destroy while playing; use pools. The rules code and the world drawing followed it; the feel effects and the preview did not, and nothing checked. His words: \"Didn't we say we MUST reuse object always and not create / remove?\"",
     "A coding standard with no check in CI is a wish.",
     "docs/CONTRACT.md section 2b and docs/PERFORMANCE.md."),
    ("The fix", g_fix, d_fix,
     "Pools sized once: maker pieces 64 in all, at most 2 per maker, none drawn off screen. The preview draws a list each frame with at most 34 shared materials and no objects. Racks for all towers drawn as 2 instanced batches. The worker body merged into one mesh with one shared material. Sparks, fire arrows and rings batched with fixed caps. And a new stage in every build's checks fails if drawn objects or materials keep growing over three minutes.",
     "A connection pool, batched writes, and an alert on table growth.",
     "DESIGN.md, 14 Nov night: every visual comes from a pool sized once, is hidden when not used, shares its material, and is drawn instanced where there can be many."),
    ("Measure again", g_after, d_after,
     "The same measurements on his same save, resumed on the fixed build. The table fills in once the measured resume is done.",
     "Run the same load test on both builds.",
     "Before: the last 3 minutes of his 19:24 game (frame and draw calls), the last breakdown line (renderers, materials), the run's peak resident memory from the perf file, and top's reading at 19:48, which also counts compressed memory."),
]


def table():
    head = "<tr><th>measure</th><th>before (his 19:24 game)</th><th>after (his save resumed)</th></tr>"
    rows = "".join(f"<tr><td>{E(n)}</td><td>{E(b)}</td><td>{E(a) if a else 'waiting'}</td></tr>" for n, b, a in TABLE)
    return f'<div class="tw"><table class="lt">{head}{rows}</table></div>'


CSS = ".ls .half svg.dr + svg.dr { margin-top:8px; }"


def lesson():
    p = ['<h2 id="frame-growth">Why the picture got slow, and how we fixed it</h2>',
         '<p class="lead">A lesson from 14 Nov night, right after the FindSmash fix. The rules were fast again, but the picture slowed down more the longer he played. What a frame computes, how much it grew, why, and the fix. Each step has its data engineering twin.</p>',
         '<div class="ls">']
    for i, (title, game, data, gtext, dtext, more) in enumerate(STEPS, 1):
        p.append(f'<div class="par">{tip(f"<span class=q><span class=num>{i}</span>{E(title)}</span>", E(more))}<div class="two">'
                 f'<div class="half"><b class="ht game">Game</b>{game()}<p class="tx">{E(gtext)}</p></div>'
                 f'<div class="half"><b class="ht data">Data</b>{data()}<p class="tx">{E(dtext)}</p></div></div>'
                 + (table() if i == len(STEPS) else "") + '</div>')
    p.append('</div><div class="oneline">Count what you create; if a count grows with time instead of with the game, something is not being given back.</div>')
    p.append('<p class="an">Sources: his perf file 2026-11-14-192516-valley.perf.jsonl (19:24 quick build), docs/DESIGN.md 14 Nov night (objects are reused), shift-game-design\'s brief. Frame numbers are medians per 3 minutes; the breakdown numbers are the game\'s own lists, every 3 minutes.</p>')
    return "".join(p)
