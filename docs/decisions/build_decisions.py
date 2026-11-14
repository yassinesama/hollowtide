#!/usr/bin/env python3
"""Print Yassine's decision page of 14 Nov 2026: cards to answer by number and letter, two sound links, a checklist for the 01:35 build.

Usage: build_decisions.py <output html> [--artifact]
Facts from docs/DESIGN.md (13 Nov evening and 14 Nov) and from shift-game-design's brief of 14 Nov; each tooltip names its source.
--artifact writes the page without doctype, html, head and body, for publishing as a claude.ai artifact.
"""
import html
import sys

E = html.escape
BG, CARD, DIM, LINE, TXT, WHITE = "#0f1216", "#1c2128", "#39414c", "#6b7480", "#aab2bc", "#e6e8eb"
RED, GREEN, AMBER, BLUE, TEAL, FIRE, STONE = "#d04a3a", "#2fa35a", "#d9a441", "#4b8fc9", "#2fb59a", "#e0883c", "#9aa3ad"
ARTIFACT = "--artifact" in sys.argv
COMBAT = "https://claude.ai/artifact/E9xydRvxxdy7nSFLGxhckq"
MUSIC = "https://claude.ai/artifact/N6jYgCfojhsMzE7AE8Q4ud"


def S(body, w=220, h=110):
    return f'<svg viewBox="0 0 {w} {h}" class="dr" role="img"><rect width="{w}" height="{h}" rx="6" fill="{BG}"/>{body}</svg>'


def t(x, y, s, c=TXT, size=9, anchor="middle", weight=400):
    return f'<text x="{x}" y="{y}" fill="{c}" font-size="{size}" font-weight="{weight}" text-anchor="{anchor}" font-family="-apple-system,Helvetica,Arial,sans-serif">{s}</text>'


def r(x, y, w, h, c, stroke=None, rx=2, op=1):
    s = f' stroke="{stroke}" stroke-width="1.2"' if stroke else ""
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{c}"{s} opacity="{op}"/>'


def ln(x1, y1, x2, y2, c=LINE, w=1.4, dash=False):
    d = ' stroke-dasharray="3 2"' if dash else ""
    return f'<line x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}" stroke="{c}" stroke-width="{w}"{d} stroke-linecap="round"/>'


def dot(x, y, rad=4, c=RED):
    return f'<circle cx="{x}" cy="{y}" r="{rad}" fill="{c}"/>'


def ring(x, y, rad, c, dash=False, w=1.4):
    d = ' stroke-dasharray="4 3"' if dash else ""
    return f'<circle cx="{x}" cy="{y}" r="{rad}" fill="none" stroke="{c}" stroke-width="{w}"{d}/>'


def arrow(x1, y1, x2, y2, c=LINE, w=1.4, dash=False):
    import math
    a = math.atan2(y2 - y1, x2 - x1)
    h1 = (x2 - 5 * math.cos(a - 0.45), y2 - 5 * math.sin(a - 0.45))
    h2 = (x2 - 5 * math.cos(a + 0.45), y2 - 5 * math.sin(a + 0.45))
    return ln(x1, y1, x2, y2, c, w, dash) + f'<polygon points="{x2},{y2} {h1[0]:.1f},{h1[1]:.1f} {h2[0]:.1f},{h2[1]:.1f}" fill="{c}"/>'


def belt(x, y, n, c=AMBER, vertical=False):
    out = ""
    for i in range(n):
        xx, yy = (x, y + i * 12) if vertical else (x + i * 12, y)
        out += r(xx, yy, 11, 11, "#3a2f1c", c, 1)
    return out


def half(label, body, colour):
    return f'<g>{t(55, 12, label, colour, 8.5, weight=700)}{body}</g>'


def two(left, right):
    """A before and after pair side by side in one 220 by 110 drawing."""
    return S(ln(110, 8, 110, 102, DIM, 1) + f'<g>{left}</g><g transform="translate(110,0)">{right}</g>')


# ---------------- drawings ----------------

def d_beside():
    mine = lambda: r(14, 40, 26, 26, STONE, None, 3) + t(27, 57, "mine", BG, 7.5, weight=700)
    left = half("today", mine() + belt(42, 47, 4) + t(66, 80, "full, nothing moves", RED, 8) + t(80, 46, "x", RED, 12, weight=700), RED)
    right = half("A", mine() + belt(42, 47, 4) + "".join(dot(48 + i * 12, 52.5, 2.6, STONE) for i in range(4)) + arrow(42, 70, 92, 70, GREEN) + t(66, 84, "stone flows", GREEN, 8), GREEN)
    return two(left, right)


