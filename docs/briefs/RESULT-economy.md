# Result: economy calculator, part 1 (feed-the-towers-pages, 25 Nov 2026)

## How to read it

- Two calculators, both plain Python on the content rows, no game run. content/economy.py counts wood (and stone): what a kill costs, what a night needs against what the camps make. content/economy_time.py adds a clock: when each monster reaches the towers, and whether the towers keep up second by second.
- The clock gives three numbers per night. Each is a share: below 1.0 the base copes, 1.0 or more it does not. Pay: wood needed over wood made (0.45 means the night eats 45 percent of what the camps cut). Kill: in the hardest 20 seconds, monster life arriving over the life the towers can take off at full fire. Deliver: how close the hungriest tower kind comes to an empty stock (1.0 is the second its last shot goes; above 1.0 counts the shots it wanted and could not fire).
- Read the "dry from second, for s" columns as the story of a night: 90, 85 means the arrow towers ran out 90 seconds into the night and stayed short for 85 seconds in all.
- Every table says in one line under it what it shows. "Where the model is weak" in the Clock section lists what it gets wrong on purpose (every tower sees every monster, one target per shot).
- Rebuild any table: the command is written above it. Use an exported content folder (--content unity/build/content-export/content-<commit>), never the live content/ while map is editing it.


Numbers only, nothing in the game changed. The calculator is content/economy.py: every number comes from the content rows; the few rules that live only in sim/ are listed at the end with their file and line. It reads no map positions; from the abbey map file it reads only the waves, the moons and the trees' purity.

Run it from the repo root:

- `python3 -I content/economy.py` the four tables on today's rows
- `python3 -I content/economy.py --content unity/build/content-export/content-b41e48cf` the rows of run A
- `python3 -I content/economy.py --set buildings.ballista_mast.feeds.wood.shotsPerItem=1` a what-if on any row (repeat --set)
- `python3 -I content/economy.py --base arrow_tower=29,volley_tower=19,ballista_mast=15,camps=7,unloaders=0,belts=0` table 4 for another base
- `python3 -I content/economy.py --content unity/build/content-export/content-b41e48cf --check --tech green_shoots,sharp_saws,quick_belts,long_sight` the three checks
- other knobs: `--fire 1,1,2,...` (fire level per night), `--trees 6` (trees in a camp's reach), `--tech`, `--tier`, `--tail 10` (seconds a night lasts after its last group), `--share`, `--nights 5-8`

Two numbers are not rows and are guesses the reader can change: the trees in a camp's reach (default 6) and how long a night lasts once its last group is out (default 10 s, which gives 70 s for nights 2 to 7 and 90 s for night 8; run A's nights lasted 70, 70, 70 and 85 s). The fire level per night is assumed: 1 on nights 1 and 2, 2 on nights 3 to 8, 3 from night 9 (his save was at level 2 with 7 camps at dusk 5).

## The checks (content b41e48cf, his base: 29 arrow, 19 volley, 15 ballista)

### Check 1: run A's shots give A's ammunition wood

| Tower | shots in A (dusk 5 to dawn 9) | shots per wood (row) | wood |
|---|---|---|---|
| Arrow tower | 5,337 | 3 | 1,779.0 |
| Ballista mast | 250 | 6 | 41.7 |
| Volley tower | 521 | 2 | 260.5 |

Total 2,081.2 wood against A's 2,081: a gap of +0.01 percent.

Plain words: the shots of run A, divided by the shots one wood gives in the rows, are A's ammunition wood to the wood. The calculator counts shots per wood the way the game does.

### Check 2: wood made by his camps, dusk 5 to dawn 9

His save at dusk 5 has 7 camps. Trees in each one's reach (work radius 8 plus the tree's own radius, not under the camp): 8, 7, 9, 7, 9, 11, 12; 20 trees are in reach of two camps or more. Regrowth multiplier at dusk 5 1.5 = autumn 0.75 x his tech 2 (green shoots).

| Phase | seconds | camps x row rate | predicted, no wait at a bare tree | predicted, as sim (waits for its second) | measured in A | predicted over measured | wood a second measured |
|---|---|---|---|---|---|---|---|
| day 5 dusk (autumn) | 30 | 210 | 210 | 204 | 203 | 1.005 | 6.77 |
| day 5 night (autumn) | 70 | 490 | 490 | 487 | 481 | 1.012 | 6.87 |
| day 6 day (autumn) | 120 | 840 | 840 | 836 | 816 | 1.025 | 6.80 |
| day 6 dusk (autumn) | 30 | 210 | 210 | 206 | 209 | 0.986 | 6.97 |
| day 6 night (autumn) | 70 | 490 | 490 | 481 | 488 | 0.986 | 6.97 |
| day 7 day (winter) | 110 | 770 | 751 | 749 | 711 | 1.053 | 6.46 |
| day 7 dusk (winter) | 30 | 210 | 184 | 183 | 172 | 1.064 | 5.73 |
| day 7 night (winter) | 70 | 490 | 420 | 395 | 404 | 0.978 | 5.77 |
| day 8 day (winter) | 100 | 700 | 534 | 535 | 549 | 0.974 | 5.49 |
| day 8 dusk (winter) | 30 | 210 | 147 | 139 | 149 | 0.933 | 4.97 |
| day 8 night (winter) | 85 | 595 | 423 | 382 | 398 | 0.960 | 4.68 |
| all | 745 | 5215 | 4699 | 4597 | 4580 | 1.004 | |

- nights 5 and 6 (with the day before when the run has it): predicted 2963, measured 2908.
- nights 7 and 8 (with the day before when the run has it): predicted 2383, measured 2383.

Why: 38 different trees feed his camps, holding 903 wood at dusk 5 (of 1520). What they grow back, all together, against what 7 camps cut:
- autumn: 14.25 wood a second grows back, the camps cut 7.
- winter: 4.75 wood a second grows back, the camps cut 7.

Table 3's pooled stand in (no positions: 5.4 trees a camp, the same start): 5215 wood against 4580 measured, +13.9 percent.

Plain words: the prediction comes from his 7 camps and the trees around them in his save, cut at the row's 1 wood a second, the trees growing back at the row's 0.25 a second times the season (autumn 0.75, winter 0.25) times his green shoots tech (x2). Nothing was fitted to the 4,580. It lands at 4,597, 0.4 percent off in total and within 7 percent on every phase. Nights 5 and 6 (with the day before) come 2 percent high, nights 7 and 8 exact.

Why 6 to 7 wood a second by day when a row says 1 a second: the row is per camp, and he has 7 camps, so the most is 7. In autumn the trees grow back faster than the camps cut, so the camps run almost flat out; the little that is missing (2 to 3 percent) is a camp waiting at a bare tree: when its tree has less than 1 wood left it looks for another only once a second (sim/Core/World.Belts.cs line 23 to 26) and cuts nothing meanwhile. In winter the season cuts regrowth to a quarter, so his 38 trees grow back 4.75 wood a second together, less than the 7 his camps cut; the trees empty, and by night 8 the camps cut what grows back: 4.68 measured against the 4.75 ceiling. The camps also crowd: two camps share one grove and three share another (20 of the 38 trees are in reach of two camps or more), so those groves empty first. That is why the simple stand in that table 3 uses (each camp with its own trees, no positions) comes out 14 percent too high on his base: it spreads the trees evenly. Table 3's "made" is therefore the best case for camps that each have their own trees; for a crowded base read check 2.

### Check 3: table 3 for nights 5 to 8 beside what A fired

Need counts the night's own monsters only here (A fired by day too: that column is beside it). His fire level 2, his tech.

| Night | ideal (night) | worst (night) | A fired at night | A over ideal | A over worst | ideal (day before) | A fired in that day |
|---|---|---|---|---|---|---|---|
| 5 | 45 | 651 | 320 | 7.16 | 0.49 | 9 | run starts at dusk |
| 6 | 58 | 948 | 434 | 7.52 | 0.46 | 8 | 75 |
| 7 | 59 | 1464 | 450 | 7.61 | 0.31 | 12 | 99 |
| 8 | 76 | 2219 | 601 | 7.96 | 0.27 | 13 | 102 |

Plain words: the ideal uses the cheapest tower for each monster, which on these rows is the ballista for everything (1 wood is 6 bolts of 70). A fired 7 to 8 times the ideal and a quarter to a half of the worst (arrow towers only). So real play sits between, much nearer the arrow tower end, because his base is mostly arrow towers and they did most of the killing. The ratio grows night by night (A over worst 0.49 down to 0.27) because the ballista share of the killing grows with the big monsters. For a wave designer: on b41e48cf rows, real wood is about 7.5 times the ideal.

## The four tables on run A's rows (content b41e48cf), no tech

### 1. Each tower and feed: wood eaten, how long its own stock lasts, damage per wood

Single target numbers: splash, cone, chain and pierce hurt more than one in a crowd, marked in the last column.

