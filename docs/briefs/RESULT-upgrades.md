# Result: upgrade rows and the target (feed-the-towers-map, 25 Nov 2026)

Tool: content/economy_time.py on the live rows, abbey map, 6 camps (4 on the tower belt), no unloader. Figures are pay / kill / deliver per night (1.0 is the limit). Reproduce: tmp/target-balance/bases.sh "<base>" [--item ...].

## Stock each tower really gets (rounded down)

| Tower | Plain | Plank x1.2 | Stone x1.5 | Iron x2 |
|---|---|---|---|---|
| arrow tower (arrows, 3 shots an item) | 30 | 36 | 45 | 60 |
| volley tower (2 shots an item) | 8 | 9 | 12 | 16 |
| ballista (1 shot an item) | 6 | 7 | 9 | 12 |

## The two bases (both on stone arrows, all three towers)

Base W: 20 towers taken to the stone step (10 arrow, 6 volley, 4 ballista). Base P2: twice as many plain towers, 40 (20, 12, 8). Camps and belts the same.

| Night | W (20 at stone) | P2 (40 plain) |
|---|---|---|
| 1 | 0.07 / 0.04 / 0.05 | 0.07 / 0.03 / 0.05 |
| 3 | 0.21 / 0.12 / 0.10 | 0.21 / 0.11 / 0.09 |
| 5 | 0.49 / 0.32 / 0.16 | 0.49 / 0.29 / 0.27 |
| 7 | 0.71 / 0.47 / 0.28 | 0.72 / 0.42 / 0.48 |
| 8 | 0.61 / 0.48 / 0.55 | 0.63 / 0.44 / 0.70 |
| 9 | 0.87 / 1.08 / 2.95 | 1.02 / 0.98 / 6.00 |

Same budget, smaller bases (16 upgraded against 32 plain): night 8 kill 0.62 against 0.57, deliver 0.64 against 0.82; night 9 kill 1.39 against 1.27, deliver 3.74 against 7.04. So an upgraded tower fires about the same as two plain ones (a little less, 1.82 against 2) and runs dry about half as fast: that is what the stock and the wood per kill buy.

Taken to iron (20 towers, base lines in the same style): night 8 0.60 / 0.37 / 0.38, night 9 0.84 / 0.82 / 1.09, the only base that nearly passes night 9. Wood only (plain wood arrows, 40 plain towers): fails on 5 (deliver 1.36) and 6 (kill 1.02), as step C chose.

## Against the target

- Held: well built never over 1.0 on nights 1 to 8 (W peaks 0.71 pay, 0.55 deliver); P2 passes 1.0 only on night 9 (deliver 6.0, supply, which camps, belts or more stock would fix); wood only fails from night 5 to 6.
- Night 9: W is over (kill 1.08, deliver 2.95). Kill passes at 23 towers at stone (0.89) but deliver stays over (2.11; 28 towers: kill 0.74, deliver 1.49, still over): night 9 supply is the wall at stone. Iron passes: 24 towers at iron give 0.84 / 0.67 / 0.92.
- NOT reached: about 0.85 on nights 5 to 8 for the well built base. It sits at 0.3 to 0.55 (kill and deliver), pay 0.5 to 0.7. To reach 0.85 the waves of nights 5 to 8 would need to grow by about x1.5 (night 8) to x2.7 (night 5). That would put wood only far over on nights 5 to 8 (today it already fails 5 and 6) and goes against step C's shape (wood short, strained on 5). I did not force it; one call for the lead and him.

## Mine limit (stone mines 4 at level 2, 8 at level 3)

Base W with stone arrows, pay by night with 3, 4, 5 and 8 mines (pay includes wood):

| Mines | n3 | n4 | n5 | n6 | n7 | n8 | n9 |
|---|---|---|---|---|---|---|---|
| 3 | 0.14 | 0.21 | 0.32 | 0.38 | 0.47 | 0.41 | 0.58 |
| 4 | 0.11 | 0.16 | 0.24 | 0.28 | 0.35 | 0.30 | 0.43 |
| 5 | 0.09 | 0.12 | 0.19 | 0.23 | 0.28 | 0.24 | 0.43 |
| 8 | 0.06 | 0.09 | 0.13 | 0.16 | 0.20 | 0.20 | 0.43 |

Stone never gates this base, even at 3 mines. From 4 mines up night 9 is held by wood (0.43 floor), not stone. So 4 and 8 are safe; the limit is not what binds yet.

## Fire and life

- Life: plank x1.25, stone x2, iron keeps x2 (hpScale 1.25, then 1.6, then 1.0, each a share of the step before).
- Fire: stone and iron are a material: no burning at all, and the dragon breath does a tenth to them (breathStoneScale 0.1, World.Bosses.cs FlameOnBuildings). Nothing extra needed on the step rows.
