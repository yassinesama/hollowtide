using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov (Yassine): enemies queued behind the ones breaking a wall piece stood waiting; a piece takes 4 attackers (maxAttackersPerEdge).
    // On test-cliff-ramp's low ground: a stone wall across x -10..10 at y -12, the fire south at (0, -20), a crowd of husks just north of it.
    public class WallQueueTests
    {
        readonly ITestOutputHelper output;
        public WallQueueTests(ITestOutputHelper output) { this.output = output; }

        [Theory]
        [InlineData("husk", 16)]
        [InlineData("golem", 8)]
        [InlineData("runner", 30)]
        public void A_crowd_at_a_full_wall_piece_spreads_to_the_pieces_beside_it(string kindName, int count)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugGive("block", 500));
            Assert.True(sim.Apply(new PlaceWall(new Vec2(-10, -12), new Vec2(10, -12), "stone")).Ok);
            G.Run(sim, 20 * 10);
            var walls = new HashSet<int>();
            var b = sim.World.Walls;
            for (int s = 0; s < b.High; s++) if (b.IsAlive(s)) walls.Add(b.Items[s].Id);
            var w = sim.World;
            int kind = sim.Content.Tables.FindEnemy(kindName);
            for (int i = 0; i < count; i++) w.SpawnEnemy(kind, new Vec2(0.5f, -4f + i * 0.6f), -1);   // in file, as down a ramp
            var last = new Dictionary<int, Vec2>();
            int stuck = 0;
            var hitPieces = new HashSet<int>();
            int idleTicks = 0;   // waiting at a piece with its fill of attackers (maxAttackersPerEdge)
            for (int t = 0; t < 20 * 15; t++)
            {
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Hit && walls.Contains(e.Id)) hitPieces.Add(e.Id);
                for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && w.Enemies.State[s] == (byte)EnemyState.Idle) idleTicks++;
                if (t % 20 == 0)
                    for (int s = 0; s < w.Enemies.High; s++)
                    {
                        if (!w.Enemies.IsAlive(s)) continue;
                        var p = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                        int id = w.Enemies.IdOf(s);
                        if (last.TryGetValue(id, out var q) && Vec2.Dist(p, q) < 0.2f && w.Enemies.State[s] != (byte)EnemyState.Attacking) stuck++;
                        last[id] = p;
                    }
            }
            output.WriteLine($"{kindName}: pieces hit {hitPieces.Count}, enemy-ticks idle {idleTicks}, enemy-seconds stood still not attacking {stuck}");
            // Measured 14 Nov, enemy-seconds stood still (not attacking) before the change: husk 200, golem 178, runner 286; after: 95, 73, 129.
            Assert.True(stuck <= 150, $"{stuck} enemy-seconds stood waiting behind the breakers");
            Assert.True(hitPieces.Count >= 12, $"only {hitPieces.Count} pieces hit: the crowd queued at a few");
        }
    }
}
