#!/usr/bin/env python3
"""Writes docs/level-design.html: one static file, the game's icons embedded.

Usage: python3 -I -B content/level_page.py [repo folder]
"""
import base64
import html
import json
import os
import subprocess
import sys
import tempfile

REPO = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRATCH = tempfile.mkdtemp()
ICONS = f"{REPO}/unity/Assets/Hollowtide/UI/Resources/Icons"
SMALL = f"{SCRATCH}/icons-small"
os.makedirs(SMALL, exist_ok=True)


# An icon ui has not drawn yet borrows the nearest one, so the page still builds.
STAND_IN = {"Buildings/belt_junction": "Buildings/splitter"}


def icon_uri(path):
    if not os.path.exists(f"{ICONS}/{path}.png") and path in STAND_IN:
        path = STAND_IN[path]
    out = f"{SMALL}/{path.replace('/', '_')}.png"
    if not os.path.exists(out):
        subprocess.run(["sips", "-Z", "64", f"{ICONS}/{path}.png", "--out", out], check=True, capture_output=True)
    return "data:image/png;base64," + base64.b64encode(open(out, "rb").read()).decode()


e = html.escape


def tip(inner, text, cls=""):
    """Hover, or tap on a phone (tabindex gives it focus): the text pops up."""
    return f'<span class="tip {cls}" tabindex="0">{inner}<span class="pop">{e(text)}</span></span>'


def icon(path, name, words):
    return tip(f'<img src="{icon_uri(path)}" alt="{e(name)}">', f"{name}. {words}", "ico")


def drawn(svg, name, words):
    return tip(f'<svg viewBox="0 0 32 32" class="d">{svg}</svg>', f"{name}. {words}", "ico")


SHIELD = '<path d="M16 3 L28 7 V16 C28 23 22 27 16 30 C10 27 4 23 4 16 V7 Z" fill="#9aa3ad" stroke="#fff" stroke-width="2"/>'
TIP = '<path d="M4 28 L20 12" stroke="#d6a76b" stroke-width="4"/><path d="M28 4 L14 10 L22 18 Z" fill="#9aa3ad" stroke="#fff"/>'

MONSTERS = {
    "runner": ("#d7d9dc", "Runner", "Fast and weak. Arrows stop it."),
    "bat": ("#b072d6", "Bat", "Flies over walls and goes for your camps. Arrows stop it."),
    "husk": ("#e0b84b", "Husk", "Armoured, smashes walls. Plain arrows do nothing. Catapult or iron arrows stop it."),
    "ice_elemental": ("#7fd3f0", "Ice elemental", "Freezes towers it walks past. Fire stops it."),
    "fire_elemental": ("#f0743a", "Fire elemental", "Sets wood on fire. Frost stops it best."),
    "golem": ("#a07a58", "Golem", "Huge, breaks a wall in three hits. Catapult and lightning stop it."),
    "ghost": ("#f4f0ff", "Ghost", "Walks through walls. Flame and light stop it."),
    "rift_mother": ("#ff3b6b", "Rift mother", "The boss. Slow, and spawns runners as she walks."),
}

