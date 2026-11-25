# Result: the price rule (feed-the-towers-map, 25 Nov 2026), PROPOSAL only, nothing landed

The rule (his words, BRIEF-upgrades section 2b): a level 1 thing costs wood and planks; level 2 wood, planks, blocks; level 3 wood, planks, blocks, iron. Upgrade steps: plank step wood and planks, stone step adds blocks, iron step adds iron. All resources always matter.

Landed already (waiting for the step icons, then one commit): the arrow tower, volley tower and ballista ladders, and planks on the fire's 2 to 3 (wood 600, plank 100, block 80; was wood 600, block 80). Walls and gates already follow the rule.

## The three ladders (proposed prices, in my tree, held)

| Tower | Plank step | Stone step | Iron step |
|---|---|---|---|
| arrow tower | 20 wood, 20 plank | 20 wood, 20 plank, 12 block | 20 wood, 20 plank, 20 block, 40 iron |
| volley tower | 20 wood, 15 plank | 20 wood, 20 plank, 12 block | 20 wood, 20 plank, 30 block, 60 iron |
| ballista | 25 wood, 20 plank | 25 wood, 25 plank, 16 block | 25 wood, 40 plank, 20 block, 80 iron |

Each step also gives (against the plain tower): plank damage x1.2, rate x1.15, stock x1.2, life x1.25. Stone x1.4, x1.3, x1.5, life x2, range x1.1. Iron x1.6, x1.5, x2, life stays x2, range x1.2. Firepower 1.38, 1.82, 2.4 times plain. Damage grows at least as much as rate at every step.

## Rows that would change (row, today, proposed), only what changes

| Row | Level | Today | Proposed | Why |
|---|---|---|---|---|
| catapult | 2 | 60 wood, 12 block | 60 wood, 10 plank, 12 block | planks missing |
| combiner | 2 | 60 wood, 10 plank | 60 wood, 10 plank, 4 block | blocks missing |
| belt_filter | 2 | 3 wood, 1 block | 3 wood, 1 plank, 1 block | planks missing |
| watcher | 2 | 3 wood, 1 block | 3 wood, 1 plank, 1 block | planks missing |
| tesla_tower | 3 | 10 wood, 3 block, 5 iron, 5 copper | 10 wood, 10 plank, 3 block, 5 iron, 5 copper | planks missing |
| barracks | 3 | 70 wood, 18 block, 5 iron | 70 wood, 20 plank, 18 block, 5 iron | planks missing |
| outpost | 3 | 60 wood, 12 block, 5 iron | 60 wood, 10 plank, 12 block, 5 iron | planks missing |
| belt_water (per tile) | 3 | 2 wood, 0.5 block, 1 iron | 2 wood, 0.5 plank, 0.5 block, 1 iron | planks missing |
| stake_trap | 1 | 8 plank | 5 wood, 8 plank | wood missing |
| forge | 3 | 12 block, 35 wood | 35 wood, 10 plank, 12 block | planks missing (iron: exception below) |

## Exceptions (cannot ask for what they make or what comes before it)

- lumber_camp (45 wood), sawmill (45 wood), belt, belt_bridge, belt_junction: they come before the first plank.
- arrow_tower (40 wood): the first defence, built before the first plank is made.
- mine (35 wood, 5 plank) and mason (60 wood, 5 plank): the mine digs the first stone and the mason makes the first block, so neither can ask for blocks.
- forge (level 3): makes the first iron, so it cannot ask for iron.
- belt_overflow, belt_gate (level 1): already wood and plank, no change.

## The check

The content check that refuses a price missing a resource of its level lands with the table, with the exceptions named as a flag on the row (never typed in the check). Not landed: it waits for his yes on this table.
