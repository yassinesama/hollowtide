# Hollowtide code audit: model, concepts, modules (19 Nov 2026)

Read only audit by an outside session. Nothing was changed, built, launched or tested. The page Yassine reads is /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/code-audit.html and this file is the long version for the worker sessions.

## Status dashboard

- Audit date: 2026-11-19, on the working tree after commit 35a1bd42 (18:49)
- Verdict in one line: the rules side is a real module, the drawing side is a pile of named special cases, and a "thing" has no single home
- Code size (C#, tests and proof scenes included): sim 33,160 lines (Core 15,609, Game 15,597, View 1,954), sim tests 28,454, headless tools 3,916, Bridge 7,511, World 34,023, UI 36,346
- Content: 19 enemy rows, 28 building rows, 15 item rows, 3 unit rows, 22 maps, 20 JSON tables, 55 Python scripts (10,537 lines) in the same folder
- Commits since 17 Nov: 995, by seven sessions on one branch
- Files touched to add the bone clogger: 42 files in 13 commits across 5 areas, and its content row and icon were still not landed at audit time
- Files touched for the bat rework: 74 files in 40 commits. Shield giant: 83 files in 43 commits. Arrow tower plank tier: 78 files in 21 commits
- Enemy ids typed by name in drawing code (proof scenes left out): 67 in World/Game, 59 in World/Feel, 3 in World/Core, 10 in the icon render. In the rules: 0 in sim/Core, 2 in sim/Game (bots only). In the UI: 4
- Building ids typed by name in drawing code (proof scenes left out): 125 in World/Game, 48 in World/Feel. In the UI: 84 (27 of them in one test script)

Is there one source of truth?
- Rules numbers of a kind: yes, the content row
- How a kind is drawn: no, five code paths picked by name
- Upgrade of a tower: no, three ladders live side by side
- Ground height: no, the rules hold floors and ramps, the drawing holds the metres
- Content reading: no, four readers with no shared schema
- A map: no, generator script, design file and written JSON all claim it

Open questions
- Why enemy kind numbers differ between maps: ??? (probably the ring filter in Content.ForRing, not traced)
- Is the frozen start frame gone on big maps after today's fixes: ??? (not measured, no run allowed)
- Does a World build still bake an old map copy: ??? (only the runtime reader ContentSource.cs was read, not the editor copy step)
- Which list the sim thread changed under the bridge: ??? (not found, not verified)
- Do all tests pass on this tree: ??? (not run)

## How to read this

Data engineering parallels used below, because they are true here. The content rows are the source tables. The sim is the transformation layer and must be the only place that computes a fact. The snapshot is the serving view the screen reads. World and UI are dashboards and must never recompute a metric. A kind id (bone_clogger) is the primary key and every other table joins on it. A number typed twice is a denormalised copy that will drift. An `if (name == "bat")` in drawing code is a hardcoded filter in a dashboard. A content pack is a dataset with a schema and a validator. The checks are data quality tests.

## A. The domain model as it is in code

| Concept | Where it lives | Representations | Verdict |
|---|---|---|---|
| Kind (the row of a thing) | /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/enemies.json and buildings.json, items.json, units.json; typed as EnemyKind, BuildingKind, ShotKind, UnitKind, TrapKind, WallKind in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/Tables.cs | JSON row, typed table in the sim, a second hand parse in the bridge (UiGameBridge.cs lines 2292 to 2463 read about 30 row keys by themselves), a third in Python | One source for numbers, several readers |
| Kind id | string in content, int index inside a run (NameTable in sim/Core/Basics.cs) | The int is a position in this run's list and changes with the map | Fine in the sim, a trap outside it: drawers cached the int across maps (item 2 of today) |
| Building, Tower | struct Building in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/Stores.cs line 429, role by BuildingRole enum | One struct for towers, makers, stores; traps and walls have their own stores | Good |
| Enemy | EnemyStore (struct of arrays) in sim/Core/Stores.cs, behaviour by flags on EnemyKind | 82 different keys across the 19 enemy rows; most new monsters add keys only they use (dome*, club*, charge*, breath*, blast*) | Data driven, but the row is a bag of one-off abilities |
| Item, Recipe | items.json, Recipe in Tables.cs, recipes inside building rows | One | Good |
| Belt, junction, wall, trap | sim/Core/World.Tiles.cs, World.Belts.cs, World.ForkChain.cs, World.WallPlan.cs, World.Traps.cs | One per concept, tile based since 5 Nov | Good, the most reusable part |
| Map, terrain | map JSON in content/maps, MapData in sim/Game/Content.cs, Grid in sim/Core/Grid.cs (terrain byte, level, ramp, ramp rise), MapView in sim/View/MapView.cs, Ground in unity/Assets/Hollowtide/World/Core/Ground.cs | Polygons in content, cells in the sim, a second 0.5 m height grid plus metres in the world, plus the drawn mesh (CliffShape, TerrainRenderer) | Two mechanisms for height (see E4) |
| Wave, night | waves.json, a "waves" block inside each map, content/maps/abbey-waves-design.json, WavesConfig in Content.cs | Three places can say what a night sends | Unclear owner |
| Command | 86 records in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Game/Commands.cs, one Apply and one Check | One, with a JSON log format | Good |
| Event | SimEvent struct, EventType enum with 134 members, mirrored as constants for the world in sim/View/RenderSnapshot.cs lines 541 to 637 | One real list; 28 raw numbers still typed in World (for example `e.Type == 83` in WorldGame.Clogger.cs line 72) | Good, small leak |
| Snapshot | State (sim/Game/State.cs) for rules readers, RenderSnapshot (sim/View) for the world, UiModel (UI/Scripts/UiModel.cs) filled by the bridge for the UI, Snapshot.cs for saves | Three read models, each for one reader | Good shape; refresh of buildings, belts and walls rests on a hand written hash (see E5) |
| Tier, upgrade | Building.Material (wood, stone, iron) changed by Reinforce with stoneUpgradeCost and ironUpgradeCost; levelDamage, levelRange, levelRate arrays; the new "tiers" list with its own model name | Three ladders. The arrow tower row carries tiers and the level arrays together. The snapshot carries BuildingStone, BuildingLevel, BuildingTier and BuildingTierModel | Wrong, see E3 |
| Lane, range flags | Range lanes in the map (RangeLane in Content.cs), focus words in sim/Game/Sim.Focus.cs (7 words) and again in UI/Scripts/FocusPlan.cs (5 words) | Focus list typed twice with different lengths | Small drift |
| Look of a kind (model, motion, icon, sound) | nowhere as one thing: see E1 and E2 | Five drawing paths, name conventions, code registries | The missing concept |

## B. The module map today

Assemblies (verified in the asmdef files): Hollowtide.Core depends on nothing and may not use the engine. Hollowtide.Game depends on Core. Hollowtide.View depends on Core and Game. Hollowtide.UI depends on nothing at all. Hollowtide.Bridge depends on Core, Game, View and UI. Hollowtide.World depends on Bridge, View, Core, Game and UI.

What that means. The UI is the cleanest reader in the repo: it cannot see the sim, it gets a model object filled by the bridge, and 48 of its files are "Plan" classes (plain logic that tests can run without Unity). The World is the leak: its assembly may see Core and Game directly, and it holds the game's knowledge of every kind by name.

Boundary leaks, counted:
- Kinds known by name in the World: the crowd look is a C# switch over enemy names in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/WorldGame.cs lines 2024 to 2039, with a silent default that draws an unknown enemy as a runner; CreatureLook.cs line 18 lists 6 names, line 56 and 179 two more lists; BossLook.cs line 88 lists 4 names and branches on a name 12 more times; WorldGame.Drakeling.cs lines 16 to 20 lists the posed flyers with their heights; six posed drawers each hardcode their kind (WorldGame.Giant.cs, Ram.cs, Catapult.cs, Exploder.cs, Clogger.cs, Drakeling.cs, 115 to 177 lines each, 880 lines in all).
- Content read outside the sim: 237 raw JSON accesses in Bridge (88 in UiGameBridge.cs), 33 in World outside the proof scenes (PosedLook, SoundPlayer, WorldGame), against 309 in the sim's own loader.
- The content audit has to read C# to know how an enemy is drawn: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/audit.py lines 176 to 191 pull kind names out of WorldGame.cs, CreatureLook.cs, BossLook.cs and UnitLook.cs with regular expressions. That is the proof that the look registry is in the wrong place.
- sim/Core is no longer generic. The contract (section 2b) says Core holds nothing this game invented. It now holds World.Domes.cs, World.Junk.cs, World.Bosses.cs, World.SiegePush.cs and World.OneWood.cs, and a word count of this game's nouns gives 194 hits in Core against 211 in Game.
- Large single files that several concerns share: World.Combat.cs 3,127 lines, WorldGame.cs 2,830 plus 20 partial files, UiGameBridge.cs 2,494, PlacementTool.cs 2,395, Parade.cs 8,287 (the proof scenes, compiled into the game, a quarter of the World).
- Per run state is cleared by a hand written list: WorldGame.cs lines 294 to 300 name every cache and every dictionary of every drawer in one statement.

## C. Three traces, as they are today

### Add a monster to a map

| Step | Owner | Data or code | Where | Broke today |
|---|---|---|---|---|
| 1. Decision line | design | text | docs/DESIGN.md | no |
| 2. Behaviour | sim | code | new keys on EnemyKind in sim/Core/Tables.cs, their read in sim/Game/Content.cs, the behaviour in sim/Core/World.Combat.cs or a new World.X.cs, new events in Basics.cs, a rules level bump | no |
| 3. Tests | sim | code | sim-tests/Game/XTests.cs | yes: content price edits broke tests that read the live folder |
| 4. Row | content | data | content/enemies.json, written by a one-off script (content/bone_clogger.py), then counters.json, counters-page.json, cast.json, advice.json | yes: half written edits in the folder he plays from |
| 5. Waves | content | data | the map's "waves" block or its design file | no |
| 6. Model | feel | data from code | docs/art/enemies/build_X.py, export to unity/Assets/Hollowtide/Art/Feel/enemies/X.glb, import settings in a .meta that is often not in git | yes: palette and axis mistakes |
| 7. Pose table | feel | data | docs/art/enemies/poses/X.json, copied by hand to unity/Assets/Hollowtide/World/Resources/World/Poses/X.json (7 files in the first, 6 in the second today) | yes |
| 8. Drawer | world | code | a new partial file World/Game/WorldGame.X.cs with its own kind cache, body dictionary, walk cycle and strike timers typed in C#, a call added in WorldGame.cs line 426, its caches added to the reset list at lines 294 to 300, its events in WorldGame.Events.cs | yes: flight, click box, bar, body, wrong kind after a map change |
| 9. Art table | world | generated | ArtTable.asset, refilled only by a Mac build | yes: a box until the next build |
| 10. Icon | world then ui | generated | IconRender.cs (which itself names 10 enemies), UI/Resources/Icons/Enemies/X.png | yes: content cannot land its row until the icon exists |
| 11. Card and Book | ui | data | from the row | no |
| 12. Sound | sound | data | content/sounds.json rows keyed by event, clips in Art/Audio | no |
| 13. Proof | world | code | a scene in Parade.cs | no |

Measured on the bone clogger: 13 commits, 42 files, of which sim 8 C# files and 1 test file, world 15 files (12 C#), feel 9, sound 8, design 1. Data only steps: 4, 5, 7, 11, 12. Everything else is code or a Unity run. Seven of thirteen steps broke at least once today.

### Add a tower

The rules side is the same shape and is in good health: a row in buildings.json, behaviour only when it does something new. The building model is found by its content name with no code (the art table searches by file name), which is right. What hurts: three upgrade ladders (E3), 125 building names typed in World/Game, the tower's own motion typed per kind in TowerMotion.cs and OakMotion.cs, its projectile look by name in WorldGame, and the same build and icon dependency as a monster. Measured on the plank tier of the arrow tower: 21 commits, 78 files.

### Add a map

A map is a JSON file in content/maps with 18 to 30 top level keys. Nobody writes it by hand: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/hand_maps.py (86 KB, one function per map) writes it, the abbey also reads a design file drawn in the map designer page, and the Range has its own generator range_map.py. The game reads maps straight from that folder at each start (ContentSource.cs line 69), which is the feature he wants and also why a half written map reached him. Failure handling is better since today: a file that does not parse keeps the built copy and is named in the corner, and a map the sim refuses now shows a line on the menu (MainBoot.cs line 166, UiGameBridge.cs line 1136). What is still missing is a gate before the write: the Python check and the sim loader are two different validators, so the check can pass while the sim refuses the map.

## D. What is good and should be kept

1. The pure sim. Three assemblies that cannot see Unity, one thread, fixed tick, seeded. Zero enemy names in sim/Core. This is the asset.
2. Commands in, events and state out. 86 command records, one Apply, a Check that returns the same answer without changing anything (CheckMatchesApplyTests), a line per command in a JSON log, replays that end on a state hash.
3. His own games as tests. Saves carry a generation number per field (the SaveAdded attribute in Stores.cs), SnapshotTests and HisBuildsTests load and replay what he really played.
4. The test suite. 181 files, 28,454 lines, a fast set that runs without Unity.
5. Headless tools. 23 files: replay, his nights, style base, sweeps, benches, tournament.
6. Checks that compare the picture with the rules. HeightCheck.cs (drawn height against the sim's floor per cell), the pose table strike check inside PosedLook.cs, unity/tools/pose_check.py, the parade scenes that prove by numbers.
7. The content audit. 14 families of checks in content/audit.py, run before every Mac build.
8. The Range map. A bare map with one lane per monster kind, where he balances towers himself.
9. The UI's isolation. No reference to the sim, a model filled by the bridge, 48 plan classes, 4 enemy names in all.
10. Models found by file name. A building model named like its row is drawn with no line of code.
11. PosedLook and EnemyPresence. Pose tables as data with a self check, and one shared place for flight, click box and bodies. Both are the right idea; they are just not yet the only road.
12. The guard rails around seven sessions: owner check at commit, one Unity run at a time, sim copied from a commit and not from a working tree.

## E. What is wrong, ranked by cost per added thing

### E1. Five ways to draw an enemy, chosen by name in code
Symptom: every new monster arrives without something the others had (flying over rock, click box, life bar place, body on death), and after a map change giants were drawn on archers.
Cause: there is no single pipeline that every drawn enemy passes through. The crowd (a switch in WorldGame.cs line 2024), CreatureLook (name list), BossLook (name list), the skinned baked pair and six posed drawers each do position, height, fog, picking and death their own way. EnemyPresence was added today and is opt in.
Example: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/WorldGame.Clogger.cs keeps `int clogKind = -2`, its own dictionary of bodies, and its throw timings (0.12 s, 0.3 s) in C#. Flight height is typed in three places: CreatureLook.FlyHeight 3.6, the crowd bat lift 2.2 in WorldGame.cs line 2031, the FlyerSpecs table in WorldGame.Drakeling.cs.
Fix: one presenter. A look row per kind (body type, model key, pose table, scale, fly height, state to pose sequence) and one loop that owns place, ground, flight, fog, pick box, bar anchor, corpse and cleanup. A kind supplies only "which pose at this moment". The FlyerSpecs table in WorldGame.Drakeling.cs is already this idea for two kinds; make it the rule and move it to data.

### E2. A thing has no home: its parts are joined by naming habits
Symptom: adding one enemy needs five sessions and about a dozen places; content waits for an icon that needs a Unity run.
Cause: the row, the model, the pose table, the icon, the sounds, the Book text and the drawer registration live in different trees with no manifest that lists them. The audit rebuilds the list by reading C#.
Example: the bone clogger at audit time: model and poses exported, drawer written, sounds in, and no row in content/enemies.json (its generator content/bone_clogger.py is untracked).
Fix: one folder per thing with a manifest (section F), and one check that prints the completeness of every thing before any build.

### E3. Three upgrade ladders
Symptom: damage typed in a page, model picked by a suffix, Reinforce beside Upgrade.
Cause: material (wood, stone, iron), level arrays and the tiers list were each added as a new mechanism.
Example: the arrow_tower row holds "tiers" and "levelDamage", "levelRange", "levelRate" together; OakMotion.cs line 109 and WorldGame.cs lines 779 and 2152 build model names with "_stone", "_iron", "_plank"; the UI has both Reinforce and TierUp (GroupPanel.cs line 14).
Fix: one ladder, the tiers list, where each step holds price, multipliers, life and model name. Stone and iron become tiers. Until the code goes, a content check that refuses a row carrying two ladders.

### E4. Ground height computed in two places
Symptom: a ramp in the rules drawn as a cliff, belts that seem to teleport, ghosts in the floor.
Cause: the sim knows floors and ramps per cell but not metres. The world receives plateau heights and ramp lengths through a side door (RealSim.PlateauHeights, PlateauRuns), works out by itself which plateau a ramp cell belongs to (Ground.cs lines 68 to 88), keeps an older polygon path beside it (lines 101 to 134), draws the mesh with other code (CliffShape, TerrainRenderer), and hands the UI three function hooks for the ghost.
Fix: the sim's view publishes one height field (a height per cell corner, in metres). Mesh, Ground.At, ghost and belts only sample it. HeightCheck stays as the test.

### E5. Freshness kept by hand
Symptom: a tier change did not redraw; drawers kept last map's numbers.
Cause: the "did buildings change" signal is a hand written hash of chosen fields (SnapshotFiller.cs line 575; the same for belts at 356 and walls at 558), and the "new run" cleanup is a hand written list (WorldGame.cs lines 294 to 300).
Fix: bump a version where the sim mutates a building, and let each drawer register its own cleanup with one run scope. Add a test that walks every command that changes a drawn building and asserts the version moved.

### E6. Four readers of content, no shared schema, tests on live data
Symptom: content's check passed while the map failed to load; price edits broke sim tests.
Cause: the sim loader, the bridge, the world and Python each parse JSON themselves. Tests read the live content folder by default (sim-tests/Fixtures.cs line 33).
Fix: the sim's loader is the only reader; it hands a typed catalog to bridge, UI and world. The content check calls the sim loader headless on every map. Tests that assert a behaviour use frozen fixture content; tests on live content assert only invariants.

### E7. Maps and decoration have several producers
Symptom: rocks and firs removed three times; a half done map in his folder.
Cause: the map file, its Python generator and its design file all act as the source; decoration came from content rows, world's mountain dressing and a rim pass (commits touched content/detail.py, PropLayer.cs and WorldGame.Terrain.cs).
Fix: a folder per map with design (source), generated map (output), waves and decor; generators write to a staging folder and a promote step copies only after the sim loader accepts. One decoration producer, content.

### E8. The "generic core" is this game
Symptom: nothing could be lifted into a new game today without taking domes, junk skulls and bosses along.
Cause: abilities of single monsters were added inside sim/Core.
Fix after the jam: abilities as small modules in the game layer keyed by a block in the row; Core keeps grid, movement, combat, logistics.

### E9. Smaller items
- Raw event numbers in World (28) beside 150 named uses; the comment in RenderSnapshot.cs that the World does not reference the sim is no longer true.
- Unity .meta files of new art are often not committed (git status lists dozens untracked under Art/Feel and World/Resources/World/Poses), so import settings such as the animation type are lost on a fresh import.
- Dead looks stay in code for retired kinds (fire_elemental, ice_elemental, ghost, rift_warden).
- 55 Python scripts sit beside the data in content/, many one-off migrations (drop_decor.py, breach_rework.py, tower_tune_range1.py).
- No moving pieces drawing (docs/flow.d2 is absent).
- Start up: only partly verified. The build is sliced by stage and today's commit skips the ground paint on a bare map.

## F. The target shape

Three colours: engine (reusable), game (this game's rules, the glue), pack (the dataset).

```
engine/                       reusable, no game word in it
  core/        ids, random, tick, event buffer, grid, flow field, fog, stores
  logistics/   belts, junctions, recipes, stock, pile
  combat/      units, shots, damage, effects, targeting, walls, traps
  runtime/     commands, check and apply, command log, save, replay, kind registry that loads packs
  view/        render snapshot, map view with one height field, film
  present/     (Unity) the presenter pipeline: presence, crowd, posed look, building, belt, wall, ground, art table, sound player
  uikit/       (Unity) ghost, bar and cards fed by the catalog, the plan pattern
  tools/       headless runner, pack check, pack import and export
game/                         this game only
  rules/       fire, hero, calendar, rifts, tutorial, abilities (dome, charge, junk, breath)
  present/     effects of those abilities, hero look, season look
  ui/          this game's panels
packs/hollowtide/             the dataset
  pack.json                   id, version, schema version, engine version it needs
  things/enemies/bone_clogger/   thing.json, model.glb, poses.json, icon.png, sounds/, source/
  things/buildings/arrow_tower/  thing.json, model files per tier, icon.png, sounds/
  things/items/...
  maps/abbey/                 design.json (source), map.json (generated), waves.json, decor.json
  tables/                     limits, seasons, hero, tech, words, advice, bar
```

One thing definition. The id is the folder name and the primary key; every other file joins on it. The numbers and file names in this example are placeholders to show the shape, not the clogger's real values.

```json
{
  "id": "bone_clogger",
  "type": "enemy",
  "rules":  { "hp": 60, "speed": 2.6, "class": "sapper", "abilities": { "junk": { "everySeconds": 6 } } },
  "look":   { "body": "posed", "model": "model.glb", "poses": "poses.json", "scale": 1.0, "flyHeight": 0,
              "states": { "walk": ["walk_0.00", "walk_0.10"], "windup": ["throw_reaches", "throw_winds"], "strike": ["throw_lobs", "throw_follows"] } },
  "icon":   "icon.png",
  "sounds": { "attack": ["junk_thrown_1.ogg"], "death": ["die_bones.ogg"] },
  "words":  { "name": "Bone clogger", "plural": "bone cloggers", "what": "...", "counter": "..." }
}
```

What a pack contains: the things, the maps, the shared tables, a schema version. Export of one thing is a copy of its folder. Import is dropping the folder in and running one check, which does four things in order: schema of thing.json, every file it names exists, the sim loads the whole pack and every map headless, the matrix tests that loop over all kinds run. On the Unity side an import step fills the art table from the manifests instead of searching file names, and the icon render reads the same manifests. A new game is a new packs folder and a new game folder on the same engine.

## G. Migration, in order and by risk

Now (cheap, high payoff, low risk):
1. A thing completeness check, no Unity. Extend content/audit.py into one table: for every kind, row present, sim loads it, model, pose table copy in sync, icon, sounds, Book line, used by a wave, which drawer. Run it before any build. Risk: none, read only.
2. Freeze the number of enemy drawers. No seventh hand written posed drawer: the next posed monster goes through one generic posed walker fed by a spec row (the FlyerSpecs idea, with walk, windup, strike and recover sequences in the pose file). The six that work stay as they are. Risk: low, new code beside old.
3. One run scope. Each drawer registers its own cleanup and gets kind numbers through one helper that is tied to the run; delete the list at WorldGame.cs lines 294 to 300. Risk: low, mechanical.
4. Staging for content and maps. Generators write to a staging folder; promote only after a headless "load every map with the sim" passes. Risk: low.
5. Tests on frozen content for anything that asserts a price or a count. Risk: low.
6. One upgrade ladder in the data: a check that refuses a row with both "tiers" and level arrays, and drop the arrays from rows that have tiers. Risk: low in content, code stays for now.
7. Commit the .meta files of exported art and pose tables. Risk: low.
8. A version test for the snapshot: every command that changes a drawn building must move BuildingVersion. Risk: none.

After the jam:
- Move the look registry fully into data and rebuild the presenter as one pipeline; retire the per kind drawers into it.
- One content loader with a typed catalog for bridge, UI and world.
- One height field from the sim's view.
- Abilities out of sim/Core; the engine and game split made real; the pack format and its import and export.
- Split WorldGame and UiGameBridge by concern; move the proof scenes into their own assembly.
- Remove Reinforce and the level arrays in code.

Do not touch before the deadline:
- The inside of sim/Core (belts, tiles, combat) and the save format.
- The layout of RenderSnapshot and the crowd baking.
- Folder or assembly renames (the sim copy step, the owner hook and the build scripts all know the paths).
- The six posed drawers and the bosses that work today.
- The Main scene.

## Sources and method

Read: docs/CONTRACT.md (sections 1 to 7c), docs/DESIGN.md (the 11 Nov height rule and audit sections, the last 120 lines), CHANGELOG.md (19 Nov entry), tools/headless/README.md, the hollowtide-add-to-game skill and its enemy and tower files, the asmdef files, Tables.cs, Stores.cs type list, RenderSnapshot.cs, SnapshotFiller.cs, MapView.cs, Ground.cs, EnemyPresence.cs, PosedLook.cs, WorldGame.Clogger.cs, parts of WorldGame.cs, ContentSource.cs, GameMaps.cs, Fixtures.cs, audit.py. Counts come from small read only scripts over the C# files (comment lines skipped, the sim copy inside Unity skipped) and from git log since 17 Nov with commit subjects matched by keyword, so a commit that did not name the thing in its subject is not counted. No Unity, no build, no test run.
