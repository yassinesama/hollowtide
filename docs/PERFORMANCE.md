# Performance plan: thousands of enemies and projectiles in a one month jam

Written 2026-11-03 by the shift-game-collect-info session for the shift-sim and shift-world workers, from /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md (decisions log), /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/CONTRACT.md and /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/research/advancenine/LEARNINGS.md. Target: 2,000 enemies, 3,000 projectiles, 5,000 belt items, 40 towers, 100 units, at 20 ticks per second, on this Mac (Apple M3 Pro, 12 cores, 36 GB) and in the browser.

Each recommendation says what to do, why, the cost in jam days, and where it lives (sim/ or unity/). Days are for one worker session.

## 0. The one-paragraph version

The sim is small enough that a single core does one tick in about one millisecond if the data is laid out as flat arrays of structs, nothing is allocated during a tick, and lookups go through a bucket grid and a flow field instead of per-unit searches. So the plan is: write the sim single-threaded and allocation-free first (that is what makes it fast, not threads), prove it with a benchmark in week one, run the whole sim on its own thread beside Unity's main thread on desktop (two cores used well, determinism untouched), and keep every per-enemy cost on the Unity side off the main thread or off the CPU entirely (instancing, baked animation). The browser has no threads, so the browser plan is the same code with lower caps. Multi-threading inside one tick is a plan B behind a flag, only if the benchmark says so.

Words used below, explained once:

- **Pool**: a box of pre-made things you borrow and return instead of creating and destroying. A bullet that hits does not die, it goes back in the box.
- **Structure of arrays**: instead of a list of enemy objects each holding x, y, hp, you keep one array of all x, one of all y, one of all hp. The computer reads memory in lines, so going through one array is far faster than hopping between objects.
- **Slot**: a fixed index into those arrays. Enemy 17 lives at position 17 of every array until it dies and the slot is given to a new enemy.
- **Free list**: the list of empty slots, so finding a place for a new enemy is one pop, not a search.
- **Flow field**: a grid where each cell stores "which way to step to reach the Hearthfire fastest". Computed once for everyone, read by every enemy. No per-enemy path.
- **Bucket grid**: the map cut into squares, each square holding the list of who is inside it. "Who is within 9 metres of this tower" becomes "look in the nine squares around it".
- **Instancing**: telling the graphics card "draw this same mesh 3,000 times, here are the 3,000 positions" in one call instead of 3,000 calls.
- **Burst**: Unity's compiler that turns small, strictly typed C# jobs into very fast machine code. Only works inside Unity, on jobs, not on ordinary classes.
- **Allocation**: asking for new memory with `new`. Each one is cheap alone, but thousands per tick wake the garbage collector, which freezes the game for a few milliseconds at random moments.

## 1. Data layout in the sim (sim/Core)

**Do.** One static struct-of-arrays store per kind of moving thing: `EnemyStore`, `ProjectileStore`, `UnitStore`, `BeltItemStore`. Each store has a fixed capacity set at `Sim.Create` (from content, see section 6), parallel arrays (`float[] x, y, vx, vy; int[] kind, hp, targetId; byte[] state, effects; ushort[] generation;`), a `count`, an `int[] freeSlots` stack, and a `bool[] alive` or an `alive` bit in state. Buildings, walls, nodes and splitters change rarely and are few (hundreds), so they can be plain arrays of structs with a count and are not worth splitting further.

**Ids.** The contract says ids are int, unique for the run, never reused. Satisfy that with a composite id: `id = (generation << 16) | slot`. Slot is the array index (16 bits, up to 65,535 things of that kind), generation is a counter per slot that goes up by one every time the slot is reused. `slot = id & 0xFFFF`, alive check is `generation[slot] == id >> 16`. Lookup from id to data is two bit operations, no dictionary, no search, and a stale id from last tick is rejected safely because the generation moved on. To keep ids unique across kinds (the contract wants one id space for everything because `Remove(id)` and `targetId` do not say the kind), reserve three more bits for the kind: `id = (generation << 20) | (kind << 16) | slot`. That leaves 11 bits of generation per slot (2,047 reuses per slot per run), plenty for six nights; if a slot ever wraps, skip to the next free slot.

**Why.** Advancenine's point in How To Make A Big Game (Alone) at 08:09: enemies stop being individuals with their own brain and become rows a few systems sweep over. Sweeping arrays is where the speed is; objects scattered in memory with virtual calls are five to twenty times slower for the same work, and `List<Enemy>` with `Remove` is quadratic.

