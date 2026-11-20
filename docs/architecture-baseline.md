# Refactor baseline and step log

Kept by shift-audit. One line per step: what changed, what the checks said. Newest at the bottom.

## Status dashboard

- Frozen commit the refactor starts from: 9fb8c041 (19 Nov 2026)
- Rules test suite before any change: 1,258 tests, 1,248 pass, 8 red, 24 min 42 s on a busy Mac
- Rules test suite now: 1,195 tests, all pass but the Range start time when the Mac is busy, 1 min 45 s
- Lines of rules code the tests run: 89.2% (Core 94%, Game 85%, View 90%); the gaps are the test bot, not the game
- Safety net (Suite=Regression): 70 tests, golden files in sim-tests/fixtures/refactor-net
- Drawing and bridge safety net: docs/tools/architecture/golden/world-facts.txt, 1,123 lines
- Targets: 24 checks, see `make health-why`; ceiling in docs/architecture-target-counts.json
- Unity proof scenes baseline: docs/baselines/world-2026-11-19.txt (written by shift-world)
- Set aside, not deleted: see retired/README.md

Known reds inherited (not regressions)
- The Range takes about 1.9 s to start (RangeTests, red only when the Mac is busy)
- Four speed tests go red under coverage or load (CrowdCost, HunterCost, RoadCost, Range start)

Open questions
- Does the Endless button go with its map (equilibrium): ???
- Does the Replays row of the menu stay: ???

## Steps

- Step 0 (16f2b887, 75b46f2d, f9c2416d): safety net, targets, `make health`, the commit and push gates. No game code changed.
- Step 1 (0ccf86b2): recorded nights set aside (444 files, 48 tests). Tests no longer write into tracked folders. Suite 1,195 tests.
- Step 2: the rules tests read the frozen content by default (target B10 green); `make sim-on-live-content` runs them on the live folder. The abbey ramp test reads the ramp's width from the ramp line (the map no longer writes "width").
- Step 3: seven maps set aside (gen-1 to gen-5, testbed, barracks) with their play targets and menu entries; the map generator no longer writes them. Kept: abbey, valley, range, mountain hold, the three guided maps, the five test arenas (the Unity proof scenes run on them), first (the default map in about 25 places) and equilibrium (Endless, his call pending). Content audit passes, game code compiles, special cases record lost exactly one line (the barracks menu entry).
- Step 4: the Campaign button and mode are gone (menu plan, start menu, bridge, map constant, menu test); New game on the old save screen starts the abbey. The game title is one content field (words.json game.title, Feed the Towers), read by the menu, the loading screen, the first question and the window title (target B14 green). Standing build grant taught to with-lock. ui-compile 0 errors, ui-check 623 pass, compile-check 0 errors, content audit passes. Not yet seen in a Unity run.
- Unity proof after step 4 (side build, his game closed): quick smoke 8 checks 0 failed; rockcells 0 off; range all ok but the known start time red (63 lanes since content 9fb8c041, 245 posed bodies each its own monster); enemykinds 20 kinds, only the known colossus feet red, so the bone clogger and drakeling are clickable, barred and leave a body. Same as shift-world's baseline. Numbers kept in docs/baselines/audit-step4-2026-11-19.txt.
- Swap after step 4: his folder unity/build/mac-mono holds the side build (stamp 19 Nov 20:55); the 19:20 app is in unity/build/last-good. Swap script: unity/tools/swap_side.sh.

## Design of the one posed presenter (targets B2, B8, B1a), read from the six files on 19 Nov

What the six files share (WorldGame.Clogger, Catapult, Giant, Ram, Drakeling for two flyers, Exploder), each with its own copy:
- find my kind number this run and load my pose table; tell the crowd to skip my kind
- one body per live monster of my kind, made on first sight, removed when the slot is gone (EnemyPresence.Show and Release)
- place it between the last two snapshots, face it, hide it under fog
- pick two poses and a blend: a move cycle, a wind up, a strike
- a public counter or two that the proof scenes read (CatapultThrows, GiantSmashes, RamBlowsLanded, CloggerLobs, ...Drawn)

