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
    /// 26 Nov (refiner-footprint-2x1, the new sawmill and fletcher are 2 by 1 tiles): a building row may say "depth" beside "tiles". Here the
    /// sawmill is made 1 wide and 2 deep: at rotation 0 its long side runs north to south and its out side (south) is a short end; R turns it.
    /// It must hold exactly its two tiles and block walkers on those two only. FTT-420 (27 Nov late, one belt wide, rules 150): it takes a belt
    /// only at its in end (north at rotation 0), gives only at its out end, and its long sides take nothing. The test writes the row whole, so
    /// the frozen and the live content agree. World.Footprint.cs is the one reader of the ground a building covers.
    /// </summary>
    public class FootprintTests
    {
        readonly ITestOutputHelper output;
        public FootprintTests(ITestOutputHelper o) { output = o; }

        const int X0 = 10, Y0 = 10;

        static ContentSet Content()
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["sawmill"]!;   // two wood in, one plank out; in north, out south
            row["tiles"] = 1;
            row["depth"] = 2;
            row["in"] = "north"; row["out"] = "south"; row.Remove("lanes"); row.Remove("laneTwoStep");
            var mason = (JObject)c.Buildings["mason"]!;   // the square one beside it
            mason["tiles"] = 3; mason.Remove("depth");
            return c;
        }

        static Hollowtide.Game.Sim New()
        {
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static bool Long(int rotation) => rotation % 180 == 0;   // the long side runs north to south

        /// <summary>The two tiles it should cover, lower left (X0, Y0).</summary>
        static List<(int x, int y)> Expected(int rotation) => Long(rotation) ? new List<(int, int)> { (X0, Y0), (X0, Y0 + 1) } : new List<(int, int)> { (X0, Y0), (X0 + 1, Y0) };

        static Vec2 Centre(int rotation) => Long(rotation) ? new Vec2((X0 + 0.5f) * GameContent.TileSize, (Y0 + 1f) * GameContent.TileSize) : new Vec2((X0 + 1f) * GameContent.TileSize, (Y0 + 0.5f) * GameContent.TileSize);

        static int Place(Hollowtide.Game.Sim sim, int rotation)
        {
            var r = sim.Apply(new PlaceBuilding("sawmill", Centre(rotation), rotation));
            Assert.True(r.Ok, r.ToString());
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int slot));
            G.Run(sim, 2);
            return slot;
        }

        static readonly int[] Dx = { 0, 1, 0, -1 }, Dy = { 1, 0, -1, 0 };

        [Theory]
        [InlineData(0)]
        [InlineData(90)]
        [InlineData(180)]
        [InlineData(270)]
        public void A_two_by_one_holds_and_blocks_exactly_its_two_tiles_at_every_turn(int rotation)
        {
            var sim = New();
            int slot = Place(sim, rotation);
            var w = sim.World; var g = w.Grid;
            var held = new List<(int, int)>(); var blocking = new List<(int, int)>();
            for (int y = Y0 - 3; y <= Y0 + 4; y++)
                for (int x = X0 - 3; x <= X0 + 4; x++)
                {
                    int c = g.CellOf(G.T(x, y));
                    if (w.BuildingOn(c) == slot) held.Add((x, y));
                    if (g.blocker[c] != 0) blocking.Add((x, y));
                }
            output.WriteLine($"rotation {rotation}: holds {string.Join(" ", held)}, walkers blocked on {string.Join(" ", blocking)}");
            Assert.Equal(Expected(rotation), held);
            Assert.Equal(Expected(rotation), blocking);   // the walkers' ground: they go round these two tiles and no others
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            int i = System.Array.IndexOf(s.BuildingId, w.Buildings.Items[slot].Id);
            Assert.True(i >= 0);
            Assert.Equal(Long(rotation) ? (1, 2) : (2, 1), (s.BuildingTilesX[i], s.BuildingTilesY[i]));
        }

        [Fact]
        public void A_square_building_says_its_size_twice_in_the_snapshot()
        {
            var sim = New();
            var r = sim.Apply(new PlaceBuilding("mason", G.Foot(X0, Y0, 3), 90));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            var s = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(s);
            int i = System.Array.IndexOf(s.BuildingId, r.Id);
            Assert.Equal((3, 3), (s.BuildingTilesX[i], s.BuildingTilesY[i]));
        }

        /// <summary>The placing ghost reads the width and the depth from the catalog: the sawmill made 1 by 2 says 1 and 2, the mason 3 and 3.</summary>
        [Fact]
        public void The_catalog_gives_width_and_depth()
        {
            var files = new Dictionary<string, string>();
            foreach (var path in System.IO.Directory.GetFiles(Fixtures.ContentDir, "*.json")) files[System.IO.Path.GetFileNameWithoutExtension(path)] = System.IO.File.ReadAllText(path);
            var rows = JObject.Parse(files["buildings"]);
            rows["sawmill"]!["tiles"] = 1; rows["sawmill"]!["depth"] = 2;
            rows["mason"]!["tiles"] = 3; ((JObject)rows["mason"]!).Remove("depth");
            files["buildings"] = rows.ToString();
            var c = Catalog.From(files);
            Assert.Equal((1f, 2f), (c.Building("sawmill").Tiles, c.Building("sawmill").DepthTiles));
            Assert.Equal((3f, 3f), (c.Building("mason").Tiles, c.Building("mason").DepthTiles));
        }

        /// <summary>Every tile edge round the footprint, as (the tile outside, the side of the building it touches), clockwise from the north.</summary>
        static List<(int x, int y, int side)> Rim(int rotation)
        {
            var tiles = Expected(rotation);
            var rim = new List<(int, int, int)>();
            for (int side = 0; side < 4; side++)
                foreach (var (x, y) in tiles)
                {
                    var n = (x + Dx[side], y + Dy[side]);
                    if (!tiles.Contains(n)) rim.Add((n.Item1, n.Item2, side));
                }
            return rim;
        }

        public static IEnumerable<object[]> RimEdges()
        {
            foreach (int rotation in new[] { 0, 90 })
                for (int i = 0; i < 6; i++) yield return new object[] { rotation, i };
        }

        /// <summary>
        /// A belt laid up to one tile edge of its rim: at the in end it carries wood in; on a long side nothing goes in; on the out end nothing goes
        /// in, and a belt drawn away from it is the one that carries planks out. Six edges round a 2 by 1: two ends and two on each long side.
        /// </summary>
        [Theory]
        [MemberData(nameof(RimEdges))]
        public void A_belt_joins_only_at_the_in_end_and_planks_leave_only_at_the_out_end(int rotation, int edge)
        {
            var rim = Rim(rotation);
            Assert.Equal(6, rim.Count);
            var (x, y, side) = rim[edge];
            int outSide = Sides.FirstSide(Sides.Rotate(Sides.South, rotation));
            int inSide = Sides.FirstSide(Sides.Rotate(Sides.North, rotation));
            var sim = New();
            int slot = Place(sim, rotation);
            var w = sim.World;
            int wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            if (side != outSide && side != inSide)
            {
                // Rules 166 (1 Dec, his game): a belt stopping against a long side is refused, not laid to carry nothing.
                var refused = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(x + 3 * Dx[side], y + 3 * Dy[side]), G.T(x, y) }));
                Assert.Equal("belt_meets_no_port", refused.Reason);
            }
            else if (side != outSide)
            {
                var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(x + 3 * Dx[side], y + 3 * Dy[side]), G.T(x, y) }));
                Assert.True(belt.Ok, $"rotation {rotation}, edge {edge} (side {side}): {belt}");
                G.Run(sim, 2);
                int first = Piece(w, G.T(x + 3 * Dx[side], y + 3 * Dy[side]));
                Assert.True(first >= 0);
                for (int t = 0; t < 20 * 12; t++) { if (t % 20 == 0 && t < 20 * 4) w.AppendItem(first, wood, 0f); sim.Tick(); }
                int left = 0;
                for (int k = 0; k <= 3; k++) { int p = Piece(w, G.T(x + k * Dx[side], y + k * Dy[side])); if (p >= 0) left += w.BeltPieces.Items[p].ItemCount; }
                ref readonly Building b = ref w.Buildings.items[slot];
                output.WriteLine($"rotation {rotation}, edge {edge} (side {side}): {left} left on the belt, stock {b.Stock[wood]}, planks {b.Out[plank]}");
                bool took = b.Stock[wood] + 2 * b.Out[plank] + 2 * b.OutTotal > 0 || b.Progress > 0;
                if (side == inSide)
                {
                    Assert.Equal(0, left);                                                        // all four went in
                    Assert.True(took, $"rotation {rotation}, edge {edge}: the sawmill has the wood");
                }
                else
                {
                    Assert.Equal(4, left);                                                        // a long side: the wood waits on the belt
                    Assert.False(took, $"rotation {rotation}, edge {edge}: a long side took wood");
                }
            }
            else
            {
                var away = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(x, y), G.T(x + 3 * Dx[side], y + 3 * Dy[side]) }));
                Assert.True(away.Ok, $"rotation {rotation}, the out end: {away}");
                G.Run(sim, 2);
                var ev = new EventBuffer(4096);
                for (int i = 0; i < 8; i++) Assert.True(w.Insert(ref w.Buildings.items[slot], wood, ev));
                G.Run(sim, 20 * 15);
                int planks = 0;
                for (int k = 0; k <= 3; k++) { int p = Piece(w, G.T(x + k * Dx[side], y + k * Dy[side])); if (p >= 0) planks += w.BeltPieces.Items[p].ItemCount; }
                output.WriteLine($"rotation {rotation}, the out end: {planks} planks on the belt");
                Assert.True(planks > 0, "planks leave by the out end");
            }
        }

        /// <summary>The out side is one short end only: its sockets give on that side alone, and take on the other short end alone.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(90)]
        [InlineData(180)]
        [InlineData(270)]
        public void It_gives_only_on_its_short_out_end(int rotation)
        {
            var sim = New();
            int slot = Place(sim, rotation);
            int outSide = Sides.FirstSide(Sides.Rotate(Sides.South, rotation));
            for (int side = 0; side < 4; side++)
            {
                Assert.Equal(side == outSide, sim.World.GivesOn(slot, side));
                Assert.Equal(side == (outSide + 2) % 4, sim.World.TakesOn(slot, side));
            }
            bool shortEnd = Long(rotation) ? outSide % 2 == 0 : outSide % 2 == 1;
            Assert.True(shortEnd, "the out side is a short end");
        }

        static int Piece(World w, Vec2 at)
        {
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p) && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(at)) return p;
            return -1;
        }
    }
}