**Belt items.** Keep one global `BeltItemStore` (item kind, which belt piece it is on, `t` along the piece as a float 0 to 1). Each belt piece keeps `firstItem` and `itemCount` into a per-piece sorted order maintained when items enter and leave (items only move forward and enter at the start, so the order is a queue per piece; a linked `nextItem` int array per item gives you that queue with no allocation). Advancing all belt items is one sweep: `t += speed * dt / pieceLength`, if `t >= 1` hand over to the next piece or the building input, and a spacing rule against the item in front (`t` of the next item minus 0.6 m worth).

**The State snapshot.** The contract says "a read-only object graph, rebuilt in place each tick". Half right. Rebuilding lists of class objects every tick allocates tens of thousands of objects per second and will stutter. Do this instead:

- `State` is a view over the live stores, not a copy. `state.Enemies` is the `EnemyStore` itself exposed through a read-only wrapper (`ReadOnlySpan<float> X`, `Count`, `IsAlive(slot)`). The screen iterates slots 0 to capacity and skips dead ones, or iterates a compact `int[] aliveSlots` list the store maintains. Nothing is allocated when the screen reads.
- The wrapper is valid until the next `Tick()`. That matches the contract's "must not keep references across ticks" exactly.
- The few small dictionaries (`pile`, `stats`) are created once and updated in place. Better still, `pile` is an `int[]` indexed by item index with a names table beside it, and the dictionary is offered as a convenience that is refreshed only when the UI asks (once per frame at most, not per tick).
- If the sim runs on its own thread (section 2), the screen must not read the live stores while a tick is in progress. Then the bridge keeps a `RenderSnapshot`: a second set of arrays holding only what the screen needs (x, y, facing, kind, hp fraction, state, effects, alive generation), filled at the end of each tick by `Array.Copy` (a memory copy of about 100 KB for 2,000 enemies and 3,000 projectiles, well under 0.1 ms), double buffered (two snapshots, swap a reference under a lock). No allocation after start.

So the contract line should read: "State is a read-only view over the sim's arrays, valid until the next Tick(). On desktop the bridge copies it into a double-buffered render snapshot at the end of each tick; on the web it reads the view directly between ticks."

**Cost.** 2 days for the stores, ids and the view (shift-sim), half a day for the snapshot and swap (shift-world, in Bridge). This is the foundation; it is cheaper to do on day one than to retrofit.

## 2. Multi core (sim/Core and unity/Bridge)

**The honest sizing first.** Per tick at the target counts: 2,000 enemies × (read the flow field cell, move, insert in the grid) at roughly 50 nanoseconds each is 0.1 ms; 3,000 projectiles × (move, test against target) is about 0.15 ms; 40 towers × a grid query touching about 100 candidates is 0.02 ms; 5,000 belt items × advance is 0.1 ms; status effects, hoppers, refiners, fog are small. About half a millisecond on one core of the M3 Pro, perhaps 1 ms with everything. At 20 ticks per second you have 50 ms per tick. A single core has fifty times the headroom needed. The multi-core request is still right, but it is the render side and the "two big threads" layout that need it, not splitting the tick.

**Do first: the sim on its own thread (desktop only).** The bridge runs `Tick()` in a loop on a background thread with a fixed 50 ms period (accumulate time, tick while behind, cap at 3 ticks per frame to avoid spirals). Commands from the UI go into a thread-safe queue applied at the start of the next tick, in arrival order (that keeps determinism: a command list with tick numbers is the replay). The render snapshot crosses back as in section 1. Determinism is untouched because the tick itself is one thread. This uses two cores fully and keeps the frame rate independent of the sim. Cost: 1 day (shift-world, Bridge). Not available on the web (section 5).

**Plan B: parallel phases inside a tick, behind a flag.** Only if the week-one benchmark shows a tick above 5 ms. The rule that keeps determinism with threads: a phase may run in parallel when every worker reads shared data that nobody writes during the phase and writes only to its own slot range. Then split slots into fixed chunks (chunk i is always slots i×512 to i×512+511, never "whatever thread is free"), use `System.Threading.Tasks.Parallel.For` with a fixed chunk count, and apply results in slot order afterwards.

