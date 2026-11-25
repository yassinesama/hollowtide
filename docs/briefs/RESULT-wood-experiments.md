# Result: wood experiments (feed-the-towers-map, 25 Nov 2026)

Numbers only. Nothing ships, nothing under content/, sim/ or unity/ changed. Every run replays Yassine's recorded game (~/Library/Logs/hollowtide/runs/2026-11-25-161916-abbey.jsonl) from the dusk 5 snapshot (tick 23506) to dawn 9, on a copy of the recording's content with one change in json rows. Where a table says "fell", the fire went out in that night and the run stopped there.

How to read the columns. Strong monsters are husk, golem, shield husk, ram carrier, catapult and all the giants. Dry tower events are a tower that was empty with a monster in range (the game raises at most one per 3 seconds per tower). Ammunition wood fired is shots divided by shots per wood, the number every table uses (the stock change version is higher because it also counts the wood that sat inside towers that were destroyed: the gap is about 11 wood per tower lost in every run, 91 for 6 lost in A and 296 for 26 lost in B3). Wood made is what the lumber camps produced in the run.

The pile never feeds a tower. In every run the pile is spent only on building (about 469 wood from dusk 5); ammunition reaches the towers only along the belts from the lumber camps, and wood on its way to the fire joins the pile. So a shortage shows as dry towers while the pile stays full, never as an empty pile.

## A. No change (the reference)

| Run | Fire at dawn 9 | Night the fire fell | First night fire was hit | Towers lost (nights 5 to 8) | Ballista shots | Closest strong monster (kind, tiles, night) | Pile at dawn 9 | Dry tower events | Refused orders (towers by kind) | Ammunition wood fired | Wood made |
|---|---:|---|---|---:|---:|---|---:|---:|---|---:|---:|
| A (first run) | 500 | held | never | 6 | 250 | rift_ox 37.2 (night 6) | 1,940 | 10 | 0 | 2,081 | 4,580 |
| A (second run) | 500 | held | never | 6 | 250 | rift_ox 37.2 (night 6) | 1,940 | 10 | 0 | 2,081 | 4,580 |

Answers: the replay reproduces STATE-balance (250 ballista shots, 6 towers lost, fire 500, 1,940 wood at dawn 9). The two runs are identical, line for line, with the final version of the probe (diff of the two logs is empty). Wood book: 4,580 made, 59 more taken off the belts, leftover 12 wood unexplained (0.3 percent).

Not measured: wood carried in the hero's hands, and wood in transit inside other buildings than towers and makers.

Who shoots in daylight: the arrow towers (213, 278 and 278 shots on days 6, 7 and 8, against 2 to 7 for the ballistas and 7 to 16 for the volley towers). Their targets are the small monsters that are still out at day (runners 193 to 231 per day, bone archers about 30, plus bats, kites, drakelings and exploders). That is why every day shows some fired wood (75 to 102) and some wood going to the towers.

## B. Monster life x1.5, x2, x3 from night 5

| Run | Fire at dawn 9 | Night the fire fell | First night fire was hit | Towers lost (nights 5 to 8) | Ballista shots | Closest strong monster (kind, tiles, night) | Pile at dawn 9 | Dry tower events | Refused orders (towers by kind) | Ammunition wood fired | Wood made |
|---|---:|---|---|---:|---:|---|---:|---:|---|---:|---:|
| x1 (A) | 500 | held | never | 6 | 250 | rift_ox 37.2 (night 6) | 1,940 | 10 | 0 | 2,081 | 4,580 |
| x1.5 | 500 | held | never | 11 | 395 | rift_ox 36.4 (night 6) | 1,824 | 109 | 0 | 2,520 | 4,627 |
| x2 | 500 | held | never | 17 | 571 | rift_ox 36.4 (night 6) | 1,748 | 334 | 2 | 2,816 | 4,601 |
| x3 | 0 (fell night 8) | night 8 | 8 | 26 | 805 | ember_drake 32.1 (night 8) | 1,503 (at the fall) | 804 | 3 | 3,083 | 4,476 |

