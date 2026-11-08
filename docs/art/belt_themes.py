#!/usr/bin/env python3
"""Draw the belt theme sheets with Codex's picture tool, then build the review page.

Plain words: Codex (the OpenAI command line tool, logged in with the ChatGPT account) can draw a
picture from a text prompt for free. This script asks it for one picture per theme, every picture
showing the same six things (straight belt, turn, fork, bridge, sawmill, core) in one material
style, so Yassine can pick the theme on his phone before anybody opens Blender.

  python3 docs/art/belt_themes.py draw [--only A B] [--concurrency 2]   pictures into docs/art/belt-themes/
  python3 docs/art/belt_themes.py page                                   writes docs/belt-themes.html

Pictures land in docs/art/belt-themes/<key>.png with a .codex-<key>.log beside each. The page
embeds a 900 pixel JPEG copy of each picture so it is one file and loads on a phone.
"""
import argparse
import base64
import json
import os
import pathlib
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

HERE = pathlib.Path(__file__).resolve().parent
DOCS = HERE.parent
OUT = HERE / "belt-themes"
PAGE = DOCS / "belt-themes.html"

# What every picture shows, whatever the theme. The camera and the six pieces never change, so the
# five sheets differ only in material, which is the one thing being chosen.
STYLE = (
    "Concept art sheet for a top-down medieval factory and tower defence video game. Low poly chunky "
    "game art in the style of Warcraft 3: big simple shapes, saturated colours, a thick dark outline "
    "on every object, soft flat lighting, seen from a high three quarter camera looking down at about "
    "60 degrees. One square picture, plain flat green grass ground, nothing else in the background. "
)

SCENE = (
    STYLE +
    "Show these six things laid out clearly with space between them, ALL built from the SAME material "
    "theme described below, so they read as one family: "
    "(1) a straight run of conveyor belt six tiles long carrying three wooden logs on it; "
    "(2) the same belt making one quarter turn; "
    "(3) a belt fork where one belt splits into two belts; "
    "(4) a belt bridge: one belt crossing straight over another belt, raised on two short posts, the "
    "lower belt running under it untouched; "
    "(5) a sawmill building beside the belt, two tiles square, a belt entering one side with logs and "
    "a belt leaving the other side with planks; "
    "(6) the core: a two by two stone plinth with a tall standing stone and a glowing blue crystal set "
    "in its top. "
    "The belt is one tile wide and the band that carries the items moves along the middle of it. "
    "No text, no letters, no labels, no people, no user interface, no watermark. "
    "Material theme: "
)

# Round two, all wood. Yassine, 7 Nov after round one: "I want wood variation of them. Because we build
# with wood." Buildings are built in wood first (design section, Reinforce turns them to stone later),
# so the belt and the sawmill must read as wood; only the core plinth stays stone.
WOOD = {
    "W1": {
        "name": "Fresh pine",
        "line": "pale split pine, bark edges, rope",
        "prompt": (
            "FRESH SPLIT PINE. Everything is pale new pine, freshly cut: the belt rails are half logs with "
            "bark on the outside and bright yellow sawn faces, the posts are peeled poles, the moving band is "
            "a row of thin pine slats like a wooden tank tread, tied with light hemp rope at the ends. The "
            "bridge is two peeled poles with a plank deck. The sawmill is a bright new pine shed with a wooden "
            "saw wheel. The core plinth is grey stone with a pine frame round it. Pale yellow wood, white "
            "rope, nothing metal anywhere."
        ),
    },
    "W2": {
        "name": "Carpenter's oak, pegged",
        "line": "planed oak, wooden pegs, wicker band",
        "prompt": (
            "PLANED OAK WITH WOODEN PEGS. The belt rails are clean planed golden oak planks joined with round "
            "wooden dowels and dovetail joints, no metal at all, the moving band is woven willow wicker in a "
            "warm tan, the rollers are turned oak drums. The bridge is a small oak footbridge with pegged "
            "braces. The sawmill is a timber frame workshop of golden oak beams with oak plank walls and a "
            "wooden shingle roof. The core plinth is grey stone with an oak frame round it. Golden oak, tan "
            "wicker, darker oak pegs."
        ),
    },
    "W3": {
        "name": "Walnut and birch",
        "line": "dark rails, pale slats, two tone",
        "prompt": (
            "DARK WALNUT AND PALE BIRCH, TWO TONE. The belt rails and posts are dark brown walnut, the moving "
            "band is a tread of pale birch slats with the bark stripes showing, the rollers are pale birch "
            "rounds, a few birch pegs in the walnut. The bridge is dark walnut posts with a pale birch deck. "
            "The sawmill is a dark walnut frame with pale birch plank walls and a dark roof. The core plinth "
            "is grey stone with a walnut frame. Strong contrast, dark brown against cream white wood, no metal."
        ),
    },
    "W4": {
        "name": "Weathered driftwood",
        "line": "grey old wood, moss, rope",
        "prompt": (
            "WEATHERED GREY DRIFTWOOD. Old sun bleached wood, silver grey with cracks and knots, the belt "
            "rails are rough grey planks on crooked posts, the moving band is old rope net over grey slats, "
            "green moss and a few small mushrooms in the corners. The bridge is a sagging grey plank bridge "
            "on two crooked stumps. The sawmill is a leaning grey wooden shed with a mossy shingle roof and "
            "a grey wooden saw wheel. The core plinth is mossy grey stone. Silver grey wood, faded rope, "
            "moss green, no metal."
        ),
    },
    "W5": {
        "name": "Carved and painted",
        "line": "folk carving, red and cream paint on wood",
        "prompt": (
            "CARVED AND PAINTED FOLK WOOD. Everything is wood with carved patterns and old paint: the belt "
            "rails are carved with simple folk flower and chevron patterns, painted dark red and cream with "
            "the wood showing through where it wore off, the moving band is cream painted slats with a red "
            "stripe, wooden pegs painted cream. The bridge has carved posts with painted finials. The "
            "sawmill is a carved wooden house with painted shutters and a wooden shingle roof. The core "
            "plinth is grey stone with a carved painted wooden frame. Dark red, cream, warm wood, no metal."
        ),
    },
    "W6": {
        "name": "Living wood",
        "line": "branches, vines, leaves",
        "prompt": (
            "LIVING WOOD. The belt is made of living branches grown into shape: twisting rails of bark "
            "covered branches with small green leaves sprouting, the posts are rooted stumps, the moving "
            "band is woven green vines, the rollers are knotted burls. The bridge is an arch of two bent "
            "living branches with a leafy deck. The sawmill is a hollow tree trunk house with a leafy roof "
            "and a wooden saw wheel. The core plinth is grey stone with roots growing over it. Brown bark, "
            "fresh green leaves, no metal."
        ),
    },
}

