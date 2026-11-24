# feed-the-towers-belts: state, 24 Nov

The session that writes how belts, makers and towers are put together on the ground. Brief: docs/briefs/BRIEF-belts.md (its order of landings was changed by shift-game-design, see "Waits"). Files it owns in tools/headless: PlanBot.Layouts.cs (the core), PlanBot.Lane.cs (the tower lane), BotTests.Layouts.cs, PlanBot.Lines.cs (bots and fight write in it by asking; it changes often). Ask before editing: PlanBot.cs, PlanBot.Build.cs, PlanBot.Needs.cs, PlanBot.Facts.cs, BotTests.cs, SenseRules.cs, Tournament.cs, Program.cs, and the other sessions' files.

## Landed (newest last)

- 374079f0 the core, PlanBot.Layouts.cs: a layout is a list of pieces drawn running east (LayoutPiece.Belt, Building, Keep), turned and mirrored (TryLayout, BestTry), every piece checked before the first is laid, ground reserved (Reserve, Release, Reserved), laid one piece a call (LayNext: Laid, Waiting, Done, Refused). BeltWay is a belt's corners over free tiles, never the game's router. MayFell: a tree may come down when every camp that reaches it keeps its 4.
- 43b1d136 a tree grown since the try comes down too. ab544647 a leg the rules would lay backwards is refused; BeltWay "along". f049d680 BeltWay minRun. 80b3f6c5 the tower lane's plan (PlanTowerLane, read only), BeltWay known and firstRun. b0098e07 three free tiles at the lane's end. 38d25eeb a leg whose end the rules would bend into what stands beside it is refused (found by bots).
- Callers today: bots' stone chain (PlanBot.Chain.cs), outlet (PlanBot.Outlet.cs), arrow planner (PlanBot.Arrows.cs); fight's damage need calls the lane (2860f93a). So a change of the core plays: guard it.

## Not landed, each refused or neutral by its own guard