- Safe in parallel: projectile movement (reads own slot, target position; writes own slot). Enemy movement (reads the flow field and the grid, writes own position). Targeting (each tower reads the grid, writes its own target slot). Belt advance per belt chain (chains are independent; two threads must not touch the same chain).
- Not safe: applying damage. Many projectiles hit one enemy in the same tick, and the order of hits decides who got the kill, when the enemy died, and float rounding. Record each hit into the projectile's own slot (`hitTarget`, `hitAmount`) during the parallel phase, then apply them single-threaded in projectile slot order. Same for anything that spawns (new projectiles, deaths, events): write a request into your own slot, process requests in slot order.
- Not safe: the bucket grid build (a counting sort, single thread, it costs 0.05 ms anyway), the flow field refresh (section 4, single thread), random numbers (one seeded generator, so any phase that needs randomness is single-threaded or draws its numbers beforehand into a per-slot array in slot order).
- Reductions (total damage dealt, enemies killed) are summed in slot order after the phase, never with atomics, because float addition order changes the result.

Test for plan B: the headless runner plays the same recorded run with the flag on and off and the final state hash must match. If it does not, the flag stays off and nobody loses sleep.

**Why not Unity Jobs plus Burst for the sim.** The sim must run from `dotnet` with no Unity, and Burst only compiles jobs over Unity native containers inside Unity. Using it in the sim breaks the contract's wall. `Parallel.For` is in netstandard2.1 and works in Unity desktop players, which is why it is the plan B tool. Jobs and Burst belong on the render side (section 5).

**Where determinism breaks even single-threaded, so the contract keeps.** Iterating a Dictionary. Sorting with an unstable sort on equal keys (always break ties by id). Using `Math.Sin` tables that differ between runtimes is not a problem within one platform, but do not promise the same hash between the Mac native build and the web build; promise it per platform and prove it per platform.

**Cost.** Plan B: 2 days if needed, 0 if the benchmark says no. Determinism test: already in the contract.

## 3. Spatial lookup (sim/Core)

**Do.** A uniform bucket grid rebuilt every tick for enemies, and a second one for units, both by counting sort: pass one counts things per cell into `cellCount[]`, prefix-sum into `cellStart[]`, pass two writes slot indices into `sorted[]`. Two sweeps, no lists, no allocation. Buildings and walls go in a third grid that is updated only on place and remove, since they never move.

**Cell size: 4 metres.** Tower range is 9 m, hero aura 6 m, sword and splash about 2 to 3 m, buildings 2 m. With 4 m cells a 9 m query looks at a 5 by 5 block (20 m across, area 400 m² against the 254 m² circle, so about 1.6 times too many candidates, each then checked by squared distance). With 9 m cells you would read a 3 by 3 block of 729 m², almost three times too many, and the aura and splash queries would read far too much. With 2 m cells a tower reads an 11 by 11 block, 121 cells, and the loop over cells starts to cost more than the candidates. 4 m is the middle. Store `cellSize` in the map file so it can be tuned without code.

**Cost per tick.** Rebuilding: 2,000 inserts, under 0.05 ms. Queries: 40 towers plus 100 units plus a few hero checks, each touching about 25 cells and 50 to 150 candidates, under 0.1 ms. A 200 m by 200 m map is 50 by 50 cells, 2,500 ints for the starts plus one int per thing: a few tens of kilobytes.

**Also use it for** enemy to enemy spacing (an enemy looks in its own cell and the eight around it and nudges away from the nearest two or three, one pass, no physics), enemy "what is in front of me to attack" (buildings grid, one cell ahead), and splash damage (one query).

**Do not** build a quadtree or k-d tree. They allocate, they rebalance, and they are slower than a counting-sorted grid at these counts.

**Cost.** 1 day including tests (query returns the same set as brute force on random data).

## 4. Pathing (sim/Core for the field, sim/Game for the costs)

**Do.** One flow field toward the Hearthfire on a coarse grid of 2 m cells (the building size, so a wall or building blocks whole cells). Each cell stores the integer cost-to-goal and the direction to the cheapest neighbour (8 directions, one byte). Compute by Dijkstra from the Hearthfire outward with a bucket queue (costs are small integers, so a bucket queue is faster and simpler than a heap). On a 200 m map that is 100 by 100 cells, 10,000 cells, about 0.2 to 0.5 ms. Cheap enough to refresh synchronously in the same tick as the change.

