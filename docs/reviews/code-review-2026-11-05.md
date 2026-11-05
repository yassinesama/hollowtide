# Code review: how Hollowtide is built, 5 November 2026

Written by shift-code-review. Report only, nothing fixed. The page Yassine reads is /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/reviews/code-review-2026-11-05.html

Read at commit 4bd28d9 plus what was uncommitted in the shared checkout at that moment (shift-sim's tutorial work: sim/Game/Tutorial.cs and edits to Sim.cs, Sim.Commands.cs, Content.cs, Commands.cs). Line numbers come from that tree and will drift. Everything here is from reading the code and from one read only search script. No dotnet run, no build, no game run, so "bug" means the code says so, not that it was seen on screen. Findings already in the Codex A, B, C reviews and the sim rules review are not repeated.

Paths below are short, under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/. "Bridge" is unity/Assets/Hollowtide/Bridge, "UI" is unity/Assets/Hollowtide/UI/Scripts, "World" is unity/Assets/Hollowtide/World.

## The short version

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

- **Tutorial.** The sim side exists, the screen side has nothing: RealSim never sets SimOptions.Tutorial, ToSim has no SkipTutorial or StartRealGame, State.Tutorial has no path through the snapshot. Each is a trip through the long chains. Do findings 7, 8, 9 first.
- **Cost of adding one thing today.** A new command: sim record, UI class, ToSim, KeyOf SameAsLast, Copy, FakeGame (6). A new state field: State, Fill, RenderSnapshot field, its constructor, CopyFrom, Refresh, UiModel (7). A new result field: 7, see finding 8. A new building: buildings.json, HollowtideCatalog, BarKeyMap, WorldGame.BuildingModels, TowerMotion if a tower (5).
- **Levels.** Finding 1 again: every level number reaching the bar goes through the second reader. Bar kinds are checked by CheckBarKinds at run time only.
- **Blueprint stamp.** UI/PlacementTool.Stamp.cs:38 to 43 asks one Check per piece per frame, up to 200. On the web that is 200 sim checks a frame. On desktop each uses the reflective key, and the 512 entry cache clears as the stamp moves. Add one batch check, or ask only when the stamp moves a tile.
- **Bot rebalancing.** sim/Game/Bot*.cs holds 55 content names. A table at the top of Bot.cs keeps it from breaking on a rename. Bot.Generic.cs:20 static GapTowers is known from Codex A.

## Suggested order

Today, Bridge only, no gameplay change: 1, 2, 7. Then 8, 9, 14, 16, which clear the way for the tutorial. Then 26, 34, 40. The rest as files are touched.