Answers: x1.5 and x2 are held by this base but at a cost (towers lost go from 6 to 11 and 17, dry events from 10 to 109 and 334, ballista shots from 250 to 395 and 571). x3 breaks it in night 8: 13 towers lost that night, 119 monsters alive when the fire fell, an ember drake came to 32 tiles of the fire. The wood pile never runs short before the fire falls (lowest pile at any dawn 379, and 1,503 wood sat unused when the fire fell in x3). What runs short is ammunition inside the towers: wood in towers fell from 1,235 to 1,003 (A), 661 (x1.5), 447 (x2), 224 (x3).

Already alive at dusk 5: no monster at all, so "from night 5" is exact, every monster of night 5 and later has the new life. The life rows changed are all enemy kinds (bosses too).

Not measured: the day 9 night and the necromancer, a fire that is hit and survives (it was never hit in any run that held), what happens after the retry.

**B2 night by night**

Run B2: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 1 | husk:44.0 | 1262 / 146 / 71 | 15 | 0 | 0 | 383 | no day (run starts at dusk) | 705 / 308 / 210 / 505 |
| 6 | 500 (500) | 2 | husk:42.0 rift_ox:36.4 | 1577 / 191 / 111 | 18 | 0 | 0 | 877 | 822 / 358 / 0 / 116 | 714 / 294 / 152 / 640 |
| 7 | 500 (500) | 4 | husk:39.4 ember_drake:37.5 shield_husk:37.4 | 1312 / 209 / 127 | 58 | 0 | 0 | 1,435 | 715 / 312 / 0 / 153 | 606 / 246 / 0 / 563 |
| 8 | 500 (500) | 10 | husk:37.3 rift_mother:42.0 ember_drake:37.5 shield_husk:37.5 | 1575 / 283 / 216 | 243 | 2 | 0 | 1,748 | 536 / 236 / 0 / 135 | 503 / 178 / 101 / 703 |

Wood book for the whole run: made 4,601, leftover (unexplained) -17.

**B3 night by night**

Run B3: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 1 | husk:41.6 | 1591 / 190 / 104 | 32 | 0 | 0 | 379 | no day (run starts at dusk) | 726 / 304 / 210 / 643 |
| 6 | 500 (500) | 4 | husk:38.8 rift_ox:36.4 | 1902 / 262 / 180 | 107 | 0 | 0 | 842 | 815 / 353 / 0 / 165 | 757 / 268 / 152 / 795 |
| 7 | 500 (500) | 8 | husk:36.3 ember_drake:37.5 shield_husk:37.4 | 1361 / 236 / 218 | 284 | 0 | 0 | 1,380 | 716 / 297 / 0 / 183 | 675 / 241 / 0 / 608 |
| 8 | 0 (0) | 13 | husk:37.4 rift_mother:37.5 ember_drake:32.1 shield_husk:37.1 | 1357 / 125 / 204 | 381 | 3 | 119 | fell | 526 / 164 / 0 / 140 | 261 / 60 / 101 / 549 |

Wood book for the whole run: made 4,476, leftover (unexplained) -11.

## C. Armour
How the wood against stone damage works, in three lines:
1. The numbers sit in buildings.json, ballista_mast, feeds: wood has damage 70, stone_arrow has damage 190, both physical with effect pierce, 6 shots per item.
2. A hit is the feed's damage times the building's "vs" multiplier for the monster's class (ballista: armoured 2, giant 1.5, swarm 0.7), read in sim/Core/World.Towers.cs line 593 (a feed may carry its own "vs", as iron_arrow does). The ox is a giant: 70 x 1.5 = 105 from wood, 190 x 1.5 = 285 from stone.
3. The enemy field "armor" (enemies.json, 0 on every row) is taken off physical hits (World.Towers.cs line 597) but not off a feed whose effect is "pierce" (sim/Game/Content.cs line 1136), and both ballista feeds are pierce. So armour can never touch a ballista bolt, only arrow and volley towers, whose hits are 4 and 5 or less.