**Refresh only when something changes.** Set a dirty flag when a wall or building is placed, destroyed or removed, when a gate opens or closes at dusk, and when the season turns (frozen lake). Recompute once at the start of the next tick if dirty, never more than once per tick, so twenty walls placed in one frame cost one refresh. Deterministic because the refresh happens at a fixed point in the tick.

**Walls as cost, not as blocked.** The decisions log says enemies take the cheapest path and a wall costs them time. So a wall cell is passable with an added cost equal to the time to break it in tenths of a second (palisade 100 hp at 5 damage per second is 20 s, cost 200; stone 400 hp is cost 800; a free cell costs 10 per 2 m at 4 m/s runners, tune from content). Water is impassable in summer; in winter the frozen lake cells become plain ground, which is exactly a cost change plus a refresh at the season event. When an enemy's next cell holds a wall, its state becomes Attacking that wall until the wall dies, then the dirty flag refreshes the field and everyone behind it streams through. That is the Mindustry and They Are Billions behaviour and it falls out of the cost model for free.

**Flyers and ghosts.** Bats fly straight at the Hearthfire: direction is normalise(hearthfire minus position), no field. Ghosts walk through walls: a second field computed with wall cost zero and buildings still solid (or straight line if buildings are not meant to stop them either; the design says straight for the Hearthfire, so straight line is fine and costs nothing). Two fields at most. Do not compute a field per enemy kind.

**Reading the field.** An enemy reads the direction of its cell. To avoid the stair-step look, blend the directions of the four cells around its position (bilinear) and add the spacing nudge from section 3. Movement stays in the sim; the screen only interpolates between snapshots.

**Units and the hero.** Units go to a rally flag or follow the hero: these are a few dozen movers with rare destination changes, so compute a field per active destination on demand (same code, 0.3 ms each, cached while the order lasts) or run A* on the coarse grid per order. Either is fine; the field is less code because it already exists. Units are blocked by walls (they use gates), so their field uses infinite wall cost and zero gate cost.

**Do not** use Unity NavMesh agents (2,000 agents is tens of milliseconds and they live in Unity, not the sim), per-enemy A* every tick, or steering libraries.

**Cost.** 1.5 days with tests (a field around a U-shaped wall sends enemies around it; make the wall cheaper than the detour and they go through).

## 5. Unity side (unity/World/Core and unity/Bridge)

**Pools for everything that comes and goes.** Enemies, units, projectiles, belt items, hit effects, floating damage numbers, death puffs. Pre-instantiate to the cap at scene load (disabled), index the pool by sim slot for enemies and units (slot 17 of the sim is always pooled model 17, so there is no mapping to maintain; when the generation changes, reset the model). For projectiles, belt items and effects use instancing instead of game objects (next point), so there is nothing to pool but arrays. This is advancenine's bullet at 07:39 of How To Make A Big Game (Alone), and it removes `Instantiate` and `Destroy` from the hot path entirely. Cost: 1 day.

**Instancing for the many identical things.** Belt items are coloured cubes and projectiles are a handful of small meshes. Draw them with `Graphics.RenderMeshInstanced` (Unity 6 API) in batches of up to 1,023 per call, one material with GPU instancing enabled, colour per instance through a `MaterialPropertyBlock` array or a per-instance colour in the shader. 5,000 belt items plus 3,000 projectiles is nine draw calls. Filling the `Matrix4x4` array from the snapshot each frame is the only CPU cost: 8,000 matrices, about 0.3 ms in plain C#, and this is the one place a Burst job is worth it on desktop (an `IJobParallelFor` over a `NativeArray<Matrix4x4>`). Keep the plain loop as the fallback and the only path on the web. Cost: 1 day for items and projectiles, plus half a day for the Burst version if measured to matter.

**Enemies: no Animator per enemy.** One Unity `Animator` costs around 0.05 to 0.1 ms per frame; 2,000 of them is 100 to 200 ms, game over. The far, high Warcraft 3 camera means nobody sees fingers. Three options, pick the first unless it fails:

