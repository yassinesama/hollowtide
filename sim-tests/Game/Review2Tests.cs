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
        static Hollowtide.Game.Sim Rich(SimOptions o = null)
        {
            var sim = G.New(o: o ?? new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "wood", "stone", "iron", "coal", "lapis", "arrow", "iron_arrow", "fire_arrow" }) sim.Apply(new DebugGive(item, 300));
            return sim;
        }

        static int TowerAt(Hollowtide.Game.Sim sim, Vec2 p) => sim.Apply(new PlaceBuilding("arrow_tower", p, 0)).Id;

        [Fact]
        public void R1_a_tower_shoots_the_best_ammo_it_holds_and_each_ammo_has_its_own_hopper()
        {
            var sim = Rich();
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
                var sim = Rich();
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
        public void R3_a_wall_or_building_on_a_belt_is_refused_and_a_belt_over_them_too()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-10, -10), new Vec2(-2, -10) })).Ok);
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-6, -10), 0)).Reason);
            // Since DESIGN.md 11b (second rule): a wall line across a belt is laid with a gate over it (WallLineTests).
            Assert.Contains(sim.Check(new PlaceWall(new Vec2(-6, -14), new Vec2(-6, -6), "palisade")).Plan, p => p.Gate);
            var wall = sim.Apply(new PlaceWall(new Vec2(4, -14), new Vec2(4, -6), "palisade"));
            Assert.True(wall.Ok, wall.ToString());
            var tw = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(14, -10), 0)); // clear of the south grove
            Assert.True(tw.Ok, tw.ToString());
            Assert.Equal("blocked", sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(2, -10), new Vec2(6, -10) })).Reason);
            Assert.Equal("blocked", sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(14, -13), new Vec2(14, -7) })).Reason); // straight through the tower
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
        public void R5_buildings_belts_and_splitters_snap_to_the_metre_grid()
        {
            var sim = Rich();
            var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6.3f, -5.8f), 0));
            sim.State.Buildings.TryResolve(r.Id, out int s);
            Assert.Equal(new Vec2(6, -6), sim.State.Buildings.Items[s].Pos);
            var st = sim.Apply(new PlaceBuilding("storehouse", new Vec2(18.3f, -9.8f), 0)); // clear of the south grove
            Assert.True(st.Ok, st.ToString());
            sim.State.Buildings.TryResolve(st.Id, out int ss);
            Assert.Equal(new Vec2(18.5f, -9.5f), sim.State.Buildings.Items[ss].Pos); // 3 m: its edges on whole metres
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(10.2f, 10.4f), new Vec2(14.6f, 10.4f) }));
            Assert.True(belt.Ok, belt.ToString());
            sim.State.Belts.TryResolve(belt.Id, out int bs);
            Assert.Equal(new Vec2(10, 10), sim.State.Belts.Items[bs].From);
            Assert.Equal(new Vec2(15, 10), sim.State.Belts.Items[bs].To);
        }

        [Fact]
        public void R6_our_people_pass_gates_enemies_never_do()
        {
            var t = TinyGame.MakeTables();
            t.Walls.Add(new WallKind { Name = "gate", Hp = 150, BeltsCross = true, FixedLength = 4 });
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            // A closed box round the goal whose only opening is a gate.
            w.AddWall(TinyGame.Fence, new Vec2(26, 26), new Vec2(38, 26));
            w.AddWall(TinyGame.Fence, new Vec2(38, 26), new Vec2(38, 38));
            w.AddWall(TinyGame.Fence, new Vec2(38, 38), new Vec2(26, 38));
            w.AddWall(TinyGame.Fence, new Vec2(26, 38), new Vec2(26, 34));
            w.AddWall(TinyGame.Fence, new Vec2(26, 30), new Vec2(26, 26));
            int gate = w.AddWall(1, new Vec2(26, 30), new Vec2(26, 34));
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(10, 32), new Vec2(30, 32));
            TinyGame.Run(w, 20 * 10);
            w.Units.TryResolve(u, out int us);
            Assert.True(Vec2.Dist(new Vec2(w.Units.X[us], w.Units.Y[us]), new Vec2(30, 32)) < 0.5f, "the guard walks in through the gate");
            w.Units.hp[us] = 0;
            TinyGame.Run(w, 1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(10, 32));
            TinyGame.Run(w, 20 * 20);
            Assert.True(w.Walls.Count < 6 || w.Walls.Items.ToArray().Any(x => x.Id != 0 && x.Hp < x.MaxHp), "the enemy has to break something: the gate is a wall to it");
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
            var sim = Rich();
            int t = TowerAt(sim, new Vec2(4, -6));
            sim.World.Buildings.TryResolve(t, out int ts);
            var ev = new EventBuffer(64);
            int arrow = sim.State.ItemIndex("arrow");
            int max = sim.State.BuildingKindOf(sim.State.Buildings.Items[ts]).HopperMax;
            for (int i = 0; i < max - 4; i++) sim.World.Insert(ref sim.World.Buildings.items[ts], arrow, ev);
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-5.5f, -5.5f), 0));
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
            var sim = Rich();
            int t = TowerAt(sim, new Vec2(6, -6));
            var f = sim.Apply(new PlaceBuilding("fletcher", new Vec2(-6, -6), 0));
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
            var expected = new List<WaveEntry>();
            sim.WaveFor(1, expected, out _, out _);
            int perRift = expected.Sum(w => w.Count);
            sim.World.Enemies.TryResolve(sim.State.Rifts[0].WardenId, out int ws);
            sim.World.Enemies.hp[ws] = 0;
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
            var sim = Rich();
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
            var sim = Rich();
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
            var sim = Rich();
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
            var sim = Rich();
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
            var sim = Rich();
            var start = sim.State.Hero.Pos;
            Assert.True(sim.Apply(new HeroSteer(new Vec2(1, 0))).Ok);
            G.Run(sim, 20 * 2);
            float walked = sim.State.Hero.Pos.x - start.x;
            Assert.InRange(walked, 10f, 13f);                       // about 6 m a second
            Assert.True(sim.Apply(new HeroSteer(Vec2.Zero)).Ok);
            G.Run(sim, 10);
            var stopped = sim.State.Hero.Pos;
            G.Run(sim, 20);
            Assert.True(Vec2.Dist(stopped, sim.State.Hero.Pos) < 0.2f, "released: he stands");
            // A wall in his way stops him.
            var here = sim.State.Hero.Pos;
            Assert.True(sim.Apply(new PlaceWall(new Vec2(here.x + 4, here.y - 6), new Vec2(here.x + 4, here.y + 6), "stone")).Ok);
            sim.Apply(new HeroSteer(new Vec2(1, 0)));
            G.Run(sim, 20 * 3);
            Assert.True(sim.State.Hero.Pos.x < here.x + 4, "the wall stops him");
            // Another hero command takes over.
            sim.Apply(new HeroMove(new Vec2(0, -3)));
            G.Run(sim, 20 * 5);
            Assert.True(Vec2.Dist(sim.State.Hero.Pos, new Vec2(0, -3)) < 0.5f);
        }

        [Fact]
        public void State_says_the_ring_this_run_loaded()
        {
            Assert.Equal(3, G.New().State.Ring);
            Assert.Equal(0, Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { MaxRing = 0 }).State.Ring);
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
        static Hollowtide.Game.Sim Rich()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "wood", "stone", "iron" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        [Fact]
        public void Sockets_follow_the_role_defaults_and_turn_with_the_building()
        {
            var sim = Rich();
            var fl = sim.Apply(new PlaceBuilding("fletcher", new Vec2(9, 7), 0));
            Assert.True(fl.Ok, fl.ToString());
            var s = sim.Sockets(fl.Id).ToList();
            Assert.Equal(new[] { "north", "south" }, s.Where(x => x.In).Select(x => Sides.Names[x.Side]));
            Assert.Equal(new[] { "east", "west" }, s.Where(x => !x.In).Select(x => Sides.Names[x.Side]));
            Assert.Equal(new Vec2(9, 8), s.First(x => x.In).Pos);
            var turned = sim.Apply(new PlaceBuilding("fletcher", new Vec2(-8, 4), 90));
            Assert.True(turned.Ok, turned.ToString());
            Assert.Equal(new[] { "east", "west" }, sim.Sockets(turned.Id).Where(x => x.In).Select(x => Sides.Names[x.Side]));
            var drill = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            Assert.Equal(new[] { "south" }, sim.Sockets(drill.Id).Select(x => (x.In ? "in " : "") + Sides.Names[x.Side]));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-20, 0), 0));
            Assert.Equal(4, sim.Sockets(tower.Id).Count(x => x.In && x.Free));
            Assert.Empty(sim.Sockets(12345));
        }

        [Fact]
        public void A_belt_ends_only_at_a_free_input_socket_and_starts_only_at_an_output_socket()
        {
            var sim = Rich();
            var drill = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-8, 2), 0));
            Assert.True(sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(-7, 12), new Vec2(-4, 12) })).Ok);   // the drill's east side: laid, not linked (no_output is gone)
            // A 3 m storehouse's corner is 1.5 m from its sockets: past the 1 m reach, so not an input. (A 2 m tower's corner is 1 m from two.)
            var sh = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-14.5f, -1.5f), 0));          // between the west boulders and the woods
            Assert.True(sh.Ok, sh.ToString());
            Assert.Equal("no_input", sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(-10, 0), new Vec2(-13, 0) })).Reason); // into its corner
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 3) })).Ok);                       // south socket to north socket
            Assert.False(sim.Sockets(tower.Id).First(x => x.Side == 0).Free);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-4, 2), new Vec2(-7, 2) })).Ok);                        // into the east socket
            Assert.Equal("no_input", sim.Check(new PlaceBelt(new List<Vec2> { new Vec2(-7, 7), new Vec2(-7, 2) })).Reason);      // the east socket is taken
            G.Run(sim, 20 * 20);
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            Assert.True(sim.State.Arrows(sim.State.Buildings.Items[ts]) > 0, "linked: the arrow tower takes wood as ammo (content 160e236)");
        }

        [Fact]
        public void A_building_placed_beside_a_belt_corner_does_not_take_the_belt()
        {
            var sim = Rich();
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
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var fork = sim.Apply(new PlaceSplitter(new Vec2(-8, 6), 0));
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
        public void The_router_finds_a_belt_from_an_output_to_a_free_input_and_it_can_be_laid()
        {
            var sim = Rich();
            var drill = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-20.5f, 2.5f), 0));
            var r = sim.RouteBelt(drill.Id, store.Id);
            Assert.True(r.Ok, r.Reason);
            Assert.Equal(new Vec2(-8, 10), r.Points[0]);                       // the drill's south socket
            Assert.Same(r, sim.RouteBelt(drill.Id, store.Id));                 // asked again while nothing changed: kept
            for (int i = 0; i + 1 < r.Points.Count; i++) Assert.True(r.Points[i].x == r.Points[i + 1].x || r.Points[i].y == r.Points[i + 1].y);
            var laid = sim.Apply(new PlaceBelt(r.Points.ToList()));
            Assert.True(laid.Ok, laid.ToString());
            Assert.Equal(new Vec2(-19, 2.5f), r.Points[r.Points.Count - 1]);   // ends exactly on the storehouse's east socket
            int wood = sim.State.Pile["wood"];
            G.Run(sim, 20 * 60);
            Assert.True(sim.State.Pile["wood"] > wood + 20, "wood reaches the storehouse along the routed belt");
            Assert.Equal("no_output", sim.RouteBelt(drill.Id, store.Id).Reason);  // the drill's one output is used now
            Assert.Equal("no_output", sim.RouteBelt(store.Id, drill.Id).Reason);
            var fletcher = sim.Apply(new PlaceBuilding("fletcher", new Vec2(9, 7), 0));
            Assert.True(fletcher.Ok, fletcher.ToString());
            Assert.Equal("no_input", sim.RouteBelt(fletcher.Id, drill.Id).Reason);   // a drill takes nothing in
            Assert.Equal("not_found", sim.RouteBelt(999999, store.Id).Reason);
        }

        [Fact]
        public void The_router_answers_no_route_when_walls_close_the_way()
        {
            var sim = Rich();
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

        [Fact]
        public void A_middle_piece_of_a_running_belt_comes_off_with_its_items_and_a_run_comes_off_whole()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "wood", "stone" }) sim.Apply(new DebugGive(item, 500));
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("storehouse", new Vec2(-20.5f, 2.5f), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 6), new Vec2(-14, 6), new Vec2(-14, 3), new Vec2(-19, 3) })).Ok);
            G.Run(sim, 20 * 15); // running: wood on every piece
            int middle = PieceFrom(sim, new Vec2(-14, 6));
            sim.State.Belts.TryResolve(middle, out int ms);
            int onIt = sim.State.Belts.Items[ms].ItemCount;
            Assert.True(onIt > 0, "items on the middle piece");
            Assert.True(sim.Check(new Remove(middle)).Ok);
            var r = sim.Apply(new Remove(middle));
            Assert.True(r.Ok, r.ToString());                                  // no under_attack, not_removable or blocked for a belt piece
            Assert.Equal(2 + onIt, r.Refund["wood"]);                         // 3 m at half a wood a metre (1.5, rounded up like the cost) plus the wood that was on it
            Assert.Equal(5, sim.State.Belts.Count);                               // 6 pieces (the last metre jogs onto the half metre socket) less the middle one
            G.Run(sim, 20 * 10);                                               // the first part now stops at its open end and fills; nothing breaks
            var run = sim.Apply(new RemoveBeltRun(PieceFrom(sim, new Vec2(-8, 10))));
            Assert.True(run.Ok, run.ToString());
            Assert.Equal(3, sim.State.Belts.Count);                            // the two pieces before the gap go, not the three after it
            Assert.True(run.Refund["wood"] > 5);
            Assert.True(sim.Apply(new RemoveBeltRun(PieceFrom(sim, new Vec2(-14, 3)))).Ok);
            Assert.Equal(0, sim.State.Belts.Count);
            Assert.Equal("no_target", sim.Apply(new RemoveBeltRun(middle)).Reason);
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
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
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
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("arrow", 30));
            sim.Apply(new DebugGive("wood", 100));
            G.Run(sim, 1);
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-5.5f, -5.5f), 0));
            var ev = G.Run(sim, 1);
            Assert.Contains(ev, e => e.Type == (int)EventType.PileSpent && e.Id == store.Id && e.Kind == sim.State.ItemIndex("wood") && e.Other == 20 && Vec2.DistSq(e.Pos, new Vec2(-5.5f, -5.5f)) < 0.01f);
            sim.Apply(new HeroLoad(store.Id, "arrow"));
            ev = G.Run(sim, 20 * 6);
            int hero = sim.State.Hero.Id;
            Assert.Equal(10, ev.Count(e => e.Type == (int)EventType.PileSpent && e.Id == hero && e.Kind == sim.State.ItemIndex("arrow")));
            var removed = sim.Apply(new Remove(store.Id));
            ev = G.Run(sim, 1);
            Assert.Contains(ev, e => e.Type == (int)EventType.PileAdded && e.Id == store.Id && e.Other == 20);
            // Wood that arrives by belt into the fire (a storehouse too) comes from the fire.
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 4), new Vec2(0, 4), new Vec2(0, 2) })).Ok);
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
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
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
            int flier = w.SpawnEnemy(TinyGame.Flier, new Vec2(10, 10));          // rock does nothing to it
            var ev = new EventBuffer(64);
            w.Enemies.TryResolve(flier, out int fs);
            w.DamageEnemy(fs, 10, new ShotKind { Projectile = 0, Damage = 10, DamageKind = DamageKind.Rock }, ev);
            Assert.Contains(ev.Span.ToArray(), e => e.Type == CoreEvents.Bounced && e.Id == flier);

            var sim = G.New(o: new SimOptions { IgnoreFog = true });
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
        public void A_fork_dropped_on_a_running_belt_splits_it_feeds_two_belts_in_turn_and_comes_off_again()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "wood", "stone" }) sim.Apply(new DebugGive(item, 500));
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var a = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-8, -1.5f), 0));     // snaps to (-7.5, -1.5): north socket at (-7.5, 0), the belt jogs onto it
            var b = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-2.5f, 4.5f), 0));   // west socket at (-4, 4.5)
            Assert.True(a.Ok && b.Ok, a + " " + b);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 0) })).Ok); // one straight piece into A
            G.Run(sim, 20 * 15);
            int onBelt = 0;
            for (int i = 0; i < sim.State.Belts.High; i++) if (sim.State.Belts.IsAlive(i)) onBelt += sim.State.Belts.Items[i].ItemCount;

            // The player drops the fork in the middle of that belt: the piece is cut in two around it, no item lost.
            Assert.True(sim.Check(new PlaceSplitter(new Vec2(-8, 4), 0)).Ok);
            var fork = sim.Apply(new PlaceSplitter(new Vec2(-8, 4), 0));
            Assert.True(fork.Ok, fork.ToString());
            Assert.Equal(4, sim.State.Belts.Count); // the straight belt cut in two, plus the short jog onto A's half metre socket
            int carried = 0;
            for (int i = 0; i < sim.State.Belts.High; i++) if (sim.State.Belts.IsAlive(i)) carried += sim.State.Belts.Items[i].ItemCount;
            Assert.Equal(onBelt, carried);
            // Then draws a second belt out of it, east to B.
            var second = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 4), new Vec2(-4, 4) }));
            Assert.True(second.Ok, second.ToString());
            G.Run(sim, 20 * 15);                                               // what was already past the cut reaches A first
            int toA = 0, toB = 0;
            for (int t = 0; t < 20 * 60; t++)
                foreach (var e in sim.Tick())
                    if (e.Type == (int)EventType.PileAdded) { if (e.Id == a.Id) toA++; else if (e.Id == b.Id) toB++; }
            Assert.True(toA > 10 && toB > 10, $"both get wood: A {toA}, B {toB}");
            Assert.InRange(toA - toB, -3, 3);                                 // in turn

            // And it comes off: refund, the belts around it become open ends, they stop and fill.
            var off = sim.Apply(new Remove(fork.Id));
            Assert.True(off.Ok, off.ToString());
            Assert.True(off.Refund["wood"] >= 8);
            Assert.Equal(0, sim.State.Splitters.Count);
            Assert.Equal(7, sim.State.Belts.Count); // 4 into A, 3 into B (its west socket is half a metre off too)
            G.Run(sim, 20 * 10);
        }

        [Fact]
        public void A_fork_in_the_open_is_allowed_and_the_refusals_are_plain_words()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("wood", 100));
            Assert.True(sim.Check(new PlaceSplitter(new Vec2(-20, 10), 0)).Ok);   // belts can be drawn into and out of it later
            Assert.Equal("blocked", sim.Check(new PlaceSplitter(new Vec2(0, 0), 0)).Reason); // on the fire
            sim.Apply(new PlaceSplitter(new Vec2(-20, 10), 0));
            Assert.Equal("blocked", sim.Check(new PlaceSplitter(new Vec2(-20, 10), 0)).Reason); // already one there
            sim.Apply(new DebugGive("wood", -1000));
            Assert.Equal("not_enough_wood", sim.Check(new PlaceSplitter(new Vec2(-24, 10), 0)).Reason);
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md section 11b: a wall line may cross buildings (it stops at their edges) and belts (a gate goes over the belt).
    public class WallLineTests
    {
        static Hollowtide.Game.Sim Rich(int ring = 3)
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { IgnoreFog = true, MaxRing = ring });
            foreach (var item in new[] { "wood", "stone" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        [Fact]
        public void A_wall_across_a_tower_stops_at_both_edges_and_costs_only_those_pieces()
        {
            var sim = Rich();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-26, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            var check = sim.Check(new PlaceWall(new Vec2(-30, 2), new Vec2(-20, 2), "palisade"));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(3, check.Plan.Count);
            Assert.Equal(new Vec2(-27, 2), check.Plan[0].To);              // up to the tower's west edge
            Assert.Equal(WallPieceStatus.SkippedBuilding, check.Plan[1].Status);
            Assert.Equal(tower.Id, check.Plan[1].BuildingId);
            Assert.Equal(new Vec2(-25, 2), check.Plan[2].From);            // on again from its east edge
            Assert.All(new[] { check.Plan[0], check.Plan[2] }, p => Assert.Equal(WallPieceStatus.Ok, p.Status));
            Assert.DoesNotContain(check.Plan, p => p.Gate);
            Assert.Equal(16, check.Cost["wood"]);                            // 3 m + 5 m at 2 wood a metre, not 10 m
            int wood = sim.State.Pile["wood"];
            var laid = sim.Apply(new PlaceWall(new Vec2(-30, 2), new Vec2(-20, 2), "palisade"));
            Assert.True(laid.Ok, laid.ToString());
            Assert.Equal(2, sim.State.Walls.Count);
            Assert.Equal(wood - 16, sim.State.Pile["wood"]);
        }

        [Fact]
        public void An_L_shaped_wall_is_one_command_and_short_of_wood_lays_nothing()
        {
            var sim = Rich();
            sim.Apply(new DebugGive("wood", -10000));
            sim.Apply(new DebugGive("wood", 12));                                  // enough for one 6 m leg of palisade, not two
            var l = new PlaceWall(new List<Vec2> { new Vec2(-30, 8), new Vec2(-24, 8), new Vec2(-24, 14) }, "palisade");
            var r = sim.Check(l);
            Assert.False(r.Ok);
            Assert.Equal("not_enough_wood", r.Reason);
            Assert.Equal(new[] { 0, 1 }, r.Plan.Select(p => p.Leg));
            Assert.Equal(WallPieceStatus.Ok, r.Plan[0].Status);
            Assert.Equal(WallPieceStatus.Blocked, r.Plan[1].Status);
            Assert.Equal("not_enough_wood", r.Plan[1].Reason);
            Assert.Equal(24, r.Cost["wood"]);                                       // the whole line's price
            Assert.False(sim.Apply(l).Ok);
            Assert.Equal(0, sim.State.Walls.Count);                                 // no half wall
            Assert.Equal(12, sim.State.Pile["wood"]);
            sim.Apply(new DebugGive("wood", 12));
            var laid = sim.Apply(l);
            Assert.True(laid.Ok, laid.ToString());
            Assert.Equal(2, sim.State.Walls.Count);
            Assert.Equal(laid.Plan[0].To, laid.Plan[1].From);                       // the legs meet at the corner
            Assert.Equal(0, sim.State.Pile["wood"]);
            Assert.Equal("bad_shape", sim.Check(new PlaceWall(new List<Vec2> { new Vec2(-30, 0), new Vec2(-26, 4) }, "palisade")).Reason); // polyline legs are straight
        }

        [Fact]
        public void One_bad_piece_is_marked_with_its_reason_and_refuses_the_line()
        {
            var sim = G.New(); // fog on: only round the fire is lit
            foreach (var item in new[] { "wood", "stone" }) sim.Apply(new DebugGive(item, 500));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-8, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            var r = sim.Check(new PlaceWall(new Vec2(-5, 2), new Vec2(-45, 2), "palisade"));
            Assert.False(r.Ok);
            Assert.Equal(3, r.Plan.Count);
            Assert.Equal(WallPieceStatus.Ok, r.Plan[0].Status);
            Assert.Equal(WallPieceStatus.SkippedBuilding, r.Plan[1].Status);
            Assert.Equal(WallPieceStatus.Blocked, r.Plan[2].Status);         // runs out into the dark
            Assert.Equal(r.Reason, r.Plan[2].Reason);
            Assert.False(sim.Apply(new PlaceWall(new Vec2(-5, 2), new Vec2(-45, 2), "palisade")).Ok);
            Assert.Equal(0, sim.State.Walls.Count);
        }

        [Fact]
        public void A_wall_across_a_belt_lays_a_gate_over_it_and_the_belt_keeps_running()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 4), new Vec2(0, 4), new Vec2(0, 2) })).Ok); // wood into the fire
            var check = sim.Check(new PlaceWall(new Vec2(-4, 0), new Vec2(-4, 10), "palisade"));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(3, check.Plan.Count);
            Assert.All(check.Plan, p => Assert.Equal(WallPieceStatus.Ok, p.Status));
            var gate = check.Plan[1];
            Assert.True(gate.Gate);
            Assert.Equal(new Vec2(-4, 2.5f), gate.From);                     // 3 m centred on the belt at y 4
            Assert.Equal(new Vec2(-4, 5.5f), gate.To);
            Assert.Equal(5 + 10 + 9, check.Cost["wood"]);                   // 2.5 m and 4.5 m of palisade, one gate
            Assert.True(sim.Apply(new PlaceWall(new Vec2(-4, 0), new Vec2(-4, 10), "palisade")).Ok);
            Assert.Equal(3, sim.State.Walls.Count);
            var ev = G.Run(sim, 20 * 30);
            Assert.Contains(ev, e => e.Type == (int)EventType.PileAdded && e.Id == sim.hearthfireId); // wood still arrives

            // Ring 0 has the gate too (content 40d6dd3): the first wall a player draws across a belt gets one.
            var early = Rich(0);
            Assert.True(early.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-20, -10), new Vec2(-8, -10) })).Ok);
            var r0 = early.Check(new PlaceWall(new Vec2(-14, -14), new Vec2(-14, -6), "palisade"));
            Assert.True(r0.Ok, r0.ToString());
            Assert.Contains(r0.Plan, p => p.Gate);
        }

        [Fact]
        public void A_refused_line_still_answers_its_plan_with_the_reason_on_the_bad_stretch()
        {
            // Content with no gate kind at all (a build without one): the stretch over the belt is the blocked one, needs_gate.
            var gc = GameContent.Build(G.Content(), 3);
            foreach (var wk in gc.Tables.Walls) wk.BeltsCross = false;
            var sim = Hollowtide.Game.Sim.Create(G.Map(), gc, 1, new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("wood", 500));
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-20, -10), new Vec2(-8, -10) })).Ok);
            var r = sim.Check(new PlaceWall(new Vec2(-14, -14), new Vec2(-14, -6), "palisade"));
            Assert.False(r.Ok);
            Assert.Equal("needs_gate", r.Reason);
            Assert.Equal(new[] { WallPieceStatus.Ok, WallPieceStatus.Blocked, WallPieceStatus.Ok }, r.Plan.Select(p => p.Status));
            Assert.Equal("needs_gate", r.Plan[1].Reason);
            // A belt lying along the line: one blocked stretch, the whole line.
            var along = sim.Check(new PlaceWall(new Vec2(-19, -10), new Vec2(-10, -10), "palisade"));
            Assert.Equal("blocked", along.Reason);
            Assert.Single(along.Plan);
            Assert.Equal(WallPieceStatus.Blocked, along.Plan[0].Status);
        }

        [Fact]
        public void A_tower_may_touch_a_wall_or_fill_the_gap_a_wall_left_but_not_stand_on_one()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(-30, 8), new Vec2(-20, 8), "palisade")).Ok);
            var touching = sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-26, 9), 0));
            Assert.True(touching.Ok, touching.ToString());   // its south edge on the wall line
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-26, 8), 0)).Reason); // astride it

            // A wall drawn across a tower, then the tower comes down: a new one goes back into the gap.
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-26, 2), 0));
            Assert.True(sim.Apply(new PlaceWall(new Vec2(-30, 2), new Vec2(-20, 2), "palisade")).Ok);
            Assert.True(sim.Apply(new Remove(tower.Id)).Ok);
            var again = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-26, 2), 0));
            Assert.True(again.Ok, again.ToString());
        }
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
            var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            ((Newtonsoft.Json.Linq.JArray)j["mountains"]).Add(Newtonsoft.Json.Linq.JObject.Parse(@"{""id"": ""seal"", ""polygon"": [[-56,-15],[-45,-15],[-45,3],[-56,3]]}"));
            var nodes = (Newtonsoft.Json.Linq.JArray)j["nodes"];
            for (int i = nodes.Count - 1; i >= 0; i--) if ((string)nodes[i]["id"] == "coal_far") nodes.RemoveAt(i);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString()), G.Content(), 1, new SimOptions { MaxRing = 0 });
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
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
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
            var t = GameContent.Build(G.Content(), 3).Tables;
            var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "enemies.json")));
            float want = (float)j["ice_elemental"]["freezeAuraRadius"];
            Assert.Equal(want, t.Enemies[t.FindEnemy("ice_elemental")].FreezeAuraRadius);
        }

        [Fact]
        public void The_rift_mother_says_who_she_drops_and_her_wave_names_her()
        {
            var gc = GameContent.Build(G.Content(), 3);
            gc.Calendar.DaySeconds = 1f; gc.Calendar.DuskSeconds = 1f; gc.Calendar.NightSeconds = 30f;
            var sim = Hollowtide.Game.Sim.Create(G.Map(), gc, 1, new SimOptions { FireCannotGoOut = true });
            int mother = sim.Content.Tables.FindEnemy("rift_mother");
            var waves = new List<SimEvent>();
            var spawned = new List<SimEvent>();
            for (int t = 0; t < 20 * 120 && spawned.Count == 0; t++)
                foreach (var e in sim.Tick())
                {
                    if (e.Type == (int)EventType.WaveStarted) waves.Add(e);
                    if (e.Type == (int)EventType.EnemySpawned) spawned.Add(e);
                }
            Assert.Contains(waves, e => e.Kind == mother);                 // night 3: her rift's wave carries her kind
            Assert.Contains(waves, e => e.Kind == -1);                     // the others carry -1
            Assert.NotEmpty(spawned);
            Assert.Equal(sim.Content.Tables.FindEnemy("runner"), spawned[0].Kind);
            Assert.True(sim.State.Enemies.TryResolve(spawned[0].Other, out int ms) && sim.State.Enemies.Kind[ms] == mother, "Other is the mother");
        }

        [Fact]
        public void A_holy_tower_mends_out_loud_shots_say_where_they_land_and_the_heros_death_is_marked()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "wood", "stone", "silver" }) sim.Apply(new DebugGive(item, 300));
            var holy = sim.Apply(new PlaceBuilding("holy_tower", new Vec2(-26, 2), 0));
            Assert.True(holy.Ok, holy.ToString());
            var wall = sim.Apply(new PlaceWall(new Vec2(-30, 6), new Vec2(-24, 6), "palisade"));
            sim.World.Walls.TryResolve(wall.Id, out int ws);
            sim.World.Walls.items[ws].Hp = 50;
            var ev = G.Run(sim, 20 * 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.WallRepaired && e.Id == wall.Id && e.Other == holy.Id && e.Amount > 0);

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
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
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
        public void Ring_zero_night_one_spreads_its_wave_over_its_own_sixty_seconds_and_is_shown_at_dusk()
        {
            var gc = GameContent.Build(G.Content(), 0);
            Assert.Equal(30f, gc.Waves.SpawnOverSeconds);                                     // the ring 0 file value
            Assert.Equal(60f, gc.Waves.Nights.Find(n => n.Night == 1).SpawnOverSeconds);      // night 1's own
            var sim = Hollowtide.Game.Sim.Create(G.Map(), gc, 1, new SimOptions { FireCannotGoOut = true });
            var seen = new HashSet<int>();
            int at35 = -1;
            for (int t = 0; t < 20 * 400 && at35 < 0; t++)
            {
                sim.Tick();
                var en = sim.State.Enemies;
                for (int s = 0; s < en.High; s++) if (en.IsAlive(s)) seen.Add(en.IdOf(s));
                if (sim.State.Clock.Phase == Phase.Night && sim.State.Clock.SecondsLeftInPhase <= sim.Content.Calendar.NightSeconds - 35) at35 = seen.Count;
            }
            Assert.InRange(at35, 3, 7);                                                       // 35 s in: about half of the 8, not all of them

            // The full game's first map hides the rifts (outposts show them), but night 1 is shown at dusk all the same.
            var full = G.New();
            Assert.False(full.Map.RiftsAlwaysVisible);
            int previews = 0;
            for (int t = 0; t < 20 * 200 && full.State.Clock.Day == 1; t++)
                foreach (var e in full.Tick()) if (e.Type == (int)EventType.WavePreview) previews++;
            Assert.Equal(2, previews);                                                        // both rifts
            G.Run(full, 20 * 200);
            Assert.All(full.State.Rifts, r => Assert.False(r.Visible));                       // night 2 on: the outpost rule
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // docs/reviews/sim-rules-2026-11-04.md
    public class SimRulesReviewTests
    {
        static Hollowtide.Game.Sim Rich(Action<GameContent> tweak = null)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true }, tweak: tweak);
            foreach (var item in new[] { "wood", "stone" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        [Fact]
        public void Two_real_lumber_camps_merged_onto_one_belt_both_get_through()
        {
            // The real belt (1.5 m a second, 0.75 m between items) with drills at one wood a second, the old rate: since content 160e236 a
            // drill takes 2 s, which leaves gaps enough that even a blind merge passes; a second a wood is the load that proves the turn-taking.
            var sim = Rich(c => { c.Tables.Buildings[c.Tables.FindBuilding("lumber_camp")].SecondsPerItem = 1f; c.NodeSeconds["woods"] = 1f; });
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(9, 13), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(0.5f, 8.5f), 0));                      // east socket (2, 8.5)
            Assert.True(store.Ok, store.ToString());
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(9, 12), new Vec2(9, 8), new Vec2(2, 8) })).Ok);   // the trunk
            var side = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 5), new Vec2(5, 5), new Vec2(5, 8) })); // into its side
            Assert.True(side.Ok, side.ToString());
            G.Run(sim, 20 * 40);
            int before = sim.State.Pile["wood"];
            G.Run(sim, 20 * 60);
            int perMinute = sim.State.Pile["wood"] - before;
            Assert.True(perMinute >= 100, $"both camps get through: {perMinute} wood a minute, one camp alone is 60");
        }

        [Fact]
        public void A_rift_closed_in_the_middle_of_its_wave_sends_no_more_of_it()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySeconds = 1; c.Calendar.DuskSeconds = 1; c.Calendar.NightSeconds = 200; }, o: new SimOptions { FireCannotGoOut = true });
            G.Run(sim, 20 * 5);                                                       // the night's waves have started
            var west = sim.State.Rifts[0];
            int pendingBefore = sim.World.PendingSpawns;
            Assert.True(pendingBefore > 0);
            Assert.True(sim.World.Enemies.TryResolve(west.WardenId, out int ws));
            sim.World.Enemies.hp[ws] = 0;                                             // its warden falls: the rift closes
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
            var sim = Rich();
            int woods = G.NodeId(sim, "woods_n");
            Assert.True(sim.Check(new HeroGather(woods)).Ok);
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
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
            var sim = G.New(tweak: c => { c.Calendar.DaySeconds = 1; c.Calendar.DuskSeconds = 1; c.Calendar.NightSeconds = 300; }, o: new SimOptions { IgnoreFog = true, FireCannotGoOut = true });
            foreach (var item in new[] { "wood", "stone", "iron", "arrow" }) sim.Apply(new DebugGive(item, 500));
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
