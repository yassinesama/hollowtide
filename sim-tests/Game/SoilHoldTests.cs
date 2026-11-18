using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov, rules 31 (his abbey run 2026-11-17-224315, day attack of night 4): shooters standing on their dead soil hit his mines over the
    /// rock ridge without leaving it. Now one on foot attacks nothing from its dead soil, and rock or a change of floor stops a ground shot.
    /// </summary>
    public class SoilHoldTests
    {
        readonly ITestOutputHelper output;
        public SoilHoldTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        int BadShots(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-17-224315-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-17-224315-abbey.14261.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-17-224315-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            var w = sim.World;
            var g = w.Grid;
            int bad = 0, shots = 0;
            var kinds = new HashSet<string>();
            for (int t = 0; t < 20 * 240; t++)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type != CoreEvents.EnemyShot && ev.Type != CoreEvents.FireArrow) continue;
                    if (!w.Enemies.TryResolve(ev.Id, out int s)) continue;
                    shots++;
                    var at = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                    Vec2 to = ev.Pos;
                    if (w.Buildings.TryResolve(ev.Other, out int b)) to = w.Buildings.items[b].Pos;
                    if (w.OnDeadSoil(at) || g.level[g.CellOf(at)] != g.level[g.CellOf(to)])
                    {
                        bad++;
                        kinds.Add(sim.Content.Tables.Enemies[w.Enemies.kind[s]].Name);
                    }
                }
            }
            output.WriteLine($"rules {rules}: {shots} shots, {bad} from dead soil or across a floor change, by {string.Join(",", kinds)}");
            return bad;
        }

        [Fact]
        public void His_day_attack_shooters_walk_off_their_soil_and_need_a_line()
        {
            Assert.True(BadShots(World.RulesSoilHold - 1) > 0, "before, they shot from their dead soil or over the ridge");
            Assert.Equal(0, BadShots(World.RulesSoilHold));
        }
    }
}
