using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov, rules 44 (Yassine, his abbey run 22:30: "the ox always charges to finish walls he already passed"): an ox charges only what
    /// stands in its way; through a line, it goes on. Still never a plain blow on a wall with its charge ready (rules 38).
    /// </summary>
    public class OxAheadTests
    {
        readonly ITestOutputHelper output;
        public OxAheadTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        (int crossed, int charges, int readyBlows) His(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-223021-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-223021-abbey.11276.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            sim.World.MarkFlowDirty();
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-223021-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            var w = sim.World; var t = sim.Content.Tables;
            // Which side of each wall piece's line an ox stood on when it first came within 10 m of it.
            var firstSide = new Dictionary<(int ox, int wall), int>();
            int Side(Vec2 p, in Wall wl) => System.Math.Abs(wl.To.x - wl.From.x) > System.Math.Abs(wl.To.y - wl.From.y) ? System.Math.Sign(p.y - wl.From.y) : System.Math.Sign(p.x - wl.From.x);
            int crossed = 0, charges = 0, ready = 0;
            while (sim.TickCount < 13200 && sim.State.Outcome == Outcome.Running)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                int was = sim.TickCount;
                var evs = sim.Tick().ToArray();
                if (sim.TickCount == was) break;
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || t.Enemies[w.Enemies.kind[s]].Name != "rift_ox") continue;
                    var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                    for (int q = 0; q < w.Walls.High; q++)
                        if (w.Walls.IsAlive(q) && Vec2.Dist(p, World.ClosestOnSegment(p, w.Walls.items[q].From, w.Walls.items[q].To)) < 10f)
                            firstSide.TryAdd((w.Enemies.IdOf(s), w.Walls.items[q].Id), Side(p, w.Walls.items[q]));
                }
                foreach (var ev in evs)
                {
                    if (ev.Type == CoreEvents.ChargeStarted && w.Enemies.TryResolve(ev.Id, out int os) && w.Walls.TryResolve(ev.Other, out int ws))
                    {
                        charges++;
                        var p = new Vec2(w.Enemies.x[os], w.Enemies.y[os]);
                        if (firstSide.TryGetValue((ev.Id, ev.Other), out int was0) && was0 != 0 && Side(p, w.Walls.items[ws]) != was0) { crossed++; output.WriteLine($"  t{sim.TickCount} charge on {ev.Other}, a line it has crossed"); }
                    }
                    if (ev.Type == CoreEvents.EnemyStruck && w.Walls.TryResolve(ev.Other, out _) && w.Enemies.TryResolve(ev.Id, out int es) && t.Enemies[w.Enemies.kind[es]].ChargeDamage > 0
                        && w.Enemies.abilityIn[es] <= 0 && w.Enemies.chargeLeft[es] <= 0 && w.Enemies.backLeft[es] <= 0) ready++;
                }
            }
            output.WriteLine($"rules {rules}: charges {charges}, on a line already crossed {crossed}, plain blows with the charge ready {ready}");
            return (crossed, charges, ready);
        }

        [Fact]
        public void His_ox_does_not_turn_back_on_a_line_it_has_crossed()
        {
            var old = His(World.RulesOxAhead - 1);
            Assert.True(old.crossed >= 1, "before, it charged a piece of his line behind it");
            var now = His(World.RulesNow);
            Assert.Equal(0, now.crossed);
            Assert.Equal(0, now.readyBlows);
            Assert.True(now.charges >= 1, "it still charges the wall in its way");
        }
    }
}
