#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Core
{
    /// <summary>
    /// 27 Nov late, rules 150, FTT-406 (his general rule, DESIGN.md: "If 2x1, it enters from the 1 side and goes out from the same [opposite]
    /// side. If 2x3, it enters from one tile of a side and goes out from the one in front. The rest is decoration"): a row whose "in" names one
    /// side has one entry tile (its "port", the middle by default) and one exit tile straight across. A belt meeting it anywhere else is
    /// refused with belt_meets_no_port; the entry and exit link and carry. The test writes its own sawmill rows: one wide and two deep
    /// (laid along the belt), and three wide and two deep.
    /// </summary>
    public class OnePortTests
    {
        readonly ITestOutputHelper output;
        public OnePortTests(ITestOutputHelper o) { output = o; }

        const int X0 = 10, Y0 = 10;
        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(Vec2 a, Vec2 b) => new List<Vec2> { a, b };

        /// <summary>A sawmill of tiles wide (x) and depth deep (y), in north, out south, placed with its south west tile on (X0, Y0).</summary>
        static Hollowtide.Game.Sim New(int tiles, int depth, int rules = World.RulesNow, int? port = null)
        {
            var sim = G.Rich(5, map: G.Treeless(), rules: rules, edit: c =>
            {
                var row = (JObject)c.Buildings["sawmill"]!;
                row["tiles"] = tiles; row["depth"] = depth; row["in"] = "north"; row["out"] = "south";
                row.Remove("lanes"); row.Remove("laneTwoStep");
                if (port != null) row["port"] = port;
            });
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(item, 900));
            var r = sim.Apply(new PlaceBuilding("sawmill", new Vec2((X0 + tiles * 0.5f) * GameContent.TileSize, (Y0 + depth * 0.5f) * GameContent.TileSize), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            return sim;
        }

        [Fact]
        public void A_one_wide_refiner_takes_only_at_its_back_tile_and_gives_only_at_its_front_tile()
        {
            var sim = New(1, 2);                                                              // covers (10, 10) and (10, 11)
            var side = sim.Check(new PlaceBelt(L(T(X0 + 4, Y0 + 1), T(X0, Y0 + 1))));     // into its east side
            var sideOut = sim.Check(new PlaceBelt(L(T(X0, Y0), T(X0 - 4, Y0))));          // out of its west side
            var back = sim.Check(new PlaceBelt(L(T(X0, Y0 + 5), T(X0, Y0 + 1))));         // into its back, its entry
            var front = sim.Check(new PlaceBelt(L(T(X0, Y0), T(X0, Y0 - 4))));            // out of its front, its exit
            output.WriteLine($"side in: {side.Reason}, side out: {sideOut.Reason}, back: {back.Ok}, front: {front.Ok}");
            Assert.Equal("belt_meets_no_port", side.Reason);
            Assert.Equal("belt_meets_no_port", sideOut.Reason);
            Assert.True(back.Ok, back.ToString());
            Assert.True(front.Ok, front.ToString());
        }

        [Fact]
        public void A_three_wide_refiner_takes_at_its_middle_back_tile_and_gives_straight_across()
        {
            var sim = New(3, 2);                                                              // x 10 to 12, y 10 and 11
            var westBack = sim.Check(new PlaceBelt(L(T(X0, Y0 + 5), T(X0, Y0 + 1))));
            var midBack = sim.Check(new PlaceBelt(L(T(X0 + 1, Y0 + 5), T(X0 + 1, Y0 + 1))));
            var eastFront = sim.Check(new PlaceBelt(L(T(X0 + 2, Y0), T(X0 + 2, Y0 - 4))));
            var midFront = sim.Check(new PlaceBelt(L(T(X0 + 1, Y0), T(X0 + 1, Y0 - 4))));
            output.WriteLine($"west back: {westBack.Reason}, middle back: {midBack.Ok}, east front: {eastFront.Reason}, middle front: {midFront.Ok}");
            Assert.Equal("belt_meets_no_port", westBack.Reason);
            Assert.True(midBack.Ok, midBack.ToString());
            Assert.Equal("belt_meets_no_port", eastFront.Reason);
            Assert.True(midFront.Ok, midFront.ToString());

            var named = New(3, 2, port: 0);                                                   // "port": 0, the west end of its north side: out straight across, the west end of its south side
            Assert.True(named.Check(new PlaceBelt(L(T(X0, Y0 + 5), T(X0, Y0 + 1)))).Ok);
            Assert.True(named.Check(new PlaceBelt(L(T(X0, Y0), T(X0, Y0 - 4)))).Ok);
            Assert.Equal("belt_meets_no_port", named.Check(new PlaceBelt(L(T(X0 + 2, Y0), T(X0 + 2, Y0 - 4)))).Reason);
            Assert.Equal("belt_meets_no_port", named.Check(new PlaceBelt(L(T(X0 + 1, Y0 + 5), T(X0 + 1, Y0 + 1)))).Reason);
        }

        [Fact]
        public void Wood_belted_into_the_entry_comes_out_as_planks_at_the_exit()
        {
            var sim = New(1, 2);
            var w = sim.World;
            Assert.True(sim.Apply(new PlaceBelt(L(T(X0, Y0 + 5), T(X0, Y0 + 1)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(X0, Y0), T(X0, Y0 - 6)))).Ok);
            G.Run(sim, 2);
            int feed = w.BeltOn(w.Grid.CellOf(T(X0, Y0 + 5))), wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            int planks = 0;
            for (int t = 0; t < 60 * 20; t++)
            {
                if (t % 10 == 0 && w.CanAppend(feed, sim.Content.Tables.Belt.Spacing)) w.AppendItem(feed, wood, 0f);
                sim.Tick();
            }
            for (int y = Y0 - 6; y <= Y0 - 1; y++)
            {
                int p = w.BeltOn(w.Grid.CellOf(T(X0, y)));
                if (p >= 0) for (int it = w.BeltPieces.items[p].Head; it != -1; it = w.BeltItems.next[it]) if (w.BeltItems.item[it] == plank) planks++;
            }
            output.WriteLine($"planks on the exit belt after a minute: {planks}");
            Assert.True(planks > 0);
        }

        [Fact]
        public void Before_rules_150_a_belt_into_the_side_tile_is_taken_as_before()
        {
            var sim = New(3, 2, rules: World.RulesOnePort - 1);
            var westBack = sim.Check(new PlaceBelt(L(T(X0, Y0 + 5), T(X0, Y0 + 1))));
            var side = sim.Check(new PlaceBelt(L(T(X0 + 6, Y0 + 1), T(X0 + 2, Y0 + 1))));
            Assert.True(westBack.Ok, westBack.ToString());
            Assert.True(side.Ok, side.ToString());                                            // a maker took on every side but its front (rules 78)
        }
    }
}