| Tower + feed | wood in one item | other things in one item | wood a minute at full fire | stock (shots) lasts, s | damage per wood vs archer | damage per wood vs armoured | damage per wood vs flyer | damage per wood vs giant | damage per wood vs sapper | damage per wood vs shielded | damage per wood vs siege | damage per wood vs swarm | area |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Arrow tower + wood | 1.00 |  | 30.0 | 67 | 24 | 12 | 24 | 12 | 24 | 3 | 12 | 12 | one |
| Arrow tower + stone arrow | 0.67 | 0.33 stone | 20.0 | 67 | 108 | 54 | 108 | 54 | 108 | 14 | 54 | 54 | one |
| Arrow tower + arrow bundle | 0.33 | 0.11 stone | 3.0 | 67 | 720 | 360 | 720 | 360 | 720 | 90 | 360 | 360 | one |
| Arrow tower + arrow | - | nothing makes it | 0 | 10 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | one |
| Arrow tower + iron arrow | 0.67 | 0.33 coal, 0.33 iron ore | 20.0 | 67 | 216 | 162 | 216 | 108 | 216 | 54 | 108 | 108 | pierce |
| Lightning tower + copper | 0.00 | 1.00 copper | 0 | 10 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | chain |
| Lightning tower + silver | 0.00 | 1.00 silver | 0 | 20 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | chain |
| Catapult + stone | 0.00 | 1.00 stone | 0 | 100 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | splash |
| Ballista mast + wood | 1.00 |  | 3.3 | 150 | 126 | 840 | 630 | 630 | 126 | 840 | 840 | 294 | pierce |
| Ballista mast + stone arrow | 0.67 | 0.33 stone | 2.2 | 150 | 513 | 3,420 | 2,565 | 2,565 | 513 | 3,420 | 3,420 | 1,197 | pierce |
| Ballista mast + arrow bundle | 0.33 | 0.11 stone | 0.3 | 150 | 3,420 | 22,800 | 17,100 | 17,100 | 3,420 | 22,800 | 22,800 | 7,980 | pierce |
| Ballista mast + iron arrow | 0.67 | 0.33 coal, 0.33 iron ore | 2.2 | 150 | 1,026 | 10,260 | 5,130 | 5,130 | 1,026 | 6,840 | 6,840 | 2,052 | pierce |
| Volley tower + wood | 1.00 |  | 12.0 | 100 | 10 | 5 | 10 | 5 | 15 | 5 | 10 | 15 | splash |
| Volley tower + stone arrow | 0.67 | 0.33 stone | 8.0 | 100 | 45 | 22 | 45 | 22 | 68 | 22 | 45 | 68 | splash |
| Volley tower + arrow bundle | 0.33 | 0.11 stone | 1.1 | 100 | 315 | 158 | 315 | 158 | 472 | 158 | 315 | 472 | splash |
| Volley tower + iron arrow | 0.67 | 0.33 coal, 0.33 iron ore | 8.0 | 100 | 90 | 68 | 90 | 45 | 135 | 45 | 90 | 135 | splash |

Damage per wood here is before armour (every row has armour 0 today) and before a monster's share from towers.

Plain words: on these rows the ballista is by far the best value: one wood gives 6 bolts of 70, so a wood is worth 840 damage on an armoured monster against 12 for the arrow tower. The arrow tower eats 30 wood a minute at full fire, the volley tower 12, the ballista 3.3. A tower's own store lasts 67 s (arrow), 100 s (volley) and 150 s (ballista) of full fire.

### 2. Each monster: wood per kill by each tower (its wood feed), and the cheapest

Life as the row says (no moon, no night growth). Whole shots, rounded up, divided by shots per wood.

| Monster | class | life | Arrow tower | Ballista mast | Volley tower | cheapest |
|---|---|---|---|---|---|---|
| Runner | swarm | 60 | 5.00 | 0.33 | 4.00 | Ballista mast |
| Bat | flyer | 40 | 1.67 | 0.17 | cannot | Ballista mast |
| Armoured husk | armoured | 300 | 25.00 | 0.50 | 60.00 | Ballista mast |
| Golem | armoured | 1200 | 100.00 | 1.50 | 240.00 | Ballista mast |
| Rift mother | giant | 900 | 75.00 | 1.50 | 180.00 | Ballista mast |
| Bone hound | giant | 2400 | 200.00 | 3.83 | 480.00 | Ballista mast |
| Rift ox | giant | 2000 | 166.67 | 3.33 | 400.00 | Ballista mast |
| Bone dragon | giant | 4800 | 400.00 | 7.67 | 960.00 | Ballista mast |
| Ember drake | giant | 1000 | 83.33 | 1.67 | 200.00 | Ballista mast |
| Skull colossus | giant | 7200 | 600.00 | 11.50 | 1,440 | Ballista mast |
| Necromancer | giant | 30000 | 25,000 | 476.33 | 60,000 | Ballista mast |
| Bone drakeling | flyer | 90 | 4.00 | 0.17 | cannot | Ballista mast |
| Carrion kite | flyer | 180 | 7.67 | 0.33 | cannot | Ballista mast |
| Mire eel | swarm | 120 | 10.00 | 0.50 | 8.00 | Ballista mast |
| Drowned | swarm | 280 | 23.33 | 1.00 | 19.00 | Ballista mast |
| Red archer | archer | 70 | 3.00 | 0.67 | 7.00 | Ballista mast |
| Shield giant (shield not counted) | shielded | 600 | 200.00 | 0.83 | 120.00 | Ballista mast |
| Ram carrier | armoured | 400 | 33.33 | 0.50 | 80.00 | Ballista mast |
| Bone clogger | sapper | 140 | 6.00 | 1.17 | 9.50 | Ballista mast |
| Exploder | sapper | 80 | 3.33 | 0.67 | 5.50 | Ballista mast |
| Skeleton catapult | siege | 600 | 50.00 | 0.83 | 60.00 | Ballista mast |
| Baby runner | swarm | 20 | 1.67 | 0.17 | 1.50 | Ballista mast |
| Blue archer | archer | 23 | 1.00 | 0.33 | 2.50 | Ballista mast |

Plain words: every monster is cheapest to kill with the ballista on these rows; a runner costs a third of a wood by ballista, 5 by arrow tower, 4 by volley (one target; a volley in a crowd does better). Flyers cannot be hit by the volley tower.

### 3. Each night of the map (The abbey): wood needed against wood made

Need: every monster of the night and of the day before (kin of a death counted), killed by its cheapest wood tower allowed at the fire level (ideal), or by Arrow towers only (worst). Made: the camps the fire level allows, 6 trees each, cut at the row's rate, trees growing back with the season, over the day, dusk and night.

| Night | fire level | season | camps | day + dusk + night, s | ideal: Arrow tower | ideal: Ballista mast | ideal: Volley tower | ideal total | worst | made (day / dusk / night) | made total | ideal over made | worst over made | moon life x | cannot be hurt |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 1 | summer | 4 | 180 + 30 + 60 | 0 | 13 | 0 | 13 | 107 | 720 / 120 / 240 | 1,080 | 0.01 | 0.10 | 1 | - |
| 2 | 1 | summer | 4 | 165 + 30 + 70 | 0 | 24 | 0 | 24 | 360 | 660 / 120 / 280 | 1,060 | 0.02 | 0.34 | 1 | - |
| 3 | 2 | summer | 7 | 150 + 30 + 70 | 0 | 32 | 0 | 32 | 431 | 1050 / 210 / 490 | 1,750 | 0.02 | 0.25 | 1 | - |
| 4 | 2 | autumn | 7 | 140 + 30 + 70 | 0 | 39 | 0 | 39 | 654 | 980 / 210 / 490 | 1,680 | 0.02 | 0.39 | 1.2 | - |
| 5 | 2 | autumn | 7 | 130 + 30 + 70 | 0 | 54 | 0 | 54 | 765 | 910 / 210 / 490 | 1,610 | 0.03 | 0.48 | 1 | - |
| 6 | 2 | autumn | 7 | 120 + 30 + 70 | 0 | 66 | 0 | 66 | 1,040 | 840 / 210 / 490 | 1,540 | 0.04 | 0.68 | 1 | - |
| 7 | 2 | winter | 7 | 110 + 30 + 70 | 0 | 71 | 0 | 71 | 1,590 | 770 / 210 / 490 | 1,470 | 0.05 | 1.08 | 1 | - |
| 8 | 2 | winter | 7 | 100 + 30 + 90 | 0 | 88 | 0 | 88 | 2,373 | 700 / 210 / 420 | 1,330 | 0.07 | 1.78 | 1.2 | - |
| 9 | 3 | winter | 10 | 90 + 30 + 90 | 0 | 235 | 0 | 235 | 10,224 | 508 / 167 / 508 | 1,183 | 0.20 | 8.64 | 1.4 | - |
| 10 | 3 | spring | 10 | 180 + 30 + 90 | 0 | 208 | 0 | 208 | 5,894 | 1800 / 300 / 900 | 3,000 | 0.07 | 1.96 | 1 | - |
| 11 | 3 | spring | 10 | 180 + 30 + 90 | 0 | 278 | 0 | 278 | 6,888 | 1800 / 300 / 900 | 3,000 | 0.09 | 2.30 | 1 | - |
| 12 | 3 | spring | 10 | 180 + 30 + 90 | 0 | 392 | 0 | 392 | 10,553 | 1800 / 300 / 900 | 3,000 | 0.13 | 3.52 | 1.2 | - |

Plain words: on these rows wood is never short if the player kills with the right tower: the ideal need is 1 to 7 percent of what the camps make up to night 8. Only arrow towers everywhere would run short from night 7 (1.08 times what is made) and fail on night 8 (1.78) and 9 (8.6, the necromancer takes a tenth from towers). That is the target's shape ("wood strained on night 5 and failing on night 7") only for an all arrow player; anyone with ballistas never feels wood.

