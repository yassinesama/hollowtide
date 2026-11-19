"""Builds docs/code-audit.html from the data below. Run: python3 docs/tools/code-audit/page.py
The other scripts in this folder (cnt, files, kinds, touch) are the read only counters the audit's numbers came from."""
import html as H
OUT = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/code-audit.html"
R = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/"
e = H.escape

def tip(shown, pop, cls="", right=False, tag="span"):
    return f'<{tag} class="tip {cls}{" right" if right else ""}" tabindex="0">{shown}<span class="pop">{e(pop)}</span></{tag}>'

GREEN, AMBER, RED, BLUE, GREY, DARK, PURPLE, BROWN = "#1f9d4d", "#d08e12", "#c8423a", "#4b8fc9", "#555c66", "#0b0d11", "#7a5cc4", "#b06a2b"

# (a) verdict
good = [
    ("Rules are pure", "The sim (the part that computes what happens: who shoots, what a belt carries) is plain C# that cannot see Unity. Like a transformation layer with no dashboard code in it. Zero monster names inside its core."),
    ("Rows drive numbers", "19 monster rows, 28 building rows, 15 item rows in JSON. Change a price, restart, it applies. These are your source tables."),
    ("Commands in, events out", "86 kinds of order go in (place, remove, upgrade). 134 kinds of event come out. Nothing else crosses. Every order is logged one line each, so a game replays exactly."),
    ("Your saves are tests", "Games you really played are loaded and replayed by the tests, so a rule change that breaks your base is caught before a build."),
    ("Checks picture vs rules", "A check compares the drawn ground height with the rules floor on every cell. Another proves a pose table lands its strike where the model sheet says. Data quality tests between two layers."),
    ("The screen is isolated", "The UI code cannot see the rules at all. It reads a model the bridge fills, like a dashboard on a serving view. Only 4 monster names typed in it."),
]
bad = [
    ("5 ways to draw a monster", "Crowd, creature, boss, skinned and six hand made posed drawers. Each one handles place, height, fog, click and death by itself. A new monster forgets what the others had."),
    ("A thing has no home", "A monster is spread over about 12 places: row, rules code, model, pose table, a copy of the pose table, drawer file, icon, sounds, Book text. No list says what belongs to it."),
    ("3 upgrade ladders", "Material (wood, stone, iron), level arrays, and the new tiers list all live together. The arrow tower row carries two of them. Three copies that drift."),
    ("Height in 2 places", "The rules know floors and ramps. The drawing code holds the metres and works out part of the slope again. A dashboard recomputing a metric."),
    ("Freshness by hand", "The signal that tells the screen a building changed is a hand written checksum of chosen fields. A new field (the tier) was missing from it. The cleanup at a map change is a hand written list too."),
    ("4 readers of content", "The rules, the bridge, the drawing code and Python each parse the JSON their own way. No shared schema (the agreed list of columns), so one accepts what another refuses."),
]

# (c) add a monster today
steps = [
    ("1 Decision", "text", False, "design", "A dated line in the design log. One file."),
    ("2 Behaviour", "code", False, "sim", "New keys on the monster type, the code that reads them, the behaviour itself, new events. Bone clogger: 8 C# files."),
    ("3 Tests", "code", True, "sim", "Broke today: tests read the live content folder, so a price edit by content turned them red."),
    ("4 Row", "data", True, "content", "The JSON row, then four side tables (counters, cast, advice). Broke today: half written edits landed in the folder you play from."),
    ("5 Waves", "data", False, "content", "Which night sends it, in the map's wave block."),
    ("6 Model", "code", True, "feel", "A Blender script builds it, an export step writes the model file. Broke today: colour sheet and mirrored axis mistakes."),
    ("7 Pose table", "data", True, "feel", "The poses as numbers. Copied by hand into a second folder for the game: 7 files in one, 6 in the other today."),
    ("8 Drawer", "code", True, "world", "A new C# file per monster, 115 to 177 lines, with its walk and strike timings typed in. Broke today: flight, click box, life bar, body on death, wrong monster after a map change."),
    ("9 Art table", "run", True, "world", "The list of models the game can find. Refilled only by a full Mac build, so a new model is a grey box until then."),
    ("10 Icon", "run", True, "world, ui", "Rendered by a Unity run. Content cannot land its row before the picture exists."),
    ("11 Card, Book", "data", False, "ui", "Read from the row. Works by itself."),
    ("12 Sound", "data", False, "sound", "Rows in the sound table, keyed by event. Works by itself."),
    ("13 Proof", "code", False, "world", "A scripted scene that checks it by numbers."),
]

