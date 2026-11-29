# feed-the-towers-core: state, 26 Nov

Files: sim/ (the rules: sim/Core has no game words, sim/Game is this game, sim/View is the picture) and sim-tests/. Commit only these, by path.

## How to work here

- Tests: `make sim-test` (the whole suite, about two minutes), `make sim-test ARGS='--filter "FullyQualifiedName~Name"'` for a set, `make sim-on-live-content` on the live content. They hold the build lock: never a bare `dotnet test`.
- Safety net: `make sim-test ARGS='--filter "Suite=Regression"'` (60 tests). A golden file that changes is a behaviour change: write it again on purpose with `HT_NET_WRITE=1 make sim-test ARGS='--filter "..."'` and read `git diff -- sim-tests/fixtures`. Adding any public constant (a rules level, a reason word) changes surface-constants.txt: rerun the net before committing.
- A new rules level: add `RulesX = N` to the list in sim/Core/World.RulesLevels.cs (a game layer rule goes in sim/Game/GameRules.cs with its number in the same sequence) and move `RulesNow` up. Gate the new behaviour on `Rules >= RulesX`; a test shows before (`Rules = RulesX - 1`) and after. Goldens: the level line in range-roles-baseline.txt and surface-constants.txt always move; anything else moving must be read.
- B16 (lines of rules code without `#nullable enable`) must not rise: new code goes in a new nullable partial file; edits to old files keep their line count. To lower the ceiling after a commit: `git checkout HEAD -- docs/architecture-target-counts.json`, then `python3 -I docs/tools/architecture/target_suite.py --record B16`, commit that file alone.
- B9: no game words in sim/Core, comments included (VocabularyTests lists them: hero, hearthfire, rift, dusk...).

## Landed 29 Nov night: mines beside ore and coal, 0/16, camp tree count, rules 160 and 161 (a8a842d8)

