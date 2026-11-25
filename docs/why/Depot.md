# Depot (BRIEF-upgrades section 4; the name is his to choose)

1. Name: no new class. The pass through step that exists (World.StepRecipe's PassesThrough branch, sim/Core/World.Belts.cs, today only for the retired sawmill) becomes a word on a row: "passesThrough": true on a refiner row with no recipes.
2. Job: a belt piece that takes one kind of thing off its input belt (the first that came in, until it is empty again), keeps up to its own stock, and puts one on its output belt whenever that belt has room; no link to the pile, no unloader.
3. Why not an existing one: the storehouse joins the global pile (he wants no link to it); the belt merge and junction hold nothing; the retired sawmill's pass through already does belt in, own stock, belt out when there is room, so it is extended rather than copied. What it lacks: being asked by a row word instead of "retired", the one kind rule, and a stock that grows with its upgrades.
4. Who plugs in: content only. A row "depot" with kind refiner, "passesThrough": true, "in" and "out" sides, "hopperMax": 60 and a "tiers" ladder whose steps write "hopperMax": 100, 150, 250 (an absolute number on a step, like a step's "hp"). Accepts reads the one kind rule (an item is taken when the stock is empty or holds that item). The look, icon, key and card text follow the hollowtide-add-to-game steps through the lead.
5. Check: a test per rule (one kind until empty, holds its step's hopperMax, passes on only when the belt after it has room, nothing reaches the pile); the load refuses "passesThrough" on a row with recipes; things_check asks the depot for what every building has.

Approved: (waiting for shift-audit)
