#!/usr/bin/env python3
"""Writes the itch page preview, docs/itch-page.html, from the text in docs/itch-page.md (kept in sync by hand here).

One static dark file for review: the title block as itch shows it, the three shifts as bands, controls as chips, credits,
the three screenshots as sketch cards, the 60 second GIF as a timeline, the open points as cards. Every long word is in a
tooltip. Icons are the game's own UI icons, shrunk and embedded, so the file opens from disk.

Usage: python3 itch_page.py <repo root>
"""
import base64
import html
import os
import subprocess
import sys
import tempfile

ROOT = os.path.abspath(sys.argv[1])
ICONS = os.path.join(ROOT, "unity/Assets/Hollowtide/UI/Resources/Icons")
OUT = os.path.join(ROOT, "docs/itch-page.html")


def icon(path):
    """Shrink a 128 px icon to 48 px and return it as a data address."""
    src = os.path.join(ICONS, path + ".png")
    with tempfile.TemporaryDirectory() as tmp:
        small = os.path.join(tmp, "i.png")
        subprocess.run(["sips", "-Z", "48", src, "--out", small], capture_output=True, check=True)
        data = base64.b64encode(open(small, "rb").read()).decode()
    return "data:image/png;base64," + data


def tip(show, long, cls=""):
    return f'<span class="tip {cls}" tabindex="0">{show}<span class="pop">{html.escape(long)}</span></span>'


def chip(word, long, cls=""):
    return tip(f'<b class="chip">{html.escape(word)}</b>', long, cls)


def ico(path, name, long):
    return tip(f'<img src="{icon(path)}" alt="{html.escape(name)}">', f"{name}. {long}", "ico")


parts = []
add = parts.append

add("""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Hollowtide itch page, draft</title>
<style>
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }
main { max-width:1180px; margin:0 auto; padding:20px 16px 80px; }
h1 { font-size:28px; margin:0 0 2px; } h3 { font-size:20px; margin:30px 0 10px; } .sub { color:#aab2bc; margin:0 0 14px; }
.tip { position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }
.pop { display:none; position:absolute; z-index:20; left:0; top:calc(100% + 6px); width:280px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; }
.tip:hover > .pop, .tip:focus > .pop { display:block; }
.right > .pop { left:auto; right:0; }
.itch { display:grid; grid-template-columns:1fr 300px; gap:16px; background:#1c2128; border:1px solid #39414c; border-radius:12px; padding:16px; }
.itch h2 { margin:0; font-size:30px; } .itch .short { color:#ffd27a; font-size:18px; margin:4px 0 10px; }
.para { font-size:15px; color:#cfd3d8; line-height:1.5; margin:0 0 10px; }
.para .tip { border-bottom:1px dotted #8cc4ff; color:#e6e8eb; }
.side { display:flex; flex-direction:column; gap:8px; } .side .tip { display:flex; width:100%; }
.shot { background:#0b0d11; border-radius:8px; width:100%; box-sizing:border-box; aspect-ratio:16 / 9; overflow:hidden; display:flex; align-items:center; justify-content:center; color:#6b7480; font-size:13px; text-align:center; padding:6px; }
.shot svg { width:100%; height:100%; display:block; }
.band { display:grid; grid-template-columns:104px 1fr 300px; border:2px solid; border-radius:12px; margin:14px 0; background:#1c2128; }
.head { padding:12px; border-radius:9px 0 0 9px; display:flex; flex-direction:column; gap:4px; } .big { font-size:40px; font-weight:800; line-height:1; } .nm { font-weight:700; font-size:14px; }
.mid { padding:9px 12px; min-width:0; } .mid h2 { margin:0 0 4px; font-size:19px; }
.line { display:flex; align-items:center; gap:8px; margin:6px 0; flex-wrap:wrap; } .lab { color:#aab2bc; font-size:13px; } .icons { display:flex; flex-wrap:wrap; gap:4px; }
.ico img { width:32px; height:32px; display:block; border-radius:6px; background:#2d343d; }
.chips { display:flex; gap:6px; flex-wrap:wrap; margin-top:8px; } .chip { background:#2d343d; border-radius:12px; padding:3px 10px; font-size:13px; font-weight:600; }
.chip.key { background:#3b4a63; color:#dbe7ff; } .chip.touch { background:#4a3b63; color:#ead9ff; } .chip.warn { background:#8a5a2b; color:#fff; }
.sk { padding:10px 12px; } svg.map { width:100%; display:block; }
.two { display:grid; grid-template-columns:1fr 1fr; gap:12px; }
.box { background:#1c2128; border:1px solid #39414c; border-radius:10px; padding:11px 13px; } .box h4 { margin:0 0 6px; font-size:16px; }
.cards { display:grid; grid-template-columns:repeat(3,1fr); gap:12px; }
.q { display:block; background:#1c2128; border:1px solid #39414c; border-radius:10px; padding:11px 13px; }
.qn { display:inline-block; background:#d9a441; color:#14171c; font-weight:800; width:24px; height:24px; line-height:24px; text-align:center; border-radius:50%; margin-right:7px; }
.qt { font-size:17px; } .ql { display:block; font-size:14px; color:#cfd3d8; margin-top:6px; }
.q .shot { margin-top:8px; }
.tl { display:flex; gap:2px; height:54px; margin:8px 0 4px; } .tl .tip { height:100%; } .seg { display:block; height:100%; width:100%; border-radius:4px; }
.tl .pop { top:calc(100% + 6px); } .tlk { display:flex; justify-content:space-between; color:#aab2bc; font-size:12px; }
details { background:#1c2128; border-radius:10px; padding:10px 14px; margin:12px 0; } summary { cursor:pointer; font-weight:700; } a { color:#8cc4ff; } details li { font-size:14px; margin:4px 0; }
@media (max-width:1000px) {
  .itch { grid-template-columns:1fr; } .band { grid-template-columns:96px 1fr; } .sk { grid-column:1 / 3; } .two { grid-template-columns:1fr; } .cards { grid-template-columns:1fr; }
  .pop, .right > .pop, .tl .pop { position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }
}
</style></head><body><main>
<h1>Itch page, draft</h1>
<p class="sub">How the Game Off 2026 page would read. Hover or tap anything for the detail. Nothing is published; the name is a placeholder. Text in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/itch-page.md</p>
""")

