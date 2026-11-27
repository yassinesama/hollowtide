# feed-the-towers-fight: state, 27 Nov, waves sized from upgrades (FTT-361, card waves-fit-upgrades)

- content/upgrade_plans.py: four plans a night (neither, towers, workshops, mixed), equal spending in raw items (economy.raw_cost), steps and their fire level from the rows (unlockLevel, else material: hearthfire reinforceLevel, ironUpgradeLevel). held() bisects the night's row multiplier (economy_time.Night count=) at the margin 0.9. REACH: the base per night (my assumption, no long abbey game of his in the logs).
- Sizing: size factor 1 when every upgrade plan holds and neither falls short by a tenth; capped by audit.py WAVE_STEP_MAX 1.6 over the night before (read with ast, DECIDED_STEPS exempt): those nights are "climbing". A night an upgrade plan loses at any size is decided by its bosses (night 9): open for him, OPEN_FOR_HIM in the test.
- The factors go by hand into content/night_rows.py SCALE (times what was there). Build in scratch, never in content/ while he plays: scratchpad build_maps.sh (copy of content, headless_tool REPO pointed at the repo), then copy abbey.json, abbey-waves-design.json, two-gates.json, designs/two-gates.map.json in to commit.
- economy_time: refined:<refiner>@<step>:... keys, the step's rateScale speeds the recipe; Night(count=) scales rows (at least one each), never a boss; pay counts the same.
- Open: rerun after core's FTT-369 (Fletcher Iron step becomes a second cutter); nights 9 and 12 bosses for him.

# feed-the-towers-fight: state, 27 Nov, every row has a calculator role (FTT-350, card calculator-covers-all)

