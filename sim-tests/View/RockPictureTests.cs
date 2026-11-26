#nullable enable
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>
    /// 26 Nov (FTT-128, from the FTT-080 review): the picture draws the rock heights the rules check arrows against. For every tile of the abbey,
    /// with peaks on (the shipped rock numbers' shape: a 0.5 m floor, peaks 3 blocks wide), MapView.RockTopAt equals World.RockTop. Today no game
    /// action changes rock after the map is made (the quarry is a resource spot that never runs out), so the picture, set once by MapFill, is
    /// only compared at the start.
    /// </summary>
    public class RockPictureTests
    {
        readonly ITestOutputHelper output;
        public RockPictureTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void The_picture_draws_every_rock_tile_at_the_height_the_rules_use()
        {
            var c = G.Content();
            ((JObject)c.Limits)["rocks"] = new JObject
            {
                ["floorMetres"] = 0.5, ["blockMetres"] = 2, ["ridgeMetres"] = 24, ["peakEveryBlocks"] = 3, ["peakWideBlocks"] = 3,
                ["peakMinDepthBlocks"] = 2, ["peakMaxDepthBlocks"] = 8, ["peakTallPerWide"] = 0.75, ["peakTall"] = 0.9, ["peakTallPerDepth"] = 0.15, ["peakTallSpread"] = 0.3,
            };
            string file = Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(file), GameContent.Build(c), 1, new SimOptions { IgnoreFog = true });
            var view = new Hollowtide.Bridge.MapView();
            Hollowtide.View.MapFill.Fill(view, sim, MapData.FromFile(file), File.ReadAllText(file));
            var g = sim.World.Grid;
            int rock = 0, peaked = 0, wrong = 0;
            for (int cell = 0; cell < g.CellCount; cell++)
            {
                var p = g.CellCentre(cell);
                float rules = sim.World.RockTop(cell), picture = view.RockTopAt(p.x, p.y);
                if (g.terrain[cell] == Grid.Mountain) { rock++; if (rules > 0.5f + 1e-3f) peaked++; }
                if (System.Math.Abs(rules - picture) > 1e-4f) { if (wrong++ < 5) output.WriteLine($"tile ({p.x:0.0}, {p.y:0.0}): rules {rules:0.00} m, picture {picture:0.00} m"); }
            }
            output.WriteLine($"{rock} rock tiles, {peaked} under a peak, {sim.World.RockPeaks.Count} peaks; {wrong} tiles differ");
            Assert.True(peaked > 0);   // the scene has peaks, not only the floor
            Assert.Equal(sim.World.RockPeaks.Count, view.RockPeaks.Count);
            Assert.Equal(0, wrong);
        }
    }
}
