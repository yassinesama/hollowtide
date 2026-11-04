using Hollowtide.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Core
{
    public class MountainTests
    {
        /// <summary>A ridge from top to bottom at x 16 to 20 with one gap at y 40 to 46.</summary>
        static World Ridge()
        {
            var w = TinyGame.MakeWorld();
            w.Grid.MarkMountain(new[] { new Vec2(16, 0), new Vec2(20, 0), new Vec2(20, 40), new Vec2(16, 40) });
            w.Grid.MarkMountain(new[] { new Vec2(16, 46), new Vec2(20, 46), new Vec2(20, 64), new Vec2(16, 64) });
            w.MarkFlowDirty();
            return w;
        }

        [Fact]
        public void Walkers_go_through_the_gap_and_fliers_straight_over()
        {
            var w = Ridge();
            int walker = w.SpawnEnemy(TinyGame.Walker, new Vec2(5, 32));
            int flier = w.SpawnEnemy(TinyGame.Flier, new Vec2(5, 30));
            var ev = new EventBuffer(4096);
            float walkerMinY = float.MaxValue, flierMaxY = float.MinValue;
            bool walkerArrived = false;
            for (int t = 0; t < 20 * 40; t++)
            {
                ev.Clear(); w.Step(ev);
                if (w.Enemies.TryResolve(walker, out int ws))
                {
                    float x = w.Enemies.X[ws], y = w.Enemies.Y[ws];
                    if (x > 16.2f && x < 19.8f) walkerMinY = System.Math.Min(walkerMinY, y);
                    if (Vec2.Dist(new Vec2(x, y), new Vec2(32, 32)) < 4f) walkerArrived = true;
                }
                if (w.Enemies.TryResolve(flier, out int fs) && w.Enemies.X[fs] > 16.2f && w.Enemies.X[fs] < 19.8f) flierMaxY = System.Math.Max(flierMaxY, w.Enemies.Y[fs]);
            }
            Assert.True(walkerMinY >= 39.5f, $"the walker crossed the ridge at y {walkerMinY}, not in the gap");
            Assert.True(walkerArrived, "the walker reached the goal through the gap");
            Assert.True(flierMaxY < 36f, $"the flier flew straight over at y {flierMaxY}");
            int c = w.Grid.CellOf(new Vec2(18, 20));
            Assert.Equal(FlowField.Unreachable, w.Flow.Distance[c]);           // no road over the rock, however long the way round
            w.LakesFrozen = true;
            Assert.Equal(Grid.Mountain, w.Grid.TerrainAt(new Vec2(18, 20)));  // winter changes nothing
        }

        [Fact]
        public void A_ghost_passes_a_fence_but_not_the_rock()
        {
            var t = TinyGame.MakeTables();
            t.Enemies.Add(new EnemyKind { Name = "ghost", Hp = 30, Speed = 4, Damage = 5, AttacksPerSecond = 1, Ethereal = true });
            int ghostKind = t.Enemies.Count - 1;
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            w.Grid.MarkMountain(new[] { new Vec2(16, 0), new Vec2(20, 0), new Vec2(20, 40), new Vec2(16, 40) });
            w.Grid.MarkMountain(new[] { new Vec2(16, 46), new Vec2(20, 46), new Vec2(20, 64), new Vec2(16, 64) });
            int fence = w.AddWall(TinyGame.Fence, new Vec2(18, 40), new Vec2(18, 46));   // the gap fenced off
            w.MarkFlowDirty();
            int ghost = w.SpawnEnemy(ghostKind, new Vec2(5, 32));
            var ev = new EventBuffer(4096);
            float minY = float.MaxValue;
            bool arrived = false;
            for (int i = 0; i < 20 * 40; i++)
            {
                ev.Clear(); w.Step(ev);
                if (!w.Enemies.TryResolve(ghost, out int gs)) break;
                float x = w.Enemies.X[gs], y = w.Enemies.Y[gs];
                if (x > 16.2f && x < 19.8f) minY = System.Math.Min(minY, y);
                if (Vec2.Dist(new Vec2(x, y), new Vec2(32, 32)) < 4f) arrived = true;
            }
            Assert.True(minY >= 39.5f, $"the ghost crossed the rock at y {minY}");
            Assert.True(arrived, "the ghost reached the goal through the fenced gap");
            w.Walls.TryResolve(fence, out int fs);
            Assert.Equal(w.Walls.Items[fs].MaxHp, w.Walls.Items[fs].Hp);       // passed through it, did not break it
        }

        [Fact]
        public void Nothing_is_built_on_a_mountain_and_no_belt_or_wall_crosses_one()
        {
            var w = Ridge();
            Assert.Equal("blocked", w.CheckBuilding(TinyGame.Tower, new Vec2(18, 20), out _));
            Assert.Equal("blocked", w.CheckBelt(new System.Collections.Generic.List<Vec2> { new Vec2(10, 20), new Vec2(26, 20) }, out _));
            Assert.Null(w.CheckBelt(new System.Collections.Generic.List<Vec2> { new Vec2(10, 43), new Vec2(26, 43) }, out _)); // through the gap
            Assert.Equal("blocked", w.CheckWall(TinyGame.Fence, new Vec2(10, 20), new Vec2(26, 20)));
        }
    }
}