# The page as itch lays it out: text left, cover and screenshots right.
shot1 = """<svg viewBox="0 0 320 180" role="img" aria-label="Day shot sketch"><rect width="320" height="180" fill="#2b4a2a"/>
<circle cx="40" cy="40" r="14" fill="#3f7a3a"/><circle cx="62" cy="52" r="12" fill="#3f7a3a"/><circle cx="34" cy="66" r="12" fill="#3f7a3a"/><rect x="46" y="54" width="16" height="16" fill="#8a6a3a"/>
<rect x="62" y="60" width="150" height="8" fill="#555c66"/><rect x="80" y="58" width="6" height="12" fill="#b8792f"/><rect x="120" y="58" width="6" height="12" fill="#b8792f"/><rect x="160" y="58" width="6" height="12" fill="#b8792f"/>
<rect x="212" y="40" width="14" height="48" fill="#6b7480"/><rect x="230" y="36" width="18" height="18" fill="#9aa3ad"/><rect x="230" y="56" width="18" height="18" fill="#9aa3ad"/><rect x="230" y="76" width="18" height="18" fill="#9aa3ad"/>
<rect x="140" y="130" width="40" height="18" fill="#3a3f4a"/><polygon points="160,104 168,124 152,124" fill="#7fe3ff"/>
<circle cx="110" cy="112" r="6" fill="#d9a441"/><rect x="108" y="98" width="5" height="10" fill="#b8792f"/><rect x="113" y="100" width="5" height="8" fill="#b8792f"/>
<rect x="0" y="0" width="320" height="14" fill="#14171c" opacity="0.8"/><text x="8" y="11" fill="#ffd27a" font-size="9" font-family="Helvetica,Arial">wood 37  level 1  day 1</text></svg>"""
shot2 = """<svg viewBox="0 0 320 180" role="img" aria-label="Night shot sketch"><rect width="320" height="180" fill="#141a2e"/>
<rect x="60" y="40" width="18" height="18" fill="#9aa3ad"/><rect x="60" y="62" width="18" height="18" fill="#9aa3ad"/><rect x="60" y="84" width="18" height="18" fill="#9aa3ad"/>
<rect x="110" y="36" width="6" height="70" fill="#8a6a3a"/>
<g fill="#d04a3a"><circle cx="140" cy="50" r="5"/><circle cx="152" cy="62" r="5"/><circle cx="138" cy="74" r="5"/><circle cx="156" cy="84" r="5"/><circle cx="144" cy="96" r="5"/><circle cx="170" cy="56" r="5"/><circle cx="176" cy="72" r="5"/><circle cx="168" cy="90" r="5"/><circle cx="190" cy="66" r="5"/><circle cx="188" cy="82" r="5"/></g>
<line x1="78" y1="49" x2="136" y2="52" stroke="#ffd27a" stroke-width="1.5"/><line x1="78" y1="71" x2="150" y2="64" stroke="#ffd27a" stroke-width="1.5"/><line x1="78" y1="93" x2="142" y2="94" stroke="#ffd27a" stroke-width="1.5"/>
<rect x="20" y="130" width="30" height="14" fill="#3a3f4a"/><polygon points="35,110 41,126 29,126" fill="#7fe3ff"/><circle cx="35" cy="124" r="20" fill="#7fe3ff" opacity="0.15"/></svg>"""
shot3 = """<svg viewBox="0 0 320 180" role="img" aria-label="Winter or phone sketch"><rect width="160" height="180" fill="#dfe8f0"/><ellipse cx="80" cy="90" rx="60" ry="34" fill="#b9dcf2"/>
<g fill="#d04a3a"><circle cx="70" cy="80" r="4"/><circle cx="88" cy="92" r="4"/><circle cx="60" cy="100" r="4"/></g><rect x="20" y="140" width="14" height="14" fill="#d04a3a"/><rect x="40" y="140" width="14" height="14" fill="#4b8fc9"/>
<rect x="160" width="160" height="180" fill="#0b0d11"/><rect x="176" y="30" width="128" height="120" rx="10" fill="#2b4a2a"/><circle cx="250" cy="100" r="8" fill="#ffd27a" opacity="0.6"/><circle cx="250" cy="66" r="22" fill="#1b2a1e" stroke="#ffd27a" stroke-width="2"/><rect x="236" y="63" width="28" height="6" fill="#555c66"/>
<text x="80" y="170" text-anchor="middle" fill="#14171c" font-size="11" font-family="Helvetica,Arial">winter</text><text x="240" y="170" text-anchor="middle" fill="#cfd3d8" font-size="11" font-family="Helvetica,Arial">or the phone</text></svg>"""
cover = """<svg viewBox="0 0 320 180" role="img" aria-label="Cover sketch"><rect width="320" height="180" fill="#1a1530"/><rect y="120" width="320" height="60" fill="#0f0d1c"/>
<rect x="135" y="104" width="50" height="22" fill="#3a3f4a"/><rect x="152" y="70" width="16" height="36" fill="#555c66"/><polygon points="160,52 170,74 150,74" fill="#7fe3ff"/><circle cx="160" cy="70" r="22" fill="#7fe3ff" opacity="0.18"/>
<rect x="30" y="92" width="16" height="30" fill="#0a0912"/><rect x="60" y="88" width="16" height="34" fill="#0a0912"/><rect x="250" y="90" width="16" height="32" fill="#0a0912"/><rect x="280" y="94" width="16" height="28" fill="#0a0912"/>
<text x="160" y="160" text-anchor="middle" fill="#ffd27a" font-size="22" font-weight="700" font-family="Helvetica,Arial">HOLLOWTIDE</text></svg>"""
add(f"""<section class="itch">
<div>
<h2>Hollowtide <span style="font-size:14px;color:#aab2bc;font-weight:400">placeholder name</span></h2>
<p class="short">By day you build a factory. By night it has to keep you alive.</p>
<p class="para">Hollowtide is a small factory and tower defense game made in one month for Game Off 2026. By day you cut wood, dig stone and lay {tip("belts", "A belt is a moving strip that carries items. Here one wood rolls down the belt into a tower and becomes 10 arrows.")} that carry everything to your towers. At dusk a horn sounds. By night the Hollow pour out of a {tip("rift", "The hole the monsters come from, at the far end of the valley. Every night a wave walks out of it toward your camp.")} and run for the {tip("core", "The crystal at the heart of your camp. It is what you lose if they reach it, and the thing you level up. Called Hearthfire in the code for now.")}. Your towers have no crew: they shoot whatever the belt brings them. A small hero chops by hand before the factory exists, carries a stack of wood to a tower that ran dry, and shoots with you. Deliver to the core and {tip("level it up", "Each level costs a bill paid from your pile, level 2 is 30 wood. A level sees further, opens one more resource (stone at level 2) and the buildings that use it.")}: each level sees further, opens a new resource and new buildings. Survive the nights, and after three the season turns.</p>
<p class="para"><b>Start with First Night</b>: a five minute walk through the first belt, the first tower and the first wall. Then Play opens the full run.</p>
<div class="chips">{chip("Tower Defense", "An itch tag. Judges and visitors find the game by tags; these are my pick, to confirm.")}{chip("Automation", "Itch tag for belt and factory games.")}{chip("Strategy", "Itch tag.")}{chip("Low-poly", "Itch tag for the KayKit look, chunky and few polygons.")}{chip("HTML5", "Plays in the browser, the web build.")}{chip("macOS", "The Mac app download.")}</div>
</div>
<div class="side">
{tip('<div class="shot">' + cover + '</div>', "The cover, 630 by 500 on itch: the core crystal at dusk, the tower line in silhouette, the title over it, no interface. A sketch, not a shot.")}
{tip('<div class="shot">' + shot1 + '</div>', "Screenshot 1, day: the belt, the fork row, three towers, the hero carrying. A sketch; the cards below say the shot.")}
{tip('<div class="shot">' + shot2 + '</div>', "Screenshot 2, night: ten runners hit the wall at once, arrows fly, the core glows. A sketch.")}
{tip('<div class="shot">' + shot3 + '</div>', "Screenshot 3, the shift: winter on the ice, or the phone with the zoom window. A sketch.")}
</div>
</section>
""")

