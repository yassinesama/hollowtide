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

## How

- Build it as dials plus rules (one bot, its numbers in a plan file like strong.json), never positions typed for one map. Every rule reads the map (trees, roads, gaps, plateaus) and the waves.
- Reuse what exists: PlanBot's sense rules, the search (PlanSearch) to tune the dials, the make targets (heavy runs only through them, they hold the lock). Map option: plan-search and plan-play already take --map; add MAP= to the make targets.
- Never change content to make it win. He balances the game.
- Commit by path, never push. start, ping, stop on the card; ONE note when it goes to review, a few bullets. Its best game filmed into Replays.