# Round three, open machines. Yassine, 7 Nov after the wood round: "I want the building to be integrated
# and once you see it you know what it does. The one that cuts wood into planks should be a table with
# the big thing that cuts, when something comes in it turns fast and the wood goes through it, wood
# should be 3 trunks packed together, and it goes out as planks. I don't want it to be covered. From 4
# directions you fully understand what it does. Minimalist, you get directly what they do, they follow
# the theme. Give me more choices and imagine smart ways the belt and other buildings could be made."
# No theme is picked yet, so these are drawn in plain honest wood; the picked theme skins them after.
OPEN_RULES = (
    "RULES FOR EVERY MACHINE: no roof, no walls, no box; each machine is an open wooden bench or frame "
    "standing on the grass, so that from any of the four sides you see the thing that does the work and "
    "the stuff going through it. A belt comes in on one side carrying the raw material and a belt goes "
    "out the other side carrying the product, and the product is visibly different. Minimal: one bench, "
    "one working part, nothing decorative. Plain honest wood everywhere: planed oak planks and peeled "
    "pine poles joined with wooden pegs; metal only where a blade or a tool head needs it. The wood item "
    "on the belts is always a bundle of three short tree trunks tied together with rope. "
    "No text, no letters, no labels, no people, no user interface. "
)