# Three shifts as bands with a small drawing each.
day_night = """<svg viewBox="0 0 300 120" class="map" role="img" aria-label="Day to night"><rect width="150" height="120" fill="#2b4a2a" rx="6"/><rect x="150" width="150" height="120" fill="#141a2e" rx="6"/>
<circle cx="30" cy="24" r="10" fill="#ffd27a"/><circle cx="270" cy="24" r="8" fill="#cfd3d8"/>
<rect x="20" y="70" width="90" height="8" fill="#8a6a3a"/><rect x="110" y="56" width="18" height="22" fill="#9aa3ad"/>
<rect x="170" y="56" width="18" height="22" fill="#9aa3ad"/><line x1="188" y1="62" x2="230" y2="66" stroke="#ffd27a" stroke-width="2"/>
<circle cx="236" cy="70" r="5" fill="#d04a3a"/><circle cx="252" cy="78" r="5" fill="#d04a3a"/><circle cx="262" cy="64" r="5" fill="#d04a3a"/>
<text x="75" y="108" text-anchor="middle" fill="#cfd3d8" font-size="12" font-family="Helvetica,Arial">build</text><text x="225" y="108" text-anchor="middle" fill="#cfd3d8" font-size="12" font-family="Helvetica,Arial">hold</text></svg>"""
ammo = """<svg viewBox="0 0 300 120" class="map" role="img" aria-label="What the belt carries"><rect width="300" height="120" fill="#1b2a1e" rx="6"/>
<rect x="20" y="30" width="150" height="10" fill="#555c66"/><rect x="40" y="27" width="10" height="16" fill="#b8792f"/><rect x="80" y="27" width="10" height="16" fill="#b8792f"/><rect x="120" y="27" width="10" height="16" fill="#b8792f"/>
<rect x="170" y="20" width="26" height="30" fill="#9aa3ad"/><text x="230" y="40" fill="#cfd3d8" font-size="12" font-family="Helvetica,Arial">4 hits</text>
<rect x="20" y="80" width="150" height="10" fill="#555c66"/><rect x="40" y="77" width="10" height="16" fill="#7c838c"/><rect x="80" y="77" width="10" height="16" fill="#7c838c"/><rect x="120" y="77" width="10" height="16" fill="#7c838c"/>
<rect x="170" y="70" width="26" height="30" fill="#9aa3ad"/><text x="230" y="90" fill="#7fe3ff" font-size="12" font-weight="700" font-family="Helvetica,Arial">1 hit</text></svg>"""
winter = """<svg viewBox="0 0 300 120" class="map" role="img" aria-label="Summer to winter"><rect width="150" height="120" fill="#2b4a2a" rx="6"/><rect x="150" width="150" height="120" fill="#dfe8f0" rx="6"/>
<ellipse cx="75" cy="60" rx="40" ry="22" fill="#2f6fb5"/><ellipse cx="225" cy="60" rx="40" ry="22" fill="#b9dcf2"/>
<rect x="30" y="84" width="60" height="6" fill="#8a6a3a"/><rect x="180" y="84" width="60" height="6" fill="#8a6a3a"/>
<circle cx="225" cy="52" r="4" fill="#d04a3a"/><circle cx="238" cy="60" r="4" fill="#d04a3a"/><circle cx="212" cy="62" r="4" fill="#d04a3a"/>
<text x="75" y="110" text-anchor="middle" fill="#cfd3d8" font-size="12" font-family="Helvetica,Arial">they walk round</text><text x="225" y="110" text-anchor="middle" fill="#14171c" font-size="12" font-family="Helvetica,Arial">they walk over</text></svg>"""

