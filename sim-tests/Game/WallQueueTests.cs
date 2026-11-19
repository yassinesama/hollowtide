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

        /// <summary>A crowd of this kind sent in file at the stone wall under this rules level, waves off: pieces hit, enemy-seconds stood still not attacking.</summary>
        (int pieces, int stuck) Crowd(string kindName, int count, int rules)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var c = G.Content();
            c.Buildings["hearthfire"]["tiles"] = 4;   // the fire of the measured scene (content fd9a7de made it 6; the crowd's file starts beside it)
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            sim.World.Rules = rules;
            sim.Apply(new DebugWaveMultiplier(0));   // the crowd under test only (15 Nov: with content's runners x3 the night's own wave filled the wall)
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugGive("wood", 3000)); sim.Apply(new DebugGive("plank", 1000)); sim.Apply(new DebugGive("block", 500));   // 18 Nov: content 6453624d, a stone tile is wood, plank and block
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
            for (int t = 0; t < 20 * 15; t++)
            {
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Hit && walls.Contains(e.Id)) hitPieces.Add(e.Id);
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
            return (hitPieces.Count, stuck);
        }

        [Theory]
        [InlineData("husk", 32)]
        [InlineData("golem", 16)]
        [InlineData("runner", 60)]
        public void A_crowd_at_a_full_wall_piece_spreads_to_the_pieces_beside_it(string kindName, int count)
        {
            // 14 Nov: measured with the night's wave as part of the crowd; 15 Nov, content's runners x3 made that wave the test: now the same crowd,
            // waves off, before the wall stand-off (level 10) and today: the stand-off must not make the queue worse.
            var before = Crowd(kindName, count, World.RulesWallStandOff - 1);
            var now = Crowd(kindName, count, World.RulesPile - 1);   // 19 Nov: from rules 51 runners pile and climb a full piece instead of spreading (RunnerPileTests)
            output.WriteLine($"{kindName} x{count}: pieces hit {before.pieces} then {now.pieces}, enemy-seconds stood still not attacking {before.stuck} then {now.stuck}");
            // Measured 15 Nov, waves off, stood still level 10 then 11: runners x60 43 then 73, golems x16 33 then 51, husks x32 23 then 26; pieces hit 14 then 16, 4 and 4, 8 and 9. Held off the line the crowd spreads along the wall and more strike (30 runners: 7 then 14 strikers); shift-game-design kept the spread (15 Nov), so only the spread is asserted.
            Assert.True(now.pieces >= before.pieces, $"only {now.pieces} pieces hit ({before.pieces} under level 10)");
        }

        /// <summary>
        /// 14 Nov, Yassine (shot 14-04-59, HisBuilds 16): "I don't want them to appear going through the wall, the wall should have a hit box". From rules
        /// level 11 an enemy's edge stays 0.4 m off the wall's line, the crowd pressed against it included, and it still strikes the wall from there
        /// (the first try, parked on 14 Nov, kept them off and they stopped striking: every place that decides to strike looks 0.5 m further now).
        /// </summary>
        [Theory]
        [InlineData("runner", 30, World.RulesWallStandOff - 1, false)]
        [InlineData("runner", 30, World.RulesWallStandOff, true)]
        [InlineData("husk", 16, World.RulesWallStandOff - 1, false)]
        [InlineData("husk", 16, World.RulesWallStandOff, true)]
        [InlineData("golem", 8, World.RulesWallStandOff, true)]
        public void Bodies_stand_off_the_wall_line_and_still_break_it(string kindName, int count, int rules, bool off)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            sim.World.Rules = rules;
            sim.Apply(new DebugWaveMultiplier(0));   // the crowd under test only (15 Nov: with content's runners x3 the night's own wave filled the wall)
            sim.Apply(new DebugSetPhase("night"));
            sim.Apply(new DebugGive("wood", 3000)); sim.Apply(new DebugGive("plank", 1000)); sim.Apply(new DebugGive("block", 500));   // 18 Nov: content 6453624d, a stone tile is wood, plank and block
            Assert.True(sim.Apply(new PlaceWall(new Vec2(-10, -12), new Vec2(10, -12), "stone")).Ok);
            G.Run(sim, 20 * 10);
            var w = sim.World;
            var walls = new HashSet<int>();
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) walls.Add(w.Walls.Items[s].Id);
            int kind = sim.Content.Tables.FindEnemy(kindName);
            for (int i = 0; i < count; i++) w.SpawnEnemy(kind, new Vec2(0.5f, -4f + i * 0.6f), -1);
            float nearest = float.MaxValue;
            int hits = 0;
            for (int t = 0; t < 20 * 15; t++)
            {
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Hit && walls.Contains(e.Id)) hits++;
                for (int s = 0; s < w.Enemies.High; s++)
                    if (w.Enemies.IsAlive(s) && w.Enemies.Y[s] > -12f && System.Math.Abs(w.Enemies.X[s]) < 9f)   // the night's own wave too, each by its own size
                        nearest = System.Math.Min(nearest, w.Enemies.Y[s] + 12f - sim.Content.Tables.Enemies[w.Enemies.Kind[s]].Radius);
            }
            output.WriteLine($"{kindName} rules {rules}: nearest body edge to the wall line {nearest:0.00} m, hits on the wall {hits}");
            Assert.Equal(off, nearest >= 0.4f - 0.02f);
            Assert.True(hits >= count, $"{hits} hits on the wall in 15 s from {count} {kindName}s");
        }
    }
}
