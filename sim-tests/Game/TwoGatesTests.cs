using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-147: the two gates map (content/maps/two-gates.json, read from the live content) loads with its two rifts and plays night 1:
    /// the night's wave comes from the east rift only (the sheet's schedule alternates the sides, west has night 2).
    /// </summary>
    public class TwoGatesTests
    {
        [Fact]
        public void Night_one_comes_from_the_east_rift_only()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.LiveContentDir, "maps", "two-gates.json"));
            map.Key = "two-gates.json";
            Assert.Equal(new[] { "rift_east", "rift_west" }, map.Rifts.Select(r => r.Name).OrderBy(n => n).ToArray());
            var east = map.Rifts.Single(r => r.Name == "rift_east").Pos;
            var west = map.Rifts.Single(r => r.Name == "rift_west").Pos;
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.LiveContentDir), 1, new SimOptions { FireCannotGoOut = true, IgnoreFog = true });
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            for (int g = 0; g < 20 * 1200 && sim.State.Clock.Phase != Phase.Night; g++) sim.Tick();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            G.Run(sim, 20 * 20);
            var w = sim.World;
            int fromEast = 0, fromWest = 0;
            for (int s = 0; s < w.Enemies.High; s++)
            {
                if (!w.Enemies.IsAlive(s)) continue;
                var at = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                if (Vec2.Dist(at, east) < Vec2.Dist(at, west)) fromEast++; else fromWest++;
            }
            Assert.True(fromEast > 0, "night 1 sent nobody");
            Assert.Equal(0, fromWest);
        }
    }
}
