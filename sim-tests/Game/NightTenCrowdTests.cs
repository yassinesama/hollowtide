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
        public void Night_ten_of_the_abbey_with_nothing_built_has_nobody_stuck() => NightTen(World.RulesNow);

        /// <summary>
        /// 26 Nov, FTT-236 (fight's diagnosis): with the heavy runners in (map 338f3c3b) a slow bone archer walking in the cliff corner near
        /// (21, -26) was shoved back by the night 10 stream for 19 s: rules 97's back line made every shooter give way fully even while it only
        /// walked. From rules 133 a shooter gives way so only while it stands shooting. Before 133 the same night trips the stuck watch.
        /// </summary>
        [Fact]
        public void Before_rules_133_a_walking_archer_was_shoved_back_until_the_watch_tripped()
            => Assert.Throws<System.InvalidOperationException>(() => NightTen(World.RulesNewMonsters - 1));

        void NightTen(int rules)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.LiveContentDir, "maps", "abbey.json"));
            map.Key = "abbey.json";
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.LiveContentDir), 1, new SimOptions { FireCannotGoOut = true, IgnoreFog = true, Rules = rules });
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            while (sim.State.Clock.Day < 10) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            for (int tick = 0; tick < 20 * 150; tick++) sim.Tick();
            output.WriteLine($"rules {rules}, night 10: {sim.World.Enemies.Count} enemies alive after 150 s, {sim.World.Stuck.Count} stuck");
            Assert.Empty(sim.World.Stuck);
        }
    }
}
