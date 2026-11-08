using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov, "Big bosses trample trees", from Yassine's night 4 picture: the size 6 colossus stood still on Mountain hold's north
    // road between the cliff and the forest, a tree through its body.
    public class TrampleTests
    {
        static Hollowtide.Game.Sim MountainHold()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("Night"));
            return sim;
        }

        [Fact]
        public void The_colossus_treads_through_the_north_road_of_mountain_hold_instead_of_standing_stuck()
        {
            var sim = MountainHold();
            int kind = sim.Content.Tables.FindEnemy("skull_colossus");
            int id = sim.World.SpawnEnemy(kind, new Vec2(-6, 20), -1);                          // where it stood still in his picture's road
            Assert.NotEqual(0, id);
            int trampled = 0;
            for (int t = 0; t < 20 * 40; t++)
                foreach (var e in G.Run(sim, 1)) if (e.Type == CoreEvents.TreeTrampled && e.Other == id) trampled++;
            Assert.True(sim.World.Enemies.TryResolve(id, out int s));
            Assert.True(sim.World.Enemies.Y[s] < 5f, $"it should be well down the road by now, it is at y {sim.World.Enemies.Y[s]:0.0}");
            Assert.True(trampled > 0, "it trod trees down on the way");
        }

        [Fact]
        public void A_small_walker_does_not_trample()
        {
            var sim = MountainHold();
            int trees = sim.World.Nodes.Count;
            sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(-6, 20), -1);
            Assert.DoesNotContain(G.Run(sim, 20 * 20), e => e.Type == CoreEvents.TreeTrampled);
        }
    }
}
