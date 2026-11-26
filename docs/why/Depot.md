# Depot: the storehouse holds its own stock (FTT-077, docs/briefs/BRIEF-storehouse.md)

26 Nov: the depot of 25 Nov (below, kept for the record) is no longer a new belt piece. His words made it the storehouse itself: one kind of thing per storehouse, a third of its size, the unload comes from the storehouse. The note is rewritten for that.

1. Name: no new class. The storehouse role (BuildingRole.Storehouse) gets its own stock in Building.Stock, and the pile (World.pile) becomes the total over the fire hall and every storehouse. New file sim/Core/World.StoreStock.cs, a partial of World, holds it: the fire's share, the one kind rule, the take order, the belt out.
2. Job: a storehouse takes one kind of thing (the first that arrives, until it is empty again) up to its row's "storeMax" (a tier step writes its own absolute "storeMax", like a step's "hp"), and gives it out on any belt drawn out of it, at its row's "itemsPerSecond". The fire hall keeps what is not in a storehouse, with a cap per thing (limits.json "fireStoreCap") that only belts and the hero's unloading obey.
3. Why not an existing one: AddToPile is already the one door every change of the pile goes through (pay, refund, hero, ruins, admin), so it stays the door: a gain lands in the fire, a spend takes from the fire first, then the storehouses in slot order, so every reader of the total (prices, the top bar, the bots, the bills) is unchanged. The belt out is the unloader's step (World.StepUnloader) run on the storehouse's own stock instead of the pile, not a copy; the giving sides are the refiner's (World.Sockets). The retired sawmill's pass through (the 25 Nov plan) is not needed.
4. Who plugs in: content only. A storehouse row with "storeMax" holds its own stock; a storehouse role row without it (the outpost) takes no belt at all; the fire (hearthfire) is the one store with no "storeMax" and the fire cap. A rules level gates it: an old record replays as before. The unloader is set aside with retire.py once this works (his reading, not deleted).
5. Check: a test per rule of the brief (one kind until empty; holds its step's storeMax and the belt waits when full; out at the unloader's rate with no unloader; the total pays and the fire pays first; the fire cap stops a belt and the hero but not a refund or the start goods; a 2 by 2 storehouse at a third of the price is the content's, checked by the live content run). The load refuses "storeMax" on a row that is not a storehouse and a tier "storeMax" below the step before it. A test walks a game and checks after every tick that the pile equals the fire's share plus every storehouse's stock.

Approved: (waiting for shift-audit)

## The 25 Nov depot, kept for the record (superseded)

1. Name: no new class. The pass through step that exists (World.StepRecipe's PassesThrough branch, sim/Core/World.Belts.cs, today only for the retired sawmill) becomes a word on a row: "passesThrough": true on a refiner row with no recipes.
2. Job: a belt piece that takes one kind of thing off its input belt (the first that came in, until it is empty again), keeps up to its own stock, and puts one on its output belt whenever that belt has room; no link to the pile, no unloader.
3. Why not an existing one: the storehouse joins the global pile (he wants no link to it); the belt merge and junction hold nothing; the retired sawmill's pass through already does belt in, own stock, belt out when there is room, so it is extended rather than copied.
4. Who plugs in: content only. A row "depot" with kind refiner, "passesThrough": true, "hopperMax": 60 and a "tiers" ladder whose steps write "hopperMax": 100, 150, 250.
5. Check: a test per rule; the load refuses "passesThrough" on a row with recipes.