OPEN = {
    "O1": {
        "name": "Refiners as open benches",
        "line": "sawmill, mason, forge, kiln, combiner, barracks",
        "prompt": OPEN_RULES + (
            "Show six open machines spaced on the grass, each with its belt in and belt out: "
            "(1) SAWMILL: a long low wooden table with a big circular saw blade standing up through a slot "
            "in the middle, a three trunk bundle entering on the belt from one side, and flat pale planks "
            "leaving on the belt on the other side; "
            "(2) MASON: a heavy wooden bench with a big round grindstone wheel turned by a crank, rough grey "
            "stone chunks coming in, sharp triangular stone arrowheads going out; "
            "(3) FORGE: an open stone hearth on a wooden frame with a glowing fire, a big anvil beside it and "
            "a hanging hammer, dark iron ore lumps coming in, bright iron arrowheads going out; "
            "(4) KILN: an open round clay oven with a visible fire mouth and a short chimney on a wooden "
            "platform, blue raw crystal coming in, glowing cut blue crystals going out; "
            "(5) COMBINER: a wooden workbench with a vise and a rack, two belts in, one with planks and one "
            "with stone arrowheads, and finished arrows in bundles going out on one belt; "
            "(6) BARRACKS: a square of wooden fence with a straw training dummy in the middle, a belt bringing "
            "in weapon bundles, a small soldier figure made of wood blocks standing at the gate."
        ),
    },
    "O2": {
        "name": "Sawmill, four ways to cut",
        "line": "circular blade, frame saw, water saw, pit saw",
        "prompt": OPEN_RULES + (
            "Show the SAME sawmill four different ways, four open wooden benches spaced on the grass, each "
            "with a belt in carrying a three trunk bundle and a belt out carrying pale planks: "
            "(A) a big circular saw blade standing upright through a slot in a long table, the bundle "
            "pushed into it lengthwise; "
            "(B) a tall wooden frame saw, a vertical blade in a square wooden frame that slides up and down "
            "over the trunks on a sled; "
            "(C) a wooden water wheel beside the bench turning the blade by a wooden axle, a small flume "
            "of water feeding the wheel; "
            "(D) a trestle pit saw: the bundle lies on two high trestles and a long two handled blade hangs "
            "down through it, with a plank already half cut free. "
            "Each one must read as cutting trunks into planks at a glance from any side."
        ),
    },
    "O3": {
        "name": "Belt, six ways to move",
        "line": "slat tread, rollers, wicker, rope sled, pegged trough, flume",
        "prompt": OPEN_RULES + (
            "Show SIX short straight conveyor belt pieces, each four tiles long and one tile wide, spaced "
            "on the grass, each carrying one three trunk bundle, each a different honest wooden way of "
            "moving things, all built of planed oak and peeled pine with wooden pegs: "
            "(A) a tread of flat wooden slats like a wooden tank track running over end rollers; "
            "(B) a bed of many turning wooden rollers side by side, the bundle rolling on top of them; "
            "(C) a woven wicker band stretched between two turned wooden drums; "
            "(D) a wooden sled on two rails pulled along by a rope wound on a crank drum at the end; "
            "(E) a shallow wooden trough with rows of pegs inside that walk the bundle forward; "
            "(F) a wooden water flume, a sloped trough with flowing water carrying the bundle. "
            "Each piece shows clearly, from above, what moves and in which direction."
        ),
    },
    "O4": {
        "name": "Gathering and storing, open",
        "line": "lumber camp, mine, storehouse, unloader, core",
        "prompt": OPEN_RULES + (
            "Show five open structures spaced on the grass: "
            "(1) LUMBER CAMP: a big chopping block stump with an axe stuck in it, a stack of three trunk "
            "bundles beside it, a belt out carrying one bundle away, a cut tree stump at its side; "
            "(2) MINE: a wooden windlass frame, two posts and a crank drum with a rope and bucket, standing "
            "over a dark hole in a grey rock, a pick leaning on it, a belt out carrying grey stone chunks; "
            "(3) STOREHOUSE: an open wooden rack of shelves, three high, with crates and bundles visibly "
            "stacked on it, a belt in bringing crates; "
            "(4) UNLOADER: a tilted wooden crate on a frame beside the storehouse rack, tipping bundles out "
            "onto a belt that leads away; "
            "(5) CORE: a two by two grey stone plinth with a tall standing stone and a glowing blue crystal, "
            "with a low wooden fence of pegged oak round it and a belt in bringing bundles to its foot."
        ),
    },
    "O5": {
        "name": "Towers and walls, open",
        "line": "arrow, catapult, flame, frost, wall, gate",
        "prompt": OPEN_RULES + (
            "Show six open defensive structures spaced on the grass, all of pegged oak and pine poles: "
            "(1) ARROW TOWER: a tall open wooden platform on four poles with a ladder, a big crossbow on a "
            "swivel on top, a quiver rack of arrows visible, a belt in bringing arrow bundles to its foot "
            "where a rope hoist lifts them; "
            "(2) CATAPULT: a wooden catapult on a square frame, arm cocked, a pile of grey stones in a "
            "wooden bin beside it, a belt in bringing stones; "
            "(3) FLAME TOWER: an open wooden frame holding a big iron brazier with fire and a bellows, a "
            "belt in bringing black coal lumps; "
            "(4) FROST TOWER: an open wooden frame holding a blue glowing crystal in a cage of poles, frost "
            "on the wood round it, a belt in bringing blue crystals; "
            "(5) WOODEN WALL: a short run of sharpened log palisade, waist high so the camera sees over it; "
            "(6) GATE: a gap in the palisade with a lifting wooden bar on two posts and a belt running through "
            "the gap under the bar."
        ),
    },
    "O6": {
        "name": "The items on the belts",
        "line": "trunks, planks, stone, ore, coal, crystal, arrows",
        "prompt": OPEN_RULES + (
            "Show a grid of the ITEMS that ride on the belts, each item drawn large and alone on the grass "
            "with plenty of space, each one shape readable at a tiny size: "
            "a bundle of three short tree trunks tied with rope; a bundle of three pale planks tied with "
            "rope; a rough grey stone chunk; three stone arrowheads tied together; a black lump of coal; a "
            "dark iron ore lump with rust streaks; a bright iron arrowhead bundle; a blue raw crystal; a "
            "cut glowing blue crystal; a bundle of finished arrows with feathers; a clay pot; a silver "
            "ingot. Below them, one straight wooden slat belt four tiles long carrying four of these items "
            "in a row to show their size on the belt, the belt one tile wide and each item about half a tile."
        ),
    },
}

