# Brief: the build AFTER the one in progress (25 Nov). His words: last entry of docs/DESIGN.md

Nothing here may disturb BRIEF-upgrades sections 1, 2, 5. Start values, the calculator confirms or corrects (well built base about 0.85 on the tight nights). One commit per rule, its test first. No replays as proof. No push, no AI attribution.

## A. feed-the-towers-core (Opus), after the current build is ordered
1. Read and answer first: (a) can mine speed split by node kind (stone 6 to 4 s an item, iron coal copper as today)? (b) does a building tier already scale the speed of extractors and refiners, life, hopperMax, outputCap, fire share? (c) can a price be under one item a tile (a quarter of a plank), and is it paid, refunded and drawn right on 1, 3 and 4 tiles? If not, the cheapest honest rule. Short answer to the lead and map; add only what is missing.
2. Rule: an upgrade changes speed, stock, life; never a recipe.
3. Belt tiers, upgraded in place by dragging over a belt as walls do (extend the walls' way, do not write a second one). Junction, overflow, gate, filter, bridge follow the belt they sit on: you choose a tier per piece or the line's tier. Design note first (docs/why, five lines, what it costs), to the lead; code after shift-audit's yes. Items on the belt stay during the upgrade; burning, winter's 0.7 and save keep working. If it costs too much for this build, say so: 1 and 2 ship first. The depot's note goes with it: one belt change, not two.

## B. feed-the-towers-map (Sonnet), rows, after A and its own section 2
1. Stone mine: 4 s an item, limit 5 at fire level 2 and 8 at level 3 (replaces 4 and 8).
2. Lumber camp, mine: plank, stone, iron steps, speed x1.25, 1.5, 2 of plain; life as the towers' ladder (1.25, 2, as stone).
3. Sawmill, mason, combiner: the same speed steps; stone step a tenth from fire; stock inside 10 then 15, 20, 30 (hopperMax and outputCap in proportion).
4. Belts: plank life 60 (from 40), burns half as fast, a quarter plank a tile; stone no burning, life 100, a quarter block; iron no burning, speed 2.5 to 3.5 (about cancels winter's 0.7), a quarter iron.
5. All prices follow the price rule and enter docs/briefs/RESULT-prices.md for his yes.

## C. feed-the-towers-pages (Sonnet), the calculator (content/economy.py, economy_time.py), once map has landed section 2 of BRIEF-upgrades
Upgrade level for buildings as for towers; a payback line for each economy upgrade and each new camp or mine (price over what it adds per night, aim 2 to 3 nights, flag under 1 and over 4); two written plans night by night, perfect and sloppy (two plain towers where one upgrade would do, fewer mine upgrades), each with a fixed wall length, scored against 0.85 for wood and stone; stone need counts walls (4 blocks a tile), tower and building upgrades, fire, belts, arrows; belt price and speed with season feed deliver. Every number from the rows. Rough need to compare with: 600 to 700 blocks plus 500 to 700 stone for arrows; 70 a minute on night 5, 105 on 7, 140 on 9. Result in docs/briefs/RESULT-economy.md.

## D. feed-the-towers-art (Opus, his yes for art), may start now
Plank, stone, iron look for the belt and its pieces (junction, overflow, gate, filter, bridge), readable at a glance from the play camera, with items on it and in winter. Cheapest first: material and colour on the existing model; a shape change only where that is not readable. Pictures on card belt-looks: a straight, a corner, a junction of each, side by side. No look rows, no content, no build yet.

## Then
One build, 1 to 4, after the current one. If belts are late, 1 to 3 first and he is told.

## C0. feed-the-towers-pages (Sonnet), may start now, before C: the calculator reads everything
His words: "make sure that the calculator gets values from the source of truth and not what we give here. So that if we change a number, the calculator still nails it". content/economy.py and content/economy_time.py only (map uses them today for its tuning and does not edit them: same options, same output for the same rows; keep a before and after of his 18:23 base as the proof nothing moved, and explain any line that does).
1. Go through both files once: list every game number typed in, or a default that hides a missing row. Each becomes a read of the file the game loads (buildings, enemies, items, nodes, seasons, limits, map with waves). A missing row or field is an error naming it, except a field whose absence means something to the rules: then mirror the rule's own reading and cite it.
2. Formulas of the rules (damage, armour, burn, regrowth): say which sim file each mirrors. A drift test in sim-tests: a short sim case against the calculator's figure for the same case (damage with armour and the floor, regrowth of a rock, a mine's stone a minute, belt speed with season). Run through make or with-lock, his game closed.
3. A content check: change one row in a copy (mine secondsPerItem) and the stone tables move with no edit to the calculator; and a check that finds game numbers typed in the calculator if one can be written without false alarms.
4. --set stays the only way to try a number. The two plans of C go in their own data file: what is built and upgraded on which night, wall length, no game number.

## Answers to A1 (feed-the-towers-core, 25 Nov, by reading the rules; no code)
(a) Mine speed by node kind: already there. nodes.json gives each node kind its own "secondsPerItem" (quarry 6 today); the mine reads the node's before its own row. Map writes quarry 4; iron, coal, copper stay 6. No rules change.
(b) What a tier scales today: life on any building ("hp" or "hpScale"); fire by material on any building (a stone or iron step does not burn; a breath does its stone share). Damage, rate, range ("damageScale", "rateScale", "rangeScale") and stock ("stockScale", rules 119) on towers only. Not yet: an extractor's or refiner's speed, hopperMax, outputCap. Those three come as core's next job, after fight's rock rule.
(c) A price under one item a tile (a quarter plank): already right. The belt keeps a running credit per item: 4 tiles cost exactly 1; 1 tile charges 1 and keeps 0.75 credit, so the next 3 are free; taking tiles down gives a whole item back each time the credit reaches 1. Belt tiers reuse it as it is. The screens' price label is not checked by core.
