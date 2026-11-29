# feed-the-towers-core2: state, 27 Nov

A second rules worker (sim/, sim-tests/) beside feed-the-towers-core. Same rules as docs/briefs/STATE-core.md (read it first): tests through make targets only, a new rules level with its own number, B16 never rises (new code in new nullable partial files, edits to old files kept on their lines).

## Landed 27 Nov: FTT-381 belt elevator, rules 147, save generation 48

- A belt line drawn straight across a cliff edge lays an elevator: the two belt tiles on either side of the edge, bound as one (sim/Core/World.Elevator.cs). The first tile is longer by the rise, so things keep the belt's speed and spacing and arrive later by rise over speed.
- Its row is belt_elevator (read in sim/Game/Sim.Elevator.cs). The live content has no row yet (card elevator-row), so the live game still says too_steep.
- Hooks in old files, one line each: BeltBars and RulesNow (World.Structures.cs), Pinned (World.Tiles.cs), CheckBelt, BeltGroundWhy, AddBelt, FreeBeltTile (World.BeltLaying.cs), the death loop (World.Dead.cs), ruins (World.BeltRuins.cs), steps (World.BeltTiers.cs, Sim.BeltTiers.cs), build seconds (World.Sites.cs), no junction or building on it (World.Forks.cs), price and line statuses (Sim.Placing.cs).
- Tests: sim-tests/Game/BeltElevatorTests.cs, 17, 16 red with the rule switched off, all green with it.

## Open

- His 20:22 ask (cliffs not at a clean 90 degrees): the rules accept any straight crossing of one edge, a corner of a stepped edge included (test On_a_cliff_whose_edge_is_not_a_clean_straight_wall...). Measuring every map's cliff faces is not rules work.
- The FTT-373 port check is not written yet; the elevator's in and out are the middles of its outer sides on one straight line (test Its_in_and_out...).
- A line may still end on the side of an elevator tile (a dead end, it links nothing, rules 18).

## Landed 27 Nov: FTT-369 refiner lanes (rules part), rules 148, save generation 49

- A row with "lanes": 2 takes at its back tiles only, one lane per tile, and gives at the front tile of the same lane (World.Sockets.cs InSidesFor, World.RefinerLanes.cs LaneOf). "laneTwoStep" names the step of its ladder that opens the second cutter; below it a belt into lane two waits.
- Lane two is a struct in a World dictionary (stock, output, cutter), swapped into the Building for one StepRecipe call, so one recipe rule serves both. A new class there would have needed a why note (the commit-msg hook).
- The rows themselves are map's card refiner-lane-rows (all four refiners two wide with Plank, Stone, Iron; the calculator; maps and tutorial spots).
- The fletcherline jump is not caused by a plain 2 wide refiner: 4 tests follow every belt item every tick and see none.

## FTT-391 belt handover, rules 149, save generation 50

- A row's "handoverSeconds": each thing the building makes counts in its output at once but may leave only that long after it was made (World.Handover.cs). One hook after StepProduction reads the tick's ItemProduced events, so every way of making is held alike. Pace and output cap unchanged.
- Known limit: a laned building's lane two items are held in the same queue as lane one's (same item kinds), so with both a handover and two lanes, lane one may wait a little longer than its own time.

## Working in the shared tree

- Stage only inside the commit command (my script: stage the paths, commit, unstage on refusal). Anything left staged blocks the other sessions' commits.
- Another session may have a temporary line in a file you share (a red-proof switch). Commit only your hunk: git diff that file, keep your hunk, git apply --cached.
- B17: a missing optional number on a row reads as 0, never another typed default.

## Landed 27 Nov late: FTT-391 picture and FTT-408, rules 151, save generation 52