- Rules 161 (World.NodeBody.cs): a node holds only the tiles within 1.2 m of its centre, the size the drawing gives a boulder (WorldGame.Nodes.cs clamps the boulder to radius 1.2). The abbey's ores have radius 2.5, so a ring of tiles round them looked free and was refused "on_node". The radius still sets reach. If the drawing's clamp changes, change NodeBodyRadius with it (world could read the constant). NodeBodyTests.
- Rules 160 (World.WorkedKind.cs): a beside gatherer never had Building.NodeKind written; WorkedKind reads its held node's kind. CountOf (the cap, maxByLevelOn) uses it: the 0/16 bug. WorkedKindTests.
- Camp light and placing advice count every tree of the kind in reach, bare or not (World.TreesStanding.cs, NodesStandingFor); no rules gate, display only. Refusals still need a tree with wood. CampLightRegrowTests; BuildingLightTests and GuidedStartTests now take trees away (slots.Free) instead of baring them.
- Level 159 is core2's (RulesSoldiersBlock, uncommitted at the time); RulesNow was set to 161 and surface-constants.txt was committed without the 159 line, so core2's commit writes that golden again.
- Handed to the lead unfinished (his call): the burn (sim/Game/Tutorial.DawnBurns.cs, Tutorial.cs line 138, Sim.cs line 147 "World.DawnBurns = Guided && tutorial.DawnBurns", TutorialDawnBurnsTests green and red with the Sim.cs line broken; still needs "dawnBurns": false in the hero game's "rules" in content/tutorial.json and the tables goldens rewritten, as Guided[i].DawnBurns appears there); FTT-510 nothing-on-rocks (not started; belts refuse only Grid.tree, the rock tiles need the same, see World.BeltLaying.cs, Forks.cs, Elevator.cs, MoveGroup.cs, Routing.cs; buildings: NodeInTheWay in World.PlaceCheck.cs skips own-kind and bare trees); the camp rate measure (probe in tmp/parked-tutorial-hero-kill/ZzProbeCampRateTests.cs, its belt route failed so it made 1 item; needs a store or a belt to the fire).
- Admin spawns (DebugSpawnEnemyAt) are spared by daylight (Spawner.cs: doomed = tag < 0); a test of the light burn must spawn through AddSpawnGroups with a positive tag.

## Landed 29 Nov: FTT-499 router-step-pops, rules 158 (269275d2)

- Two causes, both in the rules. (1) A router's lead item left with its leftover step (StepMerges leadOver) and the out belt stepped it a whole step again in step 3 of the same tick: 0.25 m in a tick, twice belt speed, at every junction and overflow. Now GiveOut(.., carried: true) places it one step back (World.CarriedStep, sim/Core/World.Glide.cs; AppendItem takes a floor) so the belt step lands it exactly on its leftover, and CanAppend asks World.CarriedSpacing (spacing less that step plus the leftover): without that a router passed 219 of 240 items a minute, because the old double step had hidden a spacing check made before the belt's step (the old items sat closer than the spacing). (2) A machine with no belt let its handover wait run out, so a belt laid later took the made things at once at its edge (the mine's first item, 1.69 m): World.KeepWaiting (World.Handover.cs, called from HoldMade every tick) keeps their timer fresh while the building has no way out, so HandoverTo gives the tile and the wait starts when the belt is laid.
- Tests: RouterGlideTests (lone item, junction and overflow, at most the belt step per tick; the 157 case hops 1.5 steps or more), HandoverFirstHoldTests (157 goes out at once, 158 slides for the handover time). Goldens moved on purpose: level lines, abbey, guided-stone (one item fewer in 200 ticks), guided-wood, abbey seed 7.
- The probe that found it (a copy of BeltStepTests' busy base, measuring each item's place against the nearest item of its kind a tick before, per building) is parked as tmp/parked-tutorial-hero-kill/ZzProbeRouterGapTests.cs.txt. The belt appears-at-a-building cases it also listed (lumber camp items 1.7 to 2.6 m from any older item) are the handover slide, not a rules step.
- Unity needs a sim sync at 269275d2; nothing to repoint. The card's last check (beltwatch and minemachine, 0 jumps on screen) is shift-audit's batch. World's step check matches each drawn item to the NEAREST item of the frame before, so a router can still read a mismatch there that is not a real jump.
- tutorial-hero-kill (released unfinished): the two archers are map units in content/maps/guided-hero.json; plan was a step word "holdUnits" read in sim/Game/Tutorial.cs and applied each tick to every unit but the hero (holdFire), set on the bow and clump steps; the held test stayed red (the runner still lost life from something else, not found). Code is in tmp/parked-tutorial-hero-kill.

## Landed 26 Nov evening: rules 134 to 138 (all synced into Unity, all in review)

- Rules 134, lightning-rework (bcb89c9c, content 439495e3): World.Stun is the one way in for every stun and never holds a great enemy. A tower row's "interceptsShots" {projectiles, waitSeconds} zaps an enemy shot in the air, apart from its reload (a stone crosses the reach in half a second), event ShotZapped 91. World.SpendCharge is the one reader for a tower's charge. LightningReworkTests.
- FTT-251 belt ladder (in bcb89c9c): Catalog BuildingRow.AddSteps (Catalog.Steps.cs), one reader for a building's and the belt's steps.
- Rules 135, drummer-front (a29cd057): the pack faces the drummer's road when its heading is more than 60 degrees off it (DrumRoad, 4 cells down the road field); a shield level with the drummer leans at most about 34 degrees off its own road. The night 10 jam was the shields turning across the cliff corner (found by switching parts off with a probe). DrumRoadTests, NightTenCrowdTests.
- Rules 136, shock-snapshot (d8e86388): Effects.Shocked 16 while a lightning stun runs, World.ShockItem(id) and Movers.ShockItem the ammo item (-1 none), ShotKind.Item set from content (NotSaved). SoundRow.FadeOutSeconds. ShockTests.
- catapult-no-crack (bca82fc2 content, 0a2f2a63 bot tests): two bot tests in tools/headless/BotTests.Fight.cs leaned on the crack. When a content word goes, run make bots-test too.
- Rules 137, filter-blocks (9802f38a, its message says FTT-280 by mistake, card FTT-259): a filter whose aside lane is full holds its item; with no aside belt at all it still passes straight (his call if that should block too). GateFilterTests. His run replayed with a scratch probe (scratchpad, not in the repo).
- Rules 138, repair-instant-at-day (8fd1ad5a): World.DawnFinishes in World.Sites.cs, a night Mend site or rebuilt frame finishes on the first day tick. NightRepairTests.
- FTT-266 menu test (8f46d814): strips the map's menu words itself.
- Lessons: check the card key with `board hollowtide cards` before a commit message. `git commit --amend --only -F <file>` rewords without taking others' staged files. Commit with explicit paths: other sessions leave files staged. One commit per area (rules, content, docs, tools/headless).
- Next for core: done (FTT-281, FTT-273 below).

## Landed 26 Nov night: FTT-281 ballista bolts, FTT-273 rules 139 summons by life

- FTT-281 (13a5ed9d, test only): the ballista never fired in the arrowfire and arrowstun scenes because the scene stood it south of the fire; the monster stops on the north face, 13 m off, the ballista reaches 10. BallistaArrowSceneTests. The scene fix (ballista to (6, 6) in Parade.cs ArrowFlightScene) is world's.
- Rules 139, summons by life (30244b00, content e3dc30dd): sim/Core/World.SummonAtLife.cs, EnemyKind.SummonAtLife.cs, sim/Game/Content.SummonAtLife.cs. Row words "summonsAtLife" (steps {"lifeBelow", "summons"}, highest first, flattened into Summons plus SummonAtLife per entry, summonNext is the index) and "summonsWhenIdle" ({"everySeconds", "summons"}, the whole list while BlowReady is false: no windup, not at its target with its blow ready). A full store holds the call to the next tick. A row with both the clock and the life list is a load error. Save generation 39 (EnemyKind fields, EnemyStore.idleSummonIn).
- Bodies from 139: every monster but a boss, flyers too (LeavesBody); a boss row with "raisable": true too. Nothing is raisable in content yet: his "(horns can be)" is not understood, question with the lead.
- One reader of a summons list (GameContent.ReadSummonList) and one scaling of a called one (World.ScaleCalled). content/summons.py reads all three lists for the Python tools.
- Goldens moved: two play hashes (range, abbey seed 7) only from flyer bodies, proved by switching the body rule back.
- B9 counts game words in trailing comments of sim/Core ("boss" in a // comment tripped it); /// lines are fine.
- Left: abbey night 9 necromancer hpScale 0.1 to 0.5 is in content/maps/abbey-waves-design.json (map's, through the maker). counters.json and counters-page.json were already stale from the lightning work (content/check.py says so; map runs content/counters.py). Unity needs a sim sync at 30244b00 or later; an older synced copy ignores the new words (no summons) without crashing.

## 26 Nov late: necro-live-tests, 22 live content reds after rules 139 (tests only)

- Cause: the tests wrote the old clock words ("summons", "summonEverySeconds") onto the live necromancer row, which since e3dc30dd calls by life ("summonsAtLife", "summonsWhenIdle"); a row with both is a load error. The raise tests also counted the idle runners, and AdminTests' necromancer at a tenth of its life called its three life steps at once.
- One helper pair in G (GameTests.cs): G.NoSummons(row) takes every call word off, G.ClockSummons(row, list, every) writes a clock list of the test's own. EnemySkillTests.ClockCalls is the frozen content's list. A test of a summoner that is not about summoning calls G.NoSummons.
- SummonAtLifeTests write their own rows (ember_drake at half): the lead's 60c2a78b (bone_dragon at half, his words) does not touch them.

## 26 Nov late: FTT-286 rules 140, a junction at a storehouse door (b7eee5b5)

- Cause: from rules 123 a storehouse with storeMax gives on every side (GivesFreely and TakesOn). A junction touching it: JunctionBounces said "the taker gives there", so the junction never gave into it, while the store linked into the junction. Every item stopped at the door.
- sim/Core/World.StoreDoor.cs: TakesAndGivesFreely, JunctionFeedsDoor (hooked at the end of JunctionBounces, World.Tiles.cs), DoorKeepsFromJunction (hooked in the building links, World.Links.cs). By property, no kind name: any building that takes on that side and gives with no fixed side.
- StoreJunctionTests (storehouse, sawmill, combiner, tower; 139 case; the store still gives onto its own belt). Unity needs a sim sync at b7eee5b5; nothing to repoint.
- Not mine, seen on the way: NightTenCrowdTests.Before_rules_133 is red on live content at a3fbbdc3 (no throw), from a content change; lead told.

## 26 Nov late: FTT-293 wall-gap-cells (c04433ad, read only)

- World.WallGaps() (sim/Core/World.WallGaps.cs): two wall ends one step apart on the corner grid (east, north, north east, south east from each end), each wall running away from the other, open ground under the gap (both tiles of an edge gap with no cliff between; the crossed tile of a corner gap; Grid.Solid or a blocker fills it). Mirrors Grid.WallBetween: a step is stopped only by a wall on an edge it touches. Cached on structureVersion; WallGapSearches counts the searches.
- RenderSnapshot.WallGapCount, WallGapX, WallGapY (middle of the gap, sim metres, MaxWallGaps 256), filled in FillWalls through SnapshotFiller.WallGaps.cs. RenderSnapshot is partial now.
- Not covered on purpose: a gap two or more tiles wide (an opening he can see), a gap against a cliff or the map edge (one wall end only).
- Unity needs a sim sync at c04433ad for world's FTT-292; nothing to repoint.

## 26 Nov late: FTT-297 speed half, rules 141 (89d72b3f)

- An upgrade step's "rateScale" now speeds up makers and gatherers: World.MakerSpeed(b, k) and World.GatherSpeed(b, k) in sim/Core/World.StepWork.cs are the one reader for the work (World.Belts.cs) and the card figures (State.Rated, State.Rates). StepWorkTests. No live maker or gatherer step writes a rateScale yet.
- Footprint 2 by 1 moved to card refiner-footprint-2x1. Scope measured: 32 reads of the square b.Half in sim (19 files: MoveGroup, Structures, ForkChain, World, Combat, Belts, Bosses, Tiles, Sockets, Links, EnemyTargets, Routing, Lights, Sim.Hero, Sim, Sim.Orders, Bot.Relocate, State, SnapshotFiller) and 70 in unity/. Plan: one footprint reader (the tile rectangle of a building from its kind's width, depth and rotation) that every one of those calls, then the row words.

## 26 Nov late: FTT-302 refiner-footprint-2x1, buildings 2 by 1 (e1b25b69, no rules level)

- A building row may say "depth" beside "tiles" (BuildingKind.Depth, 0 means the width; Catalog DepthTiles). At rotation 0 the depth runs north to south, so the out side (south) is a short end; R turns it a quarter clockwise.
- sim/Core/World.Footprint.cs is the one reader of the ground a building covers: FootHalf (half along x and y, from the kind and the turn), FootMin and FootMax, FootTiles, FootSpan, InFoot, InsideFoot, FootGap, FootNearest, FootRadius (the larger half, for circles), FootHalfTo (the half across one side). Never read Building.Half for where a building stands; it is only the kind's width half now. Building.Min and Max are gone. RectGap and ClosestOnRect are instance methods now.
- Placing, moving (one and a group), the slope price, the belts under it, the blockers and the ghost's warnings take the turn (optional rotation parameters, 0 by default). Sim.SnapBuilding(p, kind, rotation) snaps each axis by its own tile count.
- World.cs goalHalf stays square on purpose: the goal is the hearthfire, a square. ForkChain's SideNearest reads a junction's Half: junctions are 1 by 1.
- Snapshot: BuildingTilesX, BuildingTilesY (RenderSnapshot.Footprint.cs). Unity lines that still read BuildingHalf (world's to repoint): World/Core/BuildingRenderer.cs 385 and 390, World/Core/BuildingLights.cs 73, World/Game/WorldGame.BeltHubs.cs 102, World/Game/FeelHooks.cs 262 and 532 (then TowerRacks 49, StoreLooks 106, WorkLayer 141 and 281 through FeelHooks.BuildingHalf), World/Game/PropLayer.cs 251, World/Game/GuideMarks.cs 56, World/Feel/MakerPass.cs 131; the placing ghost reads Catalog Tiles (Bridge/UiGameBridge.Catalog.cs), now also DepthTiles.
- Proof: FootprintTests, 10 of 22 red on the old rules, all green; the safety net only gained the depth (0) and the two snapshot fields. Live content: MountainMapTests sealed pass, StoreJunctionTests arrow_tower and DomeTests runners shelter are red on the commit before too (content's).
- Also NightTenCrowdTests' rules 132 case reads sim-tests/fixtures/night10-abbey-map.json (FTT-285).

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

## Landed 25 Nov: every balance number into its row (card numbers-in-rows)

- The numbers sim/ typed (flight speeds, pierce, rock floor, chain jump, shot heights, camp few trees, repair share, maker caps, belt hp, fire touch, belt burn, corpse time, dive reach and sight, escort wait, pile rows and climb retry, siege and dome shares, day trickle, spawn batch, night cap and the knobs, dusk, after last night growth, hearthfire heals, hero recall and reaches, repair wait, breaker sight, roamers, first day camps) are on their rows with the value they had. sim/Game/Content.Need.cs reads them: a kind that needs one and lacks it is a load error naming row and field (Need, NeedInt, NeedLen). No kind name left in the reader (fewNodes was "lumber_camp"). A big walker tramples by its row's "tramples", not its size.
- Load errors added: storeMax below shotsPerItem; a gate whose hp differs from its wall's.
- content/fill_moved_fields.py writes the fields into any content folder, as text (layouts kept). Run it on a content copy from before 25 Nov (an export, a frozen fixture) before loading it with these rules.
- Check B17 (docs/tools/architecture/target_suite.py): typed row defaults in sim/Game/Content*.cs, must not rise (140 after this job, 176 before).
- Camps: one number, limits.json firstDayCamps 4 (checklist, early_camps advice, words; words_audit ties the sentence to it). The advice now fires under 4 camps, not 3.
- Unity line to repoint at the next sim sync: unity/Assets/Hollowtide/World/Game/FeelHooks.cs:518 RenderSnapshot.CorpseLifetime is now an instance field (s.CorpseLifetime).
- Left on purpose (no balance number): the dry tower report (warning event), engine store caps, MeleeRange and UnitMeleeRange (melee or shooter, a classification), the old gathering by day (GatherRadius, GatherShareOfDay: rules below 12 only), camps ignoring the mine speed tech (a rule, no number). Core field initialisers that hand built test tables use (belt spacing and hp, trap and tier numbers) and the other 140 typed defaults are for the next jobs; B17 holds them.

## Landed 25 Nov evening: card two-faults, fault 1 (39211415)

- His 18:23 game: every building card threw (State.Boosts) and a belt order threw (World.LineBlockers) after night 8 was tried again. Cause: a restore builds objects without field initializers, so [NotSaved] scratch lists made by an initializer stayed null (five of them: State.cardBoosts, World.blockerCells, World.stuck, TutorialView.Spots, TutorialView.DemoLine).
- Shared fix in Snapshot.Reader.ReadFields: a [NotSaved] field (delegates excepted) takes the value of the object it replaces. Initializers on [NotSaved] fields are safe again (the remark on NotSavedAttribute says so).
- The check: RestoredScratchTests walks a restored game beside a new one and fails on any [NotSaved] field the new game fills and the restored one leaves null. Safety net unchanged; whole suite green.
- Unity needs the rules synced at 39211415 to get it into his game (no Unity line to repoint).

## Landed 25 Nov night: numbers-in-rows leftovers (ea1e3782, b6f066fd)

- BallistaPierceTests: the test was wrong, not the row. The live ballista has no pierceCount or pierceAir (it pierces nothing since 23 Nov), so it needs no reach; the test switches pierce on and now writes pierceReachTiles 4 and pierceWidthTiles 0.75 with it. fill_moved_fields wrote nothing because it fills reach only on a feed that pierces. No shipped content is refused.
- Fire heal by day: one home, each level of the hearthfire row ("healPerSecondByDay", a level without it is a load error). GameContent.HearthfireHealPerSecondByDay is gone (Unity bridge copy follows at the next sim sync, no Unity line uses it). check.py asks it per level and refuses it on the building (landed inside map's ba6db7f0). fill_moved_fields gives an old level the building's value.
- tools/headless/StyleBase.cs still names arrow_bundle (a refused gift, a map nobody reads): harmless, left. his-game.json has none.
- Live content run: ballista and fire green; GolemCutTests and BuildingMatrixTests (volley wood never hurts a husk) were red on map's uncommitted armour content, which the armour floor (BRIEF-upgrades section 5) answers.

## Landed 25 Nov night: BRIEF-upgrades 1a, 1b, 5 (rules 119 to 121)

- Rules 119 (5d7e3229), tier stock: a tier's "stockScale" times the plain tower's storeMax, each step against the plain tower, rounded down; absent keeps it. World.StoreOf (sim/Core/World.TierStock.cs) is the one reader: belt Accepts, the full test, the light, the card's ammo lines, the debug fill, a prebuilt's fill share. A step whose store is under shotsPerItem is a load error (Content.Need.cs CheckTierStock). Damage, rate, range, life were already per tier (damageScale, rateScale, rangeScale, hp or hpScale). TierStockTests.
- Rules 120 (a5a33cb4 then b6a3fa81), armour floor: World.AfterArmor (sim/Core/World.ArmorFloor.cs), one armour step for the real hit and both expected hits. limits.json "armorLeavesAtLeast" (Need); a cut hit does at least that, never more than before armour; immune, shield, dome still 0. Frozen contents carry 0 (the old rule). ArmorFloorTests.
- Rules 121 (b87c0272), mine cap by node: a row's "maxByLevelOn" (node kind names; unknown is a load error) makes maxByLevel count only buildings working those kinds; the placement is checked once its node is known (Sim.Placing.cs). The mine row: [4, 4, 8] on quarry. Iron opens at level 3. StoneMineCapTests.
- Save generation 30 is shared with fight's FinishesBlow (TowerTier.StockScale, BuildingKind.MaxByLevelOn, GameContent.ArmorLeavesAtLeast).
- Tests that typed what content says now read it (47e775e2): ring 0 buildings, the braced tower's refund. GolemCutTests sets its golem's armour 0.
- Unity: nothing to repoint (the bridge copy follows at the next sim sync; GameContent.HearthfireHealPerSecondByDay is gone there too).
- Live content run after map's b940dc08: 1301 green.

## Landed 25 Nov night: notes only

- docs/why/Depot.md (the depot: the retired sawmill's pass through made a row word "passesThrough", one kind until empty, a tier's absolute "hopperMax" 60, 100, 150, 250) and docs/why/BeltTiers.md (the belt row takes the tiers ladder, BeltPiece a step byte, the walls' drag upgrade extended; per piece speed already exists). Both wait for shift-audit's yes, after the playable build. No code.
- A1 answers (mine speed by node kind exists, what a tier scales, quarter prices per tile work) at the end of docs/briefs/BRIEF-next-build.md.

## Landed 26 Nov: FTT-244 a tower loaded with a chosen arrow (e59761ca, message says FTT-243 by mistake)

- No new command: DebugKeepHoppers(item) already does it. ArrowLoadTests (live content) proves fire and stun arrows from the arrow tower, ballista mast and volley tower; the last two fly one model for every arrow, so check the ammo.

## Landed 26 Nov: FTT-242 night 10 before-133 case pinned (11a8f62f)

- NightTenCrowdTests' old-rules case plays sim-tests/fixtures/night10-abbey-wave.json (abbey night 10 as of d61eb408) over the live content and checks the throw says "stuck watch:". The rules-133 case still reads the live night.

## Landed 26 Nov: FTT-237 Codex review of build 10, four rule fixes (06d0b9c7, synced)

- Under the rules that brought them (133, 131). World.GoesThrough (World.Towers.cs) is the one hurtOnlyBy question for DamageEnemy and the sword's stagger. World.DrumScale (World.EnemyAttacks.cs) is the drum's blow scale for EnemyDamage and WallHit (WallHit now internal for tests). Formation leaves a charge and its back off alone (chargeLeft, backLeft). UpgradeBeltRun: only plain tiles seed the run's lowest step.
- Gotcha: live content reds (NightTen before 133, EconomyDrift hits) came from another session's uncommitted content; live_content_test.sh at the commit before yours on the same tree proves a red is not yours.

## Landed 26 Nov: FTT-211 rules 133, the new monsters (b2447612, 925ec1fe, a6ec1ff1, synced)

- Fields in sim/Core/EnemyKind.NewMonsters.cs (Tables.cs EnemyKind is partial now), read in sim/Game/Content.NewMonsters.cs, save generation 36. Tests: NewMonstersTests (each writes its row on a runner copy).
- Wraith: "hurtOnlyBy" (damage kinds). World.Mult and DamageEnemy give 0 for any other kind, event PassedThrough 87; towers do not aim (CanHurt). Walking through walls is the old "ethereal".
- Hoard rat: "targets": "stocks" (EnemyTarget.Stocks 9, World.StocksFirst in World.NewMonsters.cs: store stock, makers holding items, gatherers holding items, any maker, any gatherer), "eats" itemsPerBlow (World.Eats, called in AttackBuilding; a store's stock leaves the pile through StoreMove). Events StockEaten 88, RaidHeading 89 (from PickDestination, which now takes events).
- War drummer: "drum" block, sim/Core/World.Drum.cs. Packs worked out once a tick (DrumsNow, [NotSaved] scratch, struct array: a class there needs a why note), read by WalkSpeed (DrumPace), EnemyDamage (DrumHit), MoveEnemy (Formation). Pack = in reach on the drummer's floor (Reaches Floor). DrumBeat 90.
- Gotchas: old rules files must keep their line count (B16), so hooks are appended on existing lines. "drifting" trips VocabularyTests (rift). A flat DistSq radius check in a new function rises T5: go through Reaches. The frozen test content's storehouse has no storeMax: write it on the test row.

## Landed 26 Nov: FTT-234 belt step in the snapshot (d8715948, synced)

- RenderSnapshot.BeltTier (byte per tile, same index as BeltId), filled in SnapshotFiller's every-tick belt loop beside BeltGrey, not in the shape-version block (a step changes no shape). BeltTierTests.The_snapshot_carries_each_tiles_step_every_fill. Goldens: only the new field.
- Sim-synced to d8715948 (the Bridge/Sim copy is not tracked by git); compile-check green. World (FTT-222) and screens (FTT-221) can read it.

## Landed 26 Nov: FTT-231 rules 132, summons coefficients (ea7febcd, ef36fb85, 9b9a6b68, ad5be932)

- A summons entry is a plain name or {"enemy", "life", "damage", "speed"}, all three written (Need; B17 refused J.F(row, "life", 1f), so "missing means 1" from the packet became "write 1"). EnemyKind.SummonLife, SummonDamage, SummonSpeed beside Summons; EnemyKind.SummonScale reads them (null or short: 1).
- World.ScaleSummons (World.Dead.cs, from 132): life times hp and maxHp, damage times strength (every enemy hit goes through EnemyDamage or WallHit, both read strength), speed into the new EnemyStore.pace (save generation 35; 0 from an old save reads as 1).
- World.WalkSpeed(s) (World.Roamers.cs) is the one walking pace: row speed times FormMul(s, 0) times slow times pace. It replaced six copies (Combat x2, Pace, EnemyAttacks, Pile, Towers). Charge runs, the unstick walk, Throw and Lanes still read k.Speed (not walking pace): a speed coefficient does not change an ox charge.
- Python: content/summons.py is the one reader (names, entries, problems); check.py, audit.py, cast.py, tools/concept-learner/reward_draft.py use it. Why note docs/why/summons.md approved by shift-audit.
- Unity: the content's object entries crash an older synced rules copy at load: sim-sync to ea7febcd or later before the content reaches the game. Nothing to repoint.
- content/cast.json was stale against today's waves; regenerating it changes 10 lines (not committed, map's file).

## Landed 26 Nov: FTT-092 meteor-nerf (586761d8, d3c96b8c)

- Cause of the one shot in his night 9 (abbey): night 9 is the blood moon there ("moons": blood [9]); limits.json bloodMoon damage 1.5 multiplies every enemy hit (World.EnemyDamage, FormMul), so 300 landed as 450 on a stone tower of 400 (200 x 1.25 plank x 1.6 stone). Not a double hit: the projectile path hurts the struck building once and EnemySplash leaves it out; WideHit is only on the no projectile path.
- Necromancer damage 150 (content). A stone tower now takes 225 under the blood moon, 150 on a plain night.
- Guard: NecroMeteorTests.A_full_life_stone_tower_stands_after_one_meteor_under_the_strongest_moon. It reads the row and enemyForms from the content it runs on (G.Content strips enemyForms: put them back from G.RealContent when a test is about moons) and checks one meteor is exactly one hit. Red at 300, green at 150 on live content. The frozen content's arrow tower has no stone step: the test takes the first tower row that has one.

## Landed 26 Nov: FTT-077 depot, the storehouse holds its own stock (rules 123)

- Note docs/why/Depot.md (approved by shift-audit, with its "as built" line). Code: sim/Core/World.StoreStock.cs. Tests: sim-tests/Game/StoreStockTests.cs (12).
- The pile (World.pile) is still the total; the fire's share is pile less every store's stock (World.FireShare), nothing stored apart. AddToPile stays the one door of the pile: a spend first calls DrainStores, which takes what the fire's share lacks from the stores in slot order. StoreMove is the one door of a store's stock (stock and pile move together). A store with a row "storeMax" (only kind "storehouse" may write it) holds one kind (StoreKindOf: the item it holds, no separate field, so nothing new to save) up to its last step's "storeMax" (StoreMaxOf), and gives out on any belt drawn out of it at "itemsPerSecond" (StepGiveOut, shared with the unloader through StepGivers). Without "storeMax" (the fire, the outpost) a store takes everything into the pile as before: his call, no fire cap.
- A store wrecked by monsters or removed without refund loses its stock (EmptyStore keep false); taken down by hand its stock stays in the pile, at the fire.
- Save generation 31: BuildingKind.StoreMax, TowerTier.StoreMax.
- Test helper G.EndlessSink (inside G.Content): the belt scenes keep the storehouse as their endless 4 tile sink. Four belt tests went red on the live row without it (the store backed up). A test of the new store writes its own row (StoreStockTests.Content).
- The night retry's restore (Sim.ResumeState of SaveState) is the save test to use with state fed by World.Insert; Sim.Resume replays commands and a direct Insert is not a command.
- Unity: a store with storeMax now gives out (GivesOutput, OutSidesFor), so the ghost arrows and the belt drawing from a storehouse follow at the next sim sync. Nothing to repoint.
- Content row landed (7d71829e): 60, plank 100 (model storehouse_open_plank), stone 150, iron 250, 2 by 2, 30 wood and 8 planks. Icons by shift-audit (af96ddcd); map dropped check.py's FOOTPRINTS table (edfc6479), the tiles side lives only in the row. Live content run green (1322).

## Landed 26 Nov: FTT-106 blast-height, one height reach for every hit (rules 124)

- sim/Core/World.Reaches.cs is the one door (why note docs/why/Reaches.md, approved). Reaches(from, to, way): Floor (Joined, or up to a row's reach up), Fall (own ground or lower: meteor splash, thrown landing), Flight (arc over ground and rock), Sight (the tower's look), Free. Overloads: Reaches(EnemyKind, from, to, way) for an enemy's blow or arrow, Reaches(from, enemySlot, way, fromMetres, projectile) for ours, Reaches(building, slot) the look, Reaches(building, slot, reach) the full tower pick. Joined, MeleeReaches, OurBlowReaches, ShotClear, FlightClear, OurFlightClear, InSight live only there (33d25ea4); calling them from another file will be a goal 0 count (Grid.Joined, the tile rule, is not one of them).
- ThingsAround(at, radius, way, what) gives a kept list in one fixed order: walls, buildings, belts, forks, traps, units, each in slot order. Its measures are lenient (a belt by its line OR its middle) so every old caller finds its exact old set; callers keep their own measure (blast and crush: belt line; meteor fire and flame: belt middle). The height filter applies from rules 124 only.
- Fixed from 124 (de1fe222): crush, exploder blast, meteor splash and fire, thrown landing, dragon flame (FlameFindsSomething too), pyromancer cone, ox unit throw, ox charge on a building (checked by the building's centre, also at the hit), lightning tower's dome-holder pick (and its high ground reach), fire arrow at a trap. A shelled wall's splash lands on the shooter's face (WallFace). Row field breathReachUpMetres (bone_dragon 6 in live content, map 9aa98da9). Live content: shotFlights arc 0/0, rock 0.5/10; test Every_tower_shot_of_the_content_has_its_flight_row (a test, not a load error: old record contents must load).
- Proof an old level is unchanged: replay the night 8 record on its own content: git archive 71c5b356 content into a scratch folder, run content/fill_moved_fields.py on it, add the live "rocks" block, then REPLAY_PROFILE=1 with-lock dotnet run tools/headless -- replay <record>/log.txt --content <copy>. End hash 8d4ff2c882a8acc8 before and after; 0.136 vs 0.139 ms a tick. Night bench at 124: avg 0.598 vs 0.589 ms.
- Left: lightning chain jumping floors, dome cover, hero aura, hero chop and loot, junk throw, repair tower, LeastGuarded (the review's harmless ones). Bots: PlanBot.HeroFight.cs:18 still calls World.Joined (lead told). Unity needs a sim sync at 33d25ea4; nothing to repoint.

## Landed 26 Nov: FTT-172 unloader card rate (fe8b3379)

- The card's rated figure (State.Rated) now reads World.GiveRateScale, the one reader of a giving building's pace (step rateScale from rules 125, 1 before), the same as StepGiveOut. Test: UnloaderRateTests card test.
- Two different rate scales, do not mix them: b.RateScale is the hero's aura boost (Sim.Hero sets it each tick); TowerRateScale(b) is the upgrade step. The tower line in State.Rated reads only b.RateScale, not the step, so a stepped tower's rated shots a minute may also be low on its card (not checked, not this card).

## Landed 26 Nov: FTT-220 rules 131, belt tiers (d1ec5174, e4dcac8a; why note af777480)

- The belt row's "tiers" go through ReadTiers; each belt tier must say "burnScale" (Need, B17 refuses a typed default). BeltPiece.Tier is the step; a struct in an array takes no SaveAdded (old saves refused). World.BeltTiers.cs holds the step rules, LightBelt and IgniteBelts; World.OneStep.cs holds the step verdict walls and belts share.
- Commands: UpgradeBuilding(belt tile id) steps one tile; UpgradeBeltRun(id) steps the run to its lowest step plus one. Price per tile through PayTiles with the price passed in (fractions kept); every step refunded when a tile comes up. State.BeltTiles gives Tier.
- Not done: the drag-over upgrade (as walls), and the content row: the thing check wants icons for the stone and iron steps (make icons is a Unity run), so the row (values on the card) waits for them.

## Landed 26 Nov: FTT-206 rules 130, buildings on ramps again for stone (4f7e9381)

- His decision of 20 Nov is back: a building over a tile that leans is placed and pays the stone slope extra (slope_needs_stone_2 before stone). Rules 127 to 129 refused it (a misreading of his words on the cliff faces). World.PaysSlope says who pays (92 to 126 any ramp tile; 127 to 129 none; 130 a leaning tile, never a belt piece) and World.SlopeRefuses holds the old refusal, 127 to 129 only. A level ramp-top tile (rules 129) is plain ground, free. "cliff" (astride a cliff edge) is refused at every level.
- Tests: RampBuildTests play RulesNow; SlopeRefuseTests play 129 for the refusal and add the cliff check on every map.

## Landed 26 Nov: FTT-204 WallBlow at dusk and on the dawn tick (5d4f55ad, 71332ee1)

- Sim.HandOverToWorld is the one place the calendar hands values to the world (SpawnStrength, WallsShut, MoonComing). It runs before World.Step and again after CalendarAfterStep, so State.Refresh on a tick that brought dawn or dusk sees the new day. MoonComing is now "the moon WallBlow speaks of": MoonTonight while a night runs, else ComingMoon (dusk included, where MoonTonight is still the plain moon from the last dawn). WallBlow reads only MoonComing. Play unchanged: the safety net is the same.
- Codex point 3 (stuck watch between its once-a-second checks) not changed: asking WayOpen every tick costs a walk of every wall, building and queue for each standing enemy; the comment now says what a report means (the way was open at every check).

## Landed 26 Nov: FTT-191 WallBlow by day reads the coming night (b50edb87)

- By day WallBlow uses World.MoonComing ([NotSaved], set each tick from Sim.ComingMoon, the same reading the dusk banner uses). SpawnStrength is already the coming night's by day (Sim.Tick sets NightStrength(day); day d comes before night d): fight's worry did not hold, the test proves it. Gotcha: G.Content strips limits enemyForms and the shipped nightlyStrength is 1.0, so a moon or strength test must put them back (WallBlowTests, NecroMeteorTests).

## Landed 26 Nov: FTT-194 the stuck watch counts only time with the way open (2e8bbdd8)

- Night 10 abbey trip was a false report: the prebuilt wall at y -16 held a runner crowd, drakes broke a piece two seconds before one runner's 20 s count ended. WatchStuck now asks WayOpen once a second (staggered by slot) and restarts the count when shut. Watch only, play unchanged, no rules level. NightTenCrowdTests (live content).

## Landed 26 Nov: FTT-190 rules 129, the level row at a ramp top takes a building (612cf14a)

- MarkRamp gives the row past the top line rise 1 and the uphill way, so Grid.Sloped called it sloped. Grid.Leans = Sloped and rise under 1; World.SlopedTile picks Leans from 129, Sloped before, and both FootprintGroundWhy and FootprintOnSlope read it. Abbey 10 such tiles, valley 12. Grid.Sloped is unchanged (walking still reads it).

## Landed 26 Nov: FTT-134 his decisions guarded in content/check.py (ee5ab1c8)

- check_his_relations: iron arrow wood at least stone arrow wood (FTT-099), ballista wood 1 bolt (FTT-064), stone and iron arrows count like wood (FTT-068), every tower ammo hurts every armoured monster (expected_hit copies World.ExpectedDamage and World.AfterArmor: if those change, change it too). Proved by edited copies, script not kept.

## Landed 26 Nov: FTT-187 rules 128, belt pieces on a slope (4f1eb010)

- The lead's call: only buildings refuse a slope. A Merge role kind (junction, router and kin) skips the slope refusal in FootprintGroundWhy from rules 128, dropped on a belt or not. Under 127 records keep the refusal. SlopeRefuseTests.A_junction_on_a_sloped_belt_goes_in; the every-kind theory expects belt pieces not refused. Fight may let the bot branch from ramp belts again.

## Landed 26 Nov: FTT-178 the steepest grade, once (a15a044b)

- Grid.SteepestGrade = 2 (metres up per metre along) beside Grid.Sloped; Grid.TooSteep refuses at map load a plateau whose height over its slope run is steeper (live maps lean at most 0.67, valley and test-cliff-ramp). MapView.SteepestGrade passes it to the drawing. SteepestGradeTests.
- Waiting on world (WorldKit.Pick.cs:9) and screens (TilePlan.cs:32, through the bridge) to drop their typed 2; lines on the card.

## Landed 26 Nov: FTT-183 fed share of a tower at its real pace (33c654df)

- TrackFed counts the shots a tower could fire through World.TowerReloadSeconds (step, reload techs), the same reader as the shot and the card. FedPercent is read only by the picture and headless prints, so no rules level. Test: TowerCardStepTests.A_stepped_tower_fed_share_uses_its_step_pace.
- Fixed after in FTT-188 (8adbe67e): an item into a hopper counts its ShotsPerItem in ArrivedThisTick, so the share compares shots with shots. HopperFedShareTests.

## Landed 26 Nov: FTT-097 rules 127, no building on a sloped tile (0998282c)

- A footprint over a Grid.Sloped tile (a ramp tile with an uphill way) is refused in FootprintGroundWhy with World.SlopeReason "slope"; placing and moving both go through it. SlopeExtra is free from 127. Tests that need a building on a slope play rules 126 (RampBuildTests, MeleeHeightTests ShelfSlopeTop).
- Kept on purpose: the rules 92 price code and the limits.json rampSurcharge* reading, for records below 127. A junction dropped onto a belt (CheckMergeOnBelt) ends in CheckBuilding, so FootprintGroundWhy refuses it with "slope" too (fight measured it on the abbey start belt, 26 Nov; the bot now branches only from flat tiles, FTT-181). Decided later the same day: belt pieces may (FTT-187, rules 128).
- Screens: the reason word "slope" has no words yet, and "cliff" still says "or on a ramp" (ReasonWords.cs). Bot test "a-dear-spot-never-blocks-a-payable-one" counts spots that ask stone, none from 127: stale, fight's.

## Landed 26 Nov: FTT-176 tower card shows its step (ee514ca4)

- sim/Core/World.TowerPace.cs: TowerReloadSeconds, TowerShotsPerMinute, TowerShotDamage, read by the shot (StepTowers) and the three card readers (State.Rated, Rates, TowerStats). A new tower figure on a card goes through these, never the row's ShotsPerSecond or Damage.
- Left: TrackFed (World.Towers.cs, the "fed %" figure) still counts the row pace times the aura, without the step or the techs. Changing it moves a number the rules may read, so it needs its own card and a rules level if it does.

## Landed 26 Nov: FTT-182 measure and FTT-177 WallBlow (c3ae0eb9, e21056f1)

- FTT-182: of his three 25 Nov games, 0 towers and 3 of 274 buildings (belt_overflow junctions on one ramp spot) stood on a sloped tile. HisSlopeCountTests (HT_MEASURE=1). His saves load only on their exact content: read the run log orders on the log commit's content instead (git archive, content/fill_moved_fields.py, missing limits blocks from live).
- FTT-177: World.WallBlow(EnemyKind, wallKind) is one blow on a wall at tonight's SpawnStrength and the night's form, through WallBlowAt, which the fight's WallHit also uses. EnemyDamageAt is EnemyDamage with no enemy slot. A fire arrow (FireArrowDamage x ArrowTakes, then the burn) is not in it.

## Landed 26 Nov late: FTT-304 belt ruins, rules 142 (515f380e)

- sim/Core/World.BeltRuins.cs: the belt gaps (World.BeltGaps, struct BeltGap moved there from Stores.cs) are the belt ruins. A destroyed tile keeps Id, In, Out, DrawnInPlus1, Bridge, Water, Tier; from rules 142 a destroyed splitter leaves one too (Splitter, Rotation). Junctions, filters, gates and overflows are buildings: they were already ruins (Wrecked, same id, the filter item kept by id).
- Rebuild and RebuildAll take a ruin's id (Sim.DoRebuildBelt): half its worth (World.BeltRuinWorth: the tile price plus every step, or bridge, water, splitter price), paid through PayTiles so quarter-wood tiles add up; under_attack (an enemy on the tile), blocked, too_far, not_enough_*; rises slowly at night (RebuildRising). The rebuilt piece has a new id; RuinRestored says Other the ruin's id. Remove on a ruin id gives half back (RuinCleared).
- A building (its whole footprint) or a splitter put over a ruin takes its place. A belt tile laid on a ruin fills it, from rules 142 only the ruin of its own layer (a bridge's ruin and the ruin under it are two).
- The content freeze has no belt ladder and no placeable splitter: BeltRuinTests adds the ladder (BeltTierTests.Tiers) and puts the splitter down with World.AddSplitter.
- For world (the drawing), the snapshot now gives per ruin: GapId (the id Rebuild and Remove take), GapIn, GapOut (a turn when not opposite), GapTier (0 plain, 1 plank, 2 stone, 3 iron), GapBridge, GapWater, GapSplitter, GapRotation (degrees), beside GapFromX..GapToY and GapCount. Nothing in unity/Assets/Hollowtide/World draws belt gaps yet (only UiGameBridge.Frame.cs copies the ends for the screens). World must draw: a broken piece of the right shape (straight, turn, bridge, water, splitter) and material (tier) on its tile, pickable by GapId for Rebuild and Remove, and gone when GapCount drops. Screens: the box selection's RebuildAll should take the GapIds in the box.

## Landed 26 Nov late: FTT-288 edit-over-belt (3a73caf8, no rules level)

- Placing and moving a building ask one check of the spot: World.CheckSpot (sim/Core/World.Spot.cs), movingId 0 for a new one or the moved building's id. A junction on a belt tile takes that tile (CheckMergeOnBelt); anything else over belts takes the tiles under it when the line splices in (CheckBuildingOverBelts, SpliceWhy). World.TakeSpot is the one apply; a merge keeps the ways on of its tile with World.KeepWays.
- World.CheckMove now gives a SpotPlan, not a node slot. No Unity code calls it (only the synced copy), so nothing to repoint.
- A moved building's check gives Replaced, the warning and the tiles' refund like placing (Sim.BeltsBack). No golden changed: a move onto a belt was always refused before, so no recorded game did it.
- Not covered: a group move (DoMoveGroup, World.CheckMoveGroup) was not changed and has no test over belts yet. Walls are not moved by MoveBuilding.
- The proof picture (a storehouse moved onto a belt in a proof scene) needs shift-audit's side build.

## Landed 27 Nov: FTT-318 live-tests-pin (6dbc9339, 4b9b4b57, tests only)

- Fixtures.FirstMap: a frozen content (content-freeze, content-planks) brings its own maps/first.json; any other content (the live one) reads sim-tests/fixtures/first-map-before-grey-floor.json. G.Map and the sealed pass test read it, always under the key "maps/first" (read under its file name, the ring 0 patch and the save name missed it: three new reds).
- The Dome runners red was the same map change (DomeTests reads G.Map), nothing of its own.
- StoreJunctionTests sets the arrow tower's wood storeMax to 100 (live 30) so the twelve fit.
- make sim-test 1586 green, make sim-on-live-content 1538 green, 0 red.

## Landed 27 Nov: FTT-307 barracks garrison, slice 1 (6725b5cd, no rules level, save generation 41)

- A barracks row with "garrison": [{unit, max, fromLevel, in, seconds}] (World.Garrison.cs): each entry is a unit recipe (Recipe.Max, Recipe.FromLevel; BuildingKind.Garrison). It makes the first entry in order with alive below wanted, open at the fire's level (World.UnlockLevel), items in. A dead soldier is made again. It takes an item only while still needed, up to its hopper. Soldiers (World.soldierOf, unit id to barracks id) do not count in OrdinaryUnitCount.
- Wanted counts: World.garrisonWanted (barracks id to a count per entry; absent: the most). Order SetGarrisonWanted(BarracksId, Unit, Count), refused outside 0 to max with "outside_garrison".
- Picture: BuildingCard.Garrison (Unit, Alive, Wanted, Most per entry) and BuildingCard.ToCome (items still to come, the hopper taken off).
- Barracks per fire level: the row's maxByLevel [0, 2, 3]; no new code.
- A row without "garrison" keeps the old recipes in turns. Live content has no garrison row yet: content writes it with the warrior unit row (proposal.json).
- Next: FTT-324 barracks-fish.

## Landed 27 Nov: FTT-323 barracks garrison, slice 2, night (c441eb63, no rules level, save generation 42)

- The game sets World.GarrisonCall with its phase (Sim.SetPhase): GarrisonIn by day, GarrisonStroll at dusk, GarrisonFight at night. Core never says day or dusk (B9).
- Inside: World.garrisonInside, barracks id to a count per entry. Inside soldiers are not units (nothing hits them, they come out at full life). GarrisonAlive counts them; BuildingCard.GarrisonLine.Inside gives them.
- World.StepGarrison runs before StepUnits, only once a garrison exists. Called in: each soldier walks to its door (b.Rally) and goes in within 1.5 m or on the footprint. Called out: the ones inside come out at the door. Stroll: spots within strollTiles on the door's floor. Fight: the nearest walker on the door's floor within alertTiles, at most warriorsPerMonster per monster (EnemyKind.Great any number), through the focus order; past leashTiles or off the door's floor it drops it (World.soldiersBack) and walks back.
- Wrecked or gone barracks: inside lost, soldierOf home made negative (orphan), door kept in World.garrisonDoor; orphans are freed at dawn.
- Soldiers: refused orders with "garrison_soldier" (MoveUnits, AttackMove, AttackTarget, follow), skipped by CheckBlockingUnits.
- Night figures: NightResult.DamageBySoldiers, DamageByTowers, DamageByHero (Sim.ShareDamage beside DamageBy).
- Row words, required with a garrison: alertTiles, leashTiles (at least alertTiles), strollTiles, warriorsPerMonster.
- Tests: GarrisonNightTests (7). GarrisonTests.Game runs with DebugWaveMultiplier(0): a long test passes a real night and its monsters wreck the barracks.
- Gotcha: after a red proof, restoring files with mv keeps their old date and the build reuses the red code; touch them.
- No Unity lines to repoint: screens may read GarrisonLine.Inside. A soldier made by day shows UnitMade and goes in at once.

## Landed 27 Nov: FTT-327 shield giant tests on live content, rules 143 (66f3eb38, save generation 43)

- The four rules tests built on the old giant (before FTT-294: 600 life, 1.4 m/s, dome 3.2 tiles for 10): three were stale and are pinned (DomeHolderTests pins 600 life; DomeTests counts only those under the dome before and after the tick; NightTenCrowdTests' pinned case also pins the old giant, sim-tests/fixtures/shield-giant-before-ftt294.json). One was the game: with a dome 8 round, runners that broke off their pace never left it (rules 66 frees one only two tiles ahead of the holder, a step past the rim is refused).
- Rules 143, World.RulesRushOut (sim/Core/World.Pace.cs): BreakOff marks the enemy (brokeOff, saved); a dome neither keeps nor takes one that broke off (GameHooks.Domes.cs, DomesTakeNewcomers and DomeWalk). WavePaceTests.Broken_off is the before and after pair.

## Landed 27 Nov: FTT-324 barracks garrison, slice 3, fish (b510fef7, no rules level, save generation 44)

- Row word on a garrison barracks: "fed": {"item", "windowSeconds", "soldiersPerItem"} (Content.Garrison.cs ReadFed). BuildingKind.FedItem -1 when absent: nothing changes.
- World.Garrison.Fed.cs: fedTicks (barracks id to the ticks a fed item came in), FedCount, FedSoldiers (int.MaxValue for a garrison not fed), FedTakes (count under the wanted soldiers of open entries), OverFed (out past the count, the last of the list's order first: they walk back in).
- ComeOut lets out only FedSoldiers minus those already out. Insert eats the fed item (never stock). SideTake lets a fed barracks take its fed item from beside a belt. Sim.Orders: the hero's unload check and LevelToTake know the fed item.
- Card and picture: BuildingCard.FedCount, FedSoldiers (-1 when not fed). No Unity lines to repoint; screens may show them.
- Tests: GarrisonFishTests (6). The pond and four machines a pond are FTT-313's FishingMachineTests (live content). Hand fishing is the ordinary gather (hero gatherSecondsPerItem); the proposal's fishSecondsPerItem 1.0 is not a row word yet.

## Landed 27 Nov: FTT-331 barracks-picture (df1f7bf0, read only)

- RenderSnapshot.BuildingGarrisonUnit and BuildingGarrisonInside (building * MaxGarrison + entry, MaxGarrison 4, -1 no entry), BuildingDoorOpen, BuildingBellRinging, UnitBarracks (per unit slot, 0 for any other unit). From World.Garrison.Picture.cs (SoldierHome, GarrisonDoors), filled in SnapshotFiller.Garrison.cs.
- RenderSnapshot.cs and SnapshotFiller.cs are not nullable and may not grow (B16): new fields go in their own partial file, made by one call appended to an existing line.

## Landed 27 Nov: FTT-330 barracks-iron-arms (0a3f28d0, no rules level, save generation 46)

- Row word on a garrison barracks: "ironArms": {"unit", "instead", "extra"} (Content.Garrison.cs ReadArms). BuildingKind.ArmsUnit -1 when absent: nothing changes. The live barracks row does not write it yet: content's job.
- World.Garrison.Arms.cs: the entry it arms makes the better unit when the extra items are in as one is done (ArmsFor, TakeArms in World.Belts.cs); EntryOf maps the better unit to that entry, so alive, wanted, going in and OverFed count it; armedInside keeps how many inside are the better unit, ComeOut lets them out as it (ArmedOut).
- BuildingKind.GarrisonUses(item): the one place for the items a garrison takes beside its recipes (fed item, arms), read by the hero's unload and LevelToTake.
- Armour: no new word. A unit's "resist" (DamageMultiplier) is the one way a unit takes less; the proposal's knight "armor 3" is for content to write as "resist": {"physical": ...}.
- Not done: the card and the picture do not split knights from warriors (GarrisonLine.Alive and BuildingGarrisonInside count both).

## Landed 27 Nov: FTT-346 hero-fish-edge (no rules level)

- Row word on a node kind: "workFromEdge": true (Content.Nodes.cs, GameContent.NodeWorkFromEdge). Sent to such a node, the hero walks to the walkable tile nearest him in the first ring of tiles outside its circle (Sim.Hero.Bank.cs BankSpot), works it only from there and turns to its middle (AtBank). Other nodes keep their reach.
- A walker stops 0.25 m short of where it was sent (World.Units step), so the bank spot is that far clear of the water (StopShort).
- The live pond row does not write it yet: content's job (content/nodes.json "pond").

## Landed 27 Nov: FTT-351 fire-hit-count (acc4ef49)

- Blows on buildings raise EnemyStruck (a shot EnemyShot), never Hit. The night count reads those for the fire (Sim.NightTrials.Fire.cs TallyFireBlow): FireDamageBy, DamageTakenFire and ReachedFire (each monster once).
- A ranged monster with no flying shot raises both EnemyShot and EnemyStruck for one blow: only the EnemyStruck counts (it was counted twice in FireDamageBy before).

## Landed 27 Nov: FTT-353 live-rows-rules (4485e741)

- Catalog.LayLive(builtIn, liveText, SimBuild.RulesTree, out files, out stamp) (Catalog.Live.cs): null means accepted and files is the content to use; else a plain refusal and files a copy of the built-in content. All or nothing, never throws. It starts a game on every menu map and every map it names, web and desktop, to check the merged rows (about 0.6 s on the frozen content).
- Catalog.LiveAddress: content/live.json "address", null when off. Catalog is partial now.
- Live texts are read with DateParseHandling.None: a "made" stamp must come back as written.

## Landed 27 Nov: FTT-352 old-save-refused (6f839075)

- The save's content check counts content objects and their shapes, not the length of the item list. World.SizedForOtherItems (World.SavedSizes.cs) checks a read state's buildings (stock, out, shots, rate buckets) against today's item count; ResumeState refuses with SnapshotRefused, so the game falls back to its command log.
- Not done: StateRefusal (the start menu's quick check) builds no world, so it still says a save matches; the refusal comes at ResumeState.

## Open

- Next jobs: FTT-102, FTT-122, FTT-123.
- Domes, handed to fight by the lead: a content question (not rules): domeBesideTiles 2 on a dome 8 tiles round lets one more than 2 tiles ahead of the giant leave its dome while still inside the circle, so arrows hit it there. Raising domeBesideTiles on the row widens what the dome keeps.
- Crowd: runners straight behind a big walker queue at its back and do not go round it (with or without a dome).
- Tier fields for extractors and refiners: speed, hopperMax, outputCap.
- Belt tiers: code after shift-audit's yes (docs/why/BeltTiers.md).
- Bots and the calculator still think of the pile as one place; they still work (the total pays), but a bot never builds storehouses for stock. The lead tells their owners.

- Rules 117: a hole narrower than the ox (3.6) or the hound is widened, but 6 to 7 m from the hole, not at it (WallHoleTests Probe, skipped, prints every kind and hole).
- Fight reruns the waves check on Iterative 12 (48 seeds) after rules 116 and 117.
- Card towers-rock (his decision): rock ridges block arrows under rules 113; map holds the shotFlights limits until he answers.
- Map landed "wallsMendAtNight": false and the exploder's words (efe0c984); the night_walls refusal words are still to check.
