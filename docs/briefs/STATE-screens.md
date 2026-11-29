# STATE-screens (feed-the-towers-screens), 25 Nov 2026

Job: cards cosmetic-screens and cosmetic-world, BRIEF-cosmetic-list.md points 1 to 7. Commits 3d2de34e and c30c7781. ui-check 700 passed, ui-compile 0 errors. No build run, nothing seen in the game yet.

## Done
1. Build bar icon: the short-of-material tint (BuildBar.ShortIcon) was 0.34 grey, which multiplied the picture to near black under its black outline, so it read as a missing icon. Now a soft dim (0.66 grey, 0.85 alpha). A short building also keeps its grey tile and the missing material's picture on its corner.
2. Refiner card: cause was the game's rate (whole items over the last minute in 10 s buckets, so it jumps by one as a bucket drops off) and a bar fed once a second by the card snapshot. Rate now runs through MakerCardPlan.SteadyRate, bar through MakerCardPlan.ForwardBar (moves on by itself at the item's speed, never goes back, resets only when the figure falls by more than half). Proper fix would be the rules counting over a fixed window: that is core's file (sim/Game/State.cs BuildingStats).
3. Gatherer card: the rules do have progress for gatherers (sim/Core/World.Belts.cs, ExtractCarry into Building.Progress). The card's job figure only covers recipes, so the bar reads the building's own progress and the item time from 60 over the rated rate. Same bar as the refiner's, shown only while it digs.
4. Material cursor: SwordCursor (UnitOrders.cs) shows the node's item picture in place of the arrow over a rock or tree that is open and has something left. A sword wins over it.
5. Green flag: NOT done. The status mast is World/Core/BuildingLights.cs (world's file, sizes typed as constants there, not in the look table). Asked the lead who edits it.
6. Lock: only over the rock under the pointer, words "Needs fire level 3" (ReasonWords.NodeLock).
7. Ring by a cliff: Ghost.RingLevel holds every piece at the building's foot height (Ghost.FootHeight, the rule placed buildings use). All building rings use it (attack, gather, sight, repairer).

## To see in the next build (proof scenes still to name with shift-audit)
- A shortage building on the bar (icon visible, dimmer, material on corner).
- A refiner running for a minute: rate steady, bar only forward.
- A lumber camp or mine card with its bar.
- Hover a tree and a locked rock; select a tower on a cliff edge.

## Other idea for the flag (point 5, not built)
Drop the cloth and keep only the lantern on a short pole, the colour on the glass, size from the look table.

## FTT-169 Storehouse halves on the cursor (26 Nov, commit 1bf25f59)
- HeroControls.World asks the game which half of a storehouse is under the pointer (IUiGame.StoreHalfAt, default None, hero.HalfAt filled in HollowtideUI.Build.cs). In (left): red arrow down with the item he carries. Out (right): blue arrow up with the item it would take out. SwordCursor.Show draws the arrow (a sprite made in code, tinted).
- The right click acts by half (HalfClick): In puts in or says he carries nothing; Out loads the item last loaded from that storehouse, else the pile's only item, else opens the picker. Left click still selects the building.
- Not done, needs others: the bridge line UiGameBridge.StoreHalfAt must call WorldGame.Current.StoreHalfAt (until then the halves never show); lighting a half under the pointer is a drawing job (world), the screens only have the cursor and the hint.

## FTT-100 EMPTY alarm (26 Nov, commit 56c78a9f)
- WorldOverlay.MakeAlarm: disc 24 px, ! 18, EMPTY 10 on a 56 by 12 box, one CanvasGroup at alpha 0.5 (AlarmAlpha) over disc and both texts. Child texts do not inherit an Image's alpha, hence the group.
- Not done: the before and after proof picture needs a side build from shift-audit.

## store-half-clicks (26 Nov, commit a475fe90)
- The take-out half asks the storehouse's own hopper (UiBuilding.hopper, a store holds one item), never the global pile; a ruin or rising frame shows no half. Both rules are in StoreHalfPlan (pure, tested in ui-check). The older note above about the last loaded item and the pile's only item is out of date.

## store-half-ruin (26 Nov, commit e6bb53d0)
- StoreHalfPlan is gone: its rules are HeroControls.StoreHalves (nested, in HeroControls.StoreHalves.cs, a pure partial that ui-check compiles alone). Refusal(wrecked, rising) gives the right click's reason for a ruin or a rising store; the Building case in World refuses first, before halves and the generic store paths.

## slope-words (26 Nov, commit f56ae321)
- ReasonWords has slope (A slope: build on the flat); cliff reads A cliff edge: build on the flat. ReasonCoverageTests reads the rules' Reasons class, so a new refusal code fails ui-check until it has words.

## tileplan-test-grade FTT-192 (26 Nov, commit c8e9ac85)
- TilePlanTests reads Hollowtide.Core.Grid.SteepestGrade (the rules constant) for the cliff test, no typed 2f. ui-check green (712).

## sawmill-card-flicker FTT-217 (26 Nov, commit 5b21e0f3)
- Cause 1: the rules clear the job (Building.Recipe -1) for the one tick between a cycle end and the next start; the card (read once a second) hit that tick and showed Idle: waiting. MakerCardPlan.Working: cooking, or inputs held with no idle reason and no endBeside, is working. Rules state is right, nothing for core.
- Cause 2: the cycle end read 2 s then 2.5 s because TotalSeconds was worked out from the already stepped bar and the stale seconds left; now worked out once from the game numbers before the step.
- Not fixed, for core to judge: State.Cards SecondsLeft = rec.Seconds * (1 - progress) ignores RefinerSpeedScale, so with a refiner speed tech the end reads too long.
- Take down overlap: card buttons now shrink and wrap their words inside (best fit). The shot shows an extra fifth button frame whose long text "Take down: too far: walk closer" spilled; I could not tell which action it is without playing, needs his eyes.

## belt-select-upgrade-ui FTT-221 (26 Nov, commits 1214df5e, 2d9a15df, 939d06da)
- A click selects a belt tile (PickAt, Picked.Kind.Belt); Panels has a belt branch: title, life, speed and burn lines from BeltCardPlan (the belt row ladder, UiStep incl. burnScale), Upgrade (UpgradeBuilding on the tile) and Whole run (UpgradeBeltRun through restoreCmd, R key), prices and reasons from Check.
- The step is read from RenderSnapshot.BeltTier in FillBelts. Live life and burning are not on the card: the rules give only the tier.
- Needs the belt row tiers in content (belt-tier-icons) before any button shows; with no tiers the card has no upgrade buttons. Not played in the game yet.

## belt-drag-upgrade FTT-233 (26 Nov)
- New bar tool "Upgrade belts" (PlaceMode.UpgradeBelts, row "upgrade_belts" in the Tools group of UiCatalog), swept like Repair: PlacementTool.UpgradeBeltsFrame sends UpgradeBuilding on each belt tile passed (one tile one step, paid per tile), the cursor names the price or the refusal. BarRow.IsTool is now the one list of the UI's own tools.
- ui-check 719 green and ui-compile 0 errors; not compiled in Unity, not played. Needs the belt tiers in content (belt-tier-icons) before any tile can step. No key assigned to the tool yet.
- Also FTT-221: the selected belt's run is lit (HollowtideUI.SelectedBeltIds, WorldGame.SelectedBeltIds), commits f9b0e111 and a594a7ac.

## cover-screens FTT-442 (28 Nov)
- 14 new tests in UI/Check~/CoverScreensWordsTests.cs and CoverScreensDataTests.cs, each seen red with its rule broken and green after. ui-check 791 to 805; screen lines run 95.3% to 97.1%.
- To measure: add coverlet.collector 6.0.0 to the check project for one run, with IncludeTestAssembly=true (the test assembly holds the screen files, coverlet skips it otherwise); undo before commit.
- Still not run by any test: BeltGesture.cs (38 lines, the drag into a port and the flick route) and BlueprintPlan.cs (12 lines, the open last belt tile). Next worker: start there. Five TilePlanTests were red before this card (not mine).

## gallery-readable FTT-455 (28 Nov)
- Store counters: MakerPlan.StoreLabelScale picks the biggest of 1.7, 1.35, 1, 0.75 that lies over no other building (each building is its upright line on the screen, foot to top, from WorldOverlay.FillBodies). General rule for any dense base, no map name. 5 tests in StoreLabelScaleTests.cs, each seen red.
- Bay names (World/Game/GalleryLabels.cs, asked nobody: the card named it): a dark plate behind each, and a size kept at 26 pixels tall on the screen whatever the distance (never below the old size). Compiles; NOT seen in a picture yet, needs a proof scene from shift-audit.

## 28-29 Nov night, final build (feed-the-towers-screens)
- Landed and in review: FTT-442 cover-screens (14 tests, area lines run 95.3 to 97.1%), FTT-445 tile tests and the 18 false reds (the ui stamp copy lacked docs/CONTRACT.md, tests_stamp.sh), FTT-455 gallery (store counters shrink until they cover no building: MakerPlan.StoreLabelScale; bay names on plates, capped to their bay width, GalleryLabels.cs frame margin 1.5 and drop 0.03), FTT-472 stale marker (WalkPlan.ReachedMark), FTT-479 Focus first row kept on a focus step (KeyHintPlan.StepKeepsPanel, Spotlight) with the arrowToUi arrow, FTT-471 edge pan (SideMath.EdgePan, CameraRig reads it; a guess at the cause, needs his play check at the top edge), FTT-470 camera keys line (content/tutorial.json step 1 helper) plus TutorialContentTests, FTT-477 no teleport (button, key, card tile, CardKeyPlan.Recall gone, the recall step gone from live tutorial; the rules keep RecallHero and heroRecalled for frozen fixtures), FTT-498 fletcherline fed from the north (31f90948).
- FTT-436 scene clock: Parade.FastClock.cs, the paced clock plus Time.captureDeltaTime, HALF a rules tick of game time a frame (a whole tick moved a belt piece exactly 0.25 m, on the checks' limit; two ticks in a frame lost events), the sim waited via SimRunner.LoopsDone. Only scenes in FastClockScenes use it (fletcherline, lumbermachine, garrisonday). parade.sh starts windows at -fps 30; FrameCap holds scripted runs at 60. garrisonday green at 71 s (was 89); lumbermachine waits for the batch with 15fc9c93 (expect about 50 s); fletcherline needs the one-door answer (FTT-503).
- fletcherline: since FTT-396 the fletcher (combiner) takes input from the north only. The scene now feeds wood straight down and stone joined from the side on ONE belt: all placements accepted but 0 crafts in 300 s, most likely the one-door deadlock (the wood fills the belt and the door, the stone behind it never arrives). If the rules answer is one door per good, the scene needs a door per good; Parade.MachineBelt.cs and the belt watch still feed a combiner from the west (stale the same way).
- Open: FTT-473 tutorial-show-target (step titles say their own action, every step with a place target points at it; core2 made CameraRig.ShowPlace and agreed on a hook: add `public System.Action<Vector2> OnShowPlace` beside OnFindHero in HollowtideUI.cs and call it once per step at the step start when t.hasSpot, keyed on t.game + ":" + t.step, from HollowtideUI.Tutorial.cs; tell core2 the commit); the picture of the camera keys step and of the tutorial marks (needs a tutorial scene in the next batch).
- Traps: commits go through the ui/content stamps queued in the build lock (retry loops of 15 s; a loop that ends silently did not commit, check git log); a loop with `git add && git commit` dies when add hits index.lock; content commits need the content audit green; never edit ReasonWords.cs, ContentData.cs, ContentWords.cs, PlacementTool.cs while art2's FTT-480 is open (check it landed).