bands = [
    ("#d9a441", "1", "Day to night", "By day a factory game. By night a tower defense.",
     "By day you build and the belts run. By night the Hollow come and what you built must hold. At dawn anything of theirs still standing burns away.",
     [("Buildings/lumber_camp", "Lumber camp", "Built on trees, makes one wood every 2 seconds onto a belt."), ("Buildings/belt", "Belt", "Half a wood per tile, carries items from a giver to a taker."), ("Buildings/arrow_tower", "Arrow tower", "10 wood. Eats wood, 1 wood is 10 arrows."), ("Enemies/runner", "Runner", "The first enemy, fast and weak, comes in batches of ten.")],
     day_night,
     [("Dawn burns them", "Anything of theirs still alive at dawn burns away in 5 seconds. A night can be survived by holding, not only by killing.")]),
    ("#2fa35a", "2", "What the belt carries", "A tower shoots what it is fed.",
     "Wood is plain arrows. Stone arrows from the combiner hit three times harder and kill a runner in one shot. Change what rolls down the belt and you change the fight.",
     [("Items/wood", "Wood", "1 wood is 10 plain arrows. A runner has 16 health, a plain arrow does 4, so 4 hits."), ("Items/stone", "Stone", "From the mine, level 2. Alone it does nothing at a tower."), ("Buildings/combiner", "Combiner", "Level 2. Takes 3 wood and 1 stone, gives one stone arrow item worth 30 shots."), ("Items/stone_arrow", "Stone arrow", "16 damage, one shot kills a runner. A tower always shoots its best ammo first.")],
     ammo,
     [("Best ammo first", "A tower holds 100 shots of each ammo and fires the best one it has. The bar over it shows two layers, the good one on top.")]),
    ("#4b8fc9", "3", "Summer to winter", "After three nights the season turns.",
     "Shorter days, longer nights, slower belts, and the lake freezes so the Hollow walk straight over it. The wall you built on the shore is suddenly beside the road.",
     [("Buildings/flame_tower", "Flame tower", "Level 3. Burns ghosts and ice elementals."), ("Buildings/frost_tower", "Frost tower", "Level 4. Slows and freezes."), ("Enemies/ghost", "Ghost", "Winter enemy, walks through walls, only fire and light hurt it."), ("Enemies/husk", "Armoured husk", "Plain arrows bounce off its plate.")],
     winter,
     [("Full game only", "Winter, the frozen lake and these towers exist in the full run (ring 1 and up). Ring 0 today is summer only with one rift. If ring 0 ships alone, this line and screenshot 3 change.", "warn")]),
]
for colour, n, name, goal, text, icons, svg, chips in bands:
    add(f'<section class="band" style="border-color:{colour}"><div class="head" style="background:{colour};color:#fff"><div class="big">{n}</div><div class="nm">{html.escape(name)}</div></div>')
    add(f'<div class="mid"><h2>{html.escape(goal)}</h2><p class="para">{html.escape(text)}</p><div class="line"><span class="icons">')
    for path, nm, long in icons:
        add(ico(path, nm, long))
    add('</span></div><div class="chips">')
    for c in chips:
        add(chip(c[0], c[1], c[2] if len(c) > 2 else ""))
    add(f'</div></div><div class="sk">{svg}</div></section>')

