using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, game design: on the valley in winter runners took a shore lane beside a fence end, not the ice. The reference scene is content's
    // test-frozen-lake map: a rock ridge edge to edge at y -2..2, its one land gap (x -20..-16) closed by a palisade that runs into the rock at
    // both ends, and a lake (x 4..20, y -8..8) cutting the ridge. Rift north at (0,24), fire south at (0,-22). Frozen, the ice is the way and the
    // fence stands; thawed, the fence is the only way and they break it.
    public class FrozenLakeMapTests
    {
        readonly ITestOutputHelper output;
        public FrozenLakeMapTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Lake(bool frozen, out HashSet<int> fence)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-frozen-lake.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugSetSeason(frozen ? "winter" : "summer")).Ok);
            sim.Apply(new DebugSetPhase("night"));                                                  // no sunburn
            G.Run(sim, 2);
            Assert.Equal(frozen, sim.World.LakesFrozen);
            var b = sim.World.Walls;
            fence = new HashSet<int>(Enumerable.Range(0, b.High)
                .Where(s => b.IsAlive(s) && b.Items[s].From.x > -20.5f && b.Items[s].To.x < -15.5f && System.Math.Abs(b.Items[s].From.y) < 0.5f)
                .Select(s => b.Items[s].Id));
            Assert.NotEmpty(fence);
            return sim;
        }

        /// <summary>Spawns a crowd at the rift and runs the seconds: hits on the fence, how many stood on the lake, how many got south of the ridge.</summary>
        static (int fenceHits, int onIce, int south, int spawned) Run(Hollowtide.Game.Sim sim, HashSet<int> fence, string kind, int count, float seconds)
        {
            var w = sim.World;
            var ids = new List<int>();
            for (int i = 0; i < count; i++) ids.Add(w.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), new Vec2(-2f + (i % 4), 23f + i / 4), -1));
            int hits = 0;
            var ice = new HashSet<int>();
            var south = new HashSet<int>();
            for (int t = 0; t < seconds * 20; t++)
            {
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Hit && fence.Contains(e.Id)) hits++;
                foreach (int id in ids)
                {
                    if (!w.Enemies.TryResolve(id, out int s)) continue;
                    float x = w.Enemies.X[s], y = w.Enemies.Y[s];
                    if (x > 4f && x < 20f && y > -8f && y < 8f) ice.Add(id);
                    if (y < -3f) south.Add(id);
                }
            }
            return (hits, ice.Count, south.Count, ids.Count);
        }

        [Theory]
        [InlineData("runner")]
        [InlineData("husk")]
        public void Frozen_they_cross_the_ice_and_leave_the_fence_standing(string kind)
        {
            var sim = Lake(true, out var fence);
            var (hits, onIce, south, spawned) = Run(sim, fence, kind, 8, 40);
            output.WriteLine($"frozen {kind}: fence hits {hits}, on the ice {onIce}/{spawned}, south of the ridge {south}/{spawned}");
            Assert.Equal(0, hits);
            Assert.True(onIce >= spawned - 1, $"{onIce} of {spawned} went over the ice");
            Assert.True(south >= spawned - 1, $"{south} of {spawned} got past the ridge");
        }

        [Theory]
        [InlineData("runner")]
        [InlineData("husk")]
        public void Thawed_the_fence_is_the_only_way_and_they_break_it(string kind)
        {
            var sim = Lake(false, out var fence);
            var (hits, onIce, _, spawned) = Run(sim, fence, kind, 8, 60);
            output.WriteLine($"thawed {kind}: fence hits {hits}, in the lake {onIce}/{spawned}");
            Assert.Equal(0, onIce);
            Assert.True(hits > 0, "with open water the fence is the way through");
        }
    }
}
