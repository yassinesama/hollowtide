# Headless tools

His nights (content, 19 Nov): play a night on his own base, with nobody at the controls.

- On one of his saves: `Hollowtide.Headless try-night <runs>/<run>.<tick>.state <wave.json> --content content` loads his dusk save, sets that night's wave (a waves.nights row) and plays to dawn. `his-base <states...>` says what each save holds.
- On any map, without his saves ("his style base"): `Hollowtide.Headless his-layout <state> --content content > layout.json` writes his base at that dusk (towers with kind, place and level; walls, gates, traps, his other buildings). Then `Hollowtide.Headless style-night content/maps/<map>.json layout.json <wave.json> --content content` builds that base in a new game on the map, keeps the towers full (stone arrows, arrow bundles), sets focus as he plays (ballista boss, volley lowest_hp, arrow towers ranged, the hero ranged), keeps the hero by the towers, plays the wave, and on a lost night says what was alive within 15 m of the fire and their total life. `STYLE_DEBUG=1` prints each tower's ammo and state at nightfall. The abbey's ladder over all nights: content's style_ladder runs in the scratch copy; the dusk ticks of his 02:06 run are 3497, 7638, 11799, 15689, 20714, 24460 (nights 1 to 6).

## Bots that play the nights (21 Nov)

His ask: "have some bots that play the game well enough, that you can see go through the nights. And also some others but verify they make sense." Not balancing: no game number changes.

- The plan bot (PlanBot.cs) plays a real game from day 1 with player moves only: the hero walks to build (no build anywhere switch, no gifts), every move is paid from the pile. A plan (bots/*.json) is an ordered list of moves: build, belt between two planned buildings (the rules' own route), wall, upgrade, grow the fire, the hero's night spot, plus how long it waits for money. By day it gathers wood, rebuilds ruins, belts a stuck camp to a hungry tower or the fire, and sets each tower's focus as he does.
- `plan-play --plan bots/strong.json --seeds 1-2 [--log] [--skips]`: one line per game, kills and fire damage per night.
- `plan-search --resume <run> | --start a.json,b.json --minutes 9 --out <run>`: the strong bot's search. Plays every plan on the seeds, keeps the best 8, makes 24 children by one to three nudges (move a tower, swap its kind, add a tower or a camp, move a move earlier, drop a building, an upgrade, the hero's spot, the waits), repeats. Score: nights held, then time lasted, kills, the fire's life left, leaks, spending. Its best plan is read back and played again; a different score stops the run.
- `sense --bots strong=bots/strong.json,average=bots/average.json,lazy=bots/lazy.json,newcomer`: five sense rules at each dusk (SenseRules.cs: near the fire, every tower fed, no belt to nowhere, every tower sees the road, spends what came in), one block per bot with where each rule broke first. Exit 1 when the average or lazy plan bot breaks near, fed, belts or faces.
- `plan-films --bots strong=...,average=...,lazy=... --seed 1`: one film per bot (the tournament's film writer) into out/bots-films/films/ for the Replays menu (films play on his Mono build; records do not), and each bot's base at each dusk in bases/. `python3 tools/headless/bot_shots.py out/bots-films/bases out/bots-films/shots` draws them with map_shot's sight view.
- Seeds: plan_from_log.py (his own game's builds, in his order), plan_from_bases.py (his 12 saved bases), plan_variants.py (average and lazy from the strong plan).

## The rules bot (22 Nov, his design: docs/briefs/BRIEF-rules-bot.md)

A bot made of rules that read the map and the waves, so it plays any map. RulesBot.cs; its numbers are dials in a plan file's "rules" block (bots/rules.json). At the start of a game the rules read the map once (trees, the roads monsters walk, wall lines across them, the spots a tower reaches the road from) and every wave of the game, and write the moves the plan bot then plays.

- Economy: lumber camps on the richest stands of trees, off the road, some with a sawmill in front, more camps after each night.
- Defence, for each night from what it sends: towers from its strength; their kinds from each tower's own counters (the "vs" of its row, for its reach and price), archers weighed heavier, a share of each crowd to the splash tower by the walls; where they reach the most road, overlapping, near the fire and the walls first; wall lines across the road where the towers reach most, more lines before a charger comes.
- Stone from a night on: mines into masons, the walls up a step at a time, the towers nearest them up a tier, a combiner of wood and stone into a tower.
- At night the hero keeps his distance, aims at archers in reach, else the boss, and meets the boss with the sword at the last wall.
- Ballistas aim at the strongest. Nothing names a monster: a kind is read by its row.
- `make bots-play PLAN=tools/headless/bots/rules.json [MAP=valley]`, `RULES_DEBUG=1` prints each night's strength, tower count and kind shares. `make bots-search START=tools/headless/bots/rules.json OUT=<run> [MAP=abbey,valley]` tunes the dials (one score over every map named).
