using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, content's words audit: refusal codes no test reached. Each one here is reached the way a player reaches it.
    public class RefusalCodeTests
    {
        readonly ITestOutputHelper output;
        public RefusalCodeTests(ITestOutputHelper output) { this.output = output; Fixtures.UsePlanks(); }   // written on the sawmill as a maker: the content from before one wood (15 Nov)

        static Hollowtide.Game.Sim Valley()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetCoreLevel(5));
            sim.Apply(new DebugBuildRadius(200));
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        static int First(Hollowtide.Game.Sim sim, string kind)
        {
            var b = sim.World.Buildings;
            for (int i = 0; i < b.High; i++) if (b.IsAlive(i) && sim.State.BuildingKindName(b.Items[i].Kind) == kind) return b.Items[i].Id;
            return 0;
        }

        static int NodeNear(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var n = sim.World.Nodes;
            int best = -1; float bd = float.MaxValue;
            for (int s = 0; s < n.High; s++)
            {
                if (!n.IsAlive(s) || n.Items[s].Kind < 0 || sim.State.NodeKindName(n.Items[s].Kind) != kind) continue;
                float d = Vec2.Dist(n.Items[s].Pos, at);
                if (d < bd) { bd = d; best = n.Items[s].Id; }
            }
            return best;
        }

        [Fact]
        public void The_hero_unloading_nothing_says_stack_empty_and_loading_from_a_tower_says_not_a_storehouse()
        {
            var sim = Valley();
            int fire = First(sim, "hearthfire");
            Assert.Equal(Reasons.StackEmpty, sim.Check(new HeroUnload(fire)).Reason);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(8, 8), 0));
            Assert.True(tower.Ok, tower.Reason);
            Assert.Equal(Reasons.NotAStorehouse, sim.Check(new HeroLoad(tower.Id, "wood")).Reason);   // the fire is a store (the pile), a tower is not
        }

        [Fact]
        public void The_base_cannot_move_and_a_ruin_cannot_move_or_be_reinforced()
        {
            var sim = Valley();
            int fire = First(sim, "hearthfire");
            Assert.Equal("not_movable", sim.Check(new MoveBuilding(fire, sim.Map.Hearthfire + new Vec2(10, 0), 0)).Reason);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(8, 8), 0));
            Assert.True(tower.Ok, tower.Reason);
            for (int t = 0; t < 20 * 10; t++) sim.Tick();                                       // built
            sim.Apply(new DebugHit(tower.Id, 100000));
            sim.Tick();
            Assert.True(sim.World.Buildings.TryResolve(tower.Id, out int ts), "a hit building stays as a ruin");
            Assert.True(sim.World.Buildings.Items[ts].Wrecked);
            Assert.Equal("wrecked", sim.Check(new MoveBuilding(tower.Id, sim.Map.Hearthfire + new Vec2(12, 8), 0)).Reason);
            Assert.Equal("wrecked", sim.Check(new UpgradeBuilding(tower.Id)).Reason);
        }

        [Theory]
        [InlineData("day")]
        [InlineData("night")]
        public void Enemies_that_put_the_fire_out_end_the_run_by_day_or_night_and_a_command_after_says_run_over(string phase)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetPhase(phase));
            int fire = First(sim, "hearthfire");
            Assert.True(sim.World.Buildings.TryResolve(fire, out int fs));
            sim.Apply(new DebugHit(fire, sim.World.Buildings.Items[fs].Hp - 5));                 // nearly out: what is left is the enemies' to take
            sim.Apply(new DebugSpawnEnemyAt("runner", sim.Map.Hearthfire + new Vec2(4, 0), 12, 1f));
            int t = 0;
            for (; t < 20 * 60 && sim.Outcome == Outcome.Running; t++) sim.Tick();
            output.WriteLine($"{phase}: {sim.Outcome} after {t / 20f} s, fire hp {sim.World.Buildings.Items[fs].Hp}");
            Assert.Equal(Outcome.Lost, sim.Outcome);
            Assert.Equal(Reasons.RunOver, sim.Check(new HeroMove(sim.Map.Hearthfire + new Vec2(3, 3))).Reason);
        }

        [Fact]
        public void A_debug_kill_of_the_fire_by_day_ends_the_run_too()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetPhase("day"));
            sim.Apply(new DebugKill(First(sim, "hearthfire")));
            sim.Tick();
            Assert.Equal(Outcome.Lost, sim.Outcome);
        }

        [Fact]
        public void A_sawmill_dropped_against_the_fire_says_no_room_for_a_belt()
        {
            var sim = Valley(); sim.World.Rules = World.RulesOnePort - 1;   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            var h = sim.Map.Hearthfire;
            var line = sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { h + new Vec2(0.5f, 10.5f), h + new Vec2(0.5f, 1.5f) }));   // wood would come down this into the fire
            Assert.True(line.Ok, line.Reason);
            var ghost = sim.Check(new PlaceBuilding("sawmill", h + new Vec2(0.5f, 3.5f), 0));       // the ghost warns before he places it
            output.WriteLine($"ghost: {ghost.Ok} {ghost.Warning} at {ghost.RefusedAt}");
            Assert.True(ghost.Ok);
            Assert.Equal(Reasons.OutputBlocked, ghost.Warning);
            Assert.NotNull(ghost.RefusedAt);
            Assert.True(Vec2.Dist(ghost.RefusedAt.Value, h) < 1f);                              // it faces the fire
            Assert.Null(sim.Check(new PlaceBuilding("sawmill", h + new Vec2(0.5f, 6.5f), 0)).Warning);   // a tile further up, the belt below takes its planks
            var mill = sim.Apply(new PlaceBuilding("sawmill", h + new Vec2(0.5f, 3.5f), 0));        // across it, its front row against the fire (seed 7)
            output.WriteLine($"mill: {mill.Ok} {mill.Reason}");
            Assert.True(mill.Ok, mill.Reason);
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            var again = sim.RouteBelt(mill.Id, First(sim, "hearthfire"));
            output.WriteLine($"route: {again.Ok} {again.Reason} {string.Join(" ", again.Points)}");
            Assert.False(again.Ok);
            Assert.Equal(Reasons.NoRoom, again.Reason);                                         // touching, no belt between: not linked, and no room for one
        }

        [Fact]
        public void A_ground_tower_asked_to_shoot_a_bat_says_cannot_hit_air()
        {
            var sim = Valley();
            var cat = sim.Apply(new PlaceBuilding("catapult", sim.Map.Hearthfire + new Vec2(8, 8), 0));
            Assert.True(cat.Ok, cat.Reason);
            sim.Apply(new DebugSpawnEnemyAt("bat", sim.Map.Hearthfire + new Vec2(14, 14), 1, 1f));
            int bat = 0;
            var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && sim.Content.Tables.Enemies[e.kind[s]].Name == "bat") bat = e.IdOf(s);
            Assert.NotEqual(0, bat);
            var r = sim.Check(new AttackTarget(new System.Collections.Generic.List<int> { cat.Id }, bat));
            Assert.Equal(Hollowtide.Game.Sim.CannotHitAir, r.Reason);
        }

        [Fact]
        public void A_maker_whose_output_already_runs_somewhere_says_no_output_and_where()
        {
            var sim = Valley(); sim.World.Rules = World.RulesOnePort - 1;   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            var h = sim.Map.Hearthfire;
            var mill = sim.Apply(new PlaceBuilding("sawmill", h + new Vec2(8.5f, 8.5f), 0));
            Assert.True(mill.Ok, mill.Reason);
            int belts = 0;
            for (int i = 0; i < 4; i++)                                                         // every front tile it gives on, belted to the fire
            {
                var toFire = sim.RouteBelt(mill.Id, First(sim, "hearthfire"));
                if (!toFire.Ok) break;
                Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(toFire.Points))).Ok);
                belts++;
                sim.Tick();
            }
            Assert.True(belts > 0);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(16, 2), 0));
            Assert.True(tower.Ok, tower.Reason);
            sim.Tick();
            var r = sim.RouteBelt(mill.Id, tower.Id);
            output.WriteLine($"mill to tower: {r.Ok} {r.Reason} output to {r.OutputTo} at {r.OutputAt}");
            Assert.False(r.Ok);
            Assert.Equal("no_output", r.Reason);
            Assert.NotEqual(0, r.OutputTo);
        }

        [Fact]
        public void A_junction_put_at_a_makers_taken_output_shares_arrows_with_a_second_tower()
        {
            // ui's guided-stone seed 7: the combiner's arrows run to tower 1; tower 2 asks, gets no_output at OutputAt; a junction goes there and a
            // belt from it to tower 2. Tower 2 must get arrows too.
            var sim = Valley();
            var h = sim.Map.Hearthfire;
            var comb = sim.Apply(new PlaceBuilding("combiner", h + new Vec2(10.5f, 10.5f), 0));
            Assert.True(comb.Ok, comb.Reason);
            var t1 = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(11, 2), 0));
            Assert.True(t1.Ok, t1.Reason);
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            var r1 = sim.RouteBelt(comb.Id, t1.Id);
            Assert.True(r1.Ok, r1.Reason);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(r1.Points))).Ok);
            output.WriteLine($"to tower 1: {string.Join(" ", r1.Points)}");
            var t2 = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(4, 6), 0));
            Assert.True(t2.Ok, t2.Reason);
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            var r2 = sim.RouteBelt(comb.Id, t2.Id);
            output.WriteLine($"to tower 2: {r2.Ok} {r2.Reason} at {r2.OutputAt}");
            Vec2 jAt = r2.Ok ? r1.Points[0] + new Vec2(0, -1) : r2.OutputAt;                     // the belt's first tile, just out of the combiner's front
            var j = sim.Apply(new PlaceBuilding("belt_junction", jAt, 0));
            Assert.True(j.Ok, j.Reason);
            sim.Tick();
            var r3 = sim.RouteBelt(j.Id, t2.Id);
            output.WriteLine($"junction at {jAt} to tower 2: {r3.Ok} {r3.Reason} {string.Join(" ", r3.Points)}");
            Assert.True(r3.Ok, r3.Reason);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(r3.Points))).Ok);
            int arrow = sim.State.ItemIndex("stone_arrow");
            bool held(int id) { sim.World.Buildings.TryResolve(id, out int bs); var b = sim.World.Buildings.Items[bs]; return (b.Stock != null && b.Stock[arrow] > 0) || (b.Shots != null && b.Shots[arrow] > 0); }
            int tk = 0;
            for (; tk < 20 * 120 && !(held(t1.Id) && held(t2.Id)); tk++)
            {
                if (tk % 40 == 0 && sim.World.Buildings.TryResolve(comb.Id, out int feedSlot))       // its hopper kept topped up with planks and stone
                {
                    ref var cb = ref sim.World.Buildings.items[feedSlot];
                    if (cb.Stock != null) { cb.Stock[sim.State.ItemIndex("plank")] = 5; cb.Stock[sim.State.ItemIndex("stone")] = 5; }
                }
                sim.Tick();
            }
            sim.World.Buildings.TryResolve(comb.Id, out int cs);
            output.WriteLine($"after {tk / 20} s: tower 1 {held(t1.Id)}, tower 2 {held(t2.Id)}, combiner stall {sim.World.Buildings.Items[cs].Stall}");
            Assert.True(held(t2.Id), "tower 2 never got a stone arrow");
        }

        [Fact]
        public void A_junction_at_output_at_with_the_fire_and_tower_one_already_fed_shares_with_tower_two()
        {
            // ui's guided-stone seed 7: the combiner's arrows run to tower 1; tower 2 asks, gets no_output at OutputAt; a junction goes there and a
            // belt from it to tower 2. Tower 2 must get arrows too.
            var sim = Valley();
            var h = sim.Map.Hearthfire;
            var comb = sim.Apply(new PlaceBuilding("combiner", h + new Vec2(10.5f, 10.5f), 0));
            Assert.True(comb.Ok, comb.Reason);
            var t1 = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(11, 2), 0));
            Assert.True(t1.Ok, t1.Reason);
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            var r1 = sim.RouteBelt(comb.Id, t1.Id);
            Assert.True(r1.Ok, r1.Reason);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(r1.Points))).Ok);
            output.WriteLine($"to tower 1: {string.Join(" ", r1.Points)}");
            var t2 = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(4, 6), 0));
            Assert.True(t2.Ok, t2.Reason);
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            for (int i = 0; i < 3 && sim.RouteBelt(comb.Id, t2.Id).Ok; i++)                   // as in seed 7: its other fronts run to the fire
            {
                var rf = sim.RouteBelt(comb.Id, First(sim, "hearthfire"));
                if (!rf.Ok) break;
                Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(rf.Points))).Ok);
                output.WriteLine($"to the fire: {string.Join(" ", rf.Points)}");
                sim.Tick();
            }
            var r2 = sim.RouteBelt(comb.Id, t2.Id);
            Assert.False(r2.Ok);
            output.WriteLine($"to tower 2: {r2.Ok} {r2.Reason} at {r2.OutputAt}");
            Vec2 jAt = r2.OutputAt;                                                              // where the router says its output goes
            var j = sim.Apply(new PlaceBuilding("belt_junction", jAt, 0));
            Assert.True(j.Ok, j.Reason);
            sim.Tick();
            var r3 = sim.RouteBelt(j.Id, t2.Id);
            output.WriteLine($"junction at {jAt} to tower 2: {r3.Ok} {r3.Reason} {string.Join(" ", r3.Points)}");
            Assert.True(r3.Ok, r3.Reason);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(r3.Points))).Ok);
            int arrow = sim.State.ItemIndex("stone_arrow");
            bool held(int id) { sim.World.Buildings.TryResolve(id, out int bs); var b = sim.World.Buildings.Items[bs]; return (b.Stock != null && b.Stock[arrow] > 0) || (b.Shots != null && b.Shots[arrow] > 0); }
            int tk = 0;
            for (; tk < 20 * 120 && !(held(t1.Id) && held(t2.Id)); tk++)
            {
                if (tk % 40 == 0 && sim.World.Buildings.TryResolve(comb.Id, out int feedSlot))       // its hopper kept topped up with planks and stone
                {
                    ref var cb = ref sim.World.Buildings.items[feedSlot];
                    if (cb.Stock != null) { cb.Stock[sim.State.ItemIndex("plank")] = 5; cb.Stock[sim.State.ItemIndex("stone")] = 5; }
                }
                sim.Tick();
            }
            sim.World.Buildings.TryResolve(comb.Id, out int cs);
            output.WriteLine($"after {tk / 20} s: tower 1 {held(t1.Id)}, tower 2 {held(t2.Id)}, combiner stall {sim.World.Buildings.Items[cs].Stall}");
            Assert.True(held(t2.Id), "tower 2 never got a stone arrow");
        }

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void Following_the_branch_advice_each_time_feeds_every_tower_from_one_maker(int towers)
        {
            // 13 Nov, ui's guided-stone seed 7: tower 3 got no_output at OutputAt, a junction there had no free side, and the route from it said
            // no_output again for 3 minutes. Each tower now follows the advice once: draw from the junction it names, or put one where it says.
            var sim = Valley();
            var h = sim.Map.Hearthfire;
            var comb = sim.Apply(new PlaceBuilding("combiner", h + new Vec2(10.5f, 10.5f), 0));
            Assert.True(comb.Ok, comb.Reason);
            var spots = new[] { new Vec2(11, 2), new Vec2(4, 6), new Vec2(18, 12), new Vec2(10, 19) };
            var ids = new System.Collections.Generic.List<int>();
            for (int k = 0; k < towers; k++)
            {
                var want = h + spots[k];
                for (int d = 1; d < 8 && !sim.Check(new PlaceBuilding("arrow_tower", want, 0)).Ok; d++)   // the nearest open ground to the wish
                    foreach (var o in new[] { new Vec2(d, 0), new Vec2(-d, 0), new Vec2(0, d), new Vec2(0, -d) })
                        if (sim.Check(new PlaceBuilding("arrow_tower", h + spots[k] + o, 0)).Ok) { want = h + spots[k] + o; break; }
                var t = sim.Apply(new PlaceBuilding("arrow_tower", want, 0));
                Assert.True(t.Ok, $"tower {k + 1}: {t.Reason}");
                ids.Add(t.Id);
                for (int s = 0; s < 20 * 6; s++) sim.Tick();
                if (k == 1)                                                                     // as in seed 7: its other fronts run to the fire
                    for (int i = 0; i < 3 && sim.RouteBelt(comb.Id, t.Id).Ok; i++)
                    {
                        var rf = sim.RouteBelt(comb.Id, First(sim, "hearthfire"));
                        if (!rf.Ok) break;
                        Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(rf.Points))).Ok);
                        sim.Tick();
                    }
                var r = sim.RouteBelt(comb.Id, t.Id);
                output.WriteLine($"tower {k + 1}: {r.Ok} {r.Reason} at {r.OutputAt} from junction {r.FromJunction}");
                int from = comb.Id;
                if (!r.Ok)
                {
                    Assert.Equal("no_output", r.Reason);
                    if (r.FromJunction) from = r.OutputTo;
                    else
                    {
                        var j = sim.Apply(new PlaceBuilding("belt_junction", r.OutputAt, 0));
                        Assert.True(j.Ok, $"junction at {r.OutputAt}: {j.Reason}");
                        from = j.Id;
                        sim.Tick();
                    }
                    r = sim.RouteBelt(from, t.Id);
                    output.WriteLine($"  then from {from}: {r.Ok} {r.Reason} {string.Join(" ", r.Points)}");
                    Assert.True(r.Ok, $"tower {k + 1}: the advice did not work: {r.Reason}");
                }
                var laid = sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(r.Points)));
                Assert.True(laid.Ok, $"tower {k + 1}: {laid.Reason}");
                sim.Tick();
            }
            int arrow = sim.State.ItemIndex("stone_arrow");
            bool held(int id) { sim.World.Buildings.TryResolve(id, out int bs); var b = sim.World.Buildings.Items[bs]; return (b.Stock != null && b.Stock[arrow] > 0) || (b.Shots != null && b.Shots[arrow] > 0); }
            int tk = 0;
            for (; tk < 20 * 240 && !ids.TrueForAll(held); tk++)
            {
                if (tk % 40 == 0 && sim.World.Buildings.TryResolve(comb.Id, out int feedSlot))       // its hopper kept topped up with planks and stone
                {
                    ref var cb = ref sim.World.Buildings.items[feedSlot];
                    if (cb.Stock != null) { cb.Stock[sim.State.ItemIndex("plank")] = 5; cb.Stock[sim.State.ItemIndex("stone")] = 5; }
                }
                sim.Tick();
            }
            output.WriteLine($"after {tk / 20} s: " + string.Join(", ", ids.ConvertAll(id => held(id).ToString())));
            for (int k = 0; k < towers; k++) Assert.True(held(ids[k]), $"tower {k + 1} never got a stone arrow");
        }

        [Fact]
        public void A_maker_with_its_output_taken_and_a_tower_walled_in_says_no_branch()
        {
            // 13 Nov: no junction on the maker's belts, standing or new, can reach a tower inside a closed ring of walls (belts do not cross walls).
            var sim = Valley();
            var h = sim.Map.Hearthfire;
            var comb = sim.Apply(new PlaceBuilding("combiner", h + new Vec2(10.5f, 10.5f), 0));
            Assert.True(comb.Ok, comb.Reason);
            var t1 = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(11, 2), 0));
            Assert.True(t1.Ok, t1.Reason);
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            var r1 = sim.RouteBelt(comb.Id, t1.Id);
            Assert.True(r1.Ok, r1.Reason);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(r1.Points))).Ok);
            var c = new Vec2((float)System.Math.Round(h.x) - 6, (float)System.Math.Round(h.y) + 14);   // a tower in a 6 by 6 ring of walls
            var t2 = sim.Apply(new PlaceBuilding("arrow_tower", c, 0));
            Assert.True(t2.Ok, t2.Reason);
            foreach (var (a, b) in new[] { (c + new Vec2(-3, -3), c + new Vec2(3, -3)), (c + new Vec2(3, -3), c + new Vec2(3, 3)), (c + new Vec2(3, 3), c + new Vec2(-3, 3)), (c + new Vec2(-3, 3), c + new Vec2(-3, -3)) })
            {
                var w = sim.Apply(new PlaceWall(a, b, "palisade"));
                Assert.True(w.Ok, w.Reason);
            }
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            var r = sim.RouteBelt(comb.Id, t2.Id);
            output.WriteLine($"to the walled tower: {r.Ok} {r.Reason}");
            Assert.Equal(Reasons.NoBranch, r.Reason);
        }

        [Fact]
        public void A_belt_route_between_ids_that_are_not_buildings_says_not_found()
        {
            var sim = Valley();
            Assert.Null(sim.World.RouteBelt(987654, First(sim, "hearthfire"), out string why));
            Assert.Equal("not_found", why);
        }
    }
}