# Controls as chips, two boxes.
add('<h3>Controls</h3><div class="two"><div class="box"><h4>Mouse and keyboard</h4><div class="chips">')
mouse = [
    ("Left click: place", "Click a thing on the bar, then click the ground. A green ghost means yes, a red one says why not."),
    ("Drag: belt, wall, row", "Press and drag to lay a belt or a wall. With a tower or fork picked, a drag lays a row, refused spots skipped."),
    ("Right click: the hero", "Walk there, chop a tree, dig a rock, load at the core or a storehouse, hand over into a tower or the core, mend a wall."),
    ("R turn", "Turns the ghost a quarter. Buildings take on some sides and give on others, red arrows in, blue arrows out."),
    ("Escape cancel", "Drops the tool and goes back to the hero."),
    ("E edit", "With a building selected and no tool in hand, picks it up to move it, for free."),
    ("Backspace take down", "Removes a building and refunds its full cost to the pile."),
    ("Tab bow or sword", "The bow shoots the nearest enemy on its own while you walk. The sword needs him next to the target."),
    ("W A S D slide", "Moves the camera. Q and E turn it, the wheel zooms."),
    ("H hero, Home core", "Jump the camera to the hero or to the core."),
    ("Space, 1 2 3", "Pause, and three speeds."),
    ("Cmd Z undo", "Undoes the last placement. Ctrl Z on Windows."),
    ("Cmd C stamp", "Copies a box of buildings as a stamp you can place again, Ctrl C on Windows. In progress by shift-ui."),
    ("Keys on the bar", "Every bar button shows its letter: Belt B, Fork F, Merge M, Lumber camp L, Mine I, Arrow tower 1, Wooden wall V, Gate G, Storehouse T."),
]
for w, l in mouse:
    add(chip(w, l, "key"))
