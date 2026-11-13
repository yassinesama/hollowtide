"""Build docs/ranges.html: every reach in the game drawn to scale on a one metre grid, from content/.

Usage: python3 build_page.py <output html> [--artifact]
Numbers come from content/hero.json, enemies.json, units.json, buildings.json and tech.json (lengths are in tiles,
one tile is one metre: limits.json lengthsIn and GameContent.TileSize). Defaults the rules use when a field is missing
are read from sim/Game/Content.cs and named in DEFAULTS with where they come from. How each reach is measured is in
MEASURE, as answered by shift-sim; a drawing places bodies by that rule.
"""
import html
import json
import math
import pathlib
import sys

E = html.escape
ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = pathlib.Path(sys.argv[1])
ARTIFACT = "--artifact" in sys.argv
C = lambda name: json.loads((ROOT / "content" / name).read_text())
HERO, ENEMIES, UNITS, BUILDINGS, TECH = C("hero.json"), C("enemies.json"), C("units.json"), C("buildings.json"), C("tech.json")

# The reaches before Yassine's 13 Nov change: enemies.json as last committed before that day, read from git.
import subprocess
BEFORE_DAY = "2026-11-13"
BEFORE_LABEL = "13 Nov"
_rev = subprocess.run(["git", "-C", str(ROOT), "log", "-1", f"--before={BEFORE_DAY}T00:00", "--format=%h", "--", "content/enemies.json"], capture_output=True, text=True, check=True).stdout.strip()
OLD = json.loads(subprocess.run(["git", "-C", str(ROOT), "show", f"{_rev}:content/enemies.json"], capture_output=True, text=True, check=True).stdout)
TECH_SPEED = next(t["amount"] for t in TECH["techs"] if t["effect"] == "heroSpeedPct")

# Defaults from sim/Game/Content.cs when content leaves a field out (metres).
DEFAULTS = {
    "enemy_size": (0.8, "Content.cs: Radius = size 0.8 by default, halved"),
    "enemy_reach": (1.0, "Content.cs: AttackRange default 1, metres beyond its own edge"),
    "unit_size": (0.8, "Content.cs: unit size 0.8 by default"),
}
LONG_SIGHT = next(t["amount"] for t in TECH["techs"] if t["effect"] == "towerRangeAdd")

# How each reach is measured. Filled from shift-sim's answer (13 Nov); see the page's "How it is measured" section.
MEASURE = {}

TOWERS = [k for k, v in BUILDINGS.items() if v.get("kind") == "tower"]

# Colours: one meaning each.
BODY, ENEMY, OURS, BOW, SWORD, RANGED, MELEE, SPEED, AURA, MINR = "#e6e8eb", "#d04a3a", "#4b8fc9", "#2fb59a", "#d9a441", "#e0883c", "#d04a3a", "#9aa3ad", "#9b7be0", "#5b6b80"


