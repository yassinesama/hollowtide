# Abbey ladder, night by night

How each abbey night plays against Yassine's own base, so the next change can be compared with this one. Kept by shift-content.

## How it is measured

- Map: the abbey as it ships (the south rift in the bottom right corner since 121f50df).
- His base: rebuilt from his 02:06 run (2026-11-19-020635-abbey) with the "his style base" tool in tools/headless (README there). Nights 1 to 6 use his base at that night's dusk (ticks 3497, 7638, 11799, 15689, 20714, 24460); nights 7 to 12 use his night 6 base, his last save.
- Towers kept full of stone arrows (sim's DebugKeepHoppers), focus as he plays (ballista strongest, volley lowest life, arrow towers archers), the hero guarding the towers with his bow, archers first (sim's DebugHeroGuard, within 6 m). A lost night prints sim's margin: damage to the fire by kind, over the night and its last 10 s, and what was alive near the fire when it fell.
- A night is right when it holds, or is lost only to a boss or two. It is too hard when a crowd reaches the fire. When the fire falls, the margin is what was alive within 15 m of it.
- One run a night: the sim is not noisy, but small changes tip a night (night 9 has been lost once and held once).

## 19 Nov night, after 92dca7c3

Archer reach 13, night 2's archers mixed into the first runners, night 3's exploders in two groups behind the pile, catapult escorts (sim rules 71), Shield giant at size 2.2 with its 3 m club (rules 70). Hero guard and full towers (sim 4fd386b5).

| Night | New | Walls lost | Towers lost | Fire lowest | Left at dawn |
|---|---|---|---|---|---|
| 1 | runners in rows (bats by day) | 0 of 16 | 0 of 5 | 500 | none |
| 2 | hounds (archers by day, at night mixed into the runners) | 1 of 24 | 1 of 7 | 500 | none |
| 3 | exploders, two groups behind the pile | 6 of 23 | 0 of 8 | 500 | none |
| 4 | ember drake, domes over archers (full moon, counts at 110% since cad9f448) | 13 of 25 | 3 of 9 | 500 | none |
| 5 | two oxen, husks | 15 of 32 | 0 of 11 | 500 | none |
| 6 | ram carriers under domes, skeleton catapults with escorts | 12 of 32 | 0 of 11 | 500 | catapults and escorts (35, 5340 life) |
| 7 | bone dragon | 13 of 32 | 0 of 11 | 500 | 4 catapults |
| 8 | kites, rift mother (full moon) | 10 of 32 | 0 of 11 | 500 | 4 catapults |
| 9 | necromancer (counts at 60%) | 14 of 32 | 1 of 11 | 500 | 5 |
| 10 | skull colossus (counts at 75%) | 15 of 32 | 0 of 11 | 500 | 26 |
| 11 | mix: hounds, rift mother (counts at 90%) | 13 of 32 | 2 of 11 | 500 | 5 |
| 12 | mix: colossus and ox, blood moon (counts at 75%) | 23 of 32 | 7 of 11 | 500 | 3 |

Lost before the trims (same night): night 9, 38 runners and an ox the necromancer raised (2851 life) at the fire, at 75%; night 11 held at fire 35 at 90% before the escorts; nights 10 and 12, crowds of 23 and 34 runners at full size.

What carries the pressure: archers under the Shield giants' domes shooting towers first (reach 13: at 12 they never shot, at 14 nights 4 and 9 were lost); catapults throwing their escorts over the walls; the colossus breaking towers on nights 10 and 12; the drake burning wood on night 4.

Nights 2 and 3 are the teaching nights (first archers, first exploders): design keeps their counts and makes them teach with their own kind.

## Sim rules 72 (aad63bb4): runners spread along the whole wall

Nights 1 to 5 rerun at cad9f448. Nights 1, 2, 3 and 5 play as above. Night 4 was lost at 130%, to 10 runners (468 life) at the fire, so it is now 110%. The pile is no longer all or nothing: on his night 1 base, 177, 295 and 472 runners all spread along his 16 piece wall line, never stack three deep and die to his 5 towers, so night 1 costs him nothing at any of those counts. A runner night alone cannot cost him a wall while his line is that long; the pile now threatens only a short wall or ground that packs runners.

## Ballista impales flyers, one target on the ground (a6dfe835, sim rules 73)

Rerun of nights 2 to 12 on his rebuilt bases. With the ballista no longer thinning ground crowds, nights 8 to 12 were lost to crowds at the fire (night 8: 12 runners and 3 kites, 444 life; 9: 50 runners and an ox, 3265; 10: 27 runners, 1053; 11: 4 runners, 2 rams and 3 Shield giants, 287; 12: 28 runners and the colossus, 1235). Each was trimmed by 15% a try until it held.

| Night | Counts | Walls lost | Towers lost | Fire lowest |
|---|---|---|---|---|
| 2 | as before | 1 of 24 | 1 of 7 | 500 |
| 3 | as before | 7 of 23 | 0 of 8 | 500 |
| 4 | 110% | 15 of 25 | 3 of 9 | 500 |
| 5 | as before | 15 of 32 | 2 of 11 | 500 |
| 6 | as before | 16 of 32 | 7 of 11 | 500 |
| 7 | as before | 16 of 32 | 5 of 11 | 500 |
| 8 | 85% | 14 of 32 | 1 of 11 | 500 |
| 9 | 51% | 24 of 32 | 8 of 11 | 10 |
| 10 | 64% | 24 of 32 | 7 of 11 | 500 |
| 11 | 77% | 20 of 32 | 7 of 11 | 500 |
| 12 | 54% | 18 of 32 | 7 of 11 | 500 |