add('</div></div><div class="box"><h4>Touch, landscape</h4><div class="chips">')
touch = [
    ("Stick: walk", "Bottom left. Push to walk the hero; let go to stop."),
    ("Act button", "Bottom right. Does what right click does on whatever he is near: chop, dig, load, hand over, mend."),
    ("Bow or sword button", "The other round button bottom right."),
    ("Build drawer", "One button opens the bar as a drawer. Tap a thing, tap the ground, then Place."),
    ("Under the finger", "The spot is always exactly under your finger. A round zoom window above it shows the tiles the finger hides."),
    ("Press, slide, lift, Place", "A belt or a wall: press at the start, slide to the end, lift, then tap Place. Slide back to shorten."),
    ("One finger slides the map", "On empty ground. It never walks the hero."),
    ("Pinch zoom", "Two fingers."),
    ("Long press: panel", "On a building, opens its panel."),
    ("iPhone: home screen", "Safari cannot go full screen from a page. Add the page to the home screen and open it from there.", "warn"),
]
for t in touch:
    add(chip(t[0], t[1], (t[2] if len(t) > 2 else "touch") + " right"))
add('</div></div></div>')

# Credits.
add('<h3>Credits</h3><div class="two"><div class="box"><h4>Models, all CC0</h4><div class="chips">')
add(chip("CC0", "Free to use for anything, no credit required. We credit anyway."))
for w, l in [
    ("KayKit, Kay Lousberg", "Medieval Hexagon Pack (towers, buildings, trees, rocks, walls), Halloween Bits (winter trees, ruins, the rift), Dungeon Remastered (rubble, chest), Character Pack Adventurers (hero, knight, archer), Character Pack Skeletons (the Hollow). https://kaylousberg.itch.io"),
    ("Quaternius", "Ultimate Monsters, the two bats, fetched one by one from Poly Pizza. https://poly.pizza/u/Quaternius"),
    ("Made with Unity 6", "The engine. The simulation is our own C# with no engine inside it."),
]:
    add(chip(w, l))
