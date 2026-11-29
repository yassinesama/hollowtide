# feed-the-towers-bots: state, 29 Nov (FTT-504 landed)

## 29 Nov: FTT-504 bots-beside-nodes, landed (40a662e8)

- Since rules 156 a camp or mine stands beside its node, never on it (World.BesideNow). The planner bot now asks spots beside: PlanBot.Foot OnNode is false from 156 and Beside(kind) says so; MineHeads takes the ring beside even a small rock; the arrow workshop's grounds, StoneSources (the catapult lane's mine) and the stone:mines:spots fact all ask MineHeads.
- A lane's mine stands on open ground now, so StoneSource.Touch lists the tiles beside the mine and the lane planner never runs its belt along them; PlanTurnsLeg also refuses a leg that starts or ends beside a planned gatherer (the rules would lay it from the mine).
- Test scenes: a prebuilt camp or mine gets its node beside it (UnderGatherers, BesideFree in BotTests.cs); CampBy finds a camp spot beside a real map tree; two mines in one scene keep their rocks over 8 tiles from the other mine, or each mine works both kinds (a mine works every node of its kind within 8 tiles).
- Proof: the 20 tests red in tmp/bots-test-stamps/c24af96eb201227c29da738f.log all green on HEAD plus the commit. Whole suite: the 4 known reds and 5 tests red on plain HEAD too, not from this card: need:damage reach-the-crowd-at-the-wall, need:income abbey-camps-all-joined-at-dusk, need:planks second-sawmill-with-wood-to-spare, optimise camps-join-one-belt, optimise belts-with-every-need-off.
- Tool: tools/headless/bots_families.sh <name> runs the whole bot suite on a private copy, one family per light run (about 2.5 min in all, each family under 15 s), so it never needs the full lock while his game is open.
- Guided games: off since FTT-506 (the tutorial is killed) and they never used the planner bot (UI/Newcomer~ is a scripted beginner).

## 28 to 29 Nov: FTT-441 cover-bots, landed (51c6ae9b, f378cadf)

- 11 new bot tests, each seen red with its rule broken on a private copy and green as it is: aim facts (BotTests.Aim.Facts.cs: in reach, zero by day, under half life, strongest, class shares, fliers, brain asked every 5 s) and the gate rule's edges (BotTests.Gates.cs: off the road, no second gate, two lines, nearest piece). Per test break and result on the card.
- Off list in BotTests.cs (his calls, code kept, HT_TESTS_OFF=1 runs them): the three fish tests, fishing off since FTT-431.
- Known red for the bots (no new red, as FTT-448): docs/tools/architecture/known-red/bots.txt, read by the runner, in the gate copy since shift-audit's FTT-497 line. Today: the four arrow and iron chain tests, red since rules 157 (a refiner blocks, nothing rides through); FTT-497 takes them out.
- Suite: 200 before (197 ok, 3 fish red), 211 after (204 ok, 3 off, 4 known red). Whole run 55 to 57 s; the gate's 4 min include the build. Server memory cleaner: 55 s against 57 s, no gain (the tests run one by one), the project setting left as it was.
- Coverage (aim and gate tests only, a private copy of HEAD): PlanBot.Aim.cs 80% to 100%, PlanBot.Gates.cs 100% to 100%, the whole bot area 20.0% to 20.1%. The old tests already ran those lines without checking them.
- Tools (tools/headless): bots_break.sh (a private copy of HEAD under tmp/bots-break/<name>, your own files laid on top with BOTS_BREAK_ADD, one exact text replaced per file, built and run under the lock: the red half of his rule, never the shared folder); bots_coverage.sh/.py (coverlet, BOTS_BIN for a private build, BOTS_COVER_FILES for named files); bots_gc_time.sh (each memory cleaner).
- Lessons:
  - Run proofs on HEAD plus your own files only: the shared tree held core's half done on-node rules and every scene test threw on_node.
  - Microsoft's dotnet-coverage records nothing on this Mac (its profiler does not start); coverlet does, with --include-test-assembly (the plan bot lives in the program it starts) and test names without spaces (it splits the program's arguments at spaces). A coverage run is slow: 32 min for 15 tests. Measure a few families only.
  - Committing through a private index: read-tree HEAD right before, commit by path (git commit -- paths), and afterwards reset the shared index for your paths (git reset -q HEAD -- paths), or it lists your new files as deleted. A by-path commit also guards against HEAD moving between staging and committing.
  - A rule guarded twice (the aim ask: every 5 s in Mend and again in AimOf) shows red only with both guards broken.

