using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov (his abbey run 2026-11-18-005901, "you fixed nothing"): bone archers stood shooting wall pieces with a hole in the line they could
    /// walk through, and wore wooden pieces down with plain arrows. Now a wall is a shooter's target only on its own road (no open way), and a
    /// wooden wall or gate takes its fire arrow and burns.
    /// </summary>
    public class ArcherWallTests
    {
        readonly ITestOutputHelper output;
        public ArcherWallTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        /// <summary>His run from tick 12535 to the end of his commands and 60 s on: archer hits on walls off its own road, and fire arrows on walls.</summary>
        (int offRoad, int onRoad, int fireOnWood, int plainOnWood) Replay(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-005901-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-005901-abbey.12535.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            sim.World.MarkFlowDirty();
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-005901-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            int end = (cmds.Count > 0 ? cmds[cmds.Count - 1].tick : sim.TickCount) + 20 * 60;
            var w = sim.World;
            int off = 0, on = 0, fire = 0, plain = 0;
            var said = new HashSet<int>();
            while (sim.TickCount < end)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type != CoreEvents.EnemyStruck && ev.Type != CoreEvents.FireArrow) continue;
                    int enemy = ev.Id;
                    if (!w.Enemies.TryResolve(enemy, out int s) || sim.Content.Tables.Enemies[w.Enemies.kind[s]].Name != "bone_archer") continue;
                    if (!w.Walls.TryResolve(ev.Other, out int ws)) continue;
                    bool wood = sim.Content.Tables.Walls[w.Walls.items[ws].Kind].Burns;
                    if (ev.Type == CoreEvents.FireArrow) { if (wood) fire++; continue; }
                    if (wood) plain++;
                    int road = w.RoadWall(s, 60f);
                    if (road == ev.Other) on++;
                    else
                    {
                        off++;
                        if (said.Add(enemy) && said.Count <= 5) output.WriteLine($"  t{sim.TickCount} archer {enemy} at ({w.Enemies.x[s]:0.0},{w.Enemies.y[s]:0.0}) shoots wall {ev.Other} {(wood ? "wood" : "stone")}, its road's first wall within 60 m: {road}");
                    }
                }
            }
            output.WriteLine($"rules {rules}: archer blows on walls on its road {on}, off its road {off}; on wood: plain {plain}, fire arrows {fire}");
            return (off, on, fire, plain);
        }

        [Fact]
        public void His_archers_walk_through_the_hole_and_burn_wood()
        {
            var old = Replay(World.RulesGates);
            var now = Replay(World.RulesNow);
            Assert.True(old.offRoad > 0, "before, they shot walls off their road");
            Assert.True(now.offRoad * 50 < old.offRoad, $"off its road: {now.offRoad} now, {old.offRoad} before");   // 3 left: a diagonal step round the line's end post, read as blocked by that post
            Assert.True(old.plainOnWood > 0 && old.fireOnWood == 0, "before, plain arrows on wood");
            Assert.True(now.fireOnWood > 0, "the fire arrow on wood");
            Assert.Equal(now.fireOnWood, now.plainOnWood);                                     // every blow on wood is a fire arrow
        }
    }
}
