# The contract between the workers

This is the one document every worker session reads before touching code. It says who owns which folder, how the pure simulation and the Unity screen talk, and what shape the content files have. If a worker needs something that is not here, it asks shift-game-design, which edits this file; nobody extends the contract alone.

Design: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md (the decisions log at the top is the law). Drawings: http://127.0.0.1:8790/review/ (make docs-serve).

## 1. Who owns what

| Session | Owns (and only this) | Never touches |
|---|---|---|
| shift-sim | sim/ (Hollowtide.Sim, pure C#), sim-tests/, tools/headless/ | unity/, content/ (reads it, never edits it) |
| shift-world | unity/Assets/Hollowtide/World/ (the Main scene, models, shaders, effects, sound playback), unity/Assets/Hollowtide/Bridge/ (the glue that runs the sim and reads its state) | sim/, content/, unity/Assets/Hollowtide/UI/ |
| shift-ui | unity/Assets/Hollowtide/UI/ (prefabs, the UI scene, input that becomes commands) | the Main scene, sim/, content/ |
| shift-content | content/ (except sounds.json), unity/Assets/Hollowtide/Art/ (imported packs, textures; not Art/Audio/ and Art/Feel/ since 5 Nov), docs/map/ | sim/, unity scenes, UI prefabs |
| shift-feel (from 4 Nov, revived 5 Nov, brief docs/briefs/BRIEF-feel.md) | unity/Assets/Hollowtide/World/Feel/ and unity/Assets/Hollowtide/Art/Feel/ (animations and item flights on the hooks in World/Game/FeelHooks.cs and FeelHooks.md: gather swings, the full sign, building rhythm, per material piles, items flying in and out, hopper shrink and refill) | everything else; asks shift-world for a new hook rather than reading their renderers |
| shift-sound (from 5 Nov, brief docs/briefs/BRIEF-sound.md) | unity/Assets/Hollowtide/Art/Audio/ (the clips), content/sounds.json (which clip on which event), docs/sound/ (choice pages) | everything else; playback code is shift-world's, asked through shift-game-design |
| shift-game-design | docs/, CHANGELOG.md, TODO.md, this file, the moving pieces drawing | code |

Git: one branch, main, one shared checkout. Each worker commits only files in its own folders, with a plain message, no AI attribution lines. Nobody pushes; shift-game-design pushes after review. Nobody creates a branch or a worktree. If two workers must change the same file, they ask shift-game-design. Since 5 Nov this is enforced by git itself: the pre-commit hook in .githooks (core.hooksPath) refuses a commit whose staged files span more than one owner's area (sim, ui, world, content, playtest, design), so a sweep like `git commit -a` from the shared staging area cannot carry another owner's files. Commit by explicit paths. `make owner-check` lists past offenders since a date. Only shift-game-design may set HOLLOWTIDE_OWNER_OVERRIDE=1 for a deliberate joint commit.

Unity scenes are merge poison. The Main scene belongs to shift-world alone. shift-ui builds everything as prefabs plus its own UI.unity scene for testing, and shift-world drops the one UI prefab into Main.

## 2. Two assemblies, one wall

- Hollowtide.Sim: a plain C# class library (netstandard2.1 so Unity and dotnet both load it). It references nothing from UnityEngine, ever. It is built and tested from the command line with dotnet (sim-tests/, xunit) and also compiled by Unity from source through an asmdef that forbids UnityEngine.
- Unity (world, UI, bridge) references Hollowtide.Sim and talks to it through two doors only: `sim.Apply(command)` in, `sim.State` out, plus the events `sim.Tick()` returns. Nothing in Unity computes gameplay. If the screen needs a number the sim does not expose, it asks for it to be added to State, it does not compute it.

How Unity sees the sim (settled 3 Nov, amended the same evening after a half written sim broke every Unity build): Unity compiles a COPY of sim/Core and sim/Game at unity/Assets/Hollowtide/Bridge/Sim/, written by `make sim-sync` (gitignored). Amended 4 Nov after three builds were refused because a sync copied a half edited working tree mid-build: `make sim-sync` copies from a COMMIT (git archive; `SIM_REF=<hash>`, default HEAD), never from the working tree, and only shift-world runs it, right before a build, with the hash shift-sim announced; the file Bridge/Sim/SYNCED_FROM says which. shift-sim runs `make sim-check` (dotnet test only, no copy) before committing, commits, then tells the hash. So shift-sim can have a broken tree for an hour without stopping shift-ui or shift-world. A fresh clone runs `make sim-sync` once before opening Unity. The earlier symlink is gone.

Every Unity folder has its own asmdef (Hollowtide.UI, Hollowtide.World, Hollowtide.Bridge, plus Editor and Test ones), so a broken file blocks only its own folder, never Assembly-CSharp for everyone. JSON: sim/Core has no JSON at all; sim/Game reads content with Newtonsoft.Json (the NuGet package under dotnet, Unity's com.unity.nuget.newtonsoft-json inside Unity, same assembly name, so the asmdef reference is the same). Content in the build: an editor script copies content/**/*.json into unity/Assets/Hollowtide/Bridge/Resources/Content/ before each build (gitignored, the truth stays in content/). Commands from the UI go through one `ISender.Send(object command, Action<bool, string> callback)`; the callback runs on the main thread, because on desktop the sim ticks on its own thread.

Determinism: one thread, fixed tick, seeded random, no iteration over Dictionary order for anything that affects outcome (use lists sorted by id). Same seed plus same command list gives the same run. The headless runner proves it by playing a recorded run twice and comparing the final state hash.

## 2b. Two layers inside the sim, so the next game reuses it

Yassine wants units, shots, belts and pathing to carry into other games (a live strategy game, a different tower defense). So the sim is two folders and two assemblies, and the wall between them is a vocabulary test.

- `sim/Core/` (assembly Hollowtide.Core, later renamed when it moves out): everything a strategy or tower defense game needs and nothing this game invented. Tick loop and ids, seeded random, the grid and spatial buckets, the flow field pather, pools and free lists, units with stats and orders and target rules, combat (projectiles, damage kinds, status effects, armour, resist and immune tables), buildings with inputs, hoppers and recipes, belts and splitters and items, a generic "pile" economy, fog, a generic wave spawner that takes a schedule, events. All of it driven by data tables passed in at creation, none of it reading JSON files itself.
- `sim/Game/` (assembly Hollowtide.Game): this game's rules written on top of Core. The Hearthfire and its level, the hero with his stack and bow and sword and aura, the calendar with dusk and seasons and the frozen lake, rifts and wardens and outposts, the tower feed tables, the JSON loaders that turn content/ into Core tables, the win and lose conditions.

The test: a Core file may not contain the words Hearthfire, hero, rift, season, dusk, outpost, lapis, Hollow or any tower name. If it does, the code is in the wrong folder. Core gets its own tests that build a tiny fake game (two unit kinds, one tower kind, one belt) without any Hollowtide content.

Same idea on the Unity side: `unity/Assets/Hollowtide/World/Core/` holds the generic pooled renderers (instanced meshes for items and projectiles, a unit renderer that maps a state slot to a pooled model, a belt renderer, a fog renderer, a health bar layer) that only know Core state shapes; `unity/Assets/Hollowtide/World/Game/` holds the Hearthfire, the hero, the season look and anything with a Hollowtide name on it. The UI follows the same split (a generic placement ghost and build bar fed by a table, this game's bar contents).

Not a reason to over build: a thing is generic when it has two users or is obviously about to, not because it could be. Write it for Hollowtide first, then move it to Core when it has no game word in it.

## 3. Units of measure

- Positions are metres, `Vec2(x, y)`, y points north on the map, the Hearthfire at the map centre. Unity maps x to X and y to Z.
- Time: 20 ticks per second. `Tick()` advances 1/20 s. The screen may call it more or less often (speed 1, 2, 3, pause).
- Ids are `int`, unique across every kind of thing for the whole run, never reused.
- Angles in degrees, 0 is east, counter clockwise.

## 4. Commands (screen to sim)

```csharp
abstract record Command;
record PlaceBuilding(string kind, Vec2 pos, int rotation) : Command;       // rotation 0, 90, 180, 270
record PlaceBelt(List<Vec2> points) : Command;                              // a polyline, straight and 90 degree corners only, the sim splits it into pieces
record PlaceSplitter(Vec2 pos, int rotation) : Command;
record PlaceWall(Vec2 from, Vec2 to, string kind) : Command;                // kind: palisade, stone, gate
record Remove(int id) : Command;                                            // dismantle: refunds the full cost to the pile (items in a hopper or on a removed belt go to the pile too)
record SetTargetRule(int id, TargetRule rule) : Command;                    // Strongest, ClosestToHearthfire, Weakest
record SetRally(int barracksId, Vec2 pos) : Command;
record HeroMove(Vec2 pos) : Command;
record HeroGather(int nodeId) : Command;
record HeroLoad(int storehouseId, string item) : Command;                   // up to hero.stackMax of one item
record HeroUnload(int targetId) : Command;                                  // a tower, the Hearthfire, a barracks, a storehouse
record HeroToggleWeapon() : Command;                                        // bow <-> sword
record HeroSteer(Vec2 direction) : Command;                                 // the phone stick: walk that way while held, zero stops; any other hero command takes over. Our own people are stopped by walls (not gates) and by unfrozen water, never by buildings. State.Ring is the ring the run loaded (the map's maxRing if set).
record HeroCallUnits(float radius) : Command;                               // units within radius follow the hero
record HeroReleaseUnits() : Command;
record SetSpeed(int speed) : Command;                                       // 0 pause, 1, 2, 3
record GrowHearthfire() : Command;
record Rebuild(int id) : Command;                                           // a wrecked building back at HALF its cost (clearing it refunds half); reasons no_target, not_a_ruin, not_enough_<item>; raises BuildingPlaced with Other 1                                         // spend the next level's wood from the pile; reason not_enough_wood or max_level
record Restart(int seed) : Command;

// Queries (read only, answered like Check, 4 Nov): sim.RouteBelt(fromBuildingId, toBuildingId) returns the shortest axis-aligned polyline from the nearest free output socket of one building to the nearest free input socket of the other, round buildings, walls, water and other belts, or an empty list with a reason (no_output, no_input, no_route). sim.Sockets(buildingId) lists each socket as (pos, side, kind in or out, free). Building rows in content carry "inputs" and "outputs" as sides (north, east, south, west) for rotation 0; rotation turns them.

// Admin commands (asked by Yassine 3 Nov evening). Real commands in the sim, so a bot or a test can use them too.
// The UI shows them in an admin panel toggled with the backquote key, present in every build for the jam.
record DebugSpawnEnemy(string kind, int riftIndex, int count) : Command;   // riftIndex -1 means every open rift; works day or night; one click = one unit per rift
record DebugSpawnUnit(string kind, Vec2 pos, int count) : Command;         // our side
record DebugGive(string item, int count) : Command;                        // into the pile
record DebugSetPhase(string phase) : Command;                              // Day, Dusk, Night: jump now
record DebugSetSeason(string season) : Command;                            // Summer, Winter
record DebugSkipNight() : Command;                                         // kill every enemy and go to dawn
record DebugFireImmortal(bool on) : Command;                               // the Hearthfire cannot go out
record DebugRevealAll(bool on) : Command;                                  // no fog
record DebugKillAllEnemies() : Command;
record DebugHeroGodMode(bool on) : Command;
record DebugFillHoppers() : Command;                                       // every tower full of its first feed
record DebugSetSpawnRate(string kind, float perMinute) : Command;          // endless flow of that kind, live, 0 stops it; works on any map (on the first map it adds to the nightly waves)                                         // handled by the bridge, not the sim: a new Sim on the same map, UI back to day 1
```

`Apply` returns `Result(bool ok, string reason)`. Reasons are short stable strings the UI can show: `not_enough_wood`, `blocked`, `out_of_fog`, `not_a_node`, `night_no_build` (building is allowed at night in version 1, so this one is reserved), `stack_full`, `wrong_item`.

Belt rules (3 Nov evening): a belt may only end in a building that takes input (reason `no_input` otherwise) and only start from a building that gives output or from nothing (reason `no_output`); a belt that ends in the open stops and fills up; buildings that take no input have no socket in the UI.

Rules the sim enforces, so the UI does not have to: cost taken from the pile at placement; placement only inside revealed fog; free placement but no overlap with another building, a node or water; belts may cross nothing but ground and gates; a belt endpoint touching a building with an input connects to it.

## 5. State (sim to screen)

`sim.State` is a read-only VIEW over the sim's live arrays, valid until the next `Tick()`. It allocates nothing: the lists below are spans or array segments over struct-of-arrays stores with fixed capacity and free-list slots, and an id is one int that packs generation, kind and slot (so ids are never reused and lookup is two bit operations). The screen must not keep references across ticks; on desktop the bridge copies a small render snapshot into a double buffer at the end of each tick. Details, numbers and the week one benchmark: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/PERFORMANCE.md, which every worker reads before writing the first line of sim/ or World/.

Caps are data: content/limits.json holds maxEnemies, maxProjectiles, maxBeltItems, maxUnits with a desktop profile and a web profile (the web build is single threaded and 2 to 3 times slower), plus what happens at a cap (spawns delayed and counted, projectiles become instant hits, extractors stall).

```csharp
class State {
  Clock clock;            // tick, day (1..), phase (Day, Dusk, Night), secondsLeftInPhase, season (Summer, Winter), speed
  Dictionary<string,int> pile;     // item -> count in the global pile
  Hearthfire hearthfire;  // pos, level, unitCap, lit, hpOfTheRingAroundIt
  Hero hero;              // pos, facing, hp, weapon (Bow, Sword), stack (item, count), stackMax, state (Idle, Walking, Gathering, Loading, Unloading, Shooting, Dead), respawnIn
  List<Node> nodes;       // id, kind (woods, quarry, iron, coal, copper, lapis, silver), pos, radius, remaining, occupiedBy (building id or 0)
  List<Building> buildings;   // id, kind, pos, rotation, hp, maxHp, hoppers (one per accepted input item: item, count, max; a tower shows the one it is firing), progress (0..1 for refiners and barracks), targetRule, rally, inputItemAccepted (list). Several belts may end in one building; a two-input recipe (iron arrows, pots, units) fills two hoppers.
  List<BeltPiece> belts;      // id, from, to (two Vec2, a straight piece), items (list of (item, t 0..1 along the piece)), speed
  List<Splitter> splitters;   // id, pos, rotation, items (same shape)
  List<Wall> walls;           // id, from, to, kind, hp, maxHp
  List<Unit> units;           // id, kind (archer, knight, pyromancer), pos, facing, hp, maxHp, state, targetRule, followingHero
  List<Enemy> enemies;        // id, kind, pos, facing, hp, maxHp, state (Walking, Attacking, Dying), effects (Burning, Slowed, Frozen, Stunned), targetId
  List<Projectile> projectiles;  // id, kind (arrow, ironArrow, fireArrow, flame, frost, arc, holyPulse, rock, firePot, icePot), pos, velocity, targetId
  List<Rift> rifts;           // id, pos, open, wardenId, visible, nextWave (list of (enemyKind, count)) only when visible
  List<Outpost> outposts;     // id, pos, radius
  Fog fog;                    // width, height, cellSize, origin, States (one byte per cell: 0 never seen, 1 seen before, 2 in sight now), version
  Dictionary<string,int> stats;  // enemiesKilled, itemsProduced, towersLost, for the end screen
}
```

Fog, three states (decided 2026-11-04). `State.Fog.States` is one byte per fog cell (2 m), row by row from the lower left corner: 0 never seen, 1 seen before, 2 in sight now. Sight comes only from the hero, every standing building (each kind's `revealRadius`, the Hearthfire by its level, a wreck sees nothing) and every unit (its `revealRadius`), recomputed every 5 ticks, so a place everyone left drops back to 1. `State.Fog.Version` goes up whenever any cell changes. What the screen may show: in a 0 cell nothing at all (no ground, node, ruin, rift, building or enemy); in a 1 cell the ground and what stands there, no enemies, units or moving items; in a 2 cell everything. Helpers: `State.FogAt(pos)`, `State.InSight(pos)` (for enemies and projectiles), `State.NodeKnown(node)`, and `Known` on each rift and ruin (true once its cell has been seen; the lists keep every rift and ruin so indices and ids stay stable, the bridge filters on `Known`).

Terrain mask, what is drawn is what blocks (decided 2026-11-04). The sim walks, routes and builds on its path grid, `State.Grid`: `CellSize` 2 m, `Origin`, `Width`, `Height`, and per cell `Terrain` (0 ground, 1 water, 2 water that freezes, 3 rock, 4 forest), `level` (plateau number, 0 for low ground) and `ramp`. A cell is blocked for walkers and units when `Grid.SolidTerrain(terrain, State.LakesFrozen)` is true; a step between two cells of different `level` is a cliff unless one of them is a ramp. A map polygon (mountain, forest, water, plateau) marks exactly the cells whose centre lies inside it, so the polygon is NOT the blocked shape: the world draws rock and forest on the cells whose terrain is 3 or 4 (each a 2 m square from `Origin + (x, y) * CellSize`), with any decoration kept inside those squares. No walker, unit or the hero passes between two blocked cells that touch only at a corner.

Hero walk order. `HeroMove(pos)` is never refused for being blocked or in the fog: he walks to `pos` when he can reach it, otherwise to the middle of the reachable cell closest to it, and stops there. `State.Hero.MoveTarget` is where he will stop (valid while `HasMoveTarget`), for the click marker.

Walls are 0.5 m thick (decided 2026-11-04): `World.WallThickness`. Every path cell the band (the line plus a quarter metre each side) touches is blocked for walkers and units, so draw walls 0.5 m wide centred on the line. The line itself may not cross a building's inside but may run along its side; the band then lies over the building's edge, where both block anyway.

Belt merge (decided 2026-11-04): a 1 m building, `PlaceBuilding("belt_merge", pos, rotation)`, kind `belt_merge` in `State.Buildings` (role Merge). At rotation 0 it takes belts on north, east and west and gives on south; rotation turns it clockwise like any building. It holds nothing: each time its output belt has room for one more item, it takes the item waiting at the end of the next input belt in turn (inputs with nothing waiting are skipped), so full inputs share the output equally and a lone input passes untouched. Its sockets are on half metre points; belt ends snap onto them. Draw it with the building renderer.

Belt tiles (decided 2026-11-04): `State.BeltTiles` lists every belt as 1 m tiles: Pos, FromSide, ToSide (0 north, 1 east, 2 south, 3 west), IsCorner, SideJoin, OpenEnd, PieceId. A tile stores only where its items leave; its look comes from its feeders (behind: straight; one side: curve; behind plus a side: straight with a side join). `PlaceBeltPiece(pos, toSide)` lays one tile; Check and Apply return `Result.Tiles`, the new tiles (IsNew) and the existing ones whose look changes.

Command log (decided 2026-11-04, for replaying a player's game headless). One JSON object per line. The first line is the header, `{"seed": 1, "map": "first.json", "ring": 0}`; every following line is one applied command with the tick it was applied before: `{"tick": 1234, "cmd": "PlaceBelt", "args": {"Points": [{"x": -8, "y": 10}, {"x": -8, "y": 6}]}}`. "cmd" is the command's type name in Hollowtide.Game, "args" its fields by their names (Vec2 as {"x", "y"}, optional fields such as PlaceBuilding's Material included). Write it with `CommandLog.Header(seed, map, ring)` and `CommandLog.Line(sim.TickCount, command)` right where the command is applied, so the format never drifts; `tools/headless replay <file>` (`dotnet run -c Release --project tools/headless -- replay <file>`) replays it on the same map, ring and seed, prints each refusal with its reason, then the belts with their links, the forks, the buildings and the world hash. Watchable test scenes (5 Nov) write the same format to docs/playtest/replays/<Scene>.jsonl with a last line {"tick", "assertions": [...], "hash": "16 hex"}; the hash depends on the sim and the content, so the files change when either changes a scene; `make watch TEST=<Scene>` plays one in the app (-replay) and `make sieve` replays every run log and prints the most common refusals.

Events returned by `Tick()`, for sound and effects only, never for gameplay:

`BuildingPlaced(id)`, `BuildingDestroyed(id, kind, pos)`, `ShotFired(fromId, projectileKind, pos)`, `Hit(targetId, amount, kind, pos)`, `Died(id, kind, pos)`, `ItemArrived(buildingId, item)`, `ItemProduced(buildingId, item)`, `HeroLoaded(item)`, `HeroUnloaded(item, targetId)`, `PhaseChanged(phase)`, `SeasonChanged(season)`, `WavePreview(riftId)`, `WaveStarted(riftId, count)`, `HearthfireLevel(level)`, `HearthfireOut()`, `RiftClosed(id)`, `HeroDied()`, `HeroRespawned()`, `RunWon()`, `RunLost()`.

### 5t. One tile for everything built (decided 5 Nov, shapes from shift-sim, steps 1 and 2 of the rework)

The tile is the unit of the game and the only word for size on screen. World coordinates stay Vec2 and one tile is 2 world units (`GameContent.TileSize`, the one place that says it), so drawing code keeps its scale; nobody says metres to the player.

- Positions: commands may send any point, the sim snaps it. `sim.SnapTile(p)` gives the centre of the tile under p. `sim.SnapBuilding(p, size)` gives where a building stands (an instance call now). Tile centres sit on odd world numbers; the 2 by 2 Hearthfire centres on a tile corner, on even numbers. SnapPoint, SnapBeltPoint and every half-metre rule are gone.
- `PlaceBelt(points)`: tile centres, legs north, south, east or west. Every tile walked is laid, ends included, except a first or last point on a building, fork or belt, which is not laid over: the belt leaves or arrives there. So a drag from a camp's tile to a tower's tile lays only the tiles between. In the middle: a fork is passed through, a building is blocked, another belt is belt_crossing. A first tile that is an open end turns to carry on. A last tile on empty ground beside a taking side or a fork turns into it. Reasons: bad_shape, blocked, belt_crossing, no_input, rock, forest, cliff, out_of_fog, not_enough_x. One id per tile; Result.Id is the first new tile. Result.Points runs in flow order, Result.Reversed as before. BeltRoute.Points are tile centres, first on the start tile and last on the goal tile; it may start and end inside a building's tile.
- `PlaceBeltPiece(pos, toSide)`: only the tile at pos, not a step ahead. An open tile placed on again turns; otherwise belt_crossing. Result.Tiles as before.
- `State.Belts`: one entry per tile, fields Cell, Pos, In, Out (sides); From and To are the middles of the in side and the out side, Length one tile. A corner is From, Pos, To. `State.BeltItemPosition` follows the curve. `State.BeltTiles`: one per tile, OpenEnd is a flag on the tile, no extra half tile.
- Forks: `PlaceSplitter(pos, rotation)` on a tile; dropped on a belt tile it replaces it (its items and price go to the pile). Same for a merge, auto-turned, no_fit when it cannot fit. Splitter gains Cell; IntoBuilding is gone, replaced by Into[] and IntoCount (a fork can touch several buildings). Splitter.Next are the touching forks. Check's Links as before.
- Building: OutPieces, OutPieceCount, OutSplitter, OutInto are gone, replaced by OutWays[] and OutWayCount (Kind BeltStart, BeltSide, Fork, Building; Slot).
- Sockets: `sim.Sockets(id)` and `GameContent.Sockets(kind, rotation)` keep their shape: a side, In, Free. Pos is the side's middle, Free means the tile beside that side is empty. NearestSocket, SocketsNear and SnapBeltEnds are gone. World helpers for the ghost: BeltOn, ForkOn, BuildingOn, TileEmpty, TakesOn, GivesOn, TileSays.
- Linking (sim, 12 Nov, belt rule 2, asked by Yassine after belts kept attaching to things beside them): a belt tile takes from one side only, the side it was drawn from (BeltPiece.DrawnInPlus1), and never turns by itself. It gives only out of its Out side. A belt joins something only through its first tile (drawn out of it) or its last tile (drawn into it): a line started inside a building or a junction takes from it, even if its first tile turns sideways; a line started on a belt's open end carries that end on; a last tile pointing at a building or a junction feeds it; a belt's last tile pointing into another belt's back or side feeds it (side joins work since 9 Nov, the 5 Nov rule is withdrawn; on a side its items take turns with those already there; not head on, not onto a bridge's side). Nothing that only stands beside a tile feeds it or takes from it, so two belts that are not drawn into each other may run side by side past any input or output: a belt that only runs past another, without its last tile pointing into it, never joins it; a junction dropped on a tile joins belts there. A building put up beside a belt's open end does not turn that end. A game begun before 12 Nov keeps the joins it was built with: its log replays the old rule up to the BeltRuleTwo line written when it was first resumed on a later build, and every belt laid after follows rule 2. Remove on something already coming down is refused (already_coming_down); CancelTakeDown(id) calls a take-down off (not_coming_down when nothing is coming down); State.TakeDownProgress(id) is above 0 while it comes down. A merge is refused on a tile with a tree (blocked) even though belts lay over trees. Forks and merges hold a short queue of items that cross the tile at belt speed (Splitter.Crossing, State.ForkItemPos; Building.Crossing, State.MergeItemPos). The core takes everything into the pile; GrowHearthfire pays the whole bill from the pile (Reason not_enough_x with Result.Missing when short), Bill lines carry Delivered as what the pile holds. Walls lay the edges they can and skip refused ones; map key startLevel; ruins give only what the level has opened.
- Walking: belts, forks and merges do not block; towers, refiners, camps and walls do.
- Walls (step 3, sim ecb0506): `PlaceWall` and its Plan hold one piece per tile edge, ends snapped to tile corners with Grid.SnapCorner; lines run north, south, east or west only (a diagonal is bad_shape). `State.Walls` is one entry per edge, new fields Cell and North. A plan piece skipped over an existing wall has status SkippedBuilding with BuildingId 0. A line along a belt is allowed; across one it lays a one-edge gate; a gate is always one edge. Each edge has its own hit points. Walkers stop at a wall and break it, a sealed box makes them break the weakest edge, nobody crosses a wall corner, units pass gates, belts run through gates.
- Still in world units until step 5 (with shift-content): nodes, ranges, speeds, wall prices.
- Content now: a new key "tiles" on a building row, default 1, the Hearthfire 2 (the sim assumes that until the key exists); "size" is ignored. "costPerTile" replaces "costPerMetre" on the belt, 0.5; splitter cost 1 wood. The fixture and rings need no change yet; the full key list comes at step 5. Price rounding: the pile keeps a running half wood so single tiles at 0.5 add up right (shift-sim, step 5).

## 6. Content files (shift-content writes, shift-sim reads)

All under content/, JSON, one file per kind, every number a float or int, no code. The sim loads them at `Sim.Create(map, content, seed)`. shift-sim keeps a schema check in sim-tests that fails when a file breaks shape, so shift-content runs `dotnet test` before committing content.

The files in content/ are the truth for shapes from 3 Nov on; the examples below are older sketches. Confirmed changes shift-content made (shift-sim reads the real files, content/NOTES.md explains the numbers, content/check.py proves the counter matrix):
1. Every tower feed carries `damageKind` (physical, pierce, fire, frost, lightning, holy, rock). `resist`, `immune` and `weakTo` on enemies are keyed by damage kind, never by projectile.
2. Optional feed fields: `effectSeconds`, `splashRadius`, `coneDegrees`, `chain`. Towers may have `minRange` (catapult 5). Holy tower has `wallRepairPerSecond`.
3. Every refiner and the barracks use `recipes`, a list, never a singular `recipe`.
4. `hearthfire.levels` is a list of `{level, woodToReach, unitCap, revealRadius}`. `outpost` has `revealRadius` and `seesRiftWithin`.
5. Enemies have `ring`, `size`, `targets` (hearthfire or extractor), `ignitesOnTouch`, `freezesTowerSeconds`, `spawns {enemy, everySeconds, count}`, `boss`. Every item, building, enemy and unit has `ring` (1, 2 or 3) so a ring 1 build filters on it.
6. waves.json counts are already grown per night and are per rift; `nightlyGrowth` applies only past the listed nights; `spawnOverSeconds`; `bossRift` indexes the map's rifts.
7. hero.json adds `bowShotsPerSecond`, `swordHitsPerSecond`, `bowDamageKind`, `swordDamageKind`, `loadSecondsPerItem`, `revealRadius`.
8. Map positions in metres with the Hearthfire at (0,0), x from -width/2 to width/2. Nodes carry `purity` (0.5, 1, 2) and an `id`; water has `freezes`; rifts and ruins have ids; a ruin `reward` is an item map.
9. Arrow tower fires 1 a second so one fletcher (60 arrows a minute) feeds exactly one tower.
10. limits.json as above.
11. `resist` is the share of damage REMOVED (0.25 means the enemy takes 75 percent). `immune` is a list of damage kinds that do 0. `weakTo` multiplies.
12. Enemies may have `stationary` (never moves), `targets: "none"` (attacks nothing) and `guardsRift` (sits at its rift; killing it closes the rift). The rift warden is `rift_warden`, ring 2.
13. Ring 0 exists: the arrow tower slice. A drill refuses a node whose item is above the ring (reason `unknown_kind`).
14. content/rings.json holds, per ring, a patch for each content file (ring 0 only numbers live there, ring 1 and up are the plain files). When the sim builds content for ring N it applies rings.json["N"] if present: objects merge key by key, anything else (a number, a list) is replaced whole. Reference: content/ring_view.py writes the merged view.
15. maps carry `startPile` (for example `{"wood":40,"stone":20}`); the sim defaults to that when the field is missing.

Settled with shift-sim on 3 Nov:
- Events are one struct `SimEvent {Type, Id, Kind, Other, Amount, Pos}` in a fixed buffer, with one enum `Hollowtide.Game.EventType` for Core and Game events. Names come from State tables (`state.ItemName(i)`, `state.EnemyKindName(i)`), the screen never carries strings per event.
- Belt polylines are axis aligned (each segment straight north, south, east or west) or Apply returns `bad_shape`. Further reasons: `unknown_kind`, `not_removable`, `hero_dead`, `stack_empty`, `not_a_storehouse`, `no_target`.
- State has `outcome` (Running, Won, Lost).
- Wrecks (3 Nov night): a destroyed building stays in State.Buildings with Wrecked true (same id, kind, place, rotation, hp 0, empty) and its id is listed in State.Wrecks. Rubble: enemies walk over it, placing on it answers blocked. Rebuild(id) at the normal cost, Remove(id) for the full refund. State.Ruins is the map's loot spots, not wrecks. Events: BuildingDamaged (id, amount since the last one, at most one per second per building; buildings no longer raise Hit), BuildingDestroyed when it becomes a wreck, BeltDestroyed (Kind 0 belt piece, 1 splitter).
- Walls for walkers: a time cost per enemy kind (hp over the enemy's damage per second, against its walking speed); kinds within 10 percent share a flow field; fields refresh only when something is placed or destroyed.

Settled with shift-ui on 3 Nov:
- `sim.Check(command)` returns the same `Result` that `Apply` would, without changing anything, callable on the current snapshot, so the placement ghost can go green or red while the mouse moves. If a check is too costly for a command kind, it returns `ok` with reason `unchecked` and the real answer comes from Apply.
- `Result` carries an optional `refund` (item to count) on a successful Remove, so the UI can show what came back.
- Building state carries `fedPercent` (0 to 100: shots the belt delivers against shots the tower could fire, over the last 10 seconds).
- Building costs for the bar come from content/buildings.json through a catalog the bridge fills; the UI never hardcodes a cost.
- All player input is shift-ui's, hero included: click the ground to move him, click a node to gather, keys to load, unload, toggle bow and sword, call and release units. shift-world's proof scenes keep their own input only as art review tools, never in Main.

items.json
```json
{ "wood": {"color":"#8a5a2b","raw":true}, "iron_ore":{"color":"#7a4a2a","raw":true}, "iron":{"color":"#4b5563","raw":false}, "arrow":{"color":"#8a5a2b","raw":false} }
```

buildings.json (towers, refiners, storehouse, barracks, drill, hearthfire, outpost)
```json
{
  "arrow_tower": { "cost": {"wood":10,"stone":10}, "hp": 200, "size": 2.0, "kind":"tower",
    "hopperMax": 10, "range": 9.0, "hitsAir": true,
    "feeds": {
      "arrow":      {"projectile":"arrow",     "damage": 8,  "shotsPerSecond": 1.5, "effect": null},
      "iron_arrow": {"projectile":"ironArrow", "damage": 14, "shotsPerSecond": 1.5, "effect": "pierce"},
      "fire_arrow": {"projectile":"fireArrow", "damage": 8,  "shotsPerSecond": 1.5, "effect": "burn"}
    } },
  "forge": { "cost": {"stone":15}, "hp": 150, "size": 2.0, "kind":"refiner", "recipe": {"in": {"iron_ore":1}, "out": {"iron":1}, "seconds": 2.0} },
  "fletcher": { "cost": {"wood":15}, "hp": 150, "size": 2.0, "kind":"refiner", "recipes": [ {"in":{"wood":1},"out":{"arrow":2},"seconds":1.5}, {"in":{"wood":1,"iron":1},"out":{"iron_arrow":2},"seconds":2.0}, {"in":{"arrow":1,"coal":1},"out":{"fire_arrow":1},"seconds":1.0} ] },
  "drill": { "cost": {"wood":10,"stone":5}, "hp": 100, "size": 2.0, "kind":"extractor", "secondsPerItem": 1.0 },
  "storehouse": { "cost": {"wood":20}, "hp": 300, "size": 3.0, "kind":"storehouse" },
  "barracks": { "cost": {"wood":30,"stone":20}, "hp": 300, "size": 3.0, "kind":"barracks", "recipes": [ {"in":{"wood":5,"iron":5},"unit":"archer","seconds":20} ] },
  "belt": { "costPerMetre": {"wood":1}, "speed": 2.0, "spacing": 0.6 },
  "splitter": { "cost": {"wood":5,"iron":2} },
  "walls": { "palisade": {"costPerMetre":{"wood":2},"hp":100,"burns":true}, "stone": {"costPerMetre":{"stone":3},"hp":400}, "gate": {"cost":{"wood":10},"hp":150} }
}
```

enemies.json
```json
{ "runner": { "hp": 30, "speed": 4.0, "damage": 5, "attacksPerSecond": 1, "flies": false, "ethereal": false, "armor": 0,
    "resist": {"frost": 1.0}, "immune": [], "weakTo": {"arrow":1.5,"flame":1.5,"frost":1.5} } }
```
Damage kinds: `physical, pierce, fire, frost, lightning, holy, rock`. `immune` lists kinds that do 0. `weakTo` multiplies.

waves.json
```json
{ "nightlyGrowth": 1.2, "nights": [
  {"night":1, "perRift":[{"enemy":"runner","count":8}]},
  {"night":2, "perRift":[{"enemy":"runner","count":10},{"enemy":"bat","count":3},{"enemy":"fire_elemental","count":2}]},
  {"night":3, "perRift":[{"enemy":"runner","count":12},{"enemy":"husk","count":4}], "boss":"rift_mother"} ] }
```

seasons.json
```json
{ "daySeconds":120, "duskSeconds":20, "nightSeconds":120, "nightsPerSeason":3,
  "seasons": { "summer": {"dayScale":1.0,"nightScale":1.0,"woodsRegrow":true,"lakesFrozen":false,"unitSpeedScale":1.0},
               "winter": {"dayScale":0.75,"nightScale":1.25,"woodsRegrow":false,"lakesFrozen":true,"unitSpeedScale":0.8} } }
```

hero.json: `speed, hp, stackMax, auraRadius, auraSpeedBonus, bowDamage, bowRange, swordDamage, swordRange, gatherSecondsPerItem, respawnSeconds`.

limits.json
```json
{ "desktop": {"maxEnemies":2000,"maxProjectiles":3000,"maxBeltItems":5000,"maxUnits":200,"ticksPerFrameCap":4},
  "web":     {"maxEnemies":1200,"maxProjectiles":2000,"maxBeltItems":3000,"maxUnits":120,"ticksPerFrameCap":2},
  "atCap": {"spawns":"delay_and_count","projectiles":"instant_hit","extractors":"stall"} }
```

maps/first.json: `width, height, hearthfire {pos}, nodes [{kind,pos,radius,amount}], water [{polygon}], rifts [{pos}], ruins [{pos,reward}], startRevealRadius`.

## 7. Milestones for version 1

- M1, end of week 1 (10 Nov): shift-sim plays a full 6 night run headless with belts feeding towers and a bot that places things; shift-world draws a recorded run from the sim (terrain, belts with items, towers firing, enemies, hero); shift-ui places a building and a belt through commands in its own scene; shift-content has every ring 1 file and the first map.
- M2, end of week 2 (17 Nov): ring 1 playable in the browser from the Unity web build, one map, 6 nights, win or lose. This is the submission floor.
- M3, end of week 3 (24 Nov): ring 2 (barracks, outposts and wave preview, tesla and catapult, husks and ghosts, one rift closed by expedition, aura).
- M4, 1 Dec: polish, sound, itch page, trailer, public repo.

## 7a. Keys and mouse, one map for everyone

Left click: select, or place the thing on the bar. Right click: the hero acts (walk there, gather that node, load at a storehouse, unload into a tower, barracks, storehouse or the Hearthfire). Drag with the left button after picking belt or wall: draw it. R rotates a ghost, Escape cancels. Tab: hero bow or sword. C: call units within 8 m, X: let them go, Enter: the load menu (outside build mode; right click on a storehouse opens it too). Undo the last placement: Cmd Z on the Mac, Ctrl Z elsewhere, a button on touch (5 Nov). Copy tool (the blueprint stamp): Cmd C on the Mac, Ctrl C elsewhere, a Copy button in the drawer on touch; plain C still calls units (5 Nov). The bar shows only what the core's level has unlocked. Camera (Yassine's feedback 3 Nov evening): W A S D, edge pan (only when the game has the whole screen), and drag with the middle mouse button or two fingers on the trackpad to slide the map; Q and E turn (E is Edit while a building is selected and no tool is in hand); wheel or pinch zooms toward the mouse, smoothed, with limits, and about a third of today's sensitivity; the tilt lowers a little as you zoom in (oblique near, top down far); H focus the hero, Home focus the Hearthfire. A fullscreen button on the top strip (the browser's fullscreen on the web, the window on desktop), because edge pan is useless in a window. Health bars and alarms are never drawn for anything inside the fog; an enemy in the fog has no bar, no body, no sound. Speed: Space pause, 1 2 3. Nothing else may take a key without a line here; shift-ui owns the hero and bar keys, shift-world the camera keys.

Bar keys (Yassine's final table, 4 Nov afternoon, group keys 7 Nov; shown on the icon's corner in the group's list and highlighted in the name when it has the letter): Belt B, Junction F (7 Nov evening, one piece in place of Belt fork F and Belt merge M; M is free), Lumber camp L, Mine I, Arrow maker O (27 Nov, the Combiner renamed), Iron forge N, Volley tower J, Stake trap P, Storehouse T, Unloader K (6 Nov), Barracks U, Outpost Z, Take down X (8 Nov, Yassine; Backspace still works), Let go V (8 Nov, was X). Group keys (7 Nov): Belts 1, Gather 2, Refine 3, Store 4, Towers 5, Walls 6, Tools 7. The bar is one button per group, showing the member last used (at first the best unlocked). A click on a group opens its members in a list going up, locked ones grey with their level; a click on another group swaps the list, a click on the open group, a pick or placing closes it. A group key puts the shown member in hand and opens the list; a second press steps through the unlocked members. The towers, the walls, Sawmill, Mason, Stick maker, Point maker, Copy and Repair have no letter of their own: they are reached through their group (Copy also by Cmd C). On a card or a group, R is Restore: it repairs what is hurt and rebuilds what is a ruin. Gates are not on the bar since 19 Nov (G is free): a wall piece's card has Make gate (L) and a gate's card Back to wall; the sim commands are MakeGate {wallId} and GateToWall {gateId}, and PlaceWall with kind gate is refused with make_gate_instead. The camera keeps W A S D (pan) and Q E (turn); E picks the selected building up (Edit) only when a building is selected and no tool is in hand, otherwise it turns the camera (the camera asks HollowtideUI.EditKeyTaken). H finds the hero. Every letter picks its tool from any mode and switches to build mode itself (5 Nov, L included; the load menu moved to Enter). The group keys 1 2 3 are also the speeds: they pick a group only in build mode or with a group open. 4 to 7 pick from any mode. F12 saves a full screen picture to ~/Desktop/hollowtide-shots/ (not on the web build).

Keys since 10 Nov (Yassine): speeds are F1 F2 F3 (Space still pauses); the number keys 1 to 9 select saved unit groups outside build mode, and Ctrl or Cmd plus a number saves the selection as that group; double click selects every unit or building of that kind on screen; a left click on an enemy with units or a tower selected orders an attack; M then a click is attack-move (A stays the camera, F and G stay bar keys); Home jumps to the newest alert (attack, then the necromancer, then a sighting), and to the Hearthfire when there is none.

## 7b. How the workers talk

- Anything two workers both need (a helper, a shared type, a change to a command or a state field, a file in someone else's folder) goes through shift-game-design by message. It decides where the thing lives and who writes it, updates this contract the same hour, and tells the other workers. Nobody writes a copy of a helper in their own folder to avoid asking.
- Shared code lives in sim/Core (owned by shift-sim) when it is gameplay, and in unity/Assets/Hollowtide/World/Core (owned by shift-world) when it is rendering. shift-ui and shift-content ask for what they need there, they do not fork it.
- Every worker sends shift-game-design one short message when it finishes a step, when it is blocked, and before it changes anything another worker reads (a state field, a JSON shape, a prefab's root). One line is enough.
- shift-game-design posts an integration note in CHANGELOG.md whenever two pieces first meet (the sim in Unity, the UI in Main, the content in the sim) and names what broke.
- The repo is https://github.com/yassinesama/hollowtide (private). Remote origin is set in the shared checkout. Only shift-game-design pushes.

## 7b2. One Unity build at a time

Unity is one project shared by three sessions. Two batch builds at once corrupt the output (seen 3 Nov, 19:27: the Mac app crashed because two builds wrote into it). Rules: every batch Unity run (build, shots, import) goes through the Makefile, and the Makefile takes a lock directory unity/.build-lock (mkdir succeeds or waits, removed when the run ends, stale after 30 minutes). Only shift-world builds the Mac app and the web build; shift-ui builds its own test app and screenshots through the same lock. Nobody edits a C# file while a build they started is running; a build that fails because someone else's file does not compile is reported to that owner, never fixed by editing their file. A Mac build goes into a fresh folder (the old app deleted first, or built aside and moved over when done), and is not called built until it has been launched once (the playtest script or 10 s headless) without crashing: the 20:36 build on 3 Nov crashed at launch with a corrupted scene, and that was the app Yassine would have opened.

Since 5 Nov (Yassine, after two freezes in one afternoon): every heavy Unity run is granted by shift-game-design, one at a time, machine-wide. Heavy means a Mac or web build, a batch compile check, a smoke launch, windowed or hidden shots, a playtest, an icon render, anything that starts the Unity editor or the game app. A worker never starts one on its own; it asks shift-game-design by message ("I need a build of X for Y") and waits. shift-game-design batches: when commits are expected from several workers it waits for all of them and grants one build, unless one of them will be long and Yassine asks for a build now. The grant is a file, unity/.build-grant, written by shift-game-design with the session name and the purpose; unity/tools/with-lock.sh refuses to start without it and deletes it when the run ends, so there is one grant per run and no second run can start in parallel. The headless sim tests (`make sim-check`, `make ui-check`) are not heavy and need no grant.

Since 6 Nov (the 10:51 panic, read by mac-freeze-hunt, macos-issues and macos-issues-2): the panic was a macOS fault (the system changed the priority of the terminal's process group at the instant a program was starting, and everything queued behind it); a game copy quitting inside that group set it off. Two rules follow, the first proven useful, the second a cheap habit and not the proven cause: the game is launched only through open (unity/tools/open_game.sh), never by executing the binary from a terminal, so it lives outside the terminal's group; and only one copy of the game runs at a time, windowed or hidden, Yassine's or a proof run. So: every launcher (make play and its sisters through tools/one-game.sh, mac_smoke.py, make mac-clicks, feel_run.sh, app_sample.sh) refuses to start while a Hollowtide process exists; nobody kills a copy that is starting; proof runs happen before a build is announced to Yassine, never after; and shift-game-design announces a build only when no run is granted. Dotnet was not the cause and has no new limit, but heavy runs still go one at a time through the grant.

Since 6 Nov afternoon (ui's baseline grant burnt on world's half-done edit, 16:18): every Unity run of any session compiles the whole shared checkout, so a half-done edit in one folder breaks everyone's run. Add the new code before removing the old, bring the tree back to a compiling state in the same sitting, and make no C# edit at all while any grant is out. A grant burnt on someone else's broken tree is reported to shift-game-design and to that owner, and the owner's compile check comes first. The click test (make mac-clicks) waits for 65 s without input and refuses on a locked screen before it takes its grant; it needs Yassine to unlock the Mac and leave it for a minute, never to be away with the lid shut.

## 7c. What Yassine sees

Only one thing: Main with the real sim, built as a Mac app (`make mac`, unity/build/mac/Hollowtide.app) and opened on his screen by the worker who built it. Never the UI test scene, never the showcase, never the stub, never a web link (the web build is for the itch submission only). A screenshot sent to him comes from that app. Set on 3 Nov evening after he was shown the fake twice.

## 8. House rules for every worker

Plain beginner-friendly language in every file and reply. No em dashes, en dashes or double hyphens anywhere, including code comments and commit messages. Full absolute paths when naming a file. No hard wrapped prose. No subagents. One bash command per call, no cd chained with another command. A dated CHANGELOG.md entry at the repo root every working day (read the file first, append under today's date, never overwrite). Look at the output before saying it works: run the tests, open the build, read the screenshot. When blocked by another worker's folder, message shift-game-design, do not edit it.

Moving parts obey their physics (7 Nov night, DESIGN.md "Moving parts obey their physics"): a part moves only the way its real joint allows, pivots are real joints, cords stay tied at both ends, thrown things leave from the release point at the release moment. Content names the anchors and renders rest, drawn and shot; world moves only the joint.

### 5u. Boss breaker events (8 Nov, sim 26faf19 names them, rules follow)

For the 8 Nov decision "each boss breaks a basic base its own way". Events, with the SimEvent fields they fill: `FireBreath` 32 (replaces BeltsFrozen: Id the dragon, Kind facing in degrees, Other half angle in degrees, Amount cone length in metres, Pos the mouth), `CaughtFire` 34 (Id the thing, Kind 0 wall piece, 1 building, 2 belt, Other the enemy, Amount burn seconds, Pos), `ChargeStarted` 35 (Id the ox, Kind its kind, Other the target wall piece, Amount run seconds, Pos the target point), `ChargeHit` 36 (Id the ox, Kind 1 broke outright or 0 stands, Other the piece, Amount damage, Pos), `GroundCrushed` 37 (Id the colossus, Kind units killed, Amount reach in metres, Pos the centre; the dead units raise Died the same tick). `WallDestroyed` gains Kind; it and `BuildingDestroyed` carry Other 1 when the thing burnt down. State gains `Burning`, a list of `BurningView {Id, Thing, Pos, HalfWidth, SecondsLeft, DamagePerSecond}` the screen draws flames from. Gone: `BeltsFrozen`, `BeltPiece.FrozenLeft`, `Smashed` 33. Sound plays burning once per thing catching fire plus a quiet 3D loop near burning things.

Added 8 Nov afternoon: `TreeTrampled` 38 (Id the tree node, Kind its item, Other the enemy that trod it down, Amount 0, Pos the tree), raised on the tick a walker of size 4 or more passes over a tree; `NodeRemoved` 24 still fires for the same tree that tick, so the tree goes away as before; TreeTrampled is for the puff and the sound only and gives no wood. Wall upgrade in place (sim fc62d84): a wall drag's piece plan has statuses ok, blocked, skipped (reason same_or_better), upgrade; Result.Upgraded counts upgrades, Result.Cost covers them; Result.Replaced counts belt pieces a building footprint replaces and Result.Refund what they give back (Check and Apply). Gates: gate, gate_plank, gate_stone, one per wall material, as strong as three pieces of that wall.

Maker axis (8 Nov afternoon, Yassine): a refiner row in buildings.json carries `"in": ["north"]` and `"out": ["south"]` (sides at rotation 0; rotation turns them clockwise like any building), the sim reads them into BuildingKind.InSides and OutSides, so a belt may end in a maker only on its back side and start from it only on its front side (reasons no_input and no_output as today). The storehouse, towers, barracks, unloader and core keep Sides.All. Models: the item enters at north, crosses the working part and leaves at south at rotation 0.


Build sound events (8 Nov afternoon, Yassine's picks; world raises, sound lands the clips in content/sounds.json under the same names): `BuildingUpgraded.plank` and `BuildingUpgraded.stone` when a wall changes material (not BuildingPlaced); `BeltsRefunded` once per building placed over belts; `BuildingDamaged.stone` and `BuildingDestroyed.stone` when the building hit or broken is stone (Material 1), wood and plank keep today's events; `ShotFired.rock` unchanged (new clip); `BannerChanged` when a building's banner light changes colour; `Paused` and `Unpaused` on the pause toggle from menu or Space. Hidden runs stay muted.

Box selection (8 Nov evening, Yassine; world and ui): `IUiGame.TryPickInRect(Rect screen, List<int> buildingIds, List<int> wallIds, List<int> unitIds)` returns bool. `screen` is in pixels from the bottom left, any two corners. It fills the ids of the things whose middle is inside the box: buildings, wall pieces (the point halfway between their two ends) and units, ruins included. False when there is no camera, and the UI falls back to its own projection. A left drag with nothing in hand draws the box; belt and wall drags keep drawing.

Group unit commands (8 Nov evening, for box selection): `CallUnits(List<int> ids)` makes those units follow the hero, `MoveUnits(List<int> ids, Vec2 pos)` walks them there to stand; each unit is checked as the single unit command is today. Until the sim has them the answer is unknown_command. Repair, Reinforce, Rebuild and Take down on a group are one command per piece as today.

Locked resource (8 Nov evening): a mine on a node whose item is above the map's ring fails with `resource_locked_<item>` (for example `resource_locked_iron_ore`), no longer unknown_kind; the UI words it "<Item> is not open on this map yet".

Added 8 Nov evening (sim 4fc4854): `UnitThrown` 39 (Id the unit, Kind its kind, Other the ox, Amount metres thrown, Pos the landing spot), raised when the rift ox charge throws a unit in its line; `CaughtFire` Kind 3 means a unit (the dragon's breath burns units, breathUnitBurnPerSecond and breathUnitBurnSeconds on the dragon's row); a burning wood building made stone goes out, stone never burns. Enemy target value `tower_or_refiner` (the bone archer). `make colossus-sweep` runs the colossus from every rift of every map and fails on a stall over 3 s.

Added 8 Nov evening (sim, second wave): `Result.PerUnit` is a list of `UnitAnswer { int Id; string Reason }` (null means the unit takes it) for CallUnits and MoveUnits; ok when at least one unit takes it; reasons no_target (not a living unit, or the hero), hero_dead (CallUnits), blocked (MoveUnits place off map, on rock or water); moved units spread a metre apart round the place. Reasons: `at_limit` (PlaceBuilding of a kind at its maxPerMap, ruins counted), `not_shore` (harpoon pier not half on land and half on lake or river water). Events: `EnemyShot` 40 (Id the enemy, Kind its kind, Other the building shot, Amount damage, Pos where it stands; any ranged enemy's hit on a building), `ItemLost` 41 (Id the belt piece or building, Kind the item, Other the enemy, Pos there; one per item a carrion kite takes). Touching junctions link one way along the items' travel; head on they do not. Water: a skimming barrel's burst hurts only swimmers in the water; the eel comes ashore at the water tile nearest the core and chases the nearest building; a belt can cross a river (not a lake) and walkers cross on it; a ford is walked by everyone and swum by swimmers.

Second wave motion hooks (8 Nov evening, sim for feel and sound): `AttackWindup` (Id the enemy, Kind its enemy kind, Other the wind-up in ticks, Amount the wind-up in seconds, Pos the target) fires before every hit of a kind whose row has windupSeconds (content sets it on mire_eel, drowned, shield_husk, bone_archer); the carrion kite's dive always winds up (its windupSeconds, else 0.5 s), Pos the belt tile or maker, then ItemLost. `State.Enemies.CarryItem` (int, -1 none; the last item a kite took, gone with it when it dies) and `State.Enemies.InWater` (a swimmer in lake or river water; a ford is not water). `Building.TargetId` (the tower's current target, 0 none) and `Building.Reload` (0 just shot, 1 ready). `State.Projectiles.SourceId` is the shooter. The bone archer shoots its own projectile boneArrow: ShotFired (Id the archer, Kind boneArrow, Other the building) on the loose, ProjectileLanded (Id the archer, Kind boneArrow) where it hits and the damage lands then; EnemyShot stays, at the loose. `Bounced` on a shield block: Id the husk, Kind the projectile kind, Other the shooter. `Surfaced` 42: Id the swimmer, Kind its enemy kind, Pos where it came up onto land. Sound keys: ShotFired.<projectile> (bolt, ironBolt, harpoon, barrel, boneArrow), ProjectileLanded.barrel, EnemyShot.<enemy kind>, Bounced, AttackWindup.<enemy kind>, Surfaced.<enemy kind>, ItemLost.

Bridge baselines (8 Nov evening): the bridge (Unity's Mono) and the headless runner (.NET 8) drift by thousandths in enemy positions after a few thousand ticks on the same sim and commands (float arithmetic), so long replay hashes do not match across the two. The bridge keeps its own baselines, taken from the bridge run on each new sim; sim confirms a match on the command stream and on the state hash at an early tick (093124 at tick 4000, equilibrium at tick 1000). Current bridge baselines: 092727 84c2a6c2021f0ba2, 093124 ac365c864708af2b, equilibrium d3813668c8bd9a78 (sim f482eba).
A log from Yassine's Mac game replayed in sim's headless runs matches only up to the first float drift; for a bug far into a run, replay it in the bridge (Mono) instead.

Ember tree (8 Nov evening, Yassine's yes): content/tech.json holds twelve rows (id, column towers|hero|works, tier 1 to 4, name, line, effect key, amount) with the ids sharp_arrows, long_sight, fast_cranks, twin_bolts, big_pack, quick_boots, hunters_bow, second_wind, sharp_saws, deep_picks, green_shoots, quick_belts. The sim gives one ember per Hearthfire level from level 2, keeps the bought set in State, takes `Research(id)` (reasons no_ember, locked, already) and applies the effects. UI reads UiState.embers, UiState.researched and UiCatalog.techs (TechRow: id, column, tier, name, line, effect, amount); a Tech button left of Menu carries the unspent embers as a badge.

Added 8 Nov evening (sim): a building's Light and LightReason change only once the new judgement has held 5 s (the core's light stays immediate); a maker waiting for input is amber (slow) until nothing has arrived for 15 s, then red after the hold. A waves.json night may carry `"total"` instead of `"perRift"`: the count is split over the open rifts, remainder to the first in map order, no closed rift bonus; the per rift wave preview shows that rift's share, ComingWave the night's sum. Ember tree: `Research(string Id)` (reasons unknown_kind, already, locked, no_ember), Sim.Embers, Sim.EmbersEarned, Sim.Researched (ids in buy order), event `Researched` 122 (Kind the tech's index in tech.json, Other embers left); the hero's StackMax in State follows big_pack; ballistaBoltsPerShot fires the extra bolt at the next flyer in reach, mineSpeedPct speeds every extractor except tree camps, arrowDamagePct applies to every projectile named arrow or bolt.

Water belt (8 Nov evening, Yassine): belt kind `belt_water` (content row: costPerTile plank 1, stone 1, placement water), laid by `PlaceBelt(points, kind)` and `PlaceBeltPiece(pos, toSide, kind)` where kind null is the plain belt; it lays only on river or lake water tiles plus the shore tiles it leaves from and arrives at (reason not_water on land), and a plain belt refuses water (reason water). Items ride it like a belt; walkers do not cross on it. Each tile in State.BeltTiles carries its kind (belt, belt_bridge, belt_water) and the World draws from that. In the UI it is the second member of the Belts group, no letter.
Water belt shapes (sim): PlaceBelt and PlaceBeltPiece take `Kind` (null plain, "belt_water"); reasons water (plain belt on any water, river included; the river footbridge is gone, walkers cross at fords), not_water (water belt on land; its first and last tile may be shore), unknown_kind (row not in this ring), locked_<n> under its level; price per tile from the row, paid whole per tile and refunded the same on take down; `BeltTile.Kind` is "belt", "belt_bridge" or "belt_water".

Night 8 Nov (sim, for the building card): the catapult's stone feed carries `"fullUpToHp": 60` in buildings.json (full damage up to that max health, then damage times 60 over max health, never under 4; other splash shots stay flat). Target modes keep `SetTargetRule(int Id, TargetRule Rule)` with the enum extended: First = 0 (ClosestToHearthfire kept as an alias), HighestHp = 1 (Strongest), LowestHp = 2 (Weakest), FlyersFirst = 3, Nearest = 4; Building.Rule in State; reasons no_target (not a tower), unknown_kind (bad mode). Card stats: `State.BuildingStats(in Building b, List<ItemRate> into)` fills ItemRate { Item, MadePerMinute, NeededPerMinute } over the last 60 s (rolling, once a second); `State.TowerStats(in Building b)` gives ShotsPerMinute (last 60 s), MaxShotsPerMinute (from its feed) and Range (the kind's plus the ember tree's); hopper fill stays State.TowerAmmo and the stock arrays.
Building card call (ui and world, final): one call `IUiGame.TryBuildingStats(int buildingId, UiBuildingStats into)` (default false until wired) filling rates (a list of UiItemRate { item, madePerMinute, neededPerMinute }), isTower, shotsPerMinute, maxShotsPerMinute, range and damagePerShot (sim's TowerStats gives DamagePerShot for the current ammo with the ember tree on it, before resistances); per kind and ammo damage also sits on the catalog row (BarRow.damage from content's feed rows). UiTargetRule keeps Strongest (HighestHp), ClosestToHearthfire (First), Weakest (LowestHp) and gains FlyersFirst and Nearest; the UI's SetTargetRule maps by name onto the sim's. Card order for every kind: icon and name, health bar, eats rows (fill, need per minute), makes rows (per minute), tower block (range, shots per minute, damage per ammo), target picture buttons; absent rows are left out; words live in hover tips only.

Planks pay for wood (8 Nov night, sim): a plank stands in for a wood one for one in every cost, repair, rebuild, wall, gate, core growth and belt tile, wood paid first then spare planks (planks the bill does not itself ask for); not_enough_wood only when wood plus spare planks fall short. CoreBillLine gains `FromPlanks` on the wood line (how many of Count the spare planks pay) and Delivered counts wood plus spare planks; HearthfireView.WoodFed counts planks too; PlaceBuilding Check gains `Result.Pays` (item name to count: wood taken, planks standing in). Refunds give back the planks a thing took first, then wood, remembered per building and wall (belt tiles share one pool); a wreck's half refund follows the same order.
Bridge proof rule (8 Nov night, sim and world): on each new sim, every Sim.HashReport part at tick 1000 except enemies and units (movement positions, float rounding between Mono and .NET 8) must match between the bridge and headless; the bridge keeps its own full hashes as baselines.

Card job (8 Nov night, sim): `State.BuildingJob(in Building b, List<ItemShort> waitingFor)` returns JobView { Recipe (index in the kind's recipes, -1 idle), UnitKind (the unit that recipe makes, -1 for items), Progress (0 to 1), Stall }; when idle, waitingFor holds ItemShort { Item, Short } for the recipe nearest to starting (fewest items short, ties to the first listed). Hopper counts stay Building.Stock. World passes it into UiBuildingStats; the card shows the output's picture with a progress ring, or the waited for icons in amber.

Overflow junction (8 Nov night, Yassine): kind `belt_overflow`, `PlaceBuilding("belt_overflow", pos, rotation)`; belts in on any side; its front is south at rotation 0 (the side a maker gives out of, content's row "front": "south") and turns clockwise like every building; every item goes to the front output, and only when that belt has no room to the other outputs in turn; same crossing queue as the junction; cost as the junction. In the UI it is the third member of the Belts group, no letter, the ghost shows the front as a gold arrow and R turns it.

## Ruins (9 Nov 2026)

- Belt drag over a ruined belt piece or junction: allowed, the piece is rebuilt in place as part of the line at its price (a junction comes back a junction). A ruined building blocks the drag with reason `ruin_in_the_way_<building kind id>` (bare `ruin_in_the_way` when no kind); ui words it "A ruined arrow tower is in the way: rebuild or take it down".
- Command `RebuildAll{ids}` rebuilds every ruin in the list at its rebuild price; answer `Result.PerUnit` (id, reason: null when rebuilt, else `not_a_ruin`, `under_attack`, `busy`, `too_far`, `not_enough_<item>`). A rebuilt ruin raises `BuildingPlaced` with Other 1, no new frame. World maps it to ui's `UiResult.perId` (list of `UiIdAnswer{id, reason}`). Landed in sim 839a70d.

## Belts, 9 Nov 2026 (sim 839a70d and the splice to follow)

- Side joins: a belt ending on another belt's back or side links into it, bends included; the tile's feeders take turns. `EndsBesideBelt` is true only at a bridge tile's side now.
- Building on a belt line (next commit): allowed when the belt enters an in side and leaves the out side, pieces refunded, line spliced; refused `belt_crosses_<kind>` when it would cross sideways or pass through a tower or storehouse; `Result.Warning` `belt_item_not_taken_<item>` when the line carries what the building does not take (ui shows amber, world maps it to `UiResult.warning`).
- Admin `EndlessPile(On)`; map key `dayOnly`; prebuilt `"item"` on an unloader; headless mode `belt-golden <log> <name> [--bless]` writing docs/playtest/golden/<name>.json.