add('</div></div><div class="box"><h4>Sound, all CC0 from OpenGameArt</h4><div class="chips">')
for w, l, *_ in [
    ("Kenney", "RPG Audio (chop, step, unload, swish, thuds), Interface Sounds (clicks, ticks, the empty alarm, the frost crack, the chime), 63 Digital sound effects (the zap), 85 Short music jingles (dawn, won, lost, level up)."),
    ("RandomMind", "Medieval: The Old Tower Inn, the 50 second day music loop."),
    ("Wolfgang_", "Crickets Ambient Noise, the night bed."),
    ("Sketchman3", "wind whoosh loop, the winter wind."),
    ("AntumDeluge", "Fire Crackling."),
    ("StumpyStrust", "Their Coming, the dusk horn."),
    ("rubberduck", "80 CC0 creature SFX and 80 CC0 creature SFX 2: deaths, the flame breath, the roar, the howl."),
    ("artisticdude", "Swishes Sound Pack: the arrow leaving the bow, the frost whoosh."),
    ("congusbongus", "Bones rattle, a runner falling apart."),
    ("OpenGameArt nodes", "Electric Buzz (node 108273, the belt hum), Electric zap set (node 150369, the tesla idle, big deaths, the catapult hit), Ghost (the ghost fading)."),
    ("Footsteps: to confirm", "Yassine has not picked a footstep set yet (docs/sound/CREDITS.md). If the grass set is picked, add: Footsteps on different surfaces by congusbongus, made from footstep-grass.wav by swuing, CC-BY 3.0, https://creativecommons.org/licenses/by/3.0/ since that set requires credit. The other four candidates are CC0.", "warn"),
]:
    add(chip(w, l, ("warn" if w.startswith("Footsteps") else "") + " right"))
add('</div></div></div>')

# Screenshots as cards with sketches.
add('<h3>The three screenshots</h3><div class="cards">')
for n, title, line, long, svg in [
    ("1", "Day, the factory", "Core, camp, belt, fork row, three towers, the hero carrying.",
     "Mac app at 1920 by 1080, admin panel closed, no cursor, F12 saves to ~/Desktop/hollowtide-shots/. The core plinth with its crystal lower middle, a lumber camp in a grove, one belt running wood to a fork row that feeds three arrow towers, items visible on the belt, the hero walking to a tower with a column of wood on his back, the pile counter on the top strip. Says: you build a factory.", shot1),
    ("2", "Night, the fight", "Ten runners hit the wall at once, arrows in flight, the core glows behind.",
     "The same tower line from a little closer. A batch of ten runners against the wooden wall, arrows flying, one runner falling apart, the core glowing in the dark. No dusk banner, no admin rows. Says: it keeps you alive.", shot2),
    ("3", "The shift", "Winter on the ice, or the phone with the zoom window.",
     "Best: winter, the frozen lake, the Hollow walking over the ice toward a flame and a frost tower (needs ring 1 and the winter build, not playable today). Fallback: the phone build in landscape held in a hand, the zoom window open above the finger while a belt is drawn. Says: it plays on a phone too. To confirm with Yassine when the build exists.", shot3),
]:
    add(f'<span class="tip q" tabindex="0"><span class="qn">{n}</span><b class="qt">{html.escape(title)}</b><span class="ql">{html.escape(line)}</span><span class="shot">{svg}</span><span class="pop">{html.escape(long)}</span></span>')
add('</div><p class="sub" style="margin-top:8px">Itch shows them small in a column: one subject in the middle, nothing that matters in the corners. A fourth picture is the cover, 630 by 500, no interface.</p>')

