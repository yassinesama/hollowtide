#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Hollowtide.Sim.Tests.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Coverage.Belts
{
    /// <summary>
    /// 28 Nov, FTT-466 (a Codex finding of rules 155): a plain junction whose first open way is a refiner with no room left for the item (as many
    /// of it already cross toward the refiner as it has room for) must offer the item to its other open ways, not hold it. The forge stands at
    /// the end of a junction, a second way is a line to the fire; the forge has room for one more ore and one ore is already crossing toward it.
    /// </summary>
    public class JunctionRoomTests
    {
        readonly ITestOutputHelper output;
        public JunctionRoomTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void A_junction_whose_refiner_room_is_taken_gives_the_item_to_its_other_exit()
        {
            var sim = G.Rich(5, map: G.Treeless(), rules: World.RulesNow, edit: c =>
            {
                var row = (JObject)c.Buildings["forge"]!;
                row["tiles"] = 1; row["depth"] = 2; row["in"] = "north"; row["out"] = "south"; row["handoverSeconds"] = 0.5;
            });
            var w = sim.World;
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var r = sim.Apply(new PlaceBuilding("forge", new Vec2(10.5f * GameContent.TileSize, 11f * GameContent.TileSize), 0));
            Assert.True(r.Ok, r.ToString());
            Assert.True(w.Buildings.TryResolve(r.Id, out int fs));
            w.FootTiles(w.Buildings.items[fs], out int bx0, out _, out _, out int by1);
            Vec2 At(int gx, int gy) => w.Grid.CellCentre(gy * w.Grid.Width + gx);
            var j = sim.Apply(new PlaceBuilding("belt_junction", At(bx0, by1 + 1), 0));
            Assert.True(j.Ok, $"junction {j}");
            var feed = sim.Apply(new PlaceBelt(new List<Vec2> { At(bx0, by1 + 6), At(bx0, by1 + 2) }));
            Assert.True(feed.Ok, $"feed {feed}");
            var route = sim.RouteBelt(j.Id, sim.State.Hearthfire.Id);                                 // the junction's second way, to the fire
            Assert.True(route.Ok, route.Reason);
            Assert.True(sim.Apply(new PlaceBelt(route.Points.ToList())).Ok);
            for (int i = 0; i < 10 * 20; i++) sim.Tick();
            var t = sim.Content.Tables;
            int ore = t.Items.Find("iron_ore");
            Assert.True(w.Buildings.TryResolve(j.Id, out int js));
            ref Building m = ref w.Buildings.items[js];
            int forgeWay = -1, otherWay = -1;
            for (int k = 0; k < m.OutWayCount; k++) { if (m.OutWays[k].Kind == OutWayKind.Building && m.OutWays[k].Slot == fs) forgeWay = k; else otherWay = k; }
            Assert.True(forgeWay >= 0 && otherWay >= 0, $"ways: forge {forgeWay}, other {otherWay} of {m.OutWayCount}");
            var kind = t.Buildings[w.Buildings.items[fs].Kind];
            ref Building forge = ref w.Buildings.items[fs];
            forge.Stock[ore] = kind.CapOf(ore) - 1;                                                    // room for exactly one more ore ...
            m.Crossing[0] = new ForkItem { Item = ore, Way = forgeWay }; m.CrossCount = 1;            // ... and one ore already crossing toward it
            int way = w.OpenWay(ref m, ore, t.Belt.Spacing);
            output.WriteLine($"forge way {forgeWay}, other way {otherWay}, OpenWay gives {way}");
            Assert.Equal(otherWay, way);
        }
    }
}