# Round four, the picks in the game's own look. Yassine, 7 Nov on round three: sawmill O2 A (the saw
# table), belt O3 A (slat tread) "but make the two cylinders that turn small, and let's see different
# textures of them", "the theme should be a little more toony, it should merge with the existing theme,
# the same way the characters and monsters are made, and buildings". So every sheet here gets the KayKit
# sheets attached as the look to match, and the six wood textures of round two are laid on the slat belt.
TOON_REFS = [str(HERE / "sheets" / "factory.png"), str(HERE / "sheets" / "adventurers-contents.png")]
TOON_STYLE = (
    "The two attached pictures are the look of the game: KayKit low poly packs, the buildings and the "
    "characters already in it. Match that look exactly: smooth low poly, flat solid colours with soft "
    "shading, no outlines, no texture detail, rounded chunky toy like shapes, a small palette. Everything "
    "you draw must look like it comes from the same pack as those pictures. "
    "Seen from a high three quarter camera looking down at about 60 degrees, one square picture, plain "
    "flat green ground, nothing else in the background. Show, spaced out, all in ONE wood look: "
    "(1) a straight conveyor belt six tiles long and one tile wide: a tread of flat wooden slats running "
    "over a SMALL roller at each end, the rollers no thicker than a slat is wide, low to the ground on "
    "short posts, carrying a bundle of three short tree trunks tied with rope; "
    "(2) the same belt making a quarter turn; (3) a fork where it splits in two; (4) a bridge where one "
    "belt crosses straight over another on two short posts; "
    "(5) the sawmill: a long low open table with a big circular saw blade standing up through a slot in "
    "the middle, belt in with a trunk bundle, belt out with a bundle of flat pale planks; "
    "(6) the storehouse: an open rack of shelves with crates and bundles on it; "
    "(7) the arrow tower: an open platform on four poles with a crossbow on top and a rack of arrows. "
    "No roofs, no walls, no boxes. No text, no labels, no people, no user interface. Wood look: "
)
TOON = {
    "T1": {"name": "Fresh pine", "line": "pale yellow wood, bark edges, rope",
           "prompt": TOON_STYLE + "pale yellow fresh pine, slats and posts in light wood, a few bark edged half logs as rails, light rope ties."},
    "T2": {"name": "Golden oak, pegged", "line": "warm oak, darker pegs",
           "prompt": TOON_STYLE + "warm golden oak, clean planks, round darker wooden pegs at the joints, slats slightly lighter than the frame."},
    "T3": {"name": "Walnut and birch", "line": "dark frame, cream slats",
           "prompt": TOON_STYLE + "two tone: dark brown walnut frame and posts, cream white birch slats and rollers, strong contrast."},
    "T4": {"name": "Weathered grey", "line": "silver grey wood, moss",
           "prompt": TOON_STYLE + "weathered silver grey wood, slightly crooked posts, a few flat patches of green moss."},
    "T5": {"name": "Painted folk", "line": "dark red frame, cream slats",
           "prompt": TOON_STYLE + "painted wood: dark red frame and posts, cream slats with one red stripe, cream pegs, simple flat colours."},
    "T6": {"name": "Living wood", "line": "bark branches, green vine slats",
           "prompt": TOON_STYLE + "living wood: bark brown branch rails and posts with a few flat green leaves, green vine slats."},
}

# Boss ideas. Yassine, 7 Nov evening: "I want a big boss", "here we're talking undead so I let your
# imagination go and show me what you think". One sheet, four ideas, KayKit skeletons attached as the look.
BOSS_REFS = [str(HERE / "sheets" / "skeletons-contents.png"), str(HERE / "sheets" / "adventurers-contents.png")]
BOSS = {
    "B1": {"name": "Four undead bosses", "line": "bone dragon, bone hound, skull colossus, rift ox",
           "prompt": (
        "The two attached pictures are the look of the game: KayKit low poly packs, the skeleton monsters "
        "and the heroes already in it. Match that look exactly: smooth low poly, flat solid colours with soft "
        "shading, no outlines, rounded chunky toy like shapes, bone white and dark teal and a glowing blue. "
        "Concept sheet, one square picture, plain dark grass ground, four big undead boss monsters standing "
        "in a two by two grid, each one about five times taller than a small skeleton standing beside it for "
        "scale, each lit by its own glowing blue crystal eyes or heart: "
        "(1) BONE DRAGON: a wingless skeletal dragon walking on four legs, long neck, long spiked tail, ribs "
        "open with a blue glow inside, jaw wide; "
        "(2) BONE HOUND: a huge skeletal wolf, low and fast, blue glowing eyes, bone spikes down its back, a "
        "torn dark cloth collar; "
        "(3) SKULL COLOSSUS: a walking tower of stacked skulls and ribs on four long bone legs like a spider, "
        "a big blue crystal caged in its chest, slow and tall; "
        "(4) RIFT OX: a giant skeletal ox with huge curved horns, a wooden siege cart of skulls chained behind "
        "it, blue fire in its eye sockets, head low to ram. "
        "No text, no letters, no labels, no user interface."
    )},
}

