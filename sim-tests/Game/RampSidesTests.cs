#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 22 Nov (board level1-slope, Yassine: "It can step off a ramp side if close enough so it's not too high. Make it respect normal physics
    /// bro. SAme for the belts, like 1 i guess"): rules 20 shut a slope's sides like walls. From rules 102 a step between a slope tile and the
    /// tile beside it is open where the ground's heights differ by at most limits "rampSideStepMetres" (1 for the game), for walkers and belts
    /// alike, and shut where they differ more. Up and down the slope is as before. Rules 100 stands: a blow still never lands up a cliff.
    /// </summary>
    public class RampSidesTests
    {
        readonly ITestOutputHelper output;
        public RampSidesTests(ITestOutputHelper o) { output = o; }

        const float Step = 1f, PlateauHeight = 6f, Run = 6f;

        /// <summary>A plateau 6 m high east of the fire, a 6 m slope down its west face; the ground rises a metre per metre up the slope.</summary>
        static (Hollowtide.Game.Sim sim, Grid g) Make(int rules = World.RulesNow)
        {
            var c = G.Content();
            ((JObject)c.Limits)["rampSideStepMetres"] = Step;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var g = sim.World.Grid;
            var h = sim.State.Hearthfire.Pos;
            float ex = g.CellCentre(g.CellOf(h + new Vec2(12, 0))).x - g.CellSize * 0.5f;   // the plateau's west edge on the cell lines
            var plateau = new[] { new Vec2(ex, h.y - 16), new Vec2(ex + 30, h.y - 16), new Vec2(ex + 30, h.y + 16), new Vec2(ex, h.y + 16) };
            g.MarkPlateau(plateau, 1, PlateauHeight);
            g.MarkRamp(new Vec2(ex, h.y - 4), new Vec2(ex, h.y + 4), plateau, Run, true);
            sim.World.MarkFlowDirty();
            sim.Tick();
            return (sim, g);
        }

        /// <summary>The ground's height worked out here apart from the rules: the plateau's 6 m on its top, rise times 6 m up the slope, 0 below.</summary>
        static float Height(Grid g, int c) => g.level[c] > 0 ? PlateauHeight : g.ramp[c] ? g.RampRise[c] * PlateauHeight : 0f;

        static bool Sloped(Grid g, int c) => g.ramp[c] && (g.RampUpX[c] != 0 || g.RampUpY[c] != 0);

        /// <summary>Every step four ways between a slope tile and a tile off the slope beside it (not the slope's foot or top, which were always open).</summary>
        static List<(int a, int b)> SideSteps(Hollowtide.Game.Sim sim, Grid g)
        {
            var before = Make(World.RulesRampSides - 1).g;
            var steps = new List<(int, int)>();
            for (int c = 0; c < g.CellCount; c++)
            {
                if (!Sloped(g, c)) continue;
                int x = c % g.Width, y = c / g.Width;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= g.Width || ny >= g.Height) continue;
                    int n = ny * g.Width + nx;
                    if (g.ramp[n] || !before.CliffBetween(c, n)) continue;   // shut before rules 102: a side
                    steps.Add((c, n));
                }
            }
            return steps;
        }

        [Fact]
        public void A_step_off_a_slope_side_is_open_where_it_is_a_metre_or_less()
        {
            var (sim, g) = Make();
            int open = 0, shut = 0;
            foreach (var (a, b) in SideSteps(sim, g))
            {
                float dh = Math.Abs(Height(g, a) - Height(g, b));
                bool steep = dh > Step + 1e-3f;
                Assert.True(g.CliffBetween(a, b) == steep, $"step of {dh:0.00} m from {g.CellCentre(a)} to {g.CellCentre(b)}: {(steep ? "should be shut" : "should be open")}");
                Assert.Equal(g.CliffBetween(a, b), g.CliffBetween(b, a));
                if (steep) shut++; else open++;
            }
            output.WriteLine($"side steps off the slope: {open} open (a metre or less), {shut} shut");
            Assert.True(open > 0 && shut > 0);
        }

        [Fact]
        public void Before_rules_102_every_side_is_a_wall()
        {
            var (_, g) = Make(World.RulesRampSides - 1);
            var (sim, now) = Make();
            foreach (var (a, b) in SideSteps(sim, now)) Assert.True(g.CliffBetween(a, b));
        }

        [Fact]
        public void A_belt_leaves_the_slope_side_where_the_step_is_a_metre_or_less()
        {
            var (sim, g) = Make();
            string? low = null, high = null;
            foreach (var (a, b) in SideSteps(sim, g))
            {
                float dh = Math.Abs(Height(g, a) - Height(g, b));
                var r = sim.Check(new PlaceBelt(new List<Vec2> { g.CellCentre(a), g.CellCentre(b) }));
                if (dh <= Step && low == null) low = r.Ok ? "ok" : r.Reason;
                if (dh > Step + 0.5f && high == null) high = r.Ok ? "ok" : r.Reason;
            }
            output.WriteLine($"belt off the side: low {low}, high {high}");
            Assert.Equal("ok", low);
            Assert.Equal(sim.Content.Tables.Belt.ElevatorAllowed ? "elevator_needs_flat" : "too_steep", high);   // rules 147: with an elevator row, a leaning tile says it cannot hold one
        }

        public static IEnumerable<object[]> Maps()
        {
            foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.Combine(Fixtures.ContentDir, "maps"), "*.json"))
            {
                string name = System.IO.Path.GetFileName(f);
                if (name.StartsWith("test-") || name.EndsWith("-design.json")) continue;
                yield return new object[] { name };
            }
        }

        /// <summary>One ground height (the push reviewer, 22 Nov): the drawing's MapView.HeightAt and the rules' Grid.GroundHeight agree at every tile's centre, on every map.</summary>
        [Theory]
        [MemberData(nameof(Maps))]
        public void The_drawing_and_the_rules_read_the_same_ground_height(string mapFile)
        {
            string file = System.IO.Path.Combine(Fixtures.ContentDir, "maps", mapFile);
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(file), GameContent.Build(G.RealContent()), 1, new SimOptions { IgnoreFog = true });
            var view = new Hollowtide.Bridge.MapView();
            Hollowtide.View.MapFill.Fill(view, sim, MapData.FromFile(file), System.IO.File.ReadAllText(file));
            var g = sim.World.Grid;
            int raised = 0;
            for (int c = 0; c < g.CellCount; c++)
            {
                var p = g.CellCentre(c);
                Assert.Equal(g.GroundHeight(c), view.HeightAt(p.x, p.y), 2);
                if (g.GroundHeight(c) > 0) raised++;
            }
            output.WriteLine($"{mapFile}: {raised} raised tiles, the same height in the drawing and the rules");
        }

        [Fact]
        public void The_ground_height_the_rules_use_is_the_maps()
        {
            var (_, g) = Make();
            for (int c = 0; c < g.CellCount; c++) Assert.Equal(Height(g, c), g.GroundHeight(c), 3);
        }
    }
}
