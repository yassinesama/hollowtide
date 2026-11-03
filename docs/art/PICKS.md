# Art picks for Hollowtide

Every visual thing the game needs, and the free model I propose for it. All picks are CC0 (public domain: free for any use, no credit required, credit given anyway in LICENSES.md). Each code (T1, F3, N8) points at a tile on one of the picture sheets below, so an answer can be as short as "towers: option B, hero H2".

Status of this page: decided on 2026-11-03 by Yassine (relayed by shift-game-design), except the tesla look. The picked models are copied into /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/ with LICENSES.md (by docs/art/import_models.py).

## Answers

- Towers: option B with one change. Arrow T8, flame T6 (red), frost T5 (blue), holy T7 (yellow tower B, not the church), catapult T9. A tower never changes its look with what it eats: each of the six types is picked on the bar and has its own list of accepted items; the feed only changes the shot, and a glow on top shows the current feed.
- Hero: H2 the Barbarian, for now.
- Hearthfire: a ring of rocks around a flame made in code.
- Bats: the Quaternius bats, scaled down (Goleling green, Demon red; downloaded from Poly Pizza, CC0).
- Levels (after ring 1): one more floor per level plus one flag per level, see levels.png below.

## File names for shift-world

Every picked building as the file in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/kaykit-hexagon/ (each with its .bin and hexagons_medieval.png beside it):

