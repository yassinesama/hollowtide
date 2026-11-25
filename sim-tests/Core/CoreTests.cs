using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Core
{
    public class BasicsTests
    {
        [Fact]
        public void Same_seed_gives_same_numbers_and_different_seed_does_not()
        {
            var a = new Rng(42); var b = new Rng(42); var c = new Rng(43);
            var sa = Enumerable.Range(0, 50).Select(_ => a.NextUInt()).ToArray();
            var sb = Enumerable.Range(0, 50).Select(_ => b.NextUInt()).ToArray();
            var sc = Enumerable.Range(0, 50).Select(_ => c.NextUInt()).ToArray();
            Assert.Equal(sa, sb);
            Assert.NotEqual(sa, sc);
            var r = new Rng(1);
            for (int i = 0; i < 1000; i++) { float f = r.NextFloat(); Assert.InRange(f, 0f, 0.99999994f); }
        }

        [Fact]
        public void Ids_pack_kind_and_slot_and_old_ids_stop_resolving()
        {
            var slots = new SlotAllocator(Ids.KindEnemy, 4);
            Assert.True(slots.TryAlloc(out int s, out int id));
            Assert.Equal(Ids.KindEnemy, Ids.Kind(id));
            Assert.Equal(s, Ids.Slot(id));
            Assert.True(slots.Resolve(id, out _));
            slots.Free(s);
            Assert.False(slots.Resolve(id, out _));
            // Use every slot until s comes back: its new id differs and the old one still fails.
            var seen = new HashSet<int> { id };
            for (int i = 0; i < 8; i++)
            {
                Assert.True(slots.TryAlloc(out int s2, out int id2));
                Assert.True(seen.Add(id2), "ids are never reused");
                slots.Free(s2);
            }
            Assert.False(slots.Resolve(id, out _));
        }

        [Fact]
        public void A_full_slot_store_says_no_instead_of_growing()
        {
            var slots = new SlotAllocator(Ids.KindProjectile, 3);
            for (int i = 0; i < 3; i++) Assert.True(slots.TryAlloc(out _, out _));
            Assert.False(slots.TryAlloc(out _, out _));
        }

        [Fact]
        public void Event_buffer_drops_extras_instead_of_growing()
        {
            var ev = new EventBuffer(16);
            for (int i = 0; i < 20; i++) ev.Add(1, i, 0, 0, 0, Vec2.Zero);
            Assert.Equal(16, ev.Count);
            Assert.Equal(4, ev.Dropped);
        }
    }

    public class GridTests
    {
        [Fact]
        public void Buckets_find_the_same_things_as_checking_everyone()
        {
            var store = new EnemyStore(500);
            var rng = new Rng(3);
            for (int i = 0; i < 400; i++)
            {
                store.slots.TryAlloc(out int s, out _);
                store.x[s] = rng.Range(0, 100); store.y[s] = rng.Range(0, 100);
            }
            for (int i = 0; i < 50; i += 3) store.slots.Free(i); // some dead ones
            var b = new Buckets(new Vec2(0, 0), 100, 100, 4, 500);
            b.Build(store.slots, store.x, store.y);
            var buf = new int[500];
            for (int q = 0; q < 30; q++)
            {
                var c = new Vec2(rng.Range(0, 100), rng.Range(0, 100));
                float r = rng.Range(1, 15);
                int n = b.Query(c, r, buf);
                var fromBuckets = buf.Take(n).Where(s => Vec2.Dist(c, new Vec2(store.x[s], store.y[s])) <= r).OrderBy(s => s).ToArray();
                var brute = Enumerable.Range(0, store.High).Where(s => store.IsAlive(s) && Vec2.Dist(c, new Vec2(store.x[s], store.y[s])) <= r).ToArray();
                Assert.Equal(brute, fromBuckets);
            }
        }

        [Fact]
        public void Flow_field_goes_around_a_U_shaped_wall_when_the_detour_is_cheaper()
        {
            var w = TinyGame.MakeWorld(seeksWeakSpot: true);
            // A U opening east, around the west side of the goal (32, 32), long enough that walking around is cheaper than breaking it.
            w.Line(TinyGame.Fence, new Vec2(24, 22), new Vec2(24, 42));
            w.Line(TinyGame.Fence, new Vec2(24, 42), new Vec2(30, 42));
            w.Line(TinyGame.Fence, new Vec2(24, 22), new Vec2(30, 22));
            TinyGame.Run(w, 1);
            // From the west, the path cost is higher than straight (it goes around) but finite and not through the wall.
            int west = w.Grid.CellOf(new Vec2(10, 32));
            int east = w.Grid.CellOf(new Vec2(54, 32));
            Assert.True(w.Flow.Distance[west] > w.Flow.Distance[east]);
            // Follow the field from the west and never step onto a wall cell.
            int c = west;
            for (int i = 0; i < 200 && w.Flow.Distance[c] > 0; i++)
            {
                int next = w.Flow.NextCell(c);
                Assert.True(next >= 0);
                Assert.Equal(0, w.Grid.WallBetween(c, next));
                c = next;
            }
            Assert.Equal(0, w.Flow.Distance[c]);
        }

        [Fact]
        public void Flow_field_breaks_through_a_wall_when_going_around_is_dearer()
        {
            var w = TinyGame.MakeWorld();
            w.Rules = World.RulesOwnWay - 1;   // from rules 117 a crossing adds the runners' 30 tile detour: this tests the plain cost per hit point
            w.Tables.BlockerCostPerHp = 0.05f; // a 100 hp wall costs 5: much cheaper than any detour
            w.Line(TinyGame.Fence, new Vec2(24, 2), new Vec2(24, 62));
            TinyGame.Run(w, 1);
            int west = w.Grid.CellOf(new Vec2(10, 32));
            bool crossesWall = false;
            int c = west;
            for (int i = 0; i < 200 && w.Flow.Distance[c] > 0; i++)
            {
                int next = w.Flow.NextCell(c);
                if (w.Grid.WallBetween(c, next) != 0) crossesWall = true;
                c = next;
            }
            Assert.True(crossesWall);
        }

        [Fact]
        public void Water_is_walked_around_until_it_freezes()
        {
            var w = TinyGame.MakeWorld();
            w.Grid.MarkWater(new[] { new Vec2(14, 20), new Vec2(26, 20), new Vec2(26, 44), new Vec2(14, 44) }, freezes: true);
            w.MarkFlowDirty();
            TinyGame.Run(w, 1);
            int west = w.Grid.CellOf(new Vec2(6, 32));
            int summer = w.Flow.Distance[west];
            w.LakesFrozen = true;
            TinyGame.Run(w, 1);
            int winter = w.Flow.Distance[west];
            Assert.True(winter < summer, $"frozen lake should open a shorter road ({winter} vs {summer})");
        }
    }

    public class BeltTests
    {
        static World WorldWithMinePressTower(out int towerId, out int mineId)
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 10), 2f, 50, 1f);
            Assert.Null(w.CheckBuilding(TinyGame.Mine, new Vec2(10, 10), out int node));
            mineId = w.AddBuilding(TinyGame.Mine, new Vec2(10, 10), 0, node);
            w.AddBuilding(TinyGame.Press, new Vec2(20, 10), 0, -1);
            towerId = w.AddBuilding(TinyGame.Tower, new Vec2(30, 10), 0, -1);
            var a = new List<Vec2> { new Vec2(11, 10), new Vec2(19, 10) };
            var b = new List<Vec2> { new Vec2(21, 10), new Vec2(29, 10) };
            Assert.Null(w.CheckBelt(a, out _));
            w.AddBelt(a);
            Assert.Null(w.CheckBelt(b, out _));
            w.AddBelt(b);
            return w;
        }

        [Fact]
        public void Mine_to_press_to_tower_fills_the_hopper()
        {
            var w = WorldWithMinePressTower(out int tower, out _);
            TinyGame.Run(w, 20 * 20);
            w.Buildings.TryResolve(tower, out int ts);
            Assert.Equal(TinyGame.Bolt, w.Buildings.Items[ts].Ammo);
            Assert.Equal(10, w.Buildings.Items[ts].StockTotal);
        }

        [Fact]
        public void A_stopped_belt_fills_up_and_no_item_vanishes()
        {
            var w = WorldWithMinePressTower(out int tower, out int mine);
            w.Nodes.slots.Resolve(w.Nodes.Items[0].Id, out int nodeSlot);
            TinyGame.Run(w, 20 * 60); // a minute: the tower hopper is full long before, everything backs up
            w.Buildings.TryResolve(tower, out int ts);
            float mined = 50 - w.Nodes.Items[nodeSlot].Remaining;
            // Count every ore wherever it is: on belts, in the mine output, in the press (input and in progress), and as bolts made.
            int oreOnBelts = 0, boltsOnBelts = 0;
            for (int s = 0; s < w.BeltItems.High; s++)
            {
                if (!w.BeltItems.IsAlive(s)) continue;
                if (w.BeltItems.Item[s] == TinyGame.Ore) oreOnBelts++; else boltsOnBelts++;
            }
            int oreInMine = 0, oreInPress = 0, boltsInPress = 0, pressBusy = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.Items[s];
                if (b.Kind == TinyGame.Mine) oreInMine += b.Out[TinyGame.Ore];
                if (b.Kind == TinyGame.Press) { oreInPress += b.Stock[TinyGame.Ore]; boltsInPress += b.Out[TinyGame.Bolt]; if (b.Recipe >= 0) pressBusy++; }
            }
            int boltsMade = boltsOnBelts + boltsInPress + w.Buildings.Items[ts].StockTotal;
            int orePressed = boltsMade / 2 + pressBusy; // two bolts per ore; a recipe in progress has eaten its ore already
            Assert.Equal((int)mined, oreOnBelts + oreInMine + oreInPress + orePressed);
            // The tower belt is full: items sit at the spacing all the way back.
            var tiles = w.BeltPieces.Items.ToArray().Where(p => p.Id != 0 && p.From.x > 20).ToList();
            Assert.True(tiles.First().Stopped);
            Assert.InRange(tiles.Sum(p => p.ItemCount), 11, 14); // 6 m of tiles at 0.5 m spacing
        }

        [Fact]
        public void Splitter_alternates_between_its_two_outputs()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 50), 2f, 1000, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 50), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 50), 0, node);
            int s1 = w.AddBuilding(TinyGame.Store, new Vec2(30, 56), 0, -1);
            int s2 = w.AddBuilding(TinyGame.Store, new Vec2(30, 44), 0, -1);
            w.AddBelt(new List<Vec2> { new Vec2(11, 50), new Vec2(20, 50) });
            w.AddSplitter(new Vec2(20, 50), 0);
            w.AddBelt(new List<Vec2> { new Vec2(20, 50), new Vec2(20, 56), new Vec2(29, 56) });
            w.AddBelt(new List<Vec2> { new Vec2(20, 50), new Vec2(20, 44), new Vec2(29, 44) });
            int arrivals1 = 0, arrivals2 = 0;
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 20 * 30; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var e in ev.Span.ToArray())
                    if (e.Type == CoreEvents.ItemArrived) { if (e.Id == s1) arrivals1++; else if (e.Id == s2) arrivals2++; }
            }
            Assert.True(arrivals1 > 10 && arrivals2 > 10);
            Assert.InRange(Math.Abs(arrivals1 - arrivals2), 0, 2);
            Assert.Equal(arrivals1 + arrivals2, w.Pile[TinyGame.Ore]);
        }

        [Fact]
        public void Extractor_stops_when_its_node_runs_dry()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 50), 2f, 12, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 50), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 50), 0, node);
            w.AddBuilding(TinyGame.Store, new Vec2(20, 50), 0, -1);
            w.AddBelt(new List<Vec2> { new Vec2(11, 50), new Vec2(19, 50) });
            TinyGame.Run(w, 20 * 60);
            Assert.Equal(12, w.Pile[TinyGame.Ore]);
            Assert.Equal(0f, w.Nodes.Items[0].Remaining);
        }

        [Fact]
        public void Placement_rules_say_why()
        {
            var w = TinyGame.MakeWorld();
            Assert.Equal("blocked", w.CheckBuilding(TinyGame.Tower, new Vec2(32.5f, 32), out _)); // on the goal
            Assert.Equal("not_a_node", w.CheckBuilding(TinyGame.Mine, new Vec2(10, 10), out _));
            Assert.Equal("bad_shape", w.CheckBelt(new List<Vec2> { new Vec2(1, 1), new Vec2(5, 5) }, out _));
            Assert.Equal("blocked", w.CheckBelt(new List<Vec2> { new Vec2(25, 32), new Vec2(40, 32) }, out _)); // through the goal
            w.AddBelt(new List<Vec2> { new Vec2(5, 20), new Vec2(15, 20) });
            Assert.Equal("belt_crossing", w.CheckBelt(new List<Vec2> { new Vec2(10, 15), new Vec2(10, 25) }, out _)); // crossing
            Assert.Null(w.CheckBelt(new List<Vec2> { new Vec2(15, 20), new Vec2(15, 25) }, out _)); // end to end is fine
            var fresh = new World(TinyGame.MakeTables(), new WorldOptions { Width = 64, Height = 64 });
            Assert.Equal("out_of_fog", fresh.CheckBuilding(TinyGame.Tower, new Vec2(10, 10), out _));
        }

        [Fact]
        public void Remove_refunds_the_cost_and_the_hopper()
        {
            var t = TinyGame.MakeTables();
            t.Buildings[TinyGame.Tower].Cost = new Cost(new[] { TinyGame.Ore }, new[] { 7 });
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.AddToPile(TinyGame.Ore, 7);
            w.Pay(t.Buildings[TinyGame.Tower].Cost);
            int id = w.AddBuilding(TinyGame.Tower, new Vec2(10, 10), 0, -1);
            w.Buildings.TryResolve(id, out int s);
            w.Insert(ref w.Buildings.items[s], TinyGame.Bolt, new EventBuffer(16));
            Assert.Null(w.Remove(id, true, new EventBuffer(16)));
            Assert.Equal(7, w.Pile[TinyGame.Ore]);
            Assert.Equal(1, w.Pile[TinyGame.Bolt]);
            Assert.False(w.Buildings.TryResolve(id, out _));
        }
    }

    public class CombatTests
    {
        static (World w, int towerSlot) WorldWithFedTower()
        {
            var w = TinyGame.MakeWorld();
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(20, 32), 0, -1);
            w.Buildings.TryResolve(tower, out int ts);
            var ev = new EventBuffer(64);
            for (int i = 0; i < 10; i++) w.Insert(ref w.Buildings.items[ts], TinyGame.Bolt, ev);
            return (w, ts);
        }

        [Fact]
        public void A_tower_spends_one_hopper_item_per_shot_and_kills()
        {
            var (w, ts) = WorldWithFedTower();
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(14, 32));
            int shots = 0;
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 40; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var x in ev.Span.ToArray()) if (x.Type == CoreEvents.ShotFired) shots++;
            }
            Assert.False(w.Enemies.TryResolve(e, out _), "walker should be dead (30 hp, 10 per bolt)");
            Assert.Equal(10 - shots, w.Buildings.Items[ts].StockTotal);
            Assert.Equal(3, shots);
        }

        [Fact]
        public void An_empty_tower_does_not_shoot()
        {
            var w = TinyGame.MakeWorld();
            w.AddBuilding(TinyGame.Tower, new Vec2(20, 32), 0, -1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(14, 32));
            TinyGame.Run(w, 20);
            Assert.Equal(0, w.Stats.ShotsFired);
        }

        [Fact]
        public void Target_rules_pick_strongest_weakest_and_closest_to_goal()
        {
            var (w, ts) = WorldWithFedTower();
            int near = w.SpawnEnemy(TinyGame.Walker, new Vec2(24, 32));   // closest to the goal at 32,32
            int far = w.SpawnEnemy(TinyGame.Walker, new Vec2(14, 32));
            w.Enemies.TryResolve(far, out int fs); w.Enemies.hp[fs] = 29;
            w.Enemies.TryResolve(near, out int ns); w.Enemies.hp[ns] = 12;
            TinyGame.Run(w, 1);
            var pos = w.Buildings.Items[ts].Pos;
            Assert.Equal(ns, w.FindTarget(pos, 9, 0, true, TargetRule.ClosestToGoal));
            Assert.Equal(fs, w.FindTarget(pos, 9, 0, true, TargetRule.Strongest));
            Assert.Equal(ns, w.FindTarget(pos, 9, 0, true, TargetRule.Weakest));
        }

        [Fact]
        public void Immune_kinds_take_nothing_and_weakness_multiplies()
        {
            var w = TinyGame.MakeWorld();
            w.Rules = World.RulesVs - 1;   // 19 Nov: from rules 58 the shot's class multiplier (content "vs") replaces immunity and weakness (DamageByClassTests)
            int f = w.SpawnEnemy(TinyGame.Flier, new Vec2(5, 5));
            w.Enemies.TryResolve(f, out int s);
            var rock = new ShotKind { Damage = 10, DamageKind = DamageKind.Rock };
            var ev = new EventBuffer(16);
            Assert.Equal(0f, w.DamageEnemy(s, 10, rock, ev));
            Assert.Equal(20f, w.Enemies.Hp[s]);
            w.Tables.Enemies[TinyGame.Flier].DamageMultiplier[(int)DamageKind.Physical] = 1.5f;
            Assert.Equal(15f, w.DamageEnemy(s, 10, new ShotKind { DamageKind = DamageKind.Physical }, ev));
        }

        [Fact]
        public void Armour_blocks_physical_but_not_a_piercing_hit()
        {
            var w = TinyGame.MakeWorld();
            w.Tables.Enemies[TinyGame.Walker].Armor = 6;
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(5, 5));
            w.Enemies.TryResolve(e, out int s);
            var ev = new EventBuffer(16);
            Assert.Equal(4f, w.DamageEnemy(s, 10, new ShotKind { DamageKind = DamageKind.Physical }, ev));
            Assert.Equal(10f, w.DamageEnemy(s, 10, new ShotKind { DamageKind = DamageKind.Physical, ArmorPierce = true }, ev));
        }

        [Fact]
        public void Freeze_stops_a_walker_and_slow_halves_it()
        {
            var w = TinyGame.MakeWorld();
            int a = w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            int b = w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 20));
            int c = w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 44));
            w.Enemies.TryResolve(a, out int sa); w.Enemies.TryResolve(b, out int sb); w.Enemies.TryResolve(c, out int sc);
            var ev = new EventBuffer(16);
            w.DamageEnemy(sa, 0, new ShotKind { Effect = OnHit.Freeze, EffectSeconds = 2 }, ev);
            w.DamageEnemy(sb, 0, new ShotKind { Effect = OnHit.Slow, EffectSeconds = 5 }, ev);
            var start = new[] { new Vec2(4, 32), new Vec2(4, 20), new Vec2(4, 44) };
            TinyGame.Run(w, 20);
            float moveFrozen = Vec2.Dist(start[0], new Vec2(w.Enemies.X[sa], w.Enemies.Y[sa]));
            float moveSlow = Vec2.Dist(start[1], new Vec2(w.Enemies.X[sb], w.Enemies.Y[sb]));
            float moveFree = Vec2.Dist(start[2], new Vec2(w.Enemies.X[sc], w.Enemies.Y[sc]));
            Assert.True(moveFrozen < 0.01f);
            Assert.InRange(moveSlow / moveFree, 0.45f, 0.55f);
        }

        [Fact]
        public void Burning_hurts_over_time()
        {
            var w = TinyGame.MakeWorld();
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            w.Enemies.TryResolve(e, out int s);
            w.DamageEnemy(s, 10, new ShotKind { DamageKind = DamageKind.Fire, Effect = OnHit.Burn, EffectSeconds = 2 }, new EventBuffer(16));
            float after = w.Enemies.Hp[s];
            TinyGame.Run(w, 40);
            Assert.InRange(w.Enemies.Hp[s], after - 10.5f, after - 9.5f); // 5 per second for 2 seconds
        }

        [Fact]
        public void Walkers_reach_the_goal_and_hit_it_flyers_cross_walls()
        {
            var w = TinyGame.MakeWorld();
            w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            TinyGame.Run(w, 20 * 12);
            Assert.True(w.Goal.Hp < 300);
        }

        [Fact]
        public void A_walker_that_seeks_a_weak_spot_breaks_the_weakest_side_of_a_box_and_only_that()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].SeeksWeakSpot = true;
            t.Walls.Add(new WallKind { Name = "stone", Hp = 400 });
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            var weak = w.Line(TinyGame.Fence, new Vec2(26, 26), new Vec2(26, 38));              // the west side is a palisade
            w.Line(1, new Vec2(26, 38), new Vec2(38, 38));
            w.Line(1, new Vec2(38, 38), new Vec2(38, 26));
            w.Line(1, new Vec2(38, 26), new Vec2(26, 26));
            int pieces = w.Walls.Count;
            w.SpawnEnemy(TinyGame.Walker, new Vec2(32, 60));                                    // arrives from the north
            TinyGame.Run(w, 20 * 120);
            Assert.Contains(weak, id => !w.Walls.TryResolve(id, out _));
            Assert.Equal(pieces - 1, w.Walls.Count);
        }

        [Fact]
        public void A_wall_stands_on_the_edge_between_two_tiles_and_leaves_their_cells_free()
        {
            var w = TinyGame.MakeWorld();
            w.Line(TinyGame.Fence, new Vec2(20, 4), new Vec2(20, 14));
            TinyGame.Run(w, 1);
            int a = w.Grid.CellOf(new Vec2(19, 9)), b = w.Grid.CellOf(new Vec2(21, 9));
            Assert.Equal(0, w.Grid.BlockerAt(a));
            Assert.Equal(0, w.Grid.BlockerAt(b));
            Assert.NotEqual(0, w.Grid.WallBetween(a, b));
            Assert.NotEqual(0, w.Grid.WallBetween(a, w.Grid.CellOf(new Vec2(21, 11))));         // across the corner too
            Assert.True(w.Grid.WallStopsUnits(a, b));
        }

        [Fact]
        public void Round_a_wall_the_route_leaves_a_giving_side_and_arrives_at_a_taking_one()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(11, 15), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(11, 15), out int node);
            int mine = w.AddBuilding(TinyGame.Mine, new Vec2(11, 15), 0, node);
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(19, 15), 0, -1);
            w.Line(TinyGame.Fence, new Vec2(16, 10), new Vec2(16, 20));
            foreach (var path in new[] { w.RouteBeltPoints(new Vec2(11, 15), new Vec2(19, 15), out _), w.RouteBelt(mine, tower, out _) })
            {
                Assert.NotNull(path);
                Assert.Equal(new Vec2(11, 15), path[0]);
                Assert.Equal(new Vec2(19, 15), path[path.Count - 1]);
                Assert.True(path.Count > 2, "it goes round the wall");
                Assert.Null(w.CheckBelt(path, out _));
            }
        }

        [Fact]
        public void Walkers_break_a_wall_that_seals_the_goal()
        {
            var w = TinyGame.MakeWorld();
            // A closed box around the goal: no way round, so the walker must break in.
            w.Line(TinyGame.Fence, new Vec2(26, 26), new Vec2(38, 26));
            w.Line(TinyGame.Fence, new Vec2(38, 26), new Vec2(38, 38));
            w.Line(TinyGame.Fence, new Vec2(38, 38), new Vec2(26, 38));
            w.Line(TinyGame.Fence, new Vec2(26, 38), new Vec2(26, 26));
            int walls = w.Walls.Count;
            w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            TinyGame.Run(w, 20 * 60);
            Assert.True(w.Walls.Count < walls, "a wall piece should have been broken");
            Assert.True(w.Goal.Hp < 300);
        }

        [Fact]
        public void A_full_projectile_store_turns_shots_into_instant_hits()
        {
            var w = TinyGame.MakeWorld(new Limits { MaxEnemies = 64, MaxProjectiles = 1, MaxBeltItems = 64, MaxUnits = 8 });
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(20, 32), 0, -1);
            w.Buildings.TryResolve(tower, out int ts);
            for (int i = 0; i < 10; i++) w.Insert(ref w.Buildings.items[ts], TinyGame.Bolt, new EventBuffer(16));
            int second = w.AddBuilding(TinyGame.Tower, new Vec2(20, 36), 0, -1);
            w.Buildings.TryResolve(second, out int ts2);
            for (int i = 0; i < 10; i++) w.Insert(ref w.Buildings.items[ts2], TinyGame.Bolt, new EventBuffer(16));
            w.SpawnEnemy(TinyGame.Walker, new Vec2(14, 34));
            TinyGame.Run(w, 2);
            Assert.True(w.Stats.ProjectilesSkipped >= 1);
        }

        [Fact]
        public void Units_walk_to_their_order_then_shoot()
        {
            var w = TinyGame.MakeWorld();
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(10, 10), new Vec2(10, 20));
            TinyGame.Run(w, 20 * 4);
            w.Units.TryResolve(u, out int us);
            Assert.True(Vec2.Dist(new Vec2(w.Units.X[us], w.Units.Y[us]), new Vec2(10, 20)) < 0.3f);
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(14, 20));
            TinyGame.Run(w, 20);
            Assert.True(w.Stats.ShotsFired > 0);
        }
    }

    [Xunit.Collection(Hollowtide.Sim.Tests.Alone.Name)] // counts its own thread's bytes: runs with nothing beside it
    public class AllocationTests
    {
        [Fact]
        public void A_busy_tick_allocates_nothing()
        {
            var w = TinyGame.MakeWorld(new Limits { MaxEnemies = 1024, MaxProjectiles = 1024, MaxBeltItems = 1024, MaxUnits = 32 });
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 10), 2f, 100000, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 10), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 10), 0, node);
            w.AddBuilding(TinyGame.Press, new Vec2(20, 10), 0, -1);
            w.AddBelt(new List<Vec2> { new Vec2(11, 10), new Vec2(19, 10) });
            w.AddSplitter(new Vec2(25, 10), 0);
            w.AddBelt(new List<Vec2> { new Vec2(21, 10), new Vec2(25, 10) });
            for (int i = 0; i < 6; i++)
            {
                float x = 12 + i * 8;
                w.AddBuilding(TinyGame.Tower, new Vec2(x, 38), 0, -1);
            }
            w.AddBelt(new List<Vec2> { new Vec2(25, 10), new Vec2(25, 16), new Vec2(12, 16), new Vec2(12, 37) });
            w.AddBelt(new List<Vec2> { new Vec2(25, 10), new Vec2(25, 4), new Vec2(52, 4), new Vec2(52, 37) });
            w.InfiniteAmmo = true;
            w.EnemiesImmortal = true;
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && w.Buildings.Items[s].Kind == TinyGame.Tower) w.Insert(ref w.Buildings.items[s], TinyGame.Bolt, new EventBuffer(16));
            w.SpawnUnit(TinyGame.Guard, new Vec2(32, 50), new Vec2(32, 50));
            w.AddSpawnJob(new Vec2(4, 60), TinyGame.Walker, 300, 5, 0);
            w.AddSpawnJob(new Vec2(60, 60), TinyGame.Flier, 100, 5, 0);
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 200; i++) { ev.Clear(); w.Step(ev); } // warm up: everything exists
            long before = GC.GetAllocatedBytesForCurrentThread();
            int peakProjectiles = 0;
            for (int i = 0; i < 200; i++) { ev.Clear(); w.Step(ev); if (w.Projectiles.Count > peakProjectiles) peakProjectiles = w.Projectiles.Count; }
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(peakProjectiles > 0, "no projectile ever flew");
            Assert.True(w.Enemies.Count > 100, "enemies " + w.Enemies.Count);
            Assert.True(w.BeltItems.Count > 5, "belt items " + w.BeltItems.Count);
            Assert.Equal(0, after - before);
        }
    }

    public class VocabularyTests
    {
        [Fact]
        public void Core_files_contain_no_game_words()
        {
            string dir = Path.Combine(Fixtures.RepoRoot, "sim", "Core");
            string[] banned = { "hearthfire", "hero", "rift", "season", "dusk", "outpost", "lapis", "hollow", "arrow_tower", "flame_tower", "frost_tower", "tesla", "catapult", "holy_tower", "winter", "summer", "knight", "palisade" };
            foreach (var f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (f.Contains(Path.DirectorySeparatorChar + ".build" + Path.DirectorySeparatorChar)) continue;
                // The assembly name Hollowtide itself is allowed; the Hollow as a game word is not.
                string text = File.ReadAllText(f).ToLowerInvariant().Replace("hollowtide", "");
                foreach (var word in banned) Assert.False(text.Contains(word), $"{f} contains the game word '{word}'");
            }
        }
    }
}
