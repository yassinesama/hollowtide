"""Write docs/balance.html, the live balance page: every default comes from the content files, so the page never drifts.

Usage: python3 -I -B balance_page.py
Run it again after any content change (make balance). The page is one static file that opens from disk.
"""
import base64
import hashlib
import html
import json
import math
import os
import subprocess
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
ICONS = os.path.join(REPO, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")
OUT = os.path.join(REPO, "docs", "balance.html")
TREES_IN_REACH = 8  # DESIGN.md: a camp needs about 8 trees to run forever
ROCKS_IN_REACH = 3  # DESIGN.md: a mine needs about 3 rocks to run forever
MONSTERS = ["runner", "bat", "husk", "ghost", "golem", "rift_mother"]
ICON_NAMES = ["Buildings/lumber_camp", "Buildings/mine", "Buildings/combiner", "Buildings/forge",
              "Buildings/arrow_tower", "Buildings/belt", "Items/wood", "Items/stone_arrow", "Items/iron_arrow", "Items/fire_arrow",
              "Buildings/sawmill", "Items/plank"]


def load(name):
    with open(os.path.join(HERE, name)) as f:
        return json.load(f)


def merge(base, patch):
    if isinstance(base, dict) and isinstance(patch, dict):
        return {**base, **{k: merge(base[k], v) if k in base else v for k, v in patch.items()}}
    return patch


def recipe_for(building, item):
    return next(r for r in building["recipes"] if item in r.get("out", {}))


def multiplier(enemy, kind):
    """Damage taken per point dealt, the way the sim and check.py read it."""
    if kind in enemy["immune"]:
        return 0.0
    return max(0.0, 1.0 - enemy["resist"].get(kind, 0.0)) * enemy["weakTo"].get(kind, 1.0)


def content_numbers():
    b, nodes, enemies = load("buildings.json"), load("nodes.json"), load("enemies.json")
    ring0 = load("rings.json")["0"]
    b0, enemies0 = merge(b, ring0.get("buildings", {})), merge(enemies, ring0.get("enemies", {}))
    feeds, feeds0 = b["arrow_tower"]["feeds"], b0["arrow_tower"]["feeds"]
    stone = recipe_for(b["combiner"], "stone_arrow")
    plank = recipe_for(b["sawmill"], "plank")
    iron, fire, forge = recipe_for(b["combiner"], "iron_arrow"), recipe_for(b["combiner"], "fire_arrow"), recipe_for(b["forge"], "iron")
    belt = b["belt"]
    inputs = {
        "campSeconds": nodes["woods"]["secondsPerItem"], "trees": TREES_IN_REACH, "woodRegrow": nodes["woods"]["regrowPerSecond"],
        "mineSeconds": nodes["quarry"]["secondsPerItem"], "rocks": ROCKS_IN_REACH, "stoneRegrow": nodes["quarry"]["regrowPerSecond"],
        "oreSeconds": nodes["iron"]["secondsPerItem"], "coalSeconds": nodes["coal"]["secondsPerItem"],
        "combinerSeconds": stone["seconds"], "recipeWood": stone["in"]["wood"], "recipeStone": stone["in"]["stone"],
        "forgeSeconds": forge["seconds"], "ironSeconds": iron["seconds"], "ironOut": iron["out"]["iron_arrow"], "ironWood": iron["in"]["wood"], "fireSeconds": fire["seconds"],
        "sawSeconds": plank["seconds"], "recipePlank": plank["in"]["wood"],
        "shotsWood": feeds["wood"]["shotsPerItem"], "shotsPlank": feeds["plank"]["shotsPerItem"], "shotsStone": feeds["stone_arrow"]["shotsPerItem"],
        "shotsIron": feeds["iron_arrow"].get("shotsPerItem", 1), "shotsFire": feeds["fire_arrow"].get("shotsPerItem", 1),
        "storeWood": feeds["wood"]["storeMax"], "storePlank": feeds["plank"]["storeMax"], "storeStone": feeds["stone_arrow"]["storeMax"],
        "damageWood": feeds["wood"]["damage"], "damagePlank": feeds["plank"]["damage"], "damageStone": feeds["stone_arrow"]["damage"],
        "damageIron": feeds["iron_arrow"]["damage"], "damageFire": feeds["fire_arrow"]["damage"],
        "spsRing0": feeds0["wood"]["shotsPerSecond"], "spsFull": feeds["wood"]["shotsPerSecond"],
        "beltSpeed": belt["speed"], "beltSpacing": belt["spacing"],
        "runnerHealthRing0": enemies0["runner"]["hp"],
        "woodCamps": 1, "plankCamps": 1, "plankMills": 1, "stoneCamps": 1, "stoneMines": 1, "stoneCombiners": 1,
        "ironOreMines": 1, "ironCoalMines": 1, "ironForges": 1, "ironCamps": 1, "ironMakers": 1, "fireCoalMines": 1, "fireCamps": 1, "fireCombiners": 1,
    }
    for m in MONSTERS:
        inputs["health_" + m] = enemies[m]["hp"]
    kinds = {k: feeds[f]["damageKind"] for k, f in (("wood", "wood"), ("plank", "plank"), ("stone", "stone_arrow"), ("iron", "iron_arrow"), ("fire", "fire_arrow"))}
    names = {m: load("enemies.json")[m].get("displayName", m.replace("_", " ").capitalize()) for m in MONSTERS}
    mult = {ring: {m: {a: multiplier(e[m], k) for a, k in kinds.items()} for m in MONSTERS} for ring, e in (("0", enemies0), ("full", enemies))}
    return {"inputs": inputs, "mult": mult, "names": names, "kinds": kinds}


# The map Play starts (the bridge names it), and the headless sweep run on it (6 Nov, sim f86a311, cap 4, spacing 1.25):
# fire health out of 500 at each dawn, 0 is a lost run. The seeds gave the same numbers, so one run a row. Nobody plays, the
# hero stands idle. Sweep results do not follow the content, so run a new sweep when the waves or the towers change.
PLAY_MAP = "mountain-hold"
SWEEP_WAVES = "a quarter of the waves above, nights 1 to 3, the size before waves grew"
SWEEP = [
    ("Nothing added", [[500, 465, 0]]),
    ("Belt, 2 fed towers", [[500, 500, 45]]),
    ("3 fed towers", [[500, 500, 500]]),
    ("4 fed towers", [[500, 500, 500]]),
]
# Other night 3 waves: name, then fire at dawn with 2 fed towers and with 3.
NIGHT3_OPTIONS = [("4 of 10, 20 s apart", 500, 500), ("3 of 20, 15 s apart", 45, 500), ("4 of 20, 15 s apart", 0, 475), ("4 of 30, 20 s apart", 0, 30)]
SAFE, HURT = 400, 150  # fire health at dawn: from SAFE up is green, under HURT is red

# The wall finding of 6 Nov (play: runners broke a wall super quick). Before is fixed history, Now reads the content.
WALL_RUNNERS = 40  # the first night's batch on the Play map
WALL_TOWERS = 2
WALL_BEFORE = {"wood": 100, "stone": 400}


def tip(inner, words, right=False):
    return f'<span class="tip{" right" if right else ""}" tabindex="0">{inner}<span class="pop">{html.escape(words)}</span></span>'


def fire_cell(runs, night):
    """One night of one row: the worst seed shows, the tooltip names them all. A run that ended earlier leaves the cell dark."""
    alive = [r for r in runs if len(r) >= night]
    if not alive:
        return '<td class="none"></td>'
    vals = [r[night - 1] for r in alive]
    worst = min(vals)
    right = night >= 4
    if worst == 0:
        return f'<td class="dead">{tip("<b>lost</b>", f"Night {night}: the fire went out.", right)}</td>'
    cls = "best" if worst >= SAFE else "dead" if worst < HURT else "warn"
    seeds = ", ".join(str(v) for v in vals)
    return f'<td class="{cls}">{tip(f"<b>{worst}</b>", f"Night {night}: fire health at dawn, out of 500: {seeds}.", right)}</td>'


def sweep_rows(rows):
    return "".join(f'<tr><th>{html.escape(name)}</th>{"".join(fire_cell(runs, n) for n in range(1, 4))}</tr>' for name, runs in rows)


def option_cell(fire, towers, right):
    if fire == 0:
        return f'<td class="dead">{tip("<b>lost</b>", f"With {towers} fed towers the fire goes out on this night.", right)}</td>'
    cls = "best" if fire >= SAFE else "dead" if fire < HURT else "warn"
    return f'<td class="{cls}">{tip(f"<b>{fire}</b>", f"Fire health at dawn out of 500, with {towers} fed towers.", right)}</td>'


def play_waves():
    """The Play map's nights, from its file, one column a night."""
    m = load(os.path.join("maps", PLAY_MAP + ".json"))
    heads, batches, sizes, gaps, totals = [], [], [], [], []
    for night in sorted(m["waves"]["nights"], key=lambda n: n["night"]):
        row = night["perRift"][0]
        groups = row.get("groups", 1)
        heads.append(f'<th>Night {night["night"]}</th>')
        batches.append(f"<td><b>{groups}</b></td>")
        sizes.append(f'<td><b>{row["count"] // groups}</b></td>')
        gaps.append(f'<td><b>{row.get("secondsApart", 0):g}</b></td>')
        totals.append(f'<td><b>{sum(r["count"] for r in night["perRift"])}</b></td>')
    rows = [("Batches", batches), ("Runners a batch", sizes), ("Seconds between", gaps), ("Runners in all", totals)]
    body = "".join(f'<tr><th>{t}</th>{"".join(c)}</tr>' for t, c in rows)
    return m["name"], f'<table class="plain"><tr><th></th>{"".join(heads)}</tr>{body}</table>'


def sweep_block():
    name, waves = play_waves()
    heads = "".join(f"<th>Night {n}</th>" for n in range(1, 4))
    options = "".join(f'<tr><th>{html.escape(n)}</th>{option_cell(a, 2, False)}{option_cell(b, 3, True)}</tr>' for n, a, b in NIGHT3_OPTIONS)
    lines = [wall_block(), f'<h3>Waves on the Play map: {html.escape(name)}</h3>', waves,
             '<h3>Bot sweep: fire health at each dawn</h3>',
             f'<p class="sub">Out of 500. {html.escape(SWEEP_WAVES.capitalize())}. The hold as the map opens, the hero idle, nobody at the controls. Nights 4 to 6 are not swept. Today\'s wave size is not swept at all. Measured once, it does not recompute.</p>',
             f'<table><tr><th></th>{heads}</tr>{sweep_rows(SWEEP)}</table>',
             '<h3>Other night 3 waves, at the old size</h3>',
             '<p class="sub">Fire health at dawn, swept before waves went four times bigger. Bigger batches hurt far more than more batches.</p>',
             f'<table><tr><th></th><th>2 fed towers</th><th>3 fed towers</th></tr>{options}</table>']
    return "\n".join(lines)


def wall_cell(seconds, batch_seconds, words, right):
    """Seconds to break one edge. Green outlasts the time the towers need to kill the whole batch, red is under half of it."""
    cls = "best" if seconds >= batch_seconds else "warn" if seconds >= batch_seconds / 2 else "dead"
    return f'<td class="{cls}">{tip(f"<b>{seconds:.1f}</b>", words, right)}</td>'


def batch_cell(health, hits, damage, cap_words, right):
    """What one wooden edge has left once the towers have killed the whole batch."""
    left = health - hits * damage
    sum_words = f"{hits:g} hits of {damage:g} is {hits * damage:g} damage, against {health:g} health, {cap_words}."
    if left <= 0:
        return f'<td class="dead">{tip("<b>breaks</b>", sum_words + " The edge goes before the batch is dead.", right)}</td>'
    return f'<td class="best">{tip(f"<b>{left:g}</b><small>left</small>", sum_words + f" The edge lives, {left:g} left.", right)}</td>'


def wall_block():
    """The wall card: seconds for a batch of runners to break one edge, under each option, from the content's own numbers."""
    b, ring0 = load("buildings.json"), load("rings.json")["0"]
    enemies = merge(load("enemies.json"), ring0.get("enemies", {}))
    feeds = merge(b, ring0.get("buildings", {}))["arrow_tower"]["feeds"]["wood"]
    runner, wood, stone = enemies["runner"], b["walls"]["palisade"], b["walls"]["stone"]
    rate = runner["attacksPerSecond"]
    kill_every = math.ceil(runner["hp"] / feeds["damage"]) / feeds["shotsPerSecond"] / WALL_TOWERS
    batch_seconds = kill_every * WALL_RUNNERS

    def hits(cap):
        return sum(min(alive, cap) for alive in range(1, WALL_RUNNERS + 1)) * kill_every * rate

    def time(health, attackers, damage):
        return health / (attackers * damage * rate)

    damage = runner["damage"]
    cap = wood["maxAttackersPerEdge"]
    rows = []
    for name, w, s, what in (("Before", WALL_BEFORE["wood"], WALL_BEFORE["stone"], "The game until 6 November."),
                             ("Now", wood["hp"], stone["hp"], "Decided 6 November: walls at three times the health, runners hit as hard as before.")):
        def sum_words(health, attackers):
            return f"{health:g} health, {attackers} runners hitting for {damage:g} each second, is {time(health, attackers, damage):.1f} seconds."

        label = tip(f'<b>{html.escape(name)}</b><small>wood {w:g}, stone {s:g}, runner hits {damage:g}</small>', what)
        rows.append(f'<tr><th>{label}</th>'
                    + wall_cell(time(w, WALL_RUNNERS, damage), batch_seconds, sum_words(w, WALL_RUNNERS), False)
                    + wall_cell(time(w, cap, damage), batch_seconds, sum_words(w, cap), False)
                    + wall_cell(time(s, WALL_RUNNERS, damage), batch_seconds, sum_words(s, WALL_RUNNERS), False)
                    + wall_cell(time(s, cap, damage), batch_seconds, sum_words(s, cap), True)
                    + batch_cell(w, hits(WALL_RUNNERS), damage, f"all {WALL_RUNNERS} hit it at once", True)
                    + batch_cell(w, hits(cap), damage, f"only {cap} of the {WALL_RUNNERS} can hit it at once", True) + '</tr>')
    batch_tip = (f"{WALL_TOWERS} towers kill a ring 0 runner every {kill_every:g} seconds at best, so a batch of {WALL_RUNNERS} is dead in {batch_seconds:g} seconds. "
                 "This shows what one wooden edge has left by then. Best case: every shot lands, every runner on one edge.")
    heads = [("Wood", f"Seconds for {WALL_RUNNERS} runners to break one wooden edge. One edge is one tile of wall. They hit the moment they arrive, so a group arriving together can finish up to 1 second sooner.", False),
             (f"Wood, cap {cap}", f"The same, if only {cap} runners can hit one edge at once.", False),
             ("Stone", "The same for a stone wall.", False),
             (f"Stone, cap {cap}", "The stone edge with the cap.", True),
             ("Batch", batch_tip, True),
             (f"Batch, cap {cap}", batch_tip, True)]
    head = "".join(f"<th>{tip(t, words, right)}</th>" for t, words, right in heads)
    return "\n".join([
        f'<h3>Walls: seconds for {WALL_RUNNERS} runners to break one edge</h3>',
        f'<p class="sub">Sums, not played. Green lasts the {batch_seconds:g} seconds {WALL_TOWERS} towers need to kill the batch. The two Batch columns show what a wooden edge has left by then, if all {WALL_RUNNERS} stay on it; waves now walk as a front, so they spread over several edges. A full mend costs what the edge costs to build.</p>',
        f'<table class="walls"><tr><th></th>{head}</tr>{"".join(rows)}</table>'])


def icons():
    out = {}
    with tempfile.TemporaryDirectory() as tmp:
        for name in ICON_NAMES:
            small = os.path.join(tmp, name.replace("/", "_") + ".png")
            subprocess.run(["sips", "-Z", "56", os.path.join(ICONS, name + ".png"), "--out", small], check=True, capture_output=True)
            with open(small, "rb") as f:
                out[name] = "data:image/png;base64," + base64.b64encode(f.read()).decode()
    return out


PAGE = r"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Hollowtide balance</title>
<style>
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1180px; margin:0 auto; padding:20px 16px 80px; }
h1 { font-size:28px; margin:0 0 2px; } h3 { font-size:20px; margin:28px 0 8px; } .sub { color:#aab2bc; margin:0 0 12px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:absolute; z-index:20; left:0; top:calc(100% + 6px); width:270px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; white-space:normal; }
.tip:hover > .pop, .tip:focus > .pop { display:block; }
.right > .pop { left:auto; right:0; }
.bar { display:flex; flex-wrap:wrap; gap:8px; align-items:center; margin:10px 0 14px; }
button, select { background:#2d343d; color:#fff; border:1px solid #5a6470; border-radius:8px; padding:7px 13px; font:inherit; font-weight:600; cursor:pointer; }
button.go { background:#2fa35a; border-color:#2fa35a; }
.changed { color:#ffd166; font-size:14px; }
.pipe { border:2px solid; border-radius:12px; margin:12px 0; background:#1c2128; display:grid; grid-template-columns:150px 1fr; }
.pipe .head { padding:10px 12px; border-radius:9px 0 0 9px; color:#fff; }
.head .nm { font-weight:800; font-size:17px; } .head .big { font-size:40px; font-weight:800; line-height:1.05; } .head .sm { font-size:13px; }
.flow { display:flex; flex-wrap:wrap; align-items:center; gap:4px; padding:10px; }
.stack { display:flex; flex-direction:column; gap:4px; }
.arrow { color:#8b939d; font-size:20px; padding:0 2px; }
.box { display:block; background:#2d343d; border:2px solid #2d343d; border-radius:9px; padding:5px 8px; min-width:112px; }
.box.low { border-color:#e5484d; background:#4a1f22; }
.box .row { display:flex; align-items:center; gap:5px; font-size:13px; font-weight:600; }
.box img { width:24px; height:24px; } .box .rate { font-size:18px; font-weight:800; display:block; } .box .unit { font-size:12px; color:#cfd3d8; font-weight:400; }
input[type=number] { width:58px; background:#14171c; color:#fff; border:1px solid #5a6470; border-radius:6px; padding:3px 5px; font:inherit; font-size:14px; }
input.edited { border-color:#ffd166; color:#ffd166; }
.low-name { color:#ff8d90; font-weight:700; }
table { width:100%; border-collapse:separate; border-spacing:2px; table-layout:fixed; font-size:14px; }
th { text-align:left; padding:4px 6px; font-weight:600; } td { background:#2d343d; border-radius:4px; text-align:center; padding:0; }
td .tip { display:flex; flex-direction:column; width:100%; padding:4px 2px; } td b { font-size:17px; } td small { color:#cfd3d8; font-size:11px; }
td.best { background:#1f9d4d; color:#fff; } td.best small { color:#eafff0; } td.none { background:#0b0d11; color:#6b7480; }
td.warn { background:#d08e12; color:#14171c; } td.dead { background:#8f2f2f; color:#fff; } table.plain td { padding:4px 2px; }
table.walls th:first-child { width:24%; } table.walls th .tip { flex-direction:column; align-items:flex-start; }table.walls th small { display:block; color:#aab2bc; font-weight:400; font-size:12px; } td.warn small { color:#14171c; } td.dead small { color:#fff; }
.inputs { display:grid; grid-template-columns:repeat(auto-fit,minmax(260px,1fr)); gap:10px; }
.grp { background:#1c2128; border-radius:10px; padding:9px 12px; } .grp h4 { margin:0 0 6px; font-size:14px; color:#aab2bc; }
.field { display:flex; justify-content:space-between; align-items:center; gap:8px; font-size:14px; margin:4px 0; } .field .tip { flex:1; }
@media (max-width:1000px) {
  .pipe { grid-template-columns:1fr; } .pipe .head { border-radius:9px 9px 0 0; } .box { min-width:96px; }
  table { font-size:12px; } td b { font-size:14px; } th { padding:3px; } table.walls td b { font-size:13px; }
  .pop, .right > .pop { position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }
}
</style></head><body><main>
<h1>Hollowtide balance</h1>
<p class="sub">Change any number and everything recomputes. Sums on paper, not a played game. Hover or tap anything for the sum behind it.</p>
<div class="bar">
  <label class="tip" tabindex="0">Ring <select id="ring"><option value="0">0, first map</option><option value="full">full game</option></select><span class="pop">A ring is a build size. The first map plays at ring 0, where towers fire faster and a runner has less health.</span></label>
  <button class="go" id="save">Save my numbers</button>
  <button id="reset">Reset to the game's numbers</button>
  <span class="changed" id="changed"></span>
</div>
<div id="pipes"></div>
<h3>Kills a minute, one tower firing nonstop</h3>
<p class="sub">Small print is the cost of one kill. Green is the best ammo for that monster.</p>
<table id="kills"></table>
__SWEEP__
<h3>The numbers</h3>
<p class="sub">Yellow means changed from the game. Counts of camps, mines and so on are in the boxes above.</p>
<div class="inputs" id="inputs"></div>
</main>
<script>
var DATA = __DATA__;
var ICON = __ICONS__;
var STORE = "hollowtide-balance-__HASH__";
var I = {};
var LABELS = [
 ["Gathering", [["campSeconds","Lumber camp, seconds a wood","How fast a camp cuts when trees have wood. 2 means 30 wood a minute."],
  ["trees","Trees in a camp's reach","Trees inside the 3 tile circle. Example: 8 trees."],
  ["woodRegrow","Wood regrown a second, per tree","Trees grow back. 8 trees at 0.125 give back 1 wood a second in summer and 0.5 in winter, and one camp cuts 0.5, so it runs forever."],
  ["mineSeconds","Mine, seconds a stone","How fast a mine digs when rocks have stone."],
  ["rocks","Rocks in a mine's reach","Rocks inside the 3 tile circle."],
  ["stoneRegrow","Stone regrown a second, per rock","Rocks fill back. 3 rocks give back one stone every 6 seconds."],
  ["oreSeconds","Mine, seconds an iron ore","Ore does not grow back. It runs out, so this rate lasts only while the seam does."],
  ["coalSeconds","Mine, seconds a coal","Coal does not grow back either."]]],
 ["Making", [["sawSeconds","Sawmill, seconds a plank","One plank every this many seconds."],["recipePlank","Wood in one plank","Example: 2 means a sawmill eats 60 wood a minute at full speed."],
  ["combinerSeconds","Combiner, seconds a stone arrow","One stone arrow item every this many seconds."],
  ["recipeWood","Wood in one stone arrow item","Wood is the shafts."],["recipeStone","Stone in one stone arrow item","Stone is the tips."],
  ["forgeSeconds","Forge, seconds an iron","One iron ore and one coal in, one iron out."],
  ["ironSeconds","Combiner, seconds an iron arrow batch","Seconds for one batch. In the game a batch eats {ironWood} wood and 1 iron (the combiner recipe)."],["ironWood","Wood in one iron arrow batch","Wood that goes in with 1 iron."],["ironOut","Iron arrows a batch","How many arrows that batch makes."],
  ["fireSeconds","Combiner, seconds a fire arrow","1 wood and 1 coal go in, 1 fire arrow out."]]],
 ["Ammo", [["shotsWood","Shots from 1 wood","Example: 10 means 1 wood is 10 arrows."],["shotsPlank","Shots from 1 plank","Example: 30 from a plank that costs 2 wood is 15 shots a wood, against 10 from raw wood."],["shotsStone","Shots from 1 stone arrow item",""],
  ["shotsIron","Shots from 1 iron arrow",""],["shotsFire","Shots from 1 fire arrow",""],
  ["storeWood","Tower's store of wood shots","The most shots a tower holds. It takes an item only when the whole item fits."],["storePlank","Tower's store of plank shots","At 30 shots an item and a store of 100, a tower tops out at 90."],["storeStone","Tower's store of stone shots","At 30 shots an item and a store of 100, a tower tops out at 90."],
  ["damageWood","Damage, wood arrow",""],["damagePlank","Damage, plank arrow",""],["damageStone","Damage, stone arrow",""],["damageIron","Damage, iron arrow",""],["damageFire","Damage, fire arrow","Burning afterwards is not counted here."]]],
 ["Tower and belt", [["spsRing0","Tower shots a second, ring 0",""],["spsFull","Tower shots a second, full game",""],
  ["beltSpeed","Belt speed, tiles a second","How fast items ride."],["beltSpacing","Belt spacing, tiles between items","How close items can sit. Speed divided by spacing is items a second."]]],
 ["Monster health", [["runnerHealthRing0","Runner, ring 0","Ring 0 has its own, weaker runner."]]]
];
var PIPES = [
 {id:"wood", name:"Wood arrows", col:"#8a5a2b"},
 {id:"plank", name:"Plank arrows", col:"#a8793f"},
 {id:"stone", name:"Stone arrows", col:"#7c838c"},
 {id:"iron", name:"Iron arrows", col:"#8f2f2f", later:"Level 3"},
 {id:"fire", name:"Fire arrows", col:"#c2571a", later:"Level 3"}
];
function fmt(n) { if (!isFinite(n)) return "no limit"; var r = n > 0 && n < 1 ? Math.round(n * 100) / 100 : Math.round(n * 10) / 10; return String(r); }
function sps() { return document.getElementById("ring").value === "0" ? I.spsRing0 : I.spsFull; }
function camp() { return Math.min(60 / I.campSeconds, I.trees * I.woodRegrow * 60); }
function mine() { return Math.min(60 / I.mineSeconds, I.rocks * I.stoneRegrow * 60); }
function belt() { return 60 * I.beltSpeed / I.beltSpacing; }
var CAMP_SUM = "The slower of two: 60 divided by seconds a wood, and trees in reach times regrowth times 60. Over a short time a camp can cut faster than this, until its trees run bare. This is the summer figure: winter regrows at half, so a camp with few trees slows down.";
var MINE_SUM = "The slower of two: 60 divided by seconds a stone, and rocks in reach times regrowth times 60.";
var BELT_SUM = "60 times belt speed divided by spacing. Example: 0.75 divided by 0.375 is 2 items a second, 120 a minute. One belt.";
function model() {
 var B = belt(), w, s, c;
 var out = {};
 out.wood = {ammo:"Items/wood", item:"wood", shots:I.shotsWood, store:I.storeWood, flow:[
  {k:"camp", name:"Lumber camps", icon:"Buildings/lumber_camp", count:"woodCamps", rate:I.woodCamps*camp(), unit:"wood a minute", cap:I.woodCamps*camp(), sum:CAMP_SUM+" Times the number of camps."},
  {k:"belt", name:"Belt", icon:"Buildings/belt", rate:B, unit:"wood a minute at most", cap:B, sum:BELT_SUM}]};
 var wp = I.plankCamps*camp(), saw = I.plankMills*60/I.sawSeconds;
 out.plank = {ammo:"Items/plank", item:"planks", shots:I.shotsPlank, store:I.storePlank, flow:[
  {k:"camp", name:"Lumber camps", icon:"Buildings/lumber_camp", count:"plankCamps", rate:wp, unit:"wood a minute", cap:wp/I.recipePlank, sum:CAMP_SUM+" Divided by the wood in one plank, that is how many planks this wood can pay for."},
  {k:"saw", name:"Sawmills", icon:"Buildings/sawmill", count:"plankMills", rate:saw, unit:"planks a minute at most", cap:saw, sum:"Sawmills times 60 divided by seconds a plank."},
  {k:"belt", name:"Belt", icon:"Buildings/belt", rate:B, unit:"planks a minute at most", cap:B, sum:BELT_SUM}]};
 w = I.stoneCamps*camp(); s = I.stoneMines*mine(); c = I.stoneCombiners*60/I.combinerSeconds;
 out.stone = {ammo:"Items/stone_arrow", item:"stone arrows", shots:I.shotsStone, store:I.storeStone, flow:[
  {stack:[{k:"camp", name:"Lumber camps", icon:"Buildings/lumber_camp", count:"stoneCamps", rate:w, unit:"wood a minute", cap:w/I.recipeWood, sum:CAMP_SUM+" Divided by the wood in one item, that is how many items this wood can pay for."},
          {k:"mine", name:"Mines", icon:"Buildings/mine", count:"stoneMines", rate:s, unit:"stone a minute", cap:s/I.recipeStone, sum:MINE_SUM+" Divided by the stone in one item, that is how many items this stone can pay for."}]},
  {k:"comb", name:"Combiners", icon:"Buildings/combiner", count:"stoneCombiners", rate:c, unit:"items a minute at most", cap:c, sum:"Combiners times 60 divided by seconds an item."},
  {k:"belt", name:"Belt", icon:"Buildings/belt", rate:B, unit:"items a minute at most", cap:B, sum:BELT_SUM}]};
 var ore = I.ironOreMines*60/I.oreSeconds, ironCoal = I.ironCoalMines*60/I.coalSeconds, forge = I.ironForges*60/I.forgeSeconds, wi = I.ironCamps*camp(), make = I.ironMakers*60/I.ironSeconds;
 out.iron = {ammo:"Items/iron_arrow", item:"iron arrows", shots:I.shotsIron, store:0, flow:[
  {stack:[{k:"ore", name:"Mines on ore", icon:"Buildings/mine", count:"ironOreMines", rate:ore, unit:"ore a minute", cap:ore*I.ironOut, sum:"Mines times 60 divided by seconds an ore. Ore runs out. Times arrows a batch, that is how many arrows this ore can pay for."},
          {k:"ironcoal", name:"Mines on coal", icon:"Buildings/mine", count:"ironCoalMines", rate:ironCoal, unit:"coal a minute", cap:ironCoal*I.ironOut, sum:"Mines times 60 divided by seconds a coal. The forge eats one coal for each iron. Coal runs out."},
          {k:"forge", name:"Forges", icon:"Buildings/forge", count:"ironForges", rate:forge, unit:"iron a minute at most", cap:forge*I.ironOut, sum:"Forges times 60 divided by seconds an iron."}]},
  {k:"camp", name:"Lumber camps", icon:"Buildings/lumber_camp", count:"ironCamps", rate:wi, unit:"wood a minute", cap:wi/I.ironWood*I.ironOut, sum:CAMP_SUM},
  {k:"make", name:"Combiners", icon:"Buildings/combiner", count:"ironMakers", rate:make*I.ironOut, unit:"arrows a minute at most", cap:make*I.ironOut, sum:"Combiners times 60 divided by seconds a batch, times arrows a batch."},
  {k:"belt", name:"Belt", icon:"Buildings/belt", rate:B, unit:"arrows a minute at most", cap:B, sum:BELT_SUM}]};
 var coal = I.fireCoalMines*60/I.coalSeconds, wf = I.fireCamps*camp(), cf = I.fireCombiners*60/I.fireSeconds;
 out.fire = {ammo:"Items/fire_arrow", item:"fire arrows", shots:I.shotsFire, store:0, flow:[
  {stack:[{k:"coal", name:"Mines on coal", icon:"Buildings/mine", count:"fireCoalMines", rate:coal, unit:"coal a minute", cap:coal, sum:"Mines times 60 divided by seconds a coal. Coal runs out."},
          {k:"camp", name:"Lumber camps", icon:"Buildings/lumber_camp", count:"fireCamps", rate:wf, unit:"wood a minute", cap:wf, sum:CAMP_SUM}]},
  {k:"comb", name:"Combiners", icon:"Buildings/combiner", count:"fireCombiners", rate:cf, unit:"arrows a minute at most", cap:cf, sum:"Combiners times 60 divided by seconds a fire arrow."},
  {k:"belt", name:"Belt", icon:"Buildings/belt", rate:B, unit:"arrows a minute at most", cap:B, sum:BELT_SUM}]};
 return out;
}
function boxes(p) { var all = []; p.flow.forEach(function (s) { if (s.stack) all = all.concat(s.stack); else all.push(s); }); return all; }
function e(tag, cls, html) { var x = document.createElement(tag); if (cls) x.className = cls; if (html !== undefined) x.innerHTML = html; return x; }
function buildBox(pid, b) {
 var box = e("span", "tip box"); box.tabIndex = 0; box.id = "box_" + pid + "_" + b.k;
 var count = b.count ? '<input type="number" min="0" step="1" data-key="' + b.count + '" value="' + I[b.count] + '">' : "";
 box.innerHTML = '<span class="row"><img src="' + ICON[b.icon] + '" alt="">' + b.name + '</span>' + count + '<span class="rate"></span><span class="unit"></span><span class="pop"></span>';
 return box;
}
function arrow() { return e("span", "arrow", "&#8594;"); }
function buildPipes() {
 var m = model(), root = document.getElementById("pipes");
 PIPES.forEach(function (p) {
  var d = m[p.id], sec = e("section", "pipe"); sec.style.borderColor = p.col;
  var head = e("div", "head", '<div class="nm">' + p.name + (p.later ? ' <span class="sm">' + p.later + '</span>' : '') + '</div><div class="big" id="fed_' + p.id + '"></div><div class="sm">towers fed nonstop</div><div class="sm" id="low_' + p.id + '"></div>');
  head.style.background = p.col; sec.appendChild(head);
  var flow = e("div", "flow");
  d.flow.forEach(function (s) {
   if (s.stack) { var st = e("div", "stack"); s.stack.forEach(function (b) { st.appendChild(buildBox(p.id, b)); }); flow.appendChild(st); }
   else flow.appendChild(buildBox(p.id, s));
   flow.appendChild(arrow());
  });
  var t = e("span", "tip box right"); t.tabIndex = 0; t.id = "tower_" + p.id;
  t.innerHTML = '<span class="row"><img src="' + ICON["Buildings/arrow_tower"] + '" alt="">Towers</span><span class="rate"></span><span class="unit">shots a minute</span><span class="pop"></span>';
  flow.appendChild(t); sec.appendChild(flow); root.appendChild(sec);
 });
}
function update() {
 var m = model();
 var shotsPerMin = 60 * sps();
 PIPES.forEach(function (p) {
  var d = m[p.id], all = boxes(d), items = Infinity;
  all.forEach(function (b) { if (b.cap < items) items = b.cap; });
  var lows = all.filter(function (b) { return b.cap <= items * 1.005; }); // within half a percent counts as a tie
  all.forEach(function (b) {
   var el = document.getElementById("box_" + p.id + "_" + b.k), low = lows.indexOf(b) >= 0;
   el.classList.toggle("low", low);
   el.querySelector(".rate").textContent = fmt(b.rate);
   el.querySelector(".unit").textContent = b.unit;
   el.querySelector(".pop").textContent = b.sum + (low ? " This is the limit: it sets the whole line." : "");
  });
  var shots = items * d.shots, fed = shots / shotsPerMin;
  document.getElementById("fed_" + p.id).textContent = fmt(fed);
  document.getElementById("low_" + p.id).innerHTML = 'Held back by <b>' + lows.map(function (b) { return b.name; }).join(" and ") + '</b><br>' + fmt(items) + ' ' + d.item + ' a minute';
  var t = document.getElementById("tower_" + p.id);
  t.querySelector(".rate").textContent = fmt(shots);
  var hold = d.store ? " A full store of " + d.store + " shots lasts " + fmt(d.store / sps()) + " seconds." : "";
  t.querySelector(".pop").textContent = fmt(items) + " items a minute times " + d.shots + " shots an item is " + fmt(shots) + " shots. One tower firing nonstop uses " + fmt(shotsPerMin) + " a minute, so this feeds " + fmt(fed) + " towers." + hold;
 });
 drawKills();
 var n = Object.keys(I).filter(function (k) { return I[k] !== DATA.inputs[k]; }).length;
 document.getElementById("changed").textContent = n ? n + " changed from the game" : "";
 document.querySelectorAll("input[data-key]").forEach(function (x) { x.classList.toggle("edited", I[x.dataset.key] !== DATA.inputs[x.dataset.key]); });
 try { localStorage.setItem(STORE, JSON.stringify({i:I, ring:document.getElementById("ring").value})); } catch (err) {}
}
var AMMO = [["wood","Wood arrow"],["plank","Plank arrow"],["stone","Stone arrow"],["iron","Iron arrow"],["fire","Fire arrow"]];
function health(mon, ring) { return mon === "runner" && ring === "0" ? I.runnerHealthRing0 : I["health_" + mon]; }
function cost(a, hits) {
 if (a === "wood") return fmt(hits / I.shotsWood) + " wood";
 if (a === "plank") return fmt(hits / I.shotsPlank) + " planks, " + fmt(hits / I.shotsPlank * I.recipePlank) + " wood";
 if (a === "stone") return fmt(hits / I.shotsStone * I.recipeWood) + " wood, " + fmt(hits / I.shotsStone * I.recipeStone) + " stone";
 if (a === "iron") return fmt(hits / I.shotsIron / I.ironOut * I.ironWood) + " wood, " + fmt(hits / I.shotsIron / I.ironOut) + " iron";
 return fmt(hits / I.shotsFire) + " wood, " + fmt(hits / I.shotsFire) + " coal";
}
var DAMAGE = {wood:"damageWood", plank:"damagePlank", stone:"damageStone", iron:"damageIron", fire:"damageFire"};
function drawKills() {
 var ring = document.getElementById("ring").value, html = "<tr><th style='width:26%'></th>";
 AMMO.forEach(function (a) { html += "<th>" + a[1] + "</th>"; });
 html += "</tr>";
 Object.keys(DATA.names).forEach(function (mon) {
  var hp = health(mon, ring), best = 0, cells = [];
  AMMO.forEach(function (a) {
   var hit = I[DAMAGE[a[0]]] * DATA.mult[ring][mon][a[0]], hits = hit > 0 ? Math.ceil(hp / hit) : 0, kills = hits ? 60 * sps() / hits : 0;
   if (kills > best) best = kills;
   cells.push({a:a, hit:hit, hits:hits, kills:kills});
  });
  html += "<tr><th>" + DATA.names[mon] + "</th>";
  cells.forEach(function (c, i) {
   var right = i >= 2 ? " right" : "";
   if (!c.hits) { html += '<td class="none"><span class="tip' + right + '" tabindex="0">0<span class="pop">No damage: this monster takes nothing from ' + DATA.kinds[c.a[0]] + ' shots.</span></span></td>'; return; }
   html += '<td class="' + (c.kills === best ? "best" : "") + '"><span class="tip' + right + '" tabindex="0"><b>' + fmt(c.kills) + '</b><small>' + cost(c.a[0], c.hits) + '</small><span class="pop">' + hp + ' health, ' + fmt(c.hit) + ' a hit after its weakness or armour, so ' + c.hits + ' hits. 60 times ' + sps() + ' shots a second, divided by ' + c.hits + ', is ' + fmt(c.kills) + ' kills a minute. This counts only firing: no walking, no missed or wasted shots, no burning.</span></span></td>';
  });
  html += "</tr>";
 });
 document.getElementById("kills").innerHTML = html;
}
function buildInputs() {
 var box = document.getElementById("inputs");
 Object.keys(DATA.names).forEach(function (mon) { LABELS[4][1].push(["health_" + mon, DATA.names[mon] + (mon === "runner" ? ", full game" : ""), ""]); });
 LABELS.forEach(function (g, gi) {
  var grp = e("div", "grp", "<h4>" + g[0] + "</h4>");
  g[1].forEach(function (f) {
   var row = e("div", "field");
   // A help text names a game number as {key}: it is read from the game's rows, never typed (FTT-137).
   var words = f[2].replace(/\{(\w+)\}/g, function (_m, k) { return fmt(DATA.inputs[k]); });
   var label = words ? '<span class="tip' + (gi % 3 === 2 ? " right" : "") + '" tabindex="0">' + f[1] + '<span class="pop">' + words + '</span></span>' : "<span>" + f[1] + "</span>";
   row.innerHTML = label + '<input type="number" min="0" step="any" data-key="' + f[0] + '" value="' + I[f[0]] + '">';
   grp.appendChild(row);
  });
  box.appendChild(grp);
 });
}
function syncFields() { document.querySelectorAll("input[data-key]").forEach(function (x) { x.value = I[x.dataset.key]; }); }
function start() {
 I = JSON.parse(JSON.stringify(DATA.inputs));
 try { var old = JSON.parse(localStorage.getItem(STORE)); if (old) { Object.keys(old.i).forEach(function (k) { if (k in I) I[k] = old.i[k]; }); document.getElementById("ring").value = old.ring; } } catch (err) {}
 buildPipes(); buildInputs(); update();
 document.addEventListener("input", function (ev) {
  var key = ev.target.dataset ? ev.target.dataset.key : null;
  if (!key) return;
  var v = parseFloat(ev.target.value);
  if (!isNaN(v) && v >= 0) { I[key] = v; update(); }
 });
 document.getElementById("ring").addEventListener("change", update);
 document.getElementById("reset").addEventListener("click", function () { I = JSON.parse(JSON.stringify(DATA.inputs)); syncFields(); update(); });
 document.getElementById("save").addEventListener("click", function () {
  var changed = {};
  Object.keys(I).forEach(function (k) { if (I[k] !== DATA.inputs[k]) changed[k] = {game:DATA.inputs[k], mine:I[k]}; });
  var text = JSON.stringify({ring:document.getElementById("ring").value, changed:changed, all:I}, null, 1);
  var a = document.createElement("a");
  a.href = URL.createObjectURL(new Blob([text], {type:"application/json"}));
  a.download = "balance-inputs.json"; document.body.appendChild(a); a.click(); a.remove();
 });
}
start();
</script></body></html>
"""


def main():
    data = content_numbers()
    text = json.dumps(data, sort_keys=True)
    page = PAGE.replace("__DATA__", text).replace("__ICONS__", json.dumps(icons())).replace("__HASH__", hashlib.md5(text.encode()).hexdigest()[:8]).replace("__SWEEP__", sweep_block())
    with open(OUT, "w") as f:
        f.write(page)
    print(f"wrote {OUT}, {len(page) // 1024} KB")


if __name__ == "__main__":
    main()