LEVELS = [
    dict(n=1, name="Wood", col="#8a5a2b", ink="#fff", goal="Survive 3 nights with wood arrows.", sight=8, cost=[],
         unlock=[("i", "Items/wood", "Wood", "Your first material. Also your first arrows."),
                 ("i", "Buildings/lumber_camp", "Lumber camp", "Cuts the trees within 3 tiles."),
                 ("i", "Buildings/belt", "Belt", "Carries things from what gives to what takes."),
                 ("i", "Buildings/belt_junction", "Junction", "Belts in on any side, belts out on any side, fair share."),
                 ("i", "Buildings/arrow_tower", "Arrow tower", "1 wood is 10 arrows."),
                 ("i", "Buildings/palisade", "Wooden wall", "Cheap. Monsters break it or walk round."),
                 ("i", "Buildings/gate", "Gate", "Your people pass, monsters do not."),
                 ("i", "Buildings/storehouse", "Storehouse", "What arrives is yours to build with.")],
         nights=[(1, {"runner": 4}), (2, {"runner": 6}), (3, {"runner": 8})],
         teach="Walk, chop, hand wood to a tower, place one tower on the open lane. A camp, a belt and a tower already stand, to watch. Also day and night, and the fog.",
         mix="Nothing yet. This is the base for everything after.",
         win="The open lane is held by a tower you placed and fed by hand, nothing hit the core on night 3, and 30 wood reached the core.",
         why="Safe first: the first day has no monsters. One new thing at a time. Learn by doing."),
    dict(n=2, name="Stone", col="#7c838c", ink="#fff", goal="Dig stone, stop the husk.", sight=10, cost=[("wood", 30)],
         unlock=[("i", "Items/stone", "Stone", "Arrives 3 times slower than wood."),
                 ("i", "Buildings/mine", "Mine", "Digs the rocks within 3 tiles."),
                 ("i", "Buildings/combiner", "Combiner", "Any belts in, any out. What arrives decides what it makes. First recipe: wood and stone."),
                 ("d", TIP, "Stone arrows", "3 wood and 1 stone make 1 stone arrow item: 30 shots, each 4 times a wood arrow."),
                 ("d", SHIELD, "Reinforce", "Pay stone to turn a wooden building to stone. Double health."),
                 ("i", "Buildings/stone", "Stone wall", "Strong. Mend it with stone."),
                 ("i", "Buildings/catapult", "Catapult", "Throws big rocks far. Feed it stone.")],
         nights=[(4, {"runner": 8, "bat": 1}), (5, {"runner": 12, "bat": 2, "husk": 1})],
         teach="Your first own belt, with corners. Your own camp. The mine and its circle of rocks. The combiner: wood and stone make stone arrows. The wrong ammo does nothing. Reinforce. Monsters that break walls.",
         mix="The wood belt now goes through the combiner, and one belt of good arrows feeds the towers. Walls shape the road to the towers.",
         win="A catapult kills the husk, the camp a bat attacked still stands or was rebuilt, and 100 wood and 30 stone reached the core.",
         why="Fair answer: the catapult opens before the husk arrives. Rise, rest, rise: night 4 is a breather."),
    dict(n=3, name="Coal and iron", col="#8f2f2f", ink="#fff", goal="Make iron arrows, burn the ice.", sight=12, cost=[("wood", 100), ("stone", 30)],
         unlock=[("i", "Items/coal", "Coal", "Feeds the flame tower."),
                 ("i", "Items/iron_ore", "Iron ore", "Dug by a mine. Goes to the forge."),
                 ("i", "Items/iron", "Iron", "Made from iron ore."),
                 ("i", "Items/iron_arrow", "Iron arrows", "Go through a husk's armour."),
                 ("i", "Items/fire_arrow", "Fire arrows", "Burn. Good against ice and ghosts."),
                 ("i", "Buildings/forge", "Iron forge", "Iron ore in, iron out."),
                 ("i", "Buildings/fletcher", "Arrow maker", "Wood and iron in, iron arrows out."),
                 ("i", "Buildings/flame_tower", "Flame tower", "Burns everything close to it."),
                 ("i", "Buildings/barracks", "Barracks", "Makes archers and knights from a belt.")],
         nights=[(6, {"runner": 8, "ice_elemental": 2}), (7, {"runner": 10, "ice_elemental": 2, "husk": 2}),
                 (8, {"runner": 12, "ice_elemental": 3, "husk": 3, "rift_mother": 1})],
         teach="One fork. A chain of two steps: ore to iron, iron to arrows. Flame. Winter, when the frozen lake opens a new way in. Changing a tower's ammo at dusk.",
         mix="The fork splits wood between towers and the arrow maker. The hero's hand-over rescues a frozen tower.",
         win="Iron arrows reach a tower by belt, the ice road is guarded before it opens, and the core survives the boss.",
         why="Old tool, new use: the fork and merge do a new job. Mixing what you know makes it harder, not new rules."),
    dict(n=4, name="Crystal and copper", col="#2f6fb5", ink="#fff", goal="Reach far, slow the crowd.", sight=14, cost=[("wood", 300), ("stone", 100), ("iron", 30)],
         unlock=[("i", "Items/lapis", "Lapis", "A blue mineral. Slows monsters in a frost tower."),
                 ("i", "Items/copper", "Copper", "Feeds the lightning tower."),
                 ("i", "Items/frost_crystal", "Frost crystal", "Made in the kiln. Freezes monsters."),
                 ("i", "Buildings/kiln", "Crystal kiln", "Lapis and coal in, frost crystal out."),
                 ("i", "Buildings/frost_tower", "Frost tower", "Slows and freezes."),
                 ("i", "Buildings/tesla_tower", "Lightning tower", "Lightning jumps between monsters.")],
         nights=[(9, {"runner": 10, "fire_elemental": 2, "bat": 2}), (10, {"runner": 15, "fire_elemental": 3, "husk": 3, "bat": 2, "golem": 1})],
         teach="Fork rows, merges and units. Slowing monsters. Lightning that jumps.",
         mix="Long belts out through the fog. The kiln needs new lapis and old coal. Slowing helps the catapult land its slow shots. Reinforce protects wooden lines from fire.",
         win="A long belt survives the night, a golem falls to catapult and lightning together, and the wood for the next bill is on its way.",
         why="Fair answer: frost opens before fire elementals come. Open room: the player picks where the long belt runs."),
    dict(n=5, name="Silver", col="#d9dde3", ink="#14171c", goal="See what comes, close a rift.", sight=16, cost=[("wood", 1000), ("stone", 300), ("iron", 100), ("frost_crystal", 30)],
         unlock=[("i", "Items/silver", "Silver", "Far from home. Feeds the light tower."),
                 ("i", "Buildings/holy_tower", "Light tower", "Hurts ghosts and mends walls near it."),
                 ("i", "Buildings/pot_maker", "Pot maker", "Makes fire pots and ice pots for the catapult."),
                 ("i", "Items/fire_pot", "Fire pot", "A burning catapult shot."),
                 ("i", "Items/ice_pot", "Ice pot", "A freezing catapult shot."),
                 ("i", "Buildings/outpost", "Outpost", "Shows at dusk what a nearby rift will send."),
                 ("i", "Enemies/rift_warden", "Expedition", "The hero leads units to a rift and kills its guard. That rift closes for good.")],
         nights=[(11, {"runner": 12, "ghost": 2, "ice_elemental": 2, "fire_elemental": 2}),
                 (12, {"runner": 16, "ghost": 4, "ice_elemental": 3, "husk": 3, "golem": 2}),
                 (13, {"runner": 20, "ice_elemental": 6, "husk": 5, "ghost": 2, "golem": 2, "bat": 3, "rift_mother": 1})],
         teach="Reading tonight's wave from an outpost. Ghosts that walk through walls, and fire arrows against them. Pots. Marching units to a rift.",
         mix="Everything. Ghosts undo walls, so towers must cover them. Pots feed the catapult. Units march with the hero. The player picks the mix for each rift.",
         win="The player names tonight's threat at dusk and changes a belt in time, and one rift is closed, or the core stands after night 13.",
         why="Show, test, mix: nothing is taught alone here any more. One clear goal over a big open choice."),
]

NEW = {}
seen = set()
for lv in LEVELS:
    NEW[lv["n"]] = []
    for _, kinds in lv["nights"]:
        for k in kinds:
            if k not in seen:
                seen.add(k)
                NEW[lv["n"]].append(k)


