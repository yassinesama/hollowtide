using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md section 11b, the second batch from the rules review: one test per rule, in the order given.
    public class Review2Tests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public Review2Tests() => Fixtures.UsePlanks();

        static int TowerAt(Hollowtide.Game.Sim sim, Vec2 p) => sim.Apply(new PlaceBuilding("arrow_tower", p, 0)).Id;

        [Fact]
        public void R1_a_tower_shoots_the_best_ammo_it_holds_and_each_ammo_has_its_own_hopper()
        {
            var sim = G.Rich();
            int t = TowerAt(sim, new Vec2(6, -6));
            sim.World.Buildings.TryResolve(t, out int ts);
            ref var b = ref sim.World.Buildings.items[ts];
            var ev = new EventBuffer(64);
            int arrow = sim.State.ItemIndex("arrow"), iron = sim.State.ItemIndex("iron_arrow");
            int max = sim.Content.Tables.Buildings[b.Kind].HopperMax;
            for (int i = 0; i < max; i++) Assert.True(sim.World.Insert(ref b, arrow, ev));
            Assert.False(sim.World.Insert(ref b, arrow, ev), "the arrow hopper is full: that belt waits");
            Assert.True(sim.World.Insert(ref b, iron, ev), "but iron arrows have their own hopper");
            var k = sim.Content.Tables.Buildings[b.Kind];
            int best = World.BestAmmo(b, k);
            Assert.Equal(k.FeedPriority[0] == iron || System.Array.IndexOf(k.FeedPriority, iron) < System.Array.IndexOf(k.FeedPriority, arrow) ? iron : arrow, best);
        }

        [Fact]
        public void A_tower_with_iron_and_fire_arrows_shoots_fire_at_a_ghost_and_iron_at_a_husk()
        {
            int Shoot(string enemyName)
            {
                var sim = G.Rich();
                sim.World.Rules = World.RulesVsAll - 1;   // 19 Nov: immunity and weakness readings are rules 59 and before; from rules 60 content's class numbers decide (DamageByClassTests)
                sim.Apply(new HeroMove(new Vec2(-60, 60)));
                int t = TowerAt(sim, new Vec2(-20, -6));
                sim.World.Buildings.TryResolve(t, out int ts);
                var ev = new EventBuffer(64);
                int iron = sim.State.ItemIndex("iron_arrow"), fire = sim.State.ItemIndex("fire_arrow");
                for (int i = 0; i < 5; i++) { sim.World.Insert(ref sim.World.Buildings.items[ts], iron, ev); sim.World.Insert(ref sim.World.Buildings.items[ts], fire, ev); }
                sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(enemyName), new Vec2(-26, -6), -1);
                G.Run(sim, 20 * 2);
                return sim.State.Buildings.Items[ts].LastShotItem;
            }
            var t0 = G.New().State;
            Assert.Equal("fire_arrow", t0.ItemName(Shoot("ghost")));   // ghosts shrug off pierce, burn
            Assert.Equal("iron_arrow", t0.ItemName(Shoot("husk")));    // husks shrug off fire, iron arrows pierce their plate
        }

        [Fact]
        public void R2_a_belt_may_end_into_the_side_of_another_and_its_items_join()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 20), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 20), out int n1);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 20), 0, n1);
            int store = w.AddBuilding(TinyGame.Store, new Vec2(30, 20), 0, -1);
            w.AddBelt(new List<Vec2> { new Vec2(11, 20), new Vec2(29, 20) });
            w.AddNode(0, TinyGame.Ore, new Vec2(20, 30), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(20, 30), out int n2);
            w.AddBuilding(TinyGame.Mine, new Vec2(20, 30), 0, n2);
            var side = new List<Vec2> { new Vec2(21, 30), new Vec2(23, 30), new Vec2(23, 20) };   // from its east socket, ends on the middle of the first belt
            Assert.Null(w.CheckBelt(side, out _));
            w.AddBelt(side);
            Assert.Equal("belt_crossing", w.CheckBelt(new List<Vec2> { new Vec2(15, 25), new Vec2(15, 15) }, out _)); // crossing is still refused
            TinyGame.Run(w, 20 * 60);
            Assert.True(w.Pile[TinyGame.Ore] > 70, $"both mines reach the store: {w.Pile[TinyGame.Ore]}");
        }

        [Fact]
        public void R4_a_splitter_sends_everything_to_the_free_side()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 50), 2f, 1000, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 50), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 50), 0, node);
            int store = w.AddBuilding(TinyGame.Store, new Vec2(30, 56), 0, -1);
            w.AddBelt(new List<Vec2> { new Vec2(11, 50), new Vec2(20, 50) });
            w.AddSplitter(new Vec2(20, 50), 0);
            w.AddBelt(new List<Vec2> { new Vec2(20, 50), new Vec2(20, 56), new Vec2(29, 56) }); // to the store
            w.AddBelt(new List<Vec2> { new Vec2(20, 50), new Vec2(20, 44) });                    // a dead end that fills
            TinyGame.Run(w, 20 * 60);
            // After the dead end is full, everything goes to the store: about one ore a second for the minute, minus the dead end's share.
            Assert.True(w.Pile[TinyGame.Ore] > 40, $"{w.Pile[TinyGame.Ore]} reached the store");
        }

        [Fact]
        public void R6_our_people_pass_gates_enemies_never_do()
        {
            var t = TinyGame.MakeTables();
            t.Walls.Add(new WallKind { Name = "gate", Hp = 150, BeltsCross = true, FixedLength = 4 });
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            // A closed box round the goal whose only opening is a gate.
            w.Line(TinyGame.Fence, new Vec2(26, 26), new Vec2(38, 26));
            w.Line(TinyGame.Fence, new Vec2(38, 26), new Vec2(38, 38));
            w.Line(TinyGame.Fence, new Vec2(38, 38), new Vec2(26, 38));
            w.Line(TinyGame.Fence, new Vec2(26, 38), new Vec2(26, 32));
            w.Line(TinyGame.Fence, new Vec2(26, 30), new Vec2(26, 26));
            int gate = w.AddWall(1, new Vec2(26, 30), new Vec2(26, 32));
            int pieces = w.Walls.Count;
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(10, 32), new Vec2(30, 32));
            TinyGame.Run(w, 20 * 10);
            w.Units.TryResolve(u, out int us);
            Assert.True(Vec2.Dist(new Vec2(w.Units.X[us], w.Units.Y[us]), new Vec2(30, 32)) < 0.5f, "the guard walks in through the gate");
            w.Units.hp[us] = 0;
            TinyGame.Run(w, 1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(10, 32));
            TinyGame.Run(w, 20 * 20);
            Assert.True(w.Walls.Count < pieces || w.Walls.Items.ToArray().Any(x => x.Id != 0 && x.Hp < x.MaxHp), "the enemy has to break something: the gate is a wall to it");
        }

        [Fact]
        public void R7_a_knight_standing_in_the_road_is_an_obstacle_worth_its_hit_points()
        {
            var sim = G.New();
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            int knight = sim.Content.Tables.FindUnit("knight");
            Assert.True(knight >= 0);
            var spot = new Vec2(-20, -3);
            sim.Apply(new DebugSpawnUnit("knight", spot, 1));
            G.Run(sim, 20 * 2); // the check runs once a second
            int cell = sim.World.Grid.CellOf(spot);
            Assert.Equal(Ids.KindUnit, Ids.Kind(sim.World.Grid.BlockerAt(cell)));
        }

        [Fact]
        public void R8_when_the_hero_dies_his_stack_goes_back_to_the_pile()
        {
            var sim = G.New();
            sim.Apply(new HeroGather(G.NodeId(sim, "woods_n")));
            G.Run(sim, 20 * 14);
            Assert.Equal(10, sim.State.Hero.StackCount);
            int wood = sim.State.Pile["wood"];
            sim.World.Units.TryResolve(sim.State.Hero.Id, out int hs);
            sim.World.Units.hp[hs] = 0;
            G.Run(sim, 2);
            Assert.Equal(wood + 10, sim.State.Pile["wood"]);
        }

        [Fact]
        public void R9_unloading_into_a_part_full_hopper_fills_what_fits_and_keeps_the_rest()
        {
            var sim = G.Rich();
            int t = TowerAt(sim, new Vec2(4, -6));
            sim.World.Buildings.TryResolve(t, out int ts);
            var ev = new EventBuffer(64);
            int arrow = sim.State.ItemIndex("arrow");
            int max = sim.State.BuildingKindOf(sim.State.Buildings.Items[ts]).HopperMax;
            for (int i = 0; i < max - 4; i++) sim.World.Insert(ref sim.World.Buildings.items[ts], arrow, ev);
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-5, -5), 0));
            Assert.True(sim.Apply(new HeroLoad(store.Id, "arrow")).Ok);
            G.Run(sim, 20 * 5);
            Assert.Equal(10, sim.State.Hero.StackCount);
            Assert.True(sim.Apply(new HeroUnload(t)).Ok);
            G.Run(sim, 20 * 5);
            Assert.Equal(max, sim.State.Buildings.Items[ts].Stock[arrow]);
            Assert.Equal(6, sim.State.Hero.StackCount); // 4 fitted, 6 stay on his back
        }

        [Fact]
        public void R10_buildings_say_why_they_stall()
        {
            var sim = G.Rich();
            int t = TowerAt(sim, new Vec2(6, -6));
            var f = sim.Apply(new PlaceBuilding("sawmill", new Vec2(-6, -6), 0));
            G.Run(sim, 2);
            sim.State.Buildings.TryResolve(t, out int ts);
            sim.State.Buildings.TryResolve(f.Id, out int fs);
            Assert.Equal(StallReason.NoInput, sim.State.Buildings.Items[ts].Stall);
            Assert.Equal(StallReason.NoInput, sim.State.Buildings.Items[fs].Stall);
            sim.World.Buildings.items[ts].FrozenLeft = 5;
            G.Run(sim, 2);
            Assert.Equal(StallReason.Frozen, sim.State.Buildings.Items[ts].Stall);
        }

        [Fact]
        public void R12_closing_a_rift_makes_the_other_send_half_as_many_again()
        {
            var sim = G.New();
            if (sim.Waves.Nights.Find(n => n.Night == 1).Total)
            {
                // A total night: the open rift sends the whole night itself (no half again on top).
                var whole = sim.ComingWave(1, out _).Sum(w => w.Count);
                sim.CloseRift(0);
                G.Run(sim, 2);
                sim.Apply(new DebugSetPhase("Night"));
                var one = G.Run(sim, 2).Where(e => e.Type == (int)EventType.WaveStarted).ToList();
                Assert.Single(one);
                Assert.Equal(whole, one[0].Other);
                return;
            }
            var expected = new List<WaveEntry>();
            sim.WaveFor(1, expected, out _, out _);
            int perRift = expected.Sum(w => w.Count);
            sim.CloseRift(0);
            G.Run(sim, 2);
            sim.Apply(new DebugSetPhase("Night"));
            var ev = G.Run(sim, 2);
            var started = ev.Where(e => e.Type == (int)EventType.WaveStarted).ToList();
            Assert.Single(started);
            Assert.InRange(started[0].Other, (int)(perRift * 1.5) - expected.Count, (int)(perRift * 1.5) + expected.Count);
        }

        [Fact]
        public void R13_in_winter_the_ice_is_ground_and_belts_run_slower()
        {
            var sim = G.Rich();
            var onIce = new Vec2(40, 0);
            Assert.Equal(Grid.FreezingWater, sim.World.Grid.TerrainAt(onIce));
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", onIce, 0)).Reason);
            sim.Apply(new DebugSetSeason("winter"));
            var r = sim.Apply(new PlaceBuilding("arrow_tower", onIce, 0));
            Assert.True(r.Ok, r.ToString());
            float scale = sim.Content.Calendar.Seasons.First(s => s.Name == "winter").BeltSpeedScale;
            Assert.Equal(scale, sim.World.BeltSpeedScale);
        }

        [Fact]
        public void R14_a_night_ends_early_once_the_wave_is_spent_and_dead()
        {
            var sim = G.New();
            sim.Apply(new DebugSetPhase("Night"));
            G.Run(sim, 2);
            sim.World.ClearSpawnJobs();
            sim.Apply(new DebugKillAllEnemies());
            G.Run(sim, 20 * 2);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(2, sim.State.Clock.Day);
        }

        [Fact]
        public void R15_a_building_under_attack_cannot_be_dismantled_for_three_seconds()
        {
            var sim = G.Rich();
            int t = TowerAt(sim, new Vec2(6, -6));
            G.Run(sim, 5);
            sim.World.Buildings.TryResolve(t, out int ts);
            sim.World.Buildings.items[ts].LastHitTick = sim.World.Tick;
            Assert.Equal("under_attack", sim.Check(new Remove(t)).Reason);
            G.Run(sim, 20 * 3 + 1);
            Assert.True(sim.Check(new Remove(t)).Ok);
        }

        [Fact]
        public void The_hero_mends_a_palisade_with_wood_and_keeps_what_is_left()
        {
            var sim = G.Rich();
            var wall = sim.Apply(new PlaceWall(new Vec2(-6, -12), new Vec2(2, -12), "palisade"));
            Assert.True(wall.Ok, wall.ToString());
            sim.World.Walls.TryResolve(wall.Id, out int ws);
            float max = sim.World.Walls.Items[ws].MaxHp;
            sim.World.Walls.items[ws].Hp = max / 2;
            float perItem = sim.Content.Tables.Walls[sim.Content.Tables.FindWall("palisade")].RepairPerItem;
            int needed = (int)System.Math.Ceiling(max / 2 / perItem);
            Assert.True(sim.Apply(new HeroGather(G.NodeId(sim, "woods_n"))).Ok);
            G.Run(sim, 20 * 14);
            Assert.Equal(10, sim.State.Hero.StackCount);
            var ev = new List<SimEvent>();
            Assert.True(sim.Apply(new HeroUnload(wall.Id)).Ok);
            for (int i = 0; i < 20 * 8; i++) ev.AddRange(sim.Tick().ToArray());
            Assert.Equal(max, sim.World.Walls.Items[ws].Hp);
            Assert.Equal(10 - needed, sim.State.Hero.StackCount);
            Assert.Contains(ev, e => e.Type == (int)EventType.WallRepaired && e.Id == wall.Id);
            Assert.Equal("not_damaged", sim.Apply(new HeroUnload(wall.Id)).Reason);
        }

        [Fact]
        public void A_stone_wall_takes_stone_not_wood()
        {
            var sim = G.Rich();
            var wall = sim.Apply(new PlaceWall(new Vec2(-6, -12), new Vec2(2, -12), "stone"));
            Assert.True(wall.Ok, wall.ToString());
            sim.World.Walls.TryResolve(wall.Id, out int ws);
            sim.World.Walls.items[ws].Hp = 10;
            sim.Apply(new HeroGather(G.NodeId(sim, "woods_n")));
            G.Run(sim, 20 * 14);
            Assert.Equal("wrong_item", sim.Apply(new HeroUnload(wall.Id)).Reason);
        }

        [Fact]
        public void The_stick_walks_the_hero_until_released_and_a_wall_stops_him()
        {
            var sim = G.Rich();
            var start = sim.State.Hero.Pos;
            Assert.True(sim.Apply(new HeroSteer(new Vec2(1, 0))).Ok);
            G.Run(sim, 20 * 2);
            float walked = sim.State.Hero.Pos.x - start.x;
            Assert.InRange(walked, 21f, 26f);                       // about 12 m a second (twice as fast since 7 Nov)
            Assert.True(sim.Apply(new HeroSteer(Vec2.Zero)).Ok);
            G.Run(sim, 10);
            var stopped = sim.State.Hero.Pos;
            G.Run(sim, 20);
            Assert.True(Vec2.Dist(stopped, sim.State.Hero.Pos) < 0.2f, "released: he stands");
            // A wall in his way stops him.
            var here = sim.State.Hero.Pos;
            float wallX = sim.World.Grid.SnapCorner(new Vec2(here.x + 4, 0)).x;
            Assert.True(sim.Apply(new PlaceWall(new Vec2(wallX, here.y - 6), new Vec2(wallX, here.y + 6), "stone")).Ok);
            sim.Apply(new HeroSteer(new Vec2(1, 0)));
            G.Run(sim, 20 * 3);
            Assert.True(sim.State.Hero.Pos.x < wallX, "the wall stops him");
            // Another hero command takes over.
            sim.Apply(new HeroMove(new Vec2(0, -3)));
            G.Run(sim, 20 * 5);
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, new Vec2(0, -3)) < 0.5f);
        }

        [Fact]
        public void State_says_the_ring_this_run_loaded()
        {
            Assert.Equal(3, G.New().State.Ring);
            Assert.Equal(0, Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, TestGame.Options(so => so.MaxRing = 0)).State.Ring);
        }

        [Fact]
        public void Stats_count_a_killed_runner_and_keep_the_same_dictionary()
        {
            var sim = G.New();
            var stats = sim.State.Stats;    // kept from the start, as a screen might
            foreach (var key in new[] { "enemiesKilled", "itemsProduced", "towersLost", "buildingsLost", "nightsSurvived", "wreckedRebuilt" })
                Assert.True(stats.ContainsKey(key), key);
            int runner = sim.Content.Tables.FindEnemy("runner");
            int id = sim.World.SpawnEnemy(runner, new Vec2(-10, -10), -1);
            sim.World.Enemies.TryResolve(id, out int s);
            sim.World.Enemies.hp[s] = 0;
            G.Run(sim, 2);
            Assert.Equal(1, stats["enemiesKilled"]);
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md section 11e: belts end only at input sockets and start only at output sockets; the router is public.
    public class SocketTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public SocketTests() => Fixtures.UsePlanks();

        [Fact]
        public void A_maker_has_one_socket_in_at_its_back_and_one_out_at_its_front_and_they_turn_with_it()
        {
            var sim = G.Rich(rules: World.RulesOnePort - 1);   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            var every = new[] { "north", "east", "south", "west" };
            var fl = sim.Apply(new PlaceBuilding("sawmill", new Vec2(9, 7), 0));
            Assert.True(fl.Ok, fl.ToString());
            var s = sim.Sockets(fl.Id).ToList();
            Assert.Equal(new[] { "north", "east", "west" }, s.Where(x => x.In).Select(x => Sides.Names[x.Side]));   // DESIGN.md, 8 Nov: the maker axis; rules 78: every side but its front takes
            Assert.Equal(new[] { "south" }, s.Where(x => !x.In).Select(x => Sides.Names[x.Side]));
            Assert.Equal(new Vec2(9.5f, 9), s.First(x => x.In).Pos);                              // 3 by 3 on tile (9, 7): its north edge
            var turned = sim.Apply(new PlaceBuilding("sawmill", new Vec2(-8, 4), 90));
            Assert.True(turned.Ok, turned.ToString());
            Assert.Equal(new[] { "north", "east", "south" }, sim.Sockets(turned.Id).Where(x => x.In).Select(x => Sides.Names[x.Side]));
            Assert.Equal(new[] { "west" }, sim.Sockets(turned.Id).Where(x => !x.In).Select(x => Sides.Names[x.Side]));
            var drill = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            Assert.Equal(every, sim.Sockets(drill.Id).Select(x => (x.In ? "in " : "") + Sides.Names[x.Side]));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-22, -4), 0));        // clear of the rock at (-19, -1)
            Assert.True(tower.Ok, tower.ToString());
            Assert.Equal(4, sim.Sockets(tower.Id).Count(x => x.In && x.Free));
            Assert.Empty(sim.Sockets(12345));
        }

        [Fact]
        public void A_building_placed_beside_a_belt_corner_does_not_take_the_belt()
        {
            var sim = G.Rich();
            sim.World.Rules = World.RulesRockBelts - 1;   // 29 Nov: its belt crosses a rock, incidental here (rules 162 is RockBeltTests)
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("storehouse", new Vec2(-20.5f, 2.5f), 0)).Ok); // east socket (-19, 2.5)
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 2), new Vec2(-19, 2) })).Ok); // a corner at (-8, 2)
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-8, 0), 0));            // its north socket (-8, 1): 1 m from the corner, within reach
            Assert.True(tower.Ok, tower.ToString());
            int wood = sim.State.Pile["wood"];
            G.Run(sim, 20 * 30);
            Assert.True(sim.State.Pile["wood"] > wood + 5, "the wood still goes round the corner to the storehouse");
        }

        [Fact]
        public void A_belt_drawn_one_grid_step_beside_a_fork_or_a_socket_still_links()
        {
            var sim = G.Rich();
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var fork = sim.Apply(new PlaceBuilding("belt_junction", new Vec2(-8, 6), 0));
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 6) })).Ok);
            // Out of the fork from a grid point 1 m east of it, into a storehouse's west socket from 1 m off its middle.
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-0.5f, 7.5f), 0));       // west socket (-2, 7.5)
            Assert.True(store.Ok, store.ToString());
            var drawn = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-7, 6), new Vec2(-4, 6), new Vec2(-4, 7), new Vec2(-2, 7) }));
            Assert.True(drawn.Ok, drawn.ToString());
            int wood = sim.State.Pile["wood"];
            G.Run(sim, 20 * 30);
            Assert.True(sim.State.Pile["wood"] > wood + 5, "wood gets from the fork into the storehouse");
        }

        [Fact]
        public void The_router_answers_no_route_when_walls_close_the_way()
        {
            var sim = G.Rich();
            var drill = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-20, 2), 0));
            Assert.True(sim.RouteBelt(drill.Id, tower.Id).Ok);
            // A stone box round the tower: no belt gets in.
            foreach (var (a, b) in new[] { (new Vec2(-24, -2), new Vec2(-16, -2)), (new Vec2(-16, -2), new Vec2(-16, 6)), (new Vec2(-16, 6), new Vec2(-24, 6)), (new Vec2(-24, 6), new Vec2(-24, -2)) })
                Assert.True(sim.Apply(new PlaceWall(a, b, "stone")).Ok);
            var r = sim.RouteBelt(drill.Id, tower.Id);
            Assert.False(r.Ok);
            Assert.Equal("no_route", r.Reason);
            Assert.Empty(r.Points);
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    public class BeltRemovalTests
    {
        static int PieceFrom(Hollowtide.Game.Sim sim, Vec2 from)
        {
            var b = sim.State.Belts;
            for (int s = 0; s < b.High; s++) if (b.IsAlive(s) && Vec2.DistSq(b.Items[s].From, from) < 0.01f) return b.Items[s].Id;
            return 0;
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    public class GatherAndPileEventTests
    {
        static int NearestNodeSlot(Hollowtide.Game.Sim sim, string item, int skip = -1)
        {
            var n = sim.State.Nodes;
            int it = sim.State.ItemIndex(item), best = -1;
            float bd = float.MaxValue;
            for (int s = 0; s < n.High; s++)
            {
                if (!n.IsAlive(s) || s == skip || n.Items[s].Item != it) continue;
                float d = Vec2.DistSq(n.Items[s].Pos, sim.State.Hero.Pos);
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        [Fact]
        public void One_gather_order_keeps_going_until_the_column_is_full_or_the_node_is_dry()
        {
            var sim = G.New(o: TestGame.Options());
            int hero = sim.State.Hero.Id;
            // A wood node with 4 left: four items, then NodeDry, and he stops.
            int dry = NearestNodeSlot(sim, "wood");
            sim.World.Nodes.items[dry].Remaining = 4;
            Assert.True(sim.Apply(new HeroGather(sim.World.Nodes.items[dry].Id)).Ok);
            var ev = G.Run(sim, 20 * 30);
            Assert.Equal(4, ev.Count(e => e.Type == (int)EventType.HeroGathered && e.Id == hero));
            Assert.Single(ev, e => e.Type == (int)EventType.NodeDry && e.Id == sim.World.Nodes.items[dry].Id && e.Other == hero);
            Assert.Equal(4, sim.State.Hero.StackCounts.Sum());
            Assert.NotEqual(HeroState.Gathering, sim.State.Hero.State);
            // Another wood node: one order, six more items until the wood column holds 10, then HeroStackFull once.
            int full = NearestNodeSlot(sim, "wood", dry);
            Assert.True(sim.Apply(new HeroGather(sim.World.Nodes.items[full].Id)).Ok);
            ev = G.Run(sim, 20 * 60);
            Assert.Equal(6, ev.Count(e => e.Type == (int)EventType.HeroGathered));
            Assert.Single(ev, e => e.Type == (int)EventType.HeroStackFull && e.Id == hero);
            Assert.Equal(10, sim.State.Hero.StackCounts.Max());
        }

        [Fact]
        public void Every_pile_change_says_where_the_items_came_from_or_went()
        {
            var sim = G.New(o: TestGame.Options());
            sim.Apply(new DebugGive("arrow", 30));
            sim.Apply(new DebugGive("wood", 200));                                            // a storehouse costs 160 wood (one wood, 15 Nov)
            G.Run(sim, 1);
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-5, -5), 0));
            Assert.True(store.Ok, store.ToString());
            var ev = G.Run(sim, 1);
            Assert.Contains(ev, e => e.Type == (int)EventType.PileSpent && e.Id == store.Id && e.Kind == sim.State.ItemIndex("wood") && e.Other == G.Price(sim, "storehouse", "wood") && Vec2.DistSq(e.Pos, new Vec2(-5, -5)) < 0.01f);   // content's price
            sim.Apply(new HeroLoad(store.Id, "arrow"));
            ev = G.Run(sim, 20 * 6);
            int hero = sim.State.Hero.Id;
            Assert.Equal(10, ev.Count(e => e.Type == (int)EventType.PileSpent && e.Id == hero && e.Kind == sim.State.ItemIndex("arrow")));
            var removed = sim.Apply(new Remove(store.Id));
            ev = G.Run(sim, 1);
            Assert.Contains(ev, e => e.Type == (int)EventType.PileAdded && e.Id == store.Id && e.Kind == sim.State.ItemIndex("wood") && e.Other == G.Price(sim, "storehouse", "wood"));   // its price back
            // Wood that arrives by belt into the fire (a storehouse too) comes from the fire.
            G.ClearBeneath(sim, "lumber_camp", new Vec2(-8, 11));   // rules 156: beside the trees, never on one
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 4), new Vec2(-1, 4), new Vec2(-1, 2) })).Ok);
            ev = G.Run(sim, 20 * 30);
            Assert.Contains(ev, e => e.Type == (int)EventType.PileAdded && e.Id == sim.hearthfireId && e.Kind == sim.State.ItemIndex("wood"));
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    public class BounceAndArcTests
    {
        [Fact]
        public void A_tower_holds_its_plain_arrows_while_only_ghosts_are_in_range()
        {
            // DESIGN 11g: never spend ammo on an enemy it cannot hurt; keep it for one it can.
            var sim = G.New(o: TestGame.Options());
            foreach (var item in new[] { "wood", "stone" }) sim.Apply(new DebugGive(item, 200));
            sim.Apply(new DebugFireImmortal(true));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, 4), 0));
            sim.Apply(new DebugFillHoppers());
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            int arrows = sim.State.Buildings.Items[ts].StockTotal;
            sim.Apply(new DebugSpawnEnemy("ghost", 0, 2));
            int shots = 0;
            for (int t = 0; t < 20 * 90; t++)
                foreach (var e in sim.Tick()) if (e.Type == (int)EventType.ShotFired && e.Id == tower.Id) shots++;
            Assert.Equal(0, shots);
            Assert.Equal(arrows, sim.State.Buildings.Items[ts].StockTotal);
        }

        [Fact]
        public void A_hit_that_does_nothing_bounces_and_a_flying_arrow_knows_where_it_started_and_its_age()
        {
            var w = TinyGame.MakeWorld();
            w.Rules = World.RulesVs - 1;   // 19 Nov: immunity is rules 57 and before; from 58 content's class numbers decide, and no class is immune
            int flier = w.SpawnEnemy(TinyGame.Flier, new Vec2(10, 10));          // rock does nothing to it
            var ev = new EventBuffer(64);
            w.Enemies.TryResolve(flier, out int fs);
            w.DamageEnemy(fs, 10, new ShotKind { Projectile = 0, Damage = 10, DamageKind = DamageKind.Rock }, ev);
            Assert.Contains(ev.Span.ToArray(), e => e.Type == CoreEvents.Bounced && e.Id == flier);

            var sim = G.New(o: TestGame.Options());
            foreach (var item in new[] { "wood", "stone" }) sim.Apply(new DebugGive(item, 200));
            sim.Apply(new DebugFireImmortal(true));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, 4), 0));
            sim.Apply(new DebugFillHoppers());
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugSpawnEnemy("runner", 0, 3));
            float oldest = 0;
            for (int t = 0; t < 20 * 90 && oldest == 0; t++)
            {
                sim.Tick();
                var p = sim.State.Projectiles;
                for (int s = 0; s < p.High; s++)
                    if (p.IsAlive(s) && p.SourceId[s] == tower.Id)
                    {
                        Assert.True(Vec2.Dist(new Vec2(p.StartX[s], p.StartY[s]), new Vec2(4, 4)) < 2f, "it starts at the tower");
                        oldest = System.Math.Max(oldest, p.Age[s]);
                    }
            }
            Assert.True(oldest > 0f, "a flying arrow ages");
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    public class SplitterPlayerPathTests
    {
        [Fact]
        public void A_fork_in_the_open_is_allowed_and_the_refusals_are_plain_words()
        {
            var sim = G.New(o: TestGame.Options(), map: G.Treeless());
            sim.Apply(new DebugGive("wood", 100));
            Assert.True(sim.Check(new PlaceBuilding("belt_junction", new Vec2(-20, 10), 0)).Ok);   // belts can be drawn into and out of it later
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("belt_junction", new Vec2(0, 0), 0)).Reason); // on the fire
            sim.Apply(new PlaceBuilding("belt_junction", new Vec2(-20, 10), 0));
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("belt_junction", new Vec2(-20, 10), 0)).Reason); // already one there
            sim.Apply(new DebugGive("wood", -1000));
            Assert.Equal("not_enough_wood", sim.Check(new PlaceBuilding("belt_junction", new Vec2(-24, 10), 0)).Reason);
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md section 11b: a wall line may cross buildings (it stops at their edges) and belts (a gate goes over the belt).
    public class WallLineTests
    {
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    public class MountainMapTests
    {
        [Fact]
        public void A_sealed_pass_keeps_that_rifts_runners_away_and_check_maps_sees_no_road()
        {
            // shift-content's repro: a rock plug in the west pass, the coal node there removed.
            var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(Fixtures.FirstMap));   // FTT-318: the plug was drawn to touch these ridge ends
            ((Newtonsoft.Json.Linq.JArray)j["mountains"]).Add(Newtonsoft.Json.Linq.JObject.Parse(@"{""id"": ""seal"", ""polygon"": [[-56,-15],[-45,-15],[-45,3],[-56,3]]}"));
            var nodes = (Newtonsoft.Json.Linq.JArray)j["nodes"];
            for (int i = nodes.Count - 1; i >= 0; i--) if ((string)nodes[i]["id"] == "coal_far") nodes.RemoveAt(i);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options(so => so.MaxRing = 0));
            int west = -1;
            for (int i = 0; i < sim.State.Rifts.Count; i++) if (sim.State.Rifts[i].Pos.x < 0) west = i;
            var routes = sim.GroundRoutesPerRift();
            Assert.Equal(0, routes[west]);
            Assert.Equal(1, routes[1 - west]);
            sim.Apply(new DebugSetPhase("night"));                       // no sunburn: they must be stopped by the rock
            var e = sim.State.Enemies;
            var before = new HashSet<int>();
            for (int s2 = 0; s2 < e.High; s2++) if (e.IsAlive(s2)) before.Add(e.IdOf(s2));
            sim.Apply(new DebugSpawnEnemy("runner", west, 6));
            sim.Tick();                                                     // they appear on the next tick
            var mine = new List<int>();
            for (int s2 = 0; s2 < e.High; s2++) if (e.IsAlive(s2) && !before.Contains(e.IdOf(s2)) && e.X[s2] < -30f) mine.Add(e.IdOf(s2));
            Assert.True(mine.Count >= 6, $"{mine.Count} at the west rift"); // the six, and maybe the first of the night wave there
            float closest = float.MaxValue;
            for (int t = 0; t < 20 * 40; t++)
            {
                sim.Tick();
                foreach (int id in mine)
                    if (e.TryResolve(id, out int es)) closest = System.Math.Min(closest, Vec2.Dist(new Vec2(e.X[es], e.Y[es]), Vec2.Zero));
            }
            Assert.True(closest > 30f, $"a runner from the sealed rift got to {closest:0} m from the fire");
            Assert.All(mine, id => Assert.True(e.TryResolve(id, out _), "still out there, stopped by the rock"));
        }

        [Fact]
        public void The_first_maps_ridges_stop_the_hero_and_refuse_buildings()
        {
            var sim = G.New(o: TestGame.Options());
            sim.Apply(new DebugGive("wood", 200)); sim.Apply(new DebugGive("stone", 200));
            Assert.NotEmpty(sim.Map.Mountains);                           // content added four ridges to the first map
            Assert.Equal("rock", sim.Check(new PlaceBuilding("arrow_tower", new Vec2(63, -20), 0)).Reason);
            sim.Apply(new HeroMove(new Vec2(50, 40)));                    // round the lake to the foot of ridge_east_north
            G.Run(sim, 20 * 40);
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, new Vec2(50, 40)) < 2f, $"he walked to {sim.State.Hero.Pos}");
            sim.Apply(new HeroSteer(new Vec2(1, 0)));                    // then east, straight at the rock
            G.Run(sim, 20 * 10);
            Assert.True(sim.State.Hero.Pos.x < 61f, $"the hero walked onto the rock to x {sim.State.Hero.Pos.x}");
            Assert.True(sim.State.Hero.Pos.x > 50f, "he got as far as the foot of it");
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // Codex review C (docs/reviews/codex-C-world-content-2026-11-04.md): events the world needs, values the sim ignored.
    public class ReviewCTests
    {
        [Fact]
        public void The_freeze_aura_radius_comes_from_content()
        {
            var c = G.WithElementals(G.Content());
            var t = GameContent.Build(c, 3).Tables;
            float want = (float)c.Enemies["ice_elemental"]["freezeAuraRadius"];
            Assert.Equal(want * GameContent.TileSize, t.Enemies[t.FindEnemy("ice_elemental")].FreezeAuraRadius); // content counts tiles
        }

        [OffFact]
        public void The_rift_mother_says_who_she_drops_and_her_wave_names_her()
        {
            var gc = GameContent.Build(G.Content(), 3);
            gc.Calendar.DaySecondsByNight.Clear(); gc.Calendar.DaySeconds = 1f; gc.Calendar.DuskSeconds = 1f; gc.Calendar.NightSeconds = 30f; gc.NightCapSeconds = 30f;
            var sim = Hollowtide.Game.Sim.Create(G.Map(), gc, 1, TestGame.Options(so => so.FireCannotGoOut = true));
            int mother = sim.Content.Tables.FindEnemy("rift_mother");
            var waves = new List<SimEvent>();
            var spawned = new List<SimEvent>();
            for (int t = 0; t < 20 * 260 && spawned.Count == 0; t++)                            // she comes on night 6 since the four bosses (content 7dc2aea)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == (int)EventType.WaveStarted) waves.Add(e);
                    if (e.Type == (int)EventType.EnemySpawned) spawned.Add(e);
                }
            Assert.Contains(waves, e => e.Kind == mother);                 // night 6: her rift's wave carries her kind
            Assert.Contains(waves, e => e.Kind == -1);                     // the others carry -1
            Assert.NotEmpty(spawned);
            Assert.Equal(sim.Content.Tables.FindEnemy("runner"), spawned[0].Kind);
            Assert.True(sim.State.Enemies.TryResolve(spawned[0].Other, out int ms) && sim.State.Enemies.Kind[ms] == mother, "Other is the mother");
        }

        [Fact]
        public void Shots_say_where_they_land_and_the_heros_death_is_marked()   // 17 Nov: the holy tower's mending went with it
        {
            var sim = G.New(o: TestGame.Options());
            foreach (var item in new[] { "wood", "stone", "silver", "block" }) sim.Apply(new DebugGive(item, 300));
            System.Collections.Generic.List<SimEvent> ev;

            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, 4), 0));
            sim.Apply(new DebugFillHoppers());
            sim.Apply(new DebugFireImmortal(true));
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugSpawnEnemy("runner", 0, 3));
            bool landed = false;
            for (int t = 0; t < 20 * 90 && !landed; t++)
                foreach (var e in sim.Tick()) if (e.Type == (int)EventType.ProjectileLanded && e.Id == tower.Id) landed = true;
            Assert.True(landed, "an arrow from the tower came down somewhere");

            int hero = sim.State.Hero.Id;
            sim.World.Units.TryResolve(hero, out int hs);
            sim.World.Units.hp[hs] = 0;
            ev = G.Run(sim, 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.HeroDied);
            Assert.Contains(ev, e => e.Type == (int)EventType.Died && e.Id == hero && e.Other == 3);
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // docs/JOURNEYS-2026-11-04.md
    public class JourneysTests
    {
        [Fact]
        public void A_walker_that_cannot_hurt_the_hero_gives_up_and_walks_on()
        {
            var sim = G.New(o: TestGame.Options());
            sim.Apply(new DebugHeroGodMode(true));
            sim.Apply(new DebugFireImmortal(true));
            sim.World.EnemiesImmortal = true;                                    // so his bow cannot end the test
            int west = sim.State.Rifts[0].Pos.x < 0 ? 0 : 1;
            var road = sim.World.GroundRoad(sim.State.Rifts[west].Pos);
            var stand = road.Find(p => Vec2.Dist(p, Vec2.Zero) < 25f);
            sim.Apply(new HeroMove(stand));
            G.Run(sim, 20 * 10);
            sim.Apply(new DebugSetPhase("night"));
            var e = sim.State.Enemies;
            // A runner right beside him, on the fire's far side of nothing: it meets him at once.
            int runner = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), sim.State.Hero.Pos + new Vec2(-1f, 0), -1);
            Assert.NotEqual(0, runner);
            int hero = sim.State.Hero.Id;
            bool fought = false, passed = false;
            for (int t = 0; t < 20 * 90 && !passed; t++)
            {
                sim.Tick();
                if (!e.TryResolve(runner, out int rs)) break;
                if (e.State[rs] == (byte)EnemyState.Attacking && e.TargetId[rs] == hero) fought = true;
                if (fought && Vec2.Dist(new Vec2(e.X[rs], e.Y[rs]), Vec2.Zero) < Vec2.Dist(sim.State.Hero.Pos, Vec2.Zero) - 4f) passed = true;
            }
            Assert.True(fought, "it stopped to fight him first");
            Assert.True(passed, "then it gave up and walked on toward the fire");
        }

        [Fact]
        public void Ring_zero_night_one_comes_as_a_swarm_and_is_shown_at_dusk()
        {
            var gc = GameContent.Build(G.Content(), 0);
            var sim = Hollowtide.Game.Sim.Create(G.Map(), gc, 1, TestGame.Options(so => { so.FireCannotGoOut = true; so.Rules = World.RulesTakeOver; }));   // the night as long as the calendar says: rules 18
            var seen = new HashSet<int>();
            int at35 = -1;
            for (int t = 0; t < 20 * 400 && at35 < 0; t++)
            {
                sim.Tick();
                var en = sim.State.Enemies;
                for (int s = 0; s < en.High; s++) if (en.IsAlive(s)) seen.Add(en.IdOf(s));
                if (sim.State.Clock.Phase == Phase.Night && sim.State.Clock.SecondsLeftInPhase <= sim.Content.Calendar.NightSeconds - 35) at35 = seen.Count;
            }
            var row = gc.Waves.Nights.Find(n => n.Night == 1).PerRift[0];
            Assert.True(at35 >= sim.State.Rifts.Count * row.Count / row.Groups);               // the first group came out whole, per rift

            // The full game's first map hides the rifts (outposts show them), but night 1 is shown at dusk all the same.
            var full = G.New(o: TestGame.Options(so => so.FireCannotGoOut = true));
            Assert.False(full.Map.RiftsAlwaysVisible);
            int previews = 0;
            for (int t = 0; t < 20 * 600 && full.State.Clock.Day == 1; t++)
                foreach (var e in full.Tick()) if (e.Type == (int)EventType.WavePreview) previews++;
            Assert.Equal(2, previews);                                                        // both rifts
            for (int t = 0; t < 20 * 600 && full.State.Clock.Phase != Phase.Night; t++) full.Tick();
            Assert.All(full.State.Rifts, r => Assert.False(r.Visible));                       // night 2 on: the outpost rule
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // docs/reviews/sim-rules-2026-11-04.md
    [Xunit.Collection(Hollowtide.Sim.Tests.Alone.Name)] // counts its own thread's bytes: runs with nothing beside it
    public class SimRulesReviewTests
    {
        [Fact]
        public void Two_real_lumber_camps_merged_onto_one_belt_both_get_through()
        {
            // The real belt (1.5 m a second, 0.75 m between items) with drills at one wood a second, the old rate: since content 160e236 a
            // drill takes 2 s, which leaves gaps enough that even a blind merge passes; a second a wood is the load that proves the turn-taking.
            var sim = G.Rich(tweak: c => { c.Tables.Buildings[c.Tables.FindBuilding("lumber_camp")].SecondsPerItem = 1f; c.NodeSeconds["woods"] = 1f; }, rules: World.RulesOnNode - 1);   // FTT-371: the circle gatherer, before rules 146 (the belts are laid from camps put beside the trees)
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(9, 13), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(0.5f, 8.5f), 0));                      // east socket (2, 8.5)
            Assert.True(store.Ok, store.ToString());
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(9, 12), new Vec2(9, 8), new Vec2(2, 8) })).Ok);   // the trunk
            var side = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 5), new Vec2(7, 5), new Vec2(7, 8) })); // up to its side
            Assert.True(side.Ok, side.ToString());
            var merge = sim.Apply(new PlaceBuilding("belt_junction", new Vec2(7, 8), 0));                          // the only join
            Assert.True(merge.Ok, merge.ToString());
            G.Run(sim, 20 * 40);
            int before = sim.State.Pile["wood"];
            G.Run(sim, 20 * 60);
            int perMinute = sim.State.Pile["wood"] - before;
            Assert.True(perMinute >= 100, $"both camps get through: {perMinute} wood a minute, one camp alone is 60");
        }

        [Fact]
        public void A_rift_closed_in_the_middle_of_its_wave_sends_no_more_of_it()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 1; c.Calendar.DuskSeconds = 1; c.Calendar.NightSeconds = 200; c.NightCapSeconds = 200; foreach (var row in c.Waves.Nights[0].PerRift) { row.Groups = 4; row.SecondsApart = 20; } }, o: TestGame.Options(so => so.FireCannotGoOut = true));
            G.Run(sim, 20 * 5);                                                       // the night's waves have started
            var west = sim.State.Rifts[0];
            int pendingBefore = sim.World.PendingSpawns;
            Assert.True(pendingBefore > 0);
            sim.CloseRift(0);                                                         // the rift closes (10 Nov: by the rule, no warden any more)
            G.Run(sim, 2);
            Assert.False(west.Open);
            var e = sim.State.Enemies;
            var known = new HashSet<int>();
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) known.Add(e.IdOf(s));
            int newNearWest = 0;
            for (int t = 0; t < 20 * 60; t++)
            {
                sim.Tick();
                for (int s = 0; s < e.High; s++)
                    if (e.IsAlive(s) && known.Add(e.IdOf(s)) && Vec2.Dist(new Vec2(e.X[s], e.Y[s]), west.Pos) < 6f) newNearWest++;
            }
            Assert.Equal(0, newNearWest);
        }

        [Fact]
        public void The_tree_under_a_lumber_camp_is_cleared_and_the_camp_works_the_others()
        {
            // Since the work circle (4 Nov): a camp put on a tree clears it and works the trees round it.
            var sim = G.Rich(rules: World.RulesOnNode - 1);   // FTT-371: the circle gatherer, before rules 146 (from 146 the camp holds the tree it stands on)
            int woods = G.NodeId(sim, "woods_n");
            Assert.True(sim.Check(new HeroGather(woods)).Ok);
            sim.State.Nodes.TryResolve(woods, out int wn);
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", sim.State.Nodes.Items[wn].Pos, 0));
            Assert.True(camp.Ok, camp.ToString());
            Assert.True(camp.InReach > 0);
            Assert.Equal("not_a_node", sim.Check(new HeroGather(woods)).Reason);          // that tree is gone
            G.Run(sim, 20 * 3);
            sim.State.Buildings.TryResolve(camp.Id, out int cs);
            int working = sim.State.WorkingNodeId(sim.State.Buildings.Items[cs]);
            Assert.NotEqual(0, working);
            Assert.NotEqual(woods, working);
        }

        [Fact]
        public void A_busy_night_with_belts_units_the_hero_at_work_and_a_burning_belt_allocates_nothing()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 1; c.Calendar.DuskSeconds = 1; c.Calendar.NightSeconds = 300; c.NightCapSeconds = 300; }, o: TestGame.Options(so => so.FireCannotGoOut = true));
            foreach (var item in new[] { "wood", "stone", "iron", "arrow" }) sim.Apply(new DebugGive(item, 500));
            G.ClearBeneath(sim, "lumber_camp", new Vec2(-8, 11)); G.ClearBeneath(sim, "lumber_camp", new Vec2(9, 13));   // rules 156: beside the trees, never on one
            sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            sim.Apply(new PlaceBuilding("storehouse", new Vec2(-8, -5.5f), 0));
            sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, -4) }));
            sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(9, 13), 0));
            sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(9, 12), new Vec2(9, 4), new Vec2(-8, 4) }));       // merges into the first
            sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-14, 2), 0));
            sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(14, 2), 0));
            sim.Apply(new DebugFillHoppers());
            sim.Apply(new DebugSpawnUnit("archer", new Vec2(-4, -6), 3));
            sim.Apply(new HeroGather(G.NodeId(sim, "woods_s")));
            G.Run(sim, 20 * 8);                                                      // into the night: waves, belts full, units out
            var b = sim.World.BeltPieces;
            for (int s = 0; s < b.High; s++) if (b.IsAlive(s)) { b.items[s].BurnLeft = 300; break; } // one belt on fire all along
            sim.Apply(new HeroGather(G.NodeId(sim, "woods_s")));
            G.Run(sim, 20 * 2);
            for (int i = 0; i < 400; i++) sim.Tick();                               // warm up: the runtime's first compiles of new code can allocate once
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 400; i++) sim.Tick();
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(sim.State.Enemies.Count > 0, "enemies out");
            Assert.True(sim.State.Units.Count > 1, "units out");
            Assert.True(sim.State.BeltItems.Count > 0, "items on belts");
            Assert.Equal(0, after - before);
        }
    }
}