# Round five, stone. Yassine, 8 Nov: "the stoned tower still looks like wood, we have to have a design for
# them too" (DESIGN.md "A stone upgraded building looks like stone"). The KayKit sheets give the look, our own
# golden oak render gives the wooden model each sheet starts from; every option keeps that model's shape and
# working part and turns its base, piers and bands to stone, the oak kept where wood makes sense.
OAK = HERE / "oak"
STONE_STYLE = (
    "The first two attached pictures are the look of the game: KayKit low poly packs. The third attached "
    "picture is our own golden oak buildings in that look, the WOODEN version of what you draw. Match the look "
    "exactly: smooth low poly, flat solid colours with soft shading, no outlines, no texture detail, rounded "
    "chunky toy like shapes, a small palette. Stone is a light warm grey cut block in KayKit style, a few big "
    "blocks with soft bevels and darker grey mortar lines, never photo real. "
    "The building is upgraded from wood to stone: keep its exact shape, size and working part from the third "
    "picture, and turn its base, its legs or piers and its bands to stone, keeping golden oak only where wood "
    "makes sense (a deck, a rail, a frame that moves, the machine itself). From high above it must read at a "
    "glance as the STONE one standing next to the wooden one. "
    "Seen from a high three quarter camera looking down at about 60 degrees, one square picture, plain flat "
    "green ground, nothing else in the background. Each option is labelled only by its place in the picture, "
    "no text. No text, no letters, no labels, no people, no user interface. "
)
STONE_WAYS = (
    "Four ways to stone it, the same four in every row: "
    "(A) STONE FOOT: a solid cut stone plinth up to knee height, the oak frame standing on it unchanged; "
    "(B) STONE PIERS: each oak leg replaced by a square stone pier, oak beams and braces between them; "
    "(C) STONE BANDS: the oak frame kept, wrapped with stone blocks at the foot, a stone band at mid height and "
    "stone corner caps on top; "
    "(D) STONE BODY: the lower body a solid stone tower or block, only the very top and the working part in oak. "
)
STONE = {
    "S1": {"name": "Arrow tower in stone", "line": "four ways: foot, piers, bands, body", "refs": ["motion_arrow_tower.png"],
           "prompt": STONE_STYLE + STONE_WAYS + (
               "Draw the ARROW TOWER exactly as in the third picture (an open oak platform on four poles with a big bow "
               "on a swivel on top, no fire, no brazier, no crystal) five "
               "times in a row: on the far left the wooden one exactly as in the third picture, then A, B, C, D in "
               "stone. All five the same size, side by side, the crossbow on top unchanged.")},
    "S2": {"name": "Flame and frost towers in stone", "line": "two rows: flame (brazier), frost (crystal frame)", "refs": ["oak_towers.png"],
           "prompt": STONE_STYLE + STONE_WAYS + (
               "Two rows. Top row: the FLAME TOWER (a low oak deck on legs with an iron brazier of fire and a "
               "bellows) five times: the wooden one on the left, then A, B, C, D in stone. Bottom row: the FROST "
               "TOWER (a tall open oak frame holding a big blue crystal) five times the same way. Fire and crystal "
               "unchanged.")},
    "S3": {"name": "Lightning and light towers in stone", "line": "two rows: copper coil mast, bell tower", "refs": ["oak_towers.png"],
           "prompt": STONE_STYLE + STONE_WAYS + (
               "Two rows. Top row: the LIGHTNING TOWER (an open oak frame on a grey slab with a copper coil on a "
               "dark mast and blue sparks) five times: the wooden one on the left, then A, B, C, D in stone. Bottom "
               "row: the LIGHT TOWER (an open oak frame on a grey slab with a white bell and a glowing light under "
               "a small spire) five times the same way. Coil, sparks, bell and light unchanged.")},
    "S4": {"name": "Catapult in stone", "line": "frame on stone, stone bin, stone counterweight", "refs": ["oak_defence.png"],
           "prompt": STONE_STYLE + (
               "Draw the CATAPULT (an oak throwing arm on a square oak frame on a three by three tile deck, a winch "
               "at the back, a pile of grey stones) five times in a row: on the far left the wooden one, then four "
               "stone ways: (A) the deck replaced by a cut stone platform, the frame and arm oak; (B) the frame's "
               "four corner posts stone piers, the arm and winch oak; (C) a low stone wall round the deck edge with "
               "a stone ammunition bin; (D) a stone platform plus a big carved stone counterweight block on the arm. "
               "The arm keeps its pivot and throwing motion.")},
    "S5": {"name": "Makers and storehouse in stone", "line": "deck ways on forge, kiln, mason, saw, storehouse", "refs": ["oak_makers.png"],
           "prompt": STONE_STYLE + (
               "The makers stand on a three by three tile oak deck with rails on each side where belts come in and "
               "go out. Show four ways to stone the DECK, one per row, each row the same four buildings: the FORGE "
               "(hearth and anvil), the KILN (clay dome oven), the SAW TABLE (long table with a round blade) and "
               "the STOREHOUSE (an open rack of shelves with crates). Row A: the deck becomes cut stone flagstones, "
               "oak rails kept. Row B: an oak deck with a stone kerb all round and stone corner blocks. Row C: the "
               "deck raised on a low stone plinth, oak boards on top. Row D: stone flagstones plus a short stone "
               "wall at the back of each building. The machine on each deck unchanged, every belt mouth kept open.")},
    "S6": {"name": "Walls and gates", "line": "plank wall and gate, stone wall and gate, three stone ways", "refs": ["oak_defence.png"],
           "prompt": STONE_STYLE + (
               "Walls are one tile pieces in a line, a gate is three tiles wide with a bar that lifts on two posts "
               "and lets a belt pass under it. Top row: the WOODEN wall (a waist high palisade of sharpened logs) "
               "four pieces long with its wooden gate, then the PLANK wall (sawn planks between square oak posts) "
               "four pieces long with a PLANK GATE in the same planks. Next three rows, one STONE way each, every "
               "row a stone wall four pieces long with a STONE GATE: (A) low cut stone blocks with a flat top; (B) "
               "stone with merlons like a small castle wall, the gate two stone pillars with an oak bar; (C) a "
               "cobble wall with an oak plank cap, the gate two round stone towers with an iron banded oak bar. "
               "Every wall waist high so the camera sees over it.")},
    # 8 Nov, DESIGN.md "Flame and frost towers are Sauron towers": a new shape, not a stoned old one.
    "S7": {"name": "Flame and frost spires", "line": "three spire shapes, wood and stone, a ball of fire or frost on top", "refs": ["oak_towers.png"],
           "prompt": STONE_STYLE.replace(
               "The building is upgraded from wood to stone: keep its exact shape, size and working part from the third "
               "picture, and turn its base, its legs or piers and its bands to stone, keeping golden oak only where wood "
               "makes sense (a deck, a rail, a frame that moves, the machine itself). From high above it must read at a "
               "glance as the STONE one standing next to the wooden one. ", "") + (
               "This is a NEW tower shape, not the one in the third picture (that picture only gives the golden oak "
               "colours and the size: a tower stands on a two by two tile square and is a little taller than the "
               "towers there). Each tower is a tall slim SPIRE that narrows as it rises and ends in TWO curved PRONGS "
               "like a tuning fork or two horns, and between the prongs floats a BALL, not touching them, held in the "
               "gap like an eye: on the FLAME tower a bright orange ball of fire with small flames licking off it, on "
               "the FROST tower a pale blue ball of frost with ice shards and a cold glow. No frame or cage round the "
               "ball. Three spire shapes, one per row: row 1 a smooth tapering square spire with a wide foot; row 2 a "
               "stepped spire in three tiers getting narrower, each tier with a small ledge; row 3 a twisted spire "
               "of four slim columns that wind round each other and open into the two prongs. In each row four "
               "towers side by side: flame tower in golden oak, flame tower in cut stone, frost tower in golden oak, "
               "frost tower in cut stone. The wooden ones are golden oak planks and posts with dark pegs and iron "
               "bands; the stone ones are the same shape in light warm grey cut blocks, the prongs stone too. Same "
               "size in every cell, the ball always clearly visible from above.")},
}

