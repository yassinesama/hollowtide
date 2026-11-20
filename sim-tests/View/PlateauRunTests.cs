using System.IO;
using Hollowtide.Bridge;
using Hollowtide.Game;
using Hollowtide.View;
using Hollowtide.Sim.Tests.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>
    /// 20 Nov (shift-audit: groundmatch checked ramps against the default run while HeightAt uses each plateau's own): MapView.PlateauRun is the
    /// run HeightAt uses, and RampPlateauAt says which plateau a ramp cell climbs to. On the abbey, a ramp cell of the hook plateau (its slope
    /// 15 m, foot to top) reads 15.
    /// </summary>
    public class PlateauRunTests
    {
        readonly ITestOutputHelper output;
        public PlateauRunTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void A_ramp_cell_of_a_fifteen_metre_slope_reads_fifteen()
        {
            string file = Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");
            var map = MapData.FromFile(file);
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent()), 1, new SimOptions { IgnoreFog = true });
            var view = new MapView();
            MapFill.Fill(view, sim, map, File.ReadAllText(file));
            int hook = map.Plateaus.FindIndex(p => p.Name == "hook_plateau");
            Assert.True(hook >= 0, "the abbey has its hook plateau");
            Assert.Equal(15f, view.PlateauRun(hook), 3);
            int cells = 0;
            for (int c = 0; c < view.GridLevel.Length; c++)
            {
                if (view.RampPlateauAt(c) != hook) continue;
                cells++;
                Assert.Equal(15f, view.PlateauRun(view.RampPlateauAt(c)), 3);
            }
            output.WriteLine($"{cells} ramp cells climb to the hook plateau");
            Assert.True(cells > 0, "no ramp cell climbs to the hook plateau");
            Assert.Equal(-1, view.RampPlateauAt(-1));
            Assert.Equal(view.GridRampRun, view.PlateauRun(-1));
        }
    }
}