1. **Mesh flipbook, instanced.** In an editor script, bake the KayKit run cycle into 8 static meshes with `SkinnedMeshRenderer.BakeMesh` at 8 time points, same for attack and death (24 small meshes per enemy kind). At runtime each enemy is drawn with `RenderMeshInstanced` choosing mesh `(frameCounter + slot) % 8` for its current state, grouped by kind and frame (6 kinds × 3 states × 8 frames = 144 batches at most, usually far fewer). Zero Animators, zero skinning on the CPU, standard material, works on the web. The slot offset keeps the crowd from stepping in unison. Cost: 2 days including the baker. Risk: low; KayKit meshes are small.
2. **Vertex animation texture.** Bake the animation into a texture the shader reads, so the GPU skins. Smoother than 8 frames and also instanced, but needs a custom shader and a baker; 3 to 4 days with debugging. Only if the flipbook looks too choppy on the boss or on units.
3. **Animator for the near and important few.** Hero, units (cap 100), bosses, and the nearest 50 enemies to the camera centre use the real rig; everyone else uses option 1. Cheap to add on top of option 1 if the design wants close-ups later.

Non-biped monsters are already "animated in code" per the decisions log (the golem is three stacked rocks): that is a few transforms per instance, or instanced parts with a per-instance phase, same technique.

**Do not draw what the camera does not see.** The camera is high but the map is bigger than the view. A 2D rectangle test on x and y against the camera's ground footprint before adding an instance to a batch halves the work on a typical night. One line per instance.

**Interpolation.** The sim ticks 20 times per second, the screen draws 60 or more. Keep the previous and current snapshot and draw at `lerp(prev, cur, alpha)` where alpha is time since the last tick divided by 50 ms. Without this, 2,000 enemies visibly step at 20 Hz. Cost: half a day, do it in week one so nobody tunes movement against a stuttering picture.

**Jobs on the render side only.** Matrix fill (above), frustum test, and the interpolation can be one Burst job over the two snapshots on desktop. The sim never sees any of it. If Burst gives trouble on the web build, the plain loop is the only code path there.

**Effects.** Not one particle system per hit. One pooled set of 32 to 64 hit effect particle systems reused round-robin, or instanced quads with a lifetime in the same instanced batch as projectiles. The sim's `Hit` events drive them; if more hits arrive in a frame than the pool holds, drop the extras, nobody can see 300 sparks at once anyway. Cost: half a day.

**The web is single-threaded, and what that means.** Unity's WebGL player runs all C# on one thread: no background sim thread, no `Parallel.For`, no job worker threads for managed code. WebAssembly is also roughly two to three times slower than the native desktop build for this kind of code. So on the web the sim tick and the whole frame share one thread and one time budget. Plan B for the web, all of it cheap because it is configuration on top of the same code:

- The sim is single-threaded by design (section 2), so nothing is lost there; the bridge simply calls `Tick()` on the main thread inside `Update()` with the same accumulator, capped at 2 ticks per frame (if the browser falls behind, the game slows down a little rather than freezing).
- Caps come from content and the bridge picks a web profile at start (`Application.platform == WebGLPlayer`): for example 1,200 enemies, 2,000 projectiles, 3,000 belt items on the web against 4,096, 8,192, 16,384 on desktop, with the wave schedule scaled by the same ratio so difficulty stays comparable. Numbers to confirm with the web benchmark in section 7.
- Instancing works on WebGL 2; the mesh flipbook works; a Burst job is not required anywhere. Keep draw calls low because the browser's driver overhead per call is higher than native.
- Target 30 frames per second on the web, 60 on desktop. Say so in the itch page.
- Memory on the web is a fixed WebAssembly heap: set the initial size to 512 MB in Player Settings, keep textures small (KayKit is already tiny), and avoid loading audio as uncompressed. The sim's arrays are under 2 MB and do not matter here.

## 6. Memory and the allocation-free tick (sim/Core, checked by the benchmark)

**Rules for anything that runs every tick.**

- No `new` of classes or arrays. Everything is created in `Sim.Create` with its capacity.
- No LINQ, no `foreach` over an interface (`IEnumerable<T>`), no lambdas or closures (they allocate a delegate), no `string` building, no boxing (an `enum` or `int` used as a `Dictionary` key or passed as `object` boxes). Use `for` loops over arrays and spans.
- Strings never touch the hot path. The contract's commands and content use strings like `"arrow_tower"` and `"iron_arrow"`; resolve them to small ints once, at `Create` for content and at `Apply` for commands (a `Dictionary<string,int>` lookup per command is fine, commands are a few per second). Stores hold `int kind`, `int item`.
- Events are structs in a preallocated ring buffer or a `List<SimEvent>` of structs that is `Clear()`ed each tick (`Clear` keeps the capacity). The event struct carries ints and a `Vec2`, no strings; the screen turns kind ints into names through the same table.
- Status effects: a fixed small array per enemy slot (`byte effectBits; float burnLeft, slowLeft, freezeLeft, stunLeft`), not a list of effect objects.
- Projectile targets are ids; a projectile whose target id is dead (generation mismatch) flies on to its last known position and expires. No null checks on objects because there are no objects.

