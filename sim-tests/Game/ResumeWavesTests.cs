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
    /// 18 Nov (content tuning nights 5 to 9 against his saved base, night-from-state): a resumed state plays the nights of the map it is resumed
    /// with, not the schedule saved in it (before, cutting a night to a tenth changed nothing).
    /// </summary>
    public class ResumeWavesTests
    {
        readonly ITestOutputHelper output;
        public ResumeWavesTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        (int spawned, Hollowtide.Game.Sim sim) NextNight(bool cut)
        {
            string content = Path.Combine(Replays, "2026-11-18-223021-abbey-content");
            var json = JObject.Parse(File.ReadAllText(Path.Combine(content, "maps", "abbey.json")));
            if (cut)
                foreach (var row in json.SelectTokens("$.waves.nights[*].byRift.*[*]").OfType<JObject>()) row["count"] = 1;
            var map = MapData.FromJson(json.ToString(), "abbey");
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-223021-abbey.11276.state")), new SimOptions { CrowdSpacingScale = 1f });
            int survived = sim.State.NightsSurvived;
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int e = 0; e < sim.World.Enemies.High; e++) if (sim.World.Enemies.IsAlive(e)) seen.Add(sim.World.Enemies.IdOf(e));
            int before = seen.Count;
            for (int t = 0; t < 20 * 900 && sim.State.NightsSurvived == survived && sim.State.Outcome == Outcome.Running; t++)
            {
                int was = sim.TickCount;
                sim.Tick();
                for (int e = 0; e < sim.World.Enemies.High; e++) if (sim.World.Enemies.IsAlive(e)) seen.Add(sim.World.Enemies.IdOf(e));
                if (sim.TickCount == was) break;
            }
            int spawned = seen.Count - before;
            output.WriteLine($"{(cut ? "every row cut to 1" : "as written")}: {spawned} came out by the next dawn (tick {sim.TickCount}, day {sim.State.Clock.Day}, {sim.State.Clock.Phase}, nights survived {sim.State.NightsSurvived})");
            return (spawned, sim);
        }

        [Fact]
        public void A_resumed_state_plays_the_nights_of_the_map_it_is_resumed_with()
        {
            var full = NextNight(false);
            var cut = NextNight(true);
            Assert.True(cut.spawned * 4 < full.spawned, $"{cut.spawned} with every row at 1, {full.spawned} as written");
        }
    }
}