# (d) matrix
Y, P, N, O = "YES", "PART", "NO", "NA"
word = {Y: "yes", P: "partly", N: "no", O: "code"}
cols = ["One source of truth?", "One mechanism?", "Driven by rows?", "Reusable elsewhere?"]
coltips = [
    "Is there exactly one place that holds the fact, with everyone else reading it? Like one source table.",
    "Is there one piece of code doing the job, or several doing the same job side by side?",
    "Can you add or change it by editing data, with no programmer? A row in a table instead of an if in the code.",
    "Could this part be lifted into a totally new game as it is?",
]
rows = [
    ("Numbers", [
        ("Kind numbers", [(Y, "The content row. Price, life, damage, range."), (P, "Four readers parse the row their own way: rules, bridge, drawing, Python."), (Y, "Change the row, restart."), (Y, "A table of kinds works in any game.")]),
        ("Tower upgrade", [(N, "Three ladders: material, level arrays, tiers. The arrow tower row holds two."), (N, "Reinforce and Upgrade both exist as orders and as buttons."), (P, "Prices are rows, but the model per step is built from name endings typed in code (_stone, _iron, _plank)."), (N, "Nothing to lift until it is one ladder.")]),
        ("Monster abilities", [(Y, "Keys on the row: dome, club, charge, breath."), (P, "Each ability is code inside the shared core, not a plug in."), (P, "82 different keys across 19 rows. A new trick always needs new code."), (N, "The core now holds domes, skull junk and bosses.")]),
    ]),
    ("Looks", [
        ("Look of a monster", [(N, "Five code paths, each with its own list of names. The content check reads the C# files to find out how a monster is drawn."), (N, "Crowd, creature, boss, skinned, six posed drawers."), (N, "67 monster names typed in the drawing code, 59 more in the motion code."), (N, "Tied to this game's names.")]),
        ("Look of a building", [(P, "The model file named like the row is found with no code. Good. Tiers and motion are still by name."), (P, "One renderer, plus per kind motion files."), (P, "125 building names typed in the drawing code."), (P, "The find by file name idea is reusable.")]),
        ("Icons", [(Y, "One picture per kind, by name."), (P, "Made by a Unity run that itself names 10 monsters."), (P, "Automatic for buildings, by name for monsters."), (P, "The render step is reusable, its lists are not.")]),
        ("Sounds", [(Y, "One table, content/sounds.json, 160 events."), (Y, "One player."), (Y, "A row per event."), (Y, "Yes.")]),
        ("Words", [(Y, "Name, card text, Book text sit on the row."), (Y, "Cards and Book read the row."), (Y, "Yes."), (Y, "Yes.")]),
    ]),
    ("World", [
        ("Ground height", [(N, "Rules hold floors and ramps. Drawing holds metres, sent by a side door."), (N, "A rules grid, a second 0.5 m grid, an old polygon path, and the mesh code."), (P, "From the map's polygons."), (P, "The rules grid yes, the drawing part no.")]),
        ("Map", [(N, "A generator script, a design file and the written JSON all act as the source."), (P, "One loader in the rules. The Python check is a second judge."), (Y, "A map is a JSON file."), (P, "The format is, the generators are not.")]),
        ("Waves", [(N, "waves.json, a block inside the map, and a design file."), (P, "One spawner, three inputs."), (Y, "Counts per night are rows."), (P, "The spawner is generic.")]),
        ("Belts, junctions", [(Y, "One tile model since 5 Nov."), (Y, "One."), (Y, "Speeds and prices are rows."), (Y, "The strongest reusable part.")]),
        ("Walls, traps", [(Y, "One store each."), (Y, "One."), (Y, "Rows."), (Y, "Yes.")]),
    ]),
    ("Plumbing", [
        ("Commands", [(Y, "86 order types in one file."), (Y, "One Apply, one Check that gives the same answer without changing anything."), (O, "Orders are code by nature."), (Y, "Yes.")]),
        ("Events", [(Y, "One list of 134."), (P, "28 places in the drawing code still use the raw number instead of the name."), (O, "Code by nature."), (Y, "Yes.")]),
        ("Snapshot", [(Y, "One picture of the game per tick for the screen. The serving view."), (P, "Its change signal is a hand written checksum that missed the tier today."), (O, "Code by nature."), (Y, "Yes.")]),
        ("Save, replay", [(Y, "One format, each field stamped with the version that added it."), (Y, "One."), (O, "Code by nature."), (Y, "Yes.")]),
    ]),
]

