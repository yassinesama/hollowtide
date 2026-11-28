using System.Diagnostics;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov: the cost of walking distance target choice (one bounded walk search per hunter per second). 200 hounds on the valley, 20 s.
    [Trait("speed", "slow")]
    [Collection(Alone.Name)]   // timed: alone, never beside the parallel tests
    public class HunterCostTests
    {
        readonly ITestOutputHelper output;
        public HunterCostTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void Two_hundred_hounds_hunting_stay_cheap()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, TestGame.Options(so => { so.MaxRing = 3; so.FireCannotGoOut = true; so.StartLevel = 5; }));
            sim.Apply(new DebugSetPhase("night"));
            var core = sim.Map.Hearthfire;
            for (int i = 0; i < 6; i++) sim.Apply(new DebugSpawnUnit("knight", core + new Vec2(-6 + 2 * i, -4), 1));
            int made = 0;
            for (int i = 0; i < 200; i++) { float a = i * 0.31f; if (sim.Apply(new DebugSpawnEnemyAt("bone_hound", core + new Vec2(DetMath.Cos(a), DetMath.Sin(a)) * (18f + i % 10), 1, 1f)).Ok) made++; }
            Assert.True(made >= 150, $"{made} hounds");
            G.Run(sim, 20);
            var w = Stopwatch.StartNew();
            const int ticks = 20 * 20;
            for (int t = 0; t < ticks; t++) sim.Tick();
            w.Stop();
            double perTick = w.Elapsed.TotalMilliseconds / ticks;
            output.WriteLine($"200 hounds: {perTick:0.000} ms a tick, {sim.World.Enemies.Count} alive at the end");
            Assert.True(perTick < 8.0, $"{perTick:0.000} ms a tick");
        }
    }
}