def golem(x, y):
    return dot(x, y, 13, "#6a5d4d") + dot(x - 4, y - 4, 2, AMBER) + dot(x + 4, y - 4, 2, AMBER)


def d_golem():
    left = half("today", golem(60, 55) + "".join(arrow(10, 30 + i * 14, 40, 40 + i * 8, STONE) + ln(40, 40 + i * 8, 30, 30 + i * 12, RED) for i in range(3)) + t(60, 88, "0 damage, no reason", RED, 8), RED)
    right = half("C", golem(60, 55) + "".join(arrow(10, 30 + i * 14, 44, 44 + i * 6, STONE) for i in range(3)) + t(82, 36, "6", AMBER, 11, weight=700) + t(84, 50, "6", AMBER, 9, weight=700) + t(60, 88, "a quarter + said on screen", GREEN, 8), GREEN)
    return two(left, right)


def d_far():
    b = lambda: r(76, 40, 24, 24, STONE, None, 3)
    hero = lambda x: dot(x, 60, 4, WHITE)
    left = half("A", b() + hero(16) + r(10, 82, 90, 16, CARD, RED, 4) + t(55, 93, "The hero needs to be closer", RED, 7), TXT)
    right = half("B", b() + hero(16) + arrow(22, 60, 70, 54, GREEN, 1.4, True) + t(45, 82, "walks there, does it", GREEN, 8), GREEN)
    return two(left, right)


def d_cross():
    old = lambda: belt(10, 50, 8)
    left = half("A", old() + belt(46, 20, 6, BLUE, True) + r(44, 48, 15, 15, "none", GREEN, 2) + t(52, 98, "router asked for", GREEN, 8), GREEN)
    right = half("B", belt(10, 50, 3) + belt(70, 50, 3) + belt(46, 20, 6, BLUE, True) + t(52, 98, "old belt cut", RED, 8), RED)
    return two(left, right)


def d_queue():
    wall = lambda: "".join(r(8 + i * 18, 30, 16, 8, STONE) for i in range(5))
    left = half("before", wall() + "".join(dot(52, 46 + i * 11, 4) for i in range(5)) + t(55, 104, "1 piece hit, the rest wait", TXT, 8), TXT)
    right = half("now", wall() + "".join(dot(16 + i * 18, 46 + (i % 2) * 10, 4) for i in range(5)) + t(55, 104, "about 2x pieces hit", AMBER, 8), AMBER)
    return two(left, right)


def d_coal():
    dep = lambda: dot(52, 58, 12, "#2a2a2a") + t(52, 61, "coal", WHITE, 7)
    mines = "".join(r(x, y, 14, 14, STONE, None, 2) for x, y in ((20, 51), (70, 51), (45, 26), (45, 76)))
    left = half("A", dep() + mines + t(55, 104, "4 mines, 10 a minute each", GREEN, 8), GREEN)
    right = half("B", r(14, 44, 22, 22, "#7a5a3a", None, 3) + t(25, 58, "wood", WHITE, 6.5) + arrow(38, 55, 58, 55, LINE) + r(60, 44, 22, 22, FIRE, None, 3) + t(71, 58, "burn", BG, 6.5, weight=700) + arrow(84, 55, 100, 55, LINE) + t(55, 90, "2 wood make 1 coal", TXT, 8), TXT)
    return two(left, right)


def d_zone():
    b = ring(110, 55, 50, AMBER, True) + t(110, 12, "day: 40 tiles", AMBER, 8.5, weight=700)
    b += ring(110, 55, 50 * 9 / 40, BLUE, False, 2) + t(110, 79, "night: 9", BLUE, 8.5, weight=700) + dot(110, 55, 3.5, WHITE)
    return S(b)


def d_corner():
    pts = [(14, 80), (62, 80), (62, 30), (100, 30)]
    left = half("2 tiles (A)", "".join(ln(*pts[i], *pts[i + 1], AMBER, 3) for i in range(3)) + ln(30, 80, 30, 74, RED, 1.5, True) + t(34, 70, "wobble ignored", TXT, 7, "start"), GREEN)
    right = half("1 tile (B)", "".join(ln(*p, AMBER, 3) for p in ((14, 80, 30, 80), (30, 80, 30, 72), (30, 72, 40, 72), (40, 72, 40, 80), (40, 80, 62, 80), (62, 80, 62, 30), (62, 30, 100, 30))) + t(55, 100, "every wobble kept", RED, 8), TXT)
    return two(left, right)


