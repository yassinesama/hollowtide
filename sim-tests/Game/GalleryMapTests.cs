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

        /// <summary>The shape every bay has, written by the test so it holds on frozen and live content alike: a camp on trees, a belt, a storehouse that takes what it carries.</summary>
        const string OneBay = @"{ ""lengthsIn"": ""tiles"", ""tileMetres"": 1, ""name"": ""bay"", ""width"": 60, ""height"": 60, ""origin"": ""centre"", ""maxRing"": 3,
            ""hearthfire"": { ""pos"": [20, 20] }, ""startRevealRadius"": 60, ""startLevel"": 3, ""dayOnly"": true, ""buildAnywhere"": true, ""endlessPile"": true, ""rifts"": [],
            ""nodes"": [ { ""id"": ""w0"", ""kind"": ""woods"", ""pos"": [0, 9], ""radius"": 1.0, ""amount"": 400 }, { ""id"": ""w1"", ""kind"": ""woods"", ""pos"": [0, 11], ""radius"": 1.0, ""amount"": 400 }, { ""id"": ""w2"", ""kind"": ""woods"", ""pos"": [2, 9], ""radius"": 1.0, ""amount"": 400 } ],
            ""prebuilt"": { ""buildings"": [ { ""kind"": ""lumber_camp"", ""pos"": [0, 9], ""rotation"": 0 }, { ""kind"": ""storehouse"", ""pos"": [0, -6], ""rotation"": 0 } ],
              ""belts"": [ [ [0.5, 8.5], [0.5, -4.5] ] ] } }";

        [Fact]
        public void The_maps_gallery_list_comes_typed_in_its_row_for_the_screens_labels()   // FTT-424
        {
            string json = OneBay.Replace("\"prebuilt\":", "\"gallery\": [ { \"kind\": \"lumber_camp\", \"label\": \"Lumber camp\", \"pos\": [-44, 31] }, { \"kind\": \"mine\", \"label\": \"Mine\", \"pos\": [-32.5, 7] } ], \"prebuilt\":");
            var row = MapRow.Of(MapData.FromJson(json, "maps/test-gallery-bay"));
            Assert.Equal(2, row.Gallery.Count);
            Assert.Equal("lumber_camp", row.Gallery[0].Kind);
            Assert.Equal("Lumber camp", row.Gallery[0].Label);
            Assert.Equal(-44f, row.Gallery[0].X);
            Assert.Equal(31f, row.Gallery[0].Y);
            Assert.Equal(-32.5f, row.Gallery[1].X);
            Assert.Empty(MapRow.Of(MapData.FromJson(OneBay, "maps/test-gallery-bay")).Gallery);
        }

        [Fact]
        public void A_bay_of_a_camp_a_belt_and_a_storehouse_stands_and_delivers_on_any_content()
        {
            var sim = G.New(o: TestGame.Options(), map: MapData.FromJson(OneBay, "maps/test-gallery-bay"));
            int before = sim.State.PileByItem.ToArray().Sum();
            G.Run(sim, 20 * 60);
            int gained = sim.State.PileByItem.ToArray().Sum() - before;
            output.WriteLine($"the pile gained {gained} items in a minute");
            Assert.True(gained > 10, $"the pile gained only {gained} items in a minute");
        }

        [Fact]
        public void Every_bay_of_the_gallery_stands_and_its_belts_deliver()
        {
            // The real gallery map is made from the live rules (a pond, 1 by 2 refiners): it only makes sense on live content (make sim-on-live-content).
            if (Fixtures.ContentDir == Fixtures.FrozenContentDir || Fixtures.ContentDir == Fixtures.PlankContentDir) return;
            var map = MapData.FromFile(Path.Combine(Fixtures.LiveContentDir, "maps", "test-gallery.json"));
            // Built from the live rows' files as the game and Catalog.LayLive do (G.New starts from the test starter's content, whose storehouse is 4 across, the live one 2).
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.LiveContentDir), 1, TestGame.Options());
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
            // The four that are not buildings on flat ground (FTT-419): a trap row, and a belt that bridges, climbs a cliff, crosses a pond.
            var beltKinds = sim.State.BeltTiles.Select(t => t.Kind).Distinct().ToList();
            output.WriteLine($"belt tile kinds: {string.Join(", ", beltKinds)}; trap strips: {sim.State.Traps.Count}");
            foreach (var bk in new[] { "belt_bridge", "belt_elevator", "belt_water" }) Assert.Contains(bk, beltKinds);
            Assert.True(sim.State.Traps.Count > 0, "no stake trap stands on the gallery");
            output.WriteLine($"the pile gained {gained} items in a minute");
            Assert.True(gained > 100, $"the pile gained only {gained} items in a minute: the belts do not deliver");
        }
    }
}
