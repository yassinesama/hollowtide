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
    /// 18 Nov, rules 46 (Yassine, his abbey run 23:06, "the game is not fun"): an archer shoots a wall only if it can burn it. Against stone or
    /// Ironbound it shoots towers and buildings in reach, walks in until one is, and only with no way round at all falls back to the wall. And it
    /// never stands idle out of range until dawn burns it.
    /// </summary>
    public class ArcherStoneTests
    {
        readonly ITestOutputHelper output;
        public ArcherStoneTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        (int stoneShots, int idleSeconds, int nightTicks) His(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-230639-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-230639-abbey.23350.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            sim.World.MarkFlowDirty();
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-230639-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            var w = sim.World; var t = sim.Content.Tables;
            int stone = 0, idleTicks = 0, nightTicks = 0, survived = sim.State.NightsSurvived;
            bool sawNight = false;
            var last = new Dictionary<int, Vec2>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int guard = 0; guard < 20 * 1200 && sim.State.Outcome == Outcome.Running; guard++)
            {
                Assert.True(clock.Elapsed.TotalSeconds < 240, $"rules {rules}: stuck at tick {sim.TickCount}");
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                int was = sim.TickCount;
                var evs = sim.Tick().ToArray();
                if (sim.TickCount == was) break;
                bool night = sim.State.Clock.Phase == Phase.Night;
                if (night) { sawNight = true; nightTicks++; }
                else if (sawNight) break;   // that night is over
                foreach (var ev in evs)
                {
                    if (ev.Type != CoreEvents.EnemyStruck || !w.Walls.TryResolve(ev.Other, out int ws) || t.Walls[w.Walls.items[ws].Kind].Burns) continue;
                    if (w.Enemies.TryResolve(ev.Id, out int es) && World.Shooter(t.Enemies[w.Enemies.kind[es]]))
                        stone++;
                }
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || !World.Shooter(t.Enemies[w.Enemies.kind[s]])) continue;
                    int id = w.Enemies.IdOf(s);
                    var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                    // Idle: standing still without a building or unit in its sights (nothing, or only a wall it cannot burn).
                    int tid = w.Enemies.targetId[s];
                    bool useful = tid != 0 && (!w.Walls.TryResolve(tid, out int tw) || t.Walls[w.Walls.items[tw].Kind].Burns);
                    if (last.TryGetValue(id, out var was0) && was0.x == p.x && was0.y == p.y && !useful) idleTicks++;
                    last[id] = p;
                }
            }
            int idle = idleTicks / SimTime.TicksPerSecond;
            output.WriteLine($"rules {rules}: archer shots on stone or Ironbound {stone}, archer seconds standing idle {idle}, night {nightTicks / SimTime.TicksPerSecond} s, nights survived {sim.State.NightsSurvived - survived}");
            return (stone, idle, nightTicks);
        }

        [Fact]
        public void His_archers_leave_stone_alone_and_never_stand_idle()
        {
            var old = His(World.RulesArcherBurnOnly - 1);
            var now = His(World.RulesNow);
            Assert.True(old.stoneShots > 100, "before, his archers shot his stone and Ironbound walls");
            Assert.True(now.stoneShots * 10 < old.stoneShots, $"{now.stoneShots} shots on stone, {old.stoneShots} before");
            Assert.True(now.idleSeconds * 4 < old.idleSeconds, $"{now.idleSeconds} archer seconds idle, {old.idleSeconds} before");
        }
    }
}