# (e) problems
probs = [
    ("5 ways to draw a monster", "New monster forgets flight, click box, life bar, body.", "No shared road: each drawer does place, height, fog, death alone.", "One presenter: a look row per kind, one loop for everything shared.",
     "Example: World/Game/WorldGame.Clogger.cs keeps its own kind number, its own body list and its throw timings (0.12 s, 0.3 s) in C#. Flight height is typed in three files. A presenter is one piece of code every drawn thing passes through, like one pipeline all tables go through."),
    ("A thing has no home", "Five sessions and about 42 files for one monster.", "Row, model, poses, icon, sounds, drawer live in different trees, joined by naming habits.", "One folder per thing with a manifest, one check.",
     "Example: at audit time the bone clogger had its model, poses, drawer and sounds, but no row in content/enemies.json. A manifest is a small file listing what belongs to the thing, like a table's schema plus its file list."),
    ("3 upgrade ladders", "Damage typed twice, model picked by a name ending.", "Material, level arrays and tiers were each added as a new mechanism.", "One ladder: tiers. Stone and iron become tiers.",
     "Example: the arrow_tower row has tiers and levelDamage, levelRange, levelRate. World/Game/OakMotion.cs line 109 builds names with _stone, _iron, _plank. The UI has both Reinforce and Upgrade."),
    ("Height in 2 places", "Ramp drawn as a cliff, belts that teleport, ghosts in the floor.", "Rules know floors, drawing owns the metres and redoes part of the slope.", "The rules publish one height table. Everyone samples it.",
     "Example: World/Core/Ground.cs lines 68 to 88 work out by itself which plateau a ramp cell belongs to, and lines 101 to 134 keep an older second path. A good check already exists (HeightCheck); it should have nothing left to catch."),
    ("Freshness by hand", "A tier up did not redraw. Giants drawn on archers after a map change.", "A hand written checksum decides if buildings changed. A hand written list clears things at a new map.", "Bump a version where the rules change a building. Each drawer registers its own cleanup.",
     "Example: sim/View/SnapshotFiller.cs line 575 is the checksum, the tier was added to it today. World/Game/WorldGame.cs lines 294 to 300 name every cache of every drawer in one statement."),
    ("4 readers of content", "Content check green, map fails to load. Price edit breaks rules tests.", "No shared schema. Tests read the live folder.", "One loader, the rules' own. The check calls it. Tests use a frozen copy.",
     "Example: Bridge/UiGameBridge.cs lines 2292 to 2463 read about 30 row keys by itself. sim-tests/Fixtures.cs line 33 points tests at the live content folder. A frozen copy is called a fixture: a small fixed dataset kept only for tests."),
    ("Maps have 3 sources", "Rocks and firs removed three times. Half done map in your folder.", "Generator script, design file and JSON all claim the map. Three producers of decoration.", "A folder per map. Write to a waiting folder, promote after the rules accept it.",
     "Example: content/hand_maps.py (86 KB) writes the maps, the abbey also reads a design file, and decoration came from content rows, the mountain dressing and a rim pass. A waiting folder is called staging: nothing reaches the live folder until it passes."),
    ("The core is this game", "Nothing can be lifted into a new game today.", "Single monster tricks (dome, skull junk, bosses) were added inside the shared core.", "After the jam: tricks become plug ins in the game layer.",
     "Example: sim/Core holds World.Domes.cs, World.Junk.cs, World.Bosses.cs. The contract says the core must hold nothing this game invented. Not for now: too risky before the deadline."),
]

# (g) migration
now = [
    ("Completeness table", "One read only check, no Unity: for every kind, is the row there, does the rules loader take it, model, poses in sync, icon, sounds, Book line, used by a wave. Run before any build. No risk."),
    ("No 7th hand made drawer", "The next posed monster goes through one generic walker fed by a spec row, with walk, wind up, strike in the pose file. The six that work stay. Low risk: new code beside old."),
    ("One cleanup per run", "Each drawer registers its own cleanup and asks one helper for kind numbers. The long hand list goes. Low risk, mechanical."),
    ("Staging for content", "Generators write to a waiting folder. A headless run loads every map with the real rules, then promotes. Low risk."),
    ("Frozen data for tests", "Tests that assert a price or a count read a frozen copy. The tool for it already exists (two frozen copies are in use), it is just not the default yet. Low risk."),
    ("One ladder in the data", "A check refuses a row that has both tiers and level arrays. Drop the arrays where tiers exist. Low risk, content only."),
    ("Commit the .meta files", "Unity keeps import settings in small .meta files. Many for new art are not saved in git, so settings get lost. Low risk."),
    ("Version test", "A test: every order that changes a drawn building must move the buildings version. No risk."),
]
after = [
    ("Looks fully in data", "The look registry leaves the code. All monster drawers fold into the one presenter."),
    ("One content loader", "The rules' loader hands a typed catalog to bridge, screen and drawing."),
    ("One height table", "Published by the rules' view. Mesh, ghost and belts sample it."),
    ("Engine and game split", "Monster tricks leave the core. Folders become engine, game, packs."),
    ("Pack import and export", "A thing is a folder you can copy into another game and check."),
    ("Split the giant files", "WorldGame, UiGameBridge, and the proof scenes into their own module."),
]
never = [
    ("Core belts and combat", "They work and your saves depend on them."),
    ("Save format", "A change here stops your saved games loading."),
    ("Snapshot layout, crowd", "The fast path that draws hundreds of monsters. Touching it risks frame rate."),
    ("Folder renames", "The build scripts, the rules copy step and the commit guard all know the paths."),
    ("The six posed drawers", "They work today. Rewrite them after the jam."),
    ("The main scene", "One owner, hard to merge."),
]