The one presenter: a spec row per kind, kept as data in the kind's pose table ("present" block), and one loop.
- cycle: the pose name prefix (walk_, push_, fly_), paced by metres covered (clogger 2.08, catapult 0.72, giant 2.64, ram 1.5) or by seconds (drakeling 0.9, bat 0.42)
- windup: starts on AttackWindup, lasts the sim's wind up (at least 0.3 s, ram 0.2); keys as (pose, share of the wind up) from a named first pose; holds until the strike or for 2 s more (giant: until struck)
- strike: starts on a named event (ShotFired, EnemyStruck, JunkThrown; flyers: the wind up itself); keys as (pose, seconds); ends on a named pose
- place: height, bob, drop during a dive, scale, table offset (none, world, turned with the body), outline width, body picture
- options that are data too: wheels turned by the distance covered (catapult), a part hidden during the strike (the rock in the cup), a part's mesh taken from another model (the skull in the cup), a spark and a shake at a point of a part on the strike (giant club, ram head), smooth blending (giant)
- extras that stay code, small and attached by kind in ONE registry: the giant's raised shield arm (a second pose layer on DomeUp and DomeDown, shield hidden when burnt, glow), the ram's wall line up, the clogger's flying skulls (an effect on two events), the exploder (a prop on a crowd body plus the blast effect: not a posed body)
- counters: one table by kind (drawn, windups, strikes); the old names stay as one line readers until the proof scenes use the table

Known quirk to fix, not to keep: the catapult pulls its arm back again for a moment after a throw (its wind up window outlives the throw).

