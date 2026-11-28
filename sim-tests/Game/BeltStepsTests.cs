using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 83 (Yassine: "A belt can't teleport resources. It can't handle more than a certain height ... Just don't go that
    /// way"): a ramp tile works, a cliff does not. Drawing a belt over one of the abbey's cliffs is refused too_steep; a belt laid before the
    /// ground rose stops carrying at the step, belt to belt and belt into a building alike.
    /// </summary>
    public class BeltStepsTests
    {
        readonly ITestOutputHelper output;
        public BeltStepsTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void A_belt_over_an_abbey_cliff_is_refused_too_steep_and_a_ramp_is_fine()
        {
            foreach (int rules in new[] { World.RulesBeltSteps - 1, World.RulesNow })
            {
                var content = G.RealContent(); content.Buildings.Remove("belt_elevator");   // rules 147: with the elevator row a straight line over the cliff lays one (BeltElevatorTests); here the steps alone
                var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")), content, 1, TestGame.Options(so => { so.Rules = rules; so.FireCannotGoOut = true; }));
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                Assert.True(sim.Apply(new DebugGive("wood", 2000)).Ok);
                var g = sim.World.Grid;
                // the first cliff east-west on open ground near the fire, and the first ramp step
                string cliffWhy = null, rampWhy = "none found";
                for (int y = 10; y < g.Height - 10 && cliffWhy == null; y++)
                    for (int x = 10; x < g.Width - 10 && cliffWhy == null; x++)
                    {
                        int a = y * g.Width + x, b = a + 1;
                        if (!g.CliffBetween(a, b) || g.Solid(a, false) || g.Solid(b, false)) continue;
                        var from = g.CellCentre(a - 2); var to = g.CellCentre(b + 2);
                        var r = sim.Check(new PlaceBelt(new List<Vec2> { from, to }));
                        if (r.Reason == "cliff" || r.Reason == "too_steep") cliffWhy = r.Reason;
                    }
                for (int y = 10; y < g.Height - 10 && rampWhy == "none found"; y++)
                    for (int x = 10; x < g.Width - 10 && rampWhy == "none found"; x++)
                    {
                        int a = y * g.Width + x;
                        foreach (int b in new[] { a + 1, a + g.Width })   // 19 Nov night: content's long ramps (baa9d934) run north and south too
                        {
                            if (!g.ramp[a] || !g.ramp[b] || g.CliffBetween(a, b) || g.level[a] == g.level[b] && g.RampRise[a] == g.RampRise[b]) continue;
                            var r = sim.Check(new PlaceBelt(new List<Vec2> { g.CellCentre(a), g.CellCentre(b) }));
                            if (r.Ok) rampWhy = "ok";
                        }
                    }
                output.WriteLine($"rules {rules}: over a cliff {cliffWhy}, along a ramp {rampWhy}");
                Assert.Equal(rules >= World.RulesBeltSteps ? "too_steep" : "cliff", cliffWhy);
                Assert.Equal("ok", rampWhy);
            }
        }

        [Fact]
        public void A_belt_laid_before_the_ground_rose_stops_carrying_at_the_step()
        {
            foreach (int rules in new[] { World.RulesBeltSteps - 1, World.RulesNow })
            {
                var sim = G.Rich(map: G.Treeless(), rules: rules);
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                var h = sim.State.Hearthfire.Pos;
                int fire = sim.State.Hearthfire.Id;
                var route = sim.RouteIn(G.T(0, 14), fire);                                         // into the fire by its own door
                Assert.True(route.Ok, route.Reason);
                var belt = sim.Apply(new PlaceBelt(new List<Vec2>(route.Points)) { ReleasedOn = fire });
                Assert.True(belt.Ok, belt.ToString());
                G.Run(sim, 20);
                var g = sim.World.Grid;
                // the ground under the last stretch rises a whole step: a cliff between (8, 8) and (8, 7)
                for (int c = 0; c < g.CellCount; c++) if (Vec2.Dist(g.CellCentre(c), h) <= 7f) g.level[c] = 2;   // the fire on a raised step 7 m round
                sim.World.MarkLinksDirty();
                int wood = sim.State.ItemIndex("wood"), pile0 = sim.World.PileOf(wood);
                for (int i = 0; i < 5; i++)
                {
                    Assert.True(sim.World.BeltPieces.TryResolve(belt.Id, out int bp)); sim.World.AppendItem(bp, wood, 0f);
                    G.Run(sim, 20);
                }
                G.Run(sim, 20 * 10);
                int arrived = sim.World.PileOf(wood) - pile0;
                output.WriteLine($"rules {rules}: wood over the step into the fire {arrived}");
                if (rules >= World.RulesBeltSteps) Assert.Equal(0, arrived); else Assert.True(arrived > 0);
            }
        }

        [Fact]
        public void The_abbeys_ramps_are_listed_with_their_rise()
        {
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")), G.RealContent(), 1, TestGame.Options());
            var list = new List<(Vec2 at, int level, float rise)>();
            sim.World.RampCells(list);
            output.WriteLine($"{list.Count} ramp tiles");
            Assert.NotEmpty(list);
            Assert.All(list, r => Assert.InRange(r.rise, 0f, 1f));
            Assert.All(list, r => Assert.True(sim.World.Grid.ramp[sim.World.Grid.CellOf(r.at)]));
        }
    }
}
