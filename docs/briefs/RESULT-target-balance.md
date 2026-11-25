# Result: target balance (feed-the-towers-map, 25 Nov 2026)

What was chosen, in three lines. Night row counts (the night's own rows, bosses, day rows and night 9's catapults untouched) are multiplied on nights 4 to 7 only: night 4 x1.2, night 5 x1.35, night 6 x1.25, night 7 x1.4. They are set in content/night_rows.py (SCALE), the map is rebuilt with content/safe_map.py. Why: on his 18:23 base (21 arrow, 12 volley, 7 ballista, 6 camps, 4 on the belt, armour 3 and the minimum-1 hit in) the kill share goes to 0.61, 0.91, 1.07, 1.27 on nights 4 to 7, inside the shape asked for (4 at most 0.70, 5 about 0.90 to 1.0, 6 about 1.0 to 1.1, 7 1.2 to 1.35). Nights 1 to 3 are untouched; nights 8 and 9 stay as they are (kill 1.32 and 2.94, inside 1.6 and 3.0), since they already reach the target without a change; stone in every tower brings night 7 kill to 0.44, far under 1.0.

How to read it: pay is wood (and stone) needed over made, kill is the hardest 20 seconds of life reaching the towers over what the towers take off, deliver is the tower kind closest to running dry (1.0 or more is dry). Tool: content/economy_time.py, base arrow_tower=21,volley_tower=12,ballista_mast=7,camps=6,belt_camps=4,unloaders=0 (belt_camps 4 reproduces the lead's nights 4 to 6 exactly; his nights 7 to 9 deliver figures differ, the kill figures match on all six). Single target numbers: splash and pierce do better in a crowd than shown. Known faults of the clock: every tower sees every monster, night 6 looks dry about 15 seconds early.

Armour: 3 on the three armoured kinds (husk, golem, ram carrier) is written but HELD, not landed: the rules do not have the minimum-1 hit yet (core, BRIEF-upgrades section 5), and without it a wood volley does 0 to armour 3 and two live tests go red (BuildingMatrixTests volley wood on a husk, GolemCutTests). With the minimum-1 hit the numbers below hold. The rows to land with it are in tmp/target-balance/armour-hold/ (enemies.json armor 3 and the two special lines, buildings.json "push through armour" on the arrow and volley stone arrow text); the card already shows "Armour N" (unity/Assets/Hollowtide/UI/Scripts/FocusOrders.cs line 265), nothing for screens. The calculator reads the floor from content/limits.json "armorLeavesAtLeast": 1 (added). What a hit does on armour 3 with the floor: arrow wood 2 becomes 1 (half), volley wood 2.5 becomes 1 (two fifths), arrow stone 6 becomes 3 (half), volley stone 7.5 becomes 4.5 (three fifths), ballista bolts are pierce and ignore armour. So armour 3 does not give "wood a quarter, stone three quarters": wood keeps half and stone half to three fifths. Husks come on night 4, so no armoured monster in nights 1 to 3.

Before, armour 3 only, and after (the stone recipe is 3 wood and 1 stone in the two right columns, 2 wood and 1 stone in the left one):

### wood

| Night | Before: his 18:23 content (1ac41246), armour 0, today's waves: pay / kill / deliver | Armour 3 and the floor, today's waves: pay / kill / deliver | Armour 3 and the floor, the chosen waves: pay / kill / deliver |
|---|---|---|---|
| 1 | 0.04 / 0.10 / 0.09 | 0.04 / 0.10 / 0.09 | 0.04 / 0.10 / 0.09 |
| 2 | 0.09 / 0.27 / 0.25 | 0.09 / 0.27 / 0.25 | 0.09 / 0.27 / 0.25 |
| 3 | 0.12 / 0.32 / 0.30 | 0.12 / 0.32 / 0.30 | 0.12 / 0.32 / 0.30 |
| 4 | 0.16 / 0.48 / 0.72 | 0.16 / 0.52 / 0.72 | 0.18 / 0.61 / 0.86 |
| 5 | 0.22 / 0.64 / 0.77 | 0.22 / 0.69 / 0.82 | 0.29 / 0.91 / 1.61 |
| 6 | 0.29 / 0.80 / 1.76 | 0.29 / 0.85 / 1.89 | 0.34 / 1.07 / 3.47 |
| 7 | 0.32 / 0.92 / 1.36 | 0.32 / 0.92 / 1.40 | 0.42 / 1.27 / 3.59 |
| 8 | 0.45 / 1.32 / 8.25 | 0.45 / 1.32 / 8.42 | 0.45 / 1.32 / 8.42 |
| 9 | 1.10 / 2.94 / 10.92 | 1.10 / 2.94 / 10.92 | 1.10 / 2.94 / 10.92 |

### stone arrows in all towers

| Night | Before: his 18:23 content (1ac41246), armour 0, today's waves: pay / kill / deliver | Armour 3 and the floor, today's waves: pay / kill / deliver | Armour 3 and the floor, the chosen waves: pay / kill / deliver |
|---|---|---|---|
| 1 | 0.03 / 0.03 / 0.05 | 0.07 / 0.03 / 0.05 | 0.07 / 0.03 / 0.05 |
| 2 | 0.03 / 0.09 / 0.09 | 0.17 / 0.09 / 0.09 | 0.17 / 0.09 / 0.09 |
| 3 | 0.04 / 0.11 / 0.09 | 0.21 / 0.11 / 0.09 | 0.21 / 0.11 / 0.09 |
| 4 | 0.05 / 0.17 / 0.13 | 0.27 / 0.17 / 0.13 | 0.32 / 0.20 / 0.17 |
| 5 | 0.07 / 0.22 / 0.22 | 0.38 / 0.23 / 0.22 | 0.49 / 0.31 / 0.36 |
| 6 | 0.09 / 0.28 / 0.28 | 0.48 / 0.29 / 0.33 | 0.58 / 0.36 / 0.41 |
| 7 | 0.10 / 0.32 / 0.29 | 0.54 / 0.32 / 0.29 | 0.72 / 0.44 / 0.48 |
| 8 | 0.12 / 0.46 / 0.74 | 0.63 / 0.46 / 0.74 | 0.63 / 0.46 / 0.74 |
| 9 | 0.18 / 1.04 / 2.48 | 1.02 / 1.04 / 6.88 | 1.02 / 1.04 / 6.88 |
