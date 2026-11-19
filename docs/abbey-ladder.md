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
| 4 | ember drake, domes over archers (full moon) | 17 of 25 | 3 of 9 | 410 | none |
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