**Caps and what happens at the cap.** Capacities live in content (a `limits` block in seasons.json or a new limits.json), with a desktop and a web profile:

| Store | Desktop cap | Web cap | At the cap |
|---|---|---|---|
| Enemies | 4,096 | 1,200 | The wave spawner queues the spawn for a later tick instead of dropping it; `stats.spawnsDelayed` counts it. |
| Projectiles | 8,192 | 2,000 | The tower still fires, but as an instant hit (damage applied now, a `Hit` event, no projectile). The player sees the hit, not the arrow; `stats.projectilesSkipped` counts it. |
| Belt items | 16,384 | 3,000 | The extractor stalls as if its belt were full, which is already a rule. |
| Units | 512 | 256 | The barracks waits, already a rule through the Hearthfire cap. |
| Events per tick | 4,096 | 1,024 | Extra events are dropped (they are for sound and effects only, never gameplay). |

Memory at the desktop caps: an enemy row is about 48 bytes, so 4,096 enemies are 200 KB; projectiles 8,192 × 32 bytes is 260 KB; belt items 16,384 × 16 bytes is 260 KB; the grids and fields are under 200 KB; two render snapshots double the moving part. Everything the sim owns fits in about 2 MB. The jam's memory problem, if any, will be textures and audio on the web, not the sim.

**Proof.** The benchmark in section 7 prints `GC.CollectionCount(0)` before and after the timed run; after the warm-up tick the difference must be zero. In Unity the Profiler's GC Alloc column for the bridge's tick call must read 0 B.

**Cost.** Free if done from the first line; 3 to 4 days of hunting if retrofitted in week three. Hence this document going to the workers before their first line.

## 7. Budget and the week-one benchmark (sim-tests and tools/headless, shift-sim; a web check by shift-world)

**Budget per tick at 2,000 enemies, 3,000 projectiles, 5,000 belt items, 40 towers, 100 units.**

| Where | Tick budget | Expected if sections 1 to 6 are followed | Frame budget |
|---|---|---|---|
| dotnet headless, this Mac | 2.0 ms | 0.5 to 1 ms | not applicable |
| Unity desktop player, this Mac | 2.0 ms on the sim thread | 1 ms | 16 ms (60 fps), of which render CPU under 6 ms |
| Unity web build, Safari and Chrome on this Mac | 5.0 ms on the main thread | 2 to 3 ms | 33 ms (30 fps) with the web caps |

If a measured tick is above budget, the order to look is: allocations (GC count not zero), then a per-enemy search that should be a grid query, then a field recomputed every tick, then and only then threads.

**The benchmark the shift-sim worker writes in week one** (`tools/headless/Bench.cs`, run with `dotnet run -c Release --project tools/headless -- bench`):

1. `Sim.Create` with a synthetic 200 m map: Hearthfire at the centre, 40 arrow towers in a ring at 30 m with hoppers set to never empty (a test-only flag in content or a direct store write), 10 belt chains of 50 pieces each carrying 500 items, 4 rifts at the corners.
2. Spawn 2,000 runners spread over the four rifts in the first 10 ticks with the same test flag, enemies immortal (hp refilled each tick) so the count stays at 2,000 and towers keep 3,000 projectiles in the air (tune the fire rate in the bench until the projectile store sits near 3,000).
3. Warm up 20 ticks. Then time 1,200 ticks (one minute of game) with `Stopwatch` per tick. Print average, median, 99th percentile and maximum tick time in milliseconds, the peak alive counts per store, `GC.CollectionCount(0)` delta (must be 0), and the final state hash.
4. Run twice in the same process; the two hashes must match. Run once more with the parallel flag (if plan B exists); hash must match again.
5. Fail the test (and CI, if there is one) when the 99th percentile is above 2 ms or the GC delta is above 0.

The shift-world worker runs the same scenario inside Unity by loading the bench sim through the bridge in a test scene (`?bench` on the web URL or a menu item on desktop) and prints tick time and frame time to the console for 30 seconds. That number sets the web caps in section 6.

