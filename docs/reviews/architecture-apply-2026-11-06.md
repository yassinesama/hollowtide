# Applying the architecture review, 6 November 2026

Yassine, 6 Nov 14:10: "Verify and apply the architecture. Make it reversible. And see what from the code review can also be tackled." This file is the plan and the ledger. shift-game-design keeps it.

## Reversible, how

- Nothing starts before the gameplay batch of 6 Nov (sim's first line rule, portal spawn, prebuilt fill, day trickle, economy stage 1 and 2) is built and in front of Yassine. That build gets the tag `before-architecture-2026-11-06` on the commit it was built from.
- Every step below is its own commit (or a short run of commits) with no play change: the message starts with `arch N:` where N is the step number. Reverting a step is `git revert` of those commits; the ledger at the bottom lists every hash per step, so a revert never has to hunt.
- Proof per step, before the commit: `make sim-check` and `make ui-check` green with the same test counts as before, and for any step that touches sim/ or Bridge/, `make replay FILE=...` on three run logs from ~/Library/Logs/hollowtide/runs prints the same hash as before the step (write the three hashes at the top of the step's commit message). A step that changes a hash is a play change and stops until shift-game-design says so.
- Build and launch only on grants, as always. The architecture pass gets one review build at the end, not one per step.

## The seven changes of the architecture page, verified against today's code

Verification is shift-code-review's job first: the page is from 5 Nov 14:50 and the code has moved (loupe, feel layer, road, portal, economy). For each change they confirm the line numbers and sizes, say whether it still holds, and write the acceptance check. Then the owner applies.

| Step | Change | Owner | Code review findings folded in | Order |
|---|---|---|---|---|
| 1 | One reader of content: the Bridge fills the catalog from sim.Content.Tables, the second reader goes | shift-world | 1 (units half size), 34 (stale catalog shadow), 36 (unread keys), 11 (caps from limits) | first, it fixes a visible bug |
| 2 | One trip for one fact: RenderSnapshot.CopyFrom goes, one ToUi for sim answers, event numbers from the sim's constants | shift-world | 7, 8, 9, 10 (AskedCache), 49 (GameMaps), 2 (SimIds), 4 (damage kind names) | second |
| 3 | Placement tool in five: delete the old sim branches, then one class per tool | shift-ui | 14, 15, 16 (UiShotScript out), 56 (one gate), 26 (sides and rotation in one pure file), 28, 29, 46 | parallel with 1 and 2, own folder |
| 4 | Main classes cut: WorldGame's event loop and terrain out, MainBoot's shot script out | shift-world | 17, 57, 60 (LookChecks), 23, 24, 30, 32 | after 2 |
| 5 | One idea of direction: a single sides and rotation file | shift-ui for the UI side, shift-sim confirms the sim's Sides is the reference | 26 | inside step 3 |
| 6 | Cut World into parts with plugs: Fighting, Building, Factory, Base and map, each a part with small interfaces | shift-sim | 19 (Do methods), 21 (RealSim past State), 22 (RockOr), 31 (node kind to item), 33 (one Rich fixture), 42 (prices from content in tests), 13 (SimOptions.Clone), 12 (tutorial counter), 38, 47 | last, biggest, after the gameplay batch and the sweep tuning |
| 7 | Names leave the kit: damage kinds, camera words and feel hook words move to tables the game fills | shift-sim (damage kinds), shift-world (camera, hooks), shift-feel (53 asmdef, 54 Extractor on Worksite) | 38, 53, 54, 55 (loupe camera to World) | with 4 and 6 |

Not touched by this pass, they change play or are a product call: 3 (stamp material), 5 (hero arrows half speed, a play change: Yassine decides), 25 (odd map sizes, a content check instead), 43 (delete StubSim and shrink FakeGame: after the pass), 45 (old Godot and showcase code: shift-game-design after the jam).

Fletcher removal (content 2b52c05) rides with the pass: Bot.Generic.cs, Bot.Relocate.cs (shift-sim), BarKeyMap.cs, UiCatalog.cs (shift-ui), WorldGame.cs (shift-world) drop the name.

## Verified 6 Nov

shift-code-review, read at 0cfa7c5 (sim f749ed0, content 2b52c05). Read only: no dotnet, no Unity, so every claim about a test below comes from reading the code, not from running it. Paths are from the repo root or from unity/Assets/Hollowtide. Checks run from the repo root.

Verdict: 2, 3, 4 and 5 still right. 1 shrinks and loses its reason to go first. 6 I would drop from this pass and keep only its small fixes. 7 splits: the Feel part now, the rest after the jam. A new step 0 has to come first, because the proof rule above cannot see most of these changes.

### Step 0, new: make the proof able to fail

- **The sim tests are probably red today.** Content 2b52c05 removed the fletcher and sim-tests still places it. sim-tests/Game/ReviewTests.cs:23 and 24 and sim-tests/Game/Review2Tests.cs:350 and 351 assert the placement worked, and the sim answers unknown_kind (sim/Game/Sim.Commands.cs:326). Review2Tests.cs:179 probably fails too. Nov4Tests.cs:704 and RulesTests.cs:283 are guarded and pass. "Same test count as before" needs a green start, so the fletcher goes first, in its own commit.
- **The fletcher list is longer than the plan's.** Add: sim/Game/Bot.cs:177, the three test files above, World/Game/MainBoot.cs:479, UI/Scripts/UiCatalog.cs:276, 323, 346, 379, UI/Scripts/BarKeyMap.cs:16, World/Game/WorldGame.cs:1339. Comments in UiModel.cs:65, MainBoot.cs:13, FeelHooks.cs:25. Changing the bot changes the `make headless` hash, so that commit says so; replay hashes do not use the bot.
- **A replay hash cannot see Bridge, UI or World.** tools/headless references only sim/Core and sim/Game. Steps 1 to 5 can break the screen and print the same hash. The hash is real proof only for sim changes (the small fixes of step 6).
- **The two test commands cannot see these files either.** make sim-check compiles no Unity code. make ui-check compiles 8 pure UI files, and PlacementTool, RealSim, UiGameBridge and WorldGame are not among them. One review build at the end means a typo in step 1 is found after step 7. Compile each step with `make unity-bridge-check`: it opens the project under the lock, so a compile error stops it. It needs a grant, and no build. Its run itself proves little, since World/Bridge/Editor/BridgeCheck.cs:29 plays StubSim, not the real sim.
- **What to add, about 40 lines, shift-world.** BridgeCheck also writes every catalog row to a text file, and plays one run log on RealSim, writing a line of counts and summed positions every 1,000 ticks. Save both before step 1. After a Bridge step, `diff` of the old and new files must be empty.
- **Replay, how.** Compare the whole printed output, not the last line: it lists refusals and the layout too. Run before and after on the same content commit, since any content commit moves the hash. Logs to use until Yassine plays the tagged build: ~/Library/Logs/hollowtide/runs/2026-11-06-093124-mountain-hold.jsonl and 2026-11-06-092727-mountain-hold.jsonl, the only two from today over 2 KB, both played before today's batch, so refusals are expected and fine. Add one equilibrium log.

Check: `make sim-check` green at a stated count, and `git grep -n -i fletcher -- sim sim-tests unity/Assets/Hollowtide/UI/Scripts unity/Assets/Hollowtide/World` empty.

### Step 1, one reader of content: smaller, and not first

- **Finding 1 is already fixed.** UiGameBridge.cs:56 fills size, range, minRange, sight and workRadius from the sim's tables. The half size circles are gone. I found no visible bug left here: rings.json has one patch block, ring 0, which touches feed speed, not prices, so bar prices match today. Drop "it fixes a visible bug" from the order column.
- **"0 readers" is too strong.** The sim's tables have no displayName, what, feed note, barEntries, or ring for items and units, so those words must stay on JSON. Also staying, each for a fair reason: UiGameBridge.MapRing at 334 (needed before a sim exists), MainBoot.cs:77 (saves), SimRunner.cs:121 (it makes the sim), IconRender.cs:25 (editor), WorldGame.cs:342 (colours). Goal: one reader for words only.
- **What can go.** Repairs, UpgradeCosts, Feeds, NextLevel at UiGameBridge.cs:675 to 741, and the rules half of CardFields at 751 to 778. NextLevel reads revealRadius, which the levels no longer have, and nextLightRadius (UiModel.cs:119) is read by nobody, so delete both. Saving is about 100 lines, not 150. MakeCatalog runs at MainBoot.cs:143, after the sim exists, so the tables are there.
- **Fold ins.** 11: same numbers today in RenderSnapshot.cs:314 and limits.json, only the two homes are wrong; SimRunner has the content on the line after Caps.Default, so reorder those lines. 34: UiCatalog rows belong to shift-ui, so that half is a second commit. 36 as written.

Check: `git grep -n -E "Repairs\(\)|Feeds\(\)|UpgradeCosts\(\)|NextLevel\(" -- unity/Assets/Hollowtide/Bridge/UiGameBridge.cs` empty; `git grep -c "ContentSource.LoadAll" -- unity/Assets/Hollowtide/Bridge/UiGameBridge.cs` prints 1 (5 today); catalog dump `diff` empty.

### Step 2, one trip for one fact: right, do it first

- **Findings, today's places.** 7: RenderSnapshot.cs:330 to 339; BeltIgnited, BuildingMoved, HeroUnloadRefused and TutorialFinished still missing; UiGameBridge.cs:441 `HeroState == 6`. 8: SimRunner.cs:151 and 217 (12 fields), RealSim.cs:336 to 344 and 347 to 358, CheckFull 398 to 404, UiGameBridge.cs:368. 10: UiGameBridge.cs:68, 110, 143, 167, static Asked 195, KeyOf 211.
- **9 is safe, by reading.** RenderSnapshot.cs:190 to about 271 and Movers.CopyFrom at 295. Two callers: SimRunner.cs:127 and BridgeCheck.cs:47. Filling twice is fine: each snapshot keeps its own belt and fog version, and the road is set on every fill (RealSim.cs:546). BridgeCheck must change with it.
- **49 is now eight places.** SimRunner.cs:28, UiGameBridge.cs:303 and 350, MainBoot.cs:50, 76 and 98, UiCatalog.cs:208 and 209, sim/Game/Content.cs:156. Still real: a broken Mountain hold lands a Play run on First Night's map.
- **Take out of the row.** 2 is closed (SimIds used everywhere). **Add** 18: RealSim.Fill is now RealSim.cs:510 to about 795, no logic change, same files. 4 is still open at WorldGame.cs:206, 250 to 252, 1440, and the copied list at SoundPlayer.cs:89.

Check: `git grep -n -E "CopyFrom\(RenderSnapshot|ApplyExtra" -- unity/Assets/Hollowtide/Bridge` empty; `git grep -n -E "e\.Kind == [0-9]" -- unity/Assets/Hollowtide/World/Game/WorldGame.cs` empty; the 1,000 tick file `diff` empty.

### Step 3, placement tool in five: right, three parts in this order

- **Sizes.** PlacementTool.cs 1,676 plus Stamp 326 is 2,002 lines (1,943 on the page). 24 lines with OneTile: 23 in the tool, 1 in UiCatalog.
- **Part A, delete.** ForkSnap 1108, SocketPointSnap 1083, EntrySnap 1027, BeltEnd 719, SocketsInto 746, PiecePoints 835, OneStep 1129, the branch at 286 to 307. About 250 lines still holds. Correction to finding 14: SnapEnd at 664 is called for walls, but with one tile it only returns p, so it goes too, and EndAt at 700 keeps p. First set TileSize in UI/Test/UiTestBoot.cs: Tile defaults to 1 (PlacementTool.cs:75) and only MainBoot.cs:114 sets it, so the UI test scene runs only the dead code today, and FakeGame may need a nudge.
- **Part B, move.** OneShot, HollowtideUI.cs:277 to about 849, 573 lines, unchanged into UiShotScript.
- **Part C, split.** Five still fits if Point also owns Splitter and Gate. PlacementTool stays as the front door: 26 of its members are used from outside, so those names keep working. Nothing tests this class, and only hands can prove part C, so it gets its own review with Yassine, not the end of pass build.
- **56 got smaller.** TouchLayout.cs:142 already calls the shared PickLift.Aiming rule; only its flags are doubled (37 to 39, 139 to 148). Low.
- **46** moved to UiGameBridge.cs:876.

Check: `git grep -n -E "OneTile|ForkSnap|SocketPointSnap|EntrySnap|BeltEnd|SocketsInto|PiecePoints|OneStep" -- unity/Assets/Hollowtide/UI` empty; `git grep -n "OneShot" -- unity/Assets/Hollowtide/UI/Scripts/HollowtideUI.cs` shows only the call; `make ui-check` same count, which says only that the pure files still pass.

### Step 4, main classes cut: right

- **Sizes.** WorldGame.cs is 1,707 lines. Events loop now 188 to 280, in Update. Terrain now RockMesh 853 to ShowMountains about 1122, about 270 lines. Dead: nodeRadius at 340, 628, 654. Feel work still here: CampChips 1247, woodsIds 627, 642, 1255.
- **MainBoot is the easy win.** 511 lines. PlaytestLog 370, AdminScript 430 and Opening 460 can each move to their own file unchanged, about 140 lines. A LookChecks method already exists at 264 and the switches at 202 to 209 can join it.
- **Already moved or smaller.** 30: the RealSim copy is gone, four homes left (Grid.cs, Ground.cs:71, WorldGame.cs:1084, UiGameBridge.cs). 24: FillMinimap at 615 already reads TerrainAt for rock; plateaus, water and the literal 4 remain. 23: UiGameBridge.cs:590 to 598. 32: UiGameBridge.cs:601, FeelHooks.cs:124, Worker.cs:148 and 161.
- **Closed, take out of the review.** 61: the road reads the sim's own, RealSim.cs:532 to 546.
- Call with shift-feel first: they work beside these lines.

Check: `git grep -n -E "nodeRadius|class (PlaytestLog|AdminScript|Opening)" -- unity/Assets/Hollowtide/World/Game/WorldGame.cs unity/Assets/Hollowtide/World/Game/MainBoot.cs` empty; `wc -l` on WorldGame.cs under 1,350. No test sees the sparks, so the review build needs a night watched by eye.

### Step 5, one idea of direction: right, do it before step 3 part C

- Turned twice, word for word: UiCatalog.cs:92, GhostArrows.cs:30. Also PlacementTool.cs 326, 866, 867, 1132, 1527, 1529. Three hand wraps of an angle: those two and PlacementTool.cs:1042.
- SideOf still differs on an exact diagonal: `>=` at PlacementTool.cs:866, `>` at sim/Game/State.BeltTiles.cs:28. Matching the sim moves a perfect diagonal drag by one side: a tiny play change, so say so in the commit.
- UiSocket.side (an angle) next to PlaceBeltPiece.toSide (a sim side) is still the trap. The rename touches UiGameBridge, so shift-world gets one line.
- Put the new file in the Check~ project, so a test can compare it with the sim's Sides.

Check: `git grep -n "% 360 + 360" -- unity/Assets/Hollowtide/UI/Scripts` shows only the new file; `make ui-check` count up by the new tests.

### Step 6, cut World into parts: drop the cut, keep the small fixes

- **Today.** 9 files, 4,432 lines (4,475 on the page).
- **Measured, by counting names, so read it as size, not proof.** World.Combat uses names from World.cs 463 times, Structures 67, WallPlan 24, Tiles 23. World.Tiles and World.Structures use each other 85 times, and ForkChain leans on Belts and Structures 71 times. So Fighting can lift out, but Building and Factory are one lump through the tile map, and the page's clean five is optimistic. From outside: sim/Game reaches into World 442 times across 13 files (Sim.Commands.cs 166), sim-tests 240 across 13.
- **Why drop it.** About 680 outside lines move, for a gain only the next game sees, inside the jam. My page said after 1 December and asked Yassine that question; check he meant to overturn it before it runs. The tick order in World.Step and the one Rng (World.cs:53, part of the hash at 351) both have to stay exactly as they are, so when it runs it runs as one job.
- **Keep now, shift-sim, each a small commit.** 19: inline bodies in Sim.Commands.cs, UpgradeBuilding, MoveBuilding, Rebuild, GrowHearthfire. 21: nine RealSim.cs lines, 102 to 148, 267, 676, 680, 723. 22: RockOr at RealSim.cs:333, 404, 408. 13: Sim.cs:87 now 7 fields. 31: UiGameBridge.cs:782. 33: eight helpers now, WallEdgeTests.cs:13 is new. 38, 47. 42: part done in 51bf600.
- **Take out of the row.** 12 is closed.

Check for the small fixes, the one place the hash proves something: three replay outputs byte for byte equal, `make sim-check` same count, and `git grep -n "sim\.World\." -- unity/Assets/Hollowtide/Bridge/RealSim.cs` empty (21 and 22 only).

### Step 7, names leave the kit: split it

- **Now, cheap and safe, shift-feel.** 53: the asmdef holds. Feel uses no internal member of FeelHooks, and nothing in World/Core, World/Game or World/Editor names a Feel class. There are 10 files now: Emerge and StoreLooks are new. 54: WorkLayer.cs:102, 104, 116, FeelShots.cs:157, Worksite at FeelHooks.cs:75; WorldGame.cs:553 already reads the role. "drill" lives in 7 files.
- **Cheaper than the plan.** The feel hook words do not need a table. FeelHooks is this game's door, so move the file from World/Core to World/Game, no line changes, and the kit is clean of them.
- **After the jam.** Damage kinds: an enum at sim/Core/Tables.cs:9, a fixed 7 long array on EnemyKind, 36 uses in 5 files, all for the next game. The camera is only HeroFocus, HomeFocus and FollowHero (CameraRig.cs:27, 97, 208), a rename for later.
- **Hold 55.** Mac only since 6 Nov, and the loupe is touch only, so moving its camera cannot be checked by hand without forcing touch on (HollowtideUI.cs:59). The two lines in UI/Hollowtide.UI.asmdef do no harm until the kit is lifted out.

Check: `git grep -n '"drill"' -- unity/Assets/Hollowtide` empty; the Feel asmdef compiles under `make unity-bridge-check`; `git grep -n "Hollowtide.Feel" -- unity/Assets/Hollowtide/World/Hollowtide.World.asmdef` empty.

### Also changed since the review

- Closed: 48's first half (content/check.py:563 to 570 walks map waves); the balance page is still open. 52 (FeelHooks.RunStarted exists, FeelHooks.cs:18); check that the three guesses in Feel went. 61.
- Not in this plan and worth more than most of it: 50 (art .meta files and the rewritten scene) and 51 (KeptClips). Neither changes play, and the repo has to clone clean by the deadline.

## Order after the verification (shift-game-design, 6 Nov 11:10)

Step 0 first: fletcher out of sim-tests, bots, UI and World, one commit per owner. Then 2, then 5, then 3 (delete, move the shot script, split), then 4 and 1 (shrunk: the half size bug is already fixed, about 100 lines of second reader go), then the small fixes of 6 and the Feel part of 7 (asmdef, "drill"). Step 6's cut of World into parts and the damage kind and camera tables wait until after 1 December unless Yassine says otherwise: the page itself put them after the jam, and the sim session is in the gameplay batch daily. Proof per step for Bridge, UI and World: a compile check (make unity-bridge-check, granted) with a before and after dump, since the replay hash cannot see them.

## Ledger (filled as steps land)

| Step | Commits | Tests before, after | Replay hashes unchanged | Date |
|---|---|---|---|---|
| 0 (fletcher, guards) | sim 60d9879; ui 978c720, c533af9, e32be98; world 11c3a17, 630e7eb; world proof tool adbaedc | sim 346 to 346; ui 290 to 282 (8 fletcher rows, traced) | sim: yes | 6 Nov |
| 2 (event numbers, RockOr out, CopyFrom gone, one ToUi, AskedCache, GameMaps, DamageKinds, Fill split) | world 96635b8, bfd4c4f, 7d685c1, c067bb9, abadc8f | no sim or UI code touched | bridge proof diff empty on the catalog and three run logs (be96969a2077a16b, e84451c4bd007e58, 7186fbb78df77f27); one accepted word change: a tree tile on Forest terrain says blocked, not forest | 6 Nov |
| 1 (bridge reads the sim's tables: repairs, feeds, upgrade prices, unit cap, caps from limits.json; one LoadAll left) | world 7a84b55 | no sim or UI code touched | bridge proof diff empty on the old before files | 6 Nov |
| 6 bridge half (no sim.World in RealSim, DebugFeed as a command) | world 7a51d64 | sim synced to 34682b2 | bridge proof diff empty (bf224fb739aa985f, 71a9532d17e6c67c, e135a18e5ab8dbc5); feed= logs "fed" instead of a tower count | 6 Nov |
| 4 (PlaytestLog, AdminScript, Opening out of MainBoot, 374 lines; terrain and event loop out of WorldGame, 1,348 lines; nodeRadius out) | world e85f63f and the terrain commit | compile inside Unity clean | world is outside the proof: a night watched by eye in the review build | 6 Nov |
| 6 small fixes (13, 12, 19, 31, 38, 21 sim half, 33, 42 partly) | sim 4147597, 97cf99e, 3ebb143, 481994f, 88c2c65, 34682b2, 2835ed0, 2159283 | 350 to 350 each | yes, byte for byte on three logs (8783a359dc8cfce2, 5867dea9f5388ef2, 57c284bdf9ebf478) | 6 Nov |
| 4 leftover, finding 30 (one point in polygon helper MapView.Inside replaces four copies) | world e8dc63d | compile 0 errors | bridge proof diff empty (bf224fb739aa985f, 71a9532d17e6c67c, e135a18e5ab8dbc5) | 6 Nov |
| 3 item 2 (PlacementTool runs on tiles only, about 290 lines of one metre code out; TileSize setters do nothing until MainBoot drops them) | ui f4409c5 | ui-check 282 to 282 | bridge proof ran to done; next ui-shots will differ from the 16:20 baseline on purpose (ghosts sit on tiles) | 6 Nov |
| 4 leftover, finding 23 (fog tests to RenderSnapshot, frame cap to SimRunner) | world c558d37 | compile 0 errors | bridge proof diff empty, same three hashes | 6 Nov |
| 3, dead socket layer (End.on, End.side, BeltPoints socket branches out; a line end no longer glues to a socket) | ui 1169ea6 | no compiled test file changed | bridge proof ran to done | 6 Nov |
| 4 leftover, finding 24 (minimap reads water from the sim's grid) | world b4e646c | compile 0 errors | bridge proof diff empty on three runs; the minimap is outside the proof, lakes and winter ice checked by eye in the next build | 6 Nov |
| 3 item 3 (OneShot into UiShotScript, 573 lines moved unchanged; HollowtideUI.cs keeps one call) | ui 5faca59 | no compiled test file changed | bridge proof ran to done | 6 Nov |
| 4 leftover, finding 32 (one stall names table in RenderSnapshot, read by UI and FeelHooks, same words) | world 3b5de0b | compile 0 errors | bridge proof diff empty on three runs | 6 Nov |
| 3 item 4 and 5 (one pure Scripts/SideMath.cs with SideOf, Angle, Step, from GhostArrows and BarRow; UI keeps >= on the exact diagonal, the sim's > noted, belts never run diagonally) | ui 09959ac | ui-check 282 to 292 (11 new, 1 moved) | bridge proof ran to done, Bridge untouched | 6 Nov |
| 4 leftover, LookChecks (MainBoot 374 to 196 lines, switches in World/Game/LookChecks.cs; -worldshot quits through a timed step, same 1.5 s) | world f42ce1a | compile 0 errors | bridge proof diff empty; the switches are outside the proof, first real use is the next smoke and click test (herolog). Step 4 Bridge and World leftovers done; CampChips and woodsIds to feel still open | 6 Nov |
| 3 and 5, socket side to angle in three steps (ui adds angle with side forwarding; world switches UiGameBridge.cs:110 and WorldGame.cs:729 and drops its own conversion copy, identical to SideMath.SimToAngle; ui deletes side) | ui e294891, world e4067e8, ui 7e5d06b | ui-check 292 to 292 | bridge proof diff empty on three runs; sockets drawn the same, seen by eye in build 6 | 6 Nov |
| 3 tidy, hud.TileSize dropped from MainBoot (ui deletes its do-nothing setter next) | world 397f4f0 | compile 0 errors | bridge proof diff empty; after build 6, nothing a player sees | 6 Nov |
| 3, finding 56 and the TileSize setter (touch flags once in TouchLayout; phone ghost drag on a tested GhostDrag, same behaviour by reading) | ui f902874 | ui-check 292 to 296 | bridge proof ran to done; the phone drag is unproven until the next phone build | 6 Nov |
| 3, findings 28 and 29 (line prices round in one place, StampBill.Shown; reason words in Scripts/ReasonWords.cs with BlockText, RoadWords and route words, every shown word kept, one dead needs_gate line gone; the sim half of 29 untouched) | ui cc59914 | ui-check 296 to 322 | bridge proof ran to done | 6 Nov |
| 3, finding 46 (UiGameBridge fills a bar row with row.Copy, reflection copy gone; fixes the shared upgradeCost and feedNote) | ui 56cfe42, world e88f47a | ui-check 322 | run logs identical; catalog diff shows only the reasons: line gone, which is ui cc59914 (reason words left the public field, ReasonWords tests guard them); proof-before retaken, the proof no longer sees reason words | 6 Nov |
| 3, centre target follow-ups (touch shot script aims at the cross; need words strip; card line wrap) and CameraRig comment | ui a696767, d74675b; world 6891626 | ui-check 309 | ui-shots and touch shots looked at | 6 Nov |
| 4 leftover, CampChips to feel in three commits (FeelHooks.Marks and InSight hooks; chips in WorkLayer.cs; CampChips and woodsIds deleted) | world 63d1ce8, feel e2320c4, world da7e4fd | compile 0 errors each | bridge proof diff empty on three runs, proof-before retaken; chips by eye in the next build. Step 4 closed; step 7 world half (camera and hook words) still open | 6 Nov |
| 7 world half, commit 2 (the word drill, a building content no longer has, out of Opening, WorldGame, RealSim, StubSim; the two opening=1 placements become lumber_camp) | world 54d7f31 | Unity compiled | bridge proof diff empty on three runs; the placements themselves proven by a hidden opening=1 run on maps/first after build 7 | 6 Nov |
| 7 feel half, finding 53 (asmdef for World/Feel): PARKED until after 1 Dec. Feel's plan is sound (one asmdef referencing Hollowtide.World only), but the phone build's high code stripping could silently remove the whole feel layer since nothing references it; needs a link.xml and a phone check, no play value before the jam | none | | | 6 Nov |
| 7 camera words (HeroFocus, HomeFocus, FollowHero rename): parked after 1 Dec, as ordered at 11:10 | none | | | 6 Nov |
| 7 ui half, the word drill out of UI (BarKeys, HollowtideUI, UiCatalog, UiIcons, FakeGame, UiTestBoot comments; drill.png gone; the test scene's drill is a mine) and the two render references out of the UI asmdef; finding 55 closed by the Loupe removal | ui 86f01af | ui-check 309 | Unity compile 0 errors, bridge proof ran to done; next ui-shots differ at the mine (card name, south output) | 6 Nov |
| 7 world half, commit 1 (FeelHooks.cs and .md moved to World/Game with git mv, BuildingRenderer owns the look table, Opening.cs comment says screenshot helper) | world 59cbfe1 | compile 0 errors, FeelHooks grep over World/Core empty | only the dotnet compile ran; the next Unity run is the first import of the move. World half of step 7 done except the parked camera words | 6 Nov |