css = """
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1180px; margin:0 auto; padding:20px 16px 80px; }
h1 { font-size:28px; margin:0 0 2px; } h3 { font-size:20px; margin:34px 0 10px; } .sub { color:#aab2bc; margin:0 0 14px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:absolute; z-index:50; left:0; top:100%; width:270px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; white-space:normal; }
.tip:hover > .pop, .tip:focus > .pop { display:block; }
.right > .pop { left:auto; right:0; }
.key { display:flex; flex-wrap:wrap; gap:6px; margin:6px 0 12px; } .key .k { padding:3px 12px; border-radius:6px; font-size:13px; font-weight:600; }
.g { display:grid; gap:8px; } .g6 { grid-template-columns:repeat(6,1fr); } .g4 { grid-template-columns:repeat(4,1fr); } .g3 { grid-template-columns:repeat(3,1fr); } .g2 { grid-template-columns:repeat(2,1fr); } .g7 { grid-template-columns:repeat(7,1fr); }
.chipb { display:flex; width:100%; box-sizing:border-box; border-radius:8px; padding:8px 10px; font-weight:700; font-size:14px; justify-content:center; text-align:center; min-height:44px; }
.vb { border:2px solid; border-radius:12px; padding:10px; margin:10px 0; background:#1c2128; } .vh { font-weight:800; margin:0 0 8px; font-size:15px; }
.two { display:grid; grid-template-columns:1fr 1fr; gap:14px; } .panel { background:#1c2128; border-radius:12px; padding:12px; } .panel h4 { margin:0 0 8px; font-size:16px; }
svg.dr { width:100%; height:auto; display:block; }
.step { display:flex; flex-direction:column; align-items:flex-start; width:100%; box-sizing:border-box; border-radius:8px; padding:7px 8px; font-size:13px; font-weight:700; border:3px solid #14171c; min-height:58px; }
.step small { font-weight:400; font-size:11px; opacity:0.9; } .broke { border-color:#ff6b5e; }
.big { font-size:40px; font-weight:800; line-height:1; } .lab { color:#aab2bc; font-size:13px; }
.nums { display:flex; gap:22px; flex-wrap:wrap; margin:10px 0 2px; }
.mx { width:100%; border-collapse:separate; border-spacing:2px; table-layout:fixed; font-size:13px; margin-bottom:6px; }
.mx th { text-align:left; font-weight:600; padding:3px 6px; width:170px; } .mx th.lv { width:auto; border-radius:6px 6px 0 0; text-align:center; background:#2d343d; padding:0; }
.mx th.lv .tip { display:flex; justify-content:center; padding:5px 2px; }
.grp td { color:#aab2bc; font-size:12px; font-weight:700; padding:7px 0 1px 6px; text-transform:uppercase; }
.c { border-radius:4px; text-align:center; padding:0; } .c .tip { display:flex; justify-content:center; width:100%; padding:5px 2px; min-height:18px; }
.YES { background:#1f9d4d; color:#fff; font-weight:700; } .PART { background:#d08e12; color:#14171c; font-weight:700; } .NO { background:#c8423a; color:#fff; font-weight:700; } .NA { background:#0b0d11; color:#8b939d; }
.DATA { background:#4b8fc9; color:#0d1620; } .CODE { background:#555c66; color:#fff; } .RUN { background:#7a5cc4; color:#fff; }
.count { text-align:center; font-size:15px; } .tot th { color:#aab2bc; }
.q { display:block; background:#1c2128; border:1px solid #39414c; border-left:5px solid #c8423a; border-radius:10px; padding:10px 12px; }
.qn { display:inline-block; background:#c8423a; color:#fff; font-weight:800; width:24px; height:24px; line-height:24px; text-align:center; border-radius:50%; margin-right:7px; }
.qt { font-size:16px; } .ql { display:block; font-size:14px; color:#cfd3d8; margin-top:5px; } .ql b { display:inline-block; width:62px; font-size:11px; text-transform:uppercase; }
.tree { background:#1c2128; border-radius:12px; padding:12px; font:14px/1.5 ui-monospace,Menlo,monospace; }
.tr { display:flex; width:100%; align-items:center; gap:8px; padding:1px 0; } .sq { display:inline-block; width:12px; height:12px; border-radius:3px; flex:none; } .tr i { font-style:normal; color:#aab2bc; font-family:-apple-system,Helvetica,Arial,sans-serif; font-size:13px; }
.colh { font-weight:800; border-radius:8px 8px 0 0; padding:7px 10px; } .colb { background:#1c2128; border-radius:0 0 8px 8px; padding:8px; display:grid; gap:6px; }
.it { display:flex; width:100%; box-sizing:border-box; background:#2d343d; border-radius:6px; padding:6px 9px; font-size:14px; font-weight:600; }
details { background:#1c2128; border-radius:10px; padding:10px 14px; margin:12px 0; } summary { cursor:pointer; font-weight:700; } details li { font-size:14px; margin:4px 0; word-break:break-word; }
@media (max-width:1000px) {
  .g6, .g4, .g7 { grid-template-columns:repeat(2,1fr); } .g3, .two { grid-template-columns:1fr; }
  .mx { font-size:11px; } .mx th { width:78px; }
  .pop, .right > .pop { position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }
}
"""