### 4. Supply of a base: 29 arrow tower, 19 volley tower, 15 ballista mast, 7 camps, 0 unloaders, any belts

What one belt carries and what a camp keeps up once its own trees are cut down, by season (trees per camp: 6; a camp cuts 1 a second while it has wood):

| Season | one belt, items a second | camp kept up by regrowth, wood a second | all camps, wood a second (while trees last / kept up) |
|---|---|---|---|
| summer | 3.33 | 1.000 | 7.00 / 7.00 |
| autumn | 3.00 | 1.000 | 7.00 / 7.00 |
| winter | 2.33 | 0.375 | 7.00 / 2.62 |
| spring | 3.33 | 1.000 | 7.00 / 7.00 |

| Firing share | wood a second eaten | Arrow tower | Volley tower | Ballista mast | supply kept up, wood a second (spring / winter) | belts needed (spring / winter) | second each runs dry (spring / winter) |
|---|---|---|---|---|---|---|---|
| 0.25 | 4.78 | 3.62 | 0.95 | 0.21 | 7.00 / 2.62 | 2 / 3 | never / arrow tower 591, volley tower 887, ballista mast 1331 |
| 0.5 | 9.57 | 7.25 | 1.90 | 0.42 | 7.00 / 2.62 | 3 / 5 | arrow tower 497, volley tower 746, ballista mast 1119 / arrow tower 184, volley tower 276, ballista mast 414 |
| 1 | 19.13 | 14.50 | 3.80 | 0.83 | 7.00 / 2.62 | 6 / 9 | arrow tower 105, volley tower 158, ballista mast 237 / arrow tower 77, volley tower 116, ballista mast 174 |

