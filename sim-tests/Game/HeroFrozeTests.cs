using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (his abbey run 2026-11-17-211245, "my hero can't move"): a belt drawn by hand from one building to another over a belt already
    /// lying between them laid nothing, neither end was a belt, and DoPlaceBelt read slot -1: the throw froze his game.
    /// </summary>
    public class HeroFrozeTests
    {
        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        [Fact]
        public void His_line_between_two_buildings_over_a_belt_is_answered_and_the_game_goes_on()
        {
            string content = Path.Combine(Replays, "2026-11-17-211245-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-17-211245-abbey.26847.state")), new SimOptions { CrowdSpacingScale = 1f });
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-17-211245-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            while (sim.TickCount < 28063)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                sim.Tick();
            }
            var line = (PlaceBelt)CommandLog.Read(new[] { "{\"tick\":28063,\"cmd\":\"PlaceBelt\",\"args\":{\"Points\":[{\"x\":-16.5,\"y\":5.5},{\"x\":-14.5,\"y\":5.5}],\"Reversed\":false,\"PressedOn\":1310741,\"ReleasedOn\":1310742}}" }).Commands[0].cmd;
            var r = sim.Apply(line);
            Assert.True(r.Ok, r.ToString());
            Assert.Null(sim.LastCommandError);
            int tick = sim.TickCount;
            G.Run(sim, 20);
            Assert.Equal(tick + 20, sim.TickCount);
        }
    }
}
