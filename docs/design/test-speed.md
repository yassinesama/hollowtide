# Why our tests are slow, and how to make them much faster (FTT-429, 28 Nov)

His order of 28 Nov: find out why the tests are so slow, then make them much faster, by running them faster or by testing the same things another way. Every number below names the log it comes from (the list of logs is at the end, L1 to L9). Nothing here was run for the report except one ordinary rules test run with a results file (L9, the lead's yes).

## The short answer

- **The lock is the real bottleneck, not one slow test.** Every heavy run (rules tests, Unity builds, proof scenes, bot runs) goes through one queue, the build lock (unity/tools/with-lock.sh: one run at a time, so two programs never fight over the Mac). In the 20.6 hours from 27 Nov 15:51 to 28 Nov 12:27 the lock was held 6.9 hours (L1). In the saved outputs from 22 to 28 Nov, sessions spent about 19 hours waiting in that queue, 578 waits, half of them over 31 seconds (L2). Every minute cut from a run is also cut from the wait of everyone behind it.
- **The rules tests use the lock more than Unity does.** In that window: rules test runs about 3.7 hours, Unity side builds with their proof scenes about 2.1 hours, bot builds and bot tests about 0.5 hours (L1).
- **Inside a Unity side build, the proof scenes are 80% of the time.** The build itself is about 37 seconds when warm (L4). The scenes play the game in real seconds: no scene speeds up game time, and the game clock reads Unity's "real" time (unity/Assets/Hollowtide/Bridge/SimRunner.cs:483, Time.unscaledDeltaTime), which Unity's fixed frame step does not touch.
- **The slowest scene check is mostly a rules fact.** The belt jump check (beltwatch, 220 s, L3) watches where the drawing puts each belt item. The drawing puts a belt item halfway between the rules' place one tick ago and now (unity/Assets/Hollowtide/World/Core/BeltRenderer.cs:255), so most of "did an item jump" is "does the rules' picture move each item smoothly from tick to tick", which a rules test can check in seconds with no Unity.

## Every test family, measured

Window: 27 Nov 15:51 to 28 Nov 12:27 (20.6 h, the team works round the clock, so this is one working day). "Share of the lock" is the family's lock time over the 6.9 hours the lock was held.

| Family | Runs in the window | One run (median) | Time in the window | Share of the lock | Where the time goes | Log |
|---|---|---|---|---|---|---|
| make sim-test, the whole rules suite | 27 | 213 s (14 runs alone in the lock, max 252 s) | about 1.6 h | 23% | build 15 to 30 s, then the test run itself 157 to 206 s | L1, L5 |
| Rules tests on the live content (make sim-on-live-content) | 22 | 206 s (11 runs, max 377 s) | about 1.3 h | 18% | a cold build in a new temp folder every time, then the suite without the safety net | L1 |
| make sim-test with a filter (one class or a few) | 177 | 16 s (78 runs) | about 0.8 h | 11% | almost all fixed cost: build check and test start, the tests themselves are a few seconds | L1 |
| Side build pass (compile check, Unity build, smoke, proof scenes) | 7 | 690 s (3 runs alone, max 1006 s) | about 1.3 h | 19% | scenes 4400 s, Unity build 1025 s, smoke 125 s of what the 5 second samples saw | L1, L4 |
| Final build (icons, side pass, web build) | 5 | 521 s | about 0.7 h | 10% | the web build's last step alone is 454 s | L1, L4 |
| Bot build (make bots-build) | 113 | 11 s (59 runs) | about 0.35 h | 5% | the dotnet build of tools/headless | L1 |
| Bot tests (make bots-test) | 10 | 44 s (53 runs in the stamp logs, max 67 s) | about 0.1 h | 2% | the fault tests themselves | L6 |
| The safety net (Suite=Regression) | inside make sim-test | see the class table | inside sim-test | | | L9 |
| Proof scenes (Parade.*.cs, one Unity app start each) | about 10 per side pass | 4 to 296 s, see below | inside the side pass | | the game played in real seconds | L3 |
| Mac smoke (mac_smoke.py --quick) | once per side pass | 7 s | under 2 minutes | | | L7 |
| Screen logic (make ui-check) | not in the lock | 712 tests in 1 s plus a build | small | 0% | | L8 |
| compile-check, ui-compile | not in the lock | not logged (about 30 s says the Makefile) | small | 0% | | Makefile |
| Icons | 2 | 37 s | about 1 minute | | | L1 |
| The push check | none in the window (last push 25 Nov) | | | | the whole health check, coverage run, guided games | unity/Logs/review |

### The proof scenes, one by one (last run of each, L3)

From the app's first log line to its last write, so it includes the app start (about 4 to 8 s: the shortest scenes take 4 to 9 s in all).

| Scene | Seconds | What it checks |
|---|---|---|
| fletcherline | 296 | the fletcher's press moves once per arrow the rules made, its saws turn only while it works |
| beltwatch | 220 | no belt item or machine piece jumps or hides, frame by frame, on a busy abbey base |
| lumbermachine | 132 | the lumber machine's moves against the rules' produced events |
| garrisondusk, garrisonday, garrisonnight | 88 to 96 | the barracks' soldiers at each time of day |
| sinking | 81 | nothing drawn goes into the ground or rock; runs in EVERY side build |
| looks | 76 | |
| fishingdip, sawmillcut, newmonsters, rampcheck | 34 to 54 | |
| the other 30 | 4 to 28 | |

What the 5 second samples saw running in the window (L1): beltwatch 1045 s, minemachine 685 s, sinking 640 s, lumbermachine 565 s, fletcherline 430 s, sawmillcut 390 s, fishingdip 295 s.

### Inside one rules test run (L9)

One make sim-test, 28 Nov 12:41, 1711 passed: the lock was held 3 min 3 s, the test run itself 2 min 53 s (174 s from the first test to the last), so building and starting take about 10 s when the code is already built.

- All tests together are 1490 s of work. Spread perfectly over the Mac's 12 cores that is 124 s, so the run takes 50 s longer than it has to.
- **Why: the last minute runs on one or two cores.** The tests run side by side, one class per core (xUnit, the test runner: tests of one class run one after another, classes run in parallel [S4]). All 12 cores are busy for the first 116 s. From 116 s to the end (57 s) fewer than 6 tests run, and for 33 s only ONE does. That one is FilmTests' "every frame read back is the frame written" (112 s alone, started at 55 s, ended at 167 s), then the small timing classes that must run alone (6 s).
- The heavy tests: 21 tests take over 10 s each and together 606 s, 41% of all the work. The rest, 1500 tests, take under 1 s each.

| Test | Seconds | Note |
|---|---|---|
| FilmTests: every frame read back is the frame written | 112 | plays 4600 ticks, writes a film, reads frames back; alone it sets the floor of the whole run |
| ReviewCTests (in Review2Tests.cs): the rift mother says who she drops | 76 | |
| RangeTests: the lanes run past and no building loses life | 53 | |
| NightTenCrowdTests: night ten of the abbey, nobody stuck | 39 | |
| SnapshotTests: every save generation loads and plays the same | 38 | |
| SaveTests: a two night run resumed from its save, same hash | 29 | |
| CanyonWalkTests, NightTenCrowdTests, SlopeRefuseTests, BotFamilyTests, BuildingMatrixTests | 20 to 27 each | |

Note: a test's own seconds are measured while 11 others run beside it, so each is a bit longer than it would be alone. The Mac has 6 fast cores and 6 slower ones (sysctl hw.perflevel0 and perflevel1), so a long test that lands on a slow core gets longer still.

### Waiting for the lock (L2)

578 waits in the saved outputs of 22 to 28 Nov, 68 538 s in all (19 h). Behind what:

| Waiting behind | Waits | Total | Median | Longest |
|---|---|---|---|---|
| a learner chunk | 175 | 5.4 h | 31 s | 1515 s |
| unknown (the lock's owner file was already gone) | 204 | 3.3 h | 10 s | 853 s |
| a bot build or bot test | 74 | 3.0 h | 30 s | 1882 s |
| a rules test run | 56 | 2.6 h | 86 s | 1787 s |
| a side or final build | 24 | 2.4 h | 313 s | 897 s |
| rules tests on live content | 45 | 2.3 h | 166 s | 615 s |

These are only the waits someone saved to a file, so the real total is higher.

## For each slow family: the faster way

The outside sources are S1 to S9 at the end of this section.

### 1. The whole rules suite (213 s a run, 27 runs a day) and the live content run (206 s, 22 runs)

- **Faster way A, longest first and no single giant.** Start the classes that take longest first, so the short ones fill the cores at the end (the usual rule for packing jobs onto several machines: longest first). xUnit lets a project choose the order of its classes (a collection orderer) [S4]. Split FilmTests' 112 s test into a few tests on shorter games, so no single test is longer than about a minute.
  - Still proves: everything; the same tests, the same checks.
  - Stops proving: nothing.
  - Expected after: the test run from 174 s to about 125 s (the 124 s floor of the work), make sim-test from about 213 s to about 165 s. That is about 50 s for each of 49 runs a day: about 40 minutes of lock time a day, and the same off every wait behind them.
- **Faster way B, less work in the 21 heavy tests.** They are 606 s of the 1490 s. Many play whole nights or many seeds; the same fact can often be shown on a shorter game or fewer seeds (a smaller copy of the situation, his rule for bot faults).
  - Still proves: the same fact on a smaller game.
  - Stops proving: whatever only shows up deep in a long game, so each shortened test keeps one long case, or the long case moves into the nightly run (way D).
  - Expected after: if the heavy tests are halved, the floor falls from 124 s to about 100 s.
- **Faster way C, the live content run reuses its build.** It builds the tests from nothing in a new temp folder every time (docs/tools/architecture/live_content_test.sh), then runs everything but the safety net. Building in one kept folder (still from the commit's files) keeps the "never the shared tree" rule and skips the cold build. And a stamp like the bots stamp (content hash plus rules commit already green) skips a run that already passed on exactly the same files.
  - Still proves: the same; the stamp only skips a run whose inputs are byte for byte the same as a green one.
  - Stops proving: nothing.
  - Expected after: measured first (step 1 counts the repeats); at least the cold build, about 30 s of each of 22 runs.
- **Faster way D, run only the tests a change can reach (test selection).** Big test setups map each test to the code it runs (from coverage) and, for a change, run only the tests that touch the changed files; build and data files always trigger the full run; the full run still happens before merging [S7]. We already have per line coverage (make health-full).
  - Still proves: the tests that could have changed.
  - Stops proving: a test whose result depends on something the map missed; so the full suite stays in the push check.
  - Expected after: a commit that changes one rules file might run a few hundred tests instead of 1711. Not recommended before 1 Dec: it is a new mechanism, ways A to C are safer and nearly as fast.

### 2. The proof scenes (about 4400 s a day inside the side builds)

- **Faster way E, a fast clock for scenes.** Today the game advances by the real time between frames (SimRunner.cs:483 reads Time.unscaledDeltaTime). Unity has a setting, Time.captureDeltaTime, that makes each frame count as a fixed slice of game time however long it took to draw, so a frame that draws in 5 ms still advances the game by 33 ms [S1]. One forum report saw tests run ten times faster this way [S2]. Two catches: captureDeltaTime does not change Unity's "unscaled" time [S1], so SimRunner must read the scaled time while a scene runs; and the scenes' 31 WaitForSecondsRealtime and 119 reads of realtimeSinceStartup (counted in Parade*.cs) stay in real seconds and must be looked at one by one. Most waits (439 WaitForSeconds, 421 WaitFor, which reads Time.time) follow the game clock and would speed up by themselves.
  - Still proves: everything the scenes check by numbers (positions, which clip, what the rules did), because each frame sees the same game moments.
  - Stops proving: anything about real time (a hitch, the frame rate, the perf scenes): perf*, the frame cap and the film video scene keep the real clock.
  - Expected after: a scene with no window (-nographics) can run several times faster; a scene in the proof window is held back by drawing, maybe twice as fast. Measured on three scenes first (fletcherline, lumbermachine, garrisonday).
- **Faster way F, the belt jump check as a rules test.** beltwatch (220 s, 1045 s a day) fails when a drawn belt item jumps. The drawer puts each item between the rules' place one tick ago and its place now (BeltRenderer.cs:255), so an item can only jump in the drawing if the rules' picture (RenderSnapshot, plain C#, no Unity) gives it a "one tick ago" place that is not where it was a tick ago, or if an item appears or vanishes in the middle of a belt. A rules test under sim-tests/View can play the same busy abbey base for thousands of ticks in seconds and check that for every item. beltwatch then keeps one short stretch for what only the drawing knows (machine pieces, the height on ramps and bridges, the hide spots).
  - Still proves: no belt item jumps in the rules' picture, on many more ticks than the scene ever saw.
  - Stops proving: nothing the short stretch does not still see.
  - Expected after: beltwatch from 220 s to about 80 s; the new rules test a few seconds inside make sim-test.
- **Faster way G, several scenes in one app start.** Each scene starts the app again (4 to 8 s each, the shortest scenes take 4 to 9 s in all). Unity's own test runner runs many tests in one player start [S3]. Small gain: about 1 minute per side build of ten scenes. Lower priority.
- **Faster way H, the sinking scene only when the drawing changes.** sinking runs in every side build (81 s, 640 s a day), even a build that only changed a rule. Running it only when models, looks or drawing code changed would save most of that. This was his ask on the hero card (21 Nov), so it needs his yes.
- **Looked at and not recommended now:**
  - Unity Test Framework play mode tests in the Editor [S3]: the Editor start and its script reload cost about as much as our 37 s build, and every scene would have to be rewritten as a test. Worth it after the jam, not before.
  - The Graphics Test Framework (compare a picture with a saved reference picture [S5]): it needs a reference picture per graphics card and a person to update them after each look change; our scenes already prove by numbers, not pictures. Useful later for "did the look change by accident".
  - Running scenes with no graphics (-nographics, already used for scenes that take no picture): with no graphics card Unity draws nothing, frames come back black, so picture scenes cannot use it [S6].
  - The Performance Testing package [S8]: it measures frame times; it does not make tests faster.
  - Running two scenes at once: the Mac froze twice with two Unity programs (CLAUDE.md), so no.

### 3. Waiting for the lock (about 19 h in the saved outputs of 22 to 28 Nov, 7 h 42 min on the board's own count)

- Every second cut above comes off every wait behind it, so ways A, E and F also cut waits.
- The biggest single cause in the saved waits is the learner chunks (5.4 h). A rules test run could join a learner chunk's turn like a bot build does (a "light" run, with-lock.sh), on half the cores (xUnit can cap its threads [S9]), the same "6 cores each" split he chose for the two learners on 23 Nov. Not measured yet; it needs his yes because it changes who shares the Mac.
- The web build inside a final build holds the lock about 8 minutes (454 s for its last step, L4). It is not a test, but every test waits behind it: keep it for builds that ship (final_build.sh already has WEB_ONLY for the other direction). shift-audit's call.

### Sources

- S1 Unity manual, Time.captureDeltaTime: https://docs.unity3d.com/ScriptReference/Time-captureDeltaTime.html
- S2 Unity forum, running test scenes faster with a fixed frame time: https://forum.unity.com/threads/dealing-with-physics-framerate-in-unit-tests.990539/ and https://discussions.unity.com/t/fast-time-simulation/1694141
- S3 Unity Test Framework, running tests from the command line (-runTests, -testPlatform PlayMode or a player): https://docs.unity3d.com/Packages/com.unity.test-framework@1.4/manual/reference-command-line.html
- S4 xUnit, running tests in parallel (one collection per class, a class's tests one after another): https://xunit.net/docs/running-tests-in-parallel
- S5 Unity Graphics Test Framework (ImageAssert, reference images): https://docs.unity3d.com/Packages/com.unity.testframework.graphics@8.9/manual/index.html
- S6 Unity manual, desktop headless mode (-batchmode -nographics starts no graphics device): https://docs.unity3d.com/Manual/desktop-headless-mode.html
- S7 Test impact analysis (run only the tests a change reaches): https://docs.datadoghq.com/tests/test_impact_analysis/ and https://learn.microsoft.com/en-us/vsts/build-release/test/test-impact-analysis
- S8 Unity Performance Testing package: https://docs.unity3d.com/Packages/com.unity.test-framework.performance@3.0/manual/measure-frames.html
- S9 xUnit configuration (maxParallelThreads): https://xunit.net/docs/config-xunit-runner-json

## The plan, ranked by time saved

Time saved per day of lock time (the 20.6 h window), not counting the shorter waits it also brings. Each step is a card on the board, its done_when a measured before and after.

| Order | Step | Card | Who | Saves a day (lock time) | Needs |
|---|---|---|---|---|---|
| 0 | make test-times: the ruler for every before and after | FTT-433 test-times | core2 | none by itself | |
| 1 | Rules suite: longest tests first, split the 112 s film test (way A) | FTT-434 rules-tail | core2 | about 40 min (50 s off each of 49 runs) | FTT-433 |
| 2 | Proof scenes on a fast game clock (way E) | FTT-436 scene-clock | world, side build by shift-audit | about 35 min if scenes run twice as fast (4400 s a day of scenes) | FTT-433 |
| 3 | Live content run: kept build folder and a stamp (way C) | FTT-439 live-content-reuse | shift-audit | at least 11 min (30 s of 22 runs), more for each repeated run | FTT-433 |
| 4 | Belt jump check as a rules test (way F, rules half) | FTT-437 belt-step-test | core2 | a few seconds inside sim-test, makes step 5 possible | |
| 5 | beltwatch keeps one short stretch (way F, drawing half) | FTT-438 beltwatch-short | world | about 11 min (beltwatch 1045 s a day to about 380 s) | FTT-437 |
| 6 | The 21 heavy rules tests on smaller games (way B) | FTT-435 heavy-tests | core2 | about 20 min (about 25 s off each of 49 runs) | FTT-434 |

All seven together: about 2 hours of lock time a day out of 6.9, and every wait behind those runs shorter by the same.

Needs his yes first (not made into cards):

- Way H, the sinking scene only when the drawing, a model or a look changed (about 10 min a day); it is in every build because he asked for it on 21 Nov.
- A rules test run on half the cores beside a learner chunk (the learner chunks caused 5.4 h of the saved waits); it changes who shares the Mac.
- The web build only in builds that ship (about 8 min each time); shift-audit's call.

Later, after 1 Dec: several scenes in one app start (way G, about 1 minute per side build), choosing tests by what a change reaches (way D), the Unity Test Framework and picture compare for looks.

## The logs behind every number

- L1: ~/Library/Logs/hollowtide/machine/2026-11-27.log and 2026-11-28.log, written by unity/tools/machine-recorder.sh for every run in the lock: "recorder started for: <command>", "recorder stopped", and one line every 5 s naming what runs (build, shader step, scene, smoke, idle). A run's length is exact only when it ran alone (nothing else started before it stopped), which is how the medians above were taken. Read by the script below, lock_runs.py. The earlier days' files are empty (cleared 27 Nov 15:49).
- L2: every saved output that holds "build lock: waiting" lines (tmp/bots-test-stamps/*.log, tmp/guided.log, tmp/balance.log, tmp/live.log, tmp/bisect/*, and the sessions' own output files under /private/tmp/claude-501, dated 22 to 28 Nov). One wait is from the first "waiting" line to the "taken" line. Read by lock_waits.py.
- L3: unity/Logs/parade/<scene>.log, from the first line's time stamp to the file's last write.
- L4: unity/Logs/build-mac-side.log (the PlayerBuildInfo line: script assemblies 8.9 s, scenes 0.8 s, asset files 1.5 s, post process 7.6 s; the first import 10.2 s), unity/Logs/build-mac-side.time.txt (36.87 s from Unity's start to its end, 28 Nov 12:05), unity/Logs/build-main-web.log (post process 454.6 s, 27 Nov).
- L5: four saved make sim-test outputs of 27 Nov (in this session's scratch folder): test run "Duration" 2 m 37 s, 2 m 57 s, 3 m 6 s, 3 m 26 s; the lock held 2 m 47 s to 3 m 38 s for them.
- L6: tmp/bots-test-stamps/*.log, "build lock: taken" to "released" of each bot-tests run (53 runs, mean 44 s).
- L7: unity/Logs/mac-smoke-quick.log (28 Nov 12:27, 7 s).
- L8: a saved make ui-check output: "Passed: 712 ... Duration: 1 s".
- L9: one make sim-test with a results file (--logger trx), 28 Nov, the lead's yes.

The two reading scripts (lock_runs.py, lock_waits.py) and the results file reader (trx_classes.py) are in this session's scratch folder; card step 1 below makes them one make target so the numbers can be measured again after each step.
