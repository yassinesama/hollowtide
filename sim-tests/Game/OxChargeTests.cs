using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>18 Nov (his abbey run 2026-11-18-114039): the ox stood hitting a wall with plain blows and did not charge it.</summary>
    public class OxChargeTests
    {
        readonly ITestOutputHelper output;
        public OxChargeTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        (int plainOnWalls, int charges) Replay(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-114039-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-114039-abbey.21262.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            sim.World.MarkFlowDirty();
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-114039-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            int end = System.Math.Min((cmds.Count > 0 ? cmds[cmds.Count - 1].tick : sim.TickCount) + 20 * 60, sim.TickCount + 20 * 600);
            output.WriteLine($"from {sim.TickCount} to {end}, {cmds.Count} commands");
            var w = sim.World;
            int plain = 0, charges = 0, shown = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (sim.TickCount < end && sim.State.Outcome == Outcome.Running)
            {
                if (sim.TickCount % 500 == 0) output.WriteLine($"  tick {sim.TickCount} at {clock.ElapsedMilliseconds} ms");
                Assert.True(clock.Elapsed.TotalSeconds < 240, $"rules {rules}: stuck at tick {sim.TickCount}");
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                int was = sim.TickCount;
                var evs = sim.Tick().ToArray();
                if (sim.TickCount == was) break;   // the game waits for the player (a night lost under night trials): the replay has gone its own way
                foreach (var ev in evs)
                {
                    if (ev.Type == CoreEvents.ChargeStarted) { charges++; output.WriteLine($"  t{sim.TickCount} charge at {ev.Other}"); }
                    if (ev.Type != CoreEvents.EnemyStruck || !w.Walls.TryResolve(ev.Other, out int ws)) continue;
                    if (!w.Enemies.TryResolve(ev.Id, out int s) || sim.Content.Tables.Enemies[w.Enemies.kind[s]].Name != "rift_ox") continue;
                    if (charges == 0) plain++;   // blows before its first charge
                    if (shown++ < 6) output.WriteLine($"  t{sim.TickCount} ox at ({w.Enemies.x[s]:0.0},{w.Enemies.y[s]:0.0}) facing {w.Enemies.facing[s]:0.00} hits wall {ev.Other} {w.Walls.items[ws].From}-{w.Walls.items[ws].To}; road wall {w.RoadWall(s, 12f)}; recover {w.Enemies.abilityIn[s]:0.0}");
                }
            }
            output.WriteLine($"ended at tick {sim.TickCount}, {sim.State.Outcome}");
            output.WriteLine($"rules {rules}: ox plain blows on walls {plain}, charges {charges}");
            return (plain, charges);
        }

        [Fact]
        public void His_ox_charges_the_wall_in_its_way()
        {
            var now = Replay(World.RulesNow);
            var old = Replay(World.RulesOxAim - 1);
            Assert.True(old.plainOnWalls >= 5, "before, it stood hitting the wall with its charge ready");
            Assert.True(now.charges > 0);
            Assert.True(now.plainOnWalls <= 1, $"{now.plainOnWalls} plain blows before its charge");
        }
    }
}
