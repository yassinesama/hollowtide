using System.Diagnostics;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov: what one enemy road costs on the valley (100 by 130 cells), built twenty times.
    [Trait("speed", "slow")]
    [Collection(Alone.Name)]   // timed: alone, never beside the parallel tests
    public class RoadCostTests
    {
        readonly ITestOutputHelper output;
        public RoadCostTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void One_road_on_the_valley_builds_in_a_few_milliseconds()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true });
            G.Run(sim, 2);
            var w = sim.World;
            var g = w.Buildings.Items[0];
            for (int i = 0; i < w.Buildings.High; i++) if (w.Buildings.IsAlive(i) && w.Buildings.Items[i].Id == w.GoalId) g = w.Buildings.Items[i];
            var f = w.Flow;
            for (int i = 0; i < 60; i++) f.Build(w.FootMin(g), w.FootMax(g), g.Id, false);                     // warm up (the JIT tiers up)
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) f.Build(w.FootMin(g), w.FootMax(g), g.Id, false);
            sw.Stop();
            double ms = sw.Elapsed.TotalMilliseconds / 20;
            output.WriteLine($"one road on {w.Grid.Width} x {w.Grid.Height}: {ms:0.00} ms");
            Assert.True(ms < 6.0, $"{ms:0.00} ms");
        }
    }
}