Sources and results: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/tmp/belts (street-v8-on-d5515d59.patch, line-use-by-step-on-c9c1575e.patch, keep/ holds every guard's output by run). The copy scripts there hold paths of a scratchpad that is gone after a reboot: edit them first.

The tower street, PARKED by shift-game-design until night 8 is passed (its other condition, the room check counting the braced step, would cost nights: see "line use"; design was told, no answer seen). Four guards, 4 seeds in the first two and 16 after, held in order night 6 and later:
1. 74b098ff, round 83, to night 5: held 5 of 5 both sides; night 1 fight 62 to 221 s, 2 wall pieces lost, rewards about 100 to 320 down. It laid and felled for a tower the pile could not pay.
2. 8b13729b, round 90, stage 3, with a pay check that waited, LinesOf and joins in one run: night 6 alone 4 to 0 of 4, fighting 4 to 1. A second street of 50 tiles at second 145, the first not full.
3. 159a02df, round 90, stage 3, 16 seeds, camp first, one street, no waiting, short lead: night 6 alone 15 to 1, fighting 16 to 5. Street towers dry over 5 s: night 2 5 of 133 (worst 8 s), night 3 none, night 4 56 of 133 alone.
4. d5515d59, stage 4, also no maker joining past its head: night 7 alone 16 to 9, fighting 16 to 11; night 8 3 to 5 and 11 to 0. Off street towers dry too (night 3 45 of 119).
His milestone (8 towers on one straight belt by the end of day 2, none empty over 5 s in night 2) was never met in a real game: 7 to 9 ordered, up to 8 s empty.
Cause of night 4: NOT known. Probe (seed 1, night 4, street v6, towers alone): 4 camps made about 224 wood a minute, a 5th joined past the street 0 to 2 (fixed in version 4, which did not mend night 4), two sawmills used about 110, 8 arrow towers full at nightfall and the last three dry in 50 to 70 s. Overbuilding was my reading; the line use guard speaks against it.

LinesOf "dead camp" (a camp under a minute old, or backing up with a way out, is not dead): neutral, 482f3600, 16 seeds, no seed differs. JoinMakers in RunNeeds alone: held (round 83: seed 4 night 5 176 s against 81).
Line use at the tower's step (b): REFUSED, c9c1575e, stage 4: night 7 alone 16 to 9, night 8 8 to 0; fighting 16 to 11 and 13 to 1. True count, fewer towers (night 3 10.4 against 14.6), worse play: this brain holds with more towers than its line feeds.

## Guards

38d25eeb, two guards. (1) a8a1bf7f against it, round 90, stage 4, to night 8, 16 seeds: alone night 8 13 to 16, fighting 13 to 13, nights 6 and 7 14 to 16, no seed lost a night. (2) Replay on its own parent 59542341 (with 2860f93a, b9805408, 87db48be), brain-night8-passed, stage 4, to night 9: EVEN, the gain of (1) is not there. Held to night 8: alone 15 to 16, fighting 16 to 15, sum 31 and 31; night 9 0 of 16 in both settings on both sides; reward mean alone 4609 to 4554, fighting 4239 to 4375; one seed gains (alone 16), one loses (fighting 2). The full game is one lower, so by the landing rule of 159a02df (sum, full game not lower) it is for design to say whether it stays. Trace: 30 of 32 games first differ at one belt, need:stone's second mine (23,5) on day 3: its third piece was laid (22.5,8.5) to (22.5,9.5), ending beside the first mine (21,9); with the fix (22.5,8.5) to (22.5,10.5), past it (in the other two, the first log line already differs by the night the game ended). Not measured: whether the old belt carried its stone, so why the games then differ is not shown; chains laid whole are equal.

Rules: name the base, the newest landed commit; one change alone; brain-night8-passed.json, stage 4, 16 seeds, nights to 9, both hero settings (--hero extra is the towers alone, fight the hero fighting); a seed by seed comparison (equal counts can hide swaps); check the fix is in the built dll; keep the game logs until the trace is read (I once deleted them too early). The lock: through unity/tools/with-lock.sh --no-grant --pair concept-learner, tests with --light. Side copies: git worktree with sparse-checkout sim tools content unity/tools (11 MB, a full one is 720 MB and filled the disk on 24 Nov), two at most, removed when read. git commit can meet another session's index lock: wait, never remove it.

## Waits

- Fight: the lane's call is in (2860f93a); the catapult is in no stage of tools/concept-learner/stages.json, so no game plays it. The learner opens it. Fight tells when its scene fails on the lane.
- Bots: StoneFrom(owner) (a mine's end tile, way, stone a minute) written when fight says it starts; the outlet may use RouteBeltPoints as a path finder only (design's call, for him to review), never for a lane or a street.
- Mine next, design's order: the layouts for chains that end at towers (catapult line first, then arrows), then the base trunk (camps and sawmills merged, a belt end joined by a junction on a straight tile of the other belt, what goods run tile by tile), the inline sawmill (bots' combiner shape: junction, maker, back on the line), then iron. The street only when design says.
- Not asked by any other script yet: Reserved ground. Known limits of the lane: 20 nearest grounds tried only, so "no_way" can be wrong; on the abbey 3, 1 and 0 of 3 from three quarry tiles; the try is blind to a neighbour only planned in the same layout.

## Field notes

- A tower takes from any belt tile beside it and lets items pass when full (rules 23): no junction needed, and a full line stands still, so stone arrows on a shared line need an outlet.
- Towers may not stand on a slope before the fire's stone (slope_needs_stone_2): the abbey's start belt (x -4.5) runs down a ramp.
- The rules answer Ok to a belt they lay backwards (Reversed) or bend (the last of Points).
- A leg ends on the tile before its corner, the next one starts on it (LegsOf); so a way for legs needs minRun 2 and firstRun 3.
- A camp beside a belt that only passes it reads as on its network with OutWayCount 0; a plain junction gives each side a fair share, so towers first means an overflow facing them.
- Cost.Count rounds 0.25 up to 1 a tile: use Counts for a belt's price.
