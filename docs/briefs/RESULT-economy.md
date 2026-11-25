# Result: economy calculator, part 1 (feed-the-towers-pages, 25 Nov 2026)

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

