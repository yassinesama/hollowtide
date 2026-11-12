using Hollowtide.Core;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Core
{
    // 11 Nov night, Yassine: "When it freezes, the enemies should use the lake to pass instead of still hitting the walls on the way."
    // A ridge splits the map; its one land gap is closed by a fence, and further along a lake cuts it. Frozen, the lake is the open way.
    public class FrozenLakeTests
    {
        readonly ITestOutputHelper output;
        public FrozenLakeTests(ITestOutputHelper output) { this.output = output; }

        static World Ridge(bool breaker, out int[] fence)
        {
            var w = TinyGame.MakeWorld();
            w.Tables.Enemies[TinyGame.Walker].Breaker = breaker;
            w.Grid.MarkMountain(new[] { new Vec2(16, 0), new Vec2(20, 0), new Vec2(20, 28), new Vec2(16, 28) });
            w.Grid.MarkMountain(new[] { new Vec2(16, 36), new Vec2(20, 36), new Vec2(20, 44), new Vec2(16, 44) });
            w.Grid.MarkWater(new[] { new Vec2(16, 44), new Vec2(20, 44), new Vec2(20, 52), new Vec2(16, 52) }, true);
            w.Grid.MarkMountain(new[] { new Vec2(16, 52), new Vec2(20, 52), new Vec2(20, 64), new Vec2(16, 64) });
            fence = w.Line(TinyGame.Fence, new Vec2(18, 28), new Vec2(18, 36));
            w.MarkFlowDirty();
            return w;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Frozen_the_walkers_cross_the_ice_and_leave_the_fence_standing(bool breaker)
        {
            var w = Ridge(breaker, out var fence);
            w.LakesFrozen = true;
            var ids = new int[6];
            for (int i = 0; i < ids.Length; i++) ids[i] = w.SpawnEnemy(TinyGame.Walker, new Vec2(4 + i, 30 + i));
            var ev = new EventBuffer(4096);
            int fenceHits = 0;
            bool onIce = false;
            for (int t = 0; t < 20 * 40; t++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var e in ev.Span)
                    if (e.Type == CoreEvents.Hit && System.Array.IndexOf(fence, e.Id) >= 0) fenceHits++;
                foreach (int id in ids)
                    if (w.Enemies.TryResolve(id, out int s) && w.Enemies.X[s] > 16.5f && w.Enemies.X[s] < 19.5f && w.Enemies.Y[s] > 44f && w.Enemies.Y[s] < 52f) onIce = true;
            }
            output.WriteLine($"breaker {breaker}: fence hits {fenceHits}, crossed the ice {onIce}");
            Assert.True(onIce, "they went over the ice");
            Assert.Equal(0, fenceHits);
        }

        [Fact]
        public void Thawed_the_fence_is_the_only_way_and_they_break_it()
        {
            var w = Ridge(false, out var fence);
            int id = w.SpawnEnemy(TinyGame.Walker, new Vec2(5, 32));
            var ev = new EventBuffer(4096);
            int fenceHits = 0;
            for (int t = 0; t < 20 * 20; t++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var e in ev.Span) if (e.Type == CoreEvents.Hit && System.Array.IndexOf(fence, e.Id) >= 0) fenceHits++;
            }
            Assert.True(fenceHits > 0, "with open water the fence is the way through");
        }
    }
}