## Catapults walk on (sim rules 74), nights 6 to 12

Catapults now walk until something is in reach, shoot towers first and throw every escort. Lost before the trim: night 10 at 64%, 36 runners (1667 life) at the fire; night 11 at 77%, 23 runners (757); night 12 at 54%, 20 runners (776).

| Night | Counts | Walls lost | Towers lost | Fire lowest |
|---|---|---|---|---|
| 6 | as before | 20 of 32 | 7 of 11 | 500 |
| 7 | as before | 19 of 32 | 7 of 11 | 500 |
| 8 | 85% | 13 of 32 | 0 of 11 | 500 |
| 9 | 51% | 23 of 32 | 8 of 11 | 290 |
| 10 | 54% | 18 of 32 | 7 of 11 | 500 |
| 11 | 65% | 23 of 32 | 8 of 11 | 500 |
| 12 | 46% | 20 of 32 | 7 of 11 | 500 |

Every late night now costs him 7 or 8 of his 11 towers, so his night 6 base is near its limit from night 6 on. The trims keep getting deeper (night 12 is under half its written counts) because each new rule (archers on towers, the ballista on one ground target, catapults that walk on and throw) lands on the same night 6 base; a base built for those nights will read them differently.

## Nights 7 to 12 on an extended base (e59c4e83), provisional

Design's call: the trims against his bare night 6 base were eating the design (night 12 under half), so nights 7 to 12 are back at their written counts and sized against his night 6 base grown at his own pace. From nights 1 to 6 he went 5, 7, 8, 9, 11, 11 towers, mostly ballistas, raised seven to stone on night 6, began plank and ironbound walls, and reached base level 3 on night 4. content/extend_base.py grows it each night past 6 by one tower in his mix (ballista, arrow, ballista, volley, ballista, arrow) by his plateau group, two towers a level up, and four wooden wall pieces to stone. The bases are in content/his-bases (n1 to n6 his own, n7 to n12 extended). These nights are provisional until he plays that far; then they are resized on his real saves.

| Night | Counts | His base | Walls lost | Towers lost | Fire lowest |
|---|---|---|---|---|---|
| 7 | 100% | 12 towers | 16 of 32 | 5 of 12 | 500 |
| 8 | 100% | 13 towers | 13 of 32 | 2 of 13 | 500 |
| 9 | 100% | 14 towers | 19 of 32 | 10 of 14 | 500 |
| 10 | 100% | 15 towers | 16 of 32 | 8 of 15 | 500 |
| 11 | 100% | 16 towers, 1 iron | 15 of 32 | 4 of 16 | 500 |
| 12 | 100% | 17 towers, 2 iron | 17 of 32 | 13 of 17 | 500 |

Nights 1 to 6 stay as above (his own saves).


## 19 Nov morning: archers weaker, one dragon, blood moon on night 9

His calls, through design: the bone archer has less life and a shorter reach so more of his towers reach it; night 2 lighter for a newcomer; no ember drake, the bone dragon is the only dragon (first on night 4, weaker); the blood moon comes once, on the last night of winter.

- Bone archer: life 70 (was 100), reach 12.5 (was 13). Reach searched at 13, 12.5 and 12.25 with life 70: 12.5 is the lowest where archers in the open still shoot on every night (night 4: 3 of them, night 9: 14) and archers under a dome still cost towers. At 12.25 night 4's archers were nearly harmless (2 shots in the open, 13 of 23 died before shooting, no tower lost).
- Night 2 at 3.0 (was 3.55), judged on a beginner base (his night 1 base: 5 towers, a short wooden wall).
- Night 4: the bone dragon at a quarter of its life (4800 x 0.25 = 1200, near the old drake's 1000), counts at 93.5% (trimmed when the dragon got bigger). The ember drake is out of the abbey and out of the boss pool past night 12; its row stays, unused.
- Moons: full on nights 4, 8 and 12; blood on night 9 only (3 nights a season: winter is nights 7 to 9). Night 9 is 300 runners with domes, rams, catapults, exploders, kites and the necromancer.

| Night | Base | Walls lost | Towers lost | Fire lowest | Archers |
|---|---|---|---|---|---|
| 1 | beginner (n1) | 0 of 16 | 0 of 5 | 500 | none |
| 2 | beginner (n1) | 0 of 16 | 1 of 5 | 500 | 16 shot, 14 died before shooting |
| 3 | beginner (n1) | 0 of 16 | 0 of 5 | 500 | 3 shot |
| 4 | his n4 | 17 of 25 | 1 of 9 | 500 | open 3, under a dome 12 |
| 6 | his n6 | 16 of 32 | 7 of 11 | 500 | open 8, under a dome 15 |
| 7 | extended n7 | 16 of 32 | 6 of 12 | 500 | open 3, under a dome 8 |
| 9 (blood moon) | extended n9 | 16 of 32 | 8 of 14 | 500 | open 14, under a dome 24 |

Before these changes night 2 put out a beginner's fire (archers 100 life, reach 13, counts 3.55).
