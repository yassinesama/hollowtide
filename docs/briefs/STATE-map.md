# feed-the-towers-map: state, 24 Nov

Files: content/ (rows, maps and their makers). The abbey's hand-set nights live in content/night_rows.py; read a built map back with content/show_nights.py <commit>:content/maps/abbey.json <nights>.

## Fish, barracks and the soldiers, 27 Nov (FTT-313, 308, 329, 333, 334, 347; all landed, in review)

- Fish item, pond node (secondsPerItem 6), fishing machine row (extractor on a pond, 4 per deposit by the rules' minesPerDeposit), one pond on the abbey (content/hand_maps.py ABBEY_PONDS). Tests: sim-tests/Game/FishingMachineTests.cs. The building matrix retries an extractor with no node on the abbey.
- Barracks row (level 2, 90 wood + 10 plank): garrison list, ring alertTiles 30 and leashTiles 36 (FTT-347), fed by fish, ironArms, Plank/Stone/Iron steps (FTT-334). Units: warrior (new), archer, knight, pyromancer shown as Mage; warrior, archer, knight hit 40, mage 5 with burn 4. Knight resists physical 0.5, pierce 0.7.
- Old barracks tests write their own old row (G.OldBarracks in sim-tests/Game/GameTests.cs); GarrisonTests removes "fed" and the knight resist.
- Balance harness: STYLE_BARRACKS options in tools/headless/StyleBase.cs; content/barracks_balance.py [--nights] [--cases] runs make style-night and writes a table into tmp/barracks-balance/. Result (his priced bases, 3 barracks, 40 fish a minute): soldiers 13% of damage night 5, 16% night 8; ring alone did nothing (0 to 4%); damage helps slowly because the wave's life is mostly gone before they arrive. Night 8 loses the fire with towers alone too.
- Gates learned: a commit with CHANGELOG.md is a second owner area (commit it alone); new things need icons, the data-model drawing and the facts golden (commit icons first with an icons-only golden); the rename gate spares ids and kind:id strings (36f47a9b); audit refuses a number in a building text no check knows; unit_hits refuses a unit one hit can kill (archer and mage hp 80).
- Open, owned by others: the hero's fish time has no per-item row word (FTT-324, core); audit.py still has 2 failures (screen words garrison_soldier, outside_garrison); balance table night 4 with no tower was not run.

## Landed

- Abbey nights 1 to 9 hand-set, provisional (nights 3 to 9 not benched): ef77728d, b9e29fbe (the maker kept no "leaves" before), 13cb9d5f, a64dee0a, 87db48be.
- Stone three times wood, 04062310.

## Open

- Night 10 and up of the abbey still jump (night 10: 363 runners against 141 on night 9). Design noted it for later, beyond the bot's goal for now; no change until design says.
- Shot flights (rules 113): tmp/shot-flights.patch held until design says go.

## Wood experiments, 25 Nov (numbers only, nothing shipped)

- Landed: docs/briefs/RESULT-wood-experiments.md (A reference, B life x1.5 x2 x3, C armour, D tower prices x2 x3 from tick 0, E feeding). The harness is local and git ignored: tmp/wood-experiments/ (Program.cs probe, mkcontent.py makes a content copy from row edits, run.sh one run per letter, tables.py and make_result.py write the tables and the result file from tmp/wood-experiments/logs/).
- Run again, one run per call, from the repo root: bash unity/tools/with-lock.sh --no-grant bash tmp/wood-experiments/run.sh A1 (also A2, B15, B2, B3, C1 to C7, D0, D2, D3, E6, E2, E3). Then python3 tmp/wood-experiments/make_result.py rewrites the result file.
- The reference A reproduces STATE-balance exactly and is identical on two runs.
- Findings: the pile never feeds a tower (it only pays for building), so a wood shortage shows as dry towers, never an empty pile. The enemy armor field cannot touch the ballista (its feeds carry effect pierce, which skips armour, sim/Game/Content.cs line 1136), so wood only toughness needs a smaller vs on the wood feed. Life x3 or a third of the shots per wood on all three towers breaks the base in night 8, x1.5 and x2 do not. Tower prices x2 hold, x3 falls in night 8.
- Traps: a feed's shotsPerItem change leaves the saved loaded shots as they are, so the wood in towers at the start looks bigger in E2 and E3. Orders after a refused tower do not adapt (the D runs). The ledger leaves 8 to 17 wood unexplained per 4,500 made at dusk 5 and up to 160 from tick 0; the cause is not found. The replay needs the original content to load the save (SavedContent), and not for a fresh start from tick 0.
- Open: nothing for design to decide here. The numbers are for the lead.

## Scarce ammunition, 25 Nov (landed in content/buildings.json)

- A stock is counted in SHOTS (storeMax); one item is refused unless shots + shotsPerItem <= storeMax (sim/Core/World.Belts.cs Accepts). Refused is not lost: a belt item waits and backs the belt up, a side-belt item passes on to the next tower, a hero load stays on his back (HeroUnloadRefused). A store smaller than one item's shots refuses it forever, so a feed's storeMax must be at least its shotsPerItem.
- Old to new: arrow tower wood, stone arrow, bundle, iron arrow 100 to 30 shots (3 shots per item stays); volley tower all four 40 to 8 (wood 2 per item, bundle 7); ballista wood 6 to 1 shot per wood and store 50 to 6; ballista stone and iron arrow store 50 to 12 (6 per item, two items so it does not go dry while the next one is on the belt); ballista bundle 50 to 20 (20 per item, one bundle); catapult stone 20 to 4. Arrow tower plain "arrow" and tesla copper and silver keep the hopper of 10 items.
- Card text of the ballista fixed (1 wood is 1 bolt). words_audit passes; content/audit.py has only its 8 old failures (night 10 growth, two missing models, a key, new-kind pacing); make ui-newcomer-guided finished on seeds 7, 8, 9 with no step stuck; make sim-on-live-content 1266 passed, 0 failed.
- Gotcha for the calculator and bots: tools/headless PlanBot code reads StoreMax and ShotsPerItem from the rows, so it follows by itself.
- Camp facts for feed-the-towers-pages: tmp/economy/campprobe.log (7 camps in his save, 1 wood a second each, 6.8 a second by day in autumn, 5.5 by winter day 8 and 4.7 on winter night 8 as trees run bare; nodes dumped there). A night lasts until cleared (cap 300 s), so its length is an outcome, not a row. Moon nights multiply life (full moon night 8 x1.2, blood moon night 9 x1.4).

## Numbers audit, 25 Nov (reading only, docs/briefs/RESULT-numbers-audit.md)

- 34 balance numbers typed in sim/ (items 1), 9 numbers in two places, 7 untested sentence groups, Looks.json holds no balance. Item 5 (saved games, replays) dropped on his word.
- Top five: shot flight speeds (Content.cs:225), ballista pierce line (World.Towers.cs:510), take down half build time and frame hp share (World.Sites.cs), lightning ChainRange never read from a row (Tables.cs:308), repairShare and burnPerSecondOnBuildings relied on by every row.
- Camps disagree today: checklist code needs 4, words and advice say 3.
- Open: nothing for design to decide; moving them into rows is the next job if the lead says go.

## Stone decisions, 25 Nov (steps A, B and defaults landed; C and upgrades open)

- Landed: c7f0373a (ballista stone and iron arrows 1 shot per item, store 6), 161d3534 + ebf0b620 + 2b5e741d (arrow bundle, stick, stone point, stick and point makers gone; rows kept in retired/arrow-bundles; ring 0 test fixed), ba6db7f0 (combiner 3 wood and 1 stone make 3 stone arrows; card, tutorial, recipe check), 39a9eac9 (last typed defaults into rows; the maker writes delaySeconds and secondsApart 0 on wave rows).
- Tests on all of it: content check clean, make things 64 complete, rules on live content 1286 pass, guided games finished on 3 seeds.
- Still naming the dropped items, not mine: tools/headless/StyleBase.cs, tools/headless/bots/his-game.json, tools/price_cut.py, World/Looks.json, ArtTable.asset, OakMotion.cs, UI BarKeyTests.cs, docs/tools/botpage/words.py, docs/art scripts.
- Step C: the old multipliers (night 4 x1.8, 5 x2.5, 6 x2.1, 7 x2.2, 8 x2.0, 9 x1.0) are void; the new rule is in BRIEF-stone-decisions.md (last section, choose with content/economy_time.py on his 18:23 base, armour 3 in, wood only). My first fit is kept in tmp/target-balance/ (calc.py, make_copy.py, night_rows.scaled-v1.py); content/night_rows.py and the design file are back at HEAD, no SCALE in the tree.
- Gotcha: his-bases and his-game.json still place the dropped makers; the abbey maker reads his-bases only for trees and rocks, so it is harmless there.
- Gotcha: the commit gate wants make data-model (staged files first) and world_facts --write staged in the same commit when rows or fields move.

## Step C, 25 Nov (waves landed, armour held)

- Landed: ff4bee63 (night rows x1.2 on 4, x1.35 on 5, x1.25 on 6, x1.4 on 7 in content/night_rows.py SCALE, map rebuilt; economy.py reads limits armorLeavesAtLeast, 1 added), f8fcd92d (shield_husk finishesBlow for fight), RESULT in docs/briefs/RESULT-target-balance.md (both tables). Proof: clock on his 18:23 base (tmp/target-balance/clock.sh, result.py; base belt_camps=4), content check, things, live content 1286 pass, guided 3 seeds.
- HELD: armour 3 on husk, golem, ram_carrier and the card words. Reason: the rules have no minimum-1 hit yet, two live tests go red (BuildingMatrixTests volley wood on a husk, GolemCutTests). When core's rule lands run python3 -I tmp/target-balance/apply_armour.py, rerun make sim-on-live-content, the content check, guided games, then commit (content only). tmp/ is git ignored: if it is gone, the change is armor 0 to 3 on those three rows plus "push through armour" in the arrow and volley card text.
- Armour 3 does not give wood a quarter and stone three quarters: with the floor wood arrow keeps half, wood volley two fifths, stone arrow half, stone volley three fifths (ballista ignores armour). Reported to the lead as a choice for him.
- Upgrade rows (BRIEF-upgrades section 2) wait for core's code: tier fields stockScale (rounded down), damageScale, rateScale, rangeScale, hpScale; mine maxByLevel [4, 4, 8] with maxByLevelOn ["quarry"]; plank step model arrow_tower_plank, volley_tower_plank, ballista_mast_plank (816adffe), no material.
- Gotcha: git commit without paths takes whatever another session staged (I took two of core's files once and undid it); always commit by explicit path.

## Upgrade rows, 25 Nov (armour and mines landed, ladders held for icons)

- Landed b940dc08 (content only): armour 3 on husk, golem, ram_carrier with the card words (core's floor rules 120 and b87c0272 fixed GolemCutTests); mine "maxByLevel": [4, 4, 8] with "maxByLevelOn": ["quarry"]; hearthfire 2 to 3 is wood 600, plank 100, block 80. Results in docs/briefs/RESULT-upgrades.md (bases W and P2, stock each tower gets, mines 3/4/5/8) and RESULT-prices.md (price table, proposal only, not landed; the content check for it not written, waits for his yes).
- HELD in the tree (not committed): the plank, stone, iron ladders of arrow_tower, volley_tower, ballista_mast, written by tmp/target-balance/apply_upgrade_rows.py (git ignored; if gone: tiers with damageScale 1.2/1.4/1.6, rateScale 1.15/1.3/1.5, stockScale 1.2/1.5/2, hpScale 1.25/1.6/1.0, rangeScale 1/1.1/1.2, stone and iron "material", plank model arrow_tower_plank, volley_tower_plank, ballista_mast_plank; prices in RESULT-prices.md). The health gate refuses them (B6a) until shift-audit's make icons draws the step icons; then commit content/buildings.json with make data-model and world_facts --write staged.
- Gotchas: a step's hpScale multiplies the life the building has at the step before, so stone x2 after plank x1.25 is 1.6 and iron keeps it with an explicit 1.0 (the default would be ironHpScale 1.5). RefundWorthTests hardcodes the arrow plank price (wood 40 back, plank 20): it goes red when the ladder lands (asked core to read the row). Not reached: well built base at about 0.85 on nights 5 to 8 (0.3 to 0.55), would need waves 5 to 8 x1.5 to x2.7 against step C's shape: the lead's call.
- tmp/target-balance/bases.sh "<base>" [--item ...] prints pay/kill/deliver per night on the live rows.

## Ladders and waves 5 to 8, 25 Nov evening (landed)

- Landed: f602fa7d (the three tower ladders; icons by shift-audit 6ca059e6), b9d65134 FTT-066 (waves). Commit messages now start with their card key (FTT-076 ladders, FTT-066 waves); f602fa7d predates the rule.
- Waves: content/night_rows.py SCALE {4: 1.2, 5: 2.36, 6: 1.88, 7: 1.68, 8: 1.4} (was 1.35, 1.25, 1.4, none on night 8), map rebuilt with content/safe_map.py abbey. Well built base W (10 arrow, 6 volley, 4 ballista at stone, stone arrows, 6 camps 4 on the belt): pay/kill/deliver before 5: 0.49/0.32/0.16, 6: 0.57/0.38/0.18, 7: 0.71/0.47/0.28, 8: 0.61/0.48/0.55; after 5: 0.81/0.57/0.37, 6: 0.81/0.57/0.34, 7: 0.83/0.57/0.35, 8: 0.81/0.69/0.76. Pay (wood and stone made against needed) is what binds, so it is the one set near 0.85; kill and deliver stay lower. P2 (40 plain, stone arrows): 5 0.82/0.52/0.59 ... 8 0.84/0.63/1.04 (supply over on 8 only); wood only 40 plain: kill 1.5 to 1.8 and deliver 5 to 10 from night 5 (accepted). Night 4 stays 0.31 so night 5 is a step of 0.5 in pay.
- Tool: python3 -I tmp/target-balance/round.py 5=2.36,6=1.88,7=1.68,8=1.4 (git ignored) rewrites SCALE, builds the map into tmp/target-balance/content and prints the three bases; it leaves SCALE written, so rerun with the committed values to get back.
- Not verified green: the live content run is red for everyone while fight's rock rule rewrite (FTT-058) is uncommitted: HEAD rules ask for limits rockTopMetres, the working tree rules for a "rocks" block. Core's two lines in content/limits.json are NOT mine and I did not commit them (lead's order: leave limits.json to fight). Before that the run showed 5 EconomyDriftTests (pages' economy.py) and the 2 RefundWorthTests (arrow plank price) red; run make sim-on-live-content again once fight commits.

## Iron arrow wood, 26 Nov (FTT-099, landed)

- Landed 48a2cbf5: the combiner's iron arrow recipe is wood 3, iron 1, 3 iron arrows out (was wood 2), and its "what" line says 3 wood and an iron. content/check.py now wants 3 wood on every combiner recipe; content/balance_page.py read 1 wood per iron batch by hand, now reads the recipe (new input ironWood, shown in the Making table, used for the camp cap and the cost of an iron arrow hit). Proof: make sim-on-live-content 1310 pass 0 fail, content check passed.
- Left alone on purpose: sim-tests/fixtures/content-freeze and content-abbey-1559 keep the old 2 wood (frozen copies, tests must not move with a price edit). Tutorial, advice and screens never typed the iron arrow wood cost.
- Gotcha: the calculator page typed its own wood-per-iron-batch (1) while the recipe said 2, so it was already wrong before this card. When a recipe number changes, grep balance_page.py for the input that carries it.

## Iron step cheaper and tougher, 26 Nov (FTT-101, landed)

- Landed 48e24764 (content/buildings.json only): iron step prices arrow 25, volley 35, ballista 50, tesla 50, catapult 60 iron (was 40, 60, 80, 80, 100), the rest of each price unchanged; hpScale 2.0 on the iron step of the arrow tower, volley tower and ballista (800 life, was 1.0 = 400). The 2.0 is the brain's reading of "way more resistant"; he has not seen it yet, so it is the number to change if he asks for more or less.
- Proof: make sim-on-live-content 1310 pass 0 fail. The calculator (content/balance_page.py, content/economy_time.py) reads the tier rows live, so nothing to edit there. The frozen copy in sim-tests/fixtures/content-freeze stays on the old prices on purpose.
- Content check (make content-check) shows 15 failures: abbey night growth and new-kind pacing, two missing models, and unread keys (bone_archer shootsOverWalls, five hero keys). None touch prices or tiers; not mine, left alone.
- Gotcha: a step's hpScale multiplies the life the building has at the step before (sim/Game/Sim.Commands.cs line 387), so the ladder is cumulative: plain 200, plank x1.25 = 250, stone x1.6 = 400, iron x2.0 = 800. Read it that way when you set the next number.

## Unloader steps and shot flight rows, 26 Nov (FTT-112 landed, FTT-106 content landed)

- FTT-112, landed 78a96c2b (content/buildings.json only): the unloader has a Plank, Stone and Iron ladder, rateScale 1.5, 2, 3 and hpScale 1.25, 1.6, 2.0 (plain 200 life, then 250, 400, 800, same as the towers). Prices in the towers' style: plank wood 15 plank 10, stone adds block 8 (wood 15, plank 10, block 8), iron wood 15, plank 10, block 12, iron 12. The numbers are the brief's proposal, his to change at review. Proof: make sim-on-live-content 1322 pass 0 fail, make things green after shift-audit's step icons e1cb21ad.
- The rules do NOT read a tier rateScale for the unloader: StepGiveOut in sim/Core/World.StoreStock.cs divides time by the base SecondsPerItem only. So rate steps do nothing in play until core's card unloader-rate lands, and the "stone unloads faster than plain" test belongs to that card. The unloader's outputCap is 1, which may cap the gain on a belt: core should look at it.
- FTT-106 content, landed 9aa98da9: limits.json shotFlights arc 0/0 (tesla lightning flies flat) and rock 0.5/10 (catapult lob), enemies.json bone_dragon breathReachUpMetres 6. The live content run uses the HEAD rules, so it proves the files parse, not that the rules read the new keys: core's part.
- Gotcha: a new ladder on a building needs its step icons before the commit gate lets the row in (B6a), and the icons need Unity (make icons, shift-audit). Ask for them before you finish the row, not after.

## Boss life, 26 Nov (FTT-139)

- The yardstick: the reference stone base (10 arrow, 6 volley, 4 ballista masts at the Stone step, stone arrows, half of the towers reaching) does 525.6 damage a second to a giant and 517.9 to the shield giant (class multipliers only, no armour, no shield arc). It is worked out from the rows by content/boss_life.py, which the content check runs. Before: ox 3.8 s, ember drake 1.9, rift mother 1.7, bone dragon 9.1 (his "8 s"), hound 4.6, colossus 13.7, shield giant 1.2.
- His rule (26 Nov): a monster that comes as THE boss of a night, alone, goes to 20 s; one that comes several at once, and the shield giant, keeps its life. boss_life.py reads which is which from the abbey's night rows (roles()): boss = rift ox, rift mother, bone dragon, skull colossus (10500 life each); mini = ember drake (two on nights 10 to 12), bone hound (four on night 11), shield giant (5 to 8 a night): unchanged at 1000, 2400, 600. The hound stays below the ox.
- Gotcha: the night rows' boss hpScale multiplies the new life: rift ox x2.0 on night 12 is 21000 (40 s), skull colossus x0.8 on night 10 and 12, rift mother x1.5 on night 11. Those nights get harder; the guided games and bots were not run.
- Gotcha: content/counters.json and counters-page.json are made from the numbers: after any life change run python3 -I content/counters.py or the content check fails "stale".

## Live rows file, 27 Nov (FTT-354)

- Landed 0fca42b4: content/live_rows.py makes one small file of the tuning rows from a COMMIT of content/ (git show, never the working tree). Command: python3 -I content/live_rows.py --out <file> [--commit HEAD] [--rules-tree <12 hex>]; the env REPO_DIR points it at another repository (the tests use a throwaway one under tmp/). content/live.json is {"address": ""} (empty means off), the one home of the address; audit.py fails if its shape changes.
- The taken files are typed once at the top of live_rows.py (enemies, buildings, units, items, waves, limits, hero, seasons, tech, nodes, rings). map_waves holds only the waves value of each content/maps/*.json that has one, never a *-design.json or designs/. rules_tree is read from SimBuild.cs unless given.
- It refuses, naming the files, when a taken file or a map with waves has uncommitted changes. A file nobody takes (words.json and the like) may be dirty.
- Sample printed line: live rows: content 7259a793 tree e09cc7fe1e53, rules tree d67870c172df (a game built on other rules ignores the file), 155688 bytes, 11 files, 4 maps.
- Gotcha: content/counters.json and counters-page.json had gone stale before this card; rewritten in e7bb2323 with python3 -I content/counters.py. Run it after any number change.
- Open, owned by others: live-rows-publish (the make target and the online copy), live-rows-rules (the rules read the file), live-rows-game.

## Refiner rows, 27 Nov (FTT-300)

The sawmill and the Fletcher (id still combiner) are 2 by 1: row words tiles 2, depth 1. The Combiner is shown as Fletcher in its row, the tutorial lines and the Sharp saws line (tech.json); ids and file paths keep combiner. Both rows have steps Plank (1.15, 15 wood and 10 planks, life 1.25), Stone (1.3, 8 blocks, 1.6), Iron (1.5, 12 iron, 2.0); recipes, seconds and build price are as before. The Fletcher's bar letter is O (CONTRACT.md bar keys line). Commits 4cedf05e, ccafdc55, a3c3d182.

- A step only moves the calculator when the maker is the bottleneck (refined:combiner:count=<rateScale>, wood=6, stone=8 on base W): night 8 deliver 0.69, 0.64, 0.59, 0.52 for Plain, Plank, Stone, Iron.
- The rename gate refuses the old name as a word in texts but lets ids, {id} and Folder/id through.
- A new step needs its icon: make icons, Unity grant, shift-audit runs it.
- All 26 bar letters are taken: a new building gets none (add it to NoLetter in BarKeyTests.cs) and is reached by its group number.
- Open: waves-fit-upgrades (fight) resizes waves for the steps.

## Fight coverage tests, 28 Nov (FTT-440)

Twelve tests in sim-tests/Coverage/Fight/ (TrapRulesTests.cs, WallClipTests.cs, TrapScene.cs as the one starting scene), commit 3f403858. Tests only; every one seen red on a broken copy and green on the real code.

- The fight files were already near 96% of lines run in a full suite run (baseline 1714 tests), so what is left is small: World.Traps.cs lines 17 to 33 and Sim.Traps.cs lines 21 to 33 (the old pre rules 37 trap check, only reachable on old saves), World.Traps.cs 241 to 244 (a pushed trap breaking on a wall), Sim.NightTrials.cs (25 lines), World.EnemyAttacks.cs 66 to 86 and World.Combat.cs 307 to 311 splitter hit (enemy blows on a belt fork), GameHooks.Domes.cs 225 to 235, World.Bosses.cs (16 lines). None of those is covered yet.
- Gotcha: the player's Remove command answers no_target for a trap (Sim.Orders.cs DoRemove omits the trap kind), so World.RemoveTrap's refund cannot be reached from the game. Tests call World.Remove directly. Possible bug, owner: core.
- Method that kept the shared tree clean: copy sim and sim-tests to a scratch folder, apply the break there with an exact text replacement, run under the build lock. A break that is a constant condition fails the build (unreachable code is an error); use a condition on a real field. A rule guarded twice (ClipSegment's early miss) needs both guards broken to show red.
- The test history wrapper deletes a run's coverage file after ingesting it and the Makefile already passes --results-directory, so a coverage run kept for reading must call dotnet test itself under unity/tools/with-lock.sh --no-grant.

## Head red check, 28 Nov (FTT-456)

No red exists at the last commit: a clean git worktree of bc93a830 passes the whole rules suite (1710 passed, 9 skipped, 0 failed). The 25 reds I reported on FTT-453 were my own mistake: my test copy was a git archive of sim, sim-tests and content/economy.py, and 14 test classes (ArrowLoad, BallistaArrowScene, GatherMachineSetup, FishingMachine, NightTenCrowd, RunnerEscortLive, LiveLadder, Shock, LightningRework, TwoGates, SummonAtLife, AbbeyFlightProbe, GalleryMap, HisSlopeCount) read the shipped content folder (Fixtures.LiveContentDir, RepoRoot/content).

- To test one commit cleanly use `git worktree add --detach <folder> <commit>` (the whole repo), run dotnet test there under unity/tools/with-lock.sh --no-grant, remove it with `git worktree remove --force`. A copy of only sim and sim-tests is wrong for these classes. docs/tools/architecture/live_content_test.sh copies only sim and sim-tests on purpose because it points HOLLOWTIDE_CONTENT at the live folder.
- The reds in the shared tree (65 at one point) were other sessions' unfinished edits; a run in the shared tree says nothing about a commit.

## Evening of 28 Nov: hot files, proof scene registry, gallery check, maps beside nodes, stop reasons

- FTT-392 split-hot-files: the list with counts and the plan per file is docs/design/hot-files.md (bd678a6d). Folders in touches caused about 80 percent of the lost wait minutes; the worst single file was content/buildings.json. Gotcha: the rules and the menu use the row ORDER of buildings.json, so a split into content/buildings/<id>.json needs an order.json.
- FTT-459 buildings-split: PARKED by the lead until after the jam (96 files read buildings.json). Only content/content_io.py exists, untracked (read, join_folder, split_text, write_split, table_hash); round trip checked on the live file: 28 keys, same order, hash equal. The plan is staged on the card: one reader per language repointed while the file still exists, then one data commit. content/test_maps.py gallery() still opens buildings.json by path.
- FTT-461 parade-registry (4c2e461f, 5fa7b8af, d10cd883, 83584993): a proof scene is one registration line in its own Parade.<Name>.cs, read by unity/tools/parade_registry.py (table, function, check, health count B20); quirks in unity/tools/parade-scenes/<scene>.sh; PARADE_DRY=1 bash unity/tools/parade.sh <scene> prints a launch without starting. Nine scenes are still registered in Parade.Registry.cs until their file owner moves the line (a name registered twice fails on the first scene run). The proof build with three scenes started by name was granted to shift-audit.
- FTT-464 gallery-map-check and FTT-490 maps-beside-nodes landed together in a36186a8: content/check.py snaps a footprint by its row's depth and rotation and lets a prebuilt belt cross a cliff within the belt elevator's maxRiseTiles; test_maps.py puts the gallery's groves 3 m and rocks 5 m west of their camps; hand_maps.write calls beside_nodes() which leaves out the node under a prebuilt camp or mine (abbey, mountain-hold, guided-wood, guided-stone). Rules 156 also drop such a node at load; the maker shows it in the file.
- Gotcha: python3 -I content/check.py content also loads every map in the sim, so one map the rules refuse blocks safe_map for all of them; write the other makers' maps directly (python3 -I content/hand_maps.py <stem>) when a rule change breaks several at once, then safe_map the last.
- Gotcha: the commit gate queues the live or ui tests of exactly the files in a commit behind the build lock and refuses until they ran; a background retry loop (commit every 30 s) got every commit in within one to two hours.
- FTT-483 stall-reason-shown: LightWords.StoppedTag and a label in WorldOverlay: an amber or red lantern building (towers excluded) says why in words over it. Tests red then green (LightWordsTests). In the next build. His orange camps were most likely FewTrees (camps ON trees ran dry); his save was never inspected (core2's inspect-camps was queued).

## Night of 28 to 29 Nov: doors per good, mine speeds, turret, advice (stopped on his call, cards to the lead)

- FTT-503 one door per good: forge "in" north and east, arrow maker north, east and west (shift-audit's belt_ports allows one entry side per input good, 3459f6b3). content/maker_doors.py (run by check.py) refuses a maker with fewer doors than the goods of one recipe; content/tests/test_maker_doors.py. Sim test sim-tests/MakerDoorsTests.cs (e431ca75): ore north and coal east make 57 iron in 120 s, 0 with the row back to one door. The content commit carries the lead's FTT-494 prices (ballista 90, volley 95 wood).
- FTT-516 mine speeds (his yes): quarry 2.0 s, coal 1.0 s in content/nodes.json. Every quarry purity 1 through one step in hand_maps.write (even_quarries, QUARRY_PURITY); abbey, first, guided-stone, mountain-hold rebuilt. content/tests/test_mine_supply.py is the rule (2 stone mines = 1 mason, coal covers forge plus fire arrows, iron a forge, silver stun arrows, no quarry purity other than 1). Live content 1721 pass.
- FTT-513 (to the lead): his turret spot is (-3, -15), from his save-2 (MoveBuilding of id 1310723, the start arrow tower, tick 2780); the maker reads ABBEY_TURRET in content/hand_maps.py, still [-4, -17]. Flip it, run python3 -I content/safe_map.py abbey and make sim-on-live-content. The two slope tests that needed the old spot now run on test-cliff-ramp (16776dbf), proven red with each rule broken.
- FTT-507 (to the lead), uncommitted in the tree: content/advice.json has 6 first-game lines (first_camp, first_belt, first_sawmill, first_mine, first_soldiers, first_keys) and prepare_night_5 on day 3 and 4, all on night_coming for the abbey; content/tests/test_night5_advice.py reads night 5 from the waves (682 against 152 on night 4). The step chain he designed needs FTT-512 (core2); hints and their conditions: docs/briefs/DRAFT-guide-hints.md.
- Gotchas: a commit can fail with "cannot lock ref HEAD" when another session commits at the same moment; retry it. The tutorial chapter edit (archers cut) was dropped on his call: the tutorial is killed. A first "red" break must reach the path the test plays: SlopeRefuses at RulesNow never refuses (slope price era), so breaking only the ramp pieces clause left the junction test green.