def sketch(n, col):
    """The same map at every level: core in the middle, a rift each side. Old things dim, this level's things bright."""
    dim, parts = "#5a6470", []
    bright = "#ffd166" if n != 5 else "#fff"

    def on(level):
        return bright if level == n else dim

    add = parts.append
    add('<rect width="300" height="150" fill="#1b2a1e" rx="6"/>')
    add('<circle cx="16" cy="75" r="11" fill="#7a2c9e"/><circle cx="284" cy="75" r="11" fill="#7a2c9e"/>')
    add('<path d="M28 75 H132 M168 75 H272" stroke="#a33" stroke-width="2" stroke-dasharray="6 5"/>')
    if n >= 3:  # the lake, frozen: the new way in
        add(f'<ellipse cx="228" cy="118" rx="34" ry="20" fill="{"#9fdcff" if n == 3 else "#3d6a85"}"/>')
        add(f'<path d="M272 86 Q250 104 214 104 L164 86" fill="none" stroke="{"#fff" if n == 3 else "#5a6470"}" stroke-width="2" stroke-dasharray="3 5"/>')
    for x, y in ((104, 22), (116, 16), (128, 24), (112, 32), (124, 36), (98, 34)):
        add(f'<rect x="{x}" y="{y}" width="9" height="9" fill="#3c8a4f"/>')
    # Level 1: camp, pipe, fork rows and towers on both lanes.
    c = on(1)
    if n == 1:  # proposal: east side stands built (blue), the west tower is the player's first
        add('<path d="M116 46 V60 H226" fill="none" stroke="#4b8fc9" stroke-width="4"/>')
        add('<rect x="229" y="63" width="10" height="10" fill="#3f7fd0" stroke="#4b8fc9"/>')
        add('<path d="M262 46 V66" stroke="#4b8fc9" stroke-width="4"/>')
        add(f'<rect x="61" y="63" width="10" height="10" fill="#3f7fd0" stroke="{c}"/>')
    else:
        add(f'<path d="M116 46 V60 H74 M116 60 H226" fill="none" stroke="{c}" stroke-width="4"/>')
        for x in (66, 54, 234, 246):
            add(f'<rect x="{x - 5}" y="63" width="10" height="10" fill="#3f7fd0" stroke="{c}"/>')
    add(f'<rect x="110" y="40" width="12" height="12" fill="#8a5a2b" stroke="{"#4b8fc9" if n == 1 else c}"/>')
    if n >= 2:  # rocks, mine, second pipe, walls, catapult
        c = on(2)
        for x, y in ((62, 116), (82, 112), (74, 130)):
            add(f'<circle cx="{x}" cy="{y}" r="5" fill="#9aa3ad"/>')
        add(f'<rect x="66" y="108" width="12" height="12" fill="#6e6e6e" stroke="{c}"/>')
        add(f'<path d="M72 106 V84 H60" fill="none" stroke="{c}" stroke-width="4"/>')
        add(f'<path d="M38 46 V66 M38 84 V104 M262 46 V66 M262 84 V104" stroke="{c}" stroke-width="4"/>')
        add(f'<rect x="96" y="92" width="12" height="12" fill="#6b4a2b" stroke="{c}"/>')
    if n >= 3:  # ore, forge, maker
        c = on(3)
        add(f'<circle cx="196" cy="24" r="8" fill="#7a4a2a" stroke="{c}"/>')
        add(f'<path d="M188 24 H172 V36 H150 V60" fill="none" stroke="{c}" stroke-width="4"/>')
        add(f'<rect x="166" y="30" width="12" height="12" fill="#e0813a" stroke="{c}"/><rect x="144" y="30" width="12" height="12" fill="#d6c26a" stroke="{c}"/>')
    if n >= 4:  # fog edge, far node, long belt
        c = on(4)
        add('<rect x="0" y="0" width="300" height="8" fill="#000" opacity=".55"/>')
        add(f'<circle cx="266" cy="16" r="8" fill="#2563eb" stroke="{c}"/>')
        add(f'<path d="M258 16 H210 V8 M210 16 H204" fill="none" stroke="{c}" stroke-width="4"/>')
    if n >= 5:  # outpost, its sight, the march
        c = on(5)
        add(f'<circle cx="48" cy="28" r="28" fill="none" stroke="{c}" stroke-dasharray="4 4"/>')
        add(f'<rect x="42" y="22" width="12" height="12" fill="#d6c26a" stroke="{c}"/>')
        for x, y in ((128, 92), (116, 88), (116, 98), (104, 92)):
            add(f'<circle cx="{x}" cy="{y}" r="3.5" fill="{c}"/>')
        add(f'<path d="M98 92 L34 80" stroke="{c}" stroke-width="2" stroke-dasharray="5 4" marker-end="none"/>')
    add('<rect x="136" y="61" width="28" height="28" fill="#d04a3a" stroke="#fff"/>')
    return f'<svg viewBox="0 0 300 150" class="map" role="img" aria-label="Map sketch for level {n}">{"".join(parts)}</svg>'


def dots(kinds):
    out = []
    for k, cnt in kinds.items():
        size = "b" if k == "rift_mother" else ""
        out += [f'<i class="dot {size}" style="background:{MONSTERS[k][0]}"></i>'] * cnt
    return "".join(out)


def words(kinds):
    return ", ".join(f"{c} {MONSTERS[k][1].lower()}{'s' if c > 1 and not k.endswith('s') else ''}" for k, c in kinds.items())


STATES = {"LEARN": ("Learn", "New here, this level teaches it."), "USE": ("Use", "Known, the game expects it."),
          "HELPED": ("Helped", "Reachable, and a helper in the game makes it easier."),
          "LOCKED": ("Locked", "The player cannot reach it yet."), "OFF": ("Off", "Left out on purpose at this level."),
          "PREBUILT": ("Built", "Already standing at the start. The player only watches.")}
L, U, H, X, O, P = "LEARN", "USE", "HELPED", "LOCKED", "OFF", "PREBUILT"


def locked(lv, why):
    return (X, "", f"Needs core level {lv}. {why}")


