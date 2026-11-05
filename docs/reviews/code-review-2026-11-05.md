# Code review: how Hollowtide is built, 5 November 2026

Written by shift-code-review. Report only, nothing fixed. The page Yassine reads is /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/reviews/code-review-2026-11-05.html

First pass read at commit 4bd28d9 plus what was uncommitted in the shared checkout at that moment (shift-sim's tutorial work: sim/Game/Tutorial.cs and edits to Sim.cs, Sim.Commands.cs, Content.cs, Commands.cs). Line numbers come from that tree and will drift. Everything here is from reading the code and from one read only search script. No dotnet run, no build, no game run, so "bug" means the code says so, not that it was seen on screen. Findings already in the Codex A, B, C reviews and the sim rules review are not repeated.

Paths below are short, under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/. "Bridge" is unity/Assets/Hollowtide/Bridge, "UI" is unity/Assets/Hollowtide/UI/Scripts, "World" is unity/Assets/Hollowtide/World.

## Second pass, evening of 5 November

Read at ff6cf5a: every code commit from 0b8fe93 to there, plus a look back at one tile and core levels (those landed before the first pass, so this pass only looks for what they left behind). Same limits: read only, no dotnet, no build, no game run. Findings 48 to 61 are new, ranked by value over cost; numbers 1 to 47 keep their meaning.

The short version: nothing broke a wall, and the feel layer is the cleanest new code in the repo. The new risk is not in the code but around it: Play moved to Mountain hold while the bot, the balance page and the content check still look at First light. The old chains are still costing: two touch words needed edits in Tutorial.cs, RealSim, RenderSnapshot (twice), UiGameBridge and UiModel (commits 7426a81, 8165321).

### New findings

48. **Play runs on a map the checks do not watch.** Where: Bridge/UiGameBridge.cs:302 starts Play on Mountain hold, whose nights live in content/maps/mountain-hold.json under "waves". content/check.py reads waves.json only (line 404, 524); check_swarm never sees a map's rows, and a map's enemy names are not checked. content/balance_page.py never reads waves at all. `make headless` defaults to first.json (tools/headless/Program.cs:142) and sim/Game/Bot.cs:76 has its hand plan for First light only. What covers it today: sim-tests/Game/MapWavesTests.cs loads the map's waves. Why: the nights the player really meets are the ones no balance tool shows, and a typo in a map's enemy name throws at game start, then the game falls back to another map (finding 49). Smallest improvement: check.py walks every map's "waves" with the same rules, the balance page gets a Mountain hold block, and the bot sweep runs on it too. Owner: shift-content, shift-sim.

49. **Which map goes with which mode lives in seven places.** Where: Bridge/SimRunner.cs:28, Bridge/UiGameBridge.cs:302 and 349, World/Game/MainBoot.cs:70 and 85, UI/UiCatalog.cs:203 and 204, sim/Game/Content.cs:154. What: "the first map" used to mean the game's map, so both fallbacks (UiGameBridge.cs:349, MainBoot.cs:85) send a failed load there. Now a broken Mountain hold drops a Play run onto First Night's map, with no tutorial running. Smallest improvement: one small GameMaps class in Bridge (Play, Tutorial, Sandbox, Fallback), used by all of them; the UiCatalog rows are placeholders and can go. Owner: shift-world.

50. **Art files have no meta files in git, and the scene is rewritten by every build.** Where: about 105 .meta files under unity/Assets/Hollowtide/Art are untracked (git status), and unity/Assets/Resources.meta. Unity keeps each asset's id in its .meta, so a fresh clone invents new ids. ArtTable.asset holds 96 of them; MainScene.Make refills that table on every build (World/Editor/MainScene.cs:68), so a build survives, but the first open of a clean clone shows a broken table. The jam repo has to be public, so a clean clone is a real reader. Separately, 6 of the commits since 0b8fe93 touch World/Main.unity, 3 of them only "as the build rewrites it": about 150 lines of new random ids each, with no meaning, and a conflict waiting between sessions. Since MainScene.Make builds that scene from code, the file is a build result. Smallest improvement: commit the metas once. For the scene, commit it only when World/Editor/MainScene.cs changes. Owner: shift-game-design decides, shift-content commits the metas.

51. **The clip list is a rule held by a comment.** Where: World/Editor/SmallerImports.cs:8 to 11 and 22. A clip name used in code but missing from KeptClips is gone from every build, with no error. Line 21 says the names come from HeroLook.cs and WorldGame's Bake calls, but World/Feel/Worker.cs:12 uses them too. It nearly bit already: Sit_Floor_Idle landed in a separate commit (152d7e3) after Worker needed it, and Worker falls back to Rest quietly (line 162), so a miss looks like a design choice. I compared every clip name in code with the list today: all present. RogueHooded.fbx.meta does not hold Sit_Floor_Idle yet, so the 8 character metas will change at the next import. Smallest improvement: one Clips class of named strings, used by HeroLook, Worker, the Bake calls and SmallerImports, so a new clip is added once. Owner: shift-world, with shift-feel for Worker.

52. **The feel layer has no "new run" signal.** Where: World/Core/FeelHooks.cs:101 Reset is internal and silent. So each part guesses: World/Feel/Worker.cs:117 (a building more than 12 metres away means a new run), World/Feel/CutTrees.cs:70 (the set went empty), World/Feel/WorkLayer.cs:119 (the transform changed). All three work today, each by a different guess, and the next feel piece adds a fourth. Smallest improvement: `public static event Action RunStarted`, raised from Reset; WorkLayer drops all its workers, shops, cuts and hops there, and the guesses go. About 10 lines. Owner: shift-world for the event, shift-feel for the rest.

53. **The feel layer could have its own wall for one file.** What: nothing in World/Core or World/Game names a Feel class (searched), since WorkLayer starts itself. Today that is only a habit. An asmdef in World/Feel referencing Hollowtide.World and Hollowtide.Bridge makes it a compiler rule, the same protection that keeps the UI clean. Check first that Feel uses nothing marked internal; WorldKit and ModelStamp have no internal members. FeelShots writing WorldGame.LookAt, LookYaw and LookDistance would still compile, since those are public. Smallest improvement: that one asmdef. Owner: shift-feel.

54. **Feel names buildings by hand, and a new extractor would get a hammer.** Where: World/Feel/WorkLayer.cs:75, 77 and 89. What: anything that is not lumber_camp, mine or drill counts as a refiner, so a third extractor (a quarry) gets a hammer and no worker, with no error. FeelHooks already knows the difference (WorldGame reads "kind" to fill worksiteKinds) and drops it. "drill" is in no content row: it survives in WorkLayer, WorldGame, MainBoot, UiCatalog, UiIcons, HollowtideUI and BarKeys. Stall names now have a fourth home (Worker.cs:149, 162 to 165; finding 32). Smallest improvement: add `Extractor` to FeelHooks.Worksite; delete drill in one sweep. Owner: shift-feel, shift-world.

55. **The UI folder now reaches into the renderer.** Where: UI/Hollowtide.UI.asmdef references Unity.RenderPipelines.Universal.Runtime and Core.Runtime, for one line in UI/Scripts/Loupe.cs:90, and Loupe makes a world camera. Finding 20 no longer reads true word for word: the UI still cannot see the sim, but it no longer references nothing. It matters for the reuse plan, where the UI should lift out with no renderer attached. Smallest improvement: UI keeps the window and PickGate; a LoupeCamera in World makes the picture, and MainBoot wires it with a callback the way hud.MakeBuildingLook works. About 30 lines move, then the two references go. Also unmeasured: while aiming, the phone draws the scene twice, small. Owner: shift-ui, shift-world.

56. **Tap or aim is written twice.** Where: UI/Scripts/PickLift.cs PickGate is pure and tested under make ui-check, which is the right pattern. UI/Scripts/TouchLayout.cs:134 to 146 repeats the same choice inline for the building ghost, with its own flags (dragging, dragAiming, dragFrom, dragAt) and no test. Smallest improvement: a second small pure class beside PickGate for the ghost, or one gate with a mode. Owner: shift-ui.

57. **WorldGame keeps growing, and shift-feel just showed the way out.** Where: World/Game/WorldGame.cs is 1,685 lines (1,618 at the first pass). Mountains added about 100 lines of terrain work (BuildMountains, DrawRocks), road 23. Going the right way: CampAxes left, 44 lines, once the feel layer took the job. Left over: nodeRadius is written and never read (lines 608, 634), CampChips (line 1227) and woodsIds are feel work, `r.Look + 3` is a bare number. RockMesh tries three places for one model (ArtTable, World/Hex, HexFull). Smallest improvement: finding 17's terrain split now, while one session is near it; move CampChips to Feel; delete nodeRadius. Owner: shift-world.

58. **Core levels left two small repeats.** The level proof in content/check.py is excellent, keep it. What is left: UI/Scripts/UiCatalog.cs:160 pulls the number back out of the text "locked_2"; Bridge/UiGameBridge.cs:821 and 844 are the same line, as are 826 and 846, in two copies of the row builder; line 724 still reads "revealRadius", which the levels no longer have, they say sightTiles (finding 36). Smallest improvement: Result.NeedsLevel as a number, and one FillRow(row, spec). Owner: shift-sim, shift-world.

59. **Old names after one tile.** Map.StartRevealRadius is now live sight for the whole game, not a start reveal (sim/Game/Sim.cs:272). costPerMetre, costIsPerMetre and perMetre live on in the Bridge, the UI and Content.cs. Finding 14 is still open: 24 lines with OneTile across the UI and MainBoot. Smallest improvement: rename when next touched; finding 14 is the one that buys something. Owner: shift-ui, shift-sim. Low.

60. **Look switches keep arriving.** Where: World/Game/MainBoot.cs now holds 21 switches, plus -corestage (draws the core at a level) beside core= (really sets it), which are easy to confuse. yaw= landed under camera='s comment (line 166). Feel adds -feelshots and -feelkind, and FeelShots is 149 lines shipped in the game. Same shape as finding 16: move to one LookChecks class. Owner: shift-world. Low.

61. **The road stand-in undercounts its own replacement.** Where: World/Game/WorldGame.cs RoadTiles says only that function changes when State.EnemyRoad lands. The field still walks the state chain, 7 stops (finding 9). The straight line also crosses the ridge on Mountain hold until then. Owner: shift-world. Low.

### Status of the first pass

- Closed: 2 (SimIds used everywhere), 3 (stamp copies plain, PlaceBuilding.material gone), 5 (one rule for arrow speed; 52567c0 settled that the speed table is in world units), 12 (no events read in Tutorial.cs now).
- Partly: 1 (ranges now come from the sim's tables, UiGameBridge.cs:56; the second reader stays for everything else). 4 (arrows stick; bare numbers remain at WorldGame.cs:197, 241 to 243, 1418). 6 (gap price fixed; the UI still cannot see the running half wood).
- Open and still worth it: 7 (event numbers hand typed), 8 (ApplyExtra now 12 fields), 9 (CopyFrom took 2 more edits today), 14, 16, 17.
- Changed: 20, see finding 55.

### What holds, new this pass

- FeelHooks: the feel layer reads sim numbers and events, owns no clock, and needed no sim change. BuildingRenderer.Make replaced three copies of the same lookup with one door.
- A map's waves use the same reader as the ring's (Content.cs ReadNights), with no second parser.
- PickGate is pure and tested. CameraRig.HoldInside is small and readable. Rocks went instanced, so no object per rock.

## The short version of the first pass

The walls between the layers hold, and the compiler enforces them: the UI folder references nothing, and World cannot see the sim. The trouble is one layer in: the Bridge. It keeps its own copy of the content reader, the id layout and the event numbers, and it copies every field by hand through a long chain. Three of the four real bugs below come straight from those copies. So the best value is in the Bridge, and it is cheap, since no gameplay changes.

## Ranked by value over cost

Each finding: where, what, why it matters, the smallest improvement, who owns it.

### Real bugs caused by a repeated rule

1. **The Bridge reads content a second time, and gets the units wrong.** Where: Bridge/UiGameBridge.cs:726 to 730 (range, minRange, revealRadius, workRadius), and the whole second reader at 615 to 680 and 691 to 852. What: content lengths are in tiles (content/limits.json says "lengthsIn": "tiles", the sim doubles them in Content.cs `Len`), but the Bridge copies the raw number, and PlacementTool.cs:398 to 400 draws it as world units. Why: every circle on a ghost is half the true size. An arrow tower's range is 9 tiles, 18 world units; the ghost draws radius 9, which is 4.5 tiles. A lumber camp's work circle is 3 tiles and shows 1.5. The player places by that circle. This reader also skips rings.json, so a ring patch to a building never reaches the bar. Smallest improvement: for today, multiply those four by GameContent.TileSize in one place. Better: fill the catalog from sim.Content.Tables, which already has ring patches and tile scale applied, and drop Repairs, Feeds, UpgradeCosts and NextLevel. Owner: shift-world.

2. **The id layout is copied by hand and the copy is wrong.** Where: World/Game/WorldGame.cs:224 and 1455 test kind 2 for a unit; sim/Core/Basics.cs says KindProjectile is 2 and KindUnit is 3. Also the same bit sums at WorldGame.cs:188, 193, 197, 200, 209, 212, 214, 226, 1461, World/Core/FeelHooks.cs:172 to 173, Bridge/UiGameBridge.cs:481 and 515. What: the knight's shield spark can never fire, and a pyromancer's flame cone is drawn at the tower's size. Why: the next person to touch ids copies the same sum. Smallest improvement: a small SimIds class in Bridge (IsEnemy, IsUnit, Slot) built on Hollowtide.Core.Ids, used everywhere; World can reach Bridge. Owner: shift-world.

3. **The stamp charges for stone and lays wood.** Where: UI/PlacementTool.Stamp.cs:105 and 121, UI/UiModel.cs:200, Bridge/RealSim.cs:240, sim/Game/Commands.cs:10. What: the UI's PlaceBuilding carries material, RealSim drops it, and the sim's PlaceBuilding has no such field, though CONTRACT.md section 5 names "PlaceBuilding's Material". Why: copy a stone tower and the bill adds the stone, the ghost says yes, and a wood tower appears. Smallest improvement: the sim adds Material to PlaceBuilding with one combined price and Check, or the stamp sends UpgradeBuilding after it. This is a call for shift-game-design; see the question on the page. Owner: shift-sim and shift-ui.

4. **Arrows stuck in the ground follow a stale magic number.** Where: World/Game/WorldGame.cs:237 says `e.Kind == 1`, commented as an arrow. content/buildings.json:8 makes plain arrows "physical", which is 0. What: a plain tower arrow never sticks, only pierce shots do, such as iron arrows. Same magic numbers at WorldGame.cs:193, 238 to 240 and a copied name list at World/Game/SoundPlayer.cs:81. Smallest improvement: pass damage kind names through ISimSource like ItemNames, and compare names or named constants. Owner: shift-world.

5. **The hero's arrows fly at half speed.** Where: sim/Game/Content.cs, `g.BowShot` with `ProjectileSpeed = 24`, while `Speed()` multiplies tower arrows by LengthScale, so they fly 48. Why: same word, two units. Smallest improvement: use Speed("arrow", h). Owner: shift-sim.

6. **Broken belt repair states the wrong price.** Where: UI/HollowtideUI.cs:1290 to 1291 passes a length in world units to BarRow.LineCost, which wants tiles. A 4 tile gap says 4 wood and costs 2. Also UI/PlacementTool.cs (DrawnCost and LineCost) ignores the sim's TilePaidAhead running half wood (sim/Core/World.Tiles.cs:382), so the ghost can say 1 wood when the sim takes 0. Smallest improvement: divide by the tile here; have Check return the price for belts as it does for walls (Result.Cost). Owner: shift-ui, shift-sim for Result.Cost.

### Cheap changes that stop the next bug

7. **Event numbers are copied by hand.** Where: Bridge/RenderSnapshot.cs:299 to 311 retypes the numbers. BeltIgnited, BuildingMoved, HeroUnloadRefused and TutorialFinished are missing. Smallest improvement: Bridge references the sim, so write `public const int Hit = CoreEvents.Hit` and `(int)EventType.HeroLoaded`, and the compiler keeps them equal. Same for the casts in UiGameBridge.cs:349 to 353 and `s.HeroState == 6` at 385. Owner: shift-world.

8. **One sim answer travels through seven places.** Where: sim Result, RealSim's Last* fields (Bridge/RealSim.cs:295 to 314), RealSim.CheckFull (352), SimRunner.ApplyExtra (Bridge/SimRunner.cs:151), the copy in StepOnce (210), UiGameBridge.Send (330), UiResult. Why: forget one stop and the field is silently null. Smallest improvement: one `UiResult ToUi(G.Result r, object command)` in RealSim, used by Apply and CheckFull; ApplyExtra goes, SimRunner carries that UiResult. Removes about 40 lines. Owner: shift-world.

9. **RenderSnapshot.CopyFrom is 77 hand written lines used once.** Where: Bridge/RenderSnapshot.cs:168 to 244, called at SimRunner.cs:127 (and BridgeCheck). Why: every new field must be added there or it is stale for one frame. Smallest improvement: call Sim.Fill(buffers[1]) at start and delete it. Check BridgeCheck first. Owner: shift-world.

10. **Four copies of "ask in the background and cache".** Where: Bridge/UiGameBridge.cs TryCheck (56), TrySockets (98), TryRoutePoints (131), TryRouteBelt (155), each with its own cache, asked set, 0.3 and 1 second numbers. KeyOf (199 to 255) also uses reflection. Smallest improvement: one small `AskedCache<TKey, TValue>` class. Also Asked (183) is static and never cleared. Owner: shift-world.

11. **Screen caps do not read limits.json.** Where: Bridge/RenderSnapshot.cs:283 hard codes 2000, 1200 and so on, though its comment says they come from content; Bridge/RealSim.cs:164 guesses the web from `TicksPerFrame <= 2`. Why: raise maxEnemies in content and the extra enemies live in the sim but RealSim clips them at `me.Capacity`: invisible enemies. Smallest improvement: read Tables.Limits after Create, or make it a content check. Owner: shift-world.

12. **Tutorial reads events for gameplay.** Where: sim/Game/Tutorial.cs:155 to 157 (uncommitted). CONTRACT.md section 5 says events are never for gameplay, and the buffer drops events when full, so the step could never pass on a busy tick. Smallest improvement: bump a counter where the hero's unload lands. Owner: shift-sim.

13. **SimOptions copied field by field.** Where: sim/Game/Sim.cs:86. This is how StartLevel was lost in Codex A finding 4, and every new option must be retyped. Smallest improvement: a Clone method, then set MaxRing. Owner: shift-sim.

### Shape of the classes

14. **PlacementTool still carries the old sim.** Where: UI/PlacementTool.cs, 22 uses of OneTile. MainBoot.cs:98 always sets the tile to 2, so the old branch never runs in the game. Dead in play, by reading: ForkSnap, SocketPointSnap, EntrySnap, BeltEnd, SocketsInto, PiecePoints, SnapEnd, OneStep, about 250 lines. The class's own comment says they go when the old sim goes. Catch: UiTestBoot never sets TileSize, so the UI test scene runs only the dead path; set it there first. Smallest improvement: make Tile a constant of 2, delete the branches. Owner: shift-ui.

15. **PlacementTool does too many jobs.** Where: UI/PlacementTool.cs plus .Stamp.cs, 1,952 lines, about 150 field lines, with flags shared by all tools (pressing, drawn, Dragging, linePending, routed, usingRoad, rowPending, boxing and more). Cancel at line 127 resets 19 things by hand; miss one and a tool remembers a past gesture. Smallest improvement, after finding 14: one small class per tool (point, row, line, take down, stamp) behind one Frame method, so a tool's flags die with it. Picked and its hit test go to their own file. Owner: shift-ui.

16. **A 570 line test script lives in the game's main UI class.** Where: UI/HollowtideUI.cs:273 to 846, OneShot, 41 percent of the file, holding most of the file's 44 lines with hard coded content names. Smallest improvement: move it unchanged to its own class UiShotScript. World/Game/MainBoot.cs lines 134 to 181 are the same shape. Owner: shift-ui, shift-world.

17. **WorldGame is seven jobs.** Where: World/Game/WorldGame.cs, 1,618 lines: terrain meshes, nodes, piles, forks, lights, hit effects, the event loop (176 to 267), and the model tables. Smallest improvement: first the event loop into WorldEffects.cs, then terrain building into TerrainBuilder.cs. Owner: shift-world.

18. **RealSim.Fill is one 250 line method.** Where: Bridge/RealSim.cs:445 to 698. Smallest improvement: one method per block (FillHero, FillBelts and so on); no logic changes. Owner: shift-world.

19. **Sim.Run keeps rules inside the switch.** Where: sim/Game/Sim.Commands.cs:239 to 301, Upgrade, Move, Rebuild, Grow written inline. The one path for Check and Apply is the best idea in the sim; keep it. Smallest improvement: move each body to a Do method like its neighbours. World.Combat.cs at 1,214 lines could split into towers, units, enemies and shots, but after the tutorial, since shift-sim is in there daily. Owner: shift-sim.

### Plugging together

20. **What holds.** The UI asmdef references nothing, so it cannot touch the sim. World references Bridge and UI, never the sim. Commands go through one door, and MainBoot wires UI and World with callbacks. Check and Apply share one path. Fog has one test (UiGameBridge.FogState). Keep all of it.

21. **RealSim reaches past State.** Where: Bridge/RealSim.cs:585, 589, 632 (sim.World.BeltSpeedScale, sim.World.Tables), 99, 114, 142. CONTRACT.md section 2 says two doors. DebugFeed (137) writes the sim's stock through a read only reference, on the sim thread. Smallest improvement: BeltSpeedScale and belt speed on State; DebugFeed as a real admin command. Owner: shift-sim, shift-world.

22. **A rule lives in the Bridge.** Where: Bridge/RealSim.cs:362, RockOr turns "blocked" into "rock" or "forest" after the sim answered, for buildings and forks only. CONTRACT.md section 5t lists rock and forest as sim reasons. Smallest improvement: the sim answers them itself. Owner: shift-sim, then shift-world deletes it.

23. **The fog test sits in the UI bridge.** Where: UiGameBridge.cs:530 to 538, read by World/Core/TerrainRenderer.cs:117. Also FrameCap reads UiGameBridge.FrameCapFps. Smallest improvement: move both to RenderSnapshot or SimRunner, since they are not about the UI. Owner: shift-world. Low.

24. **The minimap redraws terrain from polygons.** Where: Bridge/UiGameBridge.cs:573 to 592, with a literal 4 for ramps. The contract says the polygon is not the blocked shape, and the real grid is already in Map.GridTerrain. Smallest improvement: read the grid. Owner: shift-world.

### The same rule in several places

For each: every place, then the one place it should live.

25. **Snapping to a tile.** sim/Game/Sim.Commands.cs:100 and 106, sim/Core Grid.SnapCorner, Bridge/RealSim.cs:35 to 48 (a second rule for before the sim exists), UI/PlacementTool.cs:182 to 202, UI/TilePlan.cs Centre and Corner, UI/PlacementTool.Stamp.cs:27 to 28, content/terrain.py and content/groves.py. Risk: the UI ones assume tile centres on odd numbers. That holds only while a map's width and height in tiles are even: all maps are today (100 by 70, 80 by 50), a 101 wide map puts every stamp half a tile off. Live in: the sim's SnapTile; Stamp asks through the snap rule. Add "width and height even" to content/check.py. Owners: shift-ui, shift-content.

26. **Sides and rotation, three number systems.** Sim side (0 north, clockwise), angle (0 east, counter clockwise), rotation (0 north, clockwise). Places: sim Sides and BeltShapes.SideOf, UI/GhostArrows.cs:30 and 32, UI/UiCatalog.cs:89 to 92 (Turned twice, word for word), UI/PlacementTool.cs:321, 850, 851, 1110, 1475, 1477, UI/BlueprintPlan.cs:84, Bridge/UiGameBridge.cs:112. UiSocket.side is an angle and PlaceBeltPiece.toSide is a sim side, with the same word. SideOf differs on an exact diagonal (`>` in the sim, `>=` in the UI). Live in: one pure file in UI (it can go under make ui-check), and rename UiSocket.side to angle. Owner: shift-ui.

27. **The socket table.** content/buildings.json inputs and outputs, sim/Core/World.Sockets.cs:23 to 36 (defaults by role), UI/UiCatalog.cs default switch, Sim.Links. Every building row now has them. Live in: content only; defaults go when a check says all rows carry them. Owners: shift-sim, shift-ui.

28. **Price rounding.** sim/Core/Tables.cs:69, UI/UiCatalog.cs:44, UI/BlueprintPlan.cs:181 and 184, UI/RowPlan.cs Pay. See finding 6. Live in: the sim, through Result.Cost. Owners: shift-sim, shift-ui.

29. **Reasons to words.** UI/UiCatalog.cs table (needs_gate twice with different words, on_water never sent), UI/PlacementTool.cs BlockText (1234), RoadWords (1177), AskRoute (1342). In the sim, "wrecked", "already_stone", "no_stone", "no_target" are bare strings beside the Reasons class. max_level, not_damaged, not_movable, wrecked and run_over have no words and fall to the automatic form. Live in: the catalog table, later content. Owners: shift-ui, shift-sim.

30. **Point inside a shape.** sim/Core/Grid.cs:154, World/Core/Ground.cs:71, World/Game/WorldGame.cs:971, Bridge/UiGameBridge.cs:604, Bridge/RealSim.cs:372 (nothing calls it), content/terrain.py:34. Live in: Grid.PointInPolygon for the sim side, Ground.Inside for Unity. Owner: shift-world.

31. **Node kind to item.** sim/Game/Content.cs NodeKindToItem, Bridge/UiGameBridge.cs:734, UI/HeroControls.cs:126 (covers three kinds, writes "iron ore"). content/nodes.json already has "item", but the loader only walks its code table, so a new node kind in content is ignored. Live in: nodes.json, sent through the node's data. Owner: shift-sim.

32. **Stall names.** Bridge/UiGameBridge.cs:541, World/Core/FeelHooks.cs:71, words in UI/UiCatalog.cs. Live in: one Bridge table. Owner: shift-world.

33. **Test fixtures.** A "rich sim" helper is written 7 times: sim-tests/Game/Review2Tests.cs:14, 339, 576, 781, Nov4Tests.cs:252, TileTests.cs:16, UI/Check~/ForkGhostSimTests.cs:27. Live in: sim-tests Fixtures, one Rich(level, ring, tweak). Owner: shift-sim, shift-ui.

Found clean: map to screen has one door, WorldKit.ToWorld and Ghost.Ground. The bar key table has one home, UI/BarKeyMap.cs.

### Content as data

34. **HollowtideCatalog is a stale shadow of content.** Where: UI/UiCatalog.cs:168 to 370. Merge costs 8 wood there, 1 in content; fork 5 wood and 2 iron, 1 wood in content. The Bridge overwrites most of it. Item names and colours are never overwritten: wood is #a0682f here and #8a5a2b in items.json, so a pile icon and the belt item can differ. Keys "name", "plural" and "icon" in items.json are unread by the game. Smallest improvement: bar rows and words from content, placeholders move to FakeGame. Owner: shift-ui, shift-world.

35. **Numbers in code that belong in content.** The closed rift bonus 0.5, twice (sim/Game/Sim.cs:397, 486), projectile speeds and the 18 fallback (Content.cs), ruin reach 2.5 (Sim.Hero.cs:319), the hero's start offset (Sim.cs:157), World's sunburn 5 at WorldGame.cs:209, ChainRange 3 in sim/Core/Tables.cs. Smallest improvement: start with the rift bonus in one helper. Owner: shift-sim, shift-content.

36. **Content keys nothing reads.** limits.json atCap (all three), the old costPerMetre fallbacks in Content.cs and UiGameBridge.cs:775 (no content row has that key any more), hearthfire "woodToReach" feeds only the old no bill path (Sim.cs CoreHasBills, WoodToNextLevel), tutorial.json dayWaitsForThePlayer, byFirstEnemies, wavesFromFile. UiHearthfire.growWood and nextLightRadius are unread; the Bridge fills the second from "revealRadius", which the levels no longer have. Smallest improvement: delete, or say in content/NOTES.md that they are for later. Owner: shift-content, shift-sim.

37. **Loader defaults live twice.** HeroConfig and CalendarConfig field values, and again the defaults in the J calls (Content.cs). They can disagree and a missing key hides. Smallest improvement: required keys throw ContentException. Owner: shift-sim.

### The two sim layers

38. **Core still passes, with a narrow test.** sim-tests/Core/CoreTests.cs:544 bans the contract's words, and no banned word appears in sim/Core. By eye: "winter", "knight", "arrows" and "stone tips" appear in comments only. Tower is used on purpose (BuildingRole.Tower, StepTowers); the contract lists towers as Core, so that is fine. Tips, Daylight and LakesFrozen are this game's ideas named generically. Smallest improvement: add winter, summer, knight, palisade to the banned list and reword those comments. Owner: shift-sim. Low.

### Tests

39. **The strong part.** make ui-check compiles six pure UI files and runs them against the real sim, including every building's ghost arrows. This is the right pattern; keep growing it.

40. **The gap is exactly where the bugs are.** The Bridge has no test at all, PlacementTool is not compiled by ui-check, and World's reading of Bridge numbers is untested. Findings 1, 2, 3, 4 all live there. Smallest improvement: pull the catalog building and UI to sim command mapping into files with no UnityEngine, add them to the Check~ project, and test "ghost range equals sim range" and "every UI command reaches the sim with every field". Owner: shift-world, shift-ui.

41. **Tests by date, not topic.** sim-tests/Game/Nov4Tests.cs, Review2Tests.cs, ReviewTests.cs. A worker cannot tell where a test belongs or if one exists. Smallest improvement: rename when next touched. Owner: shift-sim. Low.

42. **Brittle numbers.** 191 assertions in sim-tests/Game compare to a bare number; many are content's numbers, like GameTests.cs:125 and 157 (40 and 30 wood). When shift-content or the bot rebalances, these fail with no rule broken. Smallest improvement: read the price from content in the test (`pile before minus cost`); keep bare numbers in TinyGame tests. Owner: shift-sim.

43. **FakeGame and StubSim have no safety net.** Bridge/Stub/StubSim.cs (479 lines) is still SimRunner's default; UI/Test/FakeGame.cs (759 lines) judges commands by its own rules. Nothing compares them with the sim, and CONTRACT.md section 7c says Yassine never sees them. Smallest improvement: delete StubSim and require a maker; shrink FakeGame or freeze it. Owner: shift-world, shift-ui.

### Small tidying

44. **Comments on the wrong lines.** Bridge/RenderSnapshot.cs:104, 127, 129, 132, sim/Game/Commands.cs:201, 225. They describe the field above or below. Owner: each file's owner. Low.

45. **Old code in the project.** unity/Assets/Hollowtide/Scripts (Hollowtide.Showcase, about 1,700 lines) still compiles with the game; game/ is the Godot try, though game/tools is still used. Move game/tools out, drop the rest after the jam. Owner: shift-game-design. Low.

46. **Reflection in catalog copies.** Bridge/UiGameBridge.cs:828 calls MemberwiseClone by reflection, and feedNote and upgradeCost stay shared between copies. A Copy method on BarRow fixes both. Owner: shift-ui. Low.

47. **Two records of commands.** Sim.Recorder and RunLog both log Apply. Owner: shift-sim. Low.

## What will hurt in the next three weeks

- **Play's map.** Tuning Mountain hold with tools that look at First light. Findings 48 and 49.
- **Feel keeps growing.** Each new piece needs the run signal, the role on Worksite and the clip list. Findings 51, 52, 54 are cheapest now, with 8 small files.
- **Enemy road and other new state.** Each new field is a trip through the long chains, finding 61. Do findings 7, 8, 9 first.
- **Cost of adding one thing today.** A new command: sim record, UI class, ToSim, KeyOf SameAsLast, Copy, FakeGame (6). A new state field: State, Fill, RenderSnapshot field, its constructor, CopyFrom, Refresh, UiModel (7). A new result field: 7, see finding 8. A new building: buildings.json, HollowtideCatalog, BarKeyMap, WorldGame.BuildingModels, TowerMotion if a tower (5).
- **Levels.** Finding 1 again: every level number reaching the bar goes through the second reader. Bar kinds are checked by CheckBarKinds at run time only.
- **Blueprint stamp.** UI/PlacementTool.Stamp.cs:38 to 43 asks one Check per piece per frame, up to 200. On the web that is 200 sim checks a frame. On desktop each uses the reflective key, and the 512 entry cache clears as the stamp moves. Add one batch check, or ask only when the stamp moves a tile.
- **Bot rebalancing.** sim/Game/Bot*.cs holds 55 content names. A table at the top of Bot.cs keeps it from breaking on a rename. Bot.Generic.cs:20 static GapTowers is known from Codex A.

## Suggested order

Now: 48, 49, 50, 51, 52, which touch no gameplay. Then 7, 8, 9, 14, 16, 57. Then 26, 34, 40, 54, 55, 56. The rest as files are touched.