Order: (a) one run scope: kind numbers and per run lists declared with their reset, the hand list in WorldGame.cs gone (B8); (b) the presenter with the clogger, the catapult and the two flyers moved in, their files deleted; (c) ram and giant with their extras; (d) the exploder as a prop; then the crowd switch and CreatureLook and BossLook lists into the same look rows (B1a, B2b).
Proof for each: compile-check, then the side build with rockcells, range (every posed body is its own live monster), enemykinds and the monster's own scene (catapultthrow, giant, ram, exploder).
- Step 5: ONE posed presenter (World/Game/PosedPresenter.cs), fed by the present block of each pose table. The clogger, the catapult and the two flyers are rows of data now; WorldGame.Clogger.cs, Catapult.cs and Drakeling.cs are deleted, the thrown skulls live in WorldGame.Posed.cs. The catapult no longer pulls its arm back again after a throw (a bug of its old copy). Proof (side build of the exact code): smoke 8 of 8, rockcells 0 off, range all ok but the known start red (245 posed bodies each its own monster), enemykinds 20 kinds with only the known colossus red, catapult and catapultthrow all ok. Numbers in docs/baselines/audit-step5-2026-11-19.txt. Targets: monster names in drawing code 132 to 125, own kind numbers 8 to 6, bare event numbers 24 to 21.
- Step 6: the ram carrier and the shield giant are rows of data too; WorldGame.Ram.cs and WorldGame.Giant.cs are deleted. The presenter gained general options from them: a reach to a wall (drawn back so its head meets the wall's face), an impact (spark, dust, shake at a point of a part), a layer (a second pose track on some parts between two events: the raised shield arm), eased blends, a glow colour. Proof on the exact code: 29 checks ok; reds are the known Range start, the known colossus feet, and the ram scene. KNOWN RED FOUND: the ram scene fails the same way on the build BEFORE this step (old ram code): 'drawn 0; 2 wind ups, 2 blows landed, the iron face 0.31 m from the wall face'. Same numbers before and after, so the move is faithful and the ram's short reach is an older problem, to fix after the refactor. Numbers in docs/baselines/audit-step6-2026-11-19.txt.
- Step 7: the Endless button, its mode and the equilibrium map are gone (his word); the three sweep tools run on first and mountain-hold. Menu: Continue, Play, Tutorial, Range, Replays, Exit. ui-compile 0 errors, ui-check 623 pass, compile-check 0 errors, content audit passes, side build: smoke 8 of 8, rockcells 0 off, range ok but the known start red. Swapped at 22:08 and opened for him on his ask.
- Step 8 (19 Nov night): the contract of a thing. docs/tools/architecture/things.schema.json and things_check.py (one function per rule, the recipe to add one at its top), run by the commit gate; make things, make thing ID=. CLAUDE.md at the repo root. Monster icons: one loop over the content, portraits from the front (IconRender), "portrait": "face" on a row for a head and shoulders picture.
- Step 9: the look table. unity/Assets/Hollowtide/World/Resources/World/Looks.json, read only by World/Game/LookTable.cs, says which code draws each enemy (crowd, creature, boss) and with what: model, colours, clips, the bosses' special cases (attack clip, move clip, fire bone, cart, procedural motion), the creatures' gait and traits (heavy, wades, raises, bow, staff), effects (death, aura, life bar always, no arrows), the sound moments. The crowd switch with its silent default, CreatureLook's and BossLook's name lists and the name checks of CreatureMotion are gone; dead code of four retired kinds removed (fire and ice elementals, ghost, rift warden). The content audit reads the look table, no longer the C# files. Monster names typed in drawing code: 132 at the start, 0 now.
- Step 10: a monster as ONE folder. docs/tools/architecture/pack.py (export, import, roundtrip), make thing-export and thing-import; a rules test adds every enemy row under a new id as data only and it loads, spawns and plays. Target B7 green by the real round trip.
- Helpers in parallel from 22:55 (opened by shift-game-design): feed-the-towers-core (B9, sim/Core), feed-the-towers-screens (B1d at 0, ContentWords.cs, KindTraits.cs), feed-the-towers-bridge (the typed catalog sim/Game/Catalog.cs, d4441be0). My side builds are pinned to a rules commit I choose (pass_side.sh <commit>), moved after the Unity lines a rules change needs are repointed.
- Step 11 (19 Nov night): each part of the world declares its own new run reset beside its state (WorldGame.PerRun); the hand list of 40 statements is gone. 27 bare event numbers in drawing code became the events' names.
- Step 12 (20 Nov): buildings and walls as look rows. Looks.json "buildings" (model, made look, oak file, and the words the moving code asks for: tower, crew, maker, gather, store, hub, block, flash, ammoPart), "walls", "beltShapes", "units" (helper). WorldGame builds every maker in one loop over the rows. Building names typed in drawing code: 174 to 0. Soldier names: 12 to 0.
- Step 13: one place finds the kind numbers once a run (WorldGame.RunKinds); the event player split into eight named parts; every proof script left out of the long and hard function counts.
- Step 14: the ground height is the rules' number (MapView.HeightAt, by the core helper); Ground.cs works nothing out. WorldGame.cs split into part files by subject (2,780 lines to 1,125).
- The checks themselves, fixed on the way because several sessions share one checkout: the push check tests a copy of the last COMMIT (rules tests and the facts record), not the working tree; --record reads the ceiling file again just before writing and lowers only the named ids.
- Helpers, 19 to 20 Nov: core (B9 240 to 0, the ground height function, long functions and copied blocks in sim), bridge (the typed catalog, B5a, B1e, B11, the sound table, its hard functions), screens (B1d, B1c, the feel share of B1b, UI and World hard functions and copied blocks, three big UI files split), map (abbey ramps outside the plateaus, no raised strip under 3 tiles).
- Status after step 14: 19 of 24 green. Left: B3 (one upgrade ladder, started with core), B13 (4 files over 1,500 lines, all in sim), T1 28, T2 8, T3 2 (all in sim).