So armour as a number is useless against the ballista, and the wood only toughness had to come from a smaller "vs" on the wood feed. What was played, on the armoured monsters of night 4 and later (husk and golem, the only armoured kinds in the waves):
- armour only: husk and golem armor 100 (C1) and 135 (C4). Arrow and volley towers cannot hurt them any more, the ballista is untouched.
- vs only (C6): ballista wood feed with vs armoured 0.5 instead of 2, so a wood bolt does 35 to a husk instead of 140. Stone is not touched by this.
- both (C7): the vs change plus armor 100.
- stone: the ballista wood row is replaced by the whole stone_arrow row (damage 190, stoneBolt, same effect and vs), so his 15 ballistas fire stone's numbers. This prices what stone does, not what it costs to get it (no mason, no combiner, no belts for it).

| Run | Fire at dawn 9 | Night the fire fell | First night fire was hit | Towers lost (nights 5 to 8) | Ballista shots | Closest strong monster (kind, tiles, night) | Pile at dawn 9 | Dry tower events | Refused orders (towers by kind) | Ammunition wood fired | Wood made |
|---|---:|---|---|---:|---:|---|---:|---:|---|---:|---:|
| wood, today's armour (control) | 500 | held | never | 6 | 250 | rift_ox 37.2 (night 6) | 1,940 | 10 | 0 | 2,081 | 4,580 |
| stone, today's armour (control) | 500 | held | never | 6 | 218 | shield_husk 38.5 (night 8) | 1,979 | 10 | 0 | 1,939 | 4,572 |
| wood, armor 100 | 500 | held | never | 6 | 271 | rift_ox 37.2 (night 6) | 2,029 | 12 | 0 | 1,916 | 4,576 |
| wood, armor 135 | 500 | held | never | 6 | 271 | rift_ox 37.2 (night 6) | 2,029 | 12 | 0 | 1,916 | 4,576 |
| wood, vs armoured 0.5 | 500 | held | never | 6 | 257 | rift_ox 37.2 (night 6) | 1,918 | 10 | 0 | 2,137 | 4,581 |
| wood, vs 0.5 and armor 100 | 500 | held | never | 6 | 316 | husk 36.8 (night 8) | 2,013 | 16 | 0 | 1,959 | 4,598 |
| stone, armor 100 | 500 | held | never | 6 | 219 | shield_husk 38.7 (night 8) | 2,096 | 10 | 0 | 1,779 | 4,572 |
| stone, armor 135 | 500 | held | never | 6 | 219 | shield_husk 38.7 (night 8) | 2,096 | 10 | 0 | 1,779 | 4,572 |

Answers: nothing here threatens the fire. Even with a wood bolt cut to a quarter against armoured monsters (C6, C7) the base loses the same 6 towers and holds, and stone is worth only a little: against the same armour the ballistas fire 271 wood shots (C1) or 219 stone shots (C2), 316 against 219 with the full armour (C7 against C2), and 250 against 218 with today's armour (A against C3), about a fifth to a third fewer. The armoured monsters die 37 to 49 tiles from the fire in every run, far beyond the ballista range of 10, because the arrow and volley towers further out and the ballistas on the road do the work. C1 equals C4 and C2 equals C5 to the tick: past a few points of armour the arrow and volley towers are already at zero, and the ballista ignores armour.

Not measured: the cost of making stone, bosses with armour (the giants take no armour in these runs), armour on shield husks (none come before night 9).


## D. Prices of arrow, volley and ballista towers x2 and x3 (wood and planks), from tick 0
Reference check first: a run at today's prices from tick 0 (D0) reaches tick 23506 with exactly his towers (24 arrow, 15 ballista, 19 volley), fire 500, 361 kills as in his save, and 286 wood against his 285. At dawn 9 it has 1,943 wood (his run 1,940), 6 towers lost, 29 arrow, 15 ballista, 19 volley, dawn 40 ticks later than the save. So the replay from tick 0 is a good copy. His orders do not adapt to a refused one: a refused tower order is simply lost, and later orders that build on it (belts, feeding, target rules, a rebuild) fail too, which is why refused orders are far more than refused towers.