p = []
A = p.append
A(f'<!doctype html>\n<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">\n<title>Hollowtide code audit</title>\n<style>{css}</style></head><body><main>')
A('<h1>Code audit: can we add things easily?</h1>')
A('<p class="sub">Read only review, 19 Nov. Nothing was run or changed. Hover or tap anything for the detail.</p>')
A('<div class="key">'
  + f'<span class="k YES">{tip("Good", "Works as one clean piece. Keep it.")}</span>'
  + f'<span class="k PART">{tip("Partly", "Right idea, with a leak or a second copy somewhere.")}</span>'
  + f'<span class="k NO">{tip("Hurts", "Costs time every time something is added. A red border also marks a step that broke today.")}</span>'
  + f'<span class="k DATA">{tip("Data", "A row or a file. No programmer needed. Like editing a table.")}</span>'
  + f'<span class="k CODE">{tip("Code", "Needs a programmer session to write C#.")}</span>'
  + f'<span class="k RUN">{tip("Unity run", "Needs the heavy Unity program to start. One at a time on this Mac, so everyone waits.")}</span>'
  + f'<span class="k NA">{tip("Code by nature", "Not something data could ever drive. Fine.")}</span>'
  + '</div>')

# (a)
A(f'<div class="vb" style="border-color:{GREEN}"><div class="vh" style="color:#5fd08a">Keep</div><div class="g g6">')
for i, (t, d) in enumerate(good):
    A(tip(e(t), d, "chipb YES", right=i >= 3))
A('</div></div>')
A(f'<div class="vb" style="border-color:{RED}"><div class="vh" style="color:#ff8a80">Hurts</div><div class="g g6">')
for i, (t, d) in enumerate(bad):
    A(tip(e(t), d, "chipb NO", right=i >= 3))
A('</div></div>')

# (b) module drawings
def box(x, y, w, h, fill, label, sub=None, stroke="none", tc="#fff"):
    s = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="7" fill="{fill}" stroke="{stroke}" stroke-width="2"/>'
    s += f'<text x="{x + w / 2}" y="{y + (h / 2 if not sub else h / 2 - 5)}" fill="{tc}" font-size="13" font-weight="700" text-anchor="middle" dominant-baseline="middle">{e(label)}</text>'
    if sub: s += f'<text x="{x + w / 2}" y="{y + h / 2 + 11}" fill="{tc}" font-size="10" text-anchor="middle" dominant-baseline="middle" opacity="0.9">{e(sub)}</text>'
    return s
def arrow(x1, y1, x2, y2, col, dash=False, mid=None):
    d = f'M{x1} {y1} L{x2} {y2}' if mid is None else f'M{x1} {y1} Q{mid[0]} {mid[1]} {x2} {y2}'
    red = col == "#ff6b5e"
    dashed = 'stroke-dasharray="6 4"' if dash else ''
    return '<path d="%s" fill="none" stroke="%s" stroke-width="%d" %s marker-end="url(#%s)"/>' % (d, col, 3 if red else 2, dashed, "ar" if red else "ag")
