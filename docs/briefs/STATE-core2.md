# feed-the-towers-core2: state, 27 Nov

A second rules worker (sim/, sim-tests/) beside feed-the-towers-core. Same rules as docs/briefs/STATE-core.md (read it first): tests through make targets only, a new rules level with its own number, B16 never rises (new code in new nullable partial files, edits to old files kept on their lines).

## Landed 27 Nov: FTT-381 belt elevator, rules 147, save generation 48

- A belt line drawn straight across a cliff edge lays an elevator: the two belt tiles on either side of the edge, bound as one (sim/Core/World.Elevator.cs). The first tile is longer by the rise, so things keep the belt's speed and spacing and arrive later by rise over speed.
- Its row is belt_elevator (read in sim/Game/Sim.Elevator.cs). The live content has no row yet (card elevator-row), so the live game still says too_steep.
- Hooks in old files, one line each: BeltBars and RulesNow (World.Structures.cs), Pinned (World.Tiles.cs), CheckBelt, BeltGroundWhy, AddBelt, FreeBeltTile (World.BeltLaying.cs), the death loop (World.Dead.cs), ruins (World.BeltRuins.cs), steps (World.BeltTiers.cs, Sim.BeltTiers.cs), build seconds (World.Sites.cs), no junction or building on it (World.Forks.cs), price and line statuses (Sim.Placing.cs).
- Tests: sim-tests/Game/BeltElevatorTests.cs, 17, 16 red with the rule switched off, all green with it.

## Open

- His 20:22 ask (cliffs not at a clean 90 degrees): the rules accept any straight crossing of one edge, a corner of a stepped edge included (test On_a_cliff_whose_edge_is_not_a_clean_straight_wall...). Measuring every map's cliff faces is not rules work.
- The FTT-373 port check is not written yet; the elevator's in and out are the middles of its outer sides on one straight line (test Its_in_and_out...).
- A line may still end on the side of an elevator tile (a dead end, it links nothing, rules 18).