Runs dry: each tower starts with a full store and gets its share of the supply in proportion to what it eats, so a store empties at its own seconds divided by the share of its eating that is not covered. Supply is what the camps keep up once their own trees are cut down (the row's cut rate at most), plus the unloaders; the pile is counted only through unloaders.

Plain words: his base at full fire eats 19 wood a second; 7 camps give 7. Run A's arrow towers fired at about 0.4 of full fire on night 8 (1,483 arrows in 85 s from 29 towers); at half fire the base eats 9.6, more than 7 camps give, and the big stores (67 to 150 s) carry it through a night: no tower runs dry before 497 s. Belts: one carries 3.3 items a second in spring and 2.3 in winter, so his base at full fire needs 6 belts in spring and 9 in winter.

## The same tables on the new ammunition rows (commit 1ac41246, map's scarce ammunition: ballista 1 bolt per wood, stores about 20 s)

### 1. Each tower and feed: wood eaten, how long its own stock lasts, damage per wood

Single target numbers: splash, cone, chain and pierce hurt more than one in a crowd, marked in the last column.

| Tower + feed | wood in one item | other things in one item | wood a minute at full fire | stock (shots) lasts, s | damage per wood vs archer | damage per wood vs armoured | damage per wood vs flyer | damage per wood vs giant | damage per wood vs sapper | damage per wood vs shielded | damage per wood vs siege | damage per wood vs swarm | area |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Arrow tower + wood | 1.00 |  | 30.0 | 20 | 24 | 12 | 24 | 12 | 24 | 3 | 12 | 12 | one |
| Arrow tower + stone arrow | 0.67 | 0.33 stone | 20.0 | 20 | 108 | 54 | 108 | 54 | 108 | 14 | 54 | 54 | one |
| Arrow tower + arrow bundle | 0.33 | 0.11 stone | 3.0 | 20 | 720 | 360 | 720 | 360 | 720 | 90 | 360 | 360 | one |
| Arrow tower + arrow | - | nothing makes it | 0 | 10 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | one |
| Arrow tower + iron arrow | 0.67 | 0.33 coal, 0.33 iron ore | 20.0 | 20 | 216 | 162 | 216 | 108 | 216 | 54 | 108 | 108 | pierce |
| Lightning tower + copper | 0.00 | 1.00 copper | 0 | 10 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | chain |
| Lightning tower + silver | 0.00 | 1.00 silver | 0 | 20 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | chain |
| Catapult + stone | 0.00 | 1.00 stone | 0 | 20 | no wood | no wood | no wood | no wood | no wood | no wood | no wood | no wood | splash |
| Ballista mast + wood | 1.00 |  | 20.0 | 18 | 21 | 140 | 105 | 105 | 21 | 140 | 140 | 49 | pierce |
| Ballista mast + stone arrow | 0.67 | 0.33 stone | 2.2 | 36 | 513 | 3,420 | 2,565 | 2,565 | 513 | 3,420 | 3,420 | 1,197 | pierce |
| Ballista mast + arrow bundle | 0.33 | 0.11 stone | 0.3 | 60 | 3,420 | 22,800 | 17,100 | 17,100 | 3,420 | 22,800 | 22,800 | 7,980 | pierce |
| Ballista mast + iron arrow | 0.67 | 0.33 coal, 0.33 iron ore | 2.2 | 36 | 1,026 | 10,260 | 5,130 | 5,130 | 1,026 | 6,840 | 6,840 | 2,052 | pierce |
| Volley tower + wood | 1.00 |  | 12.0 | 20 | 10 | 5 | 10 | 5 | 15 | 5 | 10 | 15 | splash |
| Volley tower + stone arrow | 0.67 | 0.33 stone | 8.0 | 20 | 45 | 22 | 45 | 22 | 68 | 22 | 45 | 68 | splash |
| Volley tower + arrow bundle | 0.33 | 0.11 stone | 1.1 | 20 | 315 | 158 | 315 | 158 | 472 | 158 | 315 | 472 | splash |
| Volley tower + iron arrow | 0.67 | 0.33 coal, 0.33 iron ore | 8.0 | 20 | 90 | 68 | 90 | 45 | 135 | 45 | 90 | 135 | splash |

Damage per wood here is before armour (every row has armour 0 today) and before a monster's share from towers.

Plain words: the ballista now eats 20 wood a minute at full fire (it was 3.3) and is worth 140 damage a wood on armoured monsters, not 840. Every store lasts 18 to 20 s of full fire.

### 2. Each monster: wood per kill by each tower (its wood feed), and the cheapest

Life as the row says (no moon, no night growth). Whole shots, rounded up, divided by shots per wood.

| Monster | class | life | Arrow tower | Ballista mast | Volley tower | cheapest |
|---|---|---|---|---|---|---|
| Runner | swarm | 60 | 5.00 | 2.00 | 4.00 | Ballista mast |
| Bat | flyer | 40 | 1.67 | 1.00 | cannot | Ballista mast |
| Armoured husk | armoured | 300 | 25.00 | 3.00 | 60.00 | Ballista mast |
| Golem | armoured | 1200 | 100.00 | 9.00 | 240.00 | Ballista mast |
| Rift mother | giant | 900 | 75.00 | 9.00 | 180.00 | Ballista mast |
| Bone hound | giant | 2400 | 200.00 | 23.00 | 480.00 | Ballista mast |
| Rift ox | giant | 2000 | 166.67 | 20.00 | 400.00 | Ballista mast |
| Bone dragon | giant | 4800 | 400.00 | 46.00 | 960.00 | Ballista mast |
| Ember drake | giant | 1000 | 83.33 | 10.00 | 200.00 | Ballista mast |
| Skull colossus | giant | 7200 | 600.00 | 69.00 | 1,440 | Ballista mast |
| Necromancer | giant | 30000 | 12,500 | 1,429 | 30,000 | Ballista mast |
| Bone drakeling | flyer | 90 | 4.00 | 1.00 | cannot | Ballista mast |
| Carrion kite | flyer | 180 | 7.67 | 2.00 | cannot | Ballista mast |
| Mire eel | swarm | 120 | 10.00 | 3.00 | 8.00 | Ballista mast |
| Drowned | swarm | 280 | 23.33 | 6.00 | 19.00 | Ballista mast |
| Red archer | archer | 70 | 3.00 | 4.00 | 7.00 | Arrow tower |
| Shield giant (shield not counted) | shielded | 600 | 200.00 | 5.00 | 120.00 | Ballista mast |
| Ram carrier | armoured | 400 | 33.33 | 3.00 | 80.00 | Ballista mast |
| Bone clogger | sapper | 140 | 6.00 | 7.00 | 9.50 | Arrow tower |
| Exploder | sapper | 80 | 3.33 | 4.00 | 5.50 | Arrow tower |
| Skeleton catapult | siege | 600 | 50.00 | 5.00 | 60.00 | Ballista mast |
| Baby runner | swarm | 20 | 1.67 | 1.00 | 1.50 | Ballista mast |
| Blue archer | archer | 23 | 1.00 | 2.00 | 2.50 | Arrow tower |

Plain words: the ballista is still the cheapest on most monsters (a husk costs 3 wood against 25 by arrow tower), but archers, exploders and cloggers are now cheaper by arrow tower (the ballista's vs against them is 0.3).

### 3. Each night of the map (The abbey): wood needed against wood made

Need: every monster of the night and of the day before (kin of a death counted), killed by its cheapest wood tower allowed at the fire level (ideal), or by Arrow towers only (worst). Made: the camps the fire level allows, 6 trees each, cut at the row's rate, trees growing back with the season, over the day, dusk and night.

| Night | fire level | season | camps | day + dusk + night, s | ideal: Arrow tower | ideal: Ballista mast | ideal: Volley tower | ideal total | worst | made (day / dusk / night) | made total | ideal over made | worst over made | moon life x | cannot be hurt |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 1 | summer | 4 | 180 + 30 + 60 | 10 | 58 | 0 | 68 | 107 | 720 / 120 / 240 | 1,080 | 0.06 | 0.10 | 1 | - |
| 2 | 1 | summer | 4 | 165 + 30 + 70 | 0 | 146 | 0 | 146 | 360 | 660 / 120 / 280 | 1,060 | 0.14 | 0.34 | 1 | - |
| 3 | 2 | summer | 7 | 150 + 30 + 70 | 21 | 164 | 0 | 185 | 431 | 1050 / 210 / 490 | 1,750 | 0.11 | 0.25 | 1 | - |
| 4 | 2 | autumn | 7 | 140 + 30 + 70 | 30 | 198 | 0 | 228 | 654 | 980 / 210 / 490 | 1,680 | 0.14 | 0.39 | 1.2 | - |
| 5 | 2 | autumn | 7 | 130 + 30 + 70 | 53 | 255 | 0 | 308 | 765 | 910 / 210 / 490 | 1,610 | 0.19 | 0.48 | 1 | - |
| 6 | 2 | autumn | 7 | 120 + 30 + 70 | 63 | 314 | 0 | 377 | 1,040 | 840 / 210 / 490 | 1,540 | 0.24 | 0.68 | 1 | - |
| 7 | 2 | winter | 7 | 110 + 30 + 70 | 78 | 324 | 0 | 402 | 1,590 | 770 / 210 / 490 | 1,470 | 0.27 | 1.08 | 1 | - |
| 8 | 2 | winter | 7 | 100 + 30 + 90 | 99 | 411 | 0 | 510 | 2,373 | 700 / 210 / 420 | 1,330 | 0.38 | 1.78 | 1.2 | - |
| 9 | 3 | winter | 10 | 90 + 30 + 90 | 123 | 660 | 0 | 783 | 4,974 | 508 / 167 / 508 | 1,183 | 0.66 | 4.20 | 1.4 | - |
| 10 | 3 | spring | 10 | 180 + 30 + 90 | 164 | 1,041 | 0 | 1,205 | 5,894 | 1800 / 300 / 900 | 3,000 | 0.40 | 1.96 | 1 | - |
| 11 | 3 | spring | 10 | 180 + 30 + 90 | 157 | 1,467 | 0 | 1,624 | 6,888 | 1800 / 300 / 900 | 3,000 | 0.54 | 2.30 | 1 | - |
| 12 | 3 | spring | 10 | 180 + 30 + 90 | 187 | 2,134 | 0 | 2,321 | 10,553 | 1800 / 300 / 900 | 3,000 | 0.77 | 3.52 | 1.2 | - |

Plain words: the ideal need is now 6 to 38 percent of what is made up to night 8, 66 percent on night 9. Arrow towers only still go short from night 7. Against the target: nights 1 to 3 easy (6 to 14 percent), and the pressure now rises steadily, but in pure numbers wood is still never short for a player who kills with the right tower; the strain the target asks for on nights 5 and 7 has to come from real play wasting wood (the ratio of check 3) or from supply.

### 4. Supply of a base: 29 arrow tower, 19 volley tower, 15 ballista mast, 7 camps, 0 unloaders, any belts

What one belt carries and what a camp keeps up once its own trees are cut down, by season (trees per camp: 6; a camp cuts 1 a second while it has wood):

| Season | one belt, items a second | camp kept up by regrowth, wood a second | all camps, wood a second (while trees last / kept up) |
|---|---|---|---|
| summer | 3.33 | 1.000 | 7.00 / 7.00 |
| autumn | 3.00 | 1.000 | 7.00 / 7.00 |
| winter | 2.33 | 0.375 | 7.00 / 2.62 |
| spring | 3.33 | 1.000 | 7.00 / 7.00 |

| Firing share | wood a second eaten | Arrow tower | Volley tower | Ballista mast | supply kept up, wood a second (spring / winter) | belts needed (spring / winter) | second each runs dry (spring / winter) |
|---|---|---|---|---|---|---|---|
| 0.25 | 5.82 | 3.62 | 0.95 | 1.25 | 7.00 / 2.62 | 2 / 3 | never / arrow tower 146, volley tower 146, ballista mast 131 |
| 0.5 | 11.65 | 7.25 | 1.90 | 2.50 | 7.00 / 2.62 | 4 / 5 | arrow tower 100, volley tower 100, ballista mast 90 / arrow tower 52, volley tower 52, ballista mast 47 |
| 1 | 23.30 | 14.50 | 3.80 | 5.00 | 7.00 / 2.62 | 7 / 10 | arrow tower 29, volley tower 29, ballista mast 26 / arrow tower 23, volley tower 23, ballista mast 20 |

Runs dry: each tower starts with a full store and gets its share of the supply in proportion to what it eats, so a store empties at its own seconds divided by the share of its eating that is not covered. Supply is what the camps keep up once their own trees are cut down (the row's cut rate at most), plus the unloaders; the pile is counted only through unloaders.

Plain words: with stores at 20 s, his base at half fire empties its towers in 90 to 100 s in spring and about 50 s in winter, against 500 to 1,100 s before. Supply (belts, camps, unloaders) now decides, which is what the target asks from night 6 on.

### Check 3: table 3 for nights 5 to 8 beside what A fired

Need counts the night's own monsters only here (A fired by day too: that column is beside it). His fire level 2, his tech.

| Night | ideal (night) | worst (night) | A fired at night | A over ideal | A over worst | ideal (day before) | A fired in that day |
|---|---|---|---|---|---|---|---|
| 5 | 258 | 651 | 320 | 1.24 | 0.49 | 50 | run starts at dusk |
| 6 | 333 | 948 | 434 | 1.30 | 0.46 | 44 | 75 |
| 7 | 340 | 1464 | 450 | 1.33 | 0.31 | 63 | 99 |
| 8 | 439 | 2219 | 601 | 1.37 | 0.27 | 71 | 102 |

Plain words: the same nights with the new rows' ideal beside what A fired on the old rows (his game was not played on these rows). He fired 1.2 to 1.4 times this new ideal: the gap between ideal and real play shrinks from about 7.5 to about 1.3 because the ballista's wood is now worth a sixth.

## Not a row, and left out

## Not a row (rules read from sim/)

- A hit is damage x the shot's vs for the monster's class (the feed's own vs, else the tower's), minus armour only for physical shots without effect pierce, times the monster's share from towers: sim/Core/World.Towers.cs line 591 to 608, sim/Game/Content.cs line 820 and 1136.
- One item opens shotsPerItem shots; a store (storeMax) is counted in shots and an item is refused when its shots would not fit: sim/Core/World.Towers.cs line 76 to 78, sim/Core/World.Belts.cs line 202 and 233.
- Reload is 1 / (shotsPerSecond x tier rateScale), times the reload tech: sim/Core/World.Towers.cs line 91.
- A camp cuts purity / secondsPerItem of the tree row (nodes.json) per second while the tree has 1 or more left; the mine speed tech does not touch camps: sim/Core/World.Belts.cs line 34.
- A tree grows back regrowPerSecond x the season's regrowMultiplier x the regrow tech, once a second, up to maxAmount: sim/Core/World.Structures.cs line 861, sim/Game/Sim.cs line 679.
- Season of night n (and of the day before it): (n - 1) // nightsPerSeason, the last season kept after the list: sim/Game/Sim.cs line 629 to 633.
- The day before night n lasts daySecondsByNight[n - 1] (rules 108): sim/Game/Sim.cs line 518, sim/Game/GameSettings.cs line 33.
- A night ends when its last monster is dead (rules 19), the cap at most: sim/Game/Sim.cs line 520 and 533. Its length here is the last group's delay plus --tail seconds, a stand in, not a row.
- A monster's life: row hp x nightlyStrength^(n-1) x limits enemyHpScale x its form's hp (a full or blood moon) x the boss's hpScale: sim/Core/World.cs line 1156 to 1158, sim/Game/Sim.cs line 372 and 1197.
- A day row with everySeconds is a trickle: count every everySeconds from its start to 15 s before the day ends: sim/Game/Sim.NightTrials.cs line 95 and 106 to 111.
- A belt moves speed x the season's beltSpeedScale x the belt tech metres a second, one item per spacing: sim/Core/World.Belts.cs line 316.

## Left out

- a rift mother's runners (one every spawns.everySeconds while it lives: depends on how long it lives)
- the necromancer's raised dead and summons
- shields (a shield husk takes shield.frontTakes from its front, backTakes from behind; counted here as a plain hit)
- splash, cone, chain and pierce: every number is one target, so a volley or a pierce bolt does better in a crowd than shown
- a tower's tier and tech unless --tech or --tier says so
- the hero, units, walls and traps


## Stone (25 Nov, card stone-calculator)

`--item stone_arrow` now prints wood AND stone: per item, per kill (tables S2), per night against what the camps and N mines make (S3), and what rocks keep up by season (S4). Rows: the exported commit 1ac41246 (tmp/economy/content-1ac41246), because the live content/ is being edited. "Decided" below means his three stone decisions laid over those rows with --set, not landed: combiner 3 wood + 1 stone make 3 stone arrows, ballista 1 stone arrow = 1 bolt (store 6), armour 3 on the armoured class (husk, golem, ram carrier).

Commands:

```
python3 -I content/economy.py --content tmp/economy/content-1ac41246 --item stone_arrow
D="--set buildings.combiner.recipes.0.in.wood=3 --set buildings.ballista_mast.feeds.stone_arrow.shotsPerItem=1 --set buildings.ballista_mast.feeds.stone_arrow.storeMax=6"
python3 -I content/economy.py --content tmp/economy/content-1ac41246 --item stone_arrow $D --armour armoured=3
python3 -I content/economy.py --content tmp/economy/content-1ac41246 --item stone_arrow $D --armour armoured=3 --rocks 2x150
python3 -I content/economy.py --content tmp/economy/content-1ac41246 --item stone_arrow $D --armour armoured=3 --rocks 2x150 --tech green_shoots
```

New knobs: --mines N (default 2, from the mine's fire level), --rocks COUNTxSIZE (finite rocks that grow back to SIZE), --rock-regrow (a rock, a second), --rock-purity (default the mean of the COUNT rocks nearest the fire), --armour CLASS=N (`--set enemies.husk.armor=3` works too). The wood tables are unchanged (same output as before on 1ac41246).

### What sim does with rocks and mines (read in sim/, file and line)

- A rock starts with the map's amount (1,200 on the Abbey's quarries), and grows back only up to nodes.json maxAmount (90): sim/Game/Sim.cs line 222 and 230, sim/Core/World.cs line 420.
- Today a rock never runs out: limits.json depositsUnlimited is true, so digging takes nothing from it and its amount, maxAmount and regrowPerSecond change nothing: sim/Core/World.Structures.cs line 306 to 309, sim/Core/World.Belts.cs line 39, sim/Game/Content.cs line 332. Small rocks need depositsUnlimited false as well, or the sizes below are never felt.
- A rock grows back regrowPerSecond x World.RegrowMultiplier, the same multiplier as the trees: the season's regrowMultiplier x the green shoots tech (treeRegrowMul), once a second: sim/Core/World.Structures.cs line 860 and 861, sim/Game/Sim.cs line 679. So winter slows rocks to a quarter and green shoots doubles them too.
- A mine digs ONE rock at a time: the nearest in its reach (work radius plus the rock's radius) with 1 or more left; when that one is bare it looks for the next nearest once a second: sim/Core/World.Belts.cs line 21 to 26, sim/Core/World.Structures.cs line 269 to 300. So in time it digs every rock in its reach, one after another.
- Two mines can share one rock: up to limits.json minesPerDeposit (4) when placed, else the nearest other rock with room: sim/Core/World.Structures.cs line 128 to 133 and 326 to 364. A mine that re-picks after its rock went bare does not check that cap.
- A mine digs purity / secondsPerItem (nodes.json quarry 6 s) stone a second, times the deep picks tech (mineSpeedPct); camps do not get that tech: sim/Core/World.Belts.cs line 34, sim/Game/Sim.Tech.cs line 143. It holds one item at most (outputCap 1): a belt must take it away.


### Findings

- Rocks never run out today. depositsUnlimited is true in limits.json, so the quarry row's 0.0556 regrowth and 90 cap and the map's 1,200 do nothing. Small rocks only bite if limits.json depositsUnlimited goes to false too (one flag for every deposit: iron, coal and copper would run out as well).
- Rocks grow back with the TREES' multiplier: winter x0.25, and green shoots (sold as "Trees grow back twice as fast") doubles rocks too.
- One stone arrow is 1 wood + 0.333 stone on the decided recipe (0.667 + 0.333 on the rows). So stone arrows do not save wood per item; they save wood per KILL: 3 times the damage of a wood arrow (12 against 4), so a third of the wood per kill without armour.
- With armour 3: the arrow tower keeps 1 of 4 on wood (a quarter) and 9 of 12 on stone (three quarters), as aimed. The volley tower on wood does NOTHING to armoured monsters (5 x 0.5 against armoured = 2.5, minus 3 = 0, "cannot" in S2), and on stone keeps 4.5 of 7.5 (60 percent). The ballista ignores armour (pierce). Worth knowing for map's step C.
- The ideal (cheapest feed) sends every stone kill to the ballista, so it is tiny; the worst (every stone kill by arrow towers) is the honest upper bound and the one to read.

### S2. Each monster on the decided rows with armour 3: wood + stone per kill

| Monster | class | life | armour | Arrow tower on stone arrow | Ballista mast on stone arrow | Volley tower on stone arrow | Arrow tower on wood | Ballista mast on wood | Volley tower on wood |
|---|---|---|---|---|---|---|---|---|---|
| Runner | swarm | 60 | 0 | 1.67 + 0.56 | 1.00 + 0.33 | 1.50 + 0.50 | 5.00 | 2.00 | 4.00 |
| Bat | flyer | 40 | 0 | 0.67 + 0.22 | 1.00 + 0.33 | cannot | 1.67 | 1.00 | cannot |
| Armoured husk | armoured | 300 | 3 | 11.33 + 3.78 | 1.00 + 0.33 | 33.50 + 11.17 | 100.00 | 3.00 | cannot |
| Golem | armoured | 1200 | 3 | 44.67 + 14.89 | 4.00 + 1.33 | 133.50 + 44.50 | 400.00 | 9.00 | cannot |
| Rift mother | giant | 900 | 0 | 25.00 + 8.33 | 4.00 + 1.33 | 60.00 + 20.00 | 75.00 | 9.00 | 180.00 |
| Bone hound | giant | 2400 | 0 | 66.67 + 22.22 | 9.00 + 3.00 | 160.00 + 53.33 | 200.00 | 23.00 | 480.00 |
| Rift ox | giant | 2000 | 0 | 55.67 + 18.56 | 8.00 + 2.67 | 133.50 + 44.50 | 166.67 | 20.00 | 400.00 |
| Bone dragon | giant | 4800 | 0 | 133.33 + 44.44 | 17.00 + 5.67 | 320.00 + 106.67 | 400.00 | 46.00 | 960.00 |
| Ember drake | giant | 1000 | 0 | 28.00 + 9.33 | 4.00 + 1.33 | 67.00 + 22.33 | 83.33 | 10.00 | 200.00 |
| Skull colossus | giant | 7200 | 0 | 200.00 + 66.67 | 26.00 + 8.67 | 480.00 + 160.00 | 600.00 | 69.00 | 1440.00 |
| Necromancer | giant | 30000 | 0 | 4166.67 + 1388.89 | 527.00 + 175.67 | 10000.00 + 3333.33 | 12500.00 | 1429.00 | 30000.00 |
| Bone drakeling | flyer | 90 | 0 | 1.33 + 0.44 | 1.00 + 0.33 | cannot | 4.00 | 1.00 | cannot |
| Carrion kite | flyer | 180 | 0 | 2.67 + 0.89 | 1.00 + 0.33 | cannot | 7.67 | 2.00 | cannot |
| Mire eel | swarm | 120 | 0 | 3.33 + 1.11 | 1.00 + 0.33 | 3.00 + 1.00 | 10.00 | 3.00 | 8.00 |
| Drowned | swarm | 280 | 0 | 8.00 + 2.67 | 3.00 + 1.00 | 6.50 + 2.17 | 23.33 | 6.00 | 19.00 |
| Red archer | archer | 70 | 0 | 1.00 + 0.33 | 2.00 + 0.67 | 2.50 + 0.83 | 3.00 | 4.00 | 7.00 |
| Shield giant | shielded | 600 | 0 | 66.67 + 22.22 | 2.00 + 0.67 | 40.00 + 13.33 | 200.00 | 5.00 | 120.00 |
| Ram carrier | armoured | 400 | 3 | 15.00 + 5.00 | 2.00 + 0.67 | 44.50 + 14.83 | 133.33 | 3.00 | cannot |
| Bone clogger | sapper | 140 | 0 | 2.00 + 0.67 | 3.00 + 1.00 | 3.50 + 1.17 | 6.00 | 7.00 | 9.50 |
| Exploder | sapper | 80 | 0 | 1.33 + 0.44 | 2.00 + 0.67 | 2.00 + 0.67 | 3.33 | 4.00 | 5.50 |
| Skeleton catapult | siege | 600 | 0 | 16.67 + 5.56 | 2.00 + 0.67 | 20.00 + 6.67 | 50.00 | 5.00 | 60.00 |
| Baby runner | swarm | 20 | 0 | 0.67 + 0.22 | 1.00 + 0.33 | 0.50 + 0.17 | 1.67 | 1.00 | 1.50 |
| Blue archer | archer | 23 | 0 | 0.33 + 0.11 | 1.00 + 0.33 | 1.00 + 0.33 | 1.00 | 2.00 | 2.50 |

### S3a. Each night, decided rows, armour 3, 2 mines, rocks as today (never run out)

| Night | fire level | season | mines | wood need on stone arrow: ideal / worst | stone need: ideal / worst | wood need, wood only | wood made (camps) | wood need over made: ideal / worst | stone made | stone need over made: ideal / worst | stone in the pile at dawn (worst) | rocks left at dawn | rock regrowth that covers the worst, a rock a second (nodes.json today: 0.0556) | kills on wood (no stone arrow feed) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 1 | summer | 0 | 68 / 68 | 0 / 0 | 68 | 1,080 | 0.06 / 0.06 | 0 | - | 0 | never runs out | - | bone_archer_blue, runner_baby |
| 2 | 1 | summer | 0 | 146 / 146 | 0 / 0 | 146 | 1,060 | 0.14 / 0.14 | 0 | - | 0 | never runs out | - | runner, runner_baby |
| 3 | 2 | summer | 2 | 89 / 144 | 30 / 48 | 185 | 1,750 | 0.05 / 0.08 | 139 | 0.21 / 0.34 | 91 | never runs out | - | - |
| 4 | 2 | autumn | 2 | 109 / 225 | 36 / 75 | 228 | 1,680 | 0.06 / 0.13 | 133 | 0.27 / 0.56 | 149 | never runs out | - | - |
| 5 | 2 | autumn | 2 | 146 / 268 | 49 / 89 | 308 | 1,610 | 0.09 / 0.17 | 128 | 0.38 / 0.70 | 188 | never runs out | - | - |
| 6 | 2 | autumn | 2 | 178 / 361 | 59 / 120 | 377 | 1,540 | 0.12 / 0.23 | 122 | 0.48 / 0.98 | 190 | never runs out | - | - |
| 7 | 2 | winter | 2 | 189 / 544 | 63 / 181 | 402 | 1,470 | 0.13 / 0.37 | 117 | 0.54 / 1.56 | 125 | never runs out | - | - |
| 8 | 2 | winter | 2 | 233 / 808 | 78 / 269 | 510 | 1,330 | 0.17 / 0.61 | 122 | 0.63 / 2.20 | -22 | never runs out | - | - |
| 9 | 3 | winter | 2 | 355 / 1,689 | 118 / 563 | 783 | 1,183 | 0.30 / 1.43 | 117 | 1.02 / 4.83 | -469 | never runs out | - | - |
| 10 | 3 | spring | 2 | 580 / 2,008 | 193 / 669 | 1,205 | 3,000 | 0.19 / 0.67 | 167 | 1.16 / 4.02 | -971 | never runs out | - | - |
| 11 | 3 | spring | 2 | 791 / 2,336 | 264 / 779 | 1,624 | 3,000 | 0.26 / 0.78 | 167 | 1.58 / 4.67 | -1,583 | never runs out | - | - |
| 12 | 3 | spring | 2 | 1,099 / 3,562 | 366 / 1,187 | 2,321 | 3,000 | 0.37 / 1.19 | 167 | 2.20 / 7.12 | -2,604 | never runs out | - | - |

### S3b. The same with 2 near rocks of 150 (purity 2, regrowth from nodes.json 0.0556), no tech

| Night | fire level | season | mines | wood need on stone arrow: ideal / worst | stone need: ideal / worst | wood need, wood only | wood made (camps) | wood need over made: ideal / worst | stone made | stone need over made: ideal / worst | stone in the pile at dawn (worst) | rocks left at dawn | rock regrowth that covers the worst, a rock a second (nodes.json today: 0.0556) | kills on wood (no stone arrow feed) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 1 | summer | 0 | 68 / 68 | 0 / 0 | 68 | 1,080 | 0.06 / 0.06 | 0 | - | 0 | 150 / 150 | - | bone_archer_blue, runner_baby |
| 2 | 1 | summer | 0 | 146 / 146 | 0 / 0 | 146 | 1,060 | 0.14 / 0.14 | 0 | - | 0 | 150 / 150 | - | runner, runner_baby |
| 3 | 2 | summer | 2 | 89 / 144 | 30 / 48 | 185 | 1,750 | 0.05 / 0.08 | 167 | 0.18 / 0.29 | 119 | 81 / 81 | 0.096 | - |
| 4 | 2 | autumn | 2 | 109 / 225 | 36 / 75 | 228 | 1,680 | 0.06 / 0.13 | 160 | 0.23 / 0.47 | 204 | 11 / 11 | 0.209 | - |
| 5 | 2 | autumn | 2 | 146 / 268 | 49 / 89 | 308 | 1,610 | 0.09 / 0.17 | 39 | 1.26 / 2.31 | 153 | 1 / 1 | 0.259 | - |
| 6 | 2 | autumn | 2 | 178 / 361 | 59 / 120 | 377 | 1,540 | 0.12 / 0.23 | 18 | 3.29 / 6.68 | 51 | 1 / 1 | 0.364 | - |
| 7 | 2 | winter | 2 | 189 / 544 | 63 / 181 | 402 | 1,470 | 0.13 / 0.37 | 6 | 10.52 / 30.24 | -125 | 1 / 1 | 1.728 | - |
| 8 | 2 | winter | 2 | 233 / 808 | 78 / 269 | 510 | 1,330 | 0.17 / 0.61 | 6 | 12.93 / 44.87 | -388 | 1 / 1 | 2.447 | - |
| 9 | 3 | winter | 2 | 355 / 1,689 | 118 / 563 | 783 | 1,183 | 0.30 / 1.43 | 6 | 19.74 / 93.83 | -945 | 1 / 1 | 5.362 | - |
| 10 | 3 | spring | 2 | 580 / 2,008 | 193 / 669 | 1,205 | 3,000 | 0.19 / 0.67 | 50 | 3.87 / 13.39 | -1,564 | 1 / 1 | 0.744 | - |
| 11 | 3 | spring | 2 | 791 / 2,336 | 264 / 779 | 1,624 | 3,000 | 0.26 / 0.78 | 50 | 5.28 / 15.57 | -2,293 | 1 / 1 | 0.865 | - |
| 12 | 3 | spring | 2 | 1,099 / 3,562 | 366 / 1,187 | 2,321 | 3,000 | 0.37 / 1.19 | 50 | 7.33 / 23.74 | -3,430 | 1 / 1 | 1.319 | - |

### S3c. The same with green shoots bought (rocks and trees grow back twice as fast)

| Night | fire level | season | mines | wood need on stone arrow: ideal / worst | stone need: ideal / worst | wood need, wood only | wood made (camps) | wood need over made: ideal / worst | stone made | stone need over made: ideal / worst | stone in the pile at dawn (worst) | rocks left at dawn | rock regrowth that covers the worst, a rock a second (nodes.json today: 0.0556) | kills on wood (no stone arrow feed) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 1 | summer | 0 | 68 / 68 | 0 / 0 | 68 | 1,080 | 0.06 / 0.06 | 0 | - | 0 | 150 / 150 | - | bone_archer_blue, runner_baby |
| 2 | 1 | summer | 0 | 146 / 146 | 0 / 0 | 146 | 1,060 | 0.14 / 0.14 | 0 | - | 0 | 150 / 150 | - | runner, runner_baby |
| 3 | 2 | summer | 2 | 89 / 144 | 30 / 48 | 185 | 1,750 | 0.05 / 0.08 | 167 | 0.18 / 0.29 | 119 | 94 / 94 | 0.048 | - |
| 4 | 2 | autumn | 2 | 109 / 225 | 36 / 75 | 228 | 1,680 | 0.06 / 0.13 | 160 | 0.23 / 0.47 | 204 | 34 / 34 | 0.104 | - |
| 5 | 2 | autumn | 2 | 146 / 268 | 49 / 89 | 308 | 1,610 | 0.09 / 0.17 | 105 | 0.46 / 0.85 | 220 | 1 / 1 | 0.130 | - |
| 6 | 2 | autumn | 2 | 178 / 361 | 59 / 120 | 377 | 1,540 | 0.12 / 0.23 | 37 | 1.62 / 3.28 | 136 | 1 / 1 | 0.182 | - |
| 7 | 2 | winter | 2 | 189 / 544 | 63 / 181 | 402 | 1,470 | 0.13 / 0.37 | 12 | 5.26 / 15.12 | -33 | 1 / 1 | 0.864 | - |
| 8 | 2 | winter | 2 | 233 / 808 | 78 / 269 | 510 | 1,540 | 0.15 / 0.52 | 12 | 6.46 / 22.44 | -291 | 1 / 1 | 1.224 | - |
| 9 | 3 | winter | 2 | 355 / 1,689 | 118 / 563 | 783 | 2,100 | 0.17 / 0.80 | 12 | 9.87 / 46.92 | -842 | 1 / 1 | 2.681 | - |
| 10 | 3 | spring | 2 | 580 / 2,008 | 193 / 669 | 1,205 | 3,000 | 0.19 / 0.67 | 100 | 1.93 / 6.69 | -1,411 | 1 / 1 | 0.372 | - |
| 11 | 3 | spring | 2 | 791 / 2,336 | 264 / 779 | 1,624 | 3,000 | 0.26 / 0.78 | 100 | 2.64 / 7.79 | -2,090 | 1 / 1 | 0.433 | - |
| 12 | 3 | spring | 2 | 1,099 / 3,562 | 366 / 1,187 | 2,321 | 3,000 | 0.37 / 1.19 | 100 | 3.66 / 11.87 | -3,177 | 1 / 1 | 0.660 | - |

### S4. What 2 rocks of 150 keep up once dug down, 2 mines, no tech

| Season | regrowth, stone a second (all rocks) | 2 mines dig, a second | kept up, a second | in 100 s |
|---|---|---|---|---|
| summer | 0.111 | 0.667 | 0.111 | 11 |
| autumn | 0.083 | 0.667 | 0.083 | 8 |
| winter | 0.028 | 0.667 | 0.028 | 3 |
| spring | 0.167 | 0.667 | 0.167 | 17 |

### What 2 rocks of 150 give, in one line

They hold 300 stone; 2 mines dig them down by night 5 (rocks at 1 at dawn 5). After that they give 18 to 39 stone a night in autumn and 6 in winter, against a stone need of 89 (night 5) to 269 (night 8) when arrow towers fire stone. The pile made on nights 3 and 4 carries the base to night 6; night 7 is short by 125 (33 with green shoots). To cover the arrow tower need from regrowth alone a rock would need 0.26 a second on night 5, 0.36 on night 6, 1.7 on night 7 and 2.4 on night 8 (winter slows it to a quarter), against 0.0556 today. Rock numbers are not landed; they wait for his yes.

## Clock (25 Nov, card calculator-time)

content/economy_time.py, on the rows of commit 1ac41246 (the content his game ran). Rebuild:

- `python3 -I content/economy_time.py --content unity/build/content-export/content-1ac41246 --run ~/Library/Logs/hollowtide/runs/2026-11-25-182344-abbey.jsonl` his base, nights 1 to 9 (tmp/economy/out/time-his-run.md)
- what-ifs on the same line: `--tempo 0.5` (every delay and gap between groups halved), `--count 1.5` or `--count 7:1.2,8:1.5` (more monsters), `--cut-from 60 --cut-for 40` (the feed cut for 40 s from second 60: a burnt belt), `--set` any row, `--road rift_b=60`, `--base arrow_tower=20,arrow_tower@1=2,camps=6,belt_camps=4,unloaders=1`, `--tier`, `--item arrow_tower=stone_arrow`, `--night 8` (the night for the clock and the choices)

Road to the towers, read from the map like content/road_time.py: rift_b 88 cells, so a runner reaches the towers 20 s after it leaves, a husk 59 s, a shield giant 63 s.

### His base at each nightfall, read from his orders

| Night | nightfall tick | fire level | towers | camps (on the tower belt) | unloaders | rebuilt after it (lost that night or before) |
|---|---|---|---|---|---|---|
| 1 | 4401 | 1 | 4 arrow tower, 2 volley tower, 2 ballista mast | 4 (2) | 0 | - |
| 2 | 9394 | 2 | 7 arrow tower, 3 volley tower, 4 ballista mast | 5 (3) | 0 | - |
| 3 | 14586 | 2 | 13 arrow tower, 11 volley tower, 7 ballista mast | 6 (4) | 0 | - |
| 4 | 19478 | 2 | 21 arrow tower, 12 volley tower, 7 ballista mast | 6 (4) | 0 | - |
| 5 | 23946 | 3 | 21 arrow tower, 12 volley tower, 7 ballista mast | 6 (4) | 0 | 2 arrow_tower |
| 6 | 28414 | 3 | 21 arrow tower, 12 volley tower, 7 ballista mast | 6 (4) | 0 | 2 arrow_tower, 1 belt_junction |
| 7 | 32885 | 3 | 21 arrow tower, 12 volley tower, 7 ballista mast | 6 (4) | 1 | 10 arrow_tower, 4 ballista_mast, 6 belt_junction, 1 mine, 1 belt_overflow |
| 8 | 38249 | 3 | 21 arrow tower, 12 volley tower, 7 ballista mast | 6 (4) | 1 | 2 belt_overflow, 12 arrow_tower, 14 belt_junction, 6 volley_tower, 2 ballista_mast, 12 mine, 1 mason, 1 forge, 1 unloader, 3 lumber_camp, 1 sawmill |
| 9 | 45110 | 3 | 21 arrow tower, 12 volley tower, 7 ballista mast | 6 (4) | 1 | - |

In one line: his towers stop growing after night 4 (21 arrow, 12 volley, 7 ballista), four of his six camps put their wood on a belt past the towers, and an unloader joins from night 7. Ids were checked against his own orders (the unloader he set, the camps his belts start on, the ballista he replaced by a volley tower). Towers lost and not rebuilt cannot be read from orders, so every base is the full one.

### A. The three answers per night on his base

| Night | base | pay | kill (hardest 20 s from second) | deliver | Arrow tower: dry from second, for s | Ballista mast: dry from second, for s | Volley tower: dry from second, for s | belts bring, wood a second | night over at second |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 4 arrow tower, 2 volley tower, 2 ballista mast; 4 camps (2 on the tower belt), 0 unloaders | 0.06 | 0.46 (54) | 0.23 | never | never | never | 2.00 | 82 |
| 2 | 7 arrow tower, 3 volley tower, 4 ballista mast; 5 camps (3 on the tower belt), 0 unloaders | 0.11 | 0.65 (50) | 0.40 | never | never | never | 3.00 | 93 |
| 3 | 13 arrow tower, 11 volley tower, 7 ballista mast; 6 camps (4 on the tower belt), 0 unloaders | 0.12 | 0.41 (69) | 0.34 | never | never | never | 4.00 | 87 |
| 4 | 21 arrow tower, 12 volley tower, 7 ballista mast; 6 camps (4 on the tower belt), 0 unloaders | 0.16 | 0.48 (50) | 0.72 | never | never | never | 4.00 | 89 |
| 5 | 21 arrow tower, 12 volley tower, 7 ballista mast; 6 camps (4 on the tower belt), 0 unloaders | 0.22 | 0.64 (64) | 0.77 | never | never | never | 4.00 | 89 |
| 6 | 21 arrow tower, 12 volley tower, 7 ballista mast; 6 camps (4 on the tower belt), 0 unloaders | 0.29 | 0.80 (64) | 1.76 (over) | 74, 15 | 89, 7 | never | 4.00 | 100 |
| 7 | 21 arrow tower, 12 volley tower, 7 ballista mast; 6 camps (4 on the tower belt), 1 unloaders | 0.32 | 0.92 (70) | 1.01 (over) | 114, 0 | never | never | 5.00 | 115 |
| 8 | 21 arrow tower, 12 volley tower, 7 ballista mast; 6 camps (4 on the tower belt), 1 unloaders | 0.45 | 1.32 (over) (70) | 5.25 (over) | 90, 85 | 99, 69 | 114, 44 | 3.67 | 195 |
| 9 | 21 arrow tower, 12 volley tower, 7 ballista mast; 6 camps (4 on the tower belt), 1 unloaders | 1.65 (over) | 2.94 (over) (70) | 10.62 (over) | 82, 190 | 86, 173 | 105, 133 | 2.51 | not cleared (12,699 life left) |

In one line: the wood is there (pay stays under 0.5 until night 9), but the belts cannot bring it fast enough once a night keeps the towers firing for more than about 20 s: the arrow towers' own stock is 20 s of fire.

### The proof against his game: partly met

- Night 8: met. His base runs dry: arrow towers from second 90 for 85 s, ballistas from 99 for 69 s, volleys from 114 for 44 s; kill is 1.32. His run has two RetryNight orders, both taking the game back to the save before nightfall 8; he held night 8 on the third try and lost night 9.
- Not before night 7: NOT met. The clock runs his arrow towers dry on night 6 too, from second 74 for 15 s (ballistas from 89 for 7 s, deliver 1.76). Night 7 touches the limit (1.01, arrow towers empty at second 114 for under 1 s). Not tuned to fit.
- Why, most likely: every tower fires at every monster here. 21 arrow towers at full fire eat 10.5 wood a second; the belts bring 4. In his base the towers stand in four groups and only the group in reach fires, so the real draw is a fraction of that. Night 6 is also the first night with a second push (the ox, with 46 runners that leave after it), which keeps all towers firing from second 50 to 90.
- The two suspects named in the brief do not move it enough: a road of 60 or 120 cells instead of 88 leaves night 6 dry (15 and 14 s); one more camp on the tower belt takes night 6 from 1.76 to 1.30, still dry.

| What-if (his base) | night 5 deliver | night 6 deliver | night 7 deliver | night 8 deliver |
|---|---|---|---|---|
| as his game | 0.77 | 1.76 | 1.01 | 5.25 |
| road 60 cells | 0.82 | 1.77 | 1.44 | 5.79 |
| road 120 cells | 0.77 | 1.71 | 0.94 | 4.42 |
| --tempo 0.5 | 1.06 | 2.49 | 1.25 | 5.86 |
| --count 1.5 | 2.03 | 5.95 | 3.36 | 10.04 |
| feed cut from 30 s for 40 s | 1.41 | 4.17 | 1.96 | 6.85 |

In one line: faster waves (tempo 0.5) already break night 5, and a 40 s burnt belt doubles how short night 6 runs.

### C. What one more thing adds, at today's prices, on nights 6 and 8

Rebuild: the clock command above with `--night 6` or `--night 8`. Without `--night` the script picks the first night that runs dry (night 6 on his base); an earlier version of this section printed that night 6 table under a night 8 heading. Each line adds one thing to his base of that night and gives the three answers again (lower is better). A tier line takes one tower of that kind to that tier.

#### C6. Night 6 (today: pay 0.29, kill 0.80, deliver 1.76)

| Choice | cost, wood | cost, other | pay | kill | deliver | what changes |
|---|---|---|---|---|---|---|
| one more arrow tower | 40 | - | 0.29 | 0.78 | 1.74 (over) |  |
| one arrow tower to Braced | 40 | - | 0.28 | 0.79 | 2.37 (over) | damage x1.25, rate x1.4; stock the same |
| one more volley tower | 61 | - | 0.29 | 0.79 | 1.78 (over) |  |
| one volley tower to Stone | 40 | 24 stone | 0.29 | 0.80 | 1.76 (over) | damage x1.4, rate x1.1, range x1.1; stock the same |
| one volley tower to Iron | 0 | 60 coal, 60 iron ore, 60 stone | 0.29 | 0.79 | 1.72 (over) | damage x1.6, rate x1.25, range x1.2; stock the same |
| one more ballista mast | 71 | - | 0.29 | 0.75 | 1.61 (over) |  |
| one ballista mast to Stone | 50 | 32 stone | 0.17 | 0.77 | 1.68 (over) | damage x1.4, rate x1.1, range x1.1; stock the same |
| one ballista mast to Iron | 80 | 80 coal, 80 iron ore | 0.17 | 0.75 | 1.59 (over) | damage x1.6, rate x1.25, range x1.2; stock the same |
| one more lumber camp on the tower belt | 45 | - | 0.24 | 0.80 | 1.30 (over) | +1.00 wood a second on the belt (the night's average a camp) |
| one more mine | 45 | - | 0.29 | 0.80 | 1.76 (over) | stone only: changes pay when a tower shoots a stone feed |

In one line: on night 6 one more camp on the tower belt is the best buy for supply (deliver 1.76 to 1.30 for 45 wood); nothing on the list alone takes the night under 1.0.

#### C8. Night 8 (today: pay 0.45, kill 1.32, deliver 5.25)

| Choice | cost, wood | cost, other | pay | kill | deliver | what changes |
|---|---|---|---|---|---|---|
| one more arrow tower | 40 | - | 0.45 | 1.29 (over) | 5.33 (over) |  |
| one arrow tower to Braced | 40 | - | 0.43 | 1.30 (over) | 7.65 (over) | damage x1.25, rate x1.4; stock the same |
| one more volley tower | 61 | - | 0.45 | 1.31 (over) | 5.38 (over) |  |
| one volley tower to Stone | 40 | 24 stone | 0.45 | 1.31 (over) | 5.25 (over) | damage x1.4, rate x1.1, range x1.1; stock the same |
| one volley tower to Iron | 0 | 60 coal, 60 iron ore, 60 stone | 0.45 | 1.31 (over) | 5.17 (over) | damage x1.6, rate x1.25, range x1.2; stock the same |
| one more ballista mast | 71 | - | 0.45 | 1.22 (over) | 4.25 (over) |  |
| one ballista mast to Stone | 50 | 32 stone | 0.39 | 1.26 (over) | 4.68 (over) | damage x1.4, rate x1.1, range x1.1; stock the same |
| one ballista mast to Iron | 80 | 80 coal, 80 iron ore | 0.27 | 1.22 (over) | 5.49 (over) | damage x1.6, rate x1.25, range x1.2; stock the same |
| one more lumber camp on the tower belt | 45 | - | 0.38 | 1.32 (over) | 3.75 (over) | +0.67 wood a second on the belt (the night's average a camp; winter trees) |
| one more mine | 45 | - | 0.45 | 1.32 (over) | 5.25 (over) | stone only: changes pay when a tower shoots a stone feed |

In one line: on night 8 one more camp on the tower belt is still the best buy for supply (deliver 5.25 to 3.75 for 45 wood), one more ballista mast next (4.25, and the best for kill, 1.22); a Braced arrow tower makes deliver worse (7.65), because firing 1.4 times as fast empties the same stock sooner. A second stock (what he asked: "it has a cache") is not in any tier row today: the tier rows change damage, rate, range and life, never storeMax.

#### Why one Stone ballista drops pay from 0.29 to 0.17 on night 6

- Pay counts the ideal: every monster killed by the tower kind that spends the least wood on it, as if that one kind did all those kills. One Stone mast is a new kind, so it takes every kill it does cheaper.
- The big saving is whole bolts on runners. A runner has 60 life. A plain bolt does 70, times 0.7 (the mast is poor on swarms) = 49, so 2 bolts (2 wood) a runner. A Stone bolt does 70 x 1.4 x 0.7 = 68.6, so 1 bolt (1 wood). Night 6 has 139 runners: 278 wood becomes 139.
- The rest is small: the husks, the ox and the exploders get cheaper by 13 wood together. Need goes from 377 to 225 wood against 1,320 made: 0.29 to 0.17. The Iron mast gives the same 0.17 because runners were already at 1 bolt.
- On night 8 the same step gives only 0.45 to 0.39 (need 510 to 450 wood against 1,140 made): 128 of its 150 runners have 72 life there (the night's life scale), above the Stone bolt's 68.6, so they stay at 2 bolts; only 22 runners at 60 life drop to 1. The Iron bolt (70 x 1.6 x 0.7 = 78.4) clears 72 too, which is why Iron gives 0.27 on night 8.
- So read pay's move as a direction: in the game one Stone mast cannot kill every runner of the night; the 0.17 is the most it could save, not what it will save.

### Where this model is weak

- One target per shot: the volley tower's splash is under counted the most.
- Every tower sees every monster: the biggest error on his base (see the proof above).
- A monster that arrives breaks nothing; lost towers and a burnt belt only come in through --base and --cut-from.
- Every tower of a kind gets the same share of the belts; in the game the first tower on a belt eats first.
- Camps on the belt give the night's average cut; the pile behind an unloader never runs out.
- The day's trickle is left out of kill and deliver (towers fill up again by day); pay counts it.

## Every number from the rows (25 Nov, card calculator-rows, BRIEF-next-build C0)

His words: "make sure that the calculator gets values from the source of truth and not what we give here". Done: change a row and the tables follow, with no edit to the calculator.

- What changed in content/economy.py and content/economy_time.py: 25 numbers that were typed in or hid a missing row now come from the rows. The ones the game needs to load (nightCapSeconds, enemyHpScale, enemyCountScale, armorLeavesAtLeast, daySeconds, duskSeconds, the belt's speed and spacing, the unloader's itemsPerSecond, the day trickle's two numbers in waves.json, each extractor's fewNodes) stop the calculator with the field's name when missing, as the game would. The ones the game reads with a default of its own get that same default, listed with its sim/ line in RULE_DEFAULTS at the top of content/economy.py.
- Fixed while at it: a node's maxAmount was 40 when not written (the game says 0), a tower's hopperMax 0 (game 10), a rock's secondsPerItem 6 (game: the mine's own), a monster's speed 1 (game 3), a season's regrowMultiplier always 1 (game: 1 only with woodsRegrow), enemyCountScale rounded (game rounds up), stockScale on a tier ignored (game rules 119 scales the store). None of these moved a number today because today's rows write every one of them.
- Camps and mines are told apart by the rule's own word fewNodes (above 0 a camp, 0 a mine), no longer by maxByLevel: map's live content just gave the mine a maxByLevel, which would have made the calculator lose the mine.
- Proof nothing moved: 11 runs before and after (his 18:23 base on today's rows and on 1ac41246, the night 8 what-if, the clock and stone defaults, the four tables, the stone tables, the check against run A). Every number is the same. The lines that changed are words only: the header lists the --set used, the walk times list every kind the shown nights send (was four typed names), the mine choice no longer says "stone only", the tier rule says stockScale exists, the rock rules print their numbers from the rows (they had hidden a 60 rock beside the 1,200 ones), run A's gap reads A's own 2,081.2 from its log (+0.01 became -0.00). Rebuild: bash tmp/economy/c0/run_all.sh <folder>, with OLD="$(cat tmp/economy/c0/old-rows.txt)" for the old exports.
- Old exports (1ac41246, b41e48cf) predate rows the game now needs: they run with tmp/economy/c0/old-rows.txt, the --set values the old calculator silently assumed.
- Formulas, which sim file each mirrors: the hit (sim/Core/World.Towers.cs line 589 to 608, World.ArmorFloor.cs), the store (World.TierStock.cs), reload and damage tech (sim/Game/Sim.Tech.cs line 129 to 139), regrowth (World.Structures.cs line 861, Sim.cs line 679), a camp or mine's cut (World.Belts.cs line 34), the belt (World.Belts.cs line 316), the day trickle (Sim.NightTrials.cs line 95 to 111), wave counts (Sim.cs line 977). All named in the printed "Not a row" list.
- Drift test, sim-tests/Game/EconomyDriftTests.cs: it runs economy.py --drift on the content the tests read and plays the same cases in the rules. 5 cases, all pass: 300 hits (every tower feed on every plain monster), 15 hits at armour 3 with the floor, a quarry growing back in winter for 60 s (1.834 both), a mine's minute (10 stone both), a belt in all four seasons. It caught one thing on its first run: the skull colossus takes hits only from towers ("onlyTowersHurt"), so the test hits as a standing tower.
- Self-check, python3 -I content/economy.py --self-check: every row field read with a number default must use the game's own default (an injected maxAmount 40 is caught), and halving the quarry's secondsPerItem in a copy doubles what a mine digs in the stone tables (0.278 to 0.556). A scan of every number in the two files was tried and dropped: too many false alarms (table widths, run A's facts, regex groups).
- Not changed, for the lead: --armour, --rocks, --rock-regrow, --rock-purity, --tempo and --count still try numbers besides --set (map uses them today, the brief says same options). They could become --set shorthands in C. The road to 19 m from the fire is copied from content/check.py check_breach (map's file); one shared function there would end the copy. The rock shot's fullUpToHp (catapult) is not in the calculator's hit yet; the drift test leaves those feeds out.