**Cost.** 1 day for the benchmark, half a day for the Unity harness. Do it in week one; it is also the first proof that belts, towers and enemies run together at all.

## 8. What not to do in this jam

- **Unity Entities (full ECS) or DOTS everywhere.** The sim must run from dotnet, so Entities cannot hold it, and a jam does not have the two weeks ECS takes to become productive. Advancenine used DOTS after a year on a game aiming at tens of thousands of enemies; Hollowtide's numbers are a hundredth of that. Structure of arrays in plain C# gives most of the benefit for none of the setup.
- **Burst or Jobs inside the sim.** Breaks the "no UnityEngine" wall and the headless runner. Render side only.
- **Threads before the benchmark says so.** The sim-on-its-own-thread layout (section 2) is the one threading change worth doing blind. Everything else waits for a number.
- **Custom allocators, unsafe pointers, `stackalloc` cleverness, object pooling libraries.** Fixed arrays and a free list are the whole trick. Unsafe code also complicates the web build.
- **Quadtrees, k-d trees, spatial hashing libraries, Unity Physics for queries.** `Physics.OverlapSphere` per tower per tick, Rigidbodies on enemies, colliders for arrows: all of it is slower than the grid and lives on the wrong side of the wall.
- **NavMesh agents, per-unit A* every tick, steering packages.** One flow field.
- **An Animator, a Rigidbody, a Collider or a particle system per enemy or per projectile.** Pooled models for the few, instanced meshes for the many.
- **A generic store framework.** Write `EnemyStore` by hand, then `ProjectileStore` by hand, and only if a third one looks identical pull out a helper. The contract already says a thing is generic when it has two users.
- **Optimising the day half.** Refiners, hoppers, the pile, fog reveal and the hero are dozens of things. Write them plainly; they will never show up in the profile.
- **Premature floats-to-fixed-point.** Determinism per platform holds with floats as long as the tick is single-threaded and sums happen in a fixed order. Cross-platform replay is not a jam goal.

## 9. Summary of costs

| Item | Owner | Days | Must or may |
|---|---|---|---|
| Struct-of-array stores, composite ids, free lists, State as a view | shift-sim | 2 | must, day one |
| Render snapshot, double buffer, sim on its own thread (desktop) | shift-world | 1.5 | must, week one |
| Bucket grid, counting sort, 4 m cells | shift-sim | 1 | must |
| Flow field on 2 m cells, dirty refresh, wall cost, two fields | shift-sim | 1.5 | must |
| Allocation-free tick, int kinds, struct events, caps from content | shift-sim | 0 extra if from the start | must |
| Benchmark and determinism check | shift-sim | 1 | must, week one |
| Pools indexed by slot, instanced belt items and projectiles, interpolation | shift-world | 2.5 | must |
| Mesh flipbook crowds for enemies | shift-world | 2 | must for 2,000 enemies; if it slips, cap enemies at 300 with Animators and ship |
| Culling by camera rectangle, pooled hit effects | shift-world | 1 | should |
| Burst job for matrix fill and interpolation (desktop) | shift-world | 0.5 | may, after measuring |
| Parallel phases inside the tick behind a flag | shift-sim | 2 | may, only if the benchmark fails |
| Web profile with lower caps and 30 fps target | shift-world and shift-content | 0.5 | must before M2 |

Total of the musts: about 11 worker days spread over two workers, inside the two weeks of ring 1, and most of it is work the game needs anyway.

## 10. Frame pacing rule (added 2026-11-04 by shift-world, after Yassine's graphics card ran at full load)

The Mac app had vsync off in both quality levels and no frame rate target, so it drew as many frames as the graphics card could make and kept it at full load. The rule since then, in unity/Assets/Hollowtide/World/Core/FrameCap.cs:

- Mac: vsync on (one frame per screen refresh) and a target of 60 frames a second.
- Web: the browser paces frames itself; the target is 60 there too.
- 15 frames a second while the window is not in front or the game is paused (clock speed 0).
- The admin panel's "Frame cap: 30 / 60" row sets the playing rate (default 60, 30 for battery play). Below 60 vsync is switched off so the 30 target holds (vsync would round it up to the screen's rate).
- Antialiasing on the Mac quality level is 2x, not 4x: the outline shader already draws the edges.

Example: on a 120 Hz Mac screen the game draws 60 frames a second while playing, 30 with the battery cap, and 15 when you switch to another window.