defs = '<defs><marker id="ag" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto"><path d="M0 0L10 5L0 10z" fill="#9aa3ad"/></marker><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto"><path d="M0 0L10 5L0 10z" fill="#ff6b5e"/></marker></defs>'
G = "#9aa3ad"; RR = "#ff6b5e"
today = f'<svg class="dr" viewBox="0 0 360 330" role="img" aria-label="Modules today">{defs}<rect width="360" height="330" rx="8" fill="#171b21"/>'
today += box(110, 10, 140, 40, BLUE, "Content rows", "JSON, the source tables", tc="#0d1620")
today += box(110, 84, 140, 44, GREEN, "Rules (sim)", "the only one computing")
today += box(110, 160, 140, 40, GREEN, "Snapshot", "the serving view")
today += box(14, 236, 150, 46, "#2d343d", "Drawing (world)", "34,023 lines", stroke=RR)
today += box(196, 236, 150, 46, "#2d343d", "Screen (ui)", "via the bridge")
today += box(14, 10, 70, 40, "#2d343d", "Python", "checks")
today += arrow(180, 50, 180, 82, G) + arrow(180, 128, 180, 158, G) + arrow(168, 200, 152, 234, G) + arrow(210, 200, 262, 234, G)
today += arrow(250, 30, 300, 234, RR, mid=(330, 110))          # content -> bridge own parse
today += arrow(110, 38, 72, 234, RR, dash=True, mid=(56, 130))   # content -> world own parse
today += arrow(118, 236, 128, 130, RR, mid=(96, 185))            # world -> sim internals
today += arrow(34, 50, 34, 234, RR, dash=True)                  # python reads world C#
today += f'<text x="180" y="308" fill="#ff8a80" font-size="12" text-anchor="middle">red: a reader going around the wall</text><text x="180" y="323" fill="#aab2bc" font-size="11" text-anchor="middle">grey: the intended flow</text></svg>'
target = f'<svg class="dr" viewBox="0 0 360 330" role="img" aria-label="Modules target">{defs}<rect width="360" height="330" rx="8" fill="#171b21"/>'
target += box(110, 10, 140, 40, BLUE, "Content pack", "one folder per thing", tc="#0d1620")
target += box(110, 84, 140, 44, PURPLE, "Engine: one loader", "schema + rules")
target += box(266, 84, 84, 44, BROWN, "Game rules", "plug ins")
target += box(110, 160, 140, 40, PURPLE, "Catalog + snapshot", "the only thing read")
target += box(14, 236, 150, 46, PURPLE, "One presenter", "every drawn thing")
target += box(196, 236, 150, 46, PURPLE, "Screen kit", "cards from the catalog")
target += box(10, 84, 84, 44, "#2d343d", "One check", "same loader")
target += arrow(180, 50, 180, 82, G) + arrow(180, 128, 180, 158, G) + arrow(150, 200, 100, 234, G) + arrow(210, 200, 262, 234, G) + arrow(266, 106, 252, 106, G) + arrow(94, 106, 108, 106, G)
target += f'<text x="180" y="308" fill="#aab2bc" font-size="12" text-anchor="middle">one way in, one way out, no side doors</text></svg>'
A('<h3>The modules: today and target</h3><div class="two">')
A('<div class="panel"><h4>Today</h4>' + today + '<div class="g g2" style="margin-top:8px">'
  + tip("Bridge parses rows itself", "The bridge (the glue between rules and screen) reads about 30 row keys from the JSON on its own, in UiGameBridge.cs lines 2292 to 2463. A second reader of the source table.", "it")
  + tip("Drawing knows names", "67 monster names and 125 building names are typed in the drawing code. Each is a hardcoded filter in a dashboard.", "it", right=True)
  + tip("Drawing sees rules internals", "The drawing module is allowed to reference the rules' core directly. The wall says it should only read the snapshot.", "it")
  + tip("Check reads C# files", "content/audit.py lines 176 to 191 search the C# source for monster names to learn how each one is drawn. Proof that this list belongs in data.", "it", right=True)
  + '</div></div>')
A('<div class="panel"><h4>Target</h4>' + target + '<div class="g g2" style="margin-top:8px">'
  + tip("Engine", "Purple: the parts any strategy or tower defence game needs. Grid, belts, combat, orders, save, replay, the presenter.", "it")
  + tip("Game rules", "Brown: what only this game has. The fire, the hero, the calendar, each monster trick as a plug in.", "it", right=True)
  + tip("Content pack", "Blue: the dataset. Every thing in its own folder, with a schema (the agreed columns) and a validator.", "it")
  + tip("One check", "The check uses the same loader as the game, so it can never say yes when the game says no.", "it", right=True)
  + '</div></div></div>')