THEMES = {
    "A": {
        "name": "Lumber camp",
        "line": "raw logs, bark, rope",
        "prompt": (
            "RAW TIMBER AND ROPE. The belt rails are split logs with the bark still on the outside, "
            "held by rough sawn posts and wooden pegs, the moving band is braided hemp rope and bark "
            "strips, the rollers are peeled log rounds. The bridge posts are two thick stumps. The "
            "sawmill is a log cabin with a big wooden saw wheel on its side. The core plinth is rough "
            "grey fieldstone. Warm browns, tan rope, nothing metal anywhere."
        ),
    },
    "B": {
        "name": "Carpenter's oak",
        "line": "planed oak, iron bands, leather band",
        "prompt": (
            "CARPENTER'S OAK AND IRON. The belt rails are clean planed golden oak planks with black "
            "iron bands and rivets at every joint, the moving band is dark brown stitched leather, "
            "the rollers are black iron drums at each end. The bridge is a small oak footbridge with "
            "iron brackets. The sawmill is a timber frame workshop, dark oak beams with cream plaster "
            "between them and a slate roof. The core plinth is cut grey stone blocks. Golden wood, "
            "black iron, dark leather."
        ),
    },
    "C": {
        "name": "Stone and timber",
        "line": "cobble trough, wooden rollers, canvas",
        "prompt": (
            "STONE TROUGH AND TIMBER. The belt runs inside a shallow trough of grey cobblestone, with "
            "wooden rollers inside and a pale canvas band running over them, a little green moss at "
            "the stone edges. The bridge is a small stone arch with a wooden deck. The sawmill has a "
            "cobblestone ground floor and a wooden upper floor with a wooden water wheel. The core "
            "plinth is the same grey cobblestone with moss. Grey stone, pale canvas, weathered wood."
        ),
    },
    "D": {
        "name": "Painted festival",
        "line": "bright paint, striped bands, big bolts",
        "prompt": (
            "PAINTED FESTIVAL WOOD. Every piece is painted wood like a fairground: bright yellow "
            "rails with red trim, the moving band striped red and cream, big round brass bolts at "
            "the joints, small pennant flags on the bridge posts. The sawmill is painted bright with "
            "a red and white striped roof. The core plinth is painted stone with gold trim. Very "
            "saturated, toy like, cheerful."
        ),
    },
    "E": {
        "name": "Iron and brass",
        "line": "dark iron frame, brass cogs, studded leather",
        "prompt": (
            "DARK IRON AND BRASS. The belt frame is dark riveted iron, with a brass cog wheel visible "
            "at every roller, the moving band is black leather with brass studs along its edges. The "
            "bridge is an iron truss with brass caps. The sawmill is a stone and iron workshop with a "
            "short iron chimney and brass fittings. The core plinth is dark stone with brass rings set "
            "in it. Gunmetal grey, warm brass, black leather, a little rust."
        ),
    },
}


