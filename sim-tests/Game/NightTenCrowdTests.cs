#nullable enable
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT night10-stuck-runner (map found it on FTT-035): night 10 of the abbey, 250 runners and nothing built, tripped the stuck watch
    /// on a free runner about 18 m south of the fire. Reads the LIVE content, like make sim-on-live-content. The stuck watch throws inside
    /// every rules test (StuckWatchOn), so a stuck monster fails this test where it happens.
    /// </summary>
    public class NightTenCrowdTests
    {
        readonly ITestOutputHelper output;
        public NightTenCrowdTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void Night_ten_of_the_abbey_with_nothing_built_has_nobody_stuck()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.LiveContentDir, "maps", "abbey.json"));
            map.Key = "abbey.json";
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.LiveContentDir), 1, new SimOptions { FireCannotGoOut = true, IgnoreFog = true });
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            while (sim.State.Clock.Day < 10) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            for (int tick = 0; tick < 20 * 150; tick++) sim.Tick();
            output.WriteLine($"night 10: {sim.World.Enemies.Count} enemies alive after 150 s, {sim.World.Stuck.Count} stuck");
            Assert.Empty(sim.World.Stuck);
        }
    }
}
