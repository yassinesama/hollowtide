using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    public class FirstLineTests
    {
        readonly ITestOutputHelper said;
        public FirstLineTests(ITestOutputHelper said) { this.said = said; }

        /// <summary>Ten runners pressed against a sealed wall. The hitters: how many strike, and how far back the deepest of them stands.</summary>
        (int hitters, float deepest, int onOneEdge, int closestRow) Press(float scale)
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Speed = 2;                             // a runner: radius 0.4, speed 2
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(33, 33), 0, -1));
            w.CrowdSpacingScale = scale;
            w.Line(TinyGame.Fence, new Vec2(20, 0), new Vec2(20, 64));
            foreach (var id in Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive)) w.Walls.items[id].Hp = w.Walls.items[id].MaxHp = 100000;
            for (int i = 0; i < 10; i++) w.SpawnEnemy(TinyGame.Walker, new Vec2(14 - (i % 3), 31 + i * 0.5f));
            TinyGame.Run(w, 20 * 10);
            var e = w.Enemies;
            var hit = Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.State[s] == (byte)EnemyState.Attacking).ToList();
            var edges = hit.GroupBy(s => e.targetId[s]).Select(g => g.Count()).DefaultIfEmpty(0).Max();
            float deepest = hit.Select(s => 20 - e.X[s]).DefaultIfEmpty(0).Max();
            int inReach = Enumerable.Range(0, e.High).Count(s => e.IsAlive(s) && 20 - e.X[s] <= 0.4f + 0.15f + 0.01f);
            return (hit.Count, deepest, edges, inReach);
        }

        [Fact]
        public void Only_bodies_touching_the_wall_hit_it_and_the_rest_wait_behind()
        {
            foreach (float scale in new[] { 1.25f, 1.5f })
            {
                var r = Press(scale);
                said.WriteLine($"MEASURE scale {scale}: {r.hitters} of 10 hit, deepest hitter {r.deepest:0.00}, most on one edge {r.onOneEdge}, in reach {r.closestRow}");
                Assert.InRange(r.deepest, 0f, 0.56f);
                Assert.Equal(r.closestRow, r.hitters);
                Assert.InRange(r.hitters, 1, 9);
            }
        }

        [Fact]
        public void A_ranged_kind_still_hits_from_where_it_stands()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].AttackRange = 3f;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(33, 33), 0, -1));
            w.Line(TinyGame.Fence, new Vec2(20, 0), new Vec2(20, 64));
            w.SpawnEnemy(TinyGame.Walker, new Vec2(14, 33));
            TinyGame.Run(w, 20 * 5);
            Assert.True(w.Enemies.State[0] == (byte)EnemyState.Attacking);
            Assert.True(20 - w.Enemies.X[0] > 0.56f);
        }

        [Fact]
        public void The_spacing_default_comes_from_limits_and_a_sim_option_overrides_it()
        {
            var c = G.Content();
            c.Limits["crowdSpacing"] = 1.4f;
            Assert.Equal(1.4f, Hollowtide.Game.Sim.Create(G.Map(), c, 1).World.CrowdSpacingScale);
            Assert.Equal(1.1f, Hollowtide.Game.Sim.Create(G.Map(), c, 1, new SimOptions { CrowdSpacingScale = 1.1f }).World.CrowdSpacingScale);
            var bare = G.Content();
            ((JObject)bare.Limits).Remove("crowdSpacing");
            Assert.Equal(GameContent.DefaultCrowdSpacing, Hollowtide.Game.Sim.Create(G.Map(), bare, 1).World.CrowdSpacingScale);
        }
    }

    public class LaneTests
    {
        static World Open()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Speed = 2;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(57, 33), 0, -1));
            return w;
        }

        static float Width(World w)
        {
            var e = w.Enemies;
            var ys = Enumerable.Range(0, e.High).Where(e.IsAlive).Select(s => e.Y[s]).ToList();
            return ys.Max() - ys.Min();
        }

        static void Wave(World w) => w.AddSpawnGroups(new Vec2(9, 33), TinyGame.Walker, 10, 1, 0, 1, facing: new Vec2(1, 0), overSeconds: 2f);

        [Fact]
        public void A_wave_stays_a_front_on_open_ground()
        {
            var w = Open();
            Wave(w);
            TinyGame.Run(w, 20 * 8);
            Assert.InRange(Width(w), 6f, 11f);
        }

        [Fact]
        public void A_wave_hits_a_wall_as_a_front()
        {
            var w = Open();
            w.CrowdSpacingScale = 1.25f;
            w.Line(TinyGame.Fence, new Vec2(28, 0), new Vec2(28, 64));
            foreach (var id in Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive)) w.Walls.items[id].Hp = w.Walls.items[id].MaxHp = 100000;
            Wave(w);
            TinyGame.Run(w, 20 * 14);
            var e = w.Enemies;
            int hitting = Enumerable.Range(0, e.High).Count(s => e.IsAlive(s) && e.State[s] == (byte)EnemyState.Attacking);
            Assert.InRange(hitting, 7, 10);                                      // shoulder to shoulder across 10 m
        }

        [Fact]
        public void Rock_ends_a_lane_and_the_wave_still_goes_through_a_pass_in_file()
        {
            var w = Open();
            w.Grid.MarkMountain(new[] { new Vec2(26, 0), new Vec2(30, 0), new Vec2(30, 32), new Vec2(26, 32) });
            w.Grid.MarkMountain(new[] { new Vec2(26, 34), new Vec2(30, 34), new Vec2(30, 64), new Vec2(26, 64) });
            w.MarkFlowDirty();
            Wave(w);
            TinyGame.Run(w, 20 * 40);
            var e = w.Enemies;
            Assert.All(Enumerable.Range(0, e.High).Where(e.IsAlive), s => Assert.True(e.X[s] > 30, "stuck at the rock"));
        }

        [Fact]
        public void A_spawn_with_no_portal_has_no_lane()
        {
            var w = Open();
            w.SpawnEnemy(TinyGame.Walker, new Vec2(9, 20));
            TinyGame.Run(w, 1);
            Assert.Equal(0f, w.Enemies.laneX[0]);
        }
    }

    public class OnTheWayTests
    {
        static World Road()
        {
            var t = TinyGame.MakeTables();
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(33, 33), 0, -1));
            return w;
        }

        [Fact]
        public void A_walker_breaks_a_building_on_its_straight_road_instead_of_going_round()
        {
            var w = Road();
            int store = w.AddBuilding(TinyGame.Store, new Vec2(17, 33), 0, -1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(9, 33));
            int hit = 0;
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 20 * 40; i++) { ev.Clear(); w.Step(ev); if (w.Buildings.TryResolve(store, out int s) && w.Buildings.items[s].Hp < w.Buildings.items[s].MaxHp) hit++; }
            Assert.True(hit > 0, "the storehouse was hit");
        }

        [Fact]
        public void A_walker_breaks_a_belt_tile_on_its_road_and_leaves_a_gap_to_rebuild()
        {
            var w = Road();
            w.AddBelt(new System.Collections.Generic.List<Vec2> { new Vec2(17, 25), new Vec2(17, 41) });  // across the road
            w.SpawnEnemy(TinyGame.Walker, new Vec2(9, 33));
            TinyGame.Run(w, 20 * 30);
            Assert.NotEmpty(w.BeltGaps);
            Assert.True(w.Goal.Hp < 300, "and it walked on to the goal");
        }

        [Theory]
        [InlineData(false, 0)]
        [InlineData(true, 1)]
        public void A_wall_that_falls_redoes_the_road_only_for_a_kind_that_weighs_walls(bool seeks, int rebuilds)
        {
            var w = TinyGame.MakeWorld(seeksWeakSpot: seeks);
            int id = w.AddWall(TinyGame.Fence, new Vec2(20, 32), new Vec2(20, 34));
            TinyGame.Run(w, 2);
            int before = w.FlowVersion;
            w.Walls.TryResolve(id, out int s);
            w.Walls.items[s].Hp = 0;
            TinyGame.Run(w, 3);
            Assert.Equal(1, w.Stats.WallsLost);
            Assert.Equal(before + rebuilds, w.FlowVersion);
        }

        [Fact]
        public void One_that_attacks_nothing_walks_over_a_belt()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Targets = EnemyTarget.Nothing;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(33, 33), 0, -1));
            w.AddBelt(new System.Collections.Generic.List<Vec2> { new Vec2(17, 25), new Vec2(17, 41) });
            w.SpawnEnemy(TinyGame.Walker, new Vec2(9, 33));
            TinyGame.Run(w, 20 * 8);
            Assert.Empty(w.BeltGaps);
            Assert.True(w.Enemies.X[0] > 18);
        }
    }

    public class PortalTests
    {
        static float Back(Vec2 p, Vec2 rift, Vec2 face) => (rift.x - p.x) * face.x + (rift.y - p.y) * face.y;
        static float Across(Vec2 p, Vec2 rift, Vec2 face) => (p.x - rift.x) * -face.y + (p.y - rift.y) * face.x;

        [Fact]
        public void A_batch_starts_behind_the_plane_across_the_width_and_comes_out_over_two_seconds()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            var rift = sim.State.Rifts[0];
            var face = (sim.Map.Hearthfire - rift.Pos).Normalized;
            int runner = sim.Content.Tables.FindEnemy("runner");
            sim.World.AddSpawnGroups(rift.Pos, runner, 10, 1, 0, 1, facing: face, overSeconds: 2f);
            var seen = new System.Collections.Generic.Dictionary<int, Vec2>();
            int firstTick = -1, lastTick = -1;
            var e = sim.World.Enemies;
            for (int t = 0; t < 60; t++)
            {
                sim.World.Step(new EventBuffer(4096));
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || e.Kind[s] != runner || seen.ContainsKey(e.IdOf(s))) continue;
                    seen[e.IdOf(s)] = new Vec2(e.X[s], e.Y[s]);
                    if (firstTick < 0) firstTick = t;
                    lastTick = t;
                }
            }
            Assert.Equal(10, seen.Count);
            Assert.InRange(lastTick - firstTick, 20 * 3 / 2, 20 * 2);
            Assert.All(seen.Values, p => Assert.InRange(Back(p, rift.Pos, face), 0.7f, 4.6f));
            var across = seen.Values.Select(p => Across(p, rift.Pos, face)).ToList();
            Assert.All(across, a => Assert.InRange(a, -5.3f, 5.3f));
            Assert.True(across.Max() - across.Min() > 6f, "they spread over the width");
        }

        [Fact]
        public void A_spot_in_rock_moves_in_toward_the_centre()
        {
            var w = TinyGame.MakeWorld();
            w.Step(new EventBuffer(4096));
            var p = w.PortalSpot(new Vec2(1, 32), new Vec2(1, 0), 3, TinyGame.Walker);  // the map's edge is behind this portal
            Assert.True(w.Grid.InMap(p));
        }

        [Fact]
        public void The_warden_stands_in_front_of_the_plane()
        {
            var sim = G.New();
            for (int i = 0; i < sim.State.Rifts.Count; i++)
            {
                var r = sim.State.Rifts[i];
                Assert.True(sim.World.Enemies.TryResolve(r.WardenId, out int s));
                var face = (sim.Map.Hearthfire - r.Pos).Normalized;
                Assert.InRange(-Back(new Vec2(sim.World.Enemies.X[s], sim.World.Enemies.Y[s]), r.Pos, face), 1.59f, 1.61f);
            }
        }

        [Fact]
        public void The_keys_come_from_limits()
        {
            var c = G.Content();
            c.Limits["portalWidthTiles"] = 3;
            c.Limits["portalSpawnSeconds"] = 5;
            var g = GameContent.Build(c);
            Assert.Equal((3f, 5f), (g.PortalWidth, g.PortalSpawnSeconds));                        // a tile is a metre
        }
    }

    public class HoldKeysTests
    {
        static MapData Hold(System.Action<JObject> edit)
        {
            var j = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json")));
            edit(j);
            return MapData.FromJson(j.ToString(), "maps/mountain-hold");
        }

        static JObject Prebuilt(JObject j) => (JObject)(j["prebuilt"] ?? (j["prebuilt"] = new JObject()));
        static JArray List(JObject p, string key) => (JArray)(p[key] ?? (p[key] = new JArray()));

        [Fact]
        public void A_prebuilt_tower_with_fill_starts_full_and_one_without_starts_empty()
        {
            var map = Hold(j =>
            {
                foreach (var n in ((JArray)j["nodes"]).OfType<JObject>().Where(n => (string)n["kind"] == "woods" && (float)n["pos"][0] >= 1 && (float)n["pos"][0] <= 10 && (float)n["pos"][1] >= 1 && (float)n["pos"][1] <= 7).ToList()) n.Remove();
                var b = List(Prebuilt(j), "buildings");
                b.Add(JObject.Parse("{\"kind\":\"arrow_tower\",\"pos\":[4,4],\"fill\":1.0}"));   // 2 by 2, on tile corners
                b.Add(JObject.Parse("{\"kind\":\"arrow_tower\",\"pos\":[7,4]}"));
            });
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 0, IgnoreFog = true });
            var w = sim.World;
            var towers = Enumerable.Range(0, w.Buildings.High).Where(w.Buildings.IsAlive).Select(i => w.Buildings.items[i]).Where(b => sim.Content.Tables.Buildings[b.Kind].Name == "arrow_tower").ToList();
            var full = towers.Single(b => b.Pos.x == 4);
            var bare = towers.Single(b => b.Pos.x == 7);
            int wood = sim.Content.Tables.Items.Find("wood");
            Assert.Equal(100, full.Shots[wood]);
            Assert.Equal(0, bare.Shots[wood]);
            Assert.True(sim.Check(new Remove(full.Id)).Ok);
        }

        [Fact]
        public void A_gate_listed_after_the_line_replaces_its_edge_instead_of_stacking()
        {
            var map = Hold(j =>
            {
                var ws = List(Prebuilt(j), "walls");
                ws.Add(JObject.Parse("{\"kind\":\"palisade\",\"from\":[2,3],\"to\":[8,3]}"));
                ws.Add(JObject.Parse("{\"kind\":\"gate\",\"from\":[3,3],\"to\":[6,3]}"));     // a gate is 3 tiles long
            });
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 0, IgnoreFog = true });
            var w = sim.World;
            var here = Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive).Select(i => w.Walls.items[i]).Where(x => x.From.y == 3 && x.To.y == 3).ToList();
            Assert.Equal(6, here.Count);
            Assert.Equal(3, here.Count(x => sim.State.WallKindName(x.Kind) == "gate"));
        }

        static Hollowtide.Game.Sim Trickle(int fromNight)
        {
            var map = Hold(j => j["waves"]["day"] = JObject.Parse("{\"enemy\":\"runner\",\"count\":1,\"everySeconds\":10,\"fromNight\":" + fromNight + "}"));
            return Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 0, FireCannotGoOut = true });
        }

        static int Walkers(Hollowtide.Game.Sim s) => Enumerable.Range(0, s.World.Enemies.High).Count(i => s.World.Enemies.IsAlive(i) && s.World.Enemies.Kind[i] == s.Content.Tables.FindEnemy("runner"));

        [Fact]
        public void A_day_runner_comes_on_the_beat_and_the_light_spares_it()
        {
            var sim = Trickle(1);
            G.Run(sim, 20 * 10 - 1);
            Assert.Equal(0, Walkers(sim));
            G.Run(sim, 1);
            Assert.Equal(1, Walkers(sim));
            G.Run(sim, 20 * 7);
            Assert.Equal(1, Walkers(sim));                                       // past the 5 s the light would take
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
        }

        [Fact]
        public void No_day_runner_before_its_day()
        {
            var sim = Trickle(2);
            G.Run(sim, 20 * 30);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(0, Walkers(sim));
        }
    }
}