Refused tower orders: x2 arrow 14, volley 7, ballista 4 (25); x3 arrow 18, volley 12, ballista 6 (36). Other refused orders are counted in the first table (Remove 2 is refused at today's prices too). Rows below start at tick 0, so their shots, dry events and ammunition cover the whole run, not only dusk 5 to dawn 9.

| Run | Fire at dawn 9 | Night the fire fell | First night fire was hit | Towers lost (nights 5 to 8) | Ballista shots | Closest strong monster (kind, tiles, night) | Pile at dawn 9 | Dry tower events | Refused orders (towers by kind) | Ammunition wood fired | Wood made |
|---|---:|---|---|---:|---:|---|---:|---:|---|---:|---:|
| today's prices | 500 | held | never | 6 | 343 | rift_ox 37.6 (night 6) | 1,943 | 8 | 2 | 2,992 | 11,115 |
| prices x2 | 500 | held | never | 10 | 449 | rift_ox 36.5 (night 6) | 3,400 | 0 | 90 (volley 7, ballista 4, arrow 14) | 2,282 | 12,450 |
| prices x3 | 0 (fell night 8) | night 8 | 8 | 12 | 472 | shield_husk 14.6 (night 8) | 2,909 (at the fall) | 11 | 106 (arrow 18, volley 12, ballista 6) | 1,899 | 11,324 |

Towers standing at dusk 5 (his save has 58): D0 58, x2 37 (14 arrow, 11 ballista, 12 volley), x3 26 (10 arrow, 9 ballista, 7 volley); at the end x2 38 and x3 27 (11, 9, 7 when the fire fell). The pile at dusk 5 is 286, 65 and 166.

Answers: price alone does slow the pile of towers (58, 37, 26 at dusk 5) but not the wood: the pile ends at 1,943, 3,400 and 2,909, because the later orders are refused and the wood sits there. The smaller base at x2 still holds, with 10 towers lost instead of 6, one monster alive at dawn, and the day 8 cycle (dawn 8 to dawn 9) lasting 8,600 ticks against 4,310 at today's prices, because a night lasts until it is cleared. The x3 base falls in night 8 (13 towers lost over the run, shield husk to 14.6 tiles of the fire, 74 monsters alive).

Not measured: a player who reacts to a refused order and rebuilds in another place, the upgrade prices (left as they are), what the base would do with the wood that piles up.

**D0 night by night**

Run D0: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 0 | husk:49.6 | 832 / 76 / 31 | 8 | 0 | 0 | 389 | 891 / 465 / 621 / 93 | 683 / 305 / 210 / 320 |
| 6 | 500 (500) | 1 | husk:45.2 rift_ox:37.6 | 1102 / 104 / 49 | 0 | 0 | 0 | 984 | 824 / 360 / 0 / 74 | 687 / 393 / 152 / 427 |
| 7 | 500 (500) | 2 | husk:45.2 ember_drake:40.7 shield_husk:37.9 | 1116 / 124 / 58 | 0 | 0 | 0 | 1,560 | 713 / 319 / 0 / 99 | 577 / 257 / 0 / 444 |
| 8 | 500 (500) | 3 | husk:42.8 rift_mother:46.5 ember_drake:38.5 shield_husk:37.8 | 1495 / 188 / 97 | 0 | 0 | 0 | 1,943 | 536 / 245 / 0 / 103 | 547 / 239 / 101 / 608 |

Wood book for the whole run: made 11,115, leftover (unexplained) -159.

**D2 night by night**

Run D2: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 0 | husk:45.7 | 616 / 87 / 47 | 0 | 0 | 0 | 463 | 901 / 500 / 1241 / 77 | 714 / 386 / 0 / 257 |
| 6 | 500 (500) | 3 | husk:43.8 rift_ox:36.5 | 707 / 120 / 81 | 0 | 1 | 0 | 1,331 | 835 / 593 / 70 / 63 | 722 / 413 / 62 / 309 |
| 7 | 500 (500) | 1 | husk:41.9 ember_drake:37.5 shield_husk:37.9 | 595 / 134 / 88 | 0 | 0 | 0 | 2,127 | 708 / 420 / 0 / 66 | 585 / 376 / 0 / 280 |
| 8 | 500 (500) | 6 | husk:36.9 rift_mother:42.5 ember_drake:37.5 shield_husk:37.5 | 859 / 194 / 130 | 0 | 5 | 1 | 3,400 | 544 / 333 / 0 / 66 | 1575 / 1053 / 113 / 405 |

Wood book for the whole run: made 12,450, leftover (unexplained) -60.

**D3 night by night**

Run D3: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 1 | husk:43.4 | 455 / 71 / 55 | 0 | 0 | 0 | 668 | 892 / 564 / 1121 / 61 | 713 / 444 / 0 / 196 |
| 6 | 500 (500) | 3 | husk:39.4 rift_ox:36.5 | 656 / 92 / 80 | 0 | 1 | 0 | 1,584 | 828 / 623 / 130 / 51 | 755 / 431 / 2 / 278 |
| 7 | 500 (500) | 2 | husk:37.2 ember_drake:37.5 shield_husk:37.4 | 685 / 80 / 119 | 0 | 0 | 0 | 2,409 | 683 / 448 / 0 / 64 | 634 / 377 / 0 / 288 |
| 8 | 0 (0) | 6 | husk:34.7 rift_mother:37.7 ember_drake:37.1 shield_husk:14.6 | 658 / 92 / 124 | 11 | 3 | 74 | fell | 468 / 296 / 0 / 63 | 472 / 275 / 70 / 286 |

Wood book for the whole run: made 11,324, leftover (unexplained) -63.

## E. Feeding: life x2 with 6 and 2 bolts per wood, and a third of today's shots per wood on all three towers
- E6: life x2, ballista 6 bolts per wood (today). It is B2 again and matches it: the logs are identical apart from the label.
- E2: life x2, ballista 2 bolts per wood.
- E3: life x2, ballista 2 bolts (a third of 6), arrow tower 1 shot per wood (a third of 3), volley tower 1 shot per wood (2 is not divisible by 3, so it is halved, the nearest whole number). Towers start with the same number of shots loaded as in the save, so the wood in towers at the start (3,380 in E3) is that same shot count counted at one shot per wood.

| Run | Fire at dawn 9 | Night the fire fell | First night fire was hit | Towers lost (nights 5 to 8) | Ballista shots | Closest strong monster (kind, tiles, night) | Pile at dawn 9 | Dry tower events | Refused orders (towers by kind) | Ammunition wood fired | Wood made |
|---|---:|---|---|---:|---:|---|---:|---:|---|---:|---:|
| x2, 6 bolts (= B2) | 500 | held | never | 17 | 571 | rift_ox 36.4 (night 6) | 1,748 | 334 | 2 | 2,816 | 4,601 |
| x2, ballista 2 bolts | 500 | held | never | 17 | 580 | rift_ox 36.4 (night 6) | 1,741 | 399 | 1 | 2,929 | 4,621 |
| x2, ballista 2, arrow 1, volley 1 | 0 (fell night 8) | night 8 | 8 | 20 | 669 | husk 36.3 (night 7) | 1,417 (at the fall) | 1202 | 1 | 5,274 | 4,458 |

Answers: the ballista row alone shows no bill: 2 bolts per wood changes ballista shots 571 to 580, towers lost stay 17, the fire holds, ammunition fired goes from 2,816 to 2,929 wood. Putting all three towers at a third (E3) does turn ammunition into a real bill: 5,274 wood fired (almost twice), dry events 1,202, 20 towers lost in the nights (21 in all), and the fire falls in night 8 with 1,417 wood unused in the pile. So wood becomes a constraint, but as ammunition carried by belts, not as a price in the pile; the belts cannot move that much, the arrow towers go dry (they fire 4,276 shots against 6,789 in B2) and the base fails with wood to spare.

Not measured: a player who adds lumber camps or belts to answer the bill (all orders are his recorded ones), the hero feeding towers by hand.


## Wood books
Every run's ledger is in its log (tmp/wood-experiments/logs/<run>.log, lines starting LEDGER). Wood made equals wood that reached the pile, the towers and the sawmill plus the change on belts and in buildings, with an unexplained leftover of 8 to 17 wood per 4,500 made in the dusk 5 runs and 60 to 160 in the tick 0 runs (D0 159, D2 60, D3 63; 1.4 percent at most). The cause of the leftover is not found: it is small and always the same sign (more wood arrives than the camps are counted to make). I did not trust a number to better than that.

## Night by night

**A1**

Run A1: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 0 | husk:49.5 | 836 / 72 / 32 | 10 | 0 | 0 | 380 | no day (run starts at dusk) | 684 / 305 / 210 / 320 |
| 6 | 500 (500) | 1 | husk:45.1 rift_ox:37.2 | 1116 / 107 / 49 | 0 | 0 | 0 | 971 | 816 / 360 / 0 / 75 | 697 / 389 / 152 / 434 |
| 7 | 500 (500) | 2 | husk:45.2 ember_drake:40.7 shield_husk:37.9 | 1133 / 125 / 61 | 0 | 0 | 0 | 1,548 | 711 / 315 / 0 / 99 | 576 / 262 / 0 / 450 |
| 8 | 500 (500) | 3 | husk:42.8 rift_mother:46.5 ember_drake:37.7 shield_husk:37.7 | 1483 / 182 / 95 | 0 | 0 | 0 | 1,940 | 549 / 249 / 0 / 102 | 547 / 243 / 100 / 601 |

Wood book for the whole run: made 4,580, leftover (unexplained) -12.

**B15**

Run B15: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 0 | husk:45.6 | 1029 / 105 / 46 | 12 | 0 | 0 | 379 | no day (run starts at dusk) | 691 / 304 / 210 / 403 |
| 6 | 500 (500) | 3 | husk:42.9 rift_ox:36.4 | 1416 / 160 / 80 | 0 | 0 | 0 | 882 | 816 / 359 / 0 / 104 | 715 / 302 / 152 / 565 |
| 7 | 500 (500) | 3 | husk:42.9 ember_drake:38.2 shield_husk:37.9 | 1325 / 170 / 90 | 0 | 0 | 0 | 1,460 | 714 / 314 / 0 / 127 | 587 / 264 / 0 / 542 |
| 8 | 500 (500) | 5 | husk:37.6 rift_mother:44.2 ember_drake:37.5 shield_husk:37.5 | 1483 / 253 / 153 | 97 | 0 | 0 | 1,824 | 538 / 250 / 0 / 133 | 566 / 215 / 101 / 646 |

Wood book for the whole run: made 4,627, leftover (unexplained) -8.

**C6**

Run C6: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 0 | husk:46.9 | 876 / 75 / 32 | 10 | 0 | 0 | 380 | no day (run starts at dusk) | 684 / 305 / 210 / 335 |
| 6 | 500 (500) | 1 | husk:44.0 rift_ox:37.2 | 1150 / 107 / 51 | 0 | 0 | 0 | 958 | 816 / 360 / 0 / 75 | 697 / 376 / 152 / 445 |
| 7 | 500 (500) | 2 | husk:43.9 ember_drake:40.7 shield_husk:37.9 | 1170 / 125 / 62 | 0 | 0 | 0 | 1,528 | 714 / 315 / 0 / 99 | 582 / 255 / 0 / 463 |
| 8 | 500 (500) | 3 | husk:41.0 rift_mother:46.6 ember_drake:37.5 shield_husk:37.8 | 1521 / 188 / 99 | 0 | 0 | 0 | 1,918 | 541 / 249 / 0 / 102 | 547 / 241 / 100 / 618 |

Wood book for the whole run: made 4,581, leftover (unexplained) -11.

**C2**

Run C2: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 0 | husk:46.3 | 708 / 69 / 33 | 10 | 0 | 0 | 380 | no day (run starts at dusk) | 684 / 305 / 210 / 276 |
| 6 | 500 (500) | 1 | husk:45.6 rift_ox:41.3 | 890 / 79 / 42 | 0 | 0 | 0 | 1,014 | 816 / 390 / 0 / 75 | 693 / 402 / 152 / 343 |
| 7 | 500 (500) | 2 | husk:45.5 ember_drake:42.0 shield_husk:39.3 | 982 / 96 / 52 | 0 | 0 | 0 | 1,672 | 709 / 317 / 0 / 100 | 575 / 341 / 0 / 384 |
| 8 | 500 (500) | 3 | husk:45.0 rift_mother:48.7 ember_drake:40.1 shield_husk:38.7 | 1233 / 151 / 79 | 0 | 0 | 0 | 2,096 | 542 / 250 / 0 / 101 | 553 / 274 / 100 / 500 |

Wood book for the whole run: made 4,572, leftover (unexplained) -8.

**E2**

Run E2: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 1 | husk:44.0 | 1266 / 144 / 71 | 15 | 0 | 0 | 378 | no day (run starts at dusk) | 705 / 303 / 210 / 529 |
| 6 | 500 (500) | 2 | husk:42.0 rift_ox:36.4 | 1559 / 188 / 113 | 28 | 0 | 0 | 873 | 816 / 358 / 0 / 119 | 722 / 295 / 152 / 670 |
| 7 | 500 (500) | 4 | husk:37.5 ember_drake:37.5 shield_husk:37.4 | 1269 / 200 / 128 | 73 | 0 | 0 | 1,431 | 718 / 311 / 0 / 155 | 613 / 247 / 0 / 587 |
| 8 | 500 (500) | 10 | husk:37.3 rift_mother:41.8 ember_drake:37.5 shield_husk:37.5 | 1442 / 275 / 221 | 283 | 1 | 0 | 1,741 | 534 / 236 / 0 / 139 | 513 / 175 / 101 / 729 |

Wood book for the whole run: made 4,621, leftover (unexplained) -15.

**E3**

Run E3: night by night

| Night | Fire at dawn (lowest in night) | Towers lost | Closest of each strong kind (tiles) | Shots arrow / volley / ballista | Dry events | Refused | Monsters alive at dawn | Pile at dawn | Day before: made / to pile / built / fired | Night: made / to pile / built / fired |
|---|---|---:|---|---|---:|---:|---:|---:|---|---|
| 5 | 500 (500) | 1 | husk:43.9 | 1198 / 144 / 71 | 29 | 0 | 0 | 357 | no day (run starts at dusk) | 705 / 282 / 210 / 1378 |
| 6 | 500 (500) | 3 | husk:40.6 rift_ox:36.4 | 1001 / 201 / 132 | 208 | 1 | 0 | 838 | 816 / 351 / 0 / 317 | 741 / 268 / 132 / 1268 |
| 7 | 500 (500) | 6 | husk:36.3 ember_drake:37.5 shield_husk:37.4 | 639 / 189 / 176 | 405 | 0 | 0 | 1,341 | 716 / 287 / 0 / 246 | 663 / 216 / 0 / 916 |
| 8 | 0 (0) | 10 | husk:37.2 rift_mother:37.5 ember_drake:37.5 shield_husk:37.1 | 759 / 52 / 199 | 560 | 0 | 105 | fell | 532 / 143 / 0 / 239 | 285 / 34 / 101 / 910 |

Wood book for the whole run: made 4,458, leftover (unexplained) -13.


## Lead's check (feed-the-towers-lead, 25 Nov)

Read against the logs: the end of every run and the A, C and D0 figures match. Three sentences above are wrong or too wide:

- C says shield husks do not come before night 9. They do: A1 and C1 log a shield husk 37.9 tiles from the fire on night 7. Their armour was not changed, so shielded monsters were not tested.
- C says the arrow and volley towers do the killing of armoured monsters. With armour 100 they do no damage to them (World.Towers.cs line 597), and C1 still holds, so the ballistas along the road kill the husks. The distance of 37 to 49 tiles is to the fire, the ballistas stand out there: their range of 10 says nothing about it.
- C changed husks and golems only. The ox and the other giants, where stone's 285 against wood's 105 was seen, kept full wood damage. So C does not say what stone is worth against a giant.

The line that the pile never feeds a tower is about his belts in this game, not a rule: the hero can carry from the pile by hand.
