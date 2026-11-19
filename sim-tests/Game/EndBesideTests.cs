using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov (his abbey run 22:30): stone stood still on two belt ends running along the side of his point makers, which feeds nothing (12 Nov:
    /// "to feed it, draw the end into it"), and nothing said so. RenderSnapshot.BuildingEndBeside now flags such a building for its card.
    /// </summary>
    public class EndBesideTests
    {
        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        [Fact]
        public void His_point_makers_are_flagged_until_he_draws_the_ends_into_them()
        {
            string content = Path.Combine(Replays, "2026-11-18-223021-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-223021-abbey.14795.state")), new SimOptions { CrowdSpacingScale = 1f });
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-223021-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            int Flagged()
            {
                var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
                new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
                int n = 0;
                for (int i = 0; i < snap.BuildingCount; i++) if (snap.BuildingEndBeside[i] && sim.Content.Tables.Buildings[snap.BuildingKind[i]].Name == "point_maker") n++;
                return n;
            }
            void RunTo(int tick)
            {
                while (sim.TickCount < tick)
                {
                    while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                    sim.Tick();
                }
            }
            RunTo(17940);                                   // just before he drew the two ends into them
            Assert.Equal(2, Flagged());
            RunTo(18100);
            Assert.Equal(0, Flagged());
        }
    }
}
