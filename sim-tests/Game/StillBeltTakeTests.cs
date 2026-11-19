using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov, rules 43 (his abbey run 2026-11-18-220415: four volley towers beside a stopped belt of wood ending open ran down to half their
    /// shots until he cut the belt at 15780): a tower takes from a belt tile beside it whether the items move or not.
    /// </summary>
    public class StillBeltTakeTests
    {
        readonly ITestOutputHelper output;
        public StillBeltTakeTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        float LeastVolleyShots(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-220415-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-220415-abbey.4762.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-220415-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            while (sim.TickCount < 15770)   // just before he cut the belt
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                int was = sim.TickCount;
                sim.Tick();
                if (sim.TickCount == was) break;
            }
            var w = sim.World; var t = sim.Content.Tables;
            var volleys = Enumerable.Range(0, w.Buildings.High).Where(b => w.Buildings.IsAlive(b) && t.Buildings[w.Buildings.items[b].Kind].Name == "volley_tower").ToList();
            Assert.Equal(4, volleys.Count);
            float least = volleys.Min(b => (float)w.Buildings.items[b].Shots.Sum());
            output.WriteLine($"rules {rules}: tick {sim.TickCount}, the emptiest volley tower holds {least} shots of 40");
            return least;
        }

        [Fact]
        public void His_volley_towers_take_from_the_stopped_belt_beside_them()
        {
            float old = LeastVolleyShots(World.RulesStillTake - 1);
            Assert.True(old <= 25, "before, they ran down beside a belt full of wood");
            float now = LeastVolleyShots(World.RulesNow);
            Assert.True(now >= 36, $"{now} shots");
        }
    }
}
