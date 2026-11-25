# Result: numbers typed outside the rows (feed-the-towers-map, 25 Nov)

Reading only, nothing edited. Item 5 of the brief (saved games and replays) was dropped by feed-the-towers-lead on his word, so it is not covered. Paths in this file are relative to /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide and every line was read in place before it was listed. "Sure" is high (read the line and the use), medium (read the line, use inferred), low (guess at what it does).

## Top five (most likely to be tweaked, and the plainest wins)

1. Flight speed of every shot (arrow 24, frost 16, rock 12, pots 12) is a table in sim/Game/Content.cs:225, and no row has a projectileSpeed field, so no tower, feed or unit row can change how fast its shot flies. The reader already supports a row field (Content.cs:1102), so this is only moving the table into rows.
2. Ballista bolt line: it hits things within 4 m of the line and 0.75 m wide (sim/Core/World.Towers.cs:510), typed in the rules, no row.
3. Take down takes half the build time and a frame stands at 10 percent hit points (sim/Core/World.Sites.cs:216 and :31), typed in the rules, no row.
4. Lightning jump distance is 3 m (sim/Core/Tables.cs:308, ChainRange). Nothing in sim/Game/Content.cs reads a chainRange field at all, so it cannot be edited even by adding the field to a row.
5. Every building repairs at share 0.5 and every flame walker burns a building at 10 a second, because no row writes repairShare (28 of 28 rows rely on the default, Content.cs:723) or burnPerSecondOnBuildings (23 of 23 enemies rely on it, Content.cs:375).

## 1. Balance numbers typed in sim/ (34 entries)

Ordered towers and feeds, camps and belts, unloaders and makers, monsters, waves and days, hero and units, then the rest.

Towers and feeds
- sim/Game/Content.cs:225-229 and :1106, sim/Core/Tables.cs:329. Value: arrow, stoneArrow, ironArrow, fireArrow 24, frost 16, rock 12, firePot 12, icePot 12, flame, arc, holyPulse 0 (lands at once), any other shot 18. Changes: how long a shot is in the air, so what it misses on a moving crowd. Move to: a projectileSpeed field on each shot's row (feeds already allow it). Sure: high.
- sim/Core/World.Towers.cs:510. Value: PierceReach 4, PierceWidth 0.75. Changes: which monsters behind the target a ballista bolt also hits. Move to: ballista_mast row, fields pierceReachTiles and pierceWidthTiles. Sure: high.
- sim/Core/World.Towers.cs:557. Value: RockFloor 4 (a rock never does less than 4 to a big monster). Changes: catapult damage on bosses. Move to: the catapult stone feed, field fullUpToFloor next to fullUpToHp. Sure: high.
- sim/Core/Tables.cs:308. Value: ChainRange 3 m. Changes: how far a lightning arc jumps to the next enemy. Move to: tesla_tower feeds, field chainRangeTiles, and read it at Content.cs:1133. Sure: high (grep finds no reader).
- sim/Core/Tables.Flights.cs:11 with sim/Game/Content.Flights.cs:25-27. Value: tower shots leave 4 m up, unit shots 1.2 m, aim 1 m up on the target. limits.json has none of towerShotFromMetres, unitShotFromMetres, shotAimMetres, and no shotFlights block, so the arcs are unset. Changes: whether a tower can shoot over a wall or hill (line of flight). Move to: limits.json, three fields plus the held tmp/shot-flights.patch shotFlights block. Sure: high that the defaults are in use, medium on what they change.
- sim/Core/World.Towers.cs:50. Value: a dry tower reports every 3 s. Changes: only the warning event. Not balance, listed for completeness. Sure: medium.