# The GIF as a timeline.
add('<h3>The 60 second GIF</h3><p class="sub">One moment per block, hover for what is on screen. Recorded from the Mac app on a replayed seed so every take is the same.</p><div class="tl">')
gif = [
    (0, 4, "#1a1530", "Black, then the core crystal lights up in an empty clearing, the hero beside it. The hook: one crystal, one hero, nothing else."),
    (4, 9, "#8a5a2b", "The hero chops a tree, wood hops onto his back, he hands it to the core, the pile count rises. The first thing the player does."),
    (9, 15, "#d9a441", "A lumber camp placed on the grove, a belt laid in one drag, wood starts rolling. The factory starts."),
    (15, 21, "#d9a441", "A fork row dragged along a line of three arrow towers, every tower fills from the row. The one gesture that feeds a whole wall."),
    (21, 25, "#8a6a3a", "A wooden wall dragged across the road in one gesture, the gate dropped in it. Shaping the lane."),
    (25, 29, "#7c4a8a", "Dusk. The light turns cold, the horn, the wave preview icons appear over the rift. They come."),
    (29, 37, "#d04a3a", "Night. A batch of ten runners pours out together, hits the wall, arrows fly, runners fall. The fight, long enough to read."),
    (37, 42, "#2fa35a", "A runner takes four wood arrows; cut to a stone arrow dropping one in a single hit, the combiner making them in between. The ammo shift in two beats."),
    (42, 47, "#7fe3ff", "The core panel, Level up pressed, the sight ring grows, the Mine appears on the bar. Levels, the reward for delivering."),
    (47, 53, "#4b8fc9", "Winter: snow, the lake freezes, the Hollow walk straight over it. If winter is not built, the phone build with the zoom window while drawing a belt."),
    (53, 58, "#ffd27a", "Dawn: the last Hollow burn away in the sun, the core still glowing. You held."),
    (58, 60, "#e6e8eb", "Title card, Game Off 2026, Start with First Night. The ask."),
]
for a, b, colour, long in gif:
    cls = "right" if a >= 42 else ""
    add(f'<span class="tip {cls}" tabindex="0" style="flex:{b - a}"><i class="seg" style="background:{colour}"></i><span class="pop">{a} to {b} s. {html.escape(long)}</span></span>')
add('</div><div class="tlk"><span>0 s</span><span>build</span><span>dusk</span><span>fight</span><span>shift</span><span>60 s</span></div>')
add('<div class="chips" style="margin-top:10px">' + chip("Silent", "A GIF has no sound. The same cut with the day music and the horn goes up as a video if we want sound.") + chip("640 wide, 12 fps", "Itch takes a GIF as a screenshot or the cover, and the cover must stay under about 3 MB (to confirm on the upload form). 60 seconds at 640 wide and 12 frames a second is about that; the alternative is a 10 second GIF cover plus the full 60 seconds as a YouTube video embedded on the page.", "warn") + '</div>')

# Open points.
add('<h3>To confirm before publishing</h3><div class="cards">')
for n, q, line, long in [
    ("1", "The real name?", "shift-content proposes; every Hollowtide is replaced in one pass.", "The title, the short line, the cover and the paragraph all carry the placeholder. Also whether Yassine's name is shown as the author."),
    ("2", "Ring 0 alone or the full run?", "Winter and the frost and flame towers exist only in the full ring.", "If ring 0 ships alone, the third shift line becomes the phone line and screenshot 3 is the phone. If the full run ships, the page stays as drafted."),
    ("3", "Which footsteps?", "One candidate set requires a credit line.", "The grass set by congusbongus is CC-BY 3.0 and must name congusbongus and swuing with the licence link. The other four are CC0 and need nothing."),
    ("4", "GIF or video?", "60 s as a GIF is near itch's size limit.", "A short GIF cover plus a YouTube embed is the safe pair. To confirm the limit on the upload form."),
    ("5", "Compressed web build?", "The web build must be the compressed one at submission.", "CHANGELOG 3 Nov: it is uncompressed so the plain local server works; itch serves compressed files fine. And the repo goes public."),
]:
    add(f'<span class="tip q" tabindex="0"><span class="qn">{n}</span><b class="qt">{html.escape(q)}</b><span class="ql">{html.escape(line)}</span><span class="pop">{html.escape(long)}</span></span>')
add('</div>')

add("""<details><summary>Sources</summary><ul>
<li>/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/itch-page.md is the text this page shows.</li>
<li>/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md decisions log, 5 Nov: core levels, First Night behind a menu, stone arrows from the combiner, one rift on the first map, touch aiming.</li>
<li>/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/CONTRACT.md section 7a: keys and mouse.</li>
<li>/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/ITCH.md and TRAILER.md: the 3 Nov drafts by shift-content, replaced where the design moved.</li>
<li>/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/LICENSES.md, Art/Audio/LICENSES.md, Resources/LICENSES.md and docs/sound/CREDITS.md: the credits.</li>
<li>https://itch.io/jam/game-off-2026 theme SHIFT, deadline 1 December 2026.</li>
</ul></details>
</main></body></html>
""")

page = "".join(parts)
for bad in (chr(8212), chr(8211), "--"):
    if bad in page:
        raise SystemExit(f"forbidden dash in page: {bad!r}")
open(OUT, "w").write(page)
print(OUT, len(page) // 1024, "KB")