def d_speed():
    rows = [("hero", 12, WHITE), ("bone hound", 8, TXT), ("runner", 4, RED)]
    b = ""
    for i, (n, v, c) in enumerate(rows):
        y = 28 + i * 26
        b += t(8, y + 8, n, TXT, 8.5, "start") + r(78, y, v * 10.5, 11, c, None, 2) + t(78 + v * 10.5 + 4, y + 9, f"{v} m/s", c, 8.5, "start", 700)
    return S(b)


def d_wall():
    b = "".join(r(30 + i * 30, 30, 26, 14, "#7a5a3a", None, 2, 1 - i * 0.28) for i in range(4))
    b += t(43, 58, "0 s", TXT, 8) + t(73, 58, "5 s", TXT, 8) + t(103, 58, "10 s", TXT, 8) + t(133, 58, "15 s", RED, 8, weight=700)
    b += "".join(dot(160 + (i % 3) * 12, 32 + (i // 3) * 12, 4) for i in range(6)) + t(172, 80, "runner pack", RED, 8)
    return S(b)


# ---------------- content ----------------
GD = "shift-game-design's brief of 14 Nov"
CARDS = [
    ("A building next to a belt", "A mine touching a belt gives nothing unless you drag from it. In your belt lab three mines sat full and no stone moved.", d_beside,
     [("A", "It feeds any belt you drew that touches its exit side", "Drawn past it or placed beside it, both work. Your lab then carries stone to the end. Built in the rules, switched off until you say yes (DESIGN.md, 14 Nov).", True),
      ("B", "Keep: drag from each building", "Nothing changes; every building needs its own drag.", False)],
     "Belts never grab other belts, either way. Source: DESIGN.md 14 Nov and " + GD + "."),
    ("Golems", "At night 7 they have 851 health and arrows do 0 to them: your 81 arrow towers did nothing. Only catapult rocks hurt (double).", d_golem,
     [("A", "Arrows do a quarter", "A stone arrow does 6 a hit, about 140 hits for one golem. Still immune to fire and frost.", False),
      ("B", "Keep the immunity, but say it", "\"Immune\" on the hit, the wave warning names it, towers prefer enemies they can hurt.", False),
      ("C", "Both", "A quarter damage and the screen says why it is low.", True)],
     "Numbers from shift-sim's replay of your 13 Nov valley game: 851 health, one catapult in range at 80 a hit every 5 s, about 4.5 minutes for the five. A runner at night 7 has 43 health. DESIGN.md 14 Nov."),
    ("A greyed button, hero too far", "Take down, Rebuild, Repair or Reinforce clicked while the hero is far away.", d_far,
     [("A", "Only the message", "\"The hero needs to be closer\". What the next build does.", False),
      ("B", "The message, and the hero walks there and does it", "As before the distance number was removed.", True)],
     "The distance number on buttons flickered and is gone (DESIGN.md 13 Nov evening)."),
    ("A belt drawn straight across another", "One tile where the new belt crosses an old one.", d_cross,
     [("A", "Ask for a router, as today", "The crossing is refused until a router or bridge goes there.", True),
      ("B", "Cut the old belt", "The new belt wins, the old line is split in two.", False)],
     "A belt drawn along another already replaces it (decided 13 Nov evening). DESIGN.md."),
    ("Enemies queueing at a wall", "Fixed: an enemy stuck behind others walks to the next free piece of the same wall. They now hit about twice as many pieces at once, so nights get harder.", d_queue,
     [("A", "Keep it", "Nights are harder than before.", False),
      ("B", "Keep it, and soften walls or waves", "Lower wall damage or wave size, numbers after the bots' before and after (coming).", False),
      ("C", "Revert", "Enemies queue behind one piece as before.", False)],
     "Source: " + GD + ". No pick yet: the bots' numbers are not in."),
    ("Coal", "Several mines can dig one deposit: 4 at most, 10 coal a minute each, and deposits never run out.", d_coal,
     [("A", "That is enough, no charcoal burner", "", True),
      ("B", "Also a charcoal burner", "A new building: 2 wood make 1 coal.", False)],
     "4 mines per deposit and unlimited deposits: DESIGN.md 13 Nov evening. 10 a minute: " + GD + "."),
    ("Night build zone", "You can build 9 tiles round the hero at night (his bow range), 40 by day.", d_zone,
     [("A", "Fine", "", False), ("B", "Smaller at night", "", False), ("C", "Larger at night", "", False)],
     "Built 14 Nov (sim 84e85c0), from your words \"very small, like his range of bow\". The drawing is to scale. DESIGN.md 14 Nov."),
    ("Belt corners", "A turn counts once you have moved 2 tiles the new way; a 1 tile wobble is ignored.", d_corner,
     [("A", "Fine", "", False), ("B", "1 tile", "Follows every move, the wobbles come back.", False), ("C", "3 tiles", "Even calmer, slower to turn.", False)],
     "From your idea \"keep the last turn as true\" (DESIGN.md 13 Nov evening)."),
    ("Hero speed", "12 m a second, 15 with Quick boots. A runner walks 4.", d_speed,
     [("A", "Keep 12", "", False), ("B", "Slower", "Say how much.", False)],
     "Set on 7 Nov when tiles became 1 m: his speed went x4 while other lengths doubled. content/hero.json."),
    ("A wooden wall against runners", "A wooden wall falls in about 15 s against a pack of runners.", d_wall,
     [("A", "Wanted", "Wood is the cheap first wall; stone holds.", False), ("B", "Too weak", "Make wood last longer.", False)],
     "Source: " + GD + "."),
]
LINKS = [
    ("Hit sounds", "Arrow hit, blade hit, swing: pick one per row by ear", COMBAT, "docs/sound/combat-sounds.html, all CC0, several takes per card and a crowd button."),
    ("Day music", "Six tracks now rotate by day: drop any you dislike", MUSIC, "docs/sound/more-music.html: Thatched Villagers plus five by the same composer; spares and night ideas are only on the page."),
]
TRY = [
    ("lab", "Open the belt lab", "Menu, tests, \"Test: belt lab\": a flat map, deposits on one side, a storehouse on the other, no enemies."),
    ("bend", "Draw a belt with bends from open ground", "The line should follow your drag, corners after 2 tiles."),
    ("redo", "Redraw over an existing belt", "It should replace the old tiles as drawn, never go red."),
    ("router", "Put a router on a belt corner", "The bend must stay."),
    ("drag", "Press on a building and drag", "The building lights green, the belt comes out of it."),
    ("two", "Click a building, then another", "The card should switch to the second one."),
    ("tree", "Click a deposit or trees", "A card with what is left, and \"Mines here\"."),
    ("dusk", "Watch dusk shrink the build circle", "From 40 tiles to 9 round the hero."),
    ("snow", "Look for snow patches in winter", "Patches on roofs and heads, not a slab, no roofs added."),
    ("ver", "Find the version stamp in the menu", "Date, time and kind of the build."),
    ("win", "Leave full screen with the Window button", "Your choice should be kept next time."),
    ("save", "Continue on your night 7 save", "It should load at once, no replay."),
]


def icon(kind):
    s = lambda b: f'<svg viewBox="0 0 24 24" class="ic">{b}</svg>'
    c = AMBER
    shapes = {
        "lab": r(3, 9, 6, 6, STONE) + r(15, 9, 6, 6, BLUE) + ln(9, 12, 15, 12, c, 2),
        "bend": f'<polyline points="3,19 12,19 12,6 21,6" fill="none" stroke="{c}" stroke-width="2.5"/>',
        "redo": ln(3, 12, 21, 12, DIM, 4) + ln(3, 12, 21, 12, c, 1.6, True),
        "router": f'<polyline points="3,19 12,19 12,4" fill="none" stroke="{c}" stroke-width="2.5"/>' + r(8, 15, 8, 8, "none", GREEN),
        "drag": r(3, 6, 9, 9, "none", GREEN) + arrow(12, 11, 22, 18, c, 1.6),
        "two": r(2, 7, 8, 8, STONE) + r(14, 7, 8, 8, "none", GREEN),
        "tree": dot(8, 10, 5, GREEN) + r(15, 14, 7, 6, STONE),
        "dusk": ring(12, 12, 9, AMBER, True) + ring(12, 12, 4, BLUE),
        "snow": r(4, 10, 16, 10, STONE) + dot(8, 9, 2, WHITE) + dot(15, 9, 2, WHITE),
        "ver": r(4, 6, 16, 12, "none", TXT) + t(12, 15, "v", TXT, 8, weight=700),
        "win": r(3, 5, 18, 14, "none", TXT) + r(3, 5, 18, 3, TXT),
        "save": f'<polygon points="7,5 19,12 7,19" fill="{GREEN}"/>',
    }
    return s(shapes[kind])


def tip(text, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{text}<span class="pop">{pop}</span></span>'


CSS = """
:root { color-scheme:dark; }
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.45 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1040px; margin:0 auto; padding-block:18px 90px; padding-left:max(16px, env(safe-area-inset-left, 0px)); padding-right:max(16px, env(safe-area-inset-right, 0px)); }
h1 { font-size:26px; margin:0 0 4px; } h2 { font-size:20px; margin:30px 0 6px; } .sub { color:#aab2bc; margin:0 0 12px; font-size:15px; }
.tip { position:relative; cursor:help; outline:none; }
.pop { display:none; position:fixed; z-index:1000; width:300px; box-sizing:border-box; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.45; box-shadow:0 6px 18px #000; text-align:left; pointer-events:none; }
.tip.open > .pop { display:block; }
@media (max-width:700px) { .pop { left:max(12px, env(safe-area-inset-left, 0px)) !important; right:max(12px, env(safe-area-inset-right, 0px)); top:auto !important; bottom:calc(12px + env(safe-area-inset-bottom, 0px)); width:auto; font-size:15px; } }
.cards { display:grid; grid-template-columns:repeat(2, minmax(0,1fr)); gap:12px; }
.card { background:#1c2128; border:1px solid #39414c; border-radius:12px; padding:12px; min-width:0; }
.hd { display:flex; gap:10px; align-items:center; margin-bottom:4px; }
.no { flex:none; width:40px; height:40px; border-radius:10px; background:#e6e8eb; color:#14171c; font-size:24px; font-weight:800; display:flex; align-items:center; justify-content:center; }
.tt { font-size:17px; font-weight:700; }
.ln { font-size:14px; color:#cfd3d8; margin:4px 0 8px; }
svg.dr { width:100%; height:auto; display:block; border-radius:6px; }
.opts { display:flex; flex-direction:column; gap:6px; margin-top:8px; }
.opt { display:flex; gap:8px; align-items:center; background:#232932; border:1px solid #39414c; border-radius:9px; padding:7px 9px; font-size:14px; }
.opt .k { flex:none; width:26px; height:26px; border-radius:7px; background:#39414c; color:#e6e8eb; font-weight:800; display:flex; align-items:center; justify-content:center; }
.opt.pick { border-color:#2fa35a; background:#1f3a2b; } .opt.pick .k { background:#2fa35a; color:#fff; }
.mine { margin-left:auto; flex:none; font-size:11px; font-weight:800; color:#fff; background:#2fa35a; border-radius:8px; padding:1px 7px; }
.src { font-size:12px; color:#8b939d; margin-top:8px; }
.links { display:grid; grid-template-columns:repeat(2, minmax(0,1fr)); gap:12px; }
.link { display:block; background:#1c2128; border:1px solid #4b8fc9; border-radius:12px; padding:12px; color:#e6e8eb; text-decoration:none; }
.link b { font-size:17px; } .link span { display:block; font-size:14px; color:#cfd3d8; margin-top:3px; } .link i { font-style:normal; color:#8cc4ff; font-size:13px; }
.try { display:grid; grid-template-columns:repeat(2, minmax(0,1fr)); gap:8px; }
.item { display:flex; gap:10px; align-items:center; background:#1c2128; border-radius:9px; padding:8px 10px; font-size:14px; min-width:0; }
.ic { width:26px; height:26px; flex:none; background:#0f1216; border-radius:6px; }
.box { flex:none; width:18px; height:18px; border:2px solid #6b7480; border-radius:4px; }
.answer { background:#1c2128; border:1px dashed #6b7480; border-radius:10px; padding:10px 12px; font-size:15px; margin:10px 0; }
@media (max-width:760px) { .cards, .links, .try { grid-template-columns:1fr; } }
"""

JS = """
(function () {
  function place(tip, show) {
    var pop = tip.querySelector('.pop'); if (!pop || window.innerWidth <= 700) return;
    var r = tip.getBoundingClientRect(), w = Math.min(300, window.innerWidth - 16);
    pop.style.left = Math.min(Math.max(8, r.left), window.innerWidth - w - 8) + 'px';
    if (!show) return;
    var h = pop.offsetHeight, top = r.bottom + 6;
    if (top + h > window.innerHeight - 8) top = Math.max(8, r.top - h - 6);
    pop.style.top = top + 'px';
  }
  var openedAt = 0;
  function closeAll(except) { document.querySelectorAll('.tip.open').forEach(function (t) { if (t !== except) t.classList.remove('open'); }); }
  function open(tip) { closeAll(tip); tip.classList.add('open'); place(tip, true); openedAt = Date.now(); }
  var hover = matchMedia('(hover: hover)').matches;
  document.addEventListener('mouseover', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.classList.contains('open')) open(t); });
  document.addEventListener('mouseout', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t && hover && !t.contains(e.relatedTarget)) t.classList.remove('open'); });
  document.addEventListener('focusin', function (e) { var t = e.target.closest && e.target.closest('.tip'); if (t) open(t); });
  document.addEventListener('click', function (e) {
    var t = e.target.closest && e.target.closest('.tip');
    if (!t) { closeAll(null); return; }
    if (t.classList.contains('open') && Date.now() - openedAt > 400) { t.classList.remove('open'); t.blur(); } else open(t);
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') closeAll(null); });
  function placeAll() { document.querySelectorAll('.tip').forEach(function (t) { place(t, false); }); }
  addEventListener('load', placeAll); addEventListener('resize', placeAll);
  addEventListener('scroll', function () { document.querySelectorAll('.tip.open').forEach(function (t) { place(t, true); }); }, true);
})();
"""


def card(n, title, line, draw, opts, source):
    o = []
    for k, label, detail, pick in opts:
        mine = '<span class="mine">pick</span>' if pick else ""
        body = f'<span class="k">{k}</span><span>{E(label)}</span>{mine}'
        o.append(tip(body, E(detail or label), "opt" + (" pick" if pick else "")) if detail else f'<span class="opt{" pick" if pick else ""}">{body}</span>')
    return (f'<div class="card"><div class="hd"><span class="no">{n}</span><span class="tt">{E(title)}</span></div>'
            f'<p class="ln">{E(line)}</p>{draw()}<div class="opts">{"".join(o)}</div><div class="src">{tip("Source", E(source))}</div></div>')


def page():
    p = []
    if ARTIFACT:
        p.append('<title>Decisions 14 Nov</title><meta name="claude:viewport-fit-sides" content="cover"><style>' + CSS + '</style><main>')
    else:
        p.append('<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover"><title>Decisions 14 Nov</title><style>' + CSS + '</style></head><body><main>')
    p.append('<h1>Decisions, 14 Nov</h1>')
    p.append('<p class="sub">Answer in chat by number and letter, for example "1A 2C 3B". Green is game design\'s pick. Tap anything for the detail.</p>')
    picks = " ".join(f"{i}{k}" for i, c in enumerate(CARDS, 1) for k, _, _, pk in c[3] if pk)
    p.append(f'<div class="answer">Game design\'s picks, to copy and change: <b>{picks}</b> (5, 7 to 10 have no pick yet)</div>')
    p.append('<h2>1. Decisions</h2><div class="cards">' + "".join(card(i, *c) for i, c in enumerate(CARDS, 1)) + '</div>')
    p.append('<h2>2. Pick by ear</h2><div class="links">' + "".join(
        f'<a class="link" href="{u}" target="_blank" rel="noopener"><b>{E(a)}</b><span>{E(b)}</span><i>Open the page</i></a>' for a, b, u, _ in LINKS) + '</div>')
    p.append('<h2>3. Try in the 01:35 build</h2><div class="try">' + "".join(
        tip(f'<span class="box"></span>{icon(k)}<span>{E(a)}</span>', E(b), "item") for k, a, b in TRY) + '</div>')
    p.append('<p class="src">Made 14 Nov by shift-sound for shift-game-design, from docs/DESIGN.md (13 Nov evening, 14 Nov) and game design\'s brief.</p>')
    p.append('</main><script>' + JS + '</script>' + ('' if ARTIFACT else '</body></html>'))
    return "\n".join(p)


out = page()
for bad in ("—", "–"):
    assert bad not in out, bad
open(sys.argv[1], "w").write(out)
print("wrote", sys.argv[1], len(out) // 1024, "KB")
