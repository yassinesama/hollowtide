#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests
{
    /// <summary>
    /// 29 Nov, FTT-503 (his answer "one door per good": the forge takes ore on one side and coal on another; the live forge row has the north and east doors). Rules 150 made one entry side the
    /// rule for a row whose "in" names one side; a row that names three keeps the old rules, a belt may end on any of those sides. This proves
    /// the rules really take goods at a side door: a forge (one wide, two deep, the live shape) gets ore on a belt from the north
    /// and coal on a belt from the east and makes iron. With "in" back to north alone the second belt has no door and nothing is made.
    /// </summary>
    public class MakerDoorsTests
    {
        readonly ITestOutputHelper output;
        public MakerDoorsTests(ITestOutputHelper o) { output = o; }

        const int Second = SimTime.TicksPerSecond;

        static Hollowtide.Game.Sim New(JToken doors) =>
            G.Rich(5, map: G.Treeless(), rules: World.RulesNow, edit: c =>
            {
                var row = (JObject)c.Buildings["forge"]!;
                row["tiles"] = 1; row["depth"] = 2; row["in"] = doors; row["out"] = "south"; row["handoverSeconds"] = 0.5;
            });

        /// <summary>Iron made in 120 s by a forge fed ore from the north and coal from coalSide, and whether the coal belt could be laid.</summary>
        int IronMade(JToken doors, string coalSide, out bool coalBeltLaid)
        {
            var sim = New(doors);
            var w = sim.World;
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) sim.Apply(new DebugGive(item, 900));
            var r = sim.Apply(new PlaceBuilding("forge", new Vec2(10.5f * GameContent.TileSize, 11f * GameContent.TileSize), 0));
            Assert.True(r.Ok, r.ToString());
            Assert.True(w.Buildings.TryResolve(r.Id, out int b));
            w.FootTiles(w.Buildings.items[b], out int bx0, out int by0, out int bx1, out int by1);
            Vec2 At(int gx, int gy) => w.Grid.CellCentre(gy * w.Grid.Width + gx);
            var ore = sim.Apply(new PlaceBelt(new List<Vec2> { At(bx0, by1 + 6), At(bx0, by1 + 1) }));   // down into the north door
            Assert.True(ore.Ok, $"ore belt {ore}");
            int coalX0 = coalSide == "east" ? bx1 + 6 : bx0 - 6, coalX1 = coalSide == "east" ? bx1 + 1 : bx0 - 1;
            var coal = sim.Apply(new PlaceBelt(new List<Vec2> { At(coalX0, by0), At(coalX1, by0) }));       // along the foot row into the side door
            coalBeltLaid = coal.Ok;
            var route = sim.RouteBelt(r.Id, sim.State.Hearthfire.Id);
            Assert.True(route.Ok, route.Reason);
            Assert.True(sim.Apply(new PlaceBelt(route.Points.ToList())).Ok);
            G.Run(sim, 10 * Second);
            var t = sim.Content.Tables;
            int oreItem = t.Items.Find("iron_ore"), coalItem = t.Items.Find("coal"), iron = t.Items.Find("iron");
            int oreFirst = w.BeltOn((by1 + 6) * w.Grid.Width + bx0);
            int coalFirst = coalBeltLaid ? w.BeltOn(by0 * w.Grid.Width + coalX0) : -1;
            int made = 0;
            for (int tick = 0; tick < 120 * Second; tick++)
            {
                if (tick % Second == 0)
                {
                    if (w.CanAppend(oreFirst, t.Belt.Spacing)) w.AppendItem(oreFirst, oreItem, 0f);
                    if (coalFirst >= 0 && w.CanAppend(coalFirst, t.Belt.Spacing)) w.AppendItem(coalFirst, coalItem, 0f);
                }
                foreach (var e in sim.Tick().ToArray())
                    if (e.Type == CoreEvents.ItemProduced && e.Id == r.Id && e.Kind == iron) made++;
            }
            output.WriteLine($"in {doors.ToString(Newtonsoft.Json.Formatting.None)}, coal from the {coalSide}: coal belt laid {coalBeltLaid}, iron made {made}");
            return made;
        }

        [Fact]
        public void A_forge_with_a_door_per_good_makes_iron_from_ore_north_and_coal_east()
        {
            int made = IronMade(new JArray("north", "east"), "east", out bool laid);   // the live forge row: two goods, two doors
            Assert.True(laid, "the coal belt could not be laid on the east door");
            Assert.True(made >= 20, $"iron made {made} in 120 s");
        }

        [Fact]
        public void A_forge_with_one_door_has_no_door_for_the_coal_at_the_side_and_makes_nothing()
        {
            int made = IronMade(new JValue("north"), "east", out bool laid);
            Assert.False(laid && made > 0, $"coal belt laid {laid}, iron made {made}");
        }
    }
}
