# Satisfactory: what makes its factory side feel good, and what Hollowtide can borrow

Written 2026-11-03 for the factory half of Hollowtide (Game Off 2026, theme SHIFT). Sources: the Satisfactory wiki (https://satisfactory.wiki.gg), the Steam page, and four analysis videos transcribed into /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/research/satisfactory/transcripts with a timestamp every 30 seconds. Video claims cite the video and the minute. The design this is checked against is the decisions log at the top of /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md (third pass, the full factory version with belts).

## The game in three lines

Satisfactory, by Coffee Stain Studios. Early Access 2019 (Epic), Steam June 2020, version 1.0 on 10 Sep 2024. On 2026-11-03: 138,688 reviews at 97 percent positive, Metacritic 91. First-person, open world, hand-made map (not procedural), no base defense: creatures bite you, never your buildings. You mine, smelt, build parts, belt them between machines, and feed finished parts into the HUB (your base terminal) and later the Space Elevator to unlock the next tier of machines.

## 1. The loop, step by step, and why each step is there

**Hand first, then a machine for every hand step.** You start by hand-mining iron with a chisel, hand-crafting rods, and carrying them to the HUB. Ten iron rods upgrade the HUB and unlock the portable miner. The portable miner digs for you but you still walk back to empty it. The next upgrade unlocks the smelter, so you stop hand-smelting but still carry ore to it and leaves to its generator. Then the constructor, then (HUB upgrade 4) the conveyor belt, then (upgrade 5) the real miner that outputs onto a belt. Each unlock removes exactly one chore and introduces the next (wiki Milestones page, Tier 0; camwing "How Satisfactory Hacks Your Brain" 09:40 to 12:13: "automating one task does not get rid of it, instead it introduces a cascade of new mechanics... for every problem you solve there is always a new one to replace it").

Why it works: the tedium is deliberate. "They need to strike a balance between making the early game systems intuitive enough to learn but just inconvenient enough to incentivize learning the better but more complicated alternatives, so they start off by making things just a little bit boring" (camwing 09:40). Adam Millard says the same about power: biomass burners that you must hand-feed with leaves for hours exist so that the first automated coal generator feels like a victory you earned (Millard "How Satisfactory Makes Work Fun" 04:35 to 05:37).

**Progress is a shopping list of parts, delivered to one place.** Every tier is "bring N of these parts to the terminal". The HUB wants 10 rods, then 20 rods and 10 plates, then 75 plates, 20 cable, 10 concrete (wiki Milestones). The Space Elevator wants 50 smart plating for phase 1, then 1,000 smart plating plus 1,000 versatile framework plus 100 automated wiring for phase 2 (wiki Space Elevator). The counts grow faster than hands can make, so the list itself pushes you to automate: "when you first get started the list of items is manageably small so you can make most of them by hand... the further you get, the quantity and complexity of the items start to increase to the point where unless you really want to waste your time, your only viable option is to build machinery" (camwing 01:00 to 01:30). The elevator parts have no other use; they exist only to be delivered (camwing 22:01).

**Numbers are visible and they divide cleanly.** A Mk.1 miner on a normal node gives 60 ore per minute, a smelter eats 30, a constructor makes 15 rods from 15 ingots. So one miner feeds two smelters feeds four constructors, and the whole game is "figure out the most simple way to split outputs so your machinery can process exactly the correct amount" (camwing 16:15 to 17:15). Every machine shows its input rate, output rate and efficiency percentage, which Millard calls the thing Satisfactory does better than Factorio: "this really cuts out a lot of the guesswork and lets players focus on the fun bits of factory design" (Millard 09:41).

**Node purity is a hidden lesson you learn by being wrong.** The first rock you mine says "pure", the node under it says "impure", and the game never explains. Twenty hours later you learn that an impure node gives half and a normal node gives double, "that completely changes the math for everything, this entire factory has its efficiency essentially cut in half" (camwing 07:09 to 07:39 and 17:15 to 18:16). The wiki: impure 0.5x, normal 1x, pure 2x; nodes never deplete.

**Belts are dumb and honest.** A belt moves 60 items a minute at Mk.1, 120 at Mk.2. Items do not fall off the end; they stop and pile up, and the machine behind them stops. A belt into a machine input only pushes items the machine accepts (wiki Conveyor Belt). You can pick an item off a belt by hand but not put one on; you need a storage box for that. A built belt cannot be reversed. All of this makes a belt readable at a glance: a stopped belt is a full belt, a moving belt is a working belt.

**Splitters, mergers, manifolds.** A splitter takes one belt and gives three, a merger the reverse. The standard way to feed a row of machines is a manifold: a line of splitters, each one taking a share for the machine beside it and passing the rest on. It fills the first machine first and the last one minutes later, which players call a warm-up, and it is still what everyone builds because it is fast to lay and compact (TotalXclipse "Beginners Guide" 01:03 to 03:38). The smart splitter adds per-output filters (this item only, anything undefined, overflow), which is how a mixed belt gets sorted (wiki Smart Splitter).

**Overflow must go somewhere.** Machines stop when their output is full, so every chain needs a drain. The AWESOME Sink eats anything, gives points, and points buy coupons for cosmetics and conveniences (wiki AWESOME Sink). Byproducts are the mid-game wall: oil gives residue, residue gives fuel, fuel gives resin, resin becomes plastic, the leftover fuel has to be burned in generators or the whole refinery line stops (camwing 19:47 to 20:49, Millard 11:12 to 12:44 on how Factorio had to simplify its oil tutorial because this step lost players).

**Power is the real budget.** Nodes are infinite and space is infinite (you can build floors on top of floors), so power is the one thing you scrape against at every tier. Biomass gives little and must be foraged by hand, coal and oil also feed crafting, so every generator is a trade against production (Lychee Game Labs "Why Satisfactory Is So Addictive" 05:08 to 06:43: "unraveling this riddle is the game's primary challenge"). When draw exceeds supply the whole grid trips to zero and you walk to a pole and pull the lever (wiki Power). Overclocking spends power shards found in the world to run one machine at up to 250 percent, at 336 percent power; underclocking is free and saves more than it costs, so players use it to match rates (wiki Clock speed).

**Alternate recipes come from the world, not the tree.** 118 crash sites on the map each hold a hard drive, guarded by hazards. Scanning one in the research machine takes ten minutes and offers a choice of two recipes that trade raw material for space or power (wiki Hard Drive). This is what turns exploring into factory progress: PC Gamer's review calls it the trick of making exploration directly benefit the factory you already built.

**You never lose, you only stall.** Creatures cannot damage buildings. The worst case is a power cut: "your production is not moving forwards but it is not moving backwards either... you can take your time building things just the way you want them" (Lychee 07:15 to 07:47). And you are expected to tear it all down and rebuild: "the most important lesson you could learn is one that they would never advertise on the store page: you are going to tear down everything and restart, probably a couple of times" (camwing 17:45 to 18:16). Dismantling refunds everything, which the opening line of the game teaches on purpose: "FICSIT is cost effective and efficient, we do not waste" (camwing 05:08 to 05:38).

**Why people keep going.** Three answers from the videos. Millard: optimisation is the fun, every improvement strains a different input, "the work is never done and there are always new things to optimise" (Millard 02:03 to 04:05), and the designers withhold efficient options so unlocking them feels earned (04:35). camwing: it sits "in the intersection of chore and hobby", the spaghetti is your own dirty dishes so you want to clean it (camwing 02:31 to 03:34), and new tiers pay in toys (jetpack, gun, speed) not just numbers (19:17 to 19:47). Lychee: the first-person view makes each build slow and involving, so the game compensates with fewer buildings (one miner per node) and endless space, which lands the player in flow (Lychee 01:31 to 05:08).

## 2. The vocabulary, counted

For scoping. Tier 0 and 1 of Satisfactory, which is the first two or three hours, use: 3 raw resources (iron, copper, limestone), 1 fuel (leaves and wood), 2 extractors (portable miner, miner), 2 processors (smelter, constructor), 1 logistics piece plus 3 helpers (belt, splitter, merger, lift), 1 generator, 1 power pole, 1 storage box, 1 delivery terminal. Roughly 15 things, and the early game is already the thing people say hooked them.

## 3. Apply to Hollowtide

Hollowtide's decisions log already has the Mindustry skeleton: extractors on finite nodes, belts straight into towers as ammo, one refining step, storehouses that pool into one pile, a barracks fed by belt, the Hearthfire fed with wood. The notes below are what Satisfactory adds on top of that, and what it warns against.

### Take

1. **Hand first, machine second, one chore removed per unlock.** The hero already hand-gathers before extractors exist. Make that the tutorial: day 1 is hand-mining and hand-carrying to the Hearthfire and to one tower, the first extractor is unlocked by feeding the Hearthfire, the first belt by the next feed. The portable-miner stage (a thing that digs but must be emptied by hand) is a cheap middle step that makes the belt feel like a reward. Reason: Satisfactory's whole early hook is this ladder, and Hollowtide's six days are short enough that each dawn can remove one chore.

2. **Progress as a parts list delivered to one place.** The Hearthfire is already fed wood for levels. Borrow the HUB rule fully: each Hearthfire level asks for a short visible list (10 wood; 20 wood plus 10 iron arrows; 30 planks plus 10 silver), and the list is the one place a new player looks to know what to build next. Cheap to implement (one table), and it gives the day half a goal besides "prepare for the night".

3. **Clean numbers that divide.** Pick rates like Satisfactory does: extractor 60 per minute, refiner eats 30 and makes 30, tower hopper holds 10 and fires 1 per shot. Show the rate on every building when hovered and an efficiency percentage on refiners and towers ("fed 50 percent"). Reason: Millard's point that visible numbers are what let a beginner enjoy the design part instead of fearing the maths. One text label per building, no new art.

4. **A stopped belt is a full belt.** Keep belts honest: items stop and pile up, the upstream building stops, and the pile-up is visible. No items vanishing at the end. Add the one Satisfactory helper that matters: a storehouse accepts anything from a belt, which doubles as the drain (the AWESOME Sink role), so a mis-routed belt never freezes the chain, it just fills the pile.

5. **The hero's hands as the "pick from belt, never place on belt" rule.** Satisfactory lets you grab from a belt and not put onto one. Hollowtide's emergency hand already carries from storehouse to tower. Keep that asymmetric: the hero can grab a stack off any belt but can only deposit into a building. It keeps the belt a machine thing and the hero a courier, and it is one rule instead of two.

6. **Purity on nodes, unexplained.** The decisions log has finite nodes. Add a purity tag (poor, normal, rich: 0.5x, 1x, 2x) shown on hover and never explained. A rich iron node far in the fog is then a reason to push an outpost there, which ties exploration to the factory the way Satisfactory's crash sites do. One integer per node.

7. **Recipes from the world, not a tech tree.** Hollowtide has ruins the hero loots. Make a ruin give one alternate recipe (frost arrows from silver instead of ice, planks from half the wood) as a pick of two, Satisfactory's hard drive rule. It gives expeditions a factory payoff and avoids building a research screen.

8. **The grid-trip moment, translated.** Satisfactory's "everything goes dark, walk to the pole, pull the lever" is its most memorable failure, and it is recoverable. Hollowtide's equivalent is a tower with an empty hopper at night. Make that state loud (a hollow click sound, an empty-hopper icon over the tower) and recoverable by the hero's hand, so the night has a fixable emergency rather than a silent loss.

9. **Dismantle refunds everything, and say so in the first minute.** Players rebuild when rebuilding is free. One line in the opening and a full refund on remove. Satisfactory teaches it with the first objective (dismantle your drop pod).

10. **The manifold as the only layout.** A row of towers behind a wall fed by one belt with a splitter per tower is exactly a manifold. Teach that one shape in the first day (a ghost outline when a belt runs past a tower input), and the warm-up delay (last tower fills last) becomes a readable dusk tension rather than a bug.

### Leave

- **Infinite nodes and infinite space.** Satisfactory removes scarcity of ore and land and makes power the budget. Hollowtide has no power system and six nights, so keep finite nodes as the pressure (decisions log) and do not add power. Two budgets in a jam is one too many.
- **Belt tiers, lifts, smart splitters, floors.** Mk.1 belt, straight, corner, one splitter. The decisions log already says this. Sorting mixed belts is a 20-hour skill, not a 20-minute one; Hollowtide avoids it by having one item per belt line.
- **Byproducts.** The oil step is where both Factorio and Satisfactory lose players (Millard 11:43). One refining step with no leftovers, as decided.
- **Overclocking, power shards, the AWESOME Shop, coupons.** Second-ten-hours systems.
- **First-person building.** Lychee's point is that first person slows building tenfold and the game had to shrink building counts to compensate. Hollowtide is top-down, so it can afford more placements per minute, which suits a jam where a night comes every few minutes.
- **No-lose safety.** Satisfactory's calm comes from buildings never being at risk. Hollowtide is the opposite on purpose (the Hearthfire goes out, workers die). Keep the calm in the DAY only: nothing attacks by day, so the factory half stays the relaxing half, and the night is where loss lives.

### One line

Satisfactory's lesson for the day half is the ladder: hand, then a dumb helper, then a belt, each unlocked by delivering a short visible parts list to one building, with clean dividing numbers on every machine, honest belts that stop when full, and rebuilding always free.

## Sources

- Wiki pages read 2026-11-03: Milestones, Resource node, Conveyor Belt, Space Elevator, Hard Drive, AWESOME Sink, Clock speed, Power, Smart Splitter, Tutorial, main page. https://satisfactory.wiki.gg
- Steam page https://store.steampowered.com/app/526870/Satisfactory/
- Adam Millard, The Architect of Games, "How Satisfactory Makes Work Fun", 2020-06-12, https://www.youtube.com/watch?v=pO9HPW5uqBg
- camwing, "How Satisfactory Hacks Your Brain", 2024-05-17, https://www.youtube.com/watch?v=arFtIiUBga4
- Lychee Game Labs, "Why Satisfactory Is So Addictive", 2020-01-17, https://www.youtube.com/watch?v=PV_wlU4drnM
- TotalXclipse, "Beginners Guide To Factory Logistics Systems in Satisfactory 1.0", 2024-09-26, https://www.youtube.com/watch?v=YCLevySglH4
- Not ingested: Waylock, "Satisfactory: Anatomy of the Perfect Brain Trap" (Russian audio, no English auto track available).
