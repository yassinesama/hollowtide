using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 84 (Yassine: "why isn't it plane anymore? the path of the monsters is curved somehow"): on the abbey a ramp's rise
    /// lives on content's drawn slope only (foot line to top line, across its width) and the plateau row along its top line; open ground and
    /// roads beside a ramp read flat.
    /// </summary>
    public class RampFootprintTests
    {
        readonly ITestOutputHelper output;
        public RampFootprintTests(ITestOutputHelper o) { output = o; }

        static string Abbey => Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");

        [Fact]
        public void The_abbeys_rise_lies_only_on_its_drawn_ramps()
        {
            var raw = JObject.Parse(File.ReadAllText(Abbey));
            var feet = new List<(Vec2 foot, Vec2 top, float width)>();
            foreach (JObject p in (JArray)raw["plateaus"])
                if (p["slope"] is JObject sl)
                {
                    // 19 Nov: the map no longer writes the slope's "width"; it is the length of the plateau's ramp line (its top edge), as the loader reads it.
                    float width = sl["width"] != null ? (float)sl["width"]
                        : Vec2.Dist(new Vec2((float)p["ramps"][0][0][0], (float)p["ramps"][0][0][1]), new Vec2((float)p["ramps"][0][1][0], (float)p["ramps"][0][1][1]));
                    feet.Add((new Vec2((float)sl["foot"][0], (float)sl["foot"][1]), new Vec2((float)sl["top"][0], (float)sl["top"][1]), width));
                }
            Assert.NotEmpty(feet);
            int Count(int rules, out List<int> outside, out Grid g)
            {
                var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Abbey), G.RealContent(), 1, TestGame.Options(so => so.Rules = rules));
                g = sim.World.Grid;
                outside = new List<int>();
                int n = 0;
                for (int c = 0; c < g.CellCount; c++)
                {
                    if (!g.ramp[c]) continue;
                    n++;
                    var at = g.CellCentre(c);
                    bool inside = false;
                    foreach (var (foot, top, width) in feet)
                    {
                        var up = (top - foot).Normalized; var side = new Vec2(-up.y, up.x);
                        float along = (at.x - foot.x) * up.x + (at.y - foot.y) * up.y, across = (at.x - foot.x) * side.x + (at.y - foot.y) * side.y;
                        if (along >= 0 && along <= Vec2.Dist(foot, top) + g.CellSize && System.Math.Abs(across) <= width * 0.5f) inside = true;   // the slope and the top row
                    }
                    if (!inside) outside.Add(c);
                }
                return n;
            }
            int before = Count(World.RulesRampFootprint - 1, out var outBefore, out _);
            int now = Count(World.RulesNow, out var outNow, out var grid);
            output.WriteLine($"ramp tiles: {before} before rules 84 ({outBefore.Count} off the drawn ramps), {now} now ({outNow.Count} off)");
            Assert.True(outBefore.Count > 0, "before, the rise spread past the drawn ramps");
            Assert.Empty(outNow);
            // beside each ramp, a step off its side and a step below its foot: flat open ground
            foreach (var (foot, top, width) in feet)
            {
                var up = (top - foot).Normalized; var side = new Vec2(-up.y, up.x);
                foreach (var at in new[] { foot - up * 1.5f, foot + up * 2f + side * (width * 0.5f + 1.5f), foot + up * 2f - side * (width * 0.5f + 1.5f) })
                {
                    int c = grid.CellOf(at);
                    output.WriteLine($"  beside the ramp at {at}: ramp {grid.ramp[c]}, rise {grid.RampRise[c]}, level {grid.level[c]}");
                    if (grid.level[c] != 0) continue;   // a plateau beside it is its own height
                    Assert.False(grid.ramp[c]);
                    Assert.Equal(0f, grid.RampRise[c]);
                }
            }
        }
    }
}
