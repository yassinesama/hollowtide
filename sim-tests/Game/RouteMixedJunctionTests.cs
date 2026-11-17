using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov (ui's guided-stone seed 8 bench, tick 1080): the combiner's east side gives arrows into the start of the wood row at y 7.5, which
    /// runs into the junction at (5.5,7.5) where the wood trunk comes down. Asked for a belt from the combiner to its first tower, the route
    /// offered that junction: wood and arrows mixed, a newcomer following it fed the tower wood. Now it offers only what the combiner alone feeds.
    /// </summary>
    public class RouteMixedJunctionTests
    {
        [Fact]
        public void The_route_from_a_maker_never_offers_a_junction_another_belt_feeds_too()
        {
            var lines = File.ReadAllLines(Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", "2026-11-17-guided-stone-seed8-mixed-junction.jsonl"));
            var cut = lines.Where(l => !l.Contains("\"tick\"") || int.Parse(l.Split(':')[1].Split(',')[0]) <= 1080).ToArray();
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "guided-stone.json"));
            var sim = Hollowtide.Game.Sim.Resume(map, G.RealContent(), string.Join("\n", cut) + "\n", new SimOptions());
            var b = sim.World.Buildings;
            int comb = 0, tower = 0;
            for (int i = 0; i < b.High; i++)
                if (b.IsAlive(i))
                {
                    string n = sim.State.BuildingKindName(b.Items[i].Kind);
                    if (n == "combiner") comb = b.Items[i].Id;
                    if (n == "arrow_tower") tower = b.Items[i].Id;
                }
            Assert.NotEqual(0, comb); Assert.NotEqual(0, tower);
            var r = sim.RouteBelt(comb, tower);
            Assert.Equal("no_output", r.Reason);
            Assert.False(r.OutputAt.Equals(new Vec2(5.5f, 7.5f)), $"offered the trunk's junction at {r.OutputAt}");
            int cell = sim.World.Grid.CellOf(r.OutputAt);
            var js = new System.Collections.Generic.List<int>(); var cs = new System.Collections.Generic.List<int>();
            sim.World.PureOutputNetwork(comb, js, cs);
            Assert.True(cs.Contains(cell) || js.Contains(r.OutputTo), $"{r.OutputAt} is fed by the combiner alone");
        }
    }
}
