# Codex review A: the pure simulation, 5 November 2026

Run by shift-game-collect-info on the go from shift-game-design. Codex (gpt-5.6-sol, the codex-review skill's model, read-only sandbox, its usual effort) read an export of the committed files at commit 6a00e6e (sim/Core, sim/Game, sim-tests, content/, docs/DESIGN.md, docs/CONTRACT.md); uncommitted working files were left out on purpose. The prompt is /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/reviews/codex-A-prompt.md with two additions: judge against the 5 Nov decisions (one tile, core bills, giver to taker), and use the finding shape of the 4 Nov reviews. The sim is not quiet today, so a finding may already be fixed in a later commit; each one names the committed line it was read at.

Triage by shift-game-collect-info: every finding was checked against the same export. "Confirmed" means the code at that line does what Codex says and the design says otherwise. "Set aside" means pre-existing, already decided, already reported, or not a sim fault, with the reason.

## Findings, Codex's words, with the triage line under each

1. **Serious** [World.Tiles.cs:528]. Defect: a belt ending against another belt's side is linked directly into that belt, contrary to the 5 Nov rule requiring a merge. Scenario: the player drags a belt into a trunk's side and items join the trunk without constructing a merge. Fix: leave side endpoints disconnected or return `belt_crossing`, remove the direct `BeltNext.Merge` path, and correct TileTests.cs:135.

   Triage: confirmed. DESIGN.md line 92 (5 Nov, "No side joins") says a belt ending against another belt's side does not feed it and the ghost must say "Ends here. Drop a belt merge on the other belt to join". The committed relink (World.Tiles.cs 523 to 528) still sets BeltNext.Merge with MergeDist at the flank, and TileTests.cs 135 asserts the side join is Ok. Also for shift-game-design: DESIGN.md lines 81 and 272 still carry the old wording ("joining a belt's side or a merge", "a belt may end into the side of another belt"), so the design contradicts itself until those two lines are updated. Note this is the same code path as the 4 Nov merge starvation finding; removing the side join removes that bug with it.

2. **Serious** [Sim.Commands.cs:552]. Defect: hero loading does not check whether the item's level is unlocked. Scenario: a level one hero takes locked stone or iron from a pile and carries it despite the progression lock. Fix: reject loading when `World.ItemOpen(item)` is false.

   Triage: confirmed. The first map starts with 20 stone in the pile, so a level 1 player meets this in the first minute. Same as journeys finding 3 in docs/JOURNEYS-2026-11-05.md.

3. **Serious** [Sim.Commands.cs:587]. Defect: hero unload Check considers only the target's table shape, while the task later uses `World.Accepts` and can silently cancel. Scenario: the player unloads into a full tower, a wreck, or a refiner with a locked recipe, Check succeeds, then no item moves. Fix: make Check call the same acceptance logic used by the task for every carried slot.

   Triage: confirmed. DoHeroUnload (587 to 605) answers by role and table, Sim.Hero.cs 208 to 212 then asks World.Accepts per slot and drops the task with no event when nothing fits. The stone at level 1 case is the one a new player meets; a full tower is the other.

4. **Serious** [Sim.cs:550]. Defect: all prebuilt structures are placed regardless of their required core level, and copying options for a map with `MaxRing` also loses `StartLevel`. Scenario: restarting equilibrium at level one leaves level three to five towers and refiners standing and operational. Fix: preserve `StartLevel` and omit or disable every structure whose level has not been reached.

   Triage: confirmed in the code (Sim.cs 83 builds a new SimOptions without StartLevel; PlacePrebuilt never asks LevelReached), but it only touches the equilibrium map, which is a dev world and prebuilt by design. Minor for the jam. Note the admin panel's SetCoreLevel reaches the same state on any map (a level 2 mine standing after the level is set back to 1), which is admin use, not play.

5. **Serious** [World.Structures.cs:334]. Defect: rebuilding a wreck does not check for enemies occupying its now passable footprint. Scenario: an enemy walks onto destroyed rubble and the player rebuilds, embedding the enemy inside a solid structure. Fix: refuse rebuilding while any live enemy overlaps the footprint.

   Triage: confirmed, CheckRebuild asks only wrecked or not. Rare in play (rebuild is a daytime act and daylight burns enemies within 5 s), so Minor; the fix is the same under_attack style refusal Remove already has.

6. **Serious** [Sim.cs:415]. Defect: a wrecked outpost still satisfies `OutpostSees`. Scenario: enemies destroy the outpost, but the player continues receiving the next rift wave preview without rebuilding it. Fix: require the outpost to be alive and not wrecked.

   Triage: confirmed, OutpostSees tests the slot and the kind, never Wrecked; CONTRACT section 5 says a wreck sees nothing. Outposts are ring 2, so not in the shipped ring 0, but it is a one-line fix.

7. **Serious** [World.Combat.cs:721]. Defect: the simulation accepts a map with no ground route and stalled enemies merely push against impassable terrain until sunlight kills them. Scenario: a sealed ridge makes every ground wave harmless and allows an automatic six night victory. Fix: reject map creation unless each active rift has at least one valid summer ground route.

   Triage: set aside. DESIGN.md line 223 puts that check in the map tooling (check-maps plus a headless run on both lanes), and "nothing with no road ever walks through rock, forest, water or a cliff, it waits" is the decided behaviour. A player can still seal a lane with walls on purpose, and then the walkers break through by the time rule, which is a different path. Worth a sim-level assert at Create only if shift-game-design wants the belt and braces.

8. **Serious** [World.cs:370]. Defect: the world hash omits outcome-driving state including structure positions, kinds, ammo distribution, targeting rules, belt topology, projectile damage, and enemy status. Scenario: two divergent replays can report the same hash immediately and diverge only later. Fix: hash every outcome-driving field in stable slot and item order.

   Triage: set aside as a tooling weakness, not a player fault. True that AddToHash (World.cs 346 to 380) hashes ids, positions, hp, stock totals and belt items but not kinds, rules or ammo; a divergence in those shows up in the hash a few ticks later through positions and hp. Cheap to widen when shift-sim next touches it.

9. **Serious** [World.cs:440]. Defect: spawn positions use `Math.Sin` and `Math.Cos`, then hash their floating point bits exactly. Scenario: the same seed and command log on different runtimes can produce different positions, targeting, and hashes. Fix: generate offsets with deterministic integer or fixed-point arithmetic.

   Triage: set aside, already reported as finding 10 of docs/reviews/sim-rules-2026-11-04.md. Still open.

10. **Minor** [Sim.cs:618]. Defect: closing a rift clears its spawn jobs but leaves `Visible` and `NextWave` stale. Scenario: the player kills the warden mid-wave and the closed rift continues advertising a visible pending wave. Fix: clear visibility and the preview list when the rift closes.

    Triage: confirmed, OnEnemyDied sets Open false and clears the jobs (the 4 Nov fix) but not Visible or NextWave, which only refresh at the next dusk. The screen keeps tonight's preview over a closed rift for the rest of the night.

11. **Minor** [Sim.cs:237]. Defect: transition ticks allocate arrays and objects despite the no-allocation tick requirement. Scenario: a core level-up, first night wave construction, or first fork relink allocates during Tick and can cause a web runtime hitch. Fix: preallocate reusable bill, wave, and fork-chain storage and test allocation on transition ticks.

    Triage: confirmed for OpenBill (a new int[] per level up, inside the tick through GrowWhenBillIsPaid). Five small arrays a game; the rule in CONTRACT section 5 is zero allocation, so allocate once in Create and clear.

12. **Minor** [Bot.Generic.cs:20]. Defect: `GapTowers` is mutable static state outside the seed and command log. Scenario: one test or tool enables it and later bot runs in the same process produce different commands from identical inputs. Fix: make it an instance option recorded in run configuration.

    Triage: confirmed; bot and tests only, never a player.

13. **Minor** [TileTests.cs:409]. Defect: the merge corner test uses `result.Reversed == false || true`, which is always true and never verifies `no_fit`. Scenario: an invalid corner merge is accepted and the named regression test still passes. Fix: assert the exact refusal result and unchanged topology.

    Triage: confirmed. The test is named "A merge on a corner it cannot take says no_fit" and never checks no_fit; line 409 is a placeholder that always passes.

14. **Minor** [Nov4Tests.cs:660]. Defect: the command-log replay test only serializes strings and never replays two simulations or compares results. Scenario: replay order, refusal, or hash divergence breaks while the test remains green. Fix: run the original and decoded logs from identical seeds and compare command results and full hashes at matching ticks.

    Triage: confirmed. The test round-trips the text and compares ToString; the real replay lives in tools/headless and is not under test.

## Checked and found sound (Codex's list)

- Belt drag direction is normalized from giver to taker.
- Removing belts and forks returns buffered items and relinks before the next step.
- Merge removal loses no hidden buffer because merges hold no items.
- Hero death during unloading returns the remaining carried stacks.
- Frozen towers stop firing and reconsider ammunition after thawing.
- Core delivery fills the current bill first, places surplus in the core pile, and levels after the world step.
- Closing a rift correctly cancels its unspawned jobs while leaving already spawned enemies alive.
- Gate and wall destruction restamps edge blockers.
- Content distances are converted from tiles through the configured tile scale.
- Core simulation traversal generally uses stable slot order and deterministic ID tie breaks.

## Unsure (Codex's list)

- The external map tooling may intend to reject maps with no gap before `Sim.Create`, but that enforcement is not present in the reviewed simulation.
- The repository export does not include the restart bridge, so its exact lower-level reset sequence could not be checked.

## The ten to route, in order

1. Side joins still link a belt into another belt's flank (World.Tiles.cs 523 to 528, TileTests.cs 135) against the 5 Nov "No side joins" decision; and DESIGN.md lines 81 and 272 still say the old rule. shift-sim, shift-game-design.
2. The hero may load a locked item (Sim.Commands.cs 552): the 20 start stone at level 1. shift-sim.
3. The unload order is accepted and then does nothing (Sim.Commands.cs 587 against Sim.Hero.cs 208): no event, no reason. shift-sim.
4. A wrecked outpost still shows the wave preview (Sim.cs 415). shift-sim.
5. A closed rift keeps Visible and NextWave until the next dusk (Sim.cs 618). shift-sim.
6. Prebuilt structures ignore the core level and StartLevel is dropped when a map sets MaxRing (Sim.cs 83 and 550); equilibrium only. shift-sim.
7. Rebuild never checks for an enemy on the footprint (World.Structures.cs 334). shift-sim.
8. OpenBill allocates inside the tick on every level up (Sim.cs 237). shift-sim.
9. TileTests.cs 409 asserts `|| true`, the no_fit corner case is untested. shift-sim.
10. Nov4Tests.cs 660 round-trips the log text and never replays it. shift-sim.

Set aside: map with no gap (tooling by design), the hash's coverage (tooling, widen when convenient), Math.Sin and Math.Cos (already reported 4 Nov), the bot's static GapTowers (bot only).