Camps, makers, belts, unloaders
- sim/Game/Content.cs:784. Value: fewNodes defaults to 3 for a kind NAMED "lumber_camp", 0 for any other, and no row writes fewNodes. Changes: the camp's pace when it has few trees (reads as 1 wood a second instead of by purity). This is also a kind name typed in code. Move to: lumber_camp row, field fewNodes. Sure: high.
- sim/Game/Content.cs:723 (Tables.cs:424). Value: repairShare default 0.5, written on no row. Changes: how much of a repair a building gets compared with a wall. Move to: each building row, or one limits.json value. Sure: high.
- sim/Game/Content.cs:744, :747, :770, :774, :789. Values: watcher emptySeconds 3, lever pullSeconds 1, outputCap 10 and 1, queueMax 5, itemsPerSecond 1, all by default (28 of 28 rows lack inputCap and queueMax, 27 of 28 lack the rest). Changes: the watcher, lever, unloader and bone-mill pace. Move to: those rows. Sure: medium (the rows that use them may be the ones that do carry the field; the check counted all 28 rows).
- sim/Core/World.Belts.cs:34 and sim/Game/State.cs:535. Value: a camp with few trees ignores the mine-speed tech scale. Changes: tech mine speed on camps. Move to: a word on the camp row. Sure: medium.
- sim/Core/Tables.cs:590-594. Value: belt spacing 0.6, piece hp 30, splitter hp 60, bridge hp 60 in code; the belt row writes speed 2.5, spacing 0.75 and hp 40 so those win. Splitter and bridge hp rely on the code number if their rows lack hp. Sure: medium.

Monsters
- sim/Core/Tables.cs:132 (read at Content.cs:375). Value: burnPerSecondOnBuildings 10 for every one of the 23 enemies. Changes: how fast a fire walker burns a building or wall it touches. Move to: the fire walkers' rows. Sure: high.
- sim/Core/World.EnemyAttacks.cs:522. Value: a wall set alight by touch burns for 5 s at least. Changes: how long a touched wooden wall keeps burning. Move to: the same enemy rows, field touchBurnSeconds. Sure: high.
- sim/Core/World.EnemyTargets.cs:338. Value: BeltBurnSeconds 5. Changes: how long a belt piece burns after a fire walker touches it. Move to: limits.json beltBurnSeconds. Sure: high.
- sim/Core/Tables.cs:107 and sim/Core/World.Dead.cs:22. Value: CorpseSeconds 60. Changes: how long the necromancer can raise a body. Move to: limits.json. Sure: high.
- sim/Core/Tables.cs:225 and :227. Value: carrion kite DiveReach 1.5 m, DiveSight 20 m. Changes: how far the kite sees a belt to dive on. Move to: the kite's dive block in enemies.json. Sure: high.
- sim/Core/World.Bosses.cs:223. Value: a body counts as a trampler when it is 4 tiles wide. Changes: which monsters tread down trees and ignore walls. Move to: enemies row flag trample. Sure: medium.
- sim/Core/World.Roamers.cs:12, :51, :133, :137. Value: roamers see 8 m, wander within a 6 m leash of a rift shelter, pick a new spot every 8 s, stroll at 0.6 of speed. Changes: how roaming day monsters behave. Move to: the roamer block of a map's waves. Sure: medium.
- sim/Game/GameHooks.SiegePush.cs:19, sim/Game/GameHooks.Domes.cs:238 and :254. Value: siege engines roll until the fire is within 0.5 of their reach, a dome shelters within 2 tiles, holder keeps 0.75 in. Changes: siege engine and dome behaviour. Move to: the rows that already hold siegeStepTiles and domeRadiusTiles. Sure: medium.
- sim/Core/World.Throw.cs:86. Value: EscortWaitSeconds 20 (the thrown ox rider waits that long for its thrower). Move to: the thrower's throws block. Sure: medium.
- sim/Core/World.Pile.cs:35 and :252. Value: PileMaxRows 8, a blocked climber retries after 3 s. Changes: how big a runner pile can grow and how often it retries on an iron wall. Move to: the wall row next to pileToClimb. Sure: medium.
- Row fields that rely on a code default for the kinds that use them (checked against each row): sim/Game/Content.cs:399 necromancer and skeleton_catapult lack siegeStepTiles (6), skeleton_catapult lacks siegeHoldSeconds (25); Content.cs:382 bone_drakeling lacks breathUnitBurnSeconds (3); Content.cs:441 bone_archer lacks fireArrowDrawSeconds (3). Sure: high.

