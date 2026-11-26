"""Write docs/balance.html, the live balance page: every default comes from the content files, so the page never drifts.

Usage: python3 -I -B balance_page.py
Run it again after any content change (make balance). The page is one static file that opens from disk.
"""
import base64
import hashlib
import html
import importlib.util
import json
import math
import os
import subprocess
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
# The content files it reads. CONTENT_DIR points it at another content folder, the way content/audit.py takes it, so the audit's
# balance check reads the same folder as the rest of the audit (26 Nov, FTT audit-content-dir).
CONTENT = os.environ.get("CONTENT_DIR") or HERE
ICONS = os.path.join(REPO, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")
OUT = os.path.join(REPO, "docs", "balance.html")
# A camp needs about 8 trees and a mine about 3 rocks to run forever (DESIGN.md): what the page assumes is in a gatherer's reach,
# by the node it works. A node not named here (ore, coal: they do not grow back) needs no reach.
REACH = {"woods": 8, "quarry": 3}
MONSTERS = ["runner", "bat", "husk", "ghost", "golem", "rift_mother"]
TOWER = "arrow_tower"  # the page feeds this tower; its feeds list says which ammo exists


def load(name):
    with open(os.path.join(CONTENT, name)) as f:
        return json.load(f)


def merge(base, patch):
    if isinstance(base, dict) and isinstance(patch, dict):
        return {**base, **{k: merge(base[k], v) if k in base else v for k, v in patch.items()}}
    return patch


def content_check():
    """content/check.py, the one reader of the damage rules (its multiplier), loaded by path since -I leaves this folder off sys.path."""
    spec = importlib.util.spec_from_file_location("check", os.path.join(HERE, "check.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def maker(item, b, nodes, inputs, seen=()):
    """The step that makes one item, read from the content (26 Nov, FTT balance-page-fire): a node that gives it and the extractor
    that works that node, or else a building recipe whose out holds it, with a step for each of its inputs. None when nothing makes
    it. Every number the step uses goes into inputs under a key named after the row it came from."""
    if item in seen:
        return None
    node = next((n for n, v in nodes.items() if isinstance(v, dict) and v.get("item") == item), None)
    if node:
        ext = next((k for k, v in b.items() if isinstance(v, dict) and v.get("kind") == "extractor" and node in v.get("nodeKinds", [])), None)
        if ext is None:
            return None
        inputs[f"{node}.seconds"] = nodes[node]["secondsPerItem"]
        if nodes[node].get("regrowPerSecond"):
            inputs[f"{node}.regrow"] = nodes[node]["regrowPerSecond"]
            inputs[f"{node}.reach"] = REACH.get(node, 1)
        return {"gather": node, "building": ext, "item": item}
    for k, v in b.items():
        for r in (v.get("recipes") or []) if isinstance(v, dict) else []:
            if item not in r.get("out", {}):
                continue
            key = f"{k}>{item}"
            ins = {i: maker(i, b, nodes, inputs, seen + (item,)) for i in r["in"]}
            if any(x is None for x in ins.values()):
                continue
            inputs[key + ".seconds"] = r["seconds"]
            inputs[key + ".out"] = r["out"][item]
            for i, n in r["in"].items():
                inputs[f"{key}.in.{i}"] = n
            return {"recipe": key, "building": k, "item": item, "in": ins}
    return None


def content_numbers():
    b, nodes, enemies, items = load("buildings.json"), load("nodes.json"), load("enemies.json"), load("items.json")
    ring0 = load("rings.json")["0"]
    b0, enemies0 = merge(b, ring0.get("buildings", {})), merge(enemies, ring0.get("enemies", {}))
    feeds, feeds0 = b[TOWER]["feeds"], b0[TOWER]["feeds"]
    belt = b["belt"]
    inputs = {"belt.speed": belt["speed"], "belt.spacing": belt["spacing"]}
    pipes = []
    for f, row in feeds.items():
        tree = maker(f, b, nodes, inputs)
        if tree is None:
            continue  # a feed nothing makes (audit names it): no pipe
        it = items.get(f, {})
        pipes.append({"id": f, "name": it.get("name", f).capitalize(), "plural": it.get("plural", f), "col": it.get("color", "#6b7480"),
                      "icon": it.get("icon", "Items/" + f), "later": f"Level {it['level']}" if it.get("level", 1) > 1 else "", "tree": tree})
        inputs[f + ".shots"] = row.get("shotsPerItem", 1)
        inputs[f + ".store"] = row.get("storeMax", 0)
        inputs[f + ".damage"] = row["damage"]
        inputs[f + ".sps0"] = feeds0[f]["shotsPerSecond"]
        inputs[f + ".sps"] = row["shotsPerSecond"]
    monsters = [m for m in MONSTERS if m in enemies]
    for m in monsters:
        inputs["hp." + m] = enemies[m]["hp"]
        if enemies0[m]["hp"] != enemies[m]["hp"]:
            inputs["hp0." + m] = enemies0[m]["hp"]
    kinds = {p["id"]: feeds[p["id"]]["damageKind"] for p in pipes}
    names = {m: enemies[m].get("displayName", m.replace("_", " ").capitalize()) for m in monsters}
    hit = content_check().multiplier
    mult = {ring: {m: {a: hit(e[m], bs[TOWER], bs[TOWER]["feeds"][a]) for a in kinds} for m in monsters}
            for ring, e, bs in (("0", enemies0, b0), ("full", enemies, b))}
    words = {"items": {k: {"name": v.get("name", k), "plural": v.get("plural", k)} for k, v in items.items()},
             "buildings": {k: v.get("displayName", k) for k, v in b.items() if isinstance(v, dict)}}
    return {"inputs": inputs, "mult": mult, "names": names, "kinds": kinds, "pipes": pipes, "words": words, "tower": TOWER}


def icon_names(data):
    def walk(t):
        yield "Buildings/" + t["building"]
        yield "Items/" + t["item"]
        for c in t.get("in", {}).values():
            yield from walk(c)
    out = {"Buildings/" + TOWER, "Buildings/belt"}
    for p in data["pipes"]:
        out.add(p["icon"])
        out.update(walk(p["tree"]))
    return sorted(n for n in out if os.path.exists(os.path.join(ICONS, n + ".png")))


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


def icons(names):
    out = {}
    with tempfile.TemporaryDirectory() as tmp:
        for name in names:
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
// Every pipe, box, label and kill column below is built from DATA, which the content gives: no item or recipe is named here
// (26 Nov, card balance-page-fire: a removed recipe used to break the page).
var W = DATA.words;
function iname(i) { return W.items[i] ? W.items[i].name : i; }
function iplural(i) { return W.items[i] ? W.items[i].plural : i; }
function bname(k) { return W.buildings[k] || k; }
function fmt(n) { if (!isFinite(n)) return "no limit"; var r = n > 0 && n < 1 ? Math.round(n * 100) / 100 : Math.round(n * 10) / 10; return String(r); }
function sps(f) { return document.getElementById("ring").value === "0" ? I[f + ".sps0"] : I[f + ".sps"]; }
function gatherRate(n) { var r = 60 / I[n + ".seconds"]; return (n + ".regrow") in I ? Math.min(r, I[n + ".reach"] * I[n + ".regrow"] * 60) : r; }
function belt() { return 60 * I["belt.speed"] / I["belt.spacing"]; }
var BELT_SUM = "60 times belt speed divided by spacing. One belt.";
// Walk one pipe's steps from the ammo back to the gatherers. fx is how many of the pipe's ammo one item of this step pays for.
function walk(p, visit) {
 (function go(t, fx, depth, path) {
  visit(t, fx, depth, path);
  if (t.in) Object.keys(t.in).forEach(function (i) { go(t.in[i], fx * I[t.recipe + ".out"] / I[t.recipe + ".in." + i], depth + 1, path + "/" + i); });
 })(p.tree, 1, 0, p.id);
}
function countKey(path) { return path + ".count"; }
function addCounts() { DATA.pipes.forEach(function (p) { walk(p, function (t, fx, d, path) { DATA.inputs[countKey(path)] = 1; }); }); }
function steps(p) {
 var levels = [];
 walk(p, function (t, fx, depth, path) {
  var n = I[countKey(path)], box = {k: path.replace(/\W/g, "_"), count: countKey(path), icon: "Buildings/" + t.building};
  if (t.gather) {
   box.name = bname(t.building) + ", " + iname(t.item);
   box.rate = n * gatherRate(t.gather); box.unit = iplural(t.item) + " a minute";
   box.sum = "How many times 60 divided by seconds a " + iname(t.item) + ((t.gather + ".regrow") in I ? ", or what its reach grows back if that is less" : ", until the seam runs out") + ".";
  } else {
   box.name = bname(t.building) + ", " + iplural(t.item);
   box.rate = n * 60 / I[t.recipe + ".seconds"] * I[t.recipe + ".out"]; box.unit = iplural(t.item) + " a minute at most";
   box.sum = "How many times 60 divided by seconds a batch, times " + I[t.recipe + ".out"] + " " + iplural(t.item) + " a batch.";
  }
  box.cap = box.rate * fx;
  if (fx !== 1) box.sum += " That pays for " + fmt(box.cap) + " " + p.plural + " a minute.";
  (levels[depth] = levels[depth] || []).push(box);
 });
 var flow = levels.reverse().map(function (l) { return l.length > 1 ? {stack: l} : l[0]; });
 flow.push({k: "belt", name: "Belt", icon: "Buildings/belt", rate: belt(), unit: p.plural + " a minute at most", cap: belt(), sum: BELT_SUM});
 return flow;
}
// What one ammo item costs in gathered things: at a gatherer, 1 / fx of its item.
function raw(p) { var out = {}; walk(p, function (t, fx) { if (t.gather) out[t.item] = (out[t.item] || 0) + 1 / fx; }); return out; }
function model() {
 var out = {};
 DATA.pipes.forEach(function (p) { out[p.id] = {flow: steps(p), shots: I[p.id + ".shots"], store: I[p.id + ".store"], item: p.plural}; });
 return out;
}
function boxes(p) { var all = []; p.flow.forEach(function (s) { if (s.stack) all = all.concat(s.stack); else all.push(s); }); return all; }
function e(tag, cls, html) { var x = document.createElement(tag); if (cls) x.className = cls; if (html !== undefined) x.innerHTML = html; return x; }
function img(name) { return ICON[name] ? '<img src="' + ICON[name] + '" alt="">' : ""; }
function buildBox(pid, b) {
 var box = e("span", "tip box"); box.tabIndex = 0; box.id = "box_" + pid + "_" + b.k;
 var count = b.count ? '<input type="number" min="0" step="1" data-key="' + b.count + '" value="' + I[b.count] + '">' : "";
 box.innerHTML = '<span class="row">' + img(b.icon) + b.name + '</span>' + count + '<span class="rate"></span><span class="unit"></span><span class="pop"></span>';
 return box;
}
function arrow() { return e("span", "arrow", "&#8594;"); }
function buildPipes() {
 var m = model(), root = document.getElementById("pipes");
 DATA.pipes.forEach(function (p) {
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
  t.innerHTML = '<span class="row">' + img("Buildings/" + DATA.tower) + 'Towers</span><span class="rate"></span><span class="unit">shots a minute</span><span class="pop"></span>';
  flow.appendChild(t); sec.appendChild(flow); root.appendChild(sec);
 });
}
function update() {
 var m = model();
 DATA.pipes.forEach(function (p) {
  var d = m[p.id], all = boxes(d), items = Infinity, shotsPerMin = 60 * sps(p.id);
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
  var hold = d.store ? " A full store of " + d.store + " shots lasts " + fmt(d.store / sps(p.id)) + " seconds." : "";
  t.querySelector(".pop").textContent = fmt(items) + " " + d.item + " a minute times " + d.shots + " shots each is " + fmt(shots) + " shots. One tower firing nonstop uses " + fmt(shotsPerMin) + " a minute, so this feeds " + fmt(fed) + " towers." + hold;
 });
 drawKills();
 var n = Object.keys(I).filter(function (k) { return I[k] !== DATA.inputs[k]; }).length;
 document.getElementById("changed").textContent = n ? n + " changed from the game" : "";
 document.querySelectorAll("input[data-key]").forEach(function (x) { x.classList.toggle("edited", I[x.dataset.key] !== DATA.inputs[x.dataset.key]); });
 try { localStorage.setItem(STORE, JSON.stringify({i:I, ring:document.getElementById("ring").value})); } catch (err) {}
}
function health(mon, ring) { return ring === "0" && ("hp0." + mon) in I ? I["hp0." + mon] : I["hp." + mon]; }
function cost(p, hits) {
 var r = raw(p), items = hits / I[p.id + ".shots"];
 return Object.keys(r).map(function (i) { return fmt(items * r[i]) + " " + iplural(i); }).join(", ");
}
function drawKills() {
 var ring = document.getElementById("ring").value, html = "<tr><th style='width:26%'></th>";
 DATA.pipes.forEach(function (p) { html += "<th>" + p.name + "</th>"; });
 html += "</tr>";
 Object.keys(DATA.names).forEach(function (mon) {
  var hp = health(mon, ring), best = 0, cells = [];
  DATA.pipes.forEach(function (p) {
   var hit = I[p.id + ".damage"] * DATA.mult[ring][mon][p.id], hits = hit > 0 ? Math.ceil(hp / hit) : 0, kills = hits ? 60 * sps(p.id) / hits : 0;
   if (kills > best) best = kills;
   cells.push({p:p, hit:hit, hits:hits, kills:kills});
  });
  html += "<tr><th>" + DATA.names[mon] + "</th>";
  cells.forEach(function (c, i) {
   var right = i >= cells.length / 2 ? " right" : "";
   if (!c.hits) { html += '<td class="none"><span class="tip' + right + '" tabindex="0">0<span class="pop">No damage: this monster takes nothing from ' + DATA.kinds[c.p.id] + ' shots.</span></span></td>'; return; }
   html += '<td class="' + (c.kills === best ? "best" : "") + '"><span class="tip' + right + '" tabindex="0"><b>' + fmt(c.kills) + '</b><small>' + cost(c.p, c.hits) + '</small><span class="pop">' + hp + ' health, ' + fmt(c.hit) + ' a hit after its weakness or armour, so ' + c.hits + ' hits. 60 times ' + sps(c.p.id) + ' shots a second, divided by ' + c.hits + ', is ' + fmt(c.kills) + ' kills a minute. This counts only firing: no walking, no missed or wasted shots, no burning.</span></span></td>';
  });
  html += "</tr>";
 });
 document.getElementById("kills").innerHTML = html;
}
// The number fields, grouped, each named from the row it came from.
function labels() {
 var gather = [], making = [], ammo = [], tower = [], seen = {};
 function add(list, key, name, words) { if (key in DATA.inputs && !seen[key]) { seen[key] = 1; list.push([key, name, words || ""]); } }
 DATA.pipes.forEach(function (p) {
  walk(p, function (t) {
   if (t.gather) {
    var g = t.gather, b = bname(t.building);
    add(gather, g + ".seconds", b + ", seconds a " + iname(t.item), "How fast one " + b.toLowerCase() + " works while there is " + iname(t.item) + " in reach.");
    add(gather, g + ".reach", iplural(t.item) + " sources in a " + b.toLowerCase() + "'s reach", "What the page assumes is inside the 3 tile circle.");
    add(gather, g + ".regrow", iname(t.item) + " grown back a second, per source", "Times the sources in reach, that is what a " + b.toLowerCase() + " can take forever.");
   } else {
    var r = t.recipe, b2 = bname(t.building);
    add(making, r + ".seconds", b2 + ", seconds a batch of " + iplural(t.item), "");
    Object.keys(t.in).forEach(function (i) { add(making, r + ".in." + i, iname(i) + " in one batch of " + iplural(t.item), ""); });
    add(making, r + ".out", iplural(t.item) + " a batch", "");
   }
  });
  add(ammo, p.id + ".shots", "Shots from 1 " + iname(p.id), "");
  add(ammo, p.id + ".store", "Tower's store of " + iname(p.id) + " shots", "The most shots a tower holds. It takes an item only when the whole item fits.");
  add(ammo, p.id + ".damage", "Damage, " + iname(p.id), "");
  add(tower, p.id + ".sps0", "Shots a second, " + iname(p.id) + ", ring 0", "");
  add(tower, p.id + ".sps", "Shots a second, " + iname(p.id) + ", full game", "");
 });
 add(tower, "belt.speed", "Belt speed, tiles a second", "How fast items ride.");
 add(tower, "belt.spacing", "Belt spacing, tiles between items", "How close items can sit. Speed divided by spacing is items a second.");
 var hp = [];
 Object.keys(DATA.names).forEach(function (m) { add(hp, "hp0." + m, DATA.names[m] + ", ring 0", "Ring 0 has its own, weaker one."); add(hp, "hp." + m, DATA.names[m] + ", full game", ""); });
 return [["Gathering", gather], ["Making", making], ["Ammo", ammo], ["Tower and belt", tower], ["Monster health", hp]];
}
function buildInputs() {
 var box = document.getElementById("inputs");
 labels().forEach(function (g, gi) {
  var grp = e("div", "grp", "<h4>" + g[0] + "</h4>");
  g[1].forEach(function (f) {
   var row = e("div", "field");
   var label = f[2] ? '<span class="tip' + (gi % 3 === 2 ? " right" : "") + '" tabindex="0">' + f[1] + '<span class="pop">' + f[2] + '</span></span>' : "<span>" + f[1] + "</span>";
   row.innerHTML = label + '<input type="number" min="0" step="any" data-key="' + f[0] + '" value="' + I[f[0]] + '">';
   grp.appendChild(row);
  });
  box.appendChild(grp);
 });
}
function syncFields() { document.querySelectorAll("input[data-key]").forEach(function (x) { x.value = I[x.dataset.key]; }); }
function start() {
 addCounts();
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
    page = PAGE.replace("__DATA__", text).replace("__ICONS__", json.dumps(icons(icon_names(data)))).replace("__HASH__", hashlib.md5(text.encode()).hexdigest()[:8]).replace("__SWEEP__", sweep_block())
    with open(OUT, "w") as f:
        f.write(page)
    print(f"wrote {OUT}, {len(page) // 1024} KB")


if __name__ == "__main__":
    main()