| Game piece | File |
|---|---|
| Arrow tower (T8, Yassine's option B) | building_tower_base_blue.gltf |
| Flame tower (T6) | building_tower_B_red.gltf |
| Frost tower (T5) | building_tower_B_blue.gltf |
| Holy tower (T7) | building_tower_B_yellow.gltf |
| Tesla tower (look still open, E1 to E4 all use this body) | building_tower_A_yellow.gltf |
| Catapult (T9) | building_tower_catapult_blue.gltf |
| Drill on ore, stone, coal, lapis, copper, silver | building_mine_blue.gltf |
| Drill on woods (the lumber camp) | building_lumbermill_blue.gltf |
| Forge | building_blacksmith_blue.gltf |
| Fletcher | building_archeryrange_blue.gltf |
| Kiln | building_home_A_blue.gltf (the house with the chimney; tint the roof blue) |
| Pot maker | building_tavern_blue.gltf (the giant barrel) |
| Storehouse | building_market_blue.gltf |
| Barracks | building_barracks_blue.gltf |
| Outpost | tent.gltf with fence_wood_straight.gltf round it and flag_red.gltf |
| Building being placed / destroyed | building_scaffolding.gltf / building_destroyed.gltf |

Note: the Unity factory proof used building_tower_A_blue for the arrow tower and the mine for every drill. That came before Yassine picked option B, so the table above is the decision; the proof's look is not. tower_A_blue lives only in Resources/HexFull/.

## Still open: the tesla look

The tesla tower now needs its own outline, since the yellow tower B went to the holy tower. All four use the tower A shape or the arrow tower base, with copper:

![tesla](sheets/tesla.png)

- E1: tower A with a copper roof. Simple, but from far it is just another roof colour.
- E2: tower A with a copper coil and a glowing ball on top (made in code). Reads as "electric" at once.
- E3: both, copper roof plus coil.
- E4: the open top tower (the arrow tower's body) with a big coil. Risk: same body as the arrow tower.

My pick: E2. The coil is the outline the eye catches, and the yellow roof keeps the tesla apart from the copper coloured catapult wood.

## The level rule, drawn

![levels](sheets/levels.png)

- Towers (L1 to L3): one more floor per level, each floor a little narrower, and one red flag per level on the top. Level 3 is twice as tall as level 1, readable from the far camera.
- Buildings that cannot stack, like the storehouse (S1 to S3): one flag per level on the roof, and more crates and barrels around it.
- Hearthfire (H1 to H3): a wider ring with more rocks and a taller flame per level.

## The picture sheets

All under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/sheets/

- towers.png: T1 to T11
- factory.png: F1 to F14
- walls.png: W1 to W8
- nature.png: N1 to N14
- props.png: P1 to P12
- hearth.png: R1 to R12 (Hearthfire, ruins, rift dressing)
- adventurers-contents.png and skeletons-contents.png: the two character packs already in the Unity project
- quaternius-bats.png: two bat options from another free pack

![towers](sheets/towers.png)
![factory](sheets/factory.png)
![walls](sheets/walls.png)
![nature](sheets/nature.png)
![props](sheets/props.png)
![hearth](sheets/hearth.png)
![adventurers](sheets/adventurers-contents.png)
![skeletons](sheets/skeletons-contents.png)
![bats](sheets/quaternius-bats.png)

The tiles were rendered from the real model files, from the angle of the game camera, by /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/render_previews.py (Blender, no window) and tiled by /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/make_sheets.py from the list /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/candidates.txt.

## Decisions waiting for Yassine

**1. The towers (six of them).** All from the KayKit Medieval Hexagon pack, which comes in four roof colours (blue, red, yellow, green), so colour can say what a tower shoots.

- Option A, one shape, colour tells the element: arrow T4 (green), flame T2 (red), frost T1 (blue), tesla T3 (yellow), holy T10 (the church), catapult T9. Yes: towers read as one family, colour is the only difference. No risk: red and green look alike to colour blind players, and four near identical towers are hard to tell apart at night.
- Option B, shape plus colour (my recommendation): arrow T8 (the open top tower, archers stand on it), flame T6 (red roof with a flag), frost T5 (blue), tesla T7 (yellow), holy T10 (church), catapult T9. Yes: the arrow tower, the catapult and the holy tower each have their own outline, and the three magic towers share one shape with a coloured roof plus a glowing effect on top done in code (flame, ice crystal, spark). No: three of six still share a shape.

**2. The hero.** From the KayKit adventurers sheet.

- H1 the Knight (what DESIGN.md says today). Reads as "the hero" at once. Then the knight unit needs another body (the Barbarian).
- H2 the Barbarian (bear hat). More character, and it frees the Knight for the knight unit.
- H3 the red haired Rogue. Lighter, quicker looking, suits a hero who runs around with a stack on his back. Then archers use the Rogue Hooded, which is the same body with a hood, so the two may be confused.

My pick: H2, so the knight unit stays a Knight.

**3. The Hearthfire.** Nothing in the packs is a big fire, so the flame itself is an effect in code; the question is what it sits on.

- R1, the stone shrine with candles, with the fire on top. Looks sacred, small.
- A ring of three rocks (N5, N6, N7 scaled down) around the fire. Looks like a camp fire, reads well from far.
- F10, the well, with the fire in the basin. Reads as a built thing, the "keep" feel.

My pick: the ring of rocks around a big code fire, with T11 (the castle) not used, so the keep stays open and walls are the player's own.

**4. The bat.** KayKit has no bat.

- The green bat or the red horned bat from Quaternius "Ultimate Monsters" (CC0, animated). quaternius-bats.png shows both. Look: rounder and more cartoon than KayKit, with big eyes. The download is a button on quaternius.com that goes through a file host, so it needs one click in a browser.
- A bat built in code from two flapping wing shapes and a small body, in the KayKit colours. Matches the style exactly, costs about an hour.

My pick: the code bat, because the Quaternius faces clash with the KayKit faces.

## Everything else, my pick (change on request)

### Factory buildings

| Thing | Pick | Why |
|---|---|---|
| Drill on ore and stone | F3 mine | a rock with a cart track, reads as digging |
| Lumber camp on woods (same building, other hat) | F4 lumber mill | logs and a saw |
| Forge | F1 blacksmith | chimney and anvil |
| Fletcher | F2 archery range | target on the wall |
| Kiln (ring 2) | F11 home A, roof tinted blue | the chimney says oven |
| Pot maker (ring 2) | F9 tavern | the giant barrel says pots |
| Storehouse | F7 market | crates and stalls, "the pile" |
| Barracks (ring 2) | F8 barracks | it is one |
| Outpost (ring 2) | F12 tent inside a ring of W1 fence, flag P9 | small and temporary looking |
| Building being placed | F13 scaffolding | shown for a moment when placed |
| Destroyed building | F14 destroyed | left as a ruin until removed |
| Belt | built in code: a flat dark strip with a moving stripe | no pack has a conveyor; shift-world already has a belt script |
| Splitter | P4 small crate on the belt | one box, three openings |

### Walls

| Thing | Pick |
|---|---|
| Palisade | W1, gate W2 |
| Stone wall | W5 castle wall, gate W6 |

### Resource nodes

| Node | Pick |
|---|---|
| Woods | N1 and N2 tree clumps, scale and turn varied per node; N4 stumps when a woods runs dry |
| Quarry | N8 mountain A |
| Iron, coal, copper, lapis, silver seams | N9 mountain C, with a vein colour swapped in per mineral (the advancenine trick: one model, many colours) |
| Poor, normal, rich | the same model at 0.8, 1.0 and 1.25 scale, rich ones with a faint glint in code |

### Map dressing

| Thing | Pick |
|---|---|
| Trees in summer | N1, N2 |
| Trees in winter | N11 dead tree, N12 tinted white |
| Loose rocks | N5, N6, N7 |
| Lake edge | N13 water plants, N14 lilies (summer only) |
| Ruins | R2 crypt or R3 arch with R6 rubble and R9 broken grave; R8 chest as the reward |
| Rift | R3 stone arch tinted purple, with a swirling effect in code; R10, R11, R12 bones around it |

### Items on belts and in the hero's stack

DESIGN.md says coloured cubes with one icon each; the colours are in content/items.json. Optional upgrade later, real props: P1 lumber for wood, P2 stone pile for stone, P3 sack for ore, P5 barrel for coal, P6 arrow bucket for arrows, P7 catapult rock for the catapult shot, P12 bottle tinted red and blue for fire and ice pots.

### Enemies, units, hero (DESIGN.md section 9 already decided most)

| Thing | Model | Look |
|---|---|---|
| Runner | Skeleton Minion | as is |
| Husk | Skeleton Warrior | with the large shield |
| Fire elemental | Skeleton Mage | tinted red, glow |
| Ice elemental | Skeleton Mage | tinted blue, glow |
| Ghost | Skeleton Rogue | half see through |
| Golem | three rocks N5, N6, N7 stacked | animated in code |
| Rift mother (boss) | Skeleton Warrior | 2.5x size, tinted purple |
| Rift warden | Skeleton Mage | 1.5x size, tinted purple |
| Bat | see decision 4 | |
| Archer unit | Rogue Hooded | crossbow |
| Knight unit | Knight (or Barbarian if the hero is the Knight) | sword and shield |
| Pyromancer unit (ring 3) | Mage | tinted orange |
| Hero | see decision 2 | |

## Sounds (imported, stock only, all CC0)

25 sounds are already in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Audio/ under their role names, with the source of each in LICENSES.md there. Picked by name and description, not yet by ear: Yassine, open the folder in Finder and press space on each file to listen; any "no" gets swapped.

| Role | File | From |
|---|---|---|
| Belt hum | belt_hum.ogg | a short electric buzz, to loop low |
| Item tick | item_tick.ogg, item_arrive.ogg | Kenney interface tick, Kenney metal click |
| Hero | hero_chop.ogg, hero_step.ogg, hero_unload.ogg | Kenney RPG |
| Building placed, bar click | place_building.ogg, ui_click.ogg | Kenney interface |
| Empty hopper alarm at night | hopper_empty_alarm.ogg | Kenney interface error |
| Arrow tower | shot_arrow.ogg | Kenney RPG blade swish, a stand in for a bow twang (no CC0 bow found yet) |
| Flame tower | shot_flame.ogg | a creature breath, reads as a puff of fire |
| Frost tower | shot_frost.ogg | Kenney glass crack |
| Tesla tower | shot_tesla.mp3, tesla_crackle_loop.wav | Kenney digital zap, an electric crackle loop |
| Holy tower | shot_holy.ogg | Kenney confirmation chime |
| Catapult | shot_catapult_hit.wav | a heavy ground hit |
| Enemy deaths | die_runner.ogg (bones), die_generic_1 and 2, die_ghost.wav, die_big.wav | creature and bones packs |
| Boss | boss_roar.ogg | creature roar |
| Dusk horn | dusk_horn.ogg | "Their coming" horn |
| Winter wind | winter_wind.mp3 | Winter Wind ambience, short cut |
| Hearthfire | hearthfire_crackle.ogg | fire crackling |

The advancenine trick applies to every one: nudge the pitch a little on each play so twenty arrows do not sound like one recording twenty times.

Gaps: a real bow twang and a frost whoosh. Freesound has good CC0 ones but needs a login to download; with a free account I can pull them.

## Licences

- KayKit Medieval Hexagon Pack 1.0, Halloween Bits 1.0, Dungeon Remastered 1.0, Adventurers 1.0, Skeletons 1.0: CC0 1.0, by Kay Lousberg, www.kaylousberg.com. Licence files read in each download.
- Quaternius Ultimate Monsters: CC0 per quaternius.com/packs/ultimatemonsters.html. Only needed if decision 4 goes that way.
- Sounds: every page was read by /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/fetch_oga.py, which refuses any page whose licence is not CC0 alone (it refused two mixed licence collections). One file (the electric buzz) says on its page it was made from a Freesound recording; the page itself is CC0.

Downloads live outside the repo at /Users/yassineboujida/workspace/game-jams/game-off-2026/vendor/ (not committed). Picked pieces get copied into /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/ with a LICENSES.md once the four decisions above are answered.