# (c)
A('<h3>Add a monster: today</h3>')
A('<div class="nums">'
  + tip('<span><span class="big" style="color:#ff8a80">42</span> <span class="lab">files</span></span>', "Bone clogger, counted from the commits that name it since 17 Nov. Its content row and icon were still not in at audit time, so the real number is higher.")
  + tip('<span><span class="big" style="color:#ff8a80">13</span> <span class="lab">commits</span></span>', "Thirteen separate saves into the project, by different sessions.")
  + tip('<span><span class="big" style="color:#ff8a80">5</span> <span class="lab">sessions</span></span>', "Rules, content, model, drawing, sound. The screen session comes sixth for the icon.")
  + tip('<span><span class="big" style="color:#ff8a80">7</span> <span class="lab">of 13 steps broke today</span></span>', "Red border below. Counted from the leads of today, each checked in the code.")
  + '</div>')
A('<div class="g g7" style="margin-top:8px">')
for i, (name, kind, broke, owner, d) in enumerate(steps):
    cls = {"data": "DATA", "code": "CODE", "run": "RUN", "text": "NA"}[kind]
    A(tip(f'<span>{e(name)}</span><small>{e(owner)}</small>', d, f'step {cls}{" broke" if broke else ""}', right=(i % 7) >= 4))
A('</div>')
A('<h3>Add a monster: after</h3>')
folder = f'<svg class="dr" viewBox="0 0 360 150" role="img" aria-label="One folder">{defs}<rect width="360" height="150" rx="8" fill="#171b21"/>'
folder += f'<path d="M14 30 h60 l10 12 h130 v96 h-200 z" fill="{BLUE}"/><text x="24" y="62" fill="#0d1620" font-size="13" font-weight="700">bone_clogger/</text>'
for j, f in enumerate(["thing.json  (numbers, look, words)", "model.glb", "poses.json", "icon.png", "sounds/"]):
    folder += f'<text x="34" y="{80 + j * 13}" fill="#0d1620" font-size="11">{e(f)}</text>'
folder += arrow(218, 86, 262, 86, G) + box(264, 62, 86, 48, GREEN, "1 check", "pass or list") + '</svg>'
A('<div class="two"><div class="panel">' + folder + '</div><div class="panel"><div class="g" style="gap:6px">'
  + tip('<span style="color:#8cc4ff">Drop one folder</span>', "Everything about the monster in one place, joined by one id, the folder name. Like a primary key every other table joins on.", "it")
  + tip('<span style="color:#5fd08a">Run one check</span>', "It says pass, or lists what is missing: no icon, pose file names a part the model lacks, no night uses it.", "it")
  + tip('<span style="color:#e0b84b">Honest limit: a new trick still needs code</span>', "A monster with a brand new trick still needs rules code once. A monster that reuses existing tricks would need none.", "it")
  + '</div></div></div>')

# (d)
A('<h3>Concepts: one truth, one mechanism?</h3>')
A('<table class="mx"><tr><th></th>' + "".join(f'<th class="lv">{tip(e(c), coltips[i], right=i >= 2)}</th>' for i, c in enumerate(cols)) + '</tr>')
cnt = [0, 0, 0, 0]
for gname, items in rows:
    A(f'<tr class="grp"><td colspan="5">{e(gname)}</td></tr>')
    for name, cells in items:
        A(f'<tr><th>{e(name)}</th>' + "".join(f'<td class="c {st}">{tip(f"<span>{word[st]}</span>", d, right=i >= 2)}</td>' for i, (st, d) in enumerate(cells)) + '</tr>')
        for i, (st, _) in enumerate(cells):
            if st == N: cnt[i] += 1
A('<tr class="tot"><th>Red cells</th>' + "".join(f'<td class="count"><b>{c}</b></td>' for c in cnt) + '</tr></table>')

# (e)
A('<h3>What hurts, most costly first</h3><div class="g g2">')
for i, (t, sy, ca, fx, d) in enumerate(probs):
    A(tip(f'<span style="display:block;width:100%"><span class="qn">{i + 1}</span><b class="qt">{e(t)}</b><span class="ql"><b style="color:#ff8a80">Symptom</b>{e(sy)}</span><span class="ql"><b style="color:#e0b84b">Cause</b>{e(ca)}</span><span class="ql"><b style="color:#5fd08a">Fix</b>{e(fx)}</span></span>', d, "q", right=i % 2 == 1))
A('</div>')

