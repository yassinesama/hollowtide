using System;
using Hollowtide.Core;
using Xunit;

namespace Hollowtide.Sim.Tests.Core
{
    /// <summary>A walker wider than a tile keeps its whole body on ground, and falls back to the point road when no wide road exists.</summary>
    public class WideBodyTests
    {
        const float BodyRadius = 1.9f; // a boss just under size 4: from 4 up it tramples and walks the one tile road (Yassine, 8 Nov, "a big boss always has a way")

        static (World w, int big, int small) MakeWorld()
        {
            var t = TinyGame.MakeTables();
            int big = t.Enemies.Count;
            t.Enemies.Add(new EnemyKind { Name = "colossus", Hp = 5000, Speed = 3, Damage = 0, AttacksPerSecond = 1, Radius = BodyRadius });
            var w = new World(t, new WorldOptions { Origin = new Vec2(0, 0), Width = 64, Height = 64, Seed = 7, PathCellSize = 1f });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            return (w, big, TinyGame.Walker);
        }

        static float DistToBox(Vec2 p, float x0, float y0, float x1, float y1)
        {
            float dx = Math.Max(0, Math.Max(x0 - p.x, p.x - x1)), dy = Math.Max(0, Math.Max(y0 - p.y, p.y - y1));
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Walks one enemy toward the goal and returns how close its centre ever came to the lake box.</summary>
        static float ClosestToLake(int kind, out float endY)
        {
            var (w, _, _) = MakeWorld();
            // The lake sits right across the straight line from the spawn to the goal; its east shore at x = 31 runs along that line.
            w.Grid.MarkWater(new[] { new Vec2(14, 10), new Vec2(31, 10), new Vec2(31, 24), new Vec2(14, 24) }, freezes: false);
            w.MarkFlowDirty();
            int id = w.SpawnEnemy(kind, new Vec2(31.5f, 4));
            Assert.NotEqual(0, id);
            var ev = new EventBuffer(4096);
            float closest = float.MaxValue;
            endY = 0;
            for (int i = 0; i < 20 * 25; i++)
            {
                ev.Clear(); w.Step(ev);
                if (!w.Enemies.TryResolve(id, out int s)) break;
                var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                closest = Math.Min(closest, DistToBox(p, 14, 10, 31, 24));
                endY = p.y;
            }
            return closest;
        }

        [Fact]
        public void A_boss_hugging_a_lake_shore_keeps_its_body_on_ground()
        {
            var (_, big, small) = MakeWorld();
            float bossGap = ClosestToLake(big, out float bossEnd);
            float walkerGap = ClosestToLake(small, out _);
            Assert.True(bossEnd > 26, $"the boss should get past the lake (ended at y {bossEnd})");
            // The point road (what every walker took before) passes close enough that a 2 m body would stand over the water.
            Assert.True(walkerGap < BodyRadius, $"the point road should pass within a body's width of the shore ({walkerGap} m, boss {bossGap} m)");
            // Every cell centre within the body is ground, so at most half a cell of body edge can reach over the shore.
            Assert.True(bossGap >= BodyRadius - 0.5f, $"the boss's centre came {bossGap} m from the water with a {BodyRadius} m body");
        }

        [Fact]
        public void A_boss_with_no_wide_road_falls_back_to_the_point_road()
        {
            var (w, big, _) = MakeWorld();
            // A wall of water across the map with a 2 m gap: too narrow for the body, the only way north.
            w.Grid.MarkWater(new[] { new Vec2(0, 16), new Vec2(31, 16), new Vec2(31, 18), new Vec2(0, 18) }, freezes: false);
            w.Grid.MarkWater(new[] { new Vec2(33, 16), new Vec2(64, 16), new Vec2(64, 18), new Vec2(33, 18) }, freezes: false);
            w.MarkFlowDirty();
            int id = w.SpawnEnemy(big, new Vec2(32, 6));
            Assert.NotEqual(0, id);
            TinyGame.Run(w, 20 * 20);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            Assert.True(w.Enemies.y[s] > 20, $"the boss should squeeze through the gap, not stand still (at y {w.Enemies.y[s]})");
        }
    }
}
