using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 50 (world's oxcharge scene: a charge at the end of a short palisade with a stand of trees between; the ox slid along the
    /// trees, its run ran out, it walked round the open end and hit a building, 0 charge hits): an ox charges only along a run its body can take.
    /// </summary>
    public class OxClearRunTests
    {
        readonly ITestOutputHelper output;
        public OxClearRunTests(ITestOutputHelper o) { output = o; }

        (int charges, int hits) TreesBeside(int rules)
        {
            // World's oxcharge scene as it ran (sim f5c41406): the abbey, seed 1, no waves, by day, a 6 m palisade 12 m north of the fire.
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, Rules = rules, StartLevel = 5 };
            // 19 Nov night: frozen on the content and map of his night 6 (content moved the abbey's trees since; the scene no longer forms there)
            string frozen = System.IO.Path.Combine(NightReport.Replays, "2026-11-19-020635-abbey-night6-content");
            var map = MapData.FromFile(System.IO.Path.Combine(frozen, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(ContentSet.FromDirectory(frozen), o.MaxRing, o.Profile), 1, o);
            var h = sim.State.Hearthfire.Pos;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(60)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 600)).Ok);
            var line = sim.Apply(new PlaceWall(new Vec2(h.x - 4, h.y + 12), new Vec2(h.x + 2, h.y + 12), "palisade"));   // open from x + 2 east
            Assert.True(line.Ok, line.ToString());
            G.Run(sim, 20 * 4);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("rift_ox", new Vec2(h.x, h.y + 28), 1, 1f)).Ok);
            int charges = 0, hits = 0;
            for (int k = 0; k < 30; k++)
            {
                for (int s = 0; s < sim.World.Enemies.High; s++)
                    if (sim.World.Enemies.IsAlive(s) && sim.Content.Tables.Enemies[sim.World.Enemies.kind[s]].Name == "rift_ox")
                        output.WriteLine($"  {k} s: ox at ({sim.World.Enemies.x[s] - h.x:0.0}, {sim.World.Enemies.y[s] - h.y:0.0}) state {sim.World.Enemies.state[s]}");
                foreach (var ev in G.Run(sim, 20))
                {
                    if (ev.Type == CoreEvents.ChargeStarted) { charges++; output.WriteLine($"  t{sim.TickCount} charge at wall {ev.Other} aiming ({ev.Pos.x - h.x:0.0}, {ev.Pos.y - h.y:0.0})"); }
                    if (ev.Type == CoreEvents.ChargeHit) hits++;
                }
            }
            output.WriteLine($"rules {rules}, trees beside the palisade's open end: charges {charges}, charge hits {hits}");
            return (charges, hits);
        }

        [Fact]
        public void An_ox_never_starts_a_charge_it_cannot_run()
        {
            var old = TreesBeside(World.RulesClearRun - 1);
            Assert.True(old.charges > old.hits, "before, a charge ran into the trees and missed");
            var now = TreesBeside(World.RulesNow);
            Assert.Equal(now.charges, now.hits);
        }
    }
}