def tip(text, pop, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{text}<span class="pop">{pop}</span></span>'


def grid(w, h, ox, oy, step=1, major=5):
    """Lines every metre over a w by h metre box whose centre is at ox, oy (metres)."""
    out = []
    x0, y0 = ox - w / 2, oy - h / 2
    for i in range(int(w) + 1):
        x = x0 + i
        out.append(f'<line x1="{x:.2f}" y1="{y0:.2f}" x2="{x:.2f}" y2="{y0 + h:.2f}" class="g{" mj" if round(x) % major == 0 else ""}"/>')
    for j in range(int(h) + 1):
        y = y0 + j
        out.append(f'<line x1="{x0:.2f}" y1="{y:.2f}" x2="{x0 + w:.2f}" y2="{y:.2f}" class="g{" mj" if round(y) % major == 0 else ""}"/>')
    return "".join(out)


def svg(w, h, body, label=""):
    """A drawing w by h metres, centre at 0, 0. 1 unit is 1 metre."""
    return f'<svg viewBox="{-w / 2} {-h / 2} {w} {h}" class="dr" role="img" aria-label="{E(label)}"><rect x="{-w / 2}" y="{-h / 2}" width="{w}" height="{h}" class="bg"/>{grid(w, h, 0, 0)}{body}</svg>'


def circle(x, y, r, color, fill=False, dash=False, width=0.12, op=1):
    f = f'fill="{color}" fill-opacity="{0.18 * op:.2f}"' if fill else 'fill="none"'
    d = ' stroke-dasharray="0.5 0.35"' if dash else ""
    return f'<circle cx="{x:.2f}" cy="{y:.2f}" r="{r:.3f}" {f} stroke="{color}" stroke-width="{width}"{d}/>'


def disc(x, y, r, color):
    return f'<circle cx="{x:.2f}" cy="{y:.2f}" r="{r:.3f}" fill="{color}"/>'


def wedge(x, y, r, deg, color, face=0):
    a0, a1 = math.radians(face - deg / 2), math.radians(face + deg / 2)
    p0 = (x + r * math.cos(a0), y + r * math.sin(a0))
    p1 = (x + r * math.cos(a1), y + r * math.sin(a1))
    big = 1 if deg > 180 else 0
    return f'<path d="M{x:.2f},{y:.2f} L{p0[0]:.2f},{p0[1]:.2f} A{r},{r} 0 {big} 1 {p1[0]:.2f},{p1[1]:.2f} Z" fill="{color}" fill-opacity="0.28" stroke="{color}" stroke-width="0.12"/>'


def arrow(x1, y1, x2, y2, color, width=0.14):
    a = math.atan2(y2 - y1, x2 - x1)
    h = 0.6
    p1 = (x2 - h * math.cos(a - 0.5), y2 - h * math.sin(a - 0.5))
    p2 = (x2 - h * math.cos(a + 0.5), y2 - h * math.sin(a + 0.5))
    return (f'<line x1="{x1:.2f}" y1="{y1:.2f}" x2="{x2:.2f}" y2="{y2:.2f}" stroke="{color}" stroke-width="{width}"/>'
            f'<polygon points="{x2:.2f},{y2:.2f} {p1[0]:.2f},{p1[1]:.2f} {p2[0]:.2f},{p2[1]:.2f}" fill="{color}"/>')


def label(x, y, s, color="#aab2bc", size=0.9, anchor="middle"):
    return f'<text x="{x:.2f}" y="{y:.2f}" fill="{color}" font-size="{size}" text-anchor="{anchor}">{E(s)}</text>'


def m(v):
    return f"{round(v, 2):g} m"


def f2(v):
    return f"{round(v, 2):g}"


# ---------------- data, from content ----------------
def enemy(k, table=None):
    e = (table or ENEMIES)[k]
    size = e.get("size", DEFAULTS["enemy_size"][0])
    reach = e.get("range", e.get("attackRange", e.get("reach", DEFAULTS["enemy_reach"][0])))
    return dict(key=k, name=e.get("displayName", k), r=size / 2, size=size, reach=reach, ranged=reach > 1.0, speed=e.get("speed", 0),
                windup=e.get("windupSeconds", 0), aps=e.get("attacksPerSecond", 0), dmg=e.get("damage", 0), flies=e.get("flies", False), boss=e.get("boss", False))


def unit(k):
    u = UNITS[k]
    size = u.get("size", DEFAULTS["unit_size"][0])
    return dict(key=k, name=u.get("displayName", k), r=size / 2, size=size, reach=u.get("range", 6), speed=u.get("speed", 3), aps=u.get("attacksPerSecond", 0), dmg=u.get("damage", 0))


def tower(k):
    b = BUILDINGS[k]
    return dict(key=k, name=b.get("displayName", k), tiles=b.get("tiles", 1), range=b.get("range", 8), min=b.get("minRange", 0), hits_air=b.get("hitsAir", False))


# ---------------- constants the rules keep in code, read from the code itself ----------------
import re

SIM = ROOT / "sim/Core"


def code_const(path, pattern, what):
    found = re.search(pattern, (SIM / path).read_text())
    assert found, f"{what} not found in {path}"
    return float(found.group(1))


MELEE_BODIES = code_const("World.Combat.cs", r"const float MeleeBodies = ([\d.]+)f", "MeleeBodies")
UNIT_MELEE = code_const("World.Combat.cs", r"const float UnitMeleeRange = ([\d.]+)f", "UnitMeleeRange")
ENEMY_MARGIN = code_const("World.Combat.cs", r"NearestUnit\(pos, reach \+ ([\d.]+)f", "enemy melee margin")
HERO_R = code_const("Tables.cs", r"public float Hp = 50, Speed = 3, Range = 6, Radius = ([\d.]+)f", "unit default radius")

MEASURE = [
    ("Enemy on the hero or a unit", f"Enemy centre to target centre, up to its reach + its own radius + {ENEMY_MARGIN:g} m. The target's body is not added. A runner: {enemy('runner')['reach']:g} + {enemy('runner')['r']:g} + {ENEMY_MARGIN:g} = {enemy('runner')['reach'] + enemy('runner')['r'] + ENEMY_MARGIN:g} m."),
    ("Enemy on a building", "Enemy centre to the nearest edge of the building's square, up to its reach + its own radius. On a wall: the gap to the wall line, less its radius and a small touch margin."),
    ("Bone archer", "On a unit or the hero as above (range + radius + margin, centre to centre); on a building to its edge. The fire arrow uses the same building attack."),
    ("Hero bow and sword", "His centre to the enemy's centre, no bodies. The sword's arc is centred on the line to the enemy he swings at, not the way he walks, and hits every enemy whose centre is inside it."),
    ("Our units", f"Archer and pyromancer: centre to centre. Melee units (reach {UNIT_MELEE:g} m or less) get + {MELEE_BODIES:g} m for the two bodies, so the knight hits at 2.5 m. With a focus or attack-move order they close in to range + half the enemy's radius."),
    ("Towers", f"Building centre to enemy centre. Long sight adds {LONG_SIGHT:g} m. The catapult's minimum range is centre to centre too."),
    ("Hero body", f"{HERO_R * 2:g} m across ({HERO_R:g} m radius), a constant in the code, not in content."),
]


def enemy_on_unit(e):
    return e["reach"] + e["r"] + ENEMY_MARGIN


def before(k):
    """The reach on a unit before 13 Nov, or None when it did not change (or the kind is new)."""
    if k not in OLD:
        return None
    old = enemy_on_unit(enemy(k, OLD))
    return old if abs(old - enemy_on_unit(enemy(k))) > 1e-6 else None


def unit_reach(u):
    return u["reach"] + (MELEE_BODIES if u["reach"] <= UNIT_MELEE else 0)


BOX = 24   # metres across every creature card, so they compare at one scale


def creature_card(name, sub, body, pop):
    return tip(f'<span class="card"><b class="cn">{E(name)}</b>{body}<span class="cl">{E(sub)}</span></span>', E(pop), "cw")


def enemy_cards():
    out = []
    for k in ENEMIES:
        e = enemy(k)
        reach = enemy_on_unit(e)
        col = RANGED if e["ranged"] else MELEE
        old = before(k)
        b = (circle(0, 0, old, "#6b7480", dash=True, width=0.1) if old else "") + circle(0, 0, reach, col, fill=True) + disc(0, 0, e["r"], ENEMY) + arrow(0, 0, min(e["speed"], BOX / 2 - 0.5), 0, SPEED)
        kind = "shoots" if e["ranged"] else "hits"
        sub = f"{kind} at {f2(reach)} m" + (f" (was {f2(old)})" if old else "") + f", walks {e['speed']:g} m/s"
        pop = (f"{e['name']}: body {e['size']:g} m across. Reaches the hero or a unit at {reach:.2f} m centre to centre "
               f"({e['reach']:g} reach + {e['r']:g} radius + {ENEMY_MARGIN:g}); a building at {e['reach'] + e['r']:.2f} m from its centre to the building's edge. "
               f"Walks {e['speed']:g} m a second (grey arrow: one second). Wind up before each blow {e['windup']:g} s, {e['aps']:g} blows a second, {e['dmg']:g} damage."
               + (" Flies." if e["flies"] else "") + (" Boss." if e["boss"] else "")
               + (f" Before {BEFORE_LABEL}: {f2(old)} m (faint dashed ring); now it must come {f2(old - reach)} m closer to hit." if old else ""))
        out.append(creature_card(e["name"], sub, svg(BOX, BOX, b, e["name"]), pop))
    return '<div class="cards">' + "".join(out) + '</div>'


def unit_cards():
    out = []
    for k in UNITS:
        u = unit(k)
        reach = unit_reach(u)
        b = circle(0, 0, reach, OURS, fill=True) + disc(0, 0, u["r"], OURS) + arrow(0, 0, u["speed"], 0, SPEED)
        sub = f"hits at {reach:g} m, walks {u['speed']:g} m/s"
        extra = f" ({u['reach']:g} + {MELEE_BODIES:g} for the two bodies)" if u["reach"] <= UNIT_MELEE else ""
        pop = f"{u['name']}: body {u['size']:g} m across. Hits at {reach:g} m centre to centre{extra}. Walks {u['speed']:g} m a second. {u['aps']:g} attacks a second, {u['dmg']:g} damage."
        out.append(creature_card(u["name"], sub, svg(BOX, BOX, b, u["name"]), pop))
    return '<div class="cards">' + "".join(out) + '</div>'


def hero_drawing():
    bow, sword, arc, aura = HERO["bowRange"], HERO["swordRange"], HERO["swordArcDegrees"], HERO["auraRadius"]
    b = (circle(0, 0, aura, AURA, dash=True) + circle(0, 0, bow, BOW, fill=True) + wedge(0, 0, sword, arc, SWORD) + disc(0, 0, HERO_R, BODY)
         + arrow(0, 0, min(HERO["speed"], 11), 0, SPEED))
    chips = [
        (BOW, f"bow {m(bow)}", f"Bow: hits an enemy whose centre is within {bow:g} m of his centre. {HERO['bowShotsPerSecond']:g} shots a second, {HERO['bowDamage']:g} damage."),
        (SWORD, f"axe {m(sword)}, {arc:g} degrees", f"Axe swing: every enemy whose centre is within {sword:g} m and inside a {arc:g} degree slice centred on the enemy he swings at. {HERO['swordHitsPerSecond']:g} swings a second, {HERO['swordDamage']:g} damage each." + (f" Each hit staggers for {HERO['swordStaggerSeconds']:g} s." if HERO.get("swordStaggerSeconds") else "")),
        (AURA, f"aura {m(aura)}", f"Aura: our units within {aura:g} m move {HERO['auraSpeedBonus'] * 100:g} percent faster."),
        (SPEED, f"walks {HERO['speed']:g} m/s", f"The grey arrow is one second of walking: {HERO['speed']:g} m. This is his base speed in hero.json, without boots; Quick boots add {TECH_SPEED:g} percent ({HERO['speed'] * (1 + TECH_SPEED / 100):g} m/s). It was set on 7 Nov when tiles became 1 m: every length doubled, the hero's speed four times (3 to 12), so he moves twice as fast as before. A runner walks {ENEMIES['runner']['speed']:g} m/s."),
        (BODY, f"body {HERO_R * 2:g} m", f"His body: {HERO_R * 2:g} m across, a constant in the code."),
    ]
    legend = "".join(tip(f'<span class="lg"><i style="background:{c}"></i>{E(t)}</span>', E(p)) for c, t, p in chips)
    return f'<div class="box hero">{svg(BOX, BOX, b, "the hero")}<div class="lgs">{legend}</div></div>'


def duel(enemy_key):
    e = enemy(enemy_key)
    bow, sword = HERO["bowRange"], HERO["swordRange"]
    theirs = enemy_on_unit(e)
    first = max(bow, theirs)
    W = first + 4
    hx = -W / 2 + 1.5
    ex = hx + first
    b = disc(hx, 0, HERO_R, BODY) + disc(ex, 0, e["r"], ENEMY)
    b += f'<line x1="{hx:.2f}" y1="-1.3" x2="{hx + bow:.2f}" y2="-1.3" stroke="{BOW}" stroke-width="0.3"/>'
    b += f'<line x1="{hx:.2f}" y1="-0.75" x2="{hx + sword:.2f}" y2="-0.75" stroke="{SWORD}" stroke-width="0.3"/>'
    b += f'<line x1="{ex:.2f}" y1="1.0" x2="{ex - theirs:.2f}" y2="1.0" stroke="{RANGED if e["ranged"] else MELEE}" stroke-width="0.3"/>'
    old = before(enemy_key)
    if old:
        b += f'<line x1="{ex:.2f}" y1="1.5" x2="{ex - old:.2f}" y2="1.5" stroke="#6b7480" stroke-width="0.22" stroke-dasharray="0.4 0.25"/>'
    b += label(hx, 2.4, "hero", BODY, 0.75) + label(ex, 2.4, e["name"].lower(), ENEMY, 0.75)
    if bow > theirs:
        gap = bow - theirs
        verdict = f"The hero hits first: his bow reaches at {bow:g} m, the {e['name'].lower()} at {f2(theirs)} m. It walks the last {f2(gap)} m under fire, about {gap / e['speed']:.1f} s at {e['speed']:g} m/s."
    elif theirs > bow:
        gap = theirs - bow
        verdict = f"The {e['name'].lower()} hits first: it reaches at {f2(theirs)} m, his bow at {bow:g} m. He must close {f2(gap)} m under its fire, about {gap / HERO['speed']:.2f} s at his {HERO['speed']:g} m/s."
    else:
        verdict = f"Both reach at {bow:g} m."
    sword_line = f"Axe against it: {sword:g} m against its {f2(theirs)} m, " + ("the axe lands first." if sword > theirs else "it lands first." if theirs > sword else "a draw.")
    old = before(enemy_key)
    was = f" Before {BEFORE_LABEL} it reached at {f2(old)} m (grey dashed bar)." if old else ""
    pop = verdict + " " + sword_line + was + " Green bar: bow. Amber: axe. Red or orange: the enemy's reach. Drawn at the distance where the first of them can hit."
    return tip(f'<span class="duel"><b class="cn">Hero against {E(e["name"].lower())}</b>{svg(W, 6, b, "duel")}<span class="cl">{E(verdict.split(":")[0])}</span></span>', E(pop), "dw")


def tower_cards():
    out = []
    TB = 2 * (max(tower(k)["range"] for k in TOWERS) + LONG_SIGHT) + 4
    for k in TOWERS:
        t = tower(k)
        half = t["tiles"] / 2
        b = circle(0, 0, t["range"] + LONG_SIGHT, OURS, dash=True, width=0.35) + circle(0, 0, t["range"], OURS, fill=True, width=0.35)
        if t["min"]:
            b += f'<circle cx="0" cy="0" r="{t["min"]}" fill="#0f1216" stroke="{MINR}" stroke-width="0.35"/>'
        b += f'<rect x="{-half}" y="{-half}" width="{t["tiles"]}" height="{t["tiles"]}" fill="{BODY}"/>'
        sub = f"{t['range']:g} m" + (f", not under {t['min']:g} m" if t["min"] else "")
        pop = (f"{t['name']}: shoots enemies whose centre is within {t['range']:g} m of the tower's centre ({t['range'] + LONG_SIGHT:g} m with Long sight, dashed)."
               + (f" Not closer than {t['min']:g} m (dark hole)." if t["min"] else "") + f" Footprint {t['tiles']:g} by {t['tiles']:g} m." + (" Hits flyers." if t["hits_air"] else ""))
        out.append(tip(f'<span class="card"><b class="cn">{E(t["name"])}</b>{svg(TB, TB, b, t["name"])}<span class="cl">{E(sub)}</span></span>', E(pop), "cw"))
    return '<div class="cards">' + "".join(out) + f'</div><p class="note">Towers are drawn at a smaller scale than creatures: each box is {TB:g} m across. Grid: 1 m, brighter every 5 m.</p>'


def measured():
    return '<div class="lgs">' + "".join(tip(f'<span class="word">{E(a)}</span>', E(b)) for a, b in MEASURE) + '</div>'


CSS = """
:root { color-scheme:dark; }
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.45 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:980px; margin:0 auto; padding-block:20px 90px; padding-left:max(16px, env(safe-area-inset-left, 0px)); padding-right:max(16px, env(safe-area-inset-right, 0px)); }
h1 { font-size:28px; margin:0 0 4px; } h2 { font-size:20px; margin:28px 0 8px; } .sub { color:#aab2bc; margin:0 0 10px; } .note { color:#aab2bc; font-size:13px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:fixed; z-index:1000; width:300px; box-sizing:border-box; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.45; box-shadow:0 6px 18px #000; white-space:normal; text-align:left; pointer-events:none; }
.tip.open > .pop { display:block; }
@media (max-width:700px) { .pop { left:max(12px, env(safe-area-inset-left, 0px)) !important; right:max(12px, env(safe-area-inset-right, 0px)); top:auto !important; bottom:calc(12px + env(safe-area-inset-bottom, 0px)); width:auto; font-size:15px; } }
svg.dr { width:100%; height:auto; display:block; border-radius:6px; }
svg .bg { fill:#0f1216; } svg .g { stroke:#1b2128; stroke-width:0.04; } svg .g.mj { stroke:#2b333d; stroke-width:0.08; }
svg text { font-family:-apple-system,Helvetica,Arial,sans-serif; }
.box { background:#1c2128; border-radius:10px; padding:10px 12px; margin:8px 0; }
.hero { max-width:460px; }
.lgs { display:flex; flex-wrap:wrap; gap:6px 12px; margin-top:8px; } .lg { font-size:14px; display:inline-flex; align-items:center; gap:6px; } .lg i { display:inline-block; width:12px; height:12px; border-radius:3px; }
.word { background:#2d343d; border-radius:14px; padding:4px 12px; font-size:14px; font-weight:600; }
.cards { display:grid; grid-template-columns:repeat(auto-fill, minmax(150px, 1fr)); gap:8px; }
.cw, .dw { display:block; } .card, .duel { display:flex; flex-direction:column; gap:4px; background:#1c2128; border-radius:10px; padding:8px; }
.cn { font-size:14px; } .cl { font-size:12px; color:#cfd3d8; }
.duels { display:grid; gap:8px; }
.key { display:flex; flex-wrap:wrap; gap:6px 12px; margin:6px 0; }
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
  var openedAt = 0, hover = matchMedia('(hover: hover)').matches;
  function closeAll(except) { document.querySelectorAll('.tip.open').forEach(function (t) { if (t !== except) t.classList.remove('open'); }); }
  function open(t) { closeAll(t); t.classList.add('open'); place(t, true); openedAt = Date.now(); }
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


def key():
    items = [("#6b7480", f"before {BEFORE_LABEL}, dashed"), (BODY, "a body"), (BOW, "hero bow"), (SWORD, "hero axe"), (MELEE, "enemy blow"), (RANGED, "enemy shot"), (OURS, "ours: units, towers"), (SPEED, "one second of walking"), (AURA, "hero aura")]
    return '<div class="key">' + "".join(f'<span class="lg"><i style="background:{c}"></i>{E(t)}</span>' for c, t in items) + '</div>'


def page():
    p = []
    if ARTIFACT:
        p.append('<title>Ranges</title><meta name="claude:viewport-fit-sides" content="cover"><style>' + CSS + '</style><main>')
    else:
        p.append('<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover"><title>Ranges</title><style>' + CSS + '</style></head><body><main>')
    p.append('<h1>Ranges</h1>')
    p.append(f'<p class="sub">Every reach drawn to scale on a 1 m grid, brighter every 5 m. Creatures share one scale ({BOX} m boxes). Tap any drawing for its numbers.</p>')
    p.append(key())
    p.append('<h2>The hero</h2>' + hero_drawing())
    p.append('<h2>Who hits first</h2><div class="duels">' + "".join(duel(k) for k in ("runner", "bone_archer", "golem")) + '</div>')
    p.append('<h2>Enemies</h2>' + enemy_cards())
    p.append('<h2>Our units</h2>' + unit_cards())
    p.append('<h2>Towers</h2>' + tower_cards())
    p.append('<h2>How the game measures</h2><p class="note">From shift-sim, 13 Nov. Tap one.</p>' + measured())
    p.append('<p class="note">Built by docs/ranges/build_page.py from content/hero.json, enemies.json, units.json, buildings.json and tech.json, and four constants read from sim/Core (melee margin, two bodies, unit melee limit, hero body).</p>')
    p.append('</main><script>' + JS + '</script>' + ('' if ARTIFACT else '</body></html>'))
    return "\n".join(p)


out = page()
for bad in ("—", "–"):
    assert bad not in out
OUT.write_text(out)
print("wrote", OUT, len(out) // 1024, "KB")