# (f)
A('<h3>Target folders</h3>')
A('<div class="key">' + f'<span class="k" style="background:{PURPLE};color:#fff">{tip("Engine", "Reusable in any new game. No word of this game inside.")}</span>'
  + f'<span class="k" style="background:{BROWN};color:#fff">{tip("Glue", "This game only: its own rules and screens, written on top of the engine.")}</span>'
  + f'<span class="k DATA">{tip("Content pack", "The dataset: rows, models, sounds, maps, words. Swap it and you have other content.")}</span></div>')
tree = [
    (0, PURPLE, "engine/", "", "The reusable part."),
    (1, PURPLE, "core/", "grid, paths, fog, ids", "The floor plan and who can walk where."),
    (1, PURPLE, "logistics/", "belts, junctions, recipes", "The factory side. The strongest reusable part today."),
    (1, PURPLE, "combat/", "units, shots, walls, traps", "Who hits whom and for how much."),
    (1, PURPLE, "runtime/", "orders, save, replay, loader", "One loader reads the pack. Orders in, events out, a log that replays."),
    (1, PURPLE, "present/", "the one presenter", "Every drawn thing passes through here: place, height, fog, click box, life bar, body."),
    (1, PURPLE, "tools/", "headless runs, pack check", "Runs with no screen, for tests and checks."),
    (0, BROWN, "game/", "", "This game only."),
    (1, BROWN, "rules/", "fire, hero, calendar, tricks", "Each monster trick (dome, charge, skull junk) as a small plug in."),
    (1, BROWN, "ui/", "this game's panels", "Built from the screen kit."),
    (0, BLUE, "packs/hollowtide/", "", "The dataset."),
    (1, BLUE, "things/enemies/bone_clogger/", "one folder", "thing.json, model, poses, icon, sounds. Copy the folder to export it."),
    (1, BLUE, "things/buildings/arrow_tower/", "one folder", "Its tiers list holds the price, the boost and the model of each step."),
    (1, BLUE, "maps/abbey/", "design, map, waves, decor", "The design is the source, the map file is generated from it, never edited by hand."),
    (1, BLUE, "tables/", "limits, seasons, words", "Shared settings."),
]
A('<div class="tree">')
for ind, col, name, note, d in tree:
    A(tip(f'<span style="width:{ind * 18}px;flex:none"></span><span class="sq" style="background:{col}"></span><span>{e(name)}</span><i>{e(note)}</i>', d, "tr"))
A('</div>')

# (g)
A('<h3>What to do, in order</h3><div class="g g3">')
for ci, (title, col, tc, items) in enumerate([("Now", GREEN, "#fff", now), ("After the jam", AMBER, "#14171c", after), ("Do not touch before 1 Dec", DARK, "#aab2bc", never)]):
    A(f'<div><div class="colh" style="background:{col};color:{tc}">{e(title)}</div><div class="colb">')
    for j, (t, d) in enumerate(items):
        A(tip(f'<span>{(str(j + 1) + ". ") if ci == 0 else ""}{e(t)}</span>', d, "it", right=ci == 2))
    A('</div></div>')
A('</div>')

# (h)
A('<details><summary>Counts and sources</summary><ul>'
  '<li>Code size in lines of C#: rules 33,160, rules tests 28,454, headless tools 3,916, bridge 7,511, drawing 34,023, screen 36,346.</li>'
  '<li>Commits since 17 Nov: 995. Bat rework 74 files in 40 commits. Shield giant 83 files in 43. Arrow tower plank tier 78 files in 21.</li>'
  '<li>Monster names typed in code, proof scenes left out: rules core 0, rules game 2, drawing 67 plus 59 in motion, screen 4.</li>'
  '<li>Checked a second time in the code by the shift-audit session: the name switch with its silent default, the hand written cleanup list, the three ladders in the building rows, the check that reads C#, the tests on the live folder, zero monster names in the rules core. All hold. The exact name counts were not recounted.</li>'
  '<li>Not verified: why kind numbers differ between maps, whether the frozen start frame is gone, whether a build still bakes an old map, which list was changed under the bridge. No test, build or game was run.</li>'
  f'<li>Long version for the worker sessions: {R}docs/code-audit.md</li>'
  '<li>Counts come from small read only scripts over the C# files and from the commit list, matched by the thing named in the commit title.</li>'
  '</ul></details>')
A('</main></body></html>')
out = "\n".join(p)
for bad_ch in ("—", "–", " -- ", "--"):
    assert bad_ch not in out, repr(bad_ch)
open(OUT, "w").write(out)
print("written", len(out), "bytes,", out.count('class="pop"'), "tooltips")