def say(text):
    print(time.strftime("%H:%M:%S") + " " + text, flush=True)


def codex_text(prompt, target):
    return (
        "You have an image generation tool. Call it exactly once with the prompt below, passed "
        "verbatim, square format, and save the resulting picture as a PNG at this exact path: "
        f"{target}\nDo not edit any other file, do not run anything else, do not rewrite the prompt. "
        "When the file exists, reply with only its absolute path.\n\nPROMPT:\n" + prompt
    )


def newest_png(folder, since, taken):
    best, best_time = None, since
    for root, _dirs, files in os.walk(folder):
        for name in files:
            path = os.path.join(root, name)
            if name.lower().endswith(".png") and path not in taken and os.path.getmtime(path) > best_time:
                best, best_time = path, os.path.getmtime(path)
    return best


ALL = {**STONE, **BOSS, **TOON, **OPEN, **WOOD, **THEMES}
FULL = {**STONE, **BOSS, **TOON, **OPEN}   # prompts complete in themselves, not added to SCENE


def draw_one(key, effort, timeout):
    theme = ALL[key]
    target = OUT / f"{key}.png"
    last = OUT / f".codex-{key}.last.txt"
    log = OUT / f".codex-{key}.log"
    prompt = theme["prompt"] if key in FULL else SCENE + theme["prompt"]
    cmd = ["codex", "exec"]
    if key in TOON:
        cmd += ["-i"] + TOON_REFS
    if key in BOSS:
        cmd += ["-i"] + BOSS_REFS
    if key in STONE:
        cmd += ["-i"] + TOON_REFS + [str(OAK / r) for r in theme["refs"]]
    cmd += [
        "--skip-git-repo-check", "--ephemeral", "--color", "never",
        "-s", "workspace-write", "-C", str(OUT), "-o", str(last),
        "-c", f'model_reasoning_effort="{effort}"', "-",
    ]
    existing = {os.path.join(r, f) for r, _d, fs in os.walk(OUT) for f in fs}
    generated = os.path.expanduser("~/.codex/generated_images")
    existing |= {os.path.join(r, f) for r, _d, fs in os.walk(generated) for f in fs} if os.path.isdir(generated) else set()
    started = time.time()
    say(f"{key} {theme['name']}: codex started")
    try:
        proc = subprocess.run(cmd, input=codex_text(prompt, target), capture_output=True, text=True, timeout=timeout)
        rc, out, err = proc.returncode, proc.stdout, proc.stderr
    except subprocess.TimeoutExpired:
        rc, out, err = -1, "", f"timeout after {timeout}s"
    log.write_text(f"# rc {rc}\n# prompt\n{prompt}\n# stdout\n{out}\n# stderr\n{err}\n")
    if not target.exists():
        found = newest_png(OUT, started - 1, existing) or (newest_png(generated, started - 1, existing) if os.path.isdir(generated) else None)
        if found:
            os.replace(found, target)
    ok = target.exists() and target.stat().st_size > 10_000
    say(f"{key}: {'ok' if ok else 'FAILED'} in {round(time.time() - started)} s, rc {rc}, {target.stat().st_size // 1024 if ok else 0} KB")
    return ok


def cmd_draw(args):
    OUT.mkdir(parents=True, exist_ok=True)
    keys = args.only or list(STONE)
    with ThreadPoolExecutor(max_workers=args.concurrency) as pool:
        results = list(pool.map(lambda k: draw_one(k, args.effort, args.timeout), keys))
    (OUT / "manifest.json").write_text(json.dumps(
        {k: {"name": ALL[k]["name"], "prompt": ALL[k]["prompt"] if k in FULL else SCENE + ALL[k]["prompt"], "file": f"{k}.png"} for k in ALL}, indent=2))
    say(f"{sum(results)}/{len(results)} pictures in {OUT}")
    return 0 if all(results) else 1


def jpeg_data(png):
    small = OUT / f".{png.stem}-900.jpg"
    subprocess.run(["sips", "-Z", "900", "-s", "format", "jpeg", "-s", "formatOptions", "72", str(png), "--out", str(small)],
                   capture_output=True, check=True)
    return "data:image/jpeg;base64," + base64.b64encode(small.read_bytes()).decode()


def cmd_page(_args):
    return write_page()