## 28 Nov: FTT-412 split-bot-tests, landed

- The bot tests now live one file per family of test names, as docs/design/file-split-scheme.md says: tools/headless/BotTests.<Family>.cs (Aim, Build, Cover, Economy, Economy.Stores, Facts, Hero.Fight, Need.Damage, Need.Damage.Lines, Need.Income, Need.Supply, Need.Upgrade, Need.Walls, Night, Optimise). BotTests.Fight.cs is gone. No file over 330 lines.
- A new test goes in the file of its family (the word before the first space of its name). A new family is a new file with a list named <Family>Tests: BotTests.cs finds every list whose name ends in Tests by itself, in name order, so no line to add anywhere.
- need:damage is cut in two: where a tower stands (Need.Damage) and the line that feeds it (Need.Damage.Lines). economy too: camps and chains (Economy) and unloaders, storehouses, workshop (Economy.Stores).
- Proof: the same 200 test names, all green before and after (commits 8120fb37, 61159824, 798d920c).

## 28 Nov: FTT-397 bot-layout-onnode, where it stands

- Done 28 Nov 01:06: planner bot committed 5c4a9640, all 200 bot tests green on a clean copy of 95c07a13 (22 red before). The arrow workshop now: in belt InBelt long with the unloader's wood joined by a junction, a belt filter on the maker's out belt (arrows aside into the storehouse, the rest on to the fire's door), the filter set to what the maker makes now (ProductNow), the unloader west of the storehouse.
- Committed: 2e53b266, the rules bot (sim/Game/Bot.cs) puts the first map's camps and mines on their node (OnNodeAt); BehaviourTests ring-zero test unpinned, red 4 then green 5.
- Not committed (tools/headless, the bots gate needs every bot test green): on 23ff7662 with these files every bot test is green except 4 that wait for core2's FTT-423 (a one-port refiner jams when two inputs share its belt): iron-chain-to-the-pile, arrows-through-the-storehouse, iron-arrows-reach-a-tower, workshop-arrows-not-into-the-fire. When FTT-423 lands: rerun; the arrow maker plan (PlanBot.Arrows.cs) may still need the junction join the forge got.
- What changed in the planner bot, all from the rows:
  - PlanBot.Foot.cs: OnNode, OnNodeSpots (on the node, then beside it within the row's nodeReachTiles, never across a corner), OnPort and EntryTile (rules 150: a one-port refiner takes at one tile, counted as the rules count doors).
  - Camps: TreeCells offers every spot of OnNodeSpots; Joinable now tries its trial belt from each real tile of the camp's side (it started off the tile row and let boxed-in camps through: abbey-more-towers).
  - Chains: InBelt 5 tiles between the extractor and its refiner; a second input's belt ends beside its middle tile and a junction goes there after the pieces (Chain.Feeds); TurnedRound also sees the plan's own buildings that give toward a leg's end.
  - Mines on wide rocks stand on the rock; small rocks as before.
- Tests: scenes with prebuilt camps or mines get a node under them (Scene.UnderGatherers), real maps put the camp on the nearest tree (OnTree), refiners stand one belt wide from their row (RefinerUnder, RefinerExit), Scene.TreeAmount (default 40). New: layout on-node-spots-the-rules-take, economy forge-fed-through-one-junction, need:planks a-sawmill-of-another-size covers ports. Rewritten with the lead's yes: stone-chain-one-mine-is-enough (FTT-376: one mine feeds a mason), waits-for-a-mine removes the only mine; thrifty-tower's ox case accepts the volley when the fallback names the ballista (the thrifty rule: half the hungriest tower).
- 28 Nov later, after FTT-423 (251d3faa, rules 154: a refiner passes on what it cannot take): the forge test is green; 197 green, 3 red, all the arrow workshop (arrows-through-the-storehouse, iron-arrows-reach-a-tower, workshop-arrows-not-into-the-fire). PlanBot.Arrows.cs (uncommitted): the stone in belt is InBelt long, the unloader's wood comes down beside its middle tile and a junction joins them (Workshop.Feed, laid first in LayArrows). New jam: the maker passes extra wood or stone out of its exit into the storehouse, which holds one kind, so everything stands OutputFull. The lead's call (b): a belt filter on the maker's exit, arrows to the storehouse, the rest to the base. Plan: the filter turns its kind out of its side (front, turned with R; SetFilter(id, item) picks the kind) and passes the rest straight on, so the storehouse and unloader stand beside the filter's side, the unloader's belt keeps clear of the straight way, and the straight way gets a routed belt to the fire (FireEdge/BaseJoins as the chains use).
- Lessons: run the tests on HEAD plus my files only (scratchpad bots_on_head.sh; NOHOLD=1 and REF=<commit> options), the shared tree holds other sessions' half work; the frozen sim-tests content has no new row words, so a pin to older rules may test nothing.


# feed-the-towers-bots: state, 27 Nov (after FTT-336)

## 27 Nov: bots-tests-red (FTT-336), four red tests green

- Red on HEAD 76b69560: economy iron-arrows-reach-a-tower, workshop-arrows-not-into-the-fire, iron-chain-to-the-pile, replay resync-ends-on-his-last-state. The other names on the card (cover, fire, layout waits-for-the-pile, unloader) were green on every run here.
- The three economy ones broke on the abbey of 9bbf4fb7 (FTT-285, no grey rock floor): found by running today's code on older content copies (git archive of content at a commit, bot-tests --content there). Bot wrong in both:
  - the workshop's belt out of its storehouse: the shortest way now turned one tile out of the storehouse (a one tile leg, refused) on every try. WayOutOf asks BeltWay again with runs long enough to lay (minRun 2, first run 3, as the lane does) when the plain way gives a short leg (PlanBot.Arrows.cs).
  - the iron chain's coal belt began beside its own planned forge; TryLayout asks the rules on today's ground, before the forge stands, so the rules turned it round once it did and the plan dropped. TryLayout now refuses a leg whose first tile touches one of its own planned refiners other than the one straight behind (PlanTurnsLeg, PlanBot.Layouts.cs). Towers are left out on purpose: tower lines start beside one and the layout tests keep them.
- Replay: test stale. Rules 132 to 144 read new content fields, so the same frozen files count more content objects and the saves were refused (old_save). Fixture written again from the COMMITTED content only (the shared content folder held map's unfinished barracks edits): git archive HEAD content into a folder with content/ beside tools/headless/fixtures/, HT_REPLAY_FIXTURE_WRITE=1 bot-tests --only resync --content there, then copy the fixture back. Same three orders at the same ticks; how is now in the BotTests.Replay.cs header.
- Not guarded: no bots-guard run (the card said no training run; a guard is 96 games). Both changes only act where the old plan failed, but they can change full games. Ask the lead before the next guard.

# feed-the-towers-bots: state, 26 Nov (after FTT-199)

The session that writes the economy part of the bot's body for the concept learner: the economy needs' scripts and facts, their arithmetic, their fault tests. Design (shift-game-design) orders, the learner reads facts and needs. Method: docs/bot-method.md. Code: tools/headless.

## Baseline, 26 Nov (FTT-113): the number every script change is guarded against

The reference brain (Iterative 12, tools/concept-learner/guard/brain-night8-passed.json, stage 4, --camp-cap 0 --hidden 12) on commit 3aa2a41c (content b11f0262), seeds 1,3,4,8,9,14,15,17 and 101 to 140, to night 12, `seed-classes` through tools/concept-learner/pinned.sh (pin baseline-3aa2a41c, log out/baseline-3aa2a41c.log):

- Full game: falls on night 6 in 39 seeds, on night 5 in 9 (seeds 102,103,104,107,112,126,132,133,136). Nights held 231 of 576; 9 different games.
- Towers alone: falls on night 3 in 44 seeds, on night 4 in 4 (seeds 8,105,110,134). Nights held 100 of 576; 16 different games.
- Both settings: 331 nights held of 1152.
- On 24 Nov (rules 115 and older) the same brain held nights 1 to 8 in 48 of 48 full games and 47 of 48 towers alone. Everything since (walls by day only, the wall target rule, scarce ammo, the plank, stone and iron ladder, the mine limit, the new waves) took it to night 5 or 6 and night 3. Old guard numbers in this file and in STATE-fight.md do not compare with this one.
- Guard from now: the same command on the newest landed base, a change lands only if neither setting's nights held drops; numbers in the commit message.

## 26 Nov: bot-storage-rest (FTT-199), A2 and A3 landed

- 2c700425 A2: a full line's end gives its overflow into a storehouse of its own (StoreOutlet, PlanBot.Outlet.cs), preferred to the way to the base where the stage allows a storehouse. Test economy outlet-into-a-storehouse.
- 2569e41e A3: that storehouse is the line's winter reserve (PlanBot.Unloader.cs): once it holds something, a belt out of it to a straight tile of a line is laid by day with the fire unloader's planner (now Joins plus BestFeed); it is paused until the coldest season's dark finds a tower it reaches short; the fire unloader skips the towers it serves. Test economy storehouse-feeds-the-line-in-winter (holds the night with DebugSetPhase each second: a night with no monster ends at once).
- Guard on fc06bc40, stage 6: A2 alone towers alone 207 to 206, full game 213 to 225; A2 plus A3 213 and 219. Only seed 109 reaches winter (falls on 8), so the winter feed itself has barely played: its real test comes once the bot lives to night 7.
- A1's open point stays: the workshop's belt out of its storehouse is boxed in on every full game (a bridges fallback like BridgedOutlet).

## 26 Nov: bot-iron-blast (FTT-116)

- eaa444b7: the stone chain is a Chain object (no behaviour change, same 48 games by hash). d403d048 B5: the iron chain (PlanBot.Iron.cs), and for every chain: mines beside wide rocks on their own rock's side (MineHeads, NearestNode), a belt cap per chain, routes leave a leg straight on (BeltWay along) with LegsOn growing a leg into a one tile first stretch, other inputs planned into a free refiner side (FeedInto), each input tried first. Stage 7 = stage 6 plus forge and "reinforced" (the iron steps).
- Guard eaa444b7, stage 6 against 7: towers alone 213 to 214, full game 219 to 228. Seed 4 lays the iron works on day 5 (fire level 3 on day 4).
- B6 landed only as the standing test need:damage towers-out-of-one-blast: green on HEAD, no failing case on day 1 (lead's call, no probe of later days).
- Open: iron arrows. The arrow workshop takes one input dug from the ground and one from the pile; iron arrows need wood and iron, both from the pile: a combiner fed by two unloaders, or the forge's iron belted straight into a combiner. Its own card.
- A3's own "belt only start runs on" in PlanBot.Unloader.cs could now use LegsOn (same behaviour).

## How to guard now (FTT-198)

make bots-guard BASE=<commit> AFTER=<commit or side folder> TAG=<name>, with FILES="<paths>" for a folder and STAGE=6 for the storehouse scripts. It pins both sides, rebuilds from clean, refuses when the sides played the same program, and prints nights held of 576 per setting. A before log for the same base and stage is reused. The old guard.sh and guard9.sh copies in tmp/ are retired. Side checkouts: git worktree add --detach in the session scratchpad.

## How to work

- Every fault: a small scene in BotTests.Economy.cs first, seen red, then the fix, then all tests. Work in a side checkout of HEAD, never in the shared folder: other sessions have open edits there (Tournament.cs, the Codex files).
- Test a side checkout: make -C <side checkout> bots-test ONLY=<part> (it takes the light lock), then the whole bots-test.
- Guard: make bots-guard, see "How to guard now" above. A drop is fixed or reported to the lead with its numbers, never hidden.
- The commit gate tests HEAD plus the commit in a copy; "commit again" keeps the place. Commit by explicit path, no AI line, no dashes in prose. A shared file with another session's edits: apply only my lines to the index.
- A run is not a proof until the setup shows the fault: hero three hid the first ask fault, seed 1 alone hid a false count, a pin with the centre played another brain. Say so when it happens.

## Files

Mine: PlanBot.Needs.Economy.cs, PlanBot.Facts.Economy.cs, PlanBot.Economy.cs, PlanBot.Goods.cs, PlanBot.Chain.cs, BotTests.Economy.cs. Belts (feed-the-towers-belts): PlanBot.Lines.cs, PlanBot.Layouts.cs, MillSpots stays mine. Fight: Needs.Fight, Cover, Spots, Nights, Upgrade, Reinforce, Flow, the rebuild. Hero: PlanBot.Hero.cs, Facts.Hero. Shared, ask first: PlanBot.cs, Build, Needs, Facts, BotTests.cs, SenseRules, Tournament.cs, Program.cs.

## Landed tonight (newest last)

- 44fb8b59, c98a98a4, 9da86170: planks never on a tower's belt; wrong goods counted in the game record (wrong_goods_entered, _seconds, _first). His film game, recounted: 254 before, 0 after.
- d168ad5c: the camp at the first ask (a kept answer ended when the roads were known and when the bot orders).
- 079d0ba6: Facts() cheaper, same games (a small training round 87 to 41 s).
- d00ce959: second sawmill. 10368f05: need:grow waits for tonight's towers, need:planks reads 0.5 while a second is wanted. d5986d9f: a mill's dry seconds do not count while a tower of its line is short.
- 1f271385: PlanChain, the makers an item needs from the rows and the ground. 4ca54f43: stone:blocks:rate, stone:blocks:seconds, stone:mines:spots, StoneKept (fight's LeftOver subtracts it, 0 today).
- 876b1fa4: the wrong goods count follows the belt the goods ride (round 90's 189 were false). 0ce20b0e: a wreck no longer restarts the red watch's clock.

- 374079f0 (belts), 8b13729b, 9ebc1598, ecb06a35 and 159a02df: need:stone (first stone chain to the pile; the brain asks it, out and back on design's sum rule). ced7930e: a mine's stone belt is no tower line. 6b02f1e9: a supply line with no tile left crashed long games. b678d811: more mines until the mason is fed.
- d5515d59: the unloader, the pile's wood to a short line at dusk and by night (stage 4 must allow unloader). 4fe7956d: it gives the best ammunition the pile holds.
- a7b5807e: need:income looks ahead at the season (winter regrows a quarter), facts wood:rate:now and wood:rate:next. The largest gain of the day.
- 797058cc, 8062918f: the outlet at a line's end (PlanOutlet, bridges by the rules' route cut into legs). 860f983a: arrow chain planner beside a line, no caller. b9805408: StoneSources for fight's catapults, no caller.

## Refused, with the numbers (patches in tmp/economy-mill)

- Mills at rest at night (held 8 full game 11 to 4 of 16). The camp that joins the fire first (towers alone 12 to 8). Outlet with every junction facing its tower (its scene never went red). Arrow chain beside a line (room in 1 and 2 of 9 games), to the pile (0 of 32 laid, and the bend check that rode along cost games), and kept ground by the fire from day 1 (held 8 32 to 1 of 32): stone arrows stop until after the deadline.
- A sawmill's overflow turned to towers on its other side (held 8 full game 16 to 15, planks by the dawn after night 8 430 to 322; it was turned in 7 full games and 2 towers alone games). tmp/economy-mill/mill-yields.patch.
- 06ec31da (fight) cost 5 of 29 games beside a7b5807e and was reverted: a guard's base decides.

## 27 Nov, FTT-355: live numbers in the game (bridge)

- unity/Assets/Hollowtide/Bridge/ContentSource.Live.cs: fetch at boot (web: content/live.json address; Mac: only -liverows), ForNewGame, ForContinue, ForReplay, SaveContent, InUseCommit/InUseTree. LoadAll gives the content in use; BuiltIn() the built-in one. Kept text: SaveSlot.LivePath (<save>.live.json).
- Proof scene liverows (Parade.LiveRows.cs), files by tools/headless/liverows_proof_files.py, flag in unity/tools/parade.sh (shift-audit, 54a86653). Build 26 green, 11 checks.
- Waits on screens: VersionPlan.Sim must say "live numbers" (lines sent to the lead); UiGameBridge.LiveNumbers is ready.
- The ReachedFire assert is in (3deb9732).

## 27 Nov, FTT-349 and what waits

- The replay resync test writes its small game at every run from the content given (BotTests.Replay.cs); the stored fixture is in retired/replay-resync-fixture. Test resync-survives-a-new-content-row.
- Waiting on core's card fire-hit-count: then add to BotTests.ReplayNights.cs that ReachedFire is filled whenever FireDamageBy is (today both a lost night's ReachedFire and DamageTakenFire stay empty: blows on the fire raise EnemyStruck, the tally counts Hit).
- Core's card old-save-refused: a save from before an added item row crashes in World.RollRates instead of being refused.
- FTT-341 (training on the final build) starts only when the lead says the final build is in his game; it must add barracks and fishery to a stage in stages.json.

## 27 Nov, FTT-343: the night file

- make replay FILE=<log> NIGHTS=<file> (REPLAY_NIGHTS, tools/headless/Replay.Nights.cs): night trials on at tick 0 and after each resync, one NightResult line per night (minus Survivors, NearFireAtFall; plus map, tick), the fields of fight's sample content/tests/fixtures/grade/two-gates-3-nights.nights.jsonl. Tests BotTests.ReplayNights.cs record their own abbey games (held: same hash; fire falls: same tick, only the fire and clock parts apart).
- A lost night with trials on waits for a retry: the writer turns trials off at once, which ends the game. Replay prints "parts" after its hash line now.

## 27 Nov, FTT-340: the barracks and fish in the brain

- Code: tools/headless/PlanBot.Garrison.cs (facts, need:barracks, need:garrison, need:fish, hero:fish), PlanBot.Nights.Garrison.cs (the night's garrison measures), tests BotTests.Garrison.cs (9). Reward terms in tools/concept-learner/Reward.Garrison.cs, numbers in reward.json, checked by make concept-learner-chunk ARGS="reward-test".
- A raider is read from the row: targets stocks, ignores towers, pileClimbs or leapsWallLevel. Stocks are our storehouses and the fire.
- need:barracks first lays the gear belt (RouteBelt from the nearest maker of an item its open entries take) once a barracks stands; nothing else brings a barracks wood.
- Silent when they do not apply (no barracks, kind not in the stage): the needs' notes crowded need:grow's own note out of a test's last four.
- Measured with his case (6 hoard rats, a storehouse with 40 wood beside the barracks, no tower): doing nothing 525 blows and bites on our buildings; with the bot 6 of 6 killed by soldiers, none. With the uncommitted 10x soldier damage in the shared folder the rats die in one blow and the walk-lost measure reads 0, so that measure has its own test (20 runners).
- No stage in stages.json allows barracks or fishery yet: FTT-341 must add them.

## 27 Nov, FTT-389 and FTT-375: sizes from the rows, the web fetch

- The bots read a building's ground and sides only through tools/headless/PlanBot.Foot.cs (Half, HalfAlong, RowShift, TakesOnSide, GivesOnSide, AgainstFace, FootCells), which asks the rules (World.FootHalf, InSidesOf, OutSidesOf). A row's "tiles" is its width, "depth" its length front to back, a turn swaps them. A belt row meets a face of even tiles half a tile off its middle (RowShift). Never write Size / 2 for a building again; pass the rotation to CheckBuilding, PlacementBlockers and SnapBuilding(p, kind, rot).
- Test need:planks a-sawmill-of-another-size changes the sawmill row (2x3, 4x2, 3x2, 1x3) in a copy of content and asks for planks; 4x2 was red on the old code. FTT-369 (two lanes) and FTT-371 (on the resource) should need no bot edit for size; extractors still ring their rock by Size (MineHeads) and camps snap by their row.
- Not mine and untouched: CodexBot.cs, CodexPlan.cs, StyleBase.cs, NecroNight.cs still snap by Size.
- FTT-375: the live rows fetch sends no request header (Cloudflare Pages refuses the browser's CORS pre-check); guard test BotTests.LiveFetch.cs (the gate's copy has no unity folder: it says so and passes). The browser line waits for the first web build he asks for.

## Open

- Winter: the pile holds wood, planks and blocks at nightfall 8 (about 1,000 to 1,300, 400 to 600 and 450 to 530), the lines count 274 to 308 wood a minute given (the summer row; about 135 by the season) against 411 to 520 used. The unloader gives 60 a minute by its row, a belt carries about 200 by its rows (2.5 m a second, 0.75 m apart); while running it waits on a full belt in 18 to 25 percent of samples and reaches about 13 to 14 towers that use about 220.
- Night 9 holds 0 of 32 (fight reads it; numbers sent). Towers alone seed 16 fell on 8 in the season probe's base (6d32756c), 16 of 16 on 4fbf85f0.
- belts' 38d25eeb refuses a bent leg in the core: TurnedRound and Beside in PlanBot.Chain.cs may go, each guarded (Beside may keep out more than a reversed leg).
- fight's catapult call on StoneSources and belts' PlanTowerLane: nothing of mine to do unless they ask.
- The fire-side leak at (-3.5,2.5) is the first sawmill's overflow (read, refused, not fixed).

## Known

- Towers alone and full game hold 8 nights 32 of 32 (guard of 8062918f on c7b1aed4); night 9 0 of 32.
- The rules lay a belt from what gives to what takes and bend a leg's end into a taker beside it, both with Ok true: Reversed and Points tell.
- No script but the layout core asks Reserved: kept ground is not respected by towers, camps, mills or routed belts.
- The eval's log file drops lines of tags it does not know (unloader, outlet): count from the code.

- The sawmill on the base stretch is never paused at night; resting every mill at night did not give the wood back to the empty towers (tmp/economy-mill/rest-mills-at-night-experiment.patch). Handed to belts: towers first at every split.
- Damage waiting for the first sawmill was tried and withdrawn (tmp/economy-mill/both-rules.patch): walls lost, nights dragged.
- Downstream (Needs.Economy.cs) reads the lower belt of a crossed tile, as the count did; not shown to do harm, changing it changes games.
- The first sawmill's price carries a typed 8 wood for its junction and branch (the second reads the rows).
- A cure belt lit 2 of 32 towers. A red tower in the fight is wrecked and rebuilt, up to 43 times a game: fight's rebuild.

## Suspected, not shown

- Wood leaves toward the base at junctions before a line's towers (why the far towers starve).
- 80e819bc (the sawmill fed first) and the night 1 fight of 146 s: never isolated; the first sawmill is later now.

## Old patches

See tmp/economy-mill, tmp/economy-late-belt, tmp/economy-trace, tmp/economy-planks. Side checkouts in the session scratchpad: wt-m and wt-p only (two at most).
