# Brief: the storehouse holds one kind of thing (FTT-077 rules, FTT-094 models, FTT-095 look), 26 Nov

His words (25 Nov night, after his 21:22 game where he ended with 866 wood unspent): "we should work on the unload to make it a little easier. It should come from the storage ... I want the storage to stop storing globally, and only 1 type per storage / silo. It should also be a smaller version of what it is now, maybe a third. And also, I want to appear on it the type of thing we store first in it (on the art). For example if I store wood there, I wanna see some woods on the shelf. And the more it is full, the more I see wood there (proportional). And when we upgrade it, it changes the skin but also add one or two shelves or you can imagine something yourself".

This is the depot idea made real ON the storehouse itself: no new building, no new name. Items marked (reading) are the brain's reading of his words, not yet confirmed by him; they are asked on the card. Build them as written unless he answers otherwise.

## Rules (core, card FTT-077 depot)

1. One storehouse holds one kind of thing. The first thing that arrives sets the kind; anything else waits on the belt, as at a full tower. The kind frees itself when the storehouse is empty. (reading)
2. It holds 60 plain, 100 at the plank step, 150 at stone, 250 at iron (the 25 Nov decision, docs/DESIGN.md line 1905). Full: the belt waits. Steps follow his ladder plank, stone, iron; proposed prices 20 planks, 15 blocks, 15 iron. (prices are a reading)
3. Out: a belt drawn out of a storehouse carries its thing out, 1 a second (the unloader's rate), with no unloader. In on the other sides. Once this works the unloader leaves the build bar, set aside with retire.py, not deleted. (reading)
4. Paying does not change for the player: the top bar shows, per thing, the total over the fire hall and every storehouse, and a price is taken from that total wherever he builds. No carrying. (reading: "stop storing globally" means the stock sits in the storehouses, not that he must haul it to build)
5. The fire hall keeps a general store for the start goods and what the hero brings by hand, with a cap per thing so real stock needs storehouses. Core proposes the cap and first lists what in the maps, tutorial and bots leans on today's endless pile. (reading)
6. Size: 2 by 2 tiles instead of 4 by 4, the footprint of a tower. Price about a third of today: 30 wood and 8 planks. (reading of "maybe a third")

Before any new shared mechanism: the five line note in docs/why/ (docs/why/Depot.md exists from core, 25 Nov: extend it) and shift-audit's yes. Old saves may break (his standing yes). Tests first. When the rule lands, the calculator (pages) and the bots read the pile: the lead tells their owners.

## Look (art card FTT-094 storehouse-art, then world card FTT-095 storehouse-look)

- An open rack you can see into, with a sign showing the stored thing's own picture, as the unloader's sign does.
- The stock is drawn on the shelves with the thing's own model (logs, planks, stones, blocks, ore, arrow bundles), in proportion to how full it is: empty shelves at 0, every shelf full at the cap. One shelf is about 60 things, so the steps read as shelves: plain 1 shelf, plank 2 shelves and a plank roof, stone 3 shelves on stone posts, iron 4 shelves in an iron frame.
- No kind or item name in the drawing code: a general "shows its stock" option on the look row.
- Review as a look check: wood at empty, half and full; one picture each with stone and with stone arrows; the four steps side by side; four sides as usual.