NOT_ASKED = "Open on the bar, but nothing at this level asks for it. No hint points to it."
MATRIX = [
    ("Hero", [
        ("Gathering by hand", [(L, "wood", "First moment: the opening seconds, the hero walks to a tree and chops."), (U, "stone too", "Stone can be gathered by hand once level 2 opens it."), (U, "", "Still the rescue when no extractor reaches a material."), (U, "", "Still the rescue."), (U, "", "Still the rescue.")]),
        ("Hand-over", [(L, "wood to tower", "First moment: day 1, the hero carries 10 wood to the empty tower: 100 arrows."), (U, "", "Carries stone arrows too. Raw stone does nothing at a tower."), (U, "", "The rescue for a frozen or empty tower."), (U, "", "Expected."), (U, "", "Expected.")]),
    ]),
    ("Pipes", [
        ("Belts", [(P, "one belt", "Stands: one belt from the camp to the tower. Notice: wood riding along it. The player lays none yet."), (L, "straight, corners", "Variant: straight, then with corners. First moment: the mine has to reach a tower."), (H, "green road", "Helpers: auto-connect (tap the giver, then the taker) and the ghost's green road round obstacles."), (U, "long", "Long belts out through the fog are expected."), (U, "", "Expected.")]),
        ("Forks and fork rows", [(O, "", NOT_ASKED), (O, "", NOT_ASKED), (L, "one fork", "Variant: a single fork. First moment: wood must reach both a tower and the arrow maker."), (L, "row", "Variant: a row of touching forks feeding a row of towers. Helper ready: the fork row drag."), (H, "row drag", "Helper: drag once and a whole row lays itself.")]),
        ("Merges", [(O, "", NOT_ASKED), (O, "", NOT_ASKED), (O, "", NOT_ASKED), (L, "two into one", "First moment: the kiln's lapis and coal, or a tower with two feeds. The hint says: Ends here, drop a belt merge."), (H, "merge hint", "Helper: when a belt stops at another belt, the hint says: Ends here, drop a belt merge.")]),
    ]),
    ("Towers", [
        ("Arrow tower", [(L, "place one", "One stands already. Notice it shooting. First moment: the other lane has nothing, so the player places one and feeds it by hand."), (U, "", "Expected."), (U, "", "Expected."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Catapult", [locked(2, "No stone."), (L, "", "First moment: night 5, the husk shrugs off arrows."), (U, "", "Expected."), (U, "", "Works with lightning on the golem."), (U, "pots", "Pots give it fire and ice shots.")]),
        ("Flame", [locked(3, "No coal."), locked(3, "No coal."), (L, "", "First moment: the ice elementals of the first winter."), (U, "", "Expected."), (U, "", "Also hurts ghosts.")]),
        ("Frost", [locked(4, "No lapis."), locked(4, "No lapis."), locked(4, "No lapis."), (L, "", "First moment: fire elementals on night 9."), (U, "", "Expected.")]),
        ("Lightning", [locked(4, "No copper."), locked(4, "No copper."), locked(4, "No copper."), (L, "", "First moment: the golem on night 10."), (U, "", "Expected.")]),
        ("Light (holy)", [locked(5, "No silver."), locked(5, "No silver."), locked(5, "No silver."), locked(5, "No silver."), (L, "", "First moment: ghosts through the walls on night 11.")]),
    ]),
    ("Ammo", [
        ("Wood arrows", [(P, "", "Stands: the prebuilt tower already eats wood from its belt. Notice: arrows flying at night."), (U, "", "Expected."), (U, "", "Runners still die to them."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Stone arrows", [locked(2, "No stone."), (L, "", "First moment: the first stone arrows leave the combiner: 30 shots an item, 4 times the damage of wood."), (U, "", "Expected."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Iron arrows", [locked(3, "No forge."), locked(3, "No forge."), (L, "", "First moment: husks in number on night 7. A chain of two steps."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Fire arrows", [locked(3, "No coal."), locked(3, "No coal."), (O, "", "Open, but the flame tower does this job here. One new thing."), (O, "", "Open, but not asked yet."), (L, "", "First moment: ghosts, where only fire and light work.")]),
    ]),
    ("Build", [
        ("Walls and gates", [(P, "short wall", "Stands: a short wooden wall. Notice: runners walk round it."), (L, "wall, gate", "First moment: the husk breaks through. Shape the road, leave a gate."), (U, "", "Guard the ice road."), (U, "", "Expected."), (U, "", "Ghosts ignore them, which is the lesson.")]),
        ("Reinforce", [locked(2, "No stone."), (L, "", "First moment: a damaged wooden building and stone in the pile."), (U, "", "Expected."), (U, "", "Fire elementals make it matter."), (U, "", "Expected.")]),
        ("Storehouse", [(O, "", "The core takes everything, so nothing asks for one yet."), (O, "", "Same."), (O, "", "Same."), (L, "", "First moment: a far camp, where a local store saves a long belt."), (U, "", "Expected.")]),
        ("Combiner, recipes", [locked(2, "No stone."), (L, "wood + stone", "Variant: one recipe, stone arrows. First moment: raw stone does nothing at a tower, so it goes here first."), (U, "more recipes", "Iron and fire arrows, on one tile."), (U, "", "Frost crystal too."), (H, "hidden recipes", "Helper: recipes above the core level stay hidden.")]),
    ]),
    ("Extractors", [
        ("Lumber camp", [(P, "one camp", "Stands: one camp on a grove. Notice: trees going bare."), (L, "your own", "First moment: wood runs short. The circle shows how many trees are in reach."), (U, "", "Expected."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Mine on stone", [locked(2, "No mine."), (L, "", "First moment: the first level 2 goal."), (U, "", "Expected."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Mine on ores", [locked(3, "Ores stay hidden until their level."), locked(3, "Ores stay hidden until their level."), (L, "iron, coal", "First moment: the forge needs ore. Ores run out, so the player goes further."), (U, "lapis, copper", "Further out."), (U, "silver", "Furthest out.")]),
    ]),
    ("Units and world", [
        ("Barracks, units", [locked(3, "No building."), locked(3, "No building."), (O, "", "Open, but not asked yet. Ice and winter are enough."), (L, "archers", "First moment: a lane the towers do not reach."), (U, "", "March with the hero.")]),
        ("Outposts, expeditions", [locked(5, "No building."), locked(5, "No building."), locked(5, "No building."), locked(5, "No building."), (L, "", "First moment: the outpost shows tonight's wave at dusk.")]),
        ("Fog and sight", [(L, "8 tiles", "First moment: the map beyond 8 tiles is black, and the hero lights it."), (U, "10", "Each level sees further."), (U, "12", "Sees further."), (U, "14", "Sees further."), (U, "16", "Sees further.")]),
        ("Day, night, waves", [(L, "", "First moment: the first dusk."), (U, "", "Expected."), (U, "", "Ammo changes at dusk."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Seasons, winter", [(O, "", "Summer only, if question 4 is yes."), (O, "", "Summer only, if question 4 is yes."), (L, "first winter", "First moment: night 6, the lake freezes and a new way in opens."), (U, "", "Expected."), (U, "", "Expected.")]),
        ("Rifts", [(L, "two lanes", "First moment: the first runners, from two sides."), (U, "", "Expected."), (U, "", "Expected."), (U, "", "Expected."), (L, "close one", "Variant: kill the guard and the rift closes. First moment: the first expedition.")]),
        ("Core level up", [(L, "30 wood", "First moment: the core's panel shows a bill. Arrows or progress?"), (U, "two items", "The bill now has two lines."), (U, "", "Expected."), (U, "", "Expected."), (O, "", "Top level, nothing further for now.")]),
    ]),
    ("Tools", [
        ("Copy stamp, undo", [(H, "undo", "Helper: undo the last placement, Cmd Z on the Mac, a button on touch. A safe way to try the first tower."), (H, "undo", "Same helper, for the first own belts."), (H, "stamp", "Helper: the copy tool stamps a tower and its pipe again. Cmd C on the Mac, a Copy button on touch."), (H, "stamp", "Helper: stamp whole rows of towers."), (H, "stamp", "Helper: stamp a working lane on the other side.")]),
        ("Edit mode", [(O, "", "Too little built to move."), (O, "", "Same."), (H, "", "Helper: pick a building up and drop it, at no cost, when winter changes the road."), (U, "", "Expected."), (U, "", "Expected.")]),
    ]),
]


TUT = json.load(open(f"{REPO}/content/tutorial.json"))
TRIG = {"heroNear": "The hero reaches the trees.", "heroCarrying": "The hero holds {count} wood.", "handedToCore": "{count} wood reach the core.",
        "buildingPlaced": "A tower stands near the road.", "towerFed": "Wood reaches the tower by belt.", "enemiesDead": "Every monster is dead, or the night ends.",
        "wallEdges": "{count} wall edges stand across the road.", "wallMended": "The wall is back to full health.", "buttonPressed": "The button is pressed."}


def then_words(t):
    if t["do"] == "night":
        return f"Night falls at once: {t['groups']} groups of {t['count'] // t['groups']} runners, {t['secondsApart']} seconds apart, about 14 tiles from the core."
    if t["do"] == "dawn":
        return "Dawn comes at once."
    if t["do"] == "openRealGame":
        return "The real game opens on the first map."
    return "The next step."


def tutorial_band():
    col, ink = "#2fa35a", "#fff"
    strip = []
    for i, st in enumerate(TUT["steps"], 1):
        h = st.get("helper")
        words = f'Shown: "{st["text"]}" Done when: {TRIG[st["pass"]["trigger"]].format(**st["pass"])} Then: {then_words(st["then"])}'
        if st["then"].get("text"):
            words += f' Says: "{st["then"]["text"]}"'
        if h:
            words += f' Stuck for {TUT["rules"]["stallSeconds"]} seconds: "{h["text"]}"'
        cls = "right" if i > 5 else ""
        strip.append(tip(f'<span class="stn">{i}</span><img src="{icon_uri(st["icon"])}" alt=""><span class="stl">{e(st["text"])}</span>', words, f"step {cls}"))
    planned = sum(s["seconds"] for s in TUT["steps"])
    what = (("What stands", "A lumber camp on the grove north east of the core, a belt to a fork, and the belt on from the fork into the core. So wood keeps arriving while the player learns. This is only in the tutorial, not on the real first map."),
            ("Tutorial rules", f"The day waits for the player. A night lasts {TUT['clock']['nightMaxSeconds']} seconds at most. The core cannot die here, and the hero is back in {TUT['rules']['heroRespawnSeconds']} seconds. The bar shows only what the step needs."),
            ("Changed from the draft", "Step 8 split in two, so mending is its own step. The fork stands alone, no fork row. Runners start about 14 tiles away, in groups, so the tower gets a few shots first. Each step only opens the bar buttons it needs."),
            ("Needs building", "A step runner for these triggers, spawns at a point, and two rules the sim does not have: the core cannot die, and one wall edge loses half its health at dawn, because a runner walks round a short wall by itself."))
    chips = "".join(tip(f'<b class="chip">{n}</b>', t) for n, t in what)
    return f'''<section class="band tut" style="border-color:{col}">
  <div class="head" style="background:{col};color:{ink}"><div class="big">0</div><div class="nm">First Night</div><div class="sight">5 minutes</div></div>
  <div class="mid"><h2>Learn the game in 5 minutes, then play.</h2>
    <div class="steps">{"".join(strip)}</div>
    <div class="chips">{tip(f'<b class="chip">{planned // 60} min {planned % 60} s planned</b>', "My estimate of a first-time player, step by step. Not timed with a real player yet.")}{chips}</div>
  </div></section>'''


def matrix():
    rows = []
    counts = [0] * 5
    for group, items in MATRIX:
        rows.append(f'<tr class="grp"><td colspan="6">{e(group)}</td></tr>')
        for name, cells in items:
            tds = []
            for i, (st, label, why) in enumerate(cells):
                counts[i] += st == L
                text = f"{STATES[st][0]}{': ' + label if label else ''}. {why}"
                cls = "right" if i >= 3 else ""
                tds.append(f'<td class="c {st}">{tip(f"<span>{e(label) if label else STATES[st][0]}</span>", text, cls)}</td>')
            rows.append(f'<tr><th>{e(name)}</th>{"".join(tds)}</tr>')
    head = "".join(f'<th class="lv" style="background:{l["col"]};color:{l["ink"]}">{l["n"]} {e(l["name"])}</th>' for l in LEVELS)
    total = "".join(f'<td class="count">{tip(f"<b>{c}</b>", "How many things this level teaches for the first time.", "right" if i >= 3 else "")}</td>' for i, c in enumerate(counts))
    return f'<table class="mx"><tr><th></th>{head}</tr>{"".join(rows)}<tr class="tot"><th>New things</th>{total}</tr></table>'


def band(lv):
    nights = "".join(
        tip(f'<span class="nn">{n}</span><span class="row">{dots(k)}</span>', f"Night {n}, from each rift: {words(k)}.", "night")
        for n, k in lv["nights"])
    new = "".join(icon(f"Enemies/{k}", MONSTERS[k][1], "New here. " + MONSTERS[k][2]) for k in NEW[lv["n"]])
    unlock = "".join(icon(a, b, c) if t == "i" else drawn(a, b, c) for t, a, b, c in lv["unlock"])
    cost = "".join(f'<span class="price">{c}{icon("Items/" + i, i.replace("_", " ").capitalize(), "Delivered to the core, by hand or belt.")}</span>' for i, c in lv["cost"]) or '<span class="free">start here</span>'
    chips = "".join(tip(f'<b class="chip">{name}</b>', text) for name, text in
                    (("Teaches", lv["teach"]), ("Mixes", lv["mix"]), ("You win when", lv["win"]), ("Why this way", lv["why"])))
    return f'''<section class="band" style="border-color:{lv["col"]}">
  <div class="head" style="background:{lv["col"]};color:{lv["ink"]}"><div class="big">{lv["n"]}</div><div class="nm">{lv["name"]}</div>
    {tip(f'<span class="sight">sees {lv["sight"]} tiles</span>', "How far the core lights the map at this level. A tile is one square, the size of a tower.")}</div>
  <div class="mid">
    <h2>{e(lv["goal"])}</h2>
    <div class="line"><span class="lab">To open</span>{cost}</div>
    <div class="line"><span class="lab">Unlocks</span><span class="icons">{unlock}</span></div>
    <div class="chips">{chips}</div>
  </div>
  <div class="sk">{sketch(lv["n"], lv["col"])}</div>
  <div class="press"><div class="lab">Nights, monsters per rift</div>{nights}<div class="newm">{"<span class='lab'>New</span>" + new if new else ""}</div></div>
</section>'''


QUESTIONS = [
    ("One long run?", "Yes", "All 5 levels in 13 nights, about an hour.",
     "13 nights times 5.5 minutes is about 72 minutes, and today's run is 6 nights. If yes: one map, one base, growing all the way. If no: each level is shorter or starts from a saved base, and we redo the night plan."),
    ("Monsters wait for the core?", "Yes", "A new monster comes only once its answer is open.",
     "Today monsters follow the night count, so a player who grows late meets level 3 monsters at level 2. If yes: a new kind waits for the core level, and only the count follows the night. If no: growing late is punished hard."),
    ("Move fire and ghosts later?", "Yes", "Fire elementals to night 9, ghosts to night 11.",
     "Today fire elementals come on night 2, but frost, their weakness, opens at level 4. Arrows still hurt them, so it is not impossible, only unfair. Ghosts come on night 6 today, which fits flame at level 3, but holding them keeps one new thing per level. This is a change to the waves file."),
    ("First winter on night 6?", "Yes", "Winter starts with level 3, not inside level 2.",
     "The rule of 3 nights each season puts winter on night 4, in the middle of learning stone. If yes: the 3 and 3 rhythm changes for the first summer. If no: level 2 teaches stone and winter at once, against the one new thing rule."),
    ("Keep the big bills?", "Yes", "Keep them for now, then test in a real play.",
     "Level 5 costs 1000 wood. One camp makes 30 wood a minute, so 3 camps need 11 minutes, about 2 rounds, with nothing spent on arrows. One mine needs 30 minutes for 300 stone. The bills for levels 4 and 5 are a continuation of Yassine's pattern, still to confirm."),
    ("Win by holding on too?", "Yes", "Close a rift, or hold through night 13.",
     "The design says closing every rift wins. If yes: a player who holds through night 13 also wins, so a player who never mounts an expedition still gets an ending. If no: closing the rifts is the only win, and the run has no fixed length."),
    ("Start level 1 with things built?", "Yes", "A camp, a belt, a tower and a short wall stand on the first map.",
     "Proposed on the first map: a lumber camp on the grove north east of the core, at (4.5, 6.5), a 3 tile belt south to an arrow tower at (4.5, 2.5), and a 3 edge wooden wall by the east road. The player only walks, gathers and explores, and watches wood ride the belt and the tower shoot. The west lane stays open, so they still place one tower and feed it by hand. If yes: I add these to first.json. If no: the player builds all of it, and level 2 is lighter. Nothing changes in first.json before a yes."),
]


NAME_NOTE = " I searched the web for a game of this name, which is not a legal check."
GAME_NAMES = [
    ("Holdfire", True, "Keep the fire, and hold your fire until they come.", "Two meanings in one word: the fire you protect, and the order a defender gives. No game of this name found." + NAME_NOTE),
    ("Hollowtide", False, "A hollow in the mountains, and monsters coming in like a tide.", "The working name, and it fits the new valley map. No game of this name found." + NAME_NOTE),
    ("Riftward", False, "Says the job: ward off the rift.", "Clear but plain. No game of this name found, though RiftGuard is close and on Steam." + NAME_NOTE),
]
CORE_NAMES = [
    ("Hearthfire", True, "A fire you feed with wood. The word the game already uses.", "No renaming work. Two cautions: the core's model is now a stone and a crystal, not a fire, and Skyrim has an add-on called Hearthfire."),
    ("Keystone", False, "The stone that holds the arch: lose it and all falls.", "Matches the stone and crystal model and the way you lose. Feeding a stone with wood makes less sense."),
    ("Wardstone", False, "A stone that keeps monsters out.", "Matches the model. Sounds like many fantasy games, and it keeps nothing out until you build."),
]


def name_card(i, row):
    name, pick, line, more = row
    tag = '<span class="pills"><span class="pill on">My pick</span></span>' if pick else '<span class="pills"><span class="pill">Option</span></span>'
    return tip(f'<span class="qn">{i}</span><b class="qt">{e(name)}</b>{tag}<span class="ql">{e(line)}</span>', more, "q")


def card(i, q):
    title, pick, line, more = q
    other = "No" if pick == "Yes" else "Yes"
    return tip(f'<span class="qn">{i}</span><b class="qt">{e(title)}</b><span class="pills"><span class="pill on">{pick}</span><span class="pill">{other}</span></span><span class="ql">{e(line)}</span>', more, "q")


def chart():
    out, x = [], 0
    for lv in LEVELS:
        for n, k in lv["nights"]:
            total = sum(k.values())
            out.append(tip(f'<i class="bar" style="height:{total * 2 + 4}px;background:{lv["col"]}"></i><span class="bn">{n}</span>', f"Night {n}: {total} monsters per rift.", "col"))
    return "".join(out)


SOURCES = [
    ("https://www.cs.cornell.edu/courses/cs3152/2013sp/lectures/24-LevelDesign.pdf", "Cornell level design lecture", "a level does not need a new mechanic each time."),
    ("https://bugnet.io/blog/how-to-design-levels-that-teach-without-telling", "Bugnet: levels that teach without telling", "one thing at a time, then combine (with the next two)."),
    ("https://bugnet.io/blog/how-to-design-a-tutorial-level", "Bugnet: tutorial levels", "same lesson."),
    ("https://www.wayline.io/blog/tutorials-as-onboarding-level-design", "Wayline: tutorials as level design", "same lesson."),
    ("https://stepico.com/blog/video-game-level-design-and-difficulty-how-to-challenge-players-without-losing-them/", "Stepico on challenge", "challenge just above skill, low penalty early (with the next two)."),
    ("https://www.gamedeveloper.com/game-platforms/reflections-on-difficulty-pacing-in-i-puzzledorf-i-", "Game Developer: pacing in Puzzledorf", "same lesson."),
    ("https://www.wayline.io/blog/designing-effective-game-tutorials-and-onboarding", "Wayline on onboarding", "same lesson."),
    ("https://gamedeveloper.com/design/kingdom-rush---the-wonderful-campaign-level-design", "Kingdom Rush level by level", "one new enemy can carry a level."),
    ("https://factorio.com/blog/post/fff-241", "Factorio Friday Facts 241", "too tight a tutorial teaches the tutorial, not the idea."),
    ("https://satisfactory.wiki.gg/wiki/Tier_0", "Satisfactory Tier 0", "a fixed opening, then freedom."),
    ("https://satisfactory.wiki.gg/wiki/Milestones", "Satisfactory Milestones", "later steps open by delivering goods, like our bill."),
    ("https://steamcommunity.com/app/1127400/discussions/0/3044978436775509141", "Mindustry player discussion", "each sector opens the next and a new material."),
    ("https://planet.freegamedev.net/2025/07/23/build-150-beta/", "Mindustry Build 150 notes", "the order took years of tuning."),
    ("https://dotesports.com/indies/news/how-to-get-stone-in-kingdom-two-crowns", "Kingdom Two Crowns: stone", "stone on island 2, iron later."),
    ("https://kingdomthegame.fandom.com/wiki/Islands_in_Two_Crowns", "Kingdom Two Crowns: islands", "a ladder tied to a place, not a level."),
    ("https://devtrackers.gg/stormgate/p/fc6e43fd-our-thoughts-on-onboarding", "Stormgate on onboarding", "few strategy campaigns pace new things well."),
]

GAME = [("today", "now", "Day and night, fog, hero gathering and hand-over, arrow tower, flame, frost, lightning and light towers, catapult, Reinforce, combiner and refiners, rifts and waves, seasons."),
        ("being built", "work", "Everything on the one tile grid, belts, forks, merges, walls and gates. Core levels are in the sim, and the screen is catching up."),
        ("soon", "soon", "Barracks and units, outposts and expeditions. They have rules and numbers, and have not been played in a level plan.")]

legend = "".join(tip(f'<i class="dot" style="background:{c}"></i>{e(n)}', w, "leg") for c, n, w in MONSTERS.values())

page = f'''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Hollowtide level design</title>
<style>
body {{ margin:0; background:#14171c; color:#e6e8eb; font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif; }}
main {{ max-width:1180px; margin:0 auto; padding:20px 16px 80px; }}
h1 {{ font-size:28px; margin:0 0 2px; }} .sub {{ color:#aab2bc; margin:0 0 14px; }}
.tip {{ position:relative; display:inline-flex; align-items:center; cursor:help; outline:none; }}
.pop {{ display:none; position:absolute; z-index:20; left:0; top:calc(100% + 6px); width:260px; background:#000; color:#fff; border:1px solid #6b7480; border-radius:8px; padding:9px 11px; font-size:14px; font-weight:400; line-height:1.4; text-align:left; box-shadow:0 6px 18px #000; }}
.tip:hover > .pop, .tip:focus > .pop {{ display:block; }}
.band {{ display:grid; grid-template-columns:104px 1fr 220px 270px; border:2px solid; border-radius:12px; margin:14px 0; background:#1c2128; }}
.head {{ padding:12px; border-radius:9px 0 0 9px; display:flex; flex-direction:column; gap:4px; }}
.big {{ font-size:44px; font-weight:800; line-height:1; }} .nm {{ font-weight:700; }} .sight {{ font-size:13px; }}
.mid {{ padding:9px 12px; min-width:0; }} .mid h2 {{ margin:0 0 4px; font-size:19px; }}
.line {{ display:flex; align-items:center; gap:8px; margin:6px 0; flex-wrap:wrap; }}
.lab {{ color:#aab2bc; font-size:13px; }} .icons {{ display:flex; flex-wrap:wrap; gap:3px; }}
.ico img, svg.d {{ width:28px; height:28px; display:block; }}
.price {{ display:inline-flex; align-items:center; gap:2px; font-weight:700; }} .price img {{ width:24px; height:24px; }}
.free {{ color:#8fe0a8; font-weight:700; }}
.chips {{ display:flex; gap:6px; flex-wrap:wrap; margin-top:8px; }}
.chip {{ background:#2d343d; border-radius:12px; padding:3px 10px; font-size:13px; font-weight:600; }}
.sk {{ padding:10px 0; }} svg.map {{ width:100%; display:block; }}
.press {{ padding:10px 14px; }}
.night {{ display:flex; gap:7px; width:100%; margin:4px 0; }} .nn {{ width:20px; color:#aab2bc; font-size:13px; text-align:right; }}
.row {{ display:flex; flex-wrap:wrap; gap:2px; align-items:center; }}
.dot {{ display:inline-block; width:8px; height:8px; border-radius:50%; }} .dot.b {{ width:15px; height:15px; }}
.newm {{ display:flex; align-items:center; gap:4px; margin-top:6px; min-height:34px; }}
.legend {{ display:flex; flex-wrap:wrap; gap:12px; font-size:13px; margin:10px 0; }} .leg {{ gap:5px; }}
.band.tut {{ grid-template-columns:104px 1fr; }}
.steps {{ display:grid; grid-template-columns:repeat(10,1fr); gap:5px; margin:8px 0; }}
.step {{ flex-direction:column; background:#2d343d; border-radius:8px; padding:5px 3px; text-align:center; font-size:11px; line-height:1.15; }}
.step img {{ width:30px; height:30px; }} .stn {{ font-weight:800; font-size:13px; }} .stl {{ margin-top:3px; }}
.mx {{ width:100%; border-collapse:separate; border-spacing:2px; table-layout:fixed; font-size:13px; margin-bottom:6px; }}
.mx th {{ text-align:left; font-weight:600; padding:3px 6px; width:170px; }} .mx th.lv {{ width:auto; border-radius:6px 6px 0 0; text-align:center; }}
.grp td {{ color:#aab2bc; font-size:12px; font-weight:700; padding:7px 0 1px 6px; text-transform:uppercase; }}
.c {{ border-radius:4px; text-align:center; padding:0; }} .c .tip {{ display:flex; justify-content:center; width:100%; padding:4px 2px; min-height:18px; }}
.LEARN {{ background:#1f9d4d; color:#fff; font-weight:700; }} .USE {{ background:#2c5a3f; color:#cfead8; }}
.HELPED {{ background:#d08e12; color:#14171c; font-weight:600; }} .LOCKED {{ background:#555c66; color:#d6dae0; }}
.OFF {{ background:#0b0d11; color:#6b7480; }} .PREBUILT {{ background:#4b8fc9; color:#0d1620; font-weight:600; }}
.key {{ display:flex; flex-wrap:wrap; gap:6px; margin:6px 0 10px; }} .key .k {{ padding:3px 12px; border-radius:6px; font-size:13px; }}
.count {{ text-align:center; font-size:15px; }} .tot th {{ color:#aab2bc; }}
.right > .pop, .newm .pop, .col:last-child .pop {{ left:auto; right:0; }}
.chart {{ display:flex; align-items:flex-end; gap:8px; height:84px; background:#1c2128; border-radius:10px; padding:10px 14px 6px; }}
.col {{ flex-direction:column; justify-content:flex-end; flex:1; height:100%; }} .bar {{ display:block; width:100%; border-radius:4px 4px 0 0; }} .bn {{ font-size:12px; color:#aab2bc; }}
.col .pop {{ top:auto; bottom:calc(100% + 6px); left:0; width:170px; }}
h3 {{ font-size:20px; margin:30px 0 10px; }}
.cards {{ display:grid; grid-template-columns:repeat(3,1fr); gap:12px; }}
.q {{ display:block; background:#1c2128; border:1px solid #39414c; border-radius:10px; padding:11px 13px; }}
.qn {{ display:inline-block; background:#d9a441; color:#14171c; font-weight:800; width:24px; height:24px; line-height:24px; text-align:center; border-radius:50%; margin-right:7px; }}
.qt {{ font-size:17px; }} .pills {{ display:flex; gap:6px; margin:8px 0 5px; }}
.pill {{ padding:2px 14px; border-radius:12px; background:#2d343d; color:#8b939d; font-weight:700; }} .pill.on {{ background:#2fa35a; color:#fff; }}
.ql {{ display:block; font-size:14px; color:#cfd3d8; }}
details {{ background:#1c2128; border-radius:10px; padding:10px 14px; margin:12px 0; }} summary {{ cursor:pointer; font-weight:700; }}
a {{ color:#8cc4ff; }} details li {{ font-size:14px; margin:4px 0; }}
.st {{ font-weight:700; }}
@media (max-width:1000px) {{ .band {{ grid-template-columns:96px 1fr; }} .steps {{ grid-template-columns:repeat(5,1fr); }} .band.tut .mid {{ grid-column:2; }} .mx {{ font-size:11px; }} .mx th {{ width:74px; }} .sk {{ grid-column:1 / 3; padding:0 12px; }} .press {{ grid-column:1 / 3; }} .cards {{ grid-template-columns:1fr; }} .pop, .right > .pop, .newm .pop, .col .pop, .col:last-child .pop {{ position:fixed; left:12px; right:12px; top:auto; bottom:12px; width:auto; font-size:15px; }} }}
</style></head><body><main>
<h1>Hollowtide level design</h1>
<p class="sub">Every feature, every level, and the First Night tutorial below it. Hover or tap anything for the detail. Nothing here has been played yet.</p>
<div class="key">{"".join(f'<span class="k {k}">{tip(v[0], v[1])}</span>' for k, v in STATES.items())}</div>
{matrix()}
<h3>The five levels</h3>
<div class="chart">{chart()}</div>
<div class="legend">{legend}</div>
{tutorial_band()}
{"".join(band(l) for l in LEVELS)}
<h3>Seven questions for Yassine</h3>
<p class="sub">Green is my pick. Hover or tap a card for what yes and no change.</p>
<div class="cards">{"".join(card(i + 1, q) for i, q in enumerate(QUESTIONS))}</div>
<h3>Names for the game</h3>
<div class="cards">{"".join(name_card(i + 1, q) for i, q in enumerate(GAME_NAMES))}</div>
<h3>Names for the core</h3>
<div class="cards">{"".join(name_card(i + 1, q) for i, q in enumerate(CORE_NAMES))}</div>
<details><summary>What the game has today</summary><ul>{"".join(f'<li><span class="st">{a}:</span> {e(c)}</li>' for a, b, c in GAME)}</ul></details>
<details><summary>Sources, and what each taught us</summary><p>Mostly blogs, wikis and player guides, not studies. I found no real source for the four-step lesson being Nintendo's, so nothing here claims it.</p><ul>{"".join(f'<li><a href="{u}">{e(n)}</a>: {e(t)}</li>' for u, n, t in SOURCES)}</ul></details>
</main></body></html>
'''
open(f"{REPO}/docs/level-design.html", "w").write(page)
print(len(page))
