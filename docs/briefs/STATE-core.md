# feed-the-towers-core: state, 24 Nov

Files: sim/ (the rules: sim/Core has no game words, sim/Game is this game, sim/View is the picture) and sim-tests/. Commit only these, by path.

## How to work here

- Tests: `make sim-test` (the whole suite, about two minutes), `make sim-test ARGS='--filter "FullyQualifiedName~Name"'` for a set, `make sim-on-live-content` on the live content. They hold the build lock: never a bare `dotnet test`.
- Safety net: `make sim-test ARGS='--filter "Suite=Regression"'` (60 tests). A golden file that changes is a behaviour change: write it again on purpose with `HT_NET_WRITE=1 make sim-test ARGS='--filter "..."'` and read `git diff -- sim-tests/fixtures`. Adding any public constant (a rules level, a reason word) changes surface-constants.txt: rerun the net before committing.
- A new rules level: add `RulesX = N` to the list in sim/Core/World.Structures.cs (a game layer rule goes in sim/Game/GameRules.cs with its number in the same sequence) and move `RulesNow` up. Gate the new behaviour on `Rules >= RulesX`; a test shows before (`Rules = RulesX - 1`) and after. Goldens: the level line in range-roles-baseline.txt and surface-constants.txt always move; anything else moving must be read.
- B16 (lines of rules code without `#nullable enable`) must not rise: new code goes in a new nullable partial file; edits to old files keep their line count. To lower the ceiling after a commit: `git checkout HEAD -- docs/architecture-target-counts.json`, then `python3 -I docs/tools/architecture/target_suite.py --record B16`, commit that file alone.
- B9: no game words in sim/Core, comments included (VocabularyTests lists them: hero, hearthfire, rift, dusk...).

## Same play everywhere (records and the web)

A record (the learner's, in unity/build/web/records) is commands plus a header with its rules level; it must replay to the same hash on .NET, Mac IL2CPP and the browser.
- No platform math in the rules: DetMath (sim/Core/DetMath.cs) for sin, cos, atan2, pow; DetMathTests holds its bits and refuses Math.Sin and kin anywhere in sim/ (a91f8840, rules 115).
- The store sizes are the same on every platform: limits.json top level, read once by GameContent.StoreSizes for the rules and the picture (c1ec7d7a, b8d27588). The web had 3000 belt items and parted at tick 10989.
- Replay a record headless, hash every tick: `make replay FILE="<record folder> --tickhash <from>-<to> [--web] [--nights N] [--hero-extra]"` (e0ceb6f1, 806c8f60). Both web records end on their index hash.
- SimBuild.RulesTree and ContentTree (f1291b89): placeholders that shift-audit's sim_stamp.sh fills at sync; the record rows carry them.

## Landed today

- Rules 114, a unit on a tile that closed under it steps out (926ee6c7). Replay cards in the picture (f179fa3f). A refused placement or belt lists everything in its way (68323f0b).
- Rules 115, DetMath (a91f8840). Store sizes one set (c1ec7d7a, b8d27588).
- Rules 116, walls by day only (50c314e5): at night no wall is mended (RepairWall, the hero's mend, a tower's mend) or put back (RestoreWall, a ruin taken away, a piece on a ruin's edge or over a damaged piece); refused with night_walls; limits.json "wallsMendAtNight" turns it off. NightWallsTests.
- Rules 117, a wall is a target only when it is in the monster's own way (7da4361f, sim/Core/World.OwnWay.cs): every road takes an open way before a wall, up to 30 tiles longer; a wide body's road keeps off wall lines; breakers pick a wall only on their road; hounds go round through a hole. WallHoleTests (a ring with a hole, six of a kind). A line with open ends is now walked round: scenes that need a wall across the way use G.WallAcross (a box round the fire).

## Open

- Rules 117: a hole narrower than the ox (3.6) or the hound is widened, but 6 to 7 m from the hole, not at it (WallHoleTests Probe, skipped, prints every kind and hole).
- Fight reruns the waves check on Iterative 12 (48 seeds) after rules 116 and 117.
- Card towers-rock (his decision): rock ridges block arrows under rules 113; map holds the shotFlights limits until he answers.
- Map landed "wallsMendAtNight": false and the exploder's words (efe0c984); the night_walls refusal words are still to check.