def cards_for(themes):
    cards = []
    for key, theme in themes.items():
        png = OUT / f"{key}.png"
        if not png.exists():
            say(f"missing {png}, card says so")
            picture = '<div class="missing">not drawn</div>'
        else:
            picture = f'<img src="{jpeg_data(png)}" alt="{theme["name"]}">'
        cards.append(
            f'<section class="card"><div class="head"><span class="key">{key}</span>'
            f'<span class="tip" tabindex="0"><b>{theme["name"]}</b><span class="pop">{theme["prompt"]}</span></span>'
            f'<span class="line">{theme["line"]}</span></div>{picture}</section>'
        )
    return "".join(cards)


def write_page():
    html = (
        '<!doctype html><html lang="en"><head><meta charset="utf-8">'
        '<meta name="viewport" content="width=device-width, initial-scale=1"><title>Belt themes</title><style>'
        'body{margin:0;background:#14171c;color:#e6e8eb;font:16px/1.4 -apple-system,"Segoe UI",Helvetica,Arial,sans-serif}'
        'main{max-width:1180px;margin:0 auto;padding:20px 16px 80px}h1{font-size:28px;margin:0 0 2px}.sub{color:#aab2bc;margin:0 0 14px}'
        '.cards{display:grid;grid-template-columns:repeat(auto-fit,minmax(340px,1fr));gap:14px}'
        '.card{background:#1c2128;border:1px solid #39414c;border-radius:12px;overflow:hidden}'
        '.head{display:flex;align-items:center;gap:10px;padding:10px 12px;flex-wrap:wrap}'
        '.key{display:inline-block;background:#d9a441;color:#14171c;font-weight:800;width:28px;height:28px;line-height:28px;text-align:center;border-radius:50%}'
        '.line{color:#aab2bc;font-size:14px}.card img{display:block;width:100%;height:auto}.missing{padding:60px;text-align:center;color:#6b7480}'
        '.tip{position:relative;display:inline-flex;cursor:help;outline:none}.pop{display:none;position:absolute;z-index:20;left:0;top:calc(100% + 6px);width:300px;background:#000;color:#fff;border:1px solid #6b7480;border-radius:8px;padding:9px 11px;font-size:14px;font-weight:400;line-height:1.4;box-shadow:0 6px 18px #000}'
        '.tip:hover > .pop,.tip:focus > .pop{display:block}'
        'details{background:#1c2128;border-radius:10px;padding:10px 14px;margin:16px 0}summary{cursor:pointer;font-weight:700}'
        '.plan{background:#1c2128;border-radius:10px;padding:10px 14px;margin:16px 0;font-size:15px}.plan b{color:#d9a441}'
        '@media (max-width:1000px){.pop{position:fixed;left:12px;right:12px;top:auto;bottom:12px;width:auto;font-size:15px}}'
        '</style></head><body><main><h1>Belt themes</h1>'
        '<p class="sub">Round five, STONE: what a building looks like once it is upgraded with blocks. Each sheet starts from our golden oak model and shows four ways to stone it (A foot, B piers, C bands, D body), the wooden one beside them. Pick one letter per sheet, or one for all. Drawn by Codex, nothing built yet. Tap a name for the prompt.</p>'
        f'<div class="cards">{cards_for(STONE)}</div>'
        '<details><summary>Round four, the picks in the game\'s own look (decided: T2 golden oak)</summary>'
        f'<div class="cards" style="margin-top:12px">{cards_for(TOON)}</div></details>'
        '<details><summary>Round three, open machines (decided: O1 yes with stone and planks into the combiner, O2 A, O3 A, O4 yes, O5 yes with the frost crystal on top and a gate that opens, O6 yes minus the loose arrowheads)</summary>'
        f'<div class="cards" style="margin-top:12px">{cards_for(OPEN)}</div></details>'
        '<details><summary>Round two, six wood themes</summary>'
        f'<div class="cards" style="margin-top:12px">{cards_for(WOOD)}</div></details>'
        '<details><summary>Round one, mixed materials (for reference)</summary>'
        f'<div class="cards" style="margin-top:12px">{cards_for(THEMES)}</div></details>'
        '<div class="plan"><b>After the pick:</b> content builds the belt as a repeating 1 m module in Blender by script (rails, posts, band, slats, turn, fork, bridge pieces) in that theme, world swaps it into the belt drawing, then the buildings follow the same theme one by one.</div>'
        f'<p class="sub">Written {time.strftime("%d %b %H:%M")}.</p></main></body></html>'
    )
    PAGE.write_text(html)
    say(f"page {PAGE} ({PAGE.stat().st_size // 1024} KB)")
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    d = sub.add_parser("draw")
    d.add_argument("--only", nargs="*")
    d.add_argument("--concurrency", type=int, default=2)
    d.add_argument("--effort", default="low")
    d.add_argument("--timeout", type=int, default=600)
    d.set_defaults(run=cmd_draw)
    p = sub.add_parser("page")
    p.set_defaults(run=cmd_page)
    args = ap.parse_args()
    return args.run(args)


if __name__ == "__main__":
    sys.exit(main())