- content/economy.py ROLES: a building row's role is the first line whose "is" words it has (kind tower, kind extractor, shape junction, speed...); role(b) is the one reader, every kind compare in economy.py and economy_time.py goes through it. coverage(rows) gives (role, missing) for buildings, walls, items (raw, made, given by a map's startPile, plus ammo and food uses) and units (sent by a garrison or ironArms); uncovered(rows) the problem lines; --self-check prints them.
- A new building kind: add a ROLES line with what the calculator does with it; test content/tests/test_economy_coverage.py and make thing ID=<id> ("calculator" rule in things_check.py, reads the root's own content/economy.py) say NO until then.
- Gather cap: economy_time.capped() cuts base camps and belt_camps to the camp row's maxByLevel at the night's fire level (Night.capped says what was cut); mines_cap() in pay() for the ore's node (maxByLevelOn).
- Stores: base key store:<kind> (base_from_run counts the stores the camps' wood runs through to the towers); belt_items adds min(storeMax x count, belt camps' day cut) / night seconds, at most itemsPerSecond x count. On his two gates game: nights 2 to 4 only, so the n6, n9, n11, n12 gap is still open (FTT-342 grade).
- items.arrow: no recipe makes it, only the range map's start pile (content question, told the lead).

# feed-the-towers-fight: state, 27 Nov, calculator sizes and grades (FTT-342, card calculator-final)

- content/economy_grade.py: predict (per night on his last game's base, or --base) and grade (his run plus the replay's night file). Pages docs/balance/<map>.html. Test content/tests/test_economy_grade.py, fixture content/tests/fixtures/grade/ (his 26 Nov two gates game cut at day 4; its .nights.jsonl is hand made until FTT-343).
- economy_time.arrivals now returns (second, kind, life, holder, id): holder is the dome an arrival shelters under; hurts() and domed() are the readers. garrison(rows, base, fire) gives the soldiers out as feed like dicts (by "units").
- base_from_run follows his belts (fed_by_belts in economy_time.py): junctions, stores with storeMax, refiners (base keys refined:<refiner>:count and :<item>, rates in refined_rates). Test content/tests/test_economy_belts.py.
- Hero, splash, walls: hero_shooter, targets and bunches, walled and wall_hold in economy_time.py; arrivals carry the rift as their 6th field; base_from_run returns his walls per night as its 7th value. Test content/tests/test_economy_fight.py.
- Hand loads: base key hand_loads (HeroUnload into a tower during the night), belt_items adds stackMax wood each over the night.
- Open gap for the first grade: on his two gates base the calculator says ammo short on n6 (1.99), n9 (5.08), n11 (1.29), n12 (2.15) though he held. Read that night's AmmoSpent and DamageByTowers from the grade to find what still feeds his towers (stock from the day, belts not followed, towers out of the fight).
- Card FTT-342 stays in review until his first game grades.
- After his next full games on the final build: make grade RUN=<game>.jsonl per map, put the pages on the card. His past games (uncommitted content) cannot be graded.

# feed-the-towers-fight: state, 27 Nov, shield giants keep apart (FTT-325, card shield-giant-spread)

- Rules 144, row word keepApartTiles (EnemyKind.KeepApart, save generation 45), World.Pace.cs KeepsApart, called beside PaceHolds in World.Combat.cs EnemyFightsOrWalks. The shield giant has 12. Commits a3459c86 (rules, test, goldens), 490603e0 (row).
- A new EnemyKind field changes the table goldens (table-Enemies, tables-ring*) and surface-constants; RangeRolesTests prints the rules number in its baseline header, so a rules bump rewrites it (HT_NET_WRITE=1 make sim-test ARGS=... then read the diff).
- The live content run uses the last COMMIT's rules: commit the rules before running it on a new row word.

# feed-the-towers-fight: state, 26 Nov night, shield giant rows (FTT-294, card shield-giant-big-dome)

- Commit db8ae8bb. Where shield giant counts are written: abbey in content/maps/abbey-waves-design.json (the waves part; parked is unused; night_rows.py is an old one-shot writer that no longer matches), mountain-hold and valley in hand_maps.HOLD_EXTRAS (grown later by smooth_waves), two-gates from its sheet, the Range in range_map.py (test lanes, not waves). Rebuild: safe_map.py abbey mountain-hold valley, then map_sheet.py waves and safe_map.py two-gates.
- Four live content rules tests on the old giant are red until core's FTT-327. The card stays out of review until then. Next for me: FTT-325 shield-giant-spread (rules), after core frees sim/.

# feed-the-towers-fight: state, 26 Nov night, two gates waves (FTT-287, card two-gates-harder)

- The two gates waves are made by the sheet (content/maps/designs/two-gates.sheet.json, calc block) from the abbey's nights, never typed in the map. New words there: nightScale (1.15, night crowd only) and days ({day: {swap, add}}). Rebuild: python3 -I content/map_sheet.py waves <sheet>, then python3 -I content/safe_map.py two-gates. Never map-sheet-draw on this map: it redraws the whole drawing and loses FTT-289's riftOut.
- Commits 65e53bc2 (content), 0baf4d7c (changelog, drawing). Night counts 14 to 22 percent up; days 2 to 7 got bats, blue archers on 2 to 4.
- Traps: the generic bot (difficulty bench) falls on two gates night 2 even on the old waves, so it says nothing there; the sheet calculator (make map-sheet-calc) is the measure. 4 sheet tests were already red on HEAD (3 Calc tests replace the schedule and waves_from_sheet then refuses the missing nights; the road and doorway test). 3 live content rules tests red on mountain-hold and first are FTT-318's.

# feed-the-towers-fight: state, 26 Nov evening, three diagnoses from his abbey run 16:10 (FTT-261 necro-idle, FTT-265 monsters-mill, FTT-252 drummer-earlier)

- Probe 141d45e8 (tools/headless/NecroTrace.cs, hooks in Replay.cs): REPLAY_NECRO=1 make replay traces each necromancer every second plus its wind ups, throws, summons, raises, and a census at dusk and dawn; REPLAY_MILL=1 prints every 5 s of night, by kind, the living count, metres gained toward the fire and who stands still; with REPLAY_UPTO it plays on past the log's last command.
- Trap: the perf log's "enemies" is the snapshot's Enemies.High (how big the store grew), not living monsters. His run showed 2000; the replay counts 1 to 76 alive. A first diagnosis built on it (the cap starves summons) was wrong and withdrawn.
- Replaying a run whose content was dirty: today's content refuses his saves (content shape). Pass the build commit's content: git archive <commit> content into the scratchpad, then make replay FILE="<log> --content <dir>/content", REPLAY_STATE=<a .state beside the log>. To test a dirty map he had, copy that map into the archived folder.
- FTT-261: the necromancer works but is tuned short. Night 9 from tick 41504: 4200 life (hpScale 0.1), raises 173 dead at 41804, 4 meteors one every 18 s, 1 bone hound at 60 s, dead after about 82 s. The fix is content, his answer pending (hpScale, summonEverySeconds, attacksPerSecond).
- FTT-265: nobody mills on clean content. With the drummers the pack walks backward at the east wall corner (40,-29), ticks 49300 to 49500. Cause FTT-252: the drum pack's front is the drummer's last heading, not its road (World.Drum.cs). Fix carded for core as drummer-front. Proof: NightTenCrowdTests on the live content, a heavy runner stuck at (26.5,-28.3) by tick 2405.

# feed-the-towers-fight: state, 26 Nov, towers off the ramps at rules 130 (FTT-207, card bot-ramps-130)

- Rules 130 (FTT-206) take a building on a leaning ramp tile again, for a stone extra (World.SlopeExtra). Guard (48 seeds to night 12, stage 4): abac7924 (rules 129) 209/219 of 576; 2ee8c170 (rules 130, bot unchanged) 208/219; with towers kept off ramps 209/219. The only seed that moved: 124 base alone, an arrow tower at (14,-18) on the abbey's east ramp on day 4 at 1110 s, then the fire fell on night 5, not 6.
- Fix: BuildOnLine (PlanBot.Spots.cs) passes a spot whose SlopeExtra is not free ("on a slope"). Junctions stay off slopes as in FTT-195. A ramp spot only shows up beside a junction that already stands at or on a ramp (JunctionGoes never lays one there), so it is rare.
- Test need:damage towers-off-the-ramps (BotTests.Fight.cs): the abbey, stone in the pile, a camp at (24,-20) belted across the east ramp, junctions at (14.5,-19.5), (11.5,-19.5), (8.5,-16.5), (8.5,-11.5); red before (a tower at (11,-21)), green after. The east ramp spans x 8 to 14, y -7 to -22.
- Three bot tests were red from other cards (c3c82612): the replay fixture (old saves refused since rules 131/132) rewritten with HT_REPLAY_FIXTURE_WRITE=1; two scene piles doubled for FTT-185's doubled tower wood.
- Gotchas: the commit gate tests each commit on its own, so test fixes that depend on each other go in one commit. The shared index gets other sessions' staged files; I committed from a private index (GIT_INDEX_FILE, read-tree HEAD, update-index my blobs). The concept learner's trace drops a --kind with a space ("base alone"): pinned.sh passes args through make ARGS.

# feed-the-towers-fight: state, 26 Nov, workshop arrows into towers, not the fire (FTT-205, card arrows-to-towers)

- Cause: on the abbey every tower line runs on into the fire (the start camp's belt passes its towers, then reaches the fire), so the workshop's junction on it fed the fire: 468 stone arrows in 600 s, 30 shots in towers.
- Fix abac7924 (PlanBot.Arrows.cs): ReachOf counts the fire as a wrong end, so LineJoins drops a line that runs on into it; LineJoins also offers tower ends, a free tile at one of a tower's doors (TakesOn and DoorAt) with two free tiles straight out, towers = that tower. LayArrows lays no junction for a tower end (TowerOn). The tower fills, the belt stops, the storehouse keeps the rest.
- Test economy workshop-arrows-not-into-the-fire (BotTests.Economy.cs): abbey, fire level 2, need:damage up to 3 acts. Red on c985b668, green (no arrows into the fire, belt ends in the tower at (-2.5,-14.5), workshop on the east quarry at (17,3), 37 belt tiles).
- Guard against c985b668, stage 4, 48 seeds to night 12: 209/219 of 576 both sides. Log tools/concept-learner/out/guard-abac7924-s4.log.
- Open: one tower per workshop on the abbey; a belt past several tower doors would feed more.

# feed-the-towers-fight: state, 26 Nov, iron arrows (FTT-201, card bot-iron-arrows)

- Commits b0f2a7a8 and the follow-up below it. The arrow workshop (PlanBot.Arrows.cs) keeps its shape (mine for the ground input, one unloader for the pile's). PileInputNow: of the maker's most advanced recipe whose output is open and shot by a standing tower and whose other inputs the pile holds, the unloader hands the input the maker holds least of (stock over recipe count); the rules' maker then picks iron arrows. No second unloader, no new layout.
- Two faults kept the workshop from ever running on the abbey: (1) Belts() saw the workshop's mine standing before its belts and belted it to the fire across the workshop's tiles. Now a plan can ask (LayoutTry.OwnBelts) that its buildings wait for its own belts while it is laid (PlanStillLaid); only the workshop asks. Asked for every plan the guard lost 7 and 9 nights (202/210), with a one minute limit 4 and 11 (205/208): the chains, unloader and outlet need the early belt to the fire. (2) A lumber camp put up after the plan counted the unloader's trees, LayNext refused and the plan was dropped after 60 s with mine, combiner and storehouse standing; now a tree on a piece whose tiles the plan reserved comes down (ReservedFor).
- Test economy iron-arrows-reach-a-tower (BotTests.Economy.cs): abbey, iron 300 in the pile, fire level 3. Red on 1dbac887 (no iron arrows in 900 s), green (iron arrows in a tower at 289 s).
- Guard against 1dbac887, stage 4, 48 seeds to night 12: 209/219 of 576 on both sides (the reference brain rarely reaches a workshop at level 3). Logs: tools/concept-learner/out/guard-ftt201-own-on-1dbac887-s4.log; single-change runs guard-ftt201-{iron,still,trees}-on-1dbac887-s4.log.
- Open, its own card: on the abbey the workshop joins the start belt at (-7.5,-3.5), which ends at the fire; 757 stone arrows went to the fire in 900 s (before this card too). The join should reach towers only, or end in an outlet.
- Finished chains (stone, iron) never Release their reservation, so their tiles stay reserved.

# feed-the-towers-fight: state, 26 Nov, why seeds 109, 128 and 135 lost a night (FTT-200, card bot-three-seeds)

- 109 and 128 (together, dusk 3, on both sides of FTT-197): the camp at (-17,-13) is belted to the junction (-4.5,-2.5) along x -16.5, across the open end of a stone chain's belt at (-16.5,-6.5). Stone reaches the arrow branch; GoodsWatch takes the seven arrow towers on it down (the wrong cell is a junction, so it removes towers, not the belt). LeadsWrong only asked about the camp's own goods.
- Fix 191ae069: LayBelt(pts, from) in PlanBot.Goods.cs; every join, cure, relink and lengthen lays through it. It refuses a belt when the goods of a maker beside it (not from) or of a belt running into or lying on it (GoodsUpstream, followed back to its makers) cannot be taken by a tower it delivers to (after the junction or at the tower it ends on). Test lines no-belt-past-a-mine-onto-a-tower-line (BotTests.Fight.cs).
- Do not count towers standing beside the belt: that version refused belts to the fire and cost 10 nights together (217 to 207). Taking a belt back after laying is no cure either: a built belt takes time to come down and the route stays open.
- 135: no bot fault. Night 5 is a near loss on both sides (81 and 51 buildings lost, 26 and 20 towers to archers); FTT-197 joins one more camp at (-15,-27) on day 5, the towers stand a little differently and the fire falls.
- Guard b99b64f6 (make bots-guard), stage 4: towers alone 206 to 209, together 217 to 219 of 576. Logs: tools/concept-learner/out/guard-belt-ends-feed-on-b99b64f6-s4.log. HEAD had already moved 212 to 217 with the iron and storehouse cards.
- Tools I used (scratchpad, not tracked): a trace of one seed and day on two pins (pinned.sh <pin> trace --seed S --day D --nights N --kind together --state baseline-ref --stage 4 --camp-cap 0 --hidden 12, writes out/trace.txt), a per seed diff of two guard logs.

# feed-the-towers-fight: state, 26 Nov, camps for a line are joined (FTT-197, card bot-feed-before-tower)

- Cause of the red stack-point test (since rules 129): JoinMakers (Lines.cs) ran only inside LineMaker, that is when need:supply acts, and need:supply has no spot while a camp waits (SpotsLeft). A waiting camp was only ever joined by luck through JoinNearest; the ramp-top tower at (-3,-15) closed the junction side it used, the camp was taken down at 120 s and the bot stopped at 3 towers.
- Fix d5cde2b8: RunNeeds (Needs.cs) calls JoinMakers every round; it joins within JoinReach (20 m) of the camp, and a camp taken down leaves the list. Test abbey-more-towers-reach-the-stack-point back on (5 towers, 4 camps).
- Guard bdf05b11: base alone 203 to 207, together 214 to 212 (107 better; 109, 128, 135 a night worse). Without the 20 m limit: 195/216; seed 108 alone, day 4: a camp waiting since an earlier day joined a junction 24 m off and stone reached a tower branch, 7 towers taken down.
- Night 4 empty tower seconds were already back at 78ee8828 (together 465, alone 628; 33c654df had 623): the feed-through-a-long-night check of the card was not needed and not written.
- Open: together 212 of 576, 2 under the card's 214. Logs: tools/concept-learner/out/guard-join-within-reach-on-bdf05b11-s4.log, fight-rows-78ee8828.jsonl.

# feed-the-towers-fight: state, 26 Nov, the guard can be trusted (FTT-198, card guard-rebuilds)

- How to guard now: make bots-guard BASE=<commit> AFTER=<commit> (or AFTER=<side folder> TAG=<name> FILES="<paths>"), STAGE=4 by default. Output: "before played X, after played Y" and nights held of 576 per setting (tools/headless/guard_held.py). Logs: tools/concept-learner/out/guard-<commit>-s<stage>.log.
- chunk.sh (8363980d) writes BUILT_FROM (fingerprint of sim, tools/headless, tools/concept-learner) beside a pin's program; other files rebuild it from clean, and every run prints "playing the program built from <fingerprint>". Old pins rebuild once.
- guard.sh (32a862ce) refuses when a log has no program line (every log older than 8363980d) or when the code differs but both sides played the same program.
- Proof: b2b36e91 against 78ee8828: c267e8b8 / a232e02c, 104/180 and 203/214. A copied built pin with a changed bot line was rebuilt; run again, no rebuild. An old log as before was refused.
- The bots' guard.sh copies (tmp/bot-storage/session-scripts, scratchpads) are not tracked, so retire.py cannot move them; STATE-bots still points at them (bots' file).

# feed-the-towers-fight: state, 26 Nov, junctions off the slopes (FTT-195, card bot-junction-off-slopes)

- Fix 78ee8828: PlanBot.JunctionGoes (Lines.cs) refuses a Grid.Sloped tile before asking the rules. Rules 128 allow a junction on a slope, the bot keeps off them by choice (FTT-193 found the cost).
- Test "lines no-junction-on-a-slope" (BotTests.Fight.cs; the card named PlanBotTests.cs, which does not exist): abbey day 1, red without the line (13 new junctions, 9 on the slope at x -5), green with it (8, none).
- Guard on 78ee8828 (fresh pin, "built the pinned commit" in the log), reference brain, 48 seeds to night 12: 203/214 of 576, above the 163/189 target and the old best 166/214 (HEAD also carries bot-storage and rules 129). Log: tools/concept-learner/out/fight-before-78ee8828.log.
- Next: bot-feed-before-tower (towers that starve on night 4, FTT-196); its done_when turns the skipped stack-point test back on (red since rules 129: the first tower sits on a 60-wood line and the bot stops at 3 towers).

# feed-the-towers-fight: state, 26 Nov, the drop from 214 to 189 (FTT-196, card bot-drop-first-step)

- Commit: 4ecc4720 (FTT-181, JunctionGoes, my own). Reference brain, 48 seeds to night 12, content 0a0c96a0, base alone / together of 576: f301f489 166/214, 33c654df 166/214, 4ecc4720 163/189, a15a044b 163/189. So FTT-114 (f62adf03) and FTT-183 changed nothing, a15a044b changed nothing, all 25 nights are 4ecc4720.
- The FTT-181 guard that said 166/214 on both sides was false: its after copy was made from the before pin with its built program inside, and chunk.sh builds only when no program is there, so the after run replayed the before program (no "built the pinned commit" line, all 48 games on the same hash). The FTT-186 wallblow guard had the same fault, but there ee5ab1c8 and 73d3fce1 were also measured on their own pins (104/158 both), so that claim stands. Rule for every guard: delete bin and obj in a copied pin before the after run, and check the after log says "built".
- Why it costs (night rows, 48 seeds, together, 33c654df / 4ecc4720, means per game): with branches only from flat tiles the bot builds more towers (night 4: 13.5 / 18.4 at dusk) and holds the early nights better (walls hurt on night 1: 655 / 109, night 3: 656 / 102; a wall piece lost on night 1 in every game before, none after). But the same lines feed them, so on night 4 the towers stand empty for 623 / 1109 tower-seconds, the damage dealt stays the same (9951 / 9827), and the fire is hit on night 4 (0 / 104 a game). 10 together games fall on night 4 after, none before. Seeds that differ: together 23 worse, 4 better; base alone 11 worse, 9 better.
- In short: the tower count (TowerRoom: spare wood on a line over a tower's use) lets the flat-branch base put up towers its belts cannot keep fed on the night 4 wave. The slope-tried base, refused on its sloped tiles, built fewer towers and kept them fed.
- Seed 140 together (night 6 to night 4) shows it: the flat branch at (8.5,-6.5) at 80 s, towers at (11,-24) and on, no wall lost and nobody let in on nights 1 to 3, then falls on night 4.
- Fix, its own card: TowerRoom (or need:damage) should count a line's supply against what its towers eat on a long night, not the day's spare, so that extra towers come with their camp (need:supply). This is the same starving as in FTT-193, where the lines counted as full but the towers ran dry.
- Logs: tools/concept-learner/out/fight-before-{f301f489,33c654df,4ecc4720,a15a044b}.log and out/fight-rows-{33c654df,4ecc4720}.jsonl.

# feed-the-towers-fight: state, 26 Nov, why the bot holds fewer nights since rules 128 (FTT-193, card bot-drop-rules128)

- Measure: reference brain (baseline-ref, stage 4, camp cap 0, hidden 12), 48 seeds to night 12, content 0a0c96a0 for all. Nights held, base alone / together, of 576: a15a044b 163/189; 4f1eb010 (rules 128) 104/158.
- Cause: the bot, not the rules. Rules 128 let a junction sit on a sloped belt tile again, so PlanBot.JunctionGoes (Lines.cs, added in FTT-181 for rules 127) now says yes to sloped tiles, and Lengthen, GrowTo and the tower spots pick them first (they sort by nearness to the road, and the abbey start belt runs down the west slope).
- Proof: the 4f1eb010 copy with one line in JunctionGoes (no junction on a Grid.Sloped tile) holds 163/189, and all 48 games of both settings end on the same hash as a15a044b. Run kept in tools/concept-learner/out/fight-exp-flatjn-4f1eb010.log; the copy is out/proof-src/fight-exp-flatjn-4f1eb010.
- What it does to a game (seed 1, base alone; a15a044b falls on night 6, 4f1eb010 on night 3): day 1 is the same until 80 s; then the line is lengthened from a junction at (8.5,-19.5), the sloped end of the 36 m belt (9 m branch), instead of (8.5,-6.5) (22 m branch). After that the base differs: on night 1 the walls take 1141 and one piece falls (95 and none before); the lines count as full (gives 300, towers use 282), so on day 2 need:damage is offered once and builds nothing, need:supply is never offered, 1400 wood sits in the pile, and night 2 lets 15 monsters in.
- Not the drop from 33c654df (166/214) to a15a044b (163/189): that one sits in 4ecc4720 or a15a044b and is outside this card.
- The fix is its own card: either JunctionGoes keeps off slopes as a choice of the bot (measured above: back to 163/189 exactly), or Lengthen stops preferring the tile nearest the road when that tile is on the start belt's slope.

# feed-the-towers-fight: state, 26 Nov, replay resync test (FTT-135, card replay-resync-test)

- Test "replay resync-ends-on-his-last-state" in tools/headless/BotTests.Replay.cs (ReplayTests, listed in BotTests.cs); runs in make bots-test, alone with ONLY=resync.
- Fixture tools/headless/fixtures/replay-resync: run.jsonl (two lumber camps and a free order at tick 500), run.200.state, run.500.state, and content/ (the root json files and maps/abbey.json as of 78f6dfdd, so a content change never refuses its states). The game that wrote it was given 7 wood with no log line at ticks 100 and 300: the stand-in for his Mono drift.
- What it proves: resynced, the replay ends on his end (his last state, the commands at its tick, one tick); with no resync, or the last state taken away, it ends elsewhere; REPLAY_RESYNC=self ends where a plain replay does; both states are read and the first already differs. Seen red with Replay.cs made to drop its last state.
- Write it again: HT_REPLAY_FIXTURE_WRITE=1 make bots-test ONLY=resync, then read the diff. A rules change that cannot load these states any more fails it with the load's reason.

# feed-the-towers-fight: state, 26 Nov, tower spots off the slopes (FTT-181, card bot-slope-spots)

- Cause: rules 127 refuse a junction on a sloped belt tile too (CheckMergeOnBelt ends in CheckBuilding, FootprintGroundWhy says "slope"). STATE-core said the opposite; core told. The abbey start belt runs down the west slope at x -4.5 from y -3.5 to -13.5, so Lengthen and GrowTo only tried sloped tiles (the 12 nearest the road) and the bot built 1 tower by dusk.
- Fix 4ecc4720: PlanBot.JunctionGoes(cell) (Lines.cs) asks the rules whether a junction goes there (paying aside); Lengthen's branch tiles, GrowTo's start tiles and BuildOnLine's spots use it. The abbey opening now routes a 34 m belt from (-6.5,-0.5) east of the road and stands towers at (6,-13), (6,-11), (8,-6) plus the volley at (-6,-16).
- Test need:damage abbey-towers-on-the-flat: 1 tower before, 4 by dusk (180 s) after. Guard on 33c654df, 48 seeds to night 12: 166 and 214 of 576 both sides, every game hash the same (the reference brain never hit this case).
- Not changed: other scripts that pick a junction tile with only !TouchesJunction (Chain.cs, Unloader.cs, Arrows.cs, Needs.Economy.cs, Lines.cs LineMaker) would also try a sloped tile and fail; they can use JunctionGoes (bots' files).
- Guard scripts: session scratchpad guard.sh (pins before on a commit, after with the side copy's files) and held.py (nights held per setting from a seed-classes log).

# feed-the-towers-fight: state, 26 Nov, wall facts for the reward (FTT-120, card wall-facts)

- None of the six existed; relatives did (night line LetIn count, RoadOpen, LostPrice). All six now in tools/headless/PlanBot.Facts.Walls.cs, the night parts in PlanBot.Nights.cs and PlanBot.Nights.Walls.cs, names at the end of the fight list (WallFactNames after AimNames).
- night:let-in:damage: per monster on foot let in, once, what it does in a second inside (InsideDamageASecond, the C# twin of reward_draft.py monsters()). Let in = walked over a fallen piece (as LetIn) or struck the fire with a blow (EnemyStruck on the fire's id); an archer's arrow from outside lets nobody in.
- wall:open: night seconds with any live rift's way on foot open, walled or never walled (RoadOpen only counted rifts that once had a wall).
- walls:useless: pieces a monster from a rift with an open way can walk up to (WayInAndWalls collects them in the same flood as WayIn; the flood no longer stops at the fire).
- walls:road:life: least wall life from any live rift to the fire, a piece costs its life and walking is free (a line with a gap adds 0, two whole lines add both). walls:hold:seconds: the same with a piece costing its life over tonight's whole wave's damage a second on that wall kind (blows, smash, charge over recovery); 0 open, 999 the wave cannot break it.
- night:towers:lost:price: World.Worth of each wrecked tower at the moment it falls, item by item in the night line (TowersLost), one number with a plank as StandInRate wood and other items one each.
- WallBlow is a copy of the rules' private World.WallHit without the arrow share (ArrowTakes). Core agreed to a public World.WallBlow on a card from the lead; swap to it when core sends the name.
- Not done: concept-learner/Proof.cs copies night line fields into wall-rows.jsonl (bot_*); Open, LetInDamage, TowersLostPrice are not in its list (concept-learner's file).
- Tests: night wall-facts-road-life-and-hold (one line 600 = its weakest piece, two lines 1200, with a gap 0 and 8 of 8 useless, twice the life holds 40 s against 20) and night wall-facts-let-in-open-towers-lost (broken: open 31 s, 6 runners = 30 a second, tower 40 wood as paid; whole: all 0; never walled: open 34 s, older RoadOpen 0, runners at the fire 30 a second).

# feed-the-towers-fight: state, 26 Nov, bot tests red (FTT-168)

- 13 bot tests went red on the night of 25 Nov: content and rules changed under them (tower stores 100 to 30 shots, a plank step first on every tower ladder, sawmill 60 to 45 wood, ox life 10,500, the ox's road). Fixed in 6a61bb4e, the card note lists each test with its cause.
- Bot fixes: the store of a tower is World.StoreOf (step included), asked in PlanBot.Facts and PlanBot.Unloader; need:reinforce takes a plank step on the way to stone; a second sawmill never goes on a belt that runs on to the first (MillSpots, FeedsAMill).
- Rule for tests: read prices, stores and steps from the rows or the rules, never typed numbers.
- Open for core: in the second wall line scene the ox's road passes west of the line over the belt at x -4.5, so a straight line does not hold it.
- Iterate fast: a copy of HEAD plus edited files under the lock runs all bot tests in about 35 s (what the bots stamp does).

# feed-the-towers-fight: state, 26 Nov, replay drift (FTT-103, brief docs/briefs/BRIEF-iron-and-checks.md)

- Cause: his Mac game runs the rules on Unity's Mono (ProjectSettings scriptingBackend Standalone 0), the replay on .NET 8; some float sums round differently. His 21:22 game: day 1 dusk, the 8 bodies on the ground lie up to 7.9e-6 m apart (enemies part of the hash), nothing else; dusk 2 the whole state is equal again (bodies gone); night 2 one belt item apart (perf samples, tick 9818 to 9918); the gap grows night by night; night 6 tower 1310730 is a ruin in the replay, standing in his game. The random draws never part (tick+rng equal at all 17 states), so it is float values only, no extra code path.
- Proven: a replay that saves and reloads its own state at each of those ticks (REPLAY_RESYNC=self) ends on the same hash as one that never reloads: loading adds no gap.
- Fix (tools/headless/Replay.cs): REPLAY_RESYNC=1 goes on from his saved state (<run>.<tick>.state, every dusk and dawn) at each tick he has one; on by default for make his-bases. REPLAY_COMPARE=1 prints, per saved state, the parts that differ, the body, enemy and building gaps, the perf sample counts that differ, and at the end his refused orders against the replay's (one for one).
- Result on his log with his content (b9fac8e2): plain replay 34 refusals differ (first t=1474s); resynced, all 28 of his come back, 5 extra left, all in night 8 (the longest span between two saves, 2820 ticks).
- Content: the replay plays his log on the content of his game (the log's content stamp, from git by HisNights.ContentAt; REPLAY_CONTENT=live for today's). Without it today's content refuses his saved states (old_save) and the resync cannot start. make his-bases on his 21:22 game: tower 1310730 (33,-23) stands at every dusk, day 7 included; its upgrade at 1610 s is refused for iron, as in his game.
- Commits: d7d84f81 (resync and compare), the content commit after it, a889033f (this file), 3a01541b (drawing); the drawing's content line went in with 45ab4f42 (another session committed the whole file).
- Not done: an exact replay with no resync needs his game on IL2CPP (STATE-core: .NET, IL2CPP and web give one hash), a build choice for the lead and shift-audit; the lead noted it for him.

- Giant (card giant-back): rules 118 in 650c94ff (World.FinishBlow.cs, GiantBackTests, 20 of 21 first blows on the back, 0 before). Asked map to put "finishesBlow": true on the shield_husk row of content/enemies.json (map has it open); until then, and until a sim sync and build, the game plays as before. Then: card to review, check play.
- Read as: the blow is the wind-up plus the recovery (attackCooldown); then it turns to a unit nearer than what it strikes. Once it fights the hero it still follows him with its face, as before.
- Rock (card towers-rock, FTT-058): rules 122 in f20d8728 (every rock tile its own height: 0.5 m floor plus peaks worked out in the rules, World.RockTops.cs, MapView.RockPeaks and RockTopAt), 1f5c5f16 (InSightAt asks the tower's flight), content b9fac8e2 (rocks block, shotFlights, bolts flat). Abbey 149 peaks, 5.4 to 10.8 m. World brief: docs/briefs/BRIEF-world-rock-heights.md (9e1cc2ca), via the lead to de8d93; the card goes to review with world's picture.
- Nights 1 and 2 of the abbey on his base n1 (tmp/fight-rock/nights.sh, style-night, a measuring copy counts kills and shots): before and after the same, night 1 66 killed, 65 tower shots; night 2 86 killed, 150 shots; fire untouched, no wall lost. "Last kill 130 s" in every run is dawn: the light kills what is left, so the tool cannot say how long the fight takes. No tower of that base shoots across rock.
- Open: live-content test copy lacks content/economy.py (5 EconomyDriftTests), for shift-audit.

# feed-the-towers-fight: state, 23 Nov late

The fighting scripts of the bot (tools/headless: PlanBot.Needs.Fight, Facts.Fight, Hero, Spots, Cover, Nights, BotTests.Fight). Brief: docs/briefs/BRIEF-fight.md. Method: docs/bot-method.md. The bots session's side: docs/briefs/STATE-bots.md.

## Committed

- 1c85f3f8: need:towers is need:damage; the fallback from the gap's best tower is logged; facts cover:tonight:lacks:<item> and cover:next:lacks:<item>.
- f7f7caf5: a tower counts as cover only for the time monsters spend in its reach and sight, up to the first standing wall (Ways, ShotTime, Shooting in PlanBot.Cover.cs). Assumed, not measured: a hold lasts the whole time a group gives; a tower behind an outer wall counts 0 until it falls.
- 90480211: tower spots scored with the same arithmetic; a spot by the fire is the last resort; fact cover:tonight:held. Guard (stage 2, round 50, seeds 1 to 4, pinned on 79910c75): reward 785, 781, 785, 785 to 1189, 1199, 1184, 1189; night 1 wall pieces lost 8, 8, 5, 5 to 1 each.
- 157f6677: fallen wall pieces, the map's too, put back by day (RestoreWalls, WallRuinsPayable). Its message says "fire reached after 28 s, 88 s": those are the bench's "cleared in" times.
- Changelog: 2e3f5a18, 3df6d278. The last one does not cover 157f6677: add it.

## Written, NOT committed (in the working tree; copies in tmp/fight-now, the patch is tmp/fight-now/margin-and-spots.patch, not tracked)

Files: BotTests.Fight.cs, PlanBot.Cover.cs, PlanBot.Needs.Fight.cs, PlanBot.Spots.cs.
- Spots reading: spots:damage reads 0 once every tower kind was refused for want of a place, until a line, wall or building changes (noPlaceAt, LineShape). Test need:damage never-offered-when-it-cannot-act, seen failing: 165 s on end before, 0 s after.
- Margin: tonight's gap closed only at zero while the pile pays the best tower; the eighth stays for when it cannot pay and for the next night (GapToClose). Test cover tonight-closes-at-zero-when-paid, written with the code.
- All bot tests passed with these AND the belt filter in. After the filter came out the tree has not been rebuilt: build and run make bots-test first.
- Taken out, kept in tmp/fight-item2/v3-PlanBot.Lines.cs.txt and v3-PlanBot.Spots.cs.txt: the belt filter (GrowTo with a fits predicate). It changed nothing visible in the volley game (2 volleys both ways). Never guarded. Do not put it in without numbers; PlanBot.Lines.cs is the bots session's again.
- Other copies in tmp/fight-item2: older versions of committed work, and the stuck hero probe (probe-stuck-hero-BotTests.Fight.cs.txt).
- Tournament.cs and the Codex files that show as modified or new in git status are not this session's.

## Guards owed

- Pin e7615b52 (before: the commit itself; after: the spots reading alone; then spots and margin), stage 2, round 50 weights (--state nights1-2-paused-round50), seeds 1 to 4, to night 3 (--nights 3), plus the volley bench (bench-build --nights 3 --seeds 1 --builds "volleyonly=lumber_camp+palisade+sawmill+volley_tower"). All were pulled from the queue for his build; none finished. If HEAD moved, pin the new HEAD instead.
- How to pin: git archive of the commit (sim, tools/headless, tools/concept-learner, content) into a folder, the changed files copied on top, the state file in its tools/concept-learner/out, then PROOF_SRC=<folder> make concept-learner-chunk ARGS="eval ...". The pins made today sit in the session scratchpad under /private/tmp and may be gone.
- Before: night 3 is lost in the volley bench (79 of 88 killed, about 1,850 wood unspent, 2 volleys, the gap read 51 of 56).

## Queue, in order

1. Build, test, guard, commit the spots reading and the margin; changelog.
2. Feed in cover: a tower counts for the shots it holds plus what its branch really delivers of an item it uses; a branch carrying an item it cannot take delivers 0. Test: four volley towers in reach on a planks branch read as no cover. Find first by which path they were counted in the film: an empty or belt-less light already counts only held shots (grace is about 3 s, not the cause). The bots session suspects LinesOf offers a sawmill's plank belt as a line with room and traces it.
3. The third volley place by the hold: say the limit with the scene, count the tiles only a tree blocks. The abbey's plateau trees near the wall: (-10,-16), (-10,-18), (-8,-18), (-12,-16), (-7,-23). My guess that bad belts shut the way was not confirmed.
4. Clear the way, new file PlanBot.Clear.cs, owned here and called by the bots session from GrowTo, MillSpots and JoinNearest (send it the signature). Remove what may go, try again, one log line (what, where, what was done), else the next best place or route. A fact for places by the hold that only removable things block. MayFell(tree, trees, camps, radius) goes in SenseRules.cs next to GroveShare with a test: every camp within radius of the tree keeps GroveShare >= TreesPerCamp - 0.01 without it. Never the map's own buildings or belts, never a live network's tile. Dead belts only through the bots session's DeadBelt(int cell), once its Lines commit is in. Core is making a refused placement or route return every blocker; until then use what the rules answer.
   Remove(tree id), read in the rules, not run: no wood, no cost, 1 s cut (nodes.json cutSeconds), tile free after, must be inside the hero's build circle (else too_far; small at night); the grove may sprout another on a free tile touching one of its trees, never under what was built.
5. The hero: facts true to the rules (agreed with design): a dome stops tower shots only; the Shield giant's own shield lets a quarter through from the front and 1.5 times from behind for bow and blade alike, read from the row (frontTakes, backTakes, arcDegrees) and its facing; the same in cover:tonight:hero:bow and hero:sword. A place behind the giant in blade reach of the most monsters, masked when none. Facts for the fire being hit now (damage a second, monsters on it); hero:guard's place where his blade reaches them. Tests with a shield giant by the wall. Core: GameHooks.ShelterOf(enemyId), GameHooks.Domes, GameEnemyKind.DomeRadius.
6. The stuck watch with the automatic gate (hero:stuck, hero:at:<place>:reach, walls:gate-missing). The drill's own stuck hero was a tree's tile in the rules, fixed by core in 926ee6c7 (rules 114): rerun of one scene no longer sticks. Rules code says own units pass a gate and monsters must break it; not run. MakeGate turns a wall piece into a gate.
7. Upgrades as a way to close a gap; closed wall lines as a safety fact; east plateau spots.

## For after (noted, not traced)

- Night 1 lost one wall piece on item 2's pin; on b713beb7 the guard showed none lost and 3 of 4 seeds to his bar, with night 1's fight 146 s (63 s on item 2's pin); the bots session was asked to trace night 1.
- A few belts still get no tower; a refused routed belt leaves its new junction behind.
- The learner reported, not looked at: night 4 lost in 29 s with arrows, volley and ballistas allowed; 2 ballistas built on day 3 fired 0 shots on night 3.
- BestFor prices only wood and planks: blocks, iron and copper count as nothing, so a catapult or tesla tower looks too cheap once allowed. Not fixed.

## Open questions

- To core (sent, no answer yet): does Check allow a building or belt on a bare tree's tile; does HeroGather fell a tree for good. Partly answered above by reading the code.
- To bots: DeadBelt(int cell) and its trace of what lies on the plank tiles; its late belt lands after design's night 1 trace.

## Rules that bit

- Trace and guard on a commit, never the shared tree. Name the stage and the weights: stage 2, round 50. Say both numbers. A baseline can carry someone else's fault (1bfa1762 did).
- Nothing heavy until shift-game-design says shift-audit's side build has had its turn.
- A half red test in the tree blocks other sessions' commit gates: hold it aside.
- Commit messages carry no AI attribution. Shared files only with the bots session's yes.

## New queue, 23 Nov about 23:05 (design: his order is to pass nights 4, 5, 6 of the abbey), after the feed half lands

1. The damage need picks the ballista for husks and the ox when stage 3 allows it (scene: 2 husks, then the ox, planks in the pile: ballista before more arrow towers); towers that reach flyers count for the drakelings.
2. Upgrades as a second way to close the gap. 3. The zero margin (held). 4. A second wall line behind the first when a wall breaker comes, from the row's word. 5. Repairs after the drakelings' fire.
Feed half: guard runs in tmp/fight-guard (light.sh; pins before, feed, spots, both on c978f7b0). Bots: PlanBot.Goods.cs will hold Takes and GoodsOf, Usable then uses them.

Queue from design, 24 Nov 00:30, after windows, upgrades (both committing) and line room: (1) facts fire:tonight|next need, have, share (from rows: breath damage x seconds x count, 0.1 on stone, against wood and stone on the road); (2) one need: walls up a step and volley/ballista stone step from the day before a fire night (replaces PlanBot.cs Stone(), agree with bots who applies); (3) a burnt or hurt wall piece repaired with its own item. Line room: tmp/fight-guard/flow. Junction spots are out until line room is in (tree/PlanBot.Spots.cs). HeldShare must not call LinesOf every tick (learner: Facts cost 55%).

Then (design, 24 Nov): the hero's own mechanics. Facts hero:hp-missing, hero:heal:seconds (end of the hero family); needs: heal at the fire (no monster in its ring), hit giants from behind (row's shield and back words), kite with the sword, bait a boss to the towers; by day, hurt and nothing else asked: heal first. Failing scenes first: giant from behind; 40 percent life, two bats, fire 20 m away; hurt at dawn.
In flight (pins in tmp/fight-guard, on 688d3cdf or 9da86170): windows and upgrades (msg-win.txt, commit retrying), line2 (thrifty towers on a full line, PlanBot.Flow.cs), fire (facts), blast (exploders counted over their walk). Guards: pintest.sh, light72.sh, n4s.sh. Finding: night 4's wall is opened by the exploders' blasts after runners wore it.

## State, 24 Nov about 01:30

Landed, one a commit: cc9a5354 windows, bffbd24a and 42ddbaff fire facts, 2b304793 HeldShare cost, 063db191 slope spot, a2729584 real feed, ca2e834a line room (PlanBot.Flow.cs), 24f33673 exploder window; aim picks on every tower landing (msg-aim.txt). Out: upgrades for a gap (lost a night 3), spots beside every junction (drains a line). PlanBot.Hero.cs belongs to feed-the-towers-hero; the tower street (PlanBot.Layouts.cs, BuildOnStreet line in BuildOnLine, yes given) to feed-the-towers-belts.
Guards: round 81 weights (tools/concept-learner/guard/brain-round-81.json), tmp/fight-guard/r81b.sh <pins> (NIGHTS=5 for night 5), pins from git archive; land.sh lands a pin by merging. Tests of a pin: pintest.sh.
Running: bisect of round 82's unfed volleys on day 5 (nowin, with5, line5 to night 5). Then a scene: volleys asked on a line that feeds two. Queue after: walls and towers in stone (one need, agree with bots who upgrades; the plank wall exists), repair with a piece's own item, focus per tower kind (aim:<kind>:<focus>), Clear.

## State, 24 Nov about 02:00

Landed since: 107ea455 aim picks on every tower, e5feb67d no tower on a line with a dry tower, 74b098ff a tower counts toward the gap from its order. Out, with numbers: upgrades for a gap (tmp/fight-guard/mkup.py, claim on spare planks: night 6 hero fighting 2 of 4 to 1 of 4), a fill time before nightfall (no change), no tower within 10 m of a dry one (cost a night 6), the 24 Nov first line room tries.
Guards now: round 83 centre (tools/concept-learner/guard/brain-round-83-centre.json, no switch needed; brain-round-81 needs --play best on 837821bc or newer), NIGHTS=6 bash tmp/fight-guard/r83.sh <pins>; pin.sh makes pins of HEAD (clear the pin's bin folders after editing it: chunk.sh does not rebuild), pintest.sh, land.sh, short.py prints nights 5 and 6. The gate tests HEAD plus the commit with a stamp. Heredocs with $( inside are refused by the shell: write a file.
Base on 74b098ff (round 83 centre): towers alone lose night 6 in 4 of 4 (13 walls lost), hero fighting hold it in 2 of 4 and seed 3 falls on night 5.
Queue: second wall line when a wall breaker comes (from the row's word) and repairs after fire; fire and stone (one need for stone steps, the piece mended with its own item); focus per tower kind (aim:<kind>:<focus> from content/focus.json); add BuildOnStreet's line when the belts session sends its Layouts id; Clear.

Second wall line (tmp/fight-guard/mkwall.py, pin wall on 780a7c16): all tests pass, scene failing before; round 83 centre to night 6: towers alone reward 2427 2427 2452 2467 to 2715 2715 2720 2694, night 5 walls lost 6 6 6 7 to 2 2 2 2, night 6 lost 4 of 4 both; hero fighting 2924 2565 2178 3068 to 2661 3036 2626 2626, night 6 held 2 of 4 to 1 of 4, seed 3's night 5 loss gone. Sent to design to decide; not landed. Upgrades go through need:upgrade (design): claim on spare goods only, step by damage per plank or block, a fact for the damage the next step adds (bots' file, agree first).

Second wall line landed: 96cde9f5 (design's call). Repairs (pin rep on 96cde9f5, tmp/fight-guard/mkrep.py): spots:repair counts hurt walls too (bots said yes to Needs.cs and Facts.cs lines); scene and all tests pass; hero fighting night 6 2 of 4 to 0 of 4 on weights that never had the choice, so it waits for design (a learner's restart). Tell the learner spots:repair's meaning when it lands. Design's landing rule: total nights held over 4 seeds and both settings must not drop, no night before the one in training worse.

Landed since: e8acfbd9 hurt walls offered for repair (out again if night 6 is under 2 of 4 five rounds after round 90), 5122925e and ffa7d22c need:upgrade in PlanBot.Upgrade.cs (leftover goods only, fact upgrade:adds). Belts' BuildOnStreet line: hold, their street is not landed (night 1 worse). Asked bots: who applies the stone steps (proposal: me, PlanBot.Stone.cs, replacing PlanBot.cs Stone()). Then focus per tower kind.

need:reinforce landed: 72d0cfec (PlanBot.Reinforce.cs; LeftOver in PlanBot.Upgrade.cs takes bots' StoneKept when it exists). Next: focus per tower kind, aim:<kind>:<focus> (list from content/focus.json, at most every 5 s at night, only kinds that stand, highest above zero else his pick; facts per kind: what is in its reach by class and by low and high life). The learner takes pins every 5 rounds; names to it before.

Focus per tower kind landed: 985d0a3c (PlanBot.Aim.cs; identical games until the learner adds PlanBot.AimChoices to Policy.Concepts). bots' StoneKept is subtracted in LeftOver (4ca54f43). Design's queue is through; asked what is next. Open: BuildOnStreet (belts hold it), Clear the way, watch: repairs (e8acfbd9) at round 95, night 6 on the second wall line (96cde9f5).

## Queue from design, 24 Nov about 02:10

1. Bosses in the cover: every boss at its own time (ComingWave gives one, no delay), life over its seconds in reach plus the wall's hold, what it spawns from the row (rift mother's runners, the ox's at death). Scene: night 8 needs more than without bosses; the ox does not swallow the runners' kind.
2. Domes: under a standing dome only towers that pierce (row PiercesDome; catapult breaks) deal to what walks under it; need split under and outside; scene: 3 shield husks and runners, today's cover reads covered by arrows, the new asks ballistas.
3. The gate rule: a closed line always gets one gate where the hero crosses when paid, the second line too; facts hero:at:<place>:reach, walls:gate-missing; check PlanBot.Layouts.
4. Flyers: towers near camps and the fire that hit the air, counted in cover:air (drakelings, bats, kites).
5. Clear the way with core's blockers, shared with belts.
Guard on round 83 centre to the newest night; for 1 and 2 use night 7 and 8 rehearsals.

Landed since: 46d0aa6b bosses, 9eb19710 domes, 102cb67f light towers only by day, 1f0b38c9 no fourth lengthening. Gate rule (mkgateb.py, gatetestb.py, PlanBot.Gates.cs, fact walls:gate-missing): in its guard on that base. Hero session adds hero:at:<place>:reach. Then flyers, then Clear. Watch: round 90's unfed towers (the learner's cover numbers).

Gate rule landed: 1046f2fc. Guard from 24 Nov 02:30: tools/concept-learner/guard/brain-round-90-centre.json, r90.sh; until the round 95 point a change that loses a night 6 game in either setting waits (design). In work: rebuild not under monsters (mkreb.py, pins reb reb0), then flyers (air need where they go: a drakeling's row says nearest building; spots for towers that hit the air), then Clear.

Round 90 bisect (24 Nov 03:00): cc6af0b9 4 / 2 (night 6 held, towers alone / hero fighting), 102cb67f 4 / 0, 1f0b38c9 1 / 1, 1046f2fc 1 / 2; 1f0b38c9 reverted in fca38acc (42f9985b without it 3 / 1). Guard on round 90 centre (r90.sh), count night 6 over the 8 games, both settings; a guard on round 83 hid what round 90 shows. Rebuild not under monsters (mkreb.py) not landed: its scene's second half is red, loses a night 6 game. Next: flyers.

Rebuild under a crowd, second version (mkreb2.py, pin rbb on 15b259c4): scene green, round 90 night 6 held hero fighting 1 to 4, towers alone 3 to 1; not landed, design decides. Then flyers, Clear, dry front towers.

Counting rule (design, 24 Nov): night 6 over 16 seeds both settings, but seeds repeat: group by different games (distinct.py, by where and when the towers stood), each pair of games once, at least 8 pairs, seeds up to 40 (r90t.sh "<batches>" <pins>). Flyers (mkfly.py, pins fly0 fly on 933913f8): scene red before, green after, all tests pass; seeds 1-4 night 6 towers alone 3 to 1 (seeds 1 and 2 are one game), hero fighting 1 to 1; more seeds queued, not landed.

Line pieces mended always (mkjun.py, pins jun0 jun on af3b6b96, 8b13729b in): cause on seed 3 proven (brain scores need:rebuild 0 or less, rules say ok). Scene red before, green after, night half proven by taking the crowd check out. Round 90 seeds 1-16, night 6 held, different games: towers alone 4 to 4 of 5, hero fighting 6 to 5 of 6 (one game: seeds 3 10 13 14); empty seconds hero fighting night 5 8938 to 3104, night 6 5091 to 3112. NOT landed by the rule. Seed 3: night 5 as meant (empty 1569 to 300), but pile 24 wood at dusk of day 6 (2296 without). The base holds night 6 in 31 of 32 seeds now: night 6 says little, asked design for night 7.
Rebuild under a crowd: seeds 5-24 on 15b259c4, hero fighting 2 to 7 of 8, towers alone 5 to 3 of 7; not on the new base yet. Flyers: 8 to 9 of 16 games on 933913f8, not on the new base yet.

Measure since 24 Nov 03:00 (design): real games to night 7, both settings, nights held plus empty seconds, different games once (r90u.sh, d7.py); seeds to 40. Line mending plus rebuild rule (mkpair.py, pins pair pair0 on b2ba8d7b): nights held 82 to 80 of 13 pairs, full game 39 to 39, not landed; seed 3's empty pile is the rebuild of three ballistas (3,195 wood in a night), not the lines. The halves alone: pins lin and rbn (mkhalf.py). pin.sh empties a folder before pinning (a reused name kept an old program).
Halves alone, seeds 1-16: line mending 77 to 77 of 12 games (empty 12897 to 15256), rebuild rule 83 to 82 of 13 (empty 13765 to 9202); all three variants lose the same hero fighting game (seeds 3 10 13 14) and win seed 8. Seeds 17-40 running (r90u.sh, pins pair0 lin rbn).
Halves alone, seeds 1-40, b2ba8d7b, night 7, different games once: line mending 125 to 123 of 19 (fight 59 to 58; empty 21805 to 29453), out as it stands; rebuild rule 89 to 89 of 14 by each group's first seed (fight 45 to 46, empty 17047 to 9861), 89.5 to 89.0 by group averages (d7m.py), 516 to 499 by seed. Neither landed, rebuild is design's call.
Design 24 Nov: neither half lands, rebuild retried after the next brain point, line cap dropped. Spots know what shoots them (mkspot.py, pins spt spt0 on 7f82386b): SpotLife in Cover.cs, spots multiplied by the life a tower keeps against the night's ranged rows; scene red before, green after, all bot tests pass; guard seeds 1-40 running with rebuild counts (mkcount.py, rebuilt.sh). Then flyers.
Spots that know what shoots them (mkspot.py, 7f82386b, seeds 1-40, night 7, different games): nights held 172 to 156 of 27 (towers alone 37 to 31 of 6, hero fighting 135 to 125 of 21), by seed 512 to 455; empty seconds 48752 to 32745; rebuilds over all games 11799 to 4181. OUT: it refuses the front spots that deal most damage (seed 1: the six front towers deal over half of night 6), and its count is too harsh (four archers and no answer back say 300 of 200 life). Next: flyers on HEAD, then the rebuild rule after the next brain point.
Design: spots out for good (the front towers pay for themselves while they are put back). Flyers on 2a6efd71 (pins fly fly0): both halves of the scene red before, green after; guard seeds 1-40 running. After it: the rebuild cost as a bound, no tower put back more than N times a day (N from the pile and from what the tower dealt last life against its price), only if a trace shows the rebuild drains the pile.
From bots (ced7930e: a mine is no tower line unless a tower shoots its goods): a tower taken down as wrong goods can be offered again 5 s later at the same spot, nothing remembers the refusal. Open, mine, not started; scene first.
need:reinforce never acted (stage 4, round 90): lean on fire:next:share, which counts the wooden road's life as cover (bots' print: score -0.40 at 12 of 12 with 8 to 14 paid spots). Learner asked to lean it on fire:next:stone-walls; share fact unchanged. Open, design decides: LeftOver (PlanBot.Upgrade.cs) not taking the fire's next level off blocks when a fire night is within two days, bots' GrowRoom waiting with it.
Design's last word (24 Nov): the fire facts stay; the learner leans need:reinforce on fire:next:stone-walls; after that lean is in the pin, mine: LeftOver drops the fire's next level off blocks when FireComing() (FireOf 0, 1 or 2 has a need, public so bots' GrowRoom calls it) and reinforce has a payable step in blocks; two scenes (70 of 80 blocks mine, 90 blocks 700 wood level 2 bots'), guarded alone, nights held to 7, 16 seeds.
Flyers (mkfly.py, 2a6efd71, seeds 1-40, night 7, different games): nights held 162 to 162 of 25 (towers alone 37 to 38 of 6, hero fighting 125 to 124 of 19; averages 162.2 to 162.0); by seed 512 to 509; empty seconds 39229 to 49392. OUT by the rule (full game lower). Then the block claim: mkblk.py, pins blk blk0, guard on brain-round-90-stage4-passed-night7.json (stage 4).
Measure now (design): nights held to 8 on brain-round-90-stage4-passed-night7.json (stage 4, camp cap 0, hidden 12; s4.sh, d8.py), 16 seeds or more until 8 different games a setting. Order: block claim (pins blk blk0 on 191b85af, scene red then green), flyers again as they stand, then why night 8 falls at 60 to 135 s in both films (trace: who reaches the fire, which kinds fire, what domes stop; body, brain or wave cause for the five largest).
Block claim (mkblk.py, 6b02f1e9, stage 4 passed brain, seeds 1-16, nights to 8, different games): 207 to 196 of 29 (towers alone 107 to 102 of 15, hero fighting 100 to 94 of 14), by seed 228 to 217; empty seconds 48014 to 41391; reinforce acts over the logged games 358 to 441. OUT. FireComing() not landed, bots told. Next: flyers on 6b02f1e9, then night 8.
Flyers (mkfly.py, 63eeca94, stage 4 passed brain, seeds 1-16, nights to 8): 206 to 206 of 28 games, full game 99 to 98 of 13, towers alone 107 to 108 of 15; by seed 238 to 236; empty seconds 44383 to 49882. OUT a second time by the rule (full game lower by one).
Night 8 traced (mktr.py, tr8.sh, seeds 1 3 8 9, 57608188): held 3 of 4 hero fighting, 0 of 4 towers alone. Five causes: pile empty from dusk 7 (2000 at dusk 6; where it went not shown), front ballistas dead by second 70 to 100, shield husks never killed (domes, only ballistas pierce), arrow towers run empty in the night, 82 to 90 runners together at second 70 to 90. Sent to design. Next: day 7 spending.
Day 7 wood (mkd7.py, seeds 3 8, 9ffc65be): it is the rebuild of wrecked towers in night 6, total 386 to 2906, 417 to 2292, 500 to 3080, 417 to 2292 wood, up to 830 a minute; the pile is then 4 to 30. Bound next (a tower that dealt nothing in its last life is not put back that night), then domes in Cover (catapult: crack seconds and rate from the rows; scene first), then the catapult's stone line with bots. Flyers stay out, no more shooting spots.
Rebuild bound (mkpay.py, 0028e29a): a tower that dealt nothing since it last stood is not put back that night (tonight.Towers[id].Dealt, needs Credit.Observe); scene red then green, guard on night 8 with rebuild counts (pins pay0c payc, rebuilt8.sh).

LANDED 06ec31da: the rebuild bound (237 to 238 nights held of 31 games to night 8, full game 125 to 126, towers put back 3172 to 992). Next: domes in Cover (catapult: open share from crack seconds and rate, rows only), then the catapult chain with belts (PlanTowerLane) and bots.

REVERTED 86918d84: 06ec31da cost games beside a7b5807e (bots: night 8 held 12 and 12 of 16 with it, 16 and 13 without; round 91 brain, 78d51691). My guard stood on 0028e29a and never had the camps. Rule from design: a guard says its base commit, and from now the newest landed one. Rerun on e9f7582f (pins with wout, s5.sh, round 91 night 8 start brain); back only if it holds. Then domes.

Rebuild bound rerun on e9f7582f, round 91 brain, seeds 1-16, nights to 8, different games: 213 to 209 nights held of 27 (towers alone 104 to 100, hero fighting 109 to 109). Stays out (bots' finding repeats).
Seed 4 day 8 (round 91): spots:damage 0 because no spot beside a line reaches the hold and no line can grow (forest, rock), 1,400 wood unspent. Fix in work (mkfall.py): the best spot that shoots the road. Domes in Cover (mkdome.py) green on 2e88f30b, lands after.

LANDED c7b1aed4: the best spot that shoots the road when nothing reaches the hold and no line grows there (221 to 223 nights held of 28, full game 109 to 111, seed 4 held). Guarded on 921bdefd. Next: domes in Cover (mkdome.py, pins dom dom0 on c7b1aed4), makers not put back under bats (mkmak.py), then the catapult chain with belts and bots. land.py: BotTests.cs is merged, the BotTests.X.cs files are appended.
LANDED 4231ecbd: domes in Cover (inert, 32 games identical). Makers under bats (mkmak.py, bd78e2ff, round 91 brain, seeds 1-16, night 8): 216 to 215 nights held of 27 (towers alone 104 to 104, hero fighting 112 to 111; by seed 256 to 254), empty seconds 31244 to 26052. OUT by the rule; the base holds night 8 in every one of the 32 games, so night 8 can only show losses. Asked design for the next measure. Next: call PlanTowerLane for catapults (I hold the call; bots write StoneFrom on my word), needs the stage to open the catapult.
Measure from 24 Nov 07:20 (design): nights held to 9 on brain-night8-passed (tools/concept-learner/guard), newest base, night 8 not lower, then empty seconds and unspent wood and blocks. Catapult call (mine, not started in code): in TowersNeed, when the gap's group is under a dome and the catapult is the pick: StoneSources (bots, being written) then PlanTowerLane (belts, 80b3f6c5), Reserve, LayNext, Release; scene first on a set that allows it.
Walls read (mkwall.py, seeds 1 4, brain-night8-passed): 69 percent of night 8's wall hits are the 4 shield husks (domes); first-line pieces fall to exploders (read, no hit event); need:repair acts 50 to 224 times a game, logged as [repair] (learner told), one mend each 5 s. No fix made, design decides.
Catapult call written (mkcat.py: PlanBot.LaneCall.cs, pins cat cat0 on fb11a66b): scene red before, 3 catapults fed after. Guard: cat has stage 4 plus catapult (addcat.py), cat0 plain stage 4; brain-night8-passed, nights to 9, s6.sh, d10.py.
Catapult call guarded (fb11a66b, stage 4 plus catapult against plain stage 4, brain-night8-passed, seeds 1-16, nights to 9): 256 to 255 nights held of 32 (night 8: one lost, seed 16 towers alone; night 9 held in none of 64), empty seconds 43283 to 39524, 17 catapults laid in 11 games. NOT landed; asked design (land inert or wait for the learner to open the kind). Night's record of mends landing (mkmen.py).

LANDED inert 2860f93a: the catapult call (PlanBot.LaneCall.cs), opens with stage 5 = stage 4 plus catapult. be800c02: WallsMended, BuildingsMended in the night's record. Night 9 read running (mktr.py 9 plus mkn9.py, tr9.sh, seeds 1 3 4 9): the necromancer takes 0.1 from towers, 2 from the hero, and holds the night.
Night 9 read (seeds 1 3 4 9, both settings): none held, fall at 24 to 142 s; need 707 to 918 (night 8 297 to 454) and the base is spent in half the games (have 42 and 103 against 211 and 245); volley towers empty or wrecked (seed 9, all fed, lasts longest); runners 315 (110 together) ask 481 a second of splash; 10 husks; fire first reached by runners at 73 to 148 s; necromancer no closer than 35 m. Sent to design, no fix.
Night 9 on the new rows (87db48be): 0 of 32 held (seed 16 alone falls on 8). Planks and blocks unspent: the stone steps (8 to 19 payable) belong to need:reinforce, scored -0.03 to -0.15 in all 35 prints; LeftOver and StoneKept stop none. Proposed: need:upgrade takes stone steps too (adds 18 to 92 a second); waits for design's yes.
Stone steps in need:upgrade (mkste.py, 599b0221, design's yes): scene red before, green after; guard nights to 9, 16 seeds, both settings, brain-night8-passed, pins ste ste0 (s6.sh, d10.py). Also open: seed 16 alone falling on night 8 on the new rows, says the guard if it is the rows.

LANDED e6109700: need:upgrade takes stone steps (255 to 256 nights held of 32 games to night 9, night 8 not lower, night 9 held by none on 160ef117). Open: night 9 (0 of 32), walls at night 8 (husks' domes), the catapult waits for stage 5.

## HANDOVER, 24 Nov morning (read this first; it replaces the running notes above where they differ)

Nothing of mine is running, nothing is half done in the shared tree. Last job finished: e6109700.

Landed this night and in force: c7b1aed4 (the best spot that shoots the road when nothing reaches the hold), 4231ecbd (domes in the coverage), be800c02 (NightLine.WallsMended, BuildingsMended), 2860f93a (the catapult call, PlanBot.LaneCall.cs, inert), e6109700 (need:upgrade takes stone steps), 1046f2fc (gates), 985d0a3c (aim), 46d0aa6b, 9eb19710, 102cb67f.
Taken out: 1f0b38c9 by fca38acc (no fourth lengthening), 06ec31da by 86918d84 (rebuild bound).

Dropped, with numbers (nights held, different games once, before to after):
- Rebuild under a crowd (mkreb2.py): 7 to 10 of 15 on 15b259c4, night 6, but towers alone 5 to 3; alone to night 7 on b2ba8d7b 89 to 89 of 14 (by averages 89.5 to 89.0). To retry after a brain point, design.
- Rebuild bound, a tower that dealt nothing waits for day (mkpay.py): 237 to 238 on 0028e29a, landed 06ec31da, then 12 and 12 of 16 against 16 and 13 beside a7b5807e (bots); rerun on e9f7582f 213 to 209 of 27. Refused twice.
- Line pieces always mended (mkjun.py): 125 to 123 of 19; cap dropped by design.
- Flyers go where their row says (mkfly.py): 162 to 162 of 25 (full game 125 to 124) to night 7; 206 to 206 of 28 (full game 99 to 98) to night 8. Ready on its patch, stays out.
- Spots judged by the archers that reach them (mkspot.py): 172 to 156 of 27. Out for good, design.
- Blocks kept for stone before a fire night (mkblk.py): 207 to 196 of 29. Out.
- Makers not put back under bats (mkmak.py): 216 to 215 of 27 (empty seconds 31244 to 26052). Ready, out.
Landed work that is measured: road spot 221 to 223 of 28; stone steps 255 to 256 of 32; catapult with the kind allowed 256 to 255 of 32 (night 8 one lost).

Guard recipe (design's rules): newest landed commit on both sides (say its id); ask bots and belts to hold a landing that plays games while it runs; brain-night8-passed (tools/concept-learner/guard), --stage 4 --camp-cap 0 --hidden 12, real games to night 9, seeds 1 to 16 (to 40 when fewer than 8 different games a setting), both settings; each different game counted once (by where and when towers stood); nights held to 8 not lower and the sum not lower lands it, night 9 is the gain, then empty seconds, unspent wood and blocks. An inert change: 16 games line by line the same.
Tools in tmp/fight-guard (untracked): pin.sh <names> (empties the folder first; a reused pin kept an old program once), pintest.sh <pin> [--only x], s6.sh "<batches>" <pins> (eval to night 9), d10.py <before> <after> (distinct games, nights, empty seconds), d8m.py (group averages), land.sh <pin> <base> <message file> <files> (BotTests.X.cs files are appended, BotTests.cs is merged), cstate.sh "<message>" (commits this file), mk*.py (one per change, makes the pin from HEAD). Pins are deleted after each read; keep two at most. mktr.py and mkn9.py trace a night.
Never: pkill -f with a word of your own command; trust a pin whose bin is older than its source; land on tests alone when a commit that plays games came after the guard.

Open, for design or waiting:
- Night 9: 0 of 32 held (87db48be rows). Asks 594 to 1,166 damage a second in the games printed against 15 to 366 the base deals; the base is spent by the rebuild of wrecked towers on night 8 (wood 1,700 to 12 in two minutes) and lines are asked about twice what they give from day 8. Design says nothing more for night 9 from me now.
- Catapult: opens with stage 5 = stage 4 plus catapult (the learner's file); then guard that brain.
- need:reinforce's lean (a hair under zero) is the learner's, with stage 5.
- A tower taken down as wrong goods can be offered again 5 s later at the same spot, nothing remembers the refusal (from bots); mine, not started.
- Usable in PlanBot.Cover.cs weighs an empty camp's row in its share (small), follows bots' predicate when it is exposed.
- Clear the way with core's blockers (PlanBot.Clear.cs, 68323f0b) was planned before, not asked since; ask design before starting.
- Board card bot-rules is started by me; stop it when idle. Never close it.

## 24 Nov afternoon (design's job from his night 8 record: the game refused 4,182 Rebuild orders)

- A landed 01909276: RebuildWrecks (and the day junction rebuild in ReplaceLost) asks sim.Check first; scene 60 refused orders to 0; end hashes equal on e1989772, seeds 1, 3, 8, both settings (6 of 6), seed 1 full game is the record 39e43b843649b564.
- B landed e800af45: facts rebuild:ready, far, lacks:<item> and repair:ready, far, lacks:<item> (PlanBot.Facts.Answers.cs, last in FactNames), read from Check; closed for every choice and the hidden units by the learner's 9874e540. Same 6 hashes on 01909276. They open at the next widening, with design's yes, to need:rebuild, need:repair, need:income, need:planks, hero choices.
- Not touched: the other refused orders (busy, PlaceBuilding), spots:rebuild (kept as it is).
- Tool: hash.sh "<seeds>" <pins> prints the end hash of whole games, both settings, one seed at a time. mkrebA.py, mkcan.py make the pins.
- Repair asks first too, ad07d999 (design's yes): AskFirst in PlanBot.cs serves both; scene 10 refused orders to 0; on 06a28163 the same 6 of 6 end hashes. The new facts open with the frozen scripts restart (from blank, no widening).
- Night record of walls, 1ba6d1af (asked by the learner for his wall pieces question, counting only): NightLine RoadOpen, RoadClear, LetIn, PutBack, LostPrice, LostWood (PlanBot.Nights.Walls.cs). Same 6 of 6 end hashes on c638bade. Not in NightStats: Tournament.cs holds another session's unsaved edits. Not checked on the abbey's real nights by me, only in two scenes.

## HANDOFF TO CODEX, 24 Nov evening (read this first; it replaces the older handover where they differ)

Nothing of mine runs, no pin is kept, no file of mine is uncommitted. Landed today, all inert (end hashes equal, seeds 1, 3, 8, both settings): 01909276 (rebuild asks the game first), e800af45 (rebuild: and repair: facts, closed by the learner's 9874e540, open at the blank restart), ad07d999 (repair asks first), 1ba6d1af (NightLine RoadOpen, RoadClear, LetIn, PutBack, LostPrice, LostWood; proved in two scenes only). Reported to design with their numbers.

### Job 1: walls that do not close a lane (step 1 half done, nothing changed in the scripts)
His words: "a wall was put but didn't close the whole lane so it is useless". Design's order: list every open dusk and dawn in the five records and why; then a test scene for each cause, then its fix, one cause per commit; a line planned whole from obstacle to obstacle on every live road, never left half done at dusk, a started one finished before a new one or a tower, a line that cannot close not started, every gap named, a gate is no gap; facts for the reward draft wall:open and walls:useless.
- Found, five records on seed 1 (Iterative 12, Blank none, 12, 24-12, 12 fewer inputs), every replay ended on its record's hash: the lane AS A WHOLE is nearly always closed: a way in that breaks nothing at 1 of 41 dusks (Blank 12 day 9) and 4 of 36 dawns (Blank 12 days 8 and 9, Blank 24-12 day 7, Iterative 12 day 9, all after the pieces of the line were lost that night). It is closed by one line, the map's own at (-2,-16) to (6,-16).
- The bot's OWN lines mostly close nothing: each line was checked alone (all other walls taken as absent). Lines ordered (-2,-32) to (6,-32), (-2,-26) to (6,-26), (-2,-30), (-2,-22) and so on often stand at dusk as 1 to 3 pieces of 8, for example (-2,-26) to (-1,-26), one piece, at 14 of 15 looks in Blank 24-12. Others are whole and still too short: (-2,-10) to (6,-10) and (-2,-8) to (6,-8) leave 4 to 26 tiles to a tree, building or rock at the low end and 32 at the high end. Whole lines that close alone: (-2,-30), (-2,-22), (-2,-36), (-2,-38), and the corner (18,-32) to (26,-24).
- Causes read in the code, not yet proved by a scene: (a) WallNeed (PlanBot.Needs.Fight.cs) lays a fixed 8 tile line centred on the road, whatever the lane's width; (b) the rules lay the pieces the pile pays and the hero reaches, skip the rest and still answer Ok (Sim.Placing.cs DoPlaceWall; which of the two skipped each piece is not told apart yet), and WallNeed takes Ok as the whole line and never goes back; (c) WallRoom and WallNeed then keep away from 6 m of any piece, so the stub blocks its own finishing; (d) ruins not restored by dusk (Blank 12 day 9). Hold, Ways and walls:road:closed read the traced road, which counts a stub on the road as a closed way.
- The west line (-22,6) to (-22,12) reads OPEN because only rift_b is live before night 10: it is for rift_a, not a fault.
- Not done: the gap widths per cause as one table, how long each line stayed open, separating pile from reach, every scene, every fix, the two facts.
- Tool: tmp/fight-guard/WallProbe.cs (untracked; put it in a pin's tools/headless and add `if (mode == "wall-probe") return WallProbe.Run(content, args);` beside the replay mode in Program.cs), wprun.sh plays the five records, outputs in tmp/fight-guard/wall-finds. Its open seconds are sampled every 5 s. Gap tile counts past a line's end are a straight line count and read 40 as "far".

### Job 2: repair switches table (not started)
He decided version 2 (no wall mended or put back at night); core makes the rule (rules 116, it was in core's uncommitted sim edits at 21:30: do not touch). Design still wants one table, no landing: Iterative 12 and Blank 12 (10 rounds, try 1), 48 seeds, both settings, newest scripts: today, version 1 (nothing mended within 5 s of a hit), version 2, version 3 (no rebuild or repair of buildings at night either): nights held 1 to 9, wall life mended and material spent a night, towers put back, seconds the base was exposed, night it falls. Waits for core to name the switches.

### Job 3: towers lost to archers (not started)
His words: "it is losing many towers because of the fire archer ... it is not using the arrow towers against them". Facts design read: arrow tower range 20 and 2x on archers, red archer 12.5 and shoots the ballista first (ballista range 10, 0.3x). To do: trace on the five records each tower destroyed by archers (night, kind, price), how many arrow towers could reach the archer when it began to shoot, fed or not, their focus, who they shot; name the cause (too few, badly placed, not fed, wrong focus); script answer per cause, scene first, one cause per commit; facts towers:at-risk and archers:covered (last in FactNames, closed until the restart: the learner must close them in masks.json and masks-reduced.json, its files); numbers for the reward draft (towers destroyed a night and their price, archers or other). "Spots that refuse archer fire" stays refused. NightStats already counts TowersLostToArchers (Tournament.cs, which holds Codex's own uncommitted edits: do not commit that file).

### Job 4: sectors (design only, do not start before core's two rules are in)
Answer to design's question: no, a search for sector or grid in tools/headless/PlanBot*.cs and SenseRules.cs found none (only the income safe grid). Design's plan: each live rift's way cut by the wall lines (before the first wall, between, inside), worst and second sector; facts per slot: towers lost (price, tonight and last night), archers and their damage, arrow damage fed before their first shot, wall life, share of the road closed; choice need:arrow-cover for a slot, placed on a supply line by the script. What to drop to keep the facts few, my view: last night's price and wall life, share closed (walls:road:closed and wall:open say it), keep per slot: price lost tonight, archers' damage still uncovered (one number instead of two), and the cover choice's own spots.

### How to run the guards
- Iterative 12 = tools/concept-learner/guard/brain-night8-passed.json (--hidden 12). Blank 12, 10 rounds, try 1 = draw 0, kept rounds in tools/concept-learner/out/brains/12-d0; `python3 brains.py load 12 0 10 out/proof-shape-12-d0.json <out file>` in tools/concept-learner makes the weights file (check round 10 is there). Same flags: --stage 4 --camp-cap 0 --hidden 12.
- Pin both sides from the newest commit (pin.sh <names>, says its id), copy the weights to the pin's tools/concept-learner/out/<name>.json, then the light eval chunk as in tmp/fight-guard/s6.sh, `--seeds 1-48` cut in batches of 4 (a light run stops after 300 s), --hero extra and fight, --nights 9, --record no. Compare with d10.py (each different game once). Required: nights held not lower, print the share of dusks with a closed road before and after. Inert change: hash.sh "1 3 8" <pins>.
- Scene first (pintest.sh <pin> --only <name>), the whole bot tests, then land.sh with explicit files. After the read, delete the pin (disk 7.7 GB free at 21:15). Never Tournament.cs. Rules in this file above stay in force.
- Core, 24 Nov evening: rules 116 is in, 50c314e5 (no wall mended or put back at night, refused with night_walls; dusk counts as day; limits.json "wallsMendAtNight": true turns it off, which is job 2's before and after). AskFirst reads the refusal through Check and asks again each time (it remembers only reach and price). The five records and every end hash above are from before it. Core's wall target rule comes next.
- Core, 24 Nov evening: rules 117 is in, 7da4361f (a wall is a target only in the monster's own way; every kind takes an open way, a hole its body fits or a way round up to 30 tiles longer, before it breaks a wall; a line with open ends and a short way round is walked round). So a wall that does not close the lane now holds nobody: job 1 matters more, and the fight scenes may read differently. Core asks for Iterative 12 on 48 seeds, which nights moved: not run by fight, the job is with design and Codex.
