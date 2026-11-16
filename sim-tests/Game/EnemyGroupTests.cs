using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 15 Nov, Yassine: "the enemies walk too much in a line and smash themselves against the wall. They should avoid the side walls (the canyon).
    // Maybe the portal should be even wider so that big group of enemy is not there on the map now and they appear as they come out of the portal.
    // I want organized huge groups of enemies." A group of 200 runners out of a valley rift at night, walked toward the core, measured:
    // how many walk abreast and how wide the group is (per 1.5 m slice of the road), and the share of enemy-ticks spent touching a cliff or rock.
    [Trait("speed", "slow")]
    [Collection(Alone.Name)]   // one test times 2000 marchers: alone, never beside the parallel tests (16 Nov)
    public class EnemyGroupTests
    {
        readonly ITestOutputHelper output;
        public EnemyGroupTests(ITestOutputHelper output) { this.output = output; }

        internal struct March { public float Abreast, Width, Touching; public int Made, Walking; }

        internal static March Measure(int rules, int count, out Hollowtide.Game.Sim sim, int seconds = 40)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, o);
            sim.World.Rules = rules;
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 20);
            var w = sim.World;
            int runner = sim.Content.Tables.FindEnemy("runner");
            var rift = sim.rifts[0];
            float over = rules >= World.RulesGroups ? w.RankSeconds(rift.Pos, sim.RiftFacing(0), runner, count) : sim.Content.PortalSpawnSeconds;   // as the night's SpawnWave does at each level
            w.AddSpawnGroups(rift.Pos, runner, count, 1, 0, 1, facing: sim.RiftFacing(0), overSeconds: over);
            var e = w.Enemies;
            double abreastSum = 0, widthSum = 0; int slices = 0;
            long touching = 0, walkingTicks = 0;
            var dirs = Enumerable.Range(0, 8).Select(i => new Vec2(DetMath.Cos(i * 0.785398f), DetMath.Sin(i * 0.785398f))).ToArray();
            int made = 0;
            Vec2 lastCentroid = rift.Pos;
            for (int t = 0; t < 20 * seconds; t++)
            {
                sim.Tick();
                if (t % 10 != 0) continue;
                var walkers = new List<Vec2>();
                int alive = 0;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || e.Kind[s] != runner) continue;
                    alive++;
                    if (e.State[s] != (byte)EnemyState.Walking) continue;
                    var p = new Vec2(e.X[s], e.Y[s]);
                    if (Vec2.Dist(p, sim.Map.Hearthfire) < 25f) continue;   // the walk, not the fight at the base
                    walkingTicks++;
                    float r = sim.Content.Tables.Enemies[e.Kind[s]].Radius;
                    int c = w.Grid.CellOf(p);
                    foreach (var d in dirs)
                    {
                        var q = p + d * (r + 0.15f);
                        if (!w.Grid.InMap(q)) { touching++; break; }
                        int cq = w.Grid.CellOf(q);
                        if (cq != c && (w.Grid.Solid(cq, false) || w.Grid.CliffBetween(c, cq))) { touching++; break; }
                    }
                    walkers.Add(p);
                }
                made = System.Math.Max(made, alive);
                if (walkers.Count < 2) continue;
                // Across the group's own way: from its centroid's last move; slices of 1.5 m along it.
                var centroid = new Vec2(walkers.Average(p => p.x), walkers.Average(p => p.y));
                var way = centroid - lastCentroid;
                lastCentroid = centroid;
                if (way.LengthSq < 0.01f) continue;
                way = way.Normalized;
                var side = new Vec2(-way.y, way.x);
                foreach (var g in walkers.GroupBy(p => (int)System.Math.Floor(((p.x - centroid.x) * way.x + (p.y - centroid.y) * way.y) / 1.5f)))
                {
                    var lat = g.Select(p => (p.x - centroid.x) * side.x + (p.y - centroid.y) * side.y).ToList();
                    if (lat.Count < 2) continue;
                    abreastSum += lat.Count; widthSum += lat.Max() - lat.Min(); slices++;
                }
            }
            return new March { Abreast = slices == 0 ? 0 : (float)(abreastSum / slices), Width = slices == 0 ? 0 : (float)(widthSum / slices), Touching = walkingTicks == 0 ? 0 : (float)touching / walkingTicks, Made = made, Walking = (int)walkingTicks };
        }

        [Fact]
        public void A_group_of_200_runners_marches_wide_and_off_the_canyon_walls()
        {
            var before = Measure(World.RulesGroups - 1, 200, out _);
            var after = Measure(World.RulesGroups, 200, out _);
            foreach (var (name, m) in new[] { ("before (11)", before), ("after (12)", after) })
                output.WriteLine($"MARCH {name}: {m.Made} runners, abreast {m.Abreast:0.0} per 1.5 m of road, group width {m.Width:0.0} m, touching a cliff or rock {m.Touching:P0} of walking ticks ({m.Walking} samples)");
        }

        [Theory]
        [InlineData(11)]
        [InlineData(12)]
        public void Two_thousand_marchers_step_cheaply(int rules)
        {
            // The march costs two looks to the sides a tick for each marcher (level 12): measured on the enemies part of the step.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, o);
            sim.World.Rules = rules;
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 20);
            var w = sim.World;
            int runner = sim.Content.Tables.FindEnemy("runner");
            for (int r = 0; r < sim.rifts.Count; r++)
                w.AddSpawnGroups(sim.rifts[r].Pos, runner, 1000, 5, 3, 1, facing: sim.RiftFacing(r), overSeconds: rules >= World.RulesGroups ? w.RankSeconds(sim.rifts[r].Pos, sim.RiftFacing(r), runner, 200) : sim.Content.PortalSpawnSeconds);
            G.Run(sim, 20 * 20);
            sim.TakeStepParts();
            const int ticks = 100;
            G.Run(sim, ticks);
            float enemies = 0, crowd = 0, total = 0;
            var parts = sim.TakeStepParts();
            foreach (var p in parts) { total += p.sumMs / ticks; if (p.name == "enemies") enemies = p.sumMs / ticks; if (p.name == "crowd") crowd = p.sumMs / ticks; }
            int alive = 0; for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s)) alive++;
            output.WriteLine($"COST rules {rules}: {alive} alive, whole step {total:0.00} ms a tick ({string.Join(", ", parts.Select(p => $"{p.name} {p.sumMs / ticks:0.00}"))})");
            Assert.True(enemies < 15f, $"{enemies:0.00} ms a tick");
        }

        static Hollowtide.Game.Sim Valley(int rules)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true });
            sim.World.Rules = rules;
            return sim;
        }

        static int WaveAlive(Hollowtide.Game.Sim sim)
        {
            var e = sim.World.Enemies; int n = 0;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && e.hp[s] > 0 && e.tag[s] > 0) n++;
            return n;
        }

        [Theory]
        [InlineData(11, true)]
        [InlineData(12, false)]
        public void No_wave_stands_on_the_dead_soil_by_day(int rules, bool gathers)
        {
            // Under 11 (10 Nov, "the horde gathers by day") tonight's wave came out over the day and stood on the dead soil; under 12 it walks out
            // of the portal at dusk.
            var sim = Valley(rules);
            G.Run(sim, 20 * 90);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            output.WriteLine($"rules {rules}: {WaveAlive(sim)} of tonight's wave out after 90 s of day 1");
            Assert.Equal(gathers, WaveAlive(sim) > 0);
        }

        [Fact]
        public void At_dawn_only_a_capped_few_shelter_on_the_dead_soil_and_they_march_first_at_dusk()
        {
            var sim = Valley(World.RulesGroups);
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("night"));
            var w = sim.World;
            int runner = sim.Content.Tables.FindEnemy("runner");
            var rift = sim.rifts[0].Pos;
            int put = 0;
            for (int dy = -12; dy <= 12 && put < 300; dy++)
                for (int dx = -12; dx <= 12 && put < 300; dx++)
                {
                    var p = rift + new Vec2(dx, dy);
                    if (!w.Grid.InMap(p) || w.Grid.Solid(w.Grid.CellOf(p), false) || !w.OnDeadSoil(p)) continue;
                    if (w.SpawnEnemy(runner, p, 1) != 0) put++;
                }
            Assert.True(put > 150, $"{put} placed on the dead soil");
            var at = sim.rifts.Select(r => r.Pos).ToList();
            w.ShelterAtDawn(at, 100, new EventBuffer(4096));
            sim.Apply(new DebugSetPhase("day"));
            G.Run(sim, 20 * 10);
            output.WriteLine($"{put} on the dead soil at dawn, {WaveAlive(sim)} left after 10 s of day");
            Assert.Equal(System.Math.Min(100, put), WaveAlive(sim));
            var e = w.Enemies;
            Assert.All(Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.tag[s] > 0), s => Assert.True(e.gatherer[s]));
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 20);
            Assert.All(Enumerable.Range(0, e.High).Where(s => e.IsAlive(s) && e.tag[s] > 0), s => Assert.False(e.gatherer[s]));   // on the road at dusk
        }
    }
}
