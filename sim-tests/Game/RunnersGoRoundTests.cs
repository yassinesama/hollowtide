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
    
        /// <summary>
        /// His night 2 (02:05 run, state 5238): the short palisade at (16..24, -32) closes the pass (rock at both ends), so they pile; when
        /// a piece breaks at (23.5, -32) the archers walk through the hole, and so must the runners, out of their pile.
        /// </summary>
        (int through, int piledAfter) ThroughHisHole(int rules)
        {
            string replays = System.IO.Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");
            string content = System.IO.Path.Combine(replays, "2026-11-19-020635-abbey-content");
            var map = MapData.FromFile(System.IO.Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), System.IO.File.ReadAllBytes(System.IO.Path.Combine(replays, "2026-11-19-020635-abbey.5238.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules; sim.World.MarkFlowDirty();
            var cmds = CommandLog.Read(System.IO.File.ReadAllLines(System.IO.Path.Combine(replays, "2026-11-19-020635-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            var w = sim.World; int runner = sim.Content.Tables.FindEnemy("runner");
            var prev = new Dictionary<int, Vec2>();
            var through = new HashSet<int>();
            int holeAt = -1, piledAfter = 0;
            var nearAfter = new HashSet<int>();
            while (sim.TickCount < 9600)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                int was = sim.TickCount;
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.WallDestroyed && ev.Pos.y > -33f && ev.Pos.y < -31f && ev.Pos.x > 15f && ev.Pos.x < 25f && holeAt < 0) holeAt = sim.TickCount;
                if (sim.TickCount == was) break;
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || w.Enemies.kind[s] != runner) continue;
                    int id = w.Enemies.IdOf(s);
                    var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                    if (holeAt > 0 && w.PileRow(id) >= 0) piledAfter++;
                    if (holeAt > 0 && p.y > -32f && p.y < -26f && p.x > 14f && p.x < 27f) nearAfter.Add(id);
                    if (prev.TryGetValue(id, out var q) && q.y > -32f && p.y <= -32f && p.x > 15f && p.x < 25f) through.Add(id);
                    prev[id] = p;
                }
            }
            output.WriteLine($"rules {rules}, his night 2: first piece of that wall down at tick {holeAt}, runners through its line at (16..24, -32) by tick 9600: {through.Count}; after the hole, runner-ticks in a pile {piledAfter}, runners north of it within 6 m {nearAfter.Count}");
            return (through.Count, piledAfter);
        }

        [Fact]
        public void On_his_night_2_runners_take_the_hole_the_archers_took()
        {
            // How many get through depends on his towers too (from rules 69 the archers shoot the towers and the runners die on the way):
            // the rule is that none stays in its pile once the hole is open.
            var before = ThroughHisHole(World.RulesPilersGoRound - 1);
            var now = ThroughHisHole(World.RulesNow);
            Assert.True(before.piledAfter > 500, $"before, {before.piledAfter} runner-ticks in a pile after the hole");
            Assert.Equal(0, now.piledAfter);
            Assert.True(now.through > before.through, $"{now.through} through now, {before.through} before");
        }
    }
}
