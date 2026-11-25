using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class BeltEndRuleTests
    {
        [Fact]
        public void A_belt_may_not_end_in_a_building_without_an_input_nor_start_at_one_without_an_output()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 10), 2f, 50, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 10), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 10), 0, node);          // gives out, takes nothing in
            w.AddBuilding(TinyGame.Store, new Vec2(20, 10), 0, -1);           // takes in, gives nothing out
            Assert.Equal("no_input", w.CheckBelt(new List<Vec2> { new Vec2(5, 10), new Vec2(9, 10) }, out _));     // ends in the mine
            Assert.Null(w.CheckBelt(new List<Vec2> { new Vec2(21, 10), new Vec2(26, 10) }, out _)); // starts at the store: allowed, simply not linked (4 Nov)
            Assert.Null(w.CheckBelt(new List<Vec2> { new Vec2(11, 10), new Vec2(19, 10) }, out _));
            Assert.Equal("no_output", w.CheckBelt(new List<Vec2> { new Vec2(11, 10.5f), new Vec2(11, 16) }, out _)); // out of its north side: it gives east only (8 Nov)
            Assert.Null(w.CheckBelt(new List<Vec2> { new Vec2(13, 10.5f), new Vec2(13, 16) }, out _));            // ends in the open
        }
    }

    public class UnitPathTests
    {
        [Fact]
        public void A_unit_walks_round_a_wall_instead_of_through_it()
        {
            var w = TinyGame.MakeWorld();
            w.AddWall(TinyGame.Fence, new Vec2(20, 2), new Vec2(20, 50));
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(10, 20), new Vec2(30, 20));
            w.Units.TryResolve(u, out int us);
            bool crossedWall = false;
            for (int i = 0; i < 20 * 40; i++)
            {
                TinyGame.Run(w, 1);
                int c = w.Grid.CellOf(new Vec2(w.Units.X[us], w.Units.Y[us]));
                if (Ids.Kind(w.Grid.BlockerAt(c)) == Ids.KindWall) crossedWall = true;
            }
            Assert.False(crossedWall, "the unit walked into the wall");
            Assert.True(Vec2.Dist(new Vec2(w.Units.X[us], w.Units.Y[us]), new Vec2(30, 20)) < 0.5f, "the unit should get round the end of the wall");
        }

        [Fact]
        public void A_unit_walks_through_a_gate()
        {
            var t = TinyGame.MakeTables();
            t.Walls.Add(new WallKind { Name = "gate", Hp = 100, BeltsCross = true, FixedLength = 4 });
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(50, 50), 0, -1));
            w.AddWall(TinyGame.Fence, new Vec2(20, 2), new Vec2(20, 18));
            w.AddWall(1, new Vec2(20, 18), new Vec2(20, 22));     // the gate
            w.AddWall(TinyGame.Fence, new Vec2(20, 22), new Vec2(20, 62));
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(10, 20), new Vec2(30, 20));
            TinyGame.Run(w, 20 * 9); // 20 m at 3 m/s
            w.Units.TryResolve(u, out int us);
            Assert.True(Vec2.Dist(new Vec2(w.Units.X[us], w.Units.Y[us]), new Vec2(30, 20)) < 0.5f);
        }
    }

    public class CrowdTests
    {
        [Fact]
        public void A_crowd_spreads_out_instead_of_standing_on_one_spot()
        {
            float Spread(bool spacing)
            {
                var w = TinyGame.MakeWorld();
                w.CrowdSpacing = spacing;
                for (int i = 0; i < 30; i++) w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
                TinyGame.Run(w, 20 * 3);
                var xs = Enumerable.Range(0, w.Enemies.High).Where(w.Enemies.IsAlive).Select(s => new Vec2(w.Enemies.X[s], w.Enemies.Y[s])).ToList();
                var c = new Vec2(xs.Average(p => p.x), xs.Average(p => p.y));
                return xs.Average(p => Vec2.Dist(p, c));
            }
            Assert.True(Spread(false) < 0.05f);
            Assert.True(Spread(true) > 0.5f);
        }

        static World StillWorld()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Speed = 0;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(50, 50), 0, -1));
            return w;
        }

        static float ClosestPair(World w)
        {
            var xs = Enumerable.Range(0, w.Enemies.High).Where(w.Enemies.IsAlive).Select(s => new Vec2(w.Enemies.X[s], w.Enemies.Y[s])).ToList();
            float best = float.MaxValue;
            for (int i = 0; i < xs.Count; i++)
                for (int j = i + 1; j < xs.Count; j++)
                    best = System.Math.Min(best, Vec2.Dist(xs[i], xs[j]));
            return best;
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(1.5f)]
        public void Two_standing_enemies_end_at_least_the_spacing_apart_within_a_few_ticks(float scale)
        {
            var w = StillWorld();
            w.CrowdSpacingScale = scale;
            w.SpawnEnemy(TinyGame.Walker, new Vec2(10.2f, 10));
            w.SpawnEnemy(TinyGame.Walker, new Vec2(10.5f, 10));
            TinyGame.Run(w, 5);
            Assert.True(ClosestPair(w) >= 0.8f * scale);                    // the walker's body is 0.8 across
        }

        [Fact]
        public void Two_enemies_either_side_of_a_lookup_square_still_push_apart()
        {
            var w = StillWorld();
            w.SpawnEnemy(TinyGame.Walker, new Vec2(7.9f, 10));              // the squares are 4 m wide
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8.1f, 10));
            TinyGame.Run(w, 5);
            Assert.True(ClosestPair(w) >= 0.8f);
        }

        [Fact]
        public void A_big_standing_crowd_ends_with_every_body_clear_of_the_others()
        {
            var w = StillWorld();
            var rows = 6;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < rows; x++)
                    w.SpawnEnemy(TinyGame.Walker, new Vec2(10 + x * 0.2f, 10 + y * 0.2f));
            TinyGame.Run(w, 20 * 3);
            Assert.True(ClosestPair(w) >= 0.8f * 0.98f);
        }

        [Fact]
        public void A_walker_stops_body_to_body_behind_one_that_is_hitting_a_wall()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Speed = 2;                           // a runner's speed
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            w.Line(TinyGame.Fence, new Vec2(20, 0), new Vec2(20, 64));      // sealed, so everyone must break it
            for (int i = 0; i < 10; i++) w.SpawnEnemy(TinyGame.Walker, new Vec2(14 - (i % 3), 30 + i * 0.7f));
            TinyGame.Run(w, 20 * 6);
            Assert.Equal(0, w.Stats.WallsLost);
            Assert.InRange(ClosestPair(w), 0.8f * 0.85f, 100f);
        }

        static int TicksToBreakAWall(int cap)
        {
            var t = TinyGame.MakeTables();
            t.Walls[TinyGame.Fence].MaxAttackersPerEdge = cap;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            w.CrowdSpacingScale = 0.25f;                                    // close enough that all ten can reach the same edge
            w.Line(TinyGame.Fence, new Vec2(20, 0), new Vec2(20, 64));
            for (int i = 0; i < 10; i++) w.SpawnEnemy(TinyGame.Walker, new Vec2(18, 32.1f + i * 0.2f));
            int ticks = 0;
            var ev = new EventBuffer(256);
            mostOnOnePiece = 0;
            while (w.Stats.WallsLost == 0 && ticks < 20 * 30)
            {
                TinyGame.Run(w, 1, ev);
                ticks++;
                var onePiece = new System.Collections.Generic.Dictionary<int, int>();
                for (int i = 0; i < ev.Count; i++)
                    if (ev[i].Type == CoreEvents.Hit && Ids.Kind(ev[i].Id) == Ids.KindWall)
                        mostOnOnePiece = System.Math.Max(mostOnOnePiece, onePiece[ev[i].Id] = (onePiece.TryGetValue(ev[i].Id, out int n) ? n : 0) + 1);
            }
            return ticks;
        }

        static int mostOnOnePiece;

        [Fact]
        public void A_kind_with_a_cap_lets_only_that_many_hit_one_edge_and_the_rest_wait()
        {
            Assert.InRange(TicksToBreakAWall(0), 1, 20 * 4);                // ten walkers, 5 damage a second each, 100 hit points
            // Two of them: about ten seconds. Measured 15 Nov: 189 ticks under level 10, 187 under 11 (it was 168 before the holders kept their places:
            // a late arrival with a lower slot took a place from one already striking, four opening blows for two places). The cap itself: never more
            // than two blows on one piece in a tick.
            Assert.InRange(TicksToBreakAWall(2), 20 * 9, 20 * 12);
            Assert.InRange(mostOnOnePiece, 1, 2);
        }

        [Fact]
        public void The_cap_comes_from_content_and_a_missing_key_means_no_cap()
        {
            var o = JObject.Parse(G.Content().Buildings.ToString());
            var walls = (JObject)o["walls"];
            ((JObject)walls["palisade"])["maxAttackersPerEdge"] = 3;
            ((JObject)walls["gate"]).Remove("maxAttackersPerEdge");
            var c = G.Content();
            c.Buildings = o;
            var t = GameContent.Build(c).Tables;
            Assert.Equal(3, t.Walls[t.FindWall("palisade")].MaxAttackersPerEdge);
            Assert.Equal(0, t.Walls[t.FindWall("gate")].MaxAttackersPerEdge);
        }

        [Fact]
        public void The_spacing_reaches_the_world_from_the_sim_options_and_survives_a_resume()
        {
            var o = new SimOptions { CrowdSpacingScale = 1.2f };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, o);
            Assert.Equal(1.2f, sim.World.CrowdSpacingScale);
            G.Run(sim, 40);
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), sim.SaveText(), o);
            Assert.Equal(1.2f, back.World.CrowdSpacingScale);
        }
    }

    public class BurningBeltTests
    {
        [Fact]
        public void A_fire_walker_stops_a_belt_for_a_while_and_no_item_is_lost()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].IgnitesOnTouch = true; t.Enemies[TinyGame.Walker].BurnPerSecondOnBuildings = 10; t.Enemies[TinyGame.Walker].TouchBurnSeconds = 5;
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            // A belt running east across the walker's road north to the goal.
            w.AddNode(0, TinyGame.Ore, new Vec2(15, 17), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(15, 17), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(15, 17), 0, node);
            w.AddBuilding(TinyGame.Store, new Vec2(49, 17), 0, -1);
            w.AddBelt(new List<Vec2> { new Vec2(17, 17), new Vec2(47, 17) });
            TinyGame.Run(w, 20 * 10);
            int before = w.Pile[TinyGame.Ore];
            var ev = new EventBuffer(4096);
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(32, 4));
            bool lit = false;
            for (int i = 0; i < 20 * 8 && !lit; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var x in ev.Span.ToArray()) if (x.Type == CoreEvents.BeltIgnited) lit = true;
            }
            Assert.True(lit, "the walker crossed the belt and should light it");
            w.Enemies.TryResolve(e, out int es); w.Enemies.hp[es] = 0;
            Assert.Contains(w.BeltPieces.Items.ToArray(), p => p.BurnLeft > 0);
            TinyGame.Run(w, 20 * 2);
            int whileBurning = w.Pile[TinyGame.Ore];
            Assert.True(whileBurning - before < 6, "a burning belt delivers almost nothing");
            TinyGame.Run(w, 20 * 10);
            Assert.True(w.Pile[TinyGame.Ore] > whileBurning + 5, "the belt runs again once the fire is out");
        }
    }

    public class RingTests
    {
        /// <summary>The ring 0 slice Yassine wants to play first, marked in memory until shift-content marks the files.</summary>
        public static ContentSet RingZero()
        {
            var cs = G.Content();
            void Zero(JObject table, params string[] names) { foreach (var n in names) if (table[n] is JObject o) o["ring"] = 0; }
            Zero(cs.Items, "wood", "arrow");
            Zero(cs.Buildings, "lumber_camp", "mine", "storehouse", "arrow_tower", "hearthfire");
            Zero((JObject)cs.Buildings["walls"], "palisade");
            ((JObject)cs.Buildings["belt"])["ring"] = 0;
            Zero(cs.Enemies, "runner");
            return cs;
        }

        [Fact]
        public void Ring_zero_loads_only_the_arrow_slice()
        {
            var cs = RingZero();
            var gc = GameContent.Build(cs, maxRing: 0);
            var t = gc.Tables;
            // 25 Nov (the arrow bundles left the live rows, not the frozen ones): the buildings are the rows its content marks ring 0, not a typed list (the belt pieces are parts of the belt, not building kinds)
            var ringZeroBuildings = cs.Buildings.Properties().Where(p => !new[] { "walls", "belt", "belt_water", "belt_bridge", "splitter" }.Contains(p.Name) && p.Value is JObject o && (string?)o["kind"] != "trap" && (o["ring"] == null ? 1 : (int)o["ring"]) <= 0 && !(o["retired"] is JToken r && (bool)r)).Select(p => p.Name).OrderBy(x => x).ToArray();
            Assert.Equal(ringZeroBuildings, t.Buildings.Select(b => b.Name).Where(n => n != "belt_water").OrderBy(x => x));
            Assert.Contains("arrow_tower", ringZeroBuildings);
            // 23 Nov (map: the baby runner joined ring 0): the kinds are the rows content marks ring 0, in its order, not a typed list
            var ringZero = cs.Enemies.Properties().Where(p => p.Value is JObject o && (o["ring"] == null ? 1 : (int)o["ring"]) <= 0).Select(p => p.Name).ToArray();
            Assert.Equal(ringZero, t.Enemies.Select(e => e.Name));
            Assert.Contains("runner", ringZero);
            Assert.Equal(new[] { "palisade", "plank", "stone", "reinforced", "gate", "gate_plank", "gate_stone", "gate_reinforced" }, t.Walls.Select(w => w.Name)); // the gate is ring 0 since content 40d6dd3, the stone wall since adbd2c7, each wall's own gate since 228e02a; the four step chain since 6453624d
            var tower = t.Buildings[t.FindBuilding("arrow_tower")];
            Assert.NotNull(tower.FeedByItem[t.Items.Find("wood")]);                  // the arrow tower eats wood at ring 0
            Assert.True(gc.Waves.Nights.All(n => n.PerRift.All(e => t.Enemies[e.Enemy].Name == "runner")));
            Assert.True(gc.Waves.Nights.All(n => n.Boss < 0));
        }

        [Fact]
        public void Ring_zero_takes_its_numbers_from_rings_json()
        {
            var t = GameContent.Build(G.Content(), maxRing: 0).Tables;
            Assert.Equal(-1, t.FindBuilding("fletcher"));            // gone since content 2b52c05
            Assert.Equal(16f, t.Enemies[t.FindEnemy("runner")].Hp);
            var tower = t.Buildings[t.FindBuilding("arrow_tower")];
            var feed = tower.FeedByItem[t.Items.Find("wood")];
            Assert.Equal(2f, feed.ShotsPerSecond);               // the ring 0 patch
            Assert.Equal((int)G.Content().Buildings["arrow_tower"]["feeds"]["wood"]["shotsPerItem"], feed.ShotsPerItem);   // a patch on one key keeps the others (content tunes it: 3 since 80a4eba)
            // Ring 3 is untouched by the ring 0 patch.
            var full = GameContent.Build(G.Content(), maxRing: 3).Tables;
            Assert.Equal((float)G.Content().Enemies["runner"]["hp"], full.Enemies[full.FindEnemy("runner")].Hp);   // content tunes it (8d66e429 doubled it)
        }

        [Fact]
        public void Ring_zero_refuses_what_is_above_it()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), RingZero(), 1, new SimOptions { MaxRing = 0, StartLevel = 5 });
            sim.Apply(new DebugGive("wood", 500));   // content tunes the prices (1af2463: a camp is 45 wood)
            Assert.Equal("unknown_kind", sim.Check(new PlaceBuilding("flame_tower", new Vec2(6, -6), 0)).Reason);
            Assert.Equal("unknown_kind", sim.Apply(new PlaceBuilding("forge", new Vec2(6, -6), 0)).Reason);
            Assert.Equal("resource_locked_iron_ore", sim.Apply(new PlaceBuilding("mine", new Vec2(-3, -17), 0)).Reason); // iron seam: iron ore is above ring 0, named for the screen
            Assert.True(sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);                     // woods are fine
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0)).Ok);
        }
    }
}
