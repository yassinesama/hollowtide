using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>FTT-419: content's test-gallery map stands every building of the rules from tick 0 and the belts run: the bays are placed as written
    /// and the storehouses below the makers fill with what the lines carry.</summary>
    public class GalleryMapTests
    {
        readonly ITestOutputHelper output;
        public GalleryMapTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void Every_bay_of_the_gallery_stands_and_its_belts_deliver()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.LiveContentDir, "maps", "test-gallery.json"));
            var sim = G.New(o: new SimOptions { IgnoreFog = true }, map: map);
            int before = sim.State.PileByItem.ToArray().Sum();
            G.Run(sim, 20 * 60);
            int gained = sim.State.PileByItem.ToArray().Sum() - before;
            var stood = new Dictionary<string, int>();
            for (int s = 0; s < sim.World.Buildings.High; s++)
            {
                if (!sim.World.Buildings.IsAlive(s)) continue;
                string k = sim.State.BuildingKindName(sim.World.Buildings.Items[s].Kind);
                stood[k] = stood.TryGetValue(k, out int n) ? n + 1 : 1;
            }
            var wanted = map.Prebuilt.Buildings.GroupBy(b => b.kind).ToDictionary(g => g.Key, g => g.Count());
            foreach (var kv in wanted) output.WriteLine($"{kv.Key}: wanted {kv.Value}, stands {(stood.TryGetValue(kv.Key, out int have) ? have : 0)}");
            foreach (var kv in wanted) Assert.True(stood.TryGetValue(kv.Key, out int got) && got >= kv.Value, $"{kv.Key}: wanted {kv.Value}, stands {(stood.TryGetValue(kv.Key, out int g2) ? g2 : 0)}");
            output.WriteLine($"the pile gained {gained} items in a minute");
            Assert.True(gained > 100, $"the pile gained only {gained} items in a minute: the belts do not deliver");
        }
    }
}
