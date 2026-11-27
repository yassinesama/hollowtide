#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-286 (his two gates game, shot hollowtide-2026-11-26-19-09-05.png): a junction right in front of a storehouse, belts
    /// meeting at its door, jammed and blocked the belt. Here a junction stands at a building's door with a belt coming into it from the west
    /// and one from the east; every item put on them must end inside the building.
    /// </summary>
    public class StoreJunctionTests
    {
        readonly ITestOutputHelper output;
        public StoreJunctionTests(ITestOutputHelper o) { output = o; }

        static Vec2 T(int x, int y) => G.T(x, y);

        static ContentSet Content()
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["storehouse"]!;   // the live storehouse: 2 by 2, one kind up to its storeMax (G.Content made it the endless sink)
            row["tiles"] = 2;
            row["storeMax"] = 100;
            row["itemsPerSecond"] = 1;
            // FTT-318: the twelve must all fit inside; the live arrow tower's wood storeMax is 30, the scene was drawn for its old 100
            ((JObject)c.Buildings["arrow_tower"]!["feeds"]!["wood"]!)["storeMax"] = 100;
            return c;
        }

        /// <summary>Items left on every belt tile and inside every junction and fork.</summary>
        static int OnTheWay(World w)
        {
            int n = 0;
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) n += w.BeltPieces.Items[p].ItemCount;
            for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b)) n += w.Buildings.Items[b].CrossCount;
            for (int f = 0; f < w.Splitters.High; f++) if (w.Splitters.IsAlive(f)) n += w.Splitters.Items[f].CrossCount;
            return n;
        }

        static int Piece(World w, Vec2 at)
        {
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p) && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(at)) return p;
            return -1;
        }

        public static IEnumerable<object[]> Doors()
        {
            yield return new object[] { "storehouse", "wood", "wood" };   // FTT-300: each kind's footprint is read from its row (sawmill and combiner went 2 by 1)
            yield return new object[] { "sawmill", "wood", "wood" };
            yield return new object[] { "combiner", "wood", "stone" };
            yield return new object[] { "arrow_tower", "wood", "wood" };
        }

        [Theory]
        [MemberData(nameof(Doors))]
        public void A_junction_at_a_buildings_door_lets_every_item_from_both_sides_in(string kind, string westItem, string eastItem) =>
            Assert.Equal(0, Left(kind, westItem, eastItem, World.RulesNow));

        /// <summary>Before rules 140 the storehouse's door took nothing from the junction: all twelve stayed on the way (his jam).</summary>
        [Fact]
        public void Under_rules_139_the_storehouse_door_jams() => Assert.Equal(12, Left("storehouse", "wood", "wood", World.RulesStoreDoor - 1));

        /// <summary>The storehouse still gives its stock out onto a belt drawn out of it, and none of it into the junction at its door.</summary>
        [Fact]
        public void The_storehouse_gives_onto_its_belt_and_not_back_into_the_junction()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            int x0 = 8, y0 = 8;
            var b = sim.Apply(new PlaceBuilding("storehouse", G.Foot(x0, y0, 2), 0));
            Assert.True(b.Ok, b.ToString());
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(x0, y0 + 2), 0)).Ok);
            var into = sim.Apply(new PlaceBelt(new List<Vec2> { T(x0 - 5, y0 + 2), T(x0 - 1, y0 + 2) }));
            Assert.True(into.Ok, into.ToString());
            var outBelt = sim.Apply(new PlaceBelt(new List<Vec2> { T(x0 + 2, y0), T(x0 + 6, y0) }));   // drawn out of its east side
            Assert.True(outBelt.Ok, outBelt.ToString());
            G.Run(sim, 20 * 2);
            var w = sim.World;
            int first = Piece(w, T(x0 - 5, y0 + 2)), wood = sim.State.ItemIndex("wood");
            for (int t = 0; t < 20 * 30; t++)
            {
                if (t % 20 == 0 && t < 20 * 6) w.AppendItem(first, wood, 0f);
                sim.Tick();
            }
            int outItems = 0;
            for (int x = x0 + 2; x <= x0 + 6; x++) outItems += w.BeltPieces.Items[Piece(w, T(x, y0))].ItemCount;
            int intoItems = 0;
            for (int x = x0 - 5; x <= x0 - 1; x++) intoItems += w.BeltPieces.Items[Piece(w, T(x, y0 + 2))].ItemCount;
            output.WriteLine($"on the belt out {outItems}, on the belt in {intoItems}");
            Assert.True(outItems > 0, "the store gives its wood out onto the belt drawn out of it");
            Assert.Equal(0, intoItems);                                                       // nothing backed up into the belt at the junction
        }

        static int Left(string kind, string westItem, string eastItem, int rules)
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            var half = sim.World.FootHalf(sim.Content.Tables.FindBuilding(kind), 0);   // its footprint as its row gives it, at rotation 0
            int x0 = 8, y0 = 8, door = y0 + (int)System.MathF.Round(2 * half.y / GameContent.TileSize);
            var b = sim.Apply(new PlaceBuilding(kind, new Vec2(x0 * GameContent.TileSize + half.x, y0 * GameContent.TileSize + half.y), 0));
            Assert.True(b.Ok, b.ToString());
            var j = sim.Apply(new PlaceBuilding("belt_junction", T(x0, door), 0));
            Assert.True(j.Ok, j.ToString());
            var west = sim.Apply(new PlaceBelt(new List<Vec2> { T(x0 - 5, door), T(x0 - 1, door) }));
            Assert.True(west.Ok, west.ToString());
            var east = sim.Apply(new PlaceBelt(new List<Vec2> { T(x0 + 5, door), T(x0 + 1, door) }));
            Assert.True(east.Ok, east.ToString());
            G.Run(sim, 20 * 2);
            var w = sim.World;
            int wFirst = Piece(w, T(x0 - 5, door)), eFirst = Piece(w, T(x0 + 5, door));
            Assert.True(wFirst >= 0 && eFirst >= 0);
            int wi = sim.State.ItemIndex(westItem), ei = sim.State.ItemIndex(eastItem);
            int put = 0, left = 0;
            for (int t = 0; t < 20 * 40; t++)
            {
                if (t % 20 == 0 && t < 20 * 6) { w.AppendItem(wFirst, wi, 0f); w.AppendItem(eFirst, ei, 0f); put += 2; }
                sim.Tick();
            }
            left = OnTheWay(w);
            Assert.Equal(12, put);
            return left;
        }
    }
}