- FTT-391 picture (3cd2e1e8): per building BuildingHandoverShare, BuildingHandoverSeconds, BuildingHandoverTileX/Y (World.HandoverTo, the in edge of the next way out's belt tile). Expired holds are dropped before the picture reads them (World.Handover.cs Drain).
- FTT-408 (7c93d3ee): a gatherer row's "nodeReachTiles" lets it stand beside its node (World.NodeReach.cs Reaches: straight out from a side, never a corner), working the nearest free one and the next full one within reach when it is bare. Picture BuildingWorksX/Y. The rows ("nodeReachTiles": 1 on every gatherer) are map's.
- Numbers taken by 27 Nov night: rules 146 to 151, save generations 47 to 52 (core 150 RulesOnePort and 51).

## Landed 27 Nov night: FTT-421, rules 152, no save field

- FTT-421 (38a6433d): a thing held for its hand-over no longer counts against outputCap (World.HoldNotSlow.cs CountedOut, read by every cap check in World.Belts.cs and World.StoreStock.cs). A thing whose hand-over ends this tick is still left out: the makers step before the belts, so counting it would stall a gatherer for one tick, and a stall throws away its progress (the first try gave the camp 38 a minute, not 59).
- Live content: the 4 GuidedStartTests (belt routes, "no_route", "no belt fits") fail on the tree's content with the committed rules too: map's uncommitted content, not the rules.
- Numbers taken: rules 146 to 152, save generations 47 to 52.

## Landed 28 Nov: FTT-422, rules 153, no save field

- FTT-422 (392729e3): a building whose things all still wait for their hand-over keeps its turn on the same way out (World.HeldTurn.cs TurnWaits, read in StepBelts before the turn moves on). Before, the turn moved on by the number of ways every tick, so a camp with two lines always gave on the same one (64 and 3 a minute). Test: sim-tests/SideBeltTakesTests.cs.
- His 15 Nov rule stands (the lead chose B): a belt that only passes a building takes nothing from it. A first try at a rule 153 letting it take was dropped.
- guided-wood finishes on seeds 7, 8 and 9. guided-stone now stops at step 5 on all seeds, "No junction on the lumber_camp's belts can reach the tower" (no_branch): the tutorial player's belt layout, told to screens.
- RulesNow lives in sim/Core/World.RulesLevels.cs since core's split (d8aa8c11).
- Numbers taken: rules 146 to 153, save generations 47 to 52.

## Landed 28 Nov: FTT-423, rules 154, no save field

- A refiner never blocks its entry (World.RefinerPass.cs PassOn, CanPass): what it cannot take now rides through to its exit like a product, from a belt end at the entry or from a fork or plain belt junction on the entry tile when none of the junction's other ways takes it. ItemArrived Other 1 marks a passed thing; the tutorial's itemsArrived skips it.
- The lead's rule A (World.NoDeadEnd.cs): a plain junction never sends a thing down a way whose line ends at a building that never takes that kind, while another way can. Needed because pass-through puts mixed things on exit belts (guided-stone step 6: stone stood at the tower for good).
- Tests: sim-tests/RefinerPassTests.cs. A test that feeds a junction must not alternate two kinds over two ways: the junction takes turns in step with it and never shows the jam (use wood, wood, stone).
- Long tests (10 min) need DebugFireImmortal(true): the game was lost at about 529 s and the world stopped ticking.
- Numbers taken: rules 146 to 154, save generations 47 to 52.

## Landed 28 Nov: FTT-425, one test starter, no rules change
- Every rules test takes its game settings from sim-tests/TestGame.cs: TestGame.Options() for the shared ones, TestGame.Options(so => so.StartLevel = 2) or TestGame.Options(so => { so.A = x; so.B = y; }) for what differs. Never write new SimOptions in sim-tests; check B19 (docs/tools/architecture/test_settings.py, goal 0, jam) refuses it, and IgnoreFog or DebugRevealAll anywhere in sim-tests or tools/headless.
- A setting every test needs goes into TestGame.Options once. FTT-388 deletes IgnoreFog: then only TestGame.cs changes on the test side.
- tools/headless still builds its own SimOptions (real tool options); only the fog words count there. The Unity side (Parade, RealSim, AdminPanel, FakeGame) is world's next card.
- The rewrite was a script (balanced braces, top level commas): /private/tmp/claude-501/-Users-yassineboujida-workspace-game-jams-game-off-2026-hollowtide/0eeb246b-a7f0-4410-ae18-09977d365dab/scratchpad/starter.py
- A commit touching tools/headless waits for the bots' fault tests (bots stamp); commit again when the stamp log says passed.

## Landed 28 Nov: FTT-429, why the tests are slow (a report, no code)
- The report: docs/design/test-speed.md. The lock was held 6.9 of 20.6 hours; rules tests took 3.7 h of it, Unity side builds 2.1 h. Saved outputs show about 19 h of waiting for the lock from 22 to 28 Nov.
- One rules run is 174 s of tests for 124 s of work on 12 cores: the last 57 s wait on FilmTests' 112 s test. A trx file's startTime is the report time: a test starts at its end minus its duration.
- Proof scenes play in real seconds: SimRunner reads Time.unscaledDeltaTime, which Unity's fixed frame step (captureDeltaTime) does not change.
- Cards made from it: FTT-433 to FTT-439 (test-times, rules-tail, heavy-tests, scene-clock, belt-step-test, beltwatch-short, live-content-reuse).

## Landed 28 Nov: FTT-433, make test-times (no rules change)
- make test-times FROM=2026-11-27T15:51 TO=2026-11-28T12:27 TRX=tmp/test-times/ftt429.trx gives the report's numbers (sim-test median 213 s, lock 6.9 h, test run 174 s, tail 57 s). Code in tools/test_times/ (shared.py holds the one family table both the runs and the waits use).
- The test run length is the trx Times start to finish (174 s); first test start to last end is 173 s.
- FilmTests' 112 s test runs from 33 s to 145 s of that run, not to the end; the class ends at 167 s with its other tests. FTT-434 should look at the whole class, not only that test.
- Bot tests show one 5 s run alone in the machine log; their stamp logs (44 s) stay the ruler for them.
- A commit of tools/ (sim area) and Makefile, docs/, retired/, CHANGELOG.md (design area) must be two commits.

## Landed 28 Nov: FTT-434, rules suite 174 s to 58 s (no rules change)
- The cause was the memory cleaner, not one long test: twelve test threads on the workstation cleaner made the object heavy tests 5 to 8 times slower than alone. sim-tests csproj ServerGarbageCollection=true cut the work of a run from 1780 s to about 500 s. Memory of the test program about the same (6.3 GB). Quick JIT off made it worse (256 s).
- His six longest tests are off: [OffFact]/[OffTheory] in sim-tests/Off.cs skip them in every run whatever the filter; make sim-test-off (HT_TESTS_OFF=1, --filter Suite=Off) runs them.
- Classes start longest first (sim-tests/LongestFirst.cs) from sim-tests/fixtures/class-times.txt; refresh: make sim-test, then make test-times CLASS_TIMES=1 (reads tmp/test-history/last/sim-test.trx, kept by FTT-449's recorder).
- The Makefile often holds other sessions' hunks: commit only mine through a private index (scratchpad commit_mine.sh: read-tree HEAD, a hand made blob, commit, git reset the path).
- tools/headless (the bot tests) may gain the same from the server cleaner: not tried.

## Landed 28 Nov: FTT-437, belt jump check as a rules test (no rules change)
- sim-tests/View/BeltStepTests.cs: the busy abbey base (beltwatch's plan) through PlaceBuilding and RouteBelt; per tick, every belt item: step at most 0.6 m, its prev equals an old item's place (to 0.001), appear and vanish only within a building's half width plus 1.5 m. 0.6 s for 6000 ticks.
- The picture has no item ids: continuity is checked by matching ItemPrev to the old tick's places, and every old place must be some item's prev.
- The frozen abbey has no pond, its stone nodes are "quarry", and belt_merge and belt_elevator are unknown kinds there.
- The repo's commit-msg hook refuses AI attribution lines: plain messages.

## Landed 28 Nov: FTT-432, the rules cut into parts (no rules change)
- docs/design/rules-parts.json: 14 parts plus bots and shared; every file under sim/Core, sim/Game, sim/View and sim-tests once (test data folders once each, as shared). Made from file names by word rules, with a few overrides; the generator is not in the repo.
- Sim.cs 369, World.cs 404, State.cs 225 lines. Part files are in sim/Game/Parts and sim/Core/Parts (the lead narrowed the card's touches to those folders, so they are new files, not the existing topic files).
- The move was done by a script that reads whole members (comments above them included) and proves every source line lands in one output. Commits e99aa620 (State), 9bb98053 (Sim), aa1e8f68 (World).
- B16 counts header lines of a new file: turn #nullable enable on where the moved code passes it, else the gate refuses a pure split.
- The full suite on the shared tree had 17 red (MoneyMatrixTests, untracked, and TowerTierTests) from other sessions' unfinished files; on a worktree of HEAD plus only these files it was 1710 green.

## Landed 28 and 29 Nov: FTT-486 (157), FTT-495, FTT-501, FTT-502 (159) and the barracks bar
- FTT-486, rules 157 (d457cb58): a full refiner waits, nothing rides through it (his overrule of 154: "It blocks and that's it. We have filters"). World.RefinerPass.cs CanPass is the one switch. Multi input makers with one entry then deadlock on mixed belts: his answer is one door per input (map's FTT-503); FTT-497's four bot tests wait on it.
- FTT-495 (c80b9f44): sim-tests/Game/RefusalReasonsTests.cs, one test per placing refusal. out_of_map cannot happen (Grid.CellX/CellY clamp to the edge): listed in content/words_audit.py UNREACHED; the dead line in World.Traps.cs stays (the lead's word).
- FTT-501 (7de84785, 15d1b972): World.NextStepPaceRatio, ItemRate.NextRatedMadePerMinute and NextRatedNeededPerMinute, World.BeltTopRate. A test that needs a ladder of a known length builds its own (the live mason has three steps).
- FTT-502, rules 159 (1246a14a): World.RulesSoldiersBlock in World.Changed.cs: a standing soldier whose unit row says "blocks" blocks the road again. Content: warrior and knight "blocks": true (his answer: melee soldiers block, archers and mages do not), committed in content's area. A tile holds one blocker mark: two soldiers on one tile share the first one's. Marks come from a once a second check: a test reads soldiers that stood still 2 s, never a fixed tick.
- The barracks bar (his play 29 Nov, same commit): the rules' training progress only goes up. The bridge fills four pictures in turn (SimRunner buffers) and each kept its own once a second card refresh, so frames alternated card ages. SnapshotFiller.FillCards fills once a second for the filler; pictures between copy the last fill (BuildingCard.CopyFrom, EnemyCardView.CopyFrom, a reflection test keeps them whole). SnapshotCardTests.
- Goldens (b17c83ff): core's 160 and 161 (a8a842d8) were committed with goldens written while the shared tree held my uncommitted RulesNow 159. Write goldens on a worktree of HEAD plus only your change, never in the shared tree.
- Numbers taken: rules 157 and 159 (core: 156, 158, 160, 161).

## Working in the shared tree, 29 Nov
- Rules tests no longer wait for the build lock (his rule 29 Nov); the make targets still go through with-lock.sh, which lets them pass.
- A worktree's tests: run the main repo's unity/tools/with-lock.sh and while_game_closed.sh on dotnet test <worktree>/sim-tests (scratchpad side_test.sh). The lock lives beside the script, so a worktree's own copy would not share it.
- Committing through a private index (GIT_INDEX_FILE) now fails: the owner check in .githooks/pre-commit reads the shared index and sees other sessions' staged files ("design sim", "sim ui"). When the working tree files hold only my hunks, commit by path (git commit -F msg -- paths) and retry on "cannot lock ref 'HEAD'" (a commit landed meanwhile), index.lock and "Refused for now". A new file needs git add first, retried while index.lock is held.
- docs/design/rules-parts.json is the design area: its line for a new test file is its own commit, before the rules commit.
- In the namespace Hollowtide.Sim.Tests.Game a bare Game(...) is the namespace: write GarrisonTests.Game(...).
- Core files must not name a kind (VocabularyTests: "knight" in a comment of sim/Core is refused).