Waves, days, seasons
- sim/Game/Sim.cs:1109. Value: GatherRadius 8 m, GatherShareOfDay 0.75 (the night's wave gathers over 75 percent of the day). Changes: when and where the wave stands before dusk. Move to: waves.json or the map's waves block. Sure: high.
- sim/Game/Sim.cs:1018. Value: batchSeconds 10 (the endless swarm comes in batches every 10 s). Move to: the endless block of the map. Sure: high.
- sim/Game/Sim.NightTrials.cs:95. Value: day trickle starts at 25 percent of the day and ends 15 s before dusk. Move to: the day block of waves. Sure: high.
- sim/Game/Content.cs:328, :330, :341, :344, :352. Values with no row in limits.json: nightCapSeconds 300, enemyCountScale, enemyHpScale, enemyDamageScale (all 1), highGroundReachPct 10, shelterPerRift 100, portalSpawnSeconds 2. These rely on code. Changes: night length cap, the three global tuning knobs, high ground range bonus. Move to: limits.json (write them with their present value so they are visible). Sure: high.
- sim/Game/GameSettings.cs:24 and sim/Game/Content.cs:862. Value: code default dusk is 20 s, the row seasons.json writes 30. The row wins today. Sure: high.
- sim/Game/GameSettings.cs:75 and Content.cs:942. Value: after the last night, count growth 1.2, strength growth 1.1, boss hp growth 1.25 when a map has an after-last block. waves.json has no such block. Sure: medium.

Hero, units, hearthfire
- sim/Game/Content.cs:842-843 and :839. Value: hero heals 3 a second, units 2 a second, heal radius 10, all by default; buildings.json hearthfire writes none of heroHealPerSecond, unitHealPerSecond, healRadius. Changes: how fast the fire mends hero and soldiers. Move to: hearthfire row. Sure: high.
- sim/Game/Sim.Commands.cs:250. Value: Recall takes 3 s. Move to: hero.json recallSeconds. Sure: high.
- sim/Game/Sim.Hero.cs:88, :261, :387. Value: hero reaches 1.2 m past a building or node to work on it, stops 2.6 m from a wall, loots a ruin within 2.5 m. Changes: his working reach. Move to: hero.json. Sure: medium.
- sim/Game/Sim.Orders.cs:53. Value: a repair is refused for 3 s after a building was hit. Changes: how soon he can mend a hit building. Move to: limits.json. Sure: high.
- sim/Core/World.EnemyTargets.cs:480 and :10. Value: UnitMeleeRange 3 m (a unit or hero with range up to 3 counts as a melee fighter), BreakerSight 4 m. Move to: limits.json. Sure: medium.

Checklist, advice (a number in code for a sentence in a row)
- sim/Game/Sim.Checklist.cs:61. Value: the "camps" row ticks at 4 camps and 1 mill, while the words say "Build 3 lumber camps and a sawmill" (words.json checklist.camps) and sim/Game/Sim.Advice.cs:92 FewCamps is 3. Three places, two answers. See item 2. Sure: high.

Not listed on purpose (physics of the grid, epsilons, drawing): grid costs 10 and 14, 0.25 cell steps, 1e-4 tolerances, golden angle spreads (World.Belts.cs:150, Sim.Hero.cs:339), the lamp thresholds in sim/Core/World.Lights.cs:10-21 (indicator colours only, see item 2), engine caps in Tables.cs:609-620 (maxEnemies and so on are already in limits.json and the code values are only the unreachable fallback).

## 2. A number in two places (9)

- Camps: 3 in words.json checklist.camps, 3 in sim/Game/Sim.Advice.cs:92, 4 in sim/Game/Sim.Checklist.cs:61 (and a tutorial step asks 3). content/words_audit.py:278 ties the sentence to the guided opening only, nothing ties the code. They disagree today.
- Dusk length: 30 in content/seasons.json, 20 in sim/Game/GameSettings.cs:24 and Content.cs:862. No check; the row wins so it only bites if the row loses the field.
- Hero aura: 12 m and 10 percent in content/hero.json (auraRadius, auraSpeedBonus), typed again in words.json heroAura.what, and "15 m" in the tech row's line beside its amount 15. content/words_audit.py ties the hero ones; the tech line and amount are two typed copies in one row (35 tech lines type their amount, same shape).
- Gates against walls: content/buildings.json gate_stone repairPerItem 800 against stone 1200, gate_reinforced 700 against reinforced 2000, gate costs typed separately from the wall costPerTile. Gate hit points equal the wall's. No check ties them.
- Hearthfire healPerSecondByDay: written at the row top and again in each level of content/buildings.json. No check.
- Indicator times: "Nothing arrived for 10 s" in unity/Assets/Hollowtide/UI/Scripts/LightWords.cs:31 is the 200 ticks of LightWindowTicks in sim/Core/World.Lights.cs:10. A test (UI/Check~/LightWordsTests.cs:34) fixes the sentence, not the number.
- Hearthfire size: tiles 6 in content/buildings.json, tiles 2 in unity/Assets/Hollowtide/World/Resources/World/Looks.json (building look). Probably a drawing size, but nothing says so.
- Counters: content/counters.json and content/counters-page.json hold hp, damage, hits and ammo per kill worked out from the rows (content/counters.py makes them). Stale the moment a row changes until the script is run again; no check found.
- Feed store against item: a feed's storeMax must be at least its shotsPerItem or the tower refuses the item for ever (STATE-map.md, scarce ammunition). content/audit.py and content/economy.py mention storeMax; I did not confirm one check refuses the bad case.

## 3. Sentences that type a number a row holds

content/words_audit.py (check 11, claims) already ties every number in building cards, wall cards, words.json, tech lines, the tutorial and the screens' fixed sentences to a row, and fails on a number no check knows. So the gaps are the texts it does not read:

- content/enemies.json what, special, beats, counter lines (not in the audit's list). Typed numbers: runner and runner_baby "three deep" (the pile rule, a wall row field) and "a third of its life" (hp 20 against 60), necromancer "a meteor every 7 s" (the row says 0.25 a second plus a 3 s windup, so 7 s is worked out by hand), shield_husk "up to 10 monsters" (domeCapacity 10) and "cracks it open for 3 s" (domeCrackSeconds 3), ram_carrier "three times as fast", golem "twice as hard", rift_ox "in one blow".
- content/buildings.json passives lines (the audit reads "what" only): "Its rock cracks a dome for 3 s", "Rams hit it three times as hard", "Bosses hurt it half as much" (bossTakes 0.5).
- content/advice.json (not read by the audit): "one for every 4 trees", "twice as hard", "in three rushes", "two armoured husks".
- content/words.json moons.fullMoon.what: "a fifth more health, nearly a third more damage" against the full moon numbers in content/limits.json enemyForms. Audited only if the claims check knows the words, I did not confirm.
- content/buildings.json what lines for the arrow tower, volley tower, ballista and catapult carry the per-item shots ("1 = 3 arrows", "1 wood is 1 bolt, 1 stone arrow is 6"); I checked all four against shotsPerItem in the rows and they match today, and the audit covers them.
- Sawmill, mason, stick maker, point maker and combiner cards match their recipes today (checked by hand).
- Screens: unity/Assets/Hollowtide/UI/Scripts/DrawPlan.cs:56 "You play at about 46 m" (camera height typed in a sentence), LightWords.cs:31 "10 s" (item 2). The rest of the screens' numbers come from rows.

## 4. Read once at build, called balance by a player

Looks.json (unity/Assets/Hollowtide/World/Resources/World/Looks.json) holds drawing only: model sizes, gait periods, wallTall 1.3, wall piece length, effect intervals, follow distances. None of it changes damage, speed or cost. One to watch: hearthfire tiles 2 (item 2). Nothing else in Resources or Poses is balance. The ground truth for reload is the rows.

What does NOT reach the game on reopening: unity/Assets/Hollowtide/Bridge/ContentSource.cs:44-73 reads the folder when it is set and otherwise falls back to the baked Resources/Content copy (the web build, or a Mac build with no folder), and the screens' focus.json is read from Resources only (icons, no balance). So a Mac game started from the repo sees every row edit; a web build needs a rebuild. The numbers in item 1 never reach the game by editing a row, which is the whole of item 1.

Defaults the rows rely on today (no field written, the code number is used): see item 1 under Waves (7 limits fields), Camps (fewNodes, repairShare, outputCap, queueMax, itemsPerSecond, emptySeconds, pullSeconds), Monsters (burnPerSecondOnBuildings on all 23, four row gaps), Hearthfire (three heal fields). The hero row writes every field and relies on nothing.
