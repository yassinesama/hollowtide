using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 63 (Yassine, his 02:05 run: "the runners hit the wall instead of passing through the hole"): a runner piles on a
    /// wall only when the wall closes its way; with a way round within 30 tiles it walks round, and the crowd pressing on the wall's face does
    /// not stop to strike it.
    /// </summary>
    public class RunnersGoRoundTests
    {
        readonly ITestOutputHelper output;
        public RunnersGoRoundTests(ITestOutputHelper o) { output = o; }

        (int strikes, int piled, int past) Night(int rules)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, Rules = rules, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 12;
            Assert.True(sim.Apply(new PlaceWall(new Vec2(h.x - 4, y), new Vec2(h.x + 4, y), "palisade")).Ok);   // 8 m in open ground
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World;
            var mine = new HashSet<int>();
            for (int i = 0; i < 30; i++) mine.Add(w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), new Vec2(h.x - 3 + (i % 6), y + 8 + i / 6), -1));
            int strikes = 0, piled = 0;
            var past = new HashSet<int>();
            for (int t = 0; t < 20 * 25; t++)
            {
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.EnemyStruck && mine.Contains(ev.Id) && w.Walls.TryResolve(ev.Other, out _)) strikes++;
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || !mine.Contains(w.Enemies.IdOf(s))) continue;
                    if (w.PileRow(w.Enemies.IdOf(s)) >= 0) piled++;
                    if (w.Enemies.y[s] < y - 1f) past.Add(w.Enemies.IdOf(s));
                }
            }
            output.WriteLine($"rules {rules}, 30 runners at an 8 m wall in open ground: strikes on it {strikes}, enemy-ticks in the pile {piled}, got past it {past.Count}");
            return (strikes, piled, past.Count);
        }

        [Fact]
        public void With_a_way_round_runners_walk_round_a_short_wall()
        {
            var before = Night(World.RulesPilersGoRound - 1);
            Assert.True(before.strikes > 0, "before, they struck the wall");
            var now = Night(World.RulesNow);
            Assert.Equal(0, now.strikes);
            Assert.Equal(0, now.piled);
            Assert.True(now.past >= 20, $"{now.past} of 30 got round");
        }
    }
}
