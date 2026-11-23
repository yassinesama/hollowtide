# Brief: the rules bot (his design, 22 Nov 2026)

From shift-game-design. Board card: rules-bot. Read /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/CLAUDE.md first.

## Why

The strong bot is a fixed plan of positions on the abbey: it cannot play another map. He wants a bot made of rules that read the map and the waves, so it plays any map. The search then tunes the rules' dials (how many camps, how close to the road, when to upgrade), first on the abbey, later on several maps at once, so one bot learns from all of them. Bar on the abbey: at least as good as the strong bot (every seed holds through night 8, no fire life lost on nights 1 to 3), on at least 12 seeds incl. unseen. Then a second map with no plan written for it.

## His rules, in his words where possible

The bot may read every wave of the game from the start (what comes, how many, when).

Economy
- Lumber camps go in the zones around the trees. Pump as much wood as it can, unless defence work has priority.
- Planks: a good balance depending on how much wood and plank it will need later. His example: 6 lumber camps with 4 trees each, then 2 or 3 of them have a sawmill in front.

Defence, built some time before dusk, from exactly what is coming
- Towers placed so their ranges overlap as much as possible of where the monsters pass.
- A maximum of walls.
- How many towers from the waves' strength.
- Counters (the hardest part): archers are the dangerous ones, so counter towers with focus on archers. Ballistas focus the highest hp. Volley towers in front of the walls to kill the stacking runners.
- The ox: many walls, even wooden ones, so its charge spends itself on them while the towers take it down.

Upgrades, once the next night's defence is enough
- Go to stone: stone walls, and upgrade to stone the towers that stand first beside the stone wall, so they are protected from the flame.

The hero
- Stays at range of the monsters but keeps his distance so he does not die. Focuses archers if any are around, else the boss.
- Before the boss hits the last wall, the hero comes in and melees some of them until just before the last hit, then goes back to long range and keeps his distance from the boss, close enough to keep hitting it.

Ammo, after stone
- A combiner makes stone arrows from wood and stone; stone arrows replace the wood ones.
- A gate stops wood from going to the towers; wood overflows to storage; stone arrows go to the towers.
- If a wave takes a lot of arrows, open the gate for wood during the night; close it by day so arrows pile up.
- Once the towers are full of stone arrows, overflow to storage, and an unloader pushes stone arrows from storage to the towers so the stock feeds them in a heavy wave. Until no wood is needed; keep the gate.

## His hard rules (22 Nov, after watching the strong bot's replay), each a check that plays the bot

Every bot keeps these, whatever its plan or dials say, and a search ranks any plan that breaks one below every plan that breaks none. The checks run as the base meets each night (the end of dusk, so towers built at dusk count) in tools/headless/SenseRules.cs and print as "sense" lines (make bots-play WHY=1).

- safe: "He should prefer protected and out of range of archers. But if really no other choices than ok." A lumber camp stands out of an archer's shot of every bit of road the monsters walk before they meet a wall. It breaks only when a free spot like that, with trees, existed within 45 m of the fire.
- counter: "building balista when first waves are about runners, terrible choice unless there are tanks, it should be volley". A ballista (a tower whose shot pierces shield domes) stands only once a tank (300 life or more) has come or comes tonight or the next night; a plan's early ballista is built as a volley tower instead. A night with a crowd of runners (10 or more ground monsters under 300 life) has a volley tower standing at its dusk.
- trunk: "the bot should optimise one belt. Here it's using many when he could use just 1 or at least just a few." A new belt into a target that already gets one joins that belt by a junction when that is shorter. The check counts separate belt lines (a junction joins a line; belts that end in the fire are one trunk, the pile) and belt pieces per camp, mine and maker, and fails past a ceiling.
- guarded: "protect their belts and value them a little more than just build thousands of them". Every belt piece is out of an archer's shot of the open road or inside a tower's reach.
- grove: "the strong bot didn't pay attention to the tree regrow and to the max amount of lumberjack around a place". Every lumber camp has about 4 trees of its own in reach (3.5 or more: his own camps in the game that held 5 nights have 3.5) (a tree two camps reach counts half to each; a bare tree counts, it grows back), and none stands on a grove cut bare. A camp that cannot have that within 12 m is not built.
- stone: from night 7 or 8 stone is a must (wood arrows weak, stone arrows strong, drakes that burn wood). From the first night a monster that burns wood comes, at its dusk no wooden wall stands, every tower that has a stone step has taken it (the arrow tower has none), and half the towers or more shoot stone ammo.

## Concepts (his 22 Nov design: "each concept is a function")

Each piece of game knowledge is one named function the plan bot runs in its loop, switched on or off by a flag in the bot's file ("concepts": {"upgrade": true, ...}), so a bot can play like a player who does not know it. The sixteen, in loop order: rebuild, repair, upgrade, grow, spare, counter, aim, stone, stonearrows, junctions, overflow, belts, camps, depot, sight, offroad (PlanBot.Concepts says what each does). Each logs what it does with its name ("[repair] ..."). make bots-concepts PLAN=<bot> [CONCEPT=<one>] plays the bot, then the bot with each concept off, and prints the nights held with and without it plus its test: it acted with it on, and never with it off. PLAN_OFF=<concept> switches one off for a single run.

## How

- Build it as dials plus rules (one bot, its numbers in a plan file like strong.json), never positions typed for one map. Every rule reads the map (trees, roads, gaps, plateaus) and the waves.
- Reuse what exists: PlanBot's sense rules, the search (PlanSearch) to tune the dials, the make targets (heavy runs only through them, they hold the lock). Map option: plan-search and plan-play already take --map; add MAP= to the make targets.
- Never change content to make it win. He balances the game.
- Commit by path, never push. start, ping, stop on the card; ONE note when it goes to review, a few bullets. Its best game filmed into Replays.

## His recipe, read from his game of 22 Nov (held 5 nights on today's abbey)

make his-bases RUN=<his run log> draws his base as it meets each night. Day 1 goes into lumber camps only (9 by night 2, all behind the fire, away from the road); the towers come at dusk. A straight belt lane runs from the fire down a ramp onto the high ground beside the monsters' road, and the towers stand in a double column on both sides of it, each fed by a junction on the lane, the road below them: 13 towers on one lane by night 2, two lanes (one per plateau) and 33 towers by night 5. His base passes the six rules except trunk on nights 3 and 4 (8 and 9 lines against 6 and 7).
