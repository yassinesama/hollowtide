using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // His 23:05 game on Mountain hold (8 Nov): near the end three bone hounds and a rift ox stood still on the west bank by the river's ford
    // (the two ford tiles at (-6.5, 26.5) and (-5.5, 26.5)), river on their east and south. No enemy stays stuck (DESIGN.md, 8 Nov evening).
    public class FordTests
    {
        static Hollowtide.Game.Sim Hold()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugSetPhase("night"));                                           // no sunburn
            G.Run(sim, 2);
            return sim;
        }

        /// <summary>Spawns one of a kind at pos and runs up to the given seconds; how far it ever got from where it stood, and its last place.</summary>
        static (float moved, Vec2 last, bool alive) Walk(Hollowtide.Game.Sim sim, string kind, Vec2 pos, float seconds)
        {
            var w = sim.World;
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), pos, -1);
            float moved = 0;
            var last = pos;
            for (int t = 0; t < seconds * 20; t++)
            {
                sim.Tick();
                if (!w.Enemies.TryResolve(id, out int s)) return (moved, last, false);
                last = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                moved = System.Math.Max(moved, Vec2.Dist(last, pos));
            }
            return (moved, last, true);
        }

        public static IEnumerable<object[]> Spots()
        {
            foreach (var kind in new[] { "runner", "bone_hound", "rift_ox" })
                foreach (var at in new[] { (-6.0f, 28.0f), (-6.5f, 28.5f), (-6.9f, 30.9f), (-7.5f, 26.5f), (-6.5f, 26.5f), (-4.0f, 28.0f), (-3.5f, 26.5f) })
                    yield return new object[] { kind, at.Item1, at.Item2 };
        }


        [Theory]
        [MemberData(nameof(Spots))]
        public void A_walker_by_the_ford_walks_on(string kind, float x, float y)
        {
            var sim = Hold();
            var (moved, last, alive) = Walk(sim, kind, new Vec2(x, y), 20);
            Assert.True(!alive || moved > 4f, $"{kind} from ({x}, {y}) got only {moved:0.0} m in 20 s, last at {last}");
        }

        /// <summary>Spawns these on the west bank and counts how many ever stood on the east bank (x past -4) within the seconds.</summary>
        static (int crossed, int spawned) Cross(Hollowtide.Game.Sim sim, string kind, int count, float seconds)
        {
            var w = sim.World;
            var ids = new List<int>();
            for (int i = 0; i < count; i++) ids.Add(w.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), new Vec2(-8.5f - (i % 4), 27.5f + i / 4), -1));
            var over = new HashSet<int>();
            for (int t = 0; t < seconds * 20; t++)
            {
                sim.Tick();
                foreach (int id in ids) if (w.Enemies.TryResolve(id, out int s) && w.Enemies.X[s] > -4f) over.Add(id);
            }
            return (over.Count, ids.Count);
        }

        [Fact]
        public void A_hound_hunting_across_the_river_goes_round_by_the_ford()
        {
            var (crossed, _) = Cross(Hold(), "bone_hound", 1, 20);
            Assert.Equal(1, crossed);
        }

        [Fact]
        public void A_crowd_queueing_at_the_ford_all_gets_over()
        {
            var (crossed, spawned) = Cross(Hold(), "runner", 16, 40);
            Assert.True(crossed >= spawned - 1, $"{crossed} of {spawned} crossed");
        }

        [Fact]
        public void A_wall_across_the_ford_mouth_is_broken_or_walked_round_not_waited_at()
        {
            var sim = Hold();
            sim.Apply(new DebugGive("wood", 500));
            var wall = sim.Apply(new PlaceWall(new Vec2(-4f, 25f), new Vec2(-4f, 29f), "palisade"));   // the east mouth, across the way out
            Assert.True(wall.Ok, wall.ToString());
            G.Run(sim, 20 * 5);
            var (crossed, spawned) = Cross(sim, "runner", 8, 60);
            Assert.True(crossed >= 1, $"{crossed} of {spawned} got past the wall");
        }

        [Fact]
        public void A_building_on_the_ford_is_broken_not_waited_at()
        {
            var sim = Hold();
            sim.Apply(new DebugGive("wood", 500));
            var put = sim.Apply(new PlaceBuilding("belt_junction", new Vec2(-5.5f, 26.5f), 0));       // right on a ford tile
            if (!put.Ok) return;                                                                      // a ford takes no building: nothing to wait at
            G.Run(sim, 20 * 5);
            var (crossed, spawned) = Cross(sim, "runner", 8, 60);
            Assert.True(crossed >= 1, $"{crossed} of {spawned} got past the junction on the ford");
        }

        [Fact]
        public void A_soldier_standing_in_the_ford_is_fought_not_waited_at()
        {
            var sim = Hold();
            sim.Apply(new DebugSpawnUnit("knight", new Vec2(-6.0f, 26.5f), 1));
            G.Run(sim, 2);
            var (crossed, spawned) = Cross(sim, "runner", 12, 60);
            var u = sim.State.Units;
            bool knightAlive = Enumerable.Range(0, u.High).Any(s => u.IsAlive(s) && !u.Special[s]);
            Assert.True(crossed >= 1 || knightAlive, $"{crossed} of {spawned} crossed");
            Assert.True(crossed >= 1 || Enumerable.Range(0, u.High).All(s => !u.IsAlive(s) || u.Special[s] || u.Hp[s] < u.MaxHp[s]), "the runners fought the knight");
        }
    }
}
