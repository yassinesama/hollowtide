using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // Yassine's play of 4 Nov: three state fog, sight from what he owns, walk orders that never refuse, belt ends on the socket,
    // rock that blocks where it is, walls 0.5 m thick, and a belt router that goes round.
    public class Nov4Tests
    {
        [Fact]
        public void Fog_has_three_states_and_a_place_the_hero_left_goes_back_to_fog()
        {
            var sim = G.New();
            var far = new Vec2(0, 40);
            Assert.Equal(Fog.InSightNow, sim.State.FogAt(sim.State.Hearthfire.Pos));   // the fire sees round itself from tick 0
            Assert.Equal(Fog.NeverSeen, sim.State.FogAt(far));
            Assert.Equal(Fog.NeverSeen, sim.State.FogAt(new Vec2(0, 25)));             // no start reveal beyond the fire and the hero
            Assert.False(sim.State.Rifts[0].Known);

            Assert.True(sim.Apply(new HeroMove(far)).Ok);
            G.Run(sim, 20 * 12);
            Assert.Equal(Fog.InSightNow, sim.State.FogAt(far));
            int version = sim.State.Fog.Version;

            Assert.True(sim.Apply(new HeroMove(new Vec2(0, -3))).Ok);
            G.Run(sim, 20 * 12);
            Assert.Equal(Fog.SeenBefore, sim.State.FogAt(far));                        // seen before, out of sight now
            Assert.True(sim.State.Fog.Version > version);
            Assert.False(sim.State.InSight(far));
        }

        [Fact]
        public void A_building_sees_round_itself_while_it_stands_and_not_after()
        {
            var sim = G.New(tweak: gc => gc.Tables.Buildings[gc.Tables.FindBuilding("storehouse")].RevealRadius = 8);
            sim.Apply(new DebugGive("wood", 200));
            sim.Apply(new DebugGive("stone", 200));
            var spot = new Vec2(0.5f, 16.5f);
            var placed = sim.Apply(new PlaceBuilding("storehouse", spot, 0));
            Assert.True(placed.Ok, placed.ToString());
            G.Run(sim, Hollowtide.Game.Sim.SightEveryTicks + 1);
            var beyond = new Vec2(0.5f, 23.5f);                                           // only the storehouse sees this far north
            Assert.Equal(Fog.InSightNow, sim.State.FogAt(beyond));
            Assert.True(sim.Apply(new Remove(placed.Id)).Ok);
            G.Run(sim, Hollowtide.Game.Sim.SightEveryTicks + 1);
            Assert.Equal(Fog.SeenBefore, sim.State.FogAt(beyond));
        }

        [Fact]
        public void A_walk_into_rock_goes_to_the_closest_reachable_point_and_stops_there()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            var inRock = new Vec2(-52, 30);
            Assert.Equal(Grid.Mountain, sim.State.Grid.TerrainAt(inRock));
            var r = sim.Apply(new HeroMove(inRock));
            Assert.True(r.Ok, r.ToString());                                            // never refused
            Assert.True(sim.State.Hero.HasMoveTarget);
            var target = sim.State.Hero.MoveTarget;
            Assert.False(Grid.SolidTerrain(sim.State.Grid.TerrainAt(target), false));
            Assert.InRange(Vec2.Dist(target, inRock), 0.1f, 8f);                         // the foot of the ridge, on our side
            G.Run(sim, 20 * 20);
            Assert.InRange(Vec2.Dist(sim.State.Hero.Pos, target), 0f, 0.5f);
            Assert.NotEqual(HeroState.Walking, sim.State.Hero.State);
        }

        [Fact]
        public void A_reachable_click_is_the_target_itself()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            var open = new Vec2(-22, -22);                                                // open ground, no tree
            Assert.True(sim.Apply(new HeroMove(open)).Ok);
            Assert.Equal(open, sim.State.Hero.MoveTarget);
        }

        [Fact]
        public void Of_two_forks_side_by_side_a_belt_end_goes_to_the_nearest()
        {
            var w = TinyGame.MakeWorld();
            int a = w.AddSplitter(new Vec2(20, 10), 0);
            int b = w.AddSplitter(new Vec2(21, 10), 0);
            w.AddBelt(new List<Vec2> { new Vec2(21, 16), new Vec2(21, 10) });
            TinyGame.Run(w, 1);
            w.Splitters.TryResolve(b, out int bs);
            int piece = -1;
            for (int s = 0; s < w.BeltPieces.High; s++) if (w.BeltPieces.IsAlive(s)) piece = s;
            Assert.Equal(BeltNext.Splitter, w.BeltPieces.items[piece].NextType);
            Assert.Equal(bs, w.BeltPieces.items[piece].NextSlot);
            Assert.True(w.Splitters.TryResolve(a, out _));
        }

        [Fact]
        public void Nothing_caps_a_long_tower_range()
        {
            var t = TinyGame.MakeTables();
            t.Buildings[TinyGame.Tower].Range = 40;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 128, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(120, 32), 0, -1));
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(20, 32), 0, -1);
            w.Buildings.TryResolve(tower, out int ts);
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 10; i++) w.Insert(ref w.Buildings.items[ts], TinyGame.Bolt, ev);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(56, 32));                              // 36 m away
            int shots = 0;
            for (int i = 0; i < 5; i++) { ev.Clear(); w.Step(ev); foreach (var x in ev.Span.ToArray()) if (x.Type == CoreEvents.ShotFired) shots++; }
            Assert.True(shots > 0, "fires at 36 m");
        }

        [Fact]
        public void Two_towers_do_not_both_shoot_a_runner_one_arrow_already_kills()
        {
            var w = TinyGame.MakeWorld();
            var ev = new EventBuffer(4096);
            int t1 = w.AddBuilding(TinyGame.Tower, new Vec2(20, 30), 0, -1);
            int t2 = w.AddBuilding(TinyGame.Tower, new Vec2(20, 34), 0, -1);
            foreach (int t in new[] { t1, t2 })
            {
                w.Buildings.TryResolve(t, out int ts);
                for (int i = 0; i < 10; i++) w.Insert(ref w.Buildings.items[ts], TinyGame.Bolt, ev);
            }
            // Two runners with 2 hp each, well inside both towers' range; one bolt (10) kills either.
            int a = w.SpawnEnemy(TinyGame.Walker, new Vec2(25, 32));
            int b = w.SpawnEnemy(TinyGame.Walker, new Vec2(24, 32));
            foreach (int e in new[] { a, b }) { w.Enemies.TryResolve(e, out int es); w.Enemies.hp[es] = 2; }
            var targets = new List<int>();
            for (int i = 0; i < 3 && targets.Count < 2; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var x in ev.Span.ToArray()) if (x.Type == CoreEvents.ShotFired) targets.Add(x.Other);
            }
            Assert.Equal(2, targets.Count);
            Assert.Contains(a, targets);
            Assert.Contains(b, targets);                                                  // one arrow each, not two at the lead runner
        }

        [Fact]
        public void One_log_gives_ten_shots_when_the_feed_says_shots_per_item_ten()
        {
            var t = TinyGame.MakeTables();
            t.Buildings[TinyGame.Tower].FeedByItem[TinyGame.Ore] = new ShotKind { Projectile = 0, Damage = 1, ShotsPerSecond = 4, ProjectileSpeed = 30, ShotsPerItem = 10 };
            t.Enemies[TinyGame.Walker].Speed = 0.1f;                                         // it stays in range the whole time
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(60, 32), 0, -1));
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(20, 32), 0, -1);
            w.Buildings.TryResolve(tower, out int ts);
            var ev = new EventBuffer(4096);
            Assert.True(w.Insert(ref w.Buildings.items[ts], TinyGame.Ore, ev));
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(24, 32));
            w.Enemies.TryResolve(e, out int es);
            w.Enemies.hp[es] = 1000;
            int shots = 0;
            for (int i = 0; i < 20 * 6; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var x in ev.Span.ToArray()) if (x.Type == CoreEvents.ShotFired) shots++;
                if (shots == 1) Assert.Equal(0, w.Buildings.Items[ts].StockTotal);     // the log is opened at the first shot
            }
            Assert.Equal(10, shots);                                                         // ten from one log, then it is empty
            Assert.Equal(0, w.Buildings.Items[ts].Shots[TinyGame.Ore]);
        }

        [Fact]
        public void On_a_free_field_the_router_answers_one_L_not_stairs()
        {
            var w = TinyGame.MakeWorld();
            int store = w.AddBuilding(TinyGame.Store, new Vec2(20, 10), 0, -1);        // inputs on all sides
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 13), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 13), out int node);
            int mine = w.AddBuilding(TinyGame.Mine, new Vec2(10, 13), 0, node);        // east output at (11, 13): 10 m apart, 3 m off
            var path = w.RouteBelt(mine, store, out string reason);
            Assert.True(path != null, reason);
            Assert.InRange(path.Count, 2, 3);                                             // a straight line or one L, never stairs
            Assert.Equal(new Vec2(11, 13), path[0]);                                      // straight out of the east socket
        }

        static World TreeWorld()
        {
            var t = TinyGame.MakeTables();
            t.BlockingNodeKinds = new[] { 0 };
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(56, 56), 0, -1));
            return w;
        }

        [Fact]
        public void A_tree_blocks_its_cell_for_our_people_until_it_is_cut_down()
        {
            var w = TreeWorld();
            int tree = w.AddNode(0, TinyGame.Ore, new Vec2(21, 21), 1f, 50, 1f);
            w.AddWall(TinyGame.Fence, new Vec2(40, 40), new Vec2(42, 40));                  // any structure change stamps the trees
            int cell = w.Grid.CellOf(new Vec2(21, 21));
            Assert.True(w.Grid.tree[cell]);
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(15, 21), new Vec2(27, 21));        // straight through the tree
            for (int i = 0; i < 20 * 8; i++)
            {
                TinyGame.Run(w, 1);
                w.Units.TryResolve(u, out int us);
                Assert.NotEqual(cell, w.Grid.CellOf(new Vec2(w.Units.x[us], w.Units.y[us])));
            }
            w.Units.TryResolve(u, out int done);
            Assert.True(Vec2.Dist(new Vec2(w.Units.x[done], w.Units.y[done]), new Vec2(27, 21)) < 0.5f, "it went round");
            w.Nodes.TryResolve(tree, out int ns);
            w.Nodes.items[ns].Remaining = 0;                                                  // cut down
            TinyGame.Run(w, 20);
            Assert.False(w.Grid.tree[cell], "the stump is free ground");
        }

        [Fact]
        public void A_walker_goes_round_a_tree_and_a_camp_may_stand_among_trees()
        {
            var w = TreeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(31, 41), 1f, 50, 1f);
            w.AddNode(0, TinyGame.Ore, new Vec2(32.6f, 41), 1f, 50, 1f);                      // 1.6 m apart, a dense pair
            w.AddWall(TinyGame.Fence, new Vec2(4, 4), new Vec2(6, 4));
            Assert.Null(w.CheckBuilding(TinyGame.Mine, new Vec2(31, 41), out _));             // its footprint overlaps the other tree: allowed
            int cell = w.Grid.CellOf(new Vec2(31, 41));
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(31, 30));                           // the goal is straight north, behind the trees
            for (int i = 0; i < 20 * 10; i++)
            {
                TinyGame.Run(w, 1);
                if (!w.Enemies.TryResolve(e, out int es)) break;
                Assert.NotEqual(cell, w.Grid.CellOf(new Vec2(w.Enemies.x[es], w.Enemies.y[es])));
            }
        }

        [Fact]
        public void The_hero_keeps_shooting_while_he_walks()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            int runner = sim.Content.Tables.FindEnemy("runner");
            int id = sim.World.SpawnEnemy(runner, new Vec2(4, -12), -1);
            sim.World.Enemies.TryResolve(id, out int es);
            sim.World.Enemies.hp[es] = 10000;                                                // it stays alive the whole walk
            Assert.True(sim.Apply(new HeroMove(new Vec2(0, -24))).Ok);
            bool shotWalking = false;
            for (int i = 0; i < 20 * 4 && !shotWalking; i++)
            {
                foreach (var e in sim.Tick().ToArray())
                    if (e.Type == CoreEvents.ShotFired && e.Id == sim.State.Hero.Id && sim.State.Hero.State == HeroState.Walking) shotWalking = true;
            }
            Assert.True(shotWalking, "a shot fired while walking");
            Assert.True(sim.State.Hero.Shooting);
        }

        static Hollowtide.Game.Sim RichSim()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            foreach (var item in new[] { "wood", "stone", "iron" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        [Fact]
        public void The_hero_unloads_wood_into_an_arrow_tower_that_already_holds_some()
        {
            var sim = RichSim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, -6), 0));
            Assert.True(tower.Ok, tower.ToString());
            sim.World.Buildings.TryResolve(tower.Id, out int ts);
            var ev = new EventBuffer(64);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 3; i++) sim.World.Insert(ref sim.World.Buildings.items[ts], wood, ev);   // 30 arrows
            Assert.True(sim.Apply(new HeroLoad(sim.State.Hearthfire.Id, "wood")).Ok);
            G.Run(sim, 20 * 5);
            Assert.Equal(10, sim.State.Hero.StackCount);
            Assert.True(sim.Apply(new HeroUnload(tower.Id)).Ok);
            G.Run(sim, 20 * 6);
            Assert.Equal(100, sim.State.Arrows(sim.State.Buildings.Items[ts]));             // full: 7 of his logs fitted
            Assert.Equal(3, sim.State.Hero.StackCount);
        }

        [Fact]
        public void Round_a_wall_the_route_still_leaves_and_enters_its_sockets_square()
        {
            // shift-ui's case: an output facing east, a tower 9 m east, a palisade between them.
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 15), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 15), out int node);
            int mine = w.AddBuilding(TinyGame.Mine, new Vec2(10, 15), 0, node);            // east output (11, 15)
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(19, 15), 0, -1);            // west input (18, 15)
            w.AddWall(TinyGame.Fence, new Vec2(15, 12), new Vec2(15, 18));
            var drag = w.RouteBeltPoints(new Vec2(11, 15), new Vec2(18, 15), out _);
            Assert.Equal(new Vec2(18, 15), drag[drag.Count - 1]);                           // the drag ends on the socket it was dropped on
            foreach (var path in new[] { drag, w.RouteBelt(mine, tower, out _) })
            {
                Assert.NotNull(path);
                Assert.Equal(new Vec2(11, 15), path[0]);
                Assert.True(path[1].y == 15 && path[1].x > 11, "leaves the east socket going east: " + string.Join(" ", path));
                // Into whichever side it picked (the drag asked for the west one), square to that side.
                var last = path[path.Count - 1];
                var prev = path[path.Count - 2];
                bool eastOrWest = System.Math.Abs(System.Math.Abs(last.x - 19) - 1) < 0.01f;
                Assert.True(eastOrWest ? prev.y == last.y : prev.x == last.x, "enters square: " + string.Join(" ", path));
                Assert.Null(w.CheckBelt(path, out _));
            }
        }

        [Fact]
        public void The_admin_wave_size_scales_every_night_and_the_live_rates()
        {
            var sim = G.New();
            var one = new List<WaveEntry>();
            sim.WaveFor(3, one, out _, out _);
            int before = one.Sum(e => e.Count);
            Assert.True(sim.Apply(new DebugWaveMultiplier(2f)).Ok);
            Assert.Equal(2f, sim.State.WaveMultiplier);
            var two = new List<WaveEntry>();
            sim.WaveFor(3, two, out _, out _);
            Assert.InRange(two.Sum(e => e.Count), before * 2 - two.Count, before * 2 + two.Count);
            Assert.Equal("bad_shape", sim.Apply(new DebugWaveMultiplier(-1f)).Reason);
        }

        static string TileSet(Hollowtide.Game.Sim sim) =>
            string.Join(" ", sim.State.BeltTiles.Select(t => $"{t.Pos}:{t.FromSide}>{t.ToSide}{(t.OpenEnd ? "e" : "")}{(t.SideJoin ? "j" : "")}").OrderBy(x => x));

        static readonly (Vec2 at, int side)[] LPieces =
            { (new Vec2(-6, -6), 1), (new Vec2(-5, -6), 1), (new Vec2(-4, -6), 1), (new Vec2(-3, -6), 0), (new Vec2(-3, -5), 0), (new Vec2(-3, -4), 0) };

        [Fact]
        public void Two_towers_side_by_side_touch_and_leave_no_gap_between_them()
        {
            var w = TinyGame.MakeWorld();
            Assert.Null(w.CheckBuilding(TinyGame.Tower, new Vec2(30, 20), out _));
            w.AddBuilding(TinyGame.Tower, new Vec2(30, 20), 0, -1);                         // 29 to 31
            Assert.Null(w.CheckBuilding(TinyGame.Tower, new Vec2(32, 20), out _));         // 31 to 33: touching is allowed
            w.AddBuilding(TinyGame.Tower, new Vec2(32, 20), 0, -1);
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(31, 10));                         // the goal (32, 32) is straight north, over the seam
            for (int i = 0; i < 20 * 10; i++)
            {
                TinyGame.Run(w, 1);
                if (!w.Enemies.TryResolve(e, out int es)) break;
                float x = w.Enemies.x[es], y = w.Enemies.y[es];
                Assert.False(y > 19.2f && y < 20.8f && x > 29.2f && x < 32.8f, $"slipped between the towers at ({x:0.0}, {y:0.0})");
            }
        }

        [Fact]
        public void A_combiner_given_a_pair_it_has_no_recipe_for_stalls_with_no_recipe()
        {
            var t = TinyGame.MakeTables();
            int gem = t.Items.Add("gem");
            t.Buildings.Add(new BuildingKind
            {
                Name = "combiner", Role = BuildingRole.Refiner, Hp = 100, Size = 2, InSides = Sides.North | Sides.South | Sides.West, OutSides = Sides.East,
                InputCap = 10, OutputCap = 10,
                Recipes = new[]
                {
                    new Recipe { In = new[] { TinyGame.Ore, TinyGame.Bolt }, InCount = new[] { 1, 1 }, Out = new[] { gem }, OutCount = new[] { 1 }, Seconds = 0.5f },
                    new Recipe { In = new[] { TinyGame.Bolt, gem }, InCount = new[] { 1, 1 }, Out = new[] { TinyGame.Ore }, OutCount = new[] { 1 }, Seconds = 0.5f },
                },
            });
            int combiner = t.Buildings.Count - 1;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(56, 56), 0, -1));
            int id = w.AddBuilding(combiner, new Vec2(20, 20), 0, -1);
            w.Buildings.TryResolve(id, out int s);
            var ev = new EventBuffer(64);
            Assert.True(w.Insert(ref w.Buildings.items[s], TinyGame.Ore, ev));
            TinyGame.Run(w, 2);
            Assert.Equal(StallReason.NoInput, w.Buildings.Items[s].Stall);                  // ore alone: waiting for its partner
            Assert.True(w.Insert(ref w.Buildings.items[s], gem, ev));
            TinyGame.Run(w, 2);
            Assert.Equal(StallReason.NoRecipe, w.Buildings.Items[s].Stall);                 // ore and gem: no recipe takes that pair
            Assert.True(w.Insert(ref w.Buildings.items[s], TinyGame.Bolt, ev));
            TinyGame.Run(w, 2);
            Assert.NotEqual(StallReason.NoRecipe, w.Buildings.Items[s].Stall);              // a bolt makes a pair work again
        }

        static readonly Vec2[] ForkPoints =
        {
            new Vec2(-8, 10), new Vec2(-8, 9), new Vec2(-8, 8), new Vec2(-8, 7), new Vec2(-8, 6),
            new Vec2(-7, 6), new Vec2(-6, 6), new Vec2(-5, 6), new Vec2(-4, 6),
        };

        public static IEnumerable<object[]> ForkCases() => ForkPoints.Select(p => new object[] { p.x, p.y });

        /// <summary>A drill at (-8, 11) giving south, an L belt (-8, 10) down to (-8, 6) and east into an arrow tower's west socket (-4, 6).</summary>
        static (Hollowtide.Game.Sim sim, int tower) LBelt()
        {
            var sim = RichSim();
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-3, 6), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 6), new Vec2(-4, 6) })).Ok);
            return (sim, tower.Id);
        }

        /// <summary>
        /// A merge at (20.5, 20.5) (1 m, in on north, east and west, out on south) into a store at (20, 8). Mines on ore, bolt and gem
        /// make one item every secondsPerItem[i] (0 leaves that input out). The belt carries at most 4 items a second (2 m/s, 0.5 m apart).
        /// </summary>
        static (World w, int[] items) MergeWorld(float[] secondsPerItem)
        {
            var t = TinyGame.MakeTables();
            int gem = t.Items.Add("gem");
            t.Buildings[TinyGame.Mine].SecondsPerItem = 1f;
            int merge = t.Buildings.Count;
            t.Buildings.Add(new BuildingKind { Name = "merge", Role = BuildingRole.Merge, Hp = 60, Size = 1, InSides = Sides.North | Sides.East | Sides.West, OutSides = Sides.South });
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(56, 56), 0, -1));
            int m = w.AddBuilding(merge, new Vec2(20.5f, 20.5f), 0, -1);
            int store = w.AddBuilding(TinyGame.Store, new Vec2(20, 8), 0, -1);
            var outPath = w.RouteBelt(m, store, out string why);
            Assert.True(outPath != null, why);
            w.AddBelt(outPath);
            var items = new[] { TinyGame.Ore, TinyGame.Bolt, gem };
            var spots = new[] { new Vec2(6, 20), new Vec2(20, 34), new Vec2(36, 22) };
            for (int i = 0; i < 3; i++)
            {
                if (secondsPerItem[i] <= 0) continue;
                // Each mine kind gets its own rate: a copy of the mine row per input.
                var mk = new BuildingKind { Name = "mine" + i, Role = BuildingRole.Extractor, Hp = 100, Size = 2, SecondsPerItem = secondsPerItem[i], OutSides = Sides.East };
                int kind = w.Tables.Buildings.Count;
                w.Tables.Buildings.Add(mk);
                w.AddNode(0, items[i], spots[i], 2f, 100000, 1f);
                w.CheckBuilding(kind, spots[i], out int node);
                int mine = w.AddBuilding(kind, spots[i], 0, node);
                var path = w.RouteBelt(mine, m, out why);
                Assert.True(path != null, $"input {i}: {why}");
                w.AddBelt(path);
            }
            return (w, items);
        }

        static int[] CountOverAMinute(World w, int[] items)
        {
            TinyGame.Run(w, 20 * 45);                                                       // fill the belts first (the longest is 56 m, 28 s)
            var before = items.Select(i => w.Pile[i]).ToArray();
            TinyGame.Run(w, 20 * 60);
            return items.Select((it, i) => w.Pile[it] - before[i]).ToArray();
        }

        [Fact]
        public void A_merge_with_three_full_inputs_gives_each_a_third_of_the_output()
        {
            var (w, items) = MergeWorld(new[] { 0.1f, 0.1f, 0.1f });
            var got = CountOverAMinute(w, items);
            int total = got.Sum();
            Assert.InRange(total, 225, 241);                                                // the output belt runs full: 4 a second
            Assert.True(got.All(n => Math.Abs(n - total / 3) <= 1), "a third each, to one item: " + string.Join(",", got));

            // Nothing vanishes: everything mined is in the pile, on a belt, or waiting in a mine.
            int mined = 0;
            for (int s = 0; s < w.Nodes.High; s++) if (w.Nodes.IsAlive(s) && w.Nodes.Items[s].Kind >= 0) mined += (int)Math.Round(w.Nodes.Items[s].Initial - w.Nodes.Items[s].Remaining);
            int inMines = 0;
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s)) inMines += w.Buildings.Items[s].OutTotal + w.Buildings.Items[s].StockTotal;
            int pile = items.Sum(i => w.Pile[i]);
            Assert.Equal(mined, pile + w.BeltItems.Count + inMines);

            // The same again gives the same counts.
            var (w2, items2) = MergeWorld(new[] { 0.1f, 0.1f, 0.1f });
            Assert.Equal(got, CountOverAMinute(w2, items2));
        }

        [Fact]
        public void A_merge_with_one_input_at_a_third_of_the_belt_passes_everything()
        {
            var (w, items) = MergeWorld(new[] { 0.75f, 0f, 0f });                            // 1.33 a second, a third of the belt
            var got = CountOverAMinute(w, items);
            Assert.InRange(got[0], 78, 82);                                                  // 80 a minute in, 80 out: no slowing
        }

        [Fact]
        public void A_merge_with_two_inputs_at_two_thirds_saturates_and_shares_half_each()
        {
            var (w, items) = MergeWorld(new[] { 0.375f, 0.375f, 0f });                        // 2.67 a second each, 5.33 in all
            var got = CountOverAMinute(w, items);
            Assert.InRange(got[0] + got[1], 225, 241);                                       // the output belt is full
            Assert.InRange(got[0] - got[1], -1, 1);                                          // half each, both backing up
        }

        [Fact]
        public void A_bare_tree_grows_back_blocks_again_and_nothing_grows_in_winter()
        {
            var sim = G.New();
            int woods = G.NodeId(sim, "woods_n");
            sim.World.Nodes.TryResolve(woods, out int ns);
            ref var n = ref sim.World.Nodes.items[ns];
            Assert.True(n.RegrowPerSecond > 0, "woods regrow (nodes.json)");
            n.Remaining = 0;
            G.Run(sim, 20 * 2);
            int cell = sim.World.Grid.CellOf(n.Pos);
            Assert.False(sim.World.Grid.tree[cell], "a bare stump is free ground");
            var ev = G.Run(sim, (int)(20 * (1.5f / n.RegrowPerSecond)));
            Assert.Contains(ev, e => e.Type == (int)EventType.NodeRegrown && e.Id == woods);
            G.Run(sim, 20 * 2);
            Assert.True(sim.World.Grid.tree[cell], "grown back, it blocks again");
            sim.World.RegrowMultiplier = 0;                                                  // what a winter with regrowMultiplier 0 sets
            float before = sim.World.Nodes.Items[ns].Remaining;
            G.Run(sim, 20 * 30);
            Assert.Equal(before, sim.World.Nodes.Items[ns].Remaining);
        }

        [Fact]
        public void A_camp_needs_a_tree_in_its_circle_and_check_counts_them()
        {
            var sim = RichSim();
            var ok = sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            Assert.True(ok.Ok, ok.ToString());
            Assert.True(ok.InReach >= 2, $"{ok.InReach} trees in reach");
            var none = sim.Check(new PlaceBuilding("lumber_camp", new Vec2(4, 0), 0));            // the nearest node is 9.8 m away
            Assert.Equal("no_node", none.Reason);
            Assert.Equal(0, none.InReach);
        }

        [Fact]
        public void A_wound_up_swing_is_announced_and_lands_when_the_wind_up_ends()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].WindupSeconds = 0.5f;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            int goal = w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1);
            w.SetGoal(goal);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(30.5f, 32));                              // right at the goal
            var ev = new EventBuffer(4096);
            int windupTick = -1, hitTick = -1;
            for (int i = 0; i < 40 && hitTick < 0; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var x in ev.Span.ToArray())
                {
                    if (x.Type == CoreEvents.AttackWindup && windupTick < 0) { windupTick = w.Tick; Assert.Equal(10, x.Other); }
                    if (x.Type == CoreEvents.BuildingDamaged || (x.Type == CoreEvents.Hit && x.Id == goal)) hitTick = w.Tick;
                }
                w.Buildings.TryResolve(goal, out int gs);
                if (hitTick < 0 && w.Buildings.Items[gs].Hp < w.Buildings.Items[gs].MaxHp) hitTick = w.Tick;
            }
            Assert.True(windupTick >= 0, "the swing was announced");
            Assert.InRange(hitTick - windupTick, 9, 11);                                     // half a second later
        }

        [Fact]
        public void Stone_tips_double_a_wood_arrow_and_stone_alone_shoots_nothing()
        {
            var sim = RichSim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-27, 9), 0));
            Assert.True(tower.Ok, tower.ToString());
            sim.World.Buildings.TryResolve(tower.Id, out int ts);
            var ev = new EventBuffer(64);
            int wood = sim.State.ItemIndex("wood"), stone = sim.State.ItemIndex("stone");
            Assert.True(sim.World.Insert(ref sim.World.Buildings.items[ts], stone, ev));
            Assert.Equal(10, sim.State.Tips(sim.State.Buildings.Items[ts]));
            Assert.Equal(-1, World.BestAmmo(sim.World.Buildings.Items[ts], sim.Content.Tables.Buildings[sim.World.Buildings.Items[ts].Kind])); // tips alone: no shot
            Assert.True(sim.World.Insert(ref sim.World.Buildings.items[ts], wood, ev));
            Assert.Equal(10, sim.State.Arrows(sim.State.Buildings.Items[ts]));
            var k = sim.Content.Tables.Buildings[sim.World.Buildings.Items[ts].Kind];
            Assert.Equal(k.FeedByItem[wood].Damage * 2, k.TippedShot.Damage);
            // A runner in range: each shot spends an arrow and a tip, and flies as the stone arrow.
            int runner = sim.Content.Tables.FindEnemy("runner");
            int id = sim.World.SpawnEnemy(runner, new Vec2(-27, 3), -1);
            sim.World.Enemies.TryResolve(id, out int es);
            sim.World.Enemies.hp[es] = 10000;
            var shots = new List<SimEvent>();
            for (int i = 0; i < 20 * 3; i++) foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.ShotFired && e.Id == tower.Id) shots.Add(e);
            Assert.NotEmpty(shots);
            Assert.All(shots, e => Assert.Equal(k.TippedShot.Projectile, e.Kind));
            Assert.Equal(10 - shots.Count, sim.State.Arrows(sim.State.Buildings.Items[ts]));
            Assert.Equal(10 - shots.Count, sim.State.Tips(sim.State.Buildings.Items[ts]));
        }

        [Fact]
        public void The_stone_upgrade_doubles_hit_points_once_and_wants_stone()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("wood", 100));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-27, 9), 0));
            Assert.True(tower.Ok, tower.ToString());
            int stone = sim.State.Pile["stone"];
            sim.Apply(new DebugGive("stone", -stone));
            Assert.Equal("no_stone", sim.Check(new UpgradeBuilding(tower.Id)).Reason);
            sim.Apply(new DebugGive("stone", 100));
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            float maxHp = sim.State.Buildings.Items[ts].MaxHp;
            sim.World.Buildings.items[ts].Hp = maxHp - 50;
            var up = sim.Apply(new UpgradeBuilding(tower.Id));
            Assert.True(up.Ok, up.ToString());
            Assert.Equal(1, sim.State.Buildings.Items[ts].Material);
            Assert.Equal(maxHp * 2, sim.State.Buildings.Items[ts].MaxHp);
            Assert.Equal(maxHp * 2 - 50, sim.State.Buildings.Items[ts].Hp);                 // healed by the difference
            Assert.Equal("already_stone", sim.Check(new UpgradeBuilding(tower.Id)).Reason);
            Assert.Equal(Reasons.UnknownKind, sim.Check(new UpgradeBuilding(sim.State.Hearthfire.Id)).Reason);
        }

        [Fact]
        public void A_mine_on_rock_works_at_its_kinds_own_slower_rate()
        {
            var sim = RichSim();
            Hollowtide.Core.Node rock = default;
            for (int s2 = 0; s2 < sim.World.Nodes.High; s2++)
                if (sim.World.Nodes.IsAlive(s2) && sim.World.Nodes.Items[s2].Kind >= 0 && sim.State.NodeKindName(sim.World.Nodes.Items[s2].Kind) == "quarry") { rock = sim.World.Nodes.Items[s2]; break; }
            Assert.True(rock.SecondsPerItem > 0, "quarry has its own rate in nodes.json");
            sim.World.Nodes.TryResolve(G.NodeId(sim, "woods_n"), out int ws);
            Hollowtide.Core.Node tree = sim.World.Nodes.Items[ws];
            Assert.True(rock.SecondsPerItem > tree.SecondsPerItem, "a mine is slower than a camp");
        }

        [Fact]
        public void A_mine_wants_rock_and_a_lumber_camp_wants_trees()
        {
            var sim = RichSim();
            Assert.Equal("no_node", sim.Check(new PlaceBuilding("mine", new Vec2(0, 8), 0)).Reason);     // trees near, no rock in reach
            Assert.True(sim.Check(new PlaceBuilding("lumber_camp", new Vec2(0, 8), 0)).Ok);
            var mine = sim.Check(new PlaceBuilding("mine", new Vec2(-3, -17), 0));                   // the iron seam
            Assert.True(mine.Ok, mine.ToString());
            // shift-ui's case: 9 m west of the fire the west quarry (centre 7.3 m away, 2.5 m across) reaches into the 6 m ring.
            var west = sim.Check(new PlaceBuilding("mine", new Vec2(-9, 0), 0));
            Assert.True(west.Ok, west.ToString());
            Assert.True(west.InReach >= 1);
            Assert.Contains("lumber_camp", sim.State.LoadedBuildings);
            Assert.Contains("mine", sim.State.LoadedBuildings);
            Assert.DoesNotContain("drill", sim.State.LoadedBuildings);
        }

        [Fact]
        public void A_tower_placed_reinforced_equals_one_placed_then_upgraded()
        {
            (float hp, float max, byte material, int wood, int stone) Build(bool reinforced)
            {
                var sim = G.New(o: new SimOptions { IgnoreFog = true });
                sim.Apply(new DebugGive("wood", 100)); sim.Apply(new DebugGive("stone", 100));
                var r = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-27, 9), 0) { Material = (byte)(reinforced ? 1 : 0) });
                Assert.True(r.Ok, r.ToString());
                if (!reinforced) Assert.True(sim.Apply(new UpgradeBuilding(r.Id)).Ok);
                sim.State.Buildings.TryResolve(r.Id, out int s2);
                var b = sim.State.Buildings.Items[s2];
                return (b.Hp, b.MaxHp, b.Material, sim.State.Pile["wood"], sim.State.Pile["stone"]);
            }
            Assert.Equal(Build(false), Build(true));
            var poor = G.New(o: new SimOptions { IgnoreFog = true });
            int st = poor.State.Pile["stone"];
            poor.Apply(new DebugGive("stone", -st));
            Assert.Equal("no_stone", poor.Check(new PlaceBuilding("arrow_tower", new Vec2(-27, 9), 0) { Material = 1 }).Reason);
        }

        [Fact]
        public void A_camp_without_a_belt_holds_one_item_and_its_belt_later_carries_one_every_three_metres()
        {
            var sim = RichSim();
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0));
            Assert.True(camp.Ok, camp.ToString());
            G.Run(sim, 20 * 60);                                                             // a minute with no belt
            sim.State.Buildings.TryResolve(camp.Id, out int cs);
            Assert.True(sim.State.Buildings.Items[cs].OutTotal <= 1, $"it waits with one item, not {sim.State.Buildings.Items[cs].OutTotal}");
            var road = sim.RouteBelt(camp.Id, sim.State.Hearthfire.Id);
            Assert.True(road.Ok, road.Reason);
            Assert.True(sim.Apply(new PlaceBelt(road.Points.ToList())).Ok);
            bool queued = false;
            var arrivals = new List<int>();
            int wood = sim.State.ItemIndex("wood");
            for (int t = 0; t < 20 * 40; t++)
            {
                foreach (var e in sim.Tick().ToArray())
                    if (e.Type == (int)EventType.PileAdded && e.Kind == wood && e.Id == sim.State.Hearthfire.Id) arrivals.Add(sim.State.Clock.Tick);
                for (int p = 0; p < sim.World.BeltPieces.High; p++)
                    if (sim.World.BeltPieces.IsAlive(p) && sim.World.BeltPieces.Items[p].NextType == BeltNext.Building && sim.World.BeltPieces.Items[p].Stopped) queued = true;
            }
            Assert.True(arrivals.Count >= 10, $"{arrivals.Count} arrived");
            for (int i = 1; i < arrivals.Count; i++)
                Assert.True(arrivals[i] - arrivals[i - 1] >= 38, $"two arrivals {arrivals[i] - arrivals[i - 1]} ticks apart: one every 2 s (3 m of belt), no burst");
            Assert.False(queued, "the fire takes items as fast as the belt brings them");
        }

        static int TowerArrowsAfter(Hollowtide.Game.Sim sim, int tower, int ticks) { G.Run(sim, ticks); sim.State.Buildings.TryResolve(tower, out int ts); return sim.State.Arrows(sim.State.Buildings.Items[ts]); }

        /// <summary>A lumber camp at (-8, 11) giving south, an L belt down to (-8, 6) and east into an arrow tower's west socket (-4, 6).</summary>
        static (Hollowtide.Game.Sim sim, int tower) CampToTower()
        {
            var sim = RichSim();
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-3, 6), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 6), new Vec2(-4, 6) })).Ok);
            return (sim, tower.Id);
        }

        [Fact]
        public void An_old_crossing_keeps_each_belt_on_its_own_road()
        {
            // Laid without checks, as a layout from before belt_crossing: two belts through the same point (-30, 4).
            var w = TinyGame.MakeWorld();
            w.AddBelt(new List<Vec2> { new Vec2(10, 20), new Vec2(15, 20) });
            w.AddBelt(new List<Vec2> { new Vec2(15, 20), new Vec2(20, 20) });                 // west to east, a joint at (15, 20)
            w.AddBelt(new List<Vec2> { new Vec2(15, 25), new Vec2(15, 20) });
            w.AddBelt(new List<Vec2> { new Vec2(15, 20), new Vec2(15, 15) });                 // north to south through the same point
            TinyGame.Run(w, 1);
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var piece = w.BeltPieces.Items[p];
                if (!piece.To.Equals(new Vec2(15, 20))) continue;
                var next = w.BeltPieces.Items[piece.NextSlot];
                var d1 = piece.To - piece.From; var d2 = next.To - next.From;
                Assert.True(d1.x * d2.x + d1.y * d2.y > 0, "each belt carries straight on");
            }
        }

        [Fact]
        public void A_command_log_written_line_by_line_replays_to_the_same_game()
        {
            var cmds = new List<(int, Command)>
            {
                (0, new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)),
                (20, new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 4) })),
                (40, new PlaceSplitter(new Vec2(-8, 6), 0)),
                (60, new PlaceBuilding("arrow_tower", new Vec2(-27, 9), 0) { Material = 1 }),
                (80, new HeroMove(new Vec2(4, 4))),
                (100, new PlaceBeltPiece(new Vec2(-8, 4), 1)),
            };
            var lines = new List<string> { CommandLog.Header(3, "first.json", 0) };
            foreach (var (t, c) in cmds) lines.Add(CommandLog.Line(t, c));
            var log = CommandLog.Read(lines);
            Assert.Empty(log.Problems);
            Assert.Equal(3ul, log.Seed);
            Assert.Equal(0, log.Ring);
            Assert.Equal(cmds.Count, log.Commands.Count);
            for (int i = 0; i < cmds.Count; i++) Assert.Equal(cmds[i].Item2.ToString(), log.Commands[i].cmd.ToString());
            Assert.Equal(1, ((PlaceBuilding)log.Commands[3].cmd).Material);
            Assert.Contains("unknown command", CommandLog.Read(new[] { "{\"tick\": 1, \"cmd\": \"Teleport\", \"args\": {}}" }).Problems[0]);
        }

        [Fact]
        public void The_catalogs_sockets_match_the_placed_buildings_and_what_check_links()
        {
            var sim = RichSim();
            var c = sim.Content;
            Assert.Empty(c.Sockets("splitter", 0));
            Assert.Equal(new[] { (0, true), (1, true), (3, true), (2, false) }, c.Sockets("belt_merge", 0));   // in north, east, west; out south
            Assert.Equal(new[] { (0, true), (1, true), (2, true), (3, false) }, c.Sockets("belt_merge", 90));  // turned: out west
            var at = new Vec2(-28, 3);
            foreach (var kind in new[] { "arrow_tower", "belt_merge", "storehouse", "forge", "fletcher", "combiner" })
            {
                if (c.Tables.FindBuilding(kind) < 0) continue;
                foreach (int rot in new[] { 0, 90, 180, 270 })
                {
                    var s2 = RichSim();
                    var b = s2.Apply(new PlaceBuilding(kind, at, rot));
                    if (!b.Ok) continue;                                                       // a kind that cannot stand there: nothing to compare
                    var placed = s2.Sockets(b.Id).Select(x => (x.Side, x.In)).ToList();
                    Assert.Equal(c.Sockets(kind, rot).ToList(), placed);
                    // A belt ending on each input socket is linked. (One aimed at an output is refused, or moved onto an input within 1 m.)
                    s2.State.Buildings.TryResolve(b.Id, out int bs);
                    var centre = s2.State.Buildings.Items[bs].Pos;
                    foreach (var so in s2.Sockets(b.Id))
                    {
                        var away = so.Pos + (so.Pos - centre).Normalized * 3f;
                        var r = s2.Check(new PlaceBelt(new List<Vec2> { away, so.Pos }));
                        if (so.In) Assert.True(r.Ok, $"{kind} rot {rot} side {so.Side}: {r}");
                    }
                }
            }
        }

        /// <summary>Puts items straight on the hero's back, one column each.</summary>
        static void Carry(Hollowtide.Game.Sim sim, string first, int a, string second, int b)
        {
            sim.slotItem[0] = sim.State.ItemIndex(first); sim.slotCount[0] = a;
            sim.slotItem[1] = second == null ? -1 : sim.State.ItemIndex(second); sim.slotCount[1] = b;
            G.Run(sim, 1);
        }

        [Fact]
        public void Coal_on_his_back_never_blocks_the_stone_a_tower_can_take()
        {
            var sim = RichSim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, -6), 0));
            Assert.True(tower.Ok, tower.ToString());
            Carry(sim, "coal", 5, "stone", 4);
            var give = sim.Apply(new HeroUnload(tower.Id));
            Assert.True(give.Ok, give.ToString());
            G.Run(sim, 20 * 6);
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            Assert.Equal(40, sim.State.Tips(sim.State.Buildings.Items[ts]));                 // all the stone, as tips
            Assert.Equal(5, sim.slotCount[0]);                                                // the coal stays on his back
            Assert.Equal(sim.State.ItemIndex("coal"), sim.slotItem[0]);
            Assert.Equal(0, sim.slotCount[1]);
        }

        [Fact]
        public void At_an_arrow_tower_he_hands_over_wood_first_then_stone()
        {
            var sim = RichSim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, -6), 0));
            Carry(sim, "stone", 3, "wood", 3);                                                // stone in the first column: order must not follow the columns
            Assert.True(sim.Apply(new HeroUnload(tower.Id)).Ok);
            var given = G.Run(sim, 20 * 6).Where(e => e.Type == (int)EventType.HeroUnloaded).Select(e => sim.State.ItemName(e.Kind)).ToList();
            Assert.Equal(new[] { "wood", "wood", "wood", "stone", "stone", "stone" }, given);
        }

        [Fact]
        public void Only_coal_at_an_arrow_tower_is_refused()
        {
            var sim = RichSim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, -6), 0));
            Carry(sim, "coal", 5, null, 0);
            Assert.Equal(Reasons.WrongItem, sim.Check(new HeroUnload(tower.Id)).Reason);
        }

        [Fact]
        public void The_fire_and_a_storehouse_take_both_columns_and_a_wall_only_its_own_material()
        {
            var sim = RichSim();
            Carry(sim, "coal", 2, "stone", 2);
            Assert.True(sim.Apply(new HeroUnload(sim.State.Hearthfire.Id)).Ok);
            G.Run(sim, 20 * 6);
            Assert.Equal(0, sim.slotCount[0] + sim.slotCount[1]);
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-14.5f, -1.5f), 0));
            Assert.True(store.Ok, store.ToString());
            Carry(sim, "coal", 2, "stone", 2);
            Assert.True(sim.Apply(new HeroUnload(store.Id)).Ok);
            G.Run(sim, 20 * 6);
            Assert.Equal(0, sim.slotCount[0] + sim.slotCount[1]);
            var wall = sim.Apply(new PlaceWall(new Vec2(6, -6), new Vec2(12, -6), "palisade"));
            Assert.True(wall.Ok, wall.ToString());
            sim.World.Walls.TryResolve(wall.Id, out int ws);
            sim.World.Walls.items[ws].Hp = sim.World.Walls.Items[ws].MaxHp / 2;
            Carry(sim, "coal", 3, "wood", 10);
            Assert.True(sim.Apply(new HeroUnload(wall.Id)).Ok);
            G.Run(sim, 20 * 8);
            Assert.Equal(sim.World.Walls.Items[ws].MaxHp, sim.World.Walls.Items[ws].Hp);     // mended
            Assert.Equal(3, sim.slotCount[0]);                                                // the coal stayed
            Carry(sim, "coal", 3, null, 0);
            sim.World.Walls.items[ws].Hp = sim.World.Walls.Items[ws].MaxHp / 2;
            Assert.Equal(Reasons.WrongItem, sim.Check(new HeroUnload(wall.Id)).Reason);
        }

        [Fact]
        public void He_holds_his_fire_while_gathering_and_shoots_again_when_it_ends()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true }, tweak: c => c.Tables.Enemies[c.Tables.FindEnemy("runner")].Speed = 0.01f);
            sim.Apply(new DebugHeroGodMode(true));
            Assert.True(sim.Apply(new HeroGather(G.NodeId(sim, "woods_n"))).Ok);
            for (int i = 0; i < 20 * 10 && sim.State.Hero.State != HeroState.Gathering; i++) sim.Tick();
            Assert.Equal(HeroState.Gathering, sim.State.Hero.State);
            int id = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), sim.State.Hero.Pos + new Vec2(4, 0), -1);
            sim.World.Enemies.TryResolve(id, out int es);
            sim.World.Enemies.hp[es] = 100000;
            int hero = sim.State.Hero.Id, during = 0, ticks = 0;
            while (sim.State.Hero.State == HeroState.Gathering && ticks++ < 20 * 20)
            {
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.ShotFired && e.Id == hero) during++;
                if (sim.State.Hero.State == HeroState.Gathering) Assert.False(sim.State.Hero.Shooting);
            }
            Assert.Equal(0, during);                                                         // not one shot with his hands busy
            Assert.NotEqual(HeroState.Gathering, sim.State.Hero.State);                      // his back is full: the gather ended
            int after = G.Run(sim, 20 * 3).Count(e => e.Type == CoreEvents.ShotFired && e.Id == hero);
            Assert.True(after > 0, "the bow resumes");
        }

        /// <summary>Yassine's five towers and forks of 5 Nov (run 125507, first map), towers first, then the forks in his order.</summary>
        static (Hollowtide.Game.Sim sim, List<int> towers, List<int> forks) ForkColumnOfThatRun()
        {
            var sim = RichSim();
            var towers = new List<int>();
            foreach (var y in new[] { 6, 4, 2, 0, -2 })
            {
                var t = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(9, y), 0));
                Assert.True(t.Ok, t.ToString());
                towers.Add(t.Id);
            }
            var forks = new List<int>();
            foreach (var y in new[] { 6, 4, -2, 0, 2 })
            {
                var f = sim.Apply(new PlaceSplitter(new Vec2(8, y), 90));
                Assert.True(f.Ok, f.ToString());
                forks.Add(f.Id);
            }
            return (sim, towers, forks);
        }

        static List<int> FeedAndCount(Hollowtide.Game.Sim sim, int feeder, List<int> towers, int logs)
        {
            G.Run(sim, 1);
            sim.World.BeltPieces.TryResolve(feeder, out int bp);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < logs; i++) { sim.World.AppendItem(bp, wood, 0f); G.Run(sim, 10); }
            G.Run(sim, 20 * 15);
            return towers.Select(id => { sim.State.Buildings.TryResolve(id, out int ts); return sim.State.Arrows(sim.State.Buildings.Items[ts]); }).ToList();
        }

        static (Vec2 from, Vec2 to) OnlyBeltOf(Hollowtide.Game.Sim sim, int id)
        {
            sim.World.BeltPieces.TryResolve(id, out int s);
            var q = sim.World.BeltPieces.Items[s];
            return (q.From, q.To);
        }

        [Fact]
        public void RouteBelt_named_from_the_tower_to_the_camp_runs_from_the_camp()
        {
            var sim = RichSim();
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(8, 10), 0));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(9, 6), 0));
            var route = sim.RouteBelt(tower.Id, camp.Id);
            Assert.True(route.Ok, route.Reason);
            Assert.True(route.Reversed);
            var right = sim.RouteBelt(camp.Id, tower.Id);
            Assert.False(right.Reversed);
            Assert.Equal(right.Points, route.Points);
        }

        [Fact]
        public void No_unit_slips_between_two_rocks_touching_at_a_corner()
        {
            var w = TinyGame.MakeWorld();
            // Rock cells (5, 6) and (6, 5): they touch only at the corner (12, 12).
            w.Grid.MarkMountain(new[] { new Vec2(10, 12), new Vec2(12, 12), new Vec2(12, 14), new Vec2(10, 14) });
            w.Grid.MarkMountain(new[] { new Vec2(12, 10), new Vec2(14, 10), new Vec2(14, 12), new Vec2(12, 12) });
            int unit = w.SpawnUnit(TinyGame.Guard, new Vec2(11, 11), new Vec2(13, 13));
            int from = w.Grid.CellOf(new Vec2(11, 11)), to = w.Grid.CellOf(new Vec2(13, 13));
            int last = from;
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 20 * 10; i++)
            {
                ev.Clear(); w.Step(ev);
                w.Units.TryResolve(unit, out int us);
                int c = w.Grid.CellOf(new Vec2(w.Units.x[us], w.Units.y[us]));
                Assert.False(last == from && c == to, "went straight through the corner");
                Assert.False(Grid.SolidTerrain(w.Grid.terrain[c], false), "stood in rock");
                last = c;
            }
        }

        [Fact]
        public void A_wall_on_a_cell_edge_blocks_the_cells_on_both_sides_of_its_half_metre()
        {
            var w = TinyGame.MakeWorld();
            w.AddWall(TinyGame.Fence, new Vec2(20, 4), new Vec2(20, 14));                 // x = 20 is the edge between two 2 m cells
            TinyGame.Run(w, 1);
            Assert.NotEqual(0, w.Grid.BlockerAt(w.Grid.CellOf(new Vec2(19.9f, 9))));
            Assert.NotEqual(0, w.Grid.BlockerAt(w.Grid.CellOf(new Vec2(20.1f, 9))));
            Assert.Equal(0, w.Grid.BlockerAt(w.Grid.CellOf(new Vec2(17, 9))));
            Assert.Equal(0.5f, World.WallThickness);
        }
    }
}
