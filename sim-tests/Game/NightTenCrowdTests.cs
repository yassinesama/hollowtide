#nullable enable
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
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
        /// FTT-242 (pin-night10-test): that night is pinned, sim-tests/fixtures/night10-abbey-wave.json (abbey's night 10 as committed at
        /// d61eb408, before map's FTT-213 rats), so a new live wave cannot move the case. FTT-285: the map too, sim-tests/fixtures/night10-abbey-map.json
        /// (the abbey before the grey floor opened its thin rock rims); the rest is the live content.
        /// </summary>
        [Fact]
        public void Before_rules_133_a_walking_archer_was_shoved_back_until_the_watch_tripped()
        {
            var tripped = Assert.Throws<System.InvalidOperationException>(() => NightTen(World.RulesNewMonsters - 1, PinnedNight()));
            output.WriteLine(tripped.Message);
            Assert.StartsWith("stuck watch:", tripped.Message);
        }

        /// <summary>
        /// 27 Nov, FTT-327: the pinned case's shield giants as they were too (sim-tests/fixtures/shield-giant-before-ftt294.json). FTT-294 made
        /// them a third as many, faster, with three times the life and a dome 8 tiles round; the eight of the pinned wave then sheltered the
        /// stream differently and the archer was never shoved back (0 stuck on rules 132).
        /// </summary>
        static void PinOldGiant(ContentSet c)
        {
            var row = (JObject)c.Enemies["shield_husk"]!;
            foreach (var p in JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "shield-giant-before-ftt294.json"))).Properties())
                if (!p.Name.StartsWith("_")) row[p.Name] = p.Value;
        }

        /// <summary>The pinned night 10 wave (see above).</summary>
        static JObject PinnedNight() => JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "night10-abbey-wave.json")));

        void NightTen(int rules, JObject? night = null)
        {
            // FTT-285: the pinned case also plays the abbey as it was then (night10-abbey-map.json); the live case the live abbey.
            var text = File.ReadAllText(night != null ? Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "night10-abbey-map.json") : Path.Combine(Fixtures.LiveContentDir, "maps", "abbey.json"));
            if (night != null)
            {
                var m = JObject.Parse(text);
                var nights = (JArray)m["waves"]!["nights"]!;
                var ten = nights.First(n => (int)n["night"]! == 10);
                ten.Replace(night);
                text = m.ToString();
            }
            var map = MapData.FromJson(text, "abbey.json");
            map.Key = "abbey.json";
            var content = ContentSet.FromDirectory(Fixtures.LiveContentDir);
            if (night != null) PinOldGiant(content);
            var sim = Hollowtide.Game.Sim.Create(map, content, 1, new SimOptions { FireCannotGoOut = true, IgnoreFog = true, Rules = rules });
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            while (sim.State.Clock.Day < 10) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            for (int tick = 0; tick < 20 * 150; tick++) sim.Tick();
            output.WriteLine($"rules {rules}, night 10: {sim.World.Enemies.Count} enemies alive after 150 s, {sim.World.Stuck.Count} stuck");
            Assert.Empty(sim.World.Stuck);
        }
    }
}
