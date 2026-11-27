using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The junction (DESIGN.md, 7 Nov): one tile, belts in on any side, belts out on any side, outputs taken in turn. 1 in 2 out is a fork,
    // 3 in 1 out a merge. T(x, y) is the centre of tile (x, y), as in TileTests.
    public class JunctionTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public JunctionTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);
        static readonly (int x, int y)[] Dir = { (0, 1), (1, 0), (0, -1), (-1, 0) }; // north, east, south, west

        static Hollowtide.Game.Sim Rich()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(5, map: map);
        }

        static int Junction(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var r = sim.Apply(new PlaceBuilding("belt_junction", at, 0));
            Assert.True(r.Ok, r.ToString());
            return r.Id;
        }

        static int Belt(Hollowtide.Game.Sim sim, params Vec2[] points)
        {
            var r = sim.Apply(new PlaceBelt(L(points)));
            Assert.True(r.Ok, $"{r} {string.Join(" ", points)}");
            return r.Id;
        }

        static Building Of(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            return sim.World.Buildings.Items[s];
        }

        /// <summary>Items on the belt tiles from a to b (a straight run).</summary>
        static int ItemsOn(Hollowtide.Game.Sim sim, Vec2 a, Vec2 b)
        {
            int n = 0;
            var g = sim.World.Grid;
            int x0 = g.CellX(System.Math.Min(a.x, b.x)), x1 = g.CellX(System.Math.Max(a.x, b.x)), y0 = g.CellY(System.Math.Min(a.y, b.y)), y1 = g.CellY(System.Math.Max(a.y, b.y));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int s = sim.World.BeltOn(y * g.Width + x);
                    if (s >= 0) n += sim.World.BeltPieces.Items[s].ItemCount;
                }
            return n;
        }

        static void Put(Hollowtide.Game.Sim sim, int pieceId, int item)
        {
            Assert.True(sim.World.BeltPieces.TryResolve(pieceId, out int p));
            sim.World.AppendItem(p, item, 0f);
        }

        [Fact]
        public void One_in_two_out_alternates()
        {
            var sim = Rich();
            int j = Junction(sim, T(6, 4));
            Assert.Equal(255, Of(sim, j).LastOutSide);
            int input = Belt(sim, T(2, 4), T(5, 4));
            Belt(sim, T(7, 4), T(11, 4));
            Belt(sim, T(6, 5), T(6, 9));
            G.Run(sim, 1);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 6; i++) { Put(sim, input, wood); G.Run(sim, 20); }
            G.Run(sim, 20 * 40);
            Assert.Equal(3, ItemsOn(sim, T(7, 4), T(11, 4)));
            Assert.Equal(3, ItemsOn(sim, T(6, 5), T(6, 9)));
            Assert.Contains(Of(sim, j).LastOutSide, new byte[] { 0, 1 });                      // the paddle: east or north, the last way it gave
        }

        [Fact]
        public void Three_in_one_out_shares()
        {
            var sim = Rich();
            Junction(sim, T(8, 10));
            Belt(sim, T(9, 10), T(24, 10));                                                   // 16 m, room for 12
            var ins = new[] { Belt(sim, T(4, 10), T(7, 10)), Belt(sim, T(8, 14), T(8, 11)), Belt(sim, T(8, 6), T(8, 9)) };
            G.Run(sim, 1);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 4; i++) { foreach (int p in ins) Put(sim, p, wood); G.Run(sim, 20); }
            for (int t = 0; t < 20 * 60 && ItemsOn(sim, T(9, 10), T(24, 10)) < 6; t++) G.Run(sim, 1);
            Assert.Equal(6, ItemsOn(sim, T(9, 10), T(24, 10)));
            var left = new[] { ItemsOn(sim, T(4, 10), T(7, 10)), ItemsOn(sim, T(8, 11), T(8, 14)), ItemsOn(sim, T(8, 6), T(8, 9)) };
            Assert.True(left.Max() - left.Min() <= 1, string.Join(",", left)); // each gave its turn
            G.Run(sim, 20 * 60);
            Assert.Equal(12, ItemsOn(sim, T(9, 10), T(24, 10)));
        }

        [Fact]
        public void A_junction_with_no_way_out_holds_the_items_on_their_belt()
        {
            var sim = Rich();
            int j = Junction(sim, T(6, 4));
            int input = Belt(sim, T(2, 4), T(5, 4));
            G.Run(sim, 1);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 3; i++) { Put(sim, input, wood); G.Run(sim, 20); }
            G.Run(sim, 20 * 20);
            Assert.Equal(3, ItemsOn(sim, T(2, 4), T(5, 4)));
            Assert.Equal(0, Of(sim, j).CrossCount);
            Assert.Equal(1, Of(sim, j).InPieceCount);
        }

        [Fact]
        public void A_belt_dragged_into_any_side_feeds_it()
        {
            for (int side = 0; side < 4; side++)
            {
                var sim = Rich();
                int j = Junction(sim, T(6, 4));
                var (dx, dy) = Dir[side];
                Belt(sim, T(6 + 4 * dx, 4 + 4 * dy), T(6 + dx, 4 + dy));
                G.Run(sim, 1);
                Assert.True(Of(sim, j).InPieceCount == 1, $"side {side}");
                Assert.Equal(0, Of(sim, j).OutWayCount);
                var links = sim.BuildingLinks(j).ToList();
                Assert.Contains(links, l => !l.Out && l.Side == side);
            }
        }

        [Fact]
        public void A_belt_dragged_away_from_any_side_takes_from_it()
        {
            for (int side = 0; side < 4; side++)
            {
                var sim = Rich();
                int j = Junction(sim, T(6, 4));
                var (dx, dy) = Dir[side];
                Belt(sim, T(6 + dx, 4 + dy), T(6 + 4 * dx, 4 + 4 * dy));
                G.Run(sim, 1);
                Assert.True(Of(sim, j).OutWayCount == 1, $"side {side}");
                Assert.Equal(OutWayKind.BeltStart, Of(sim, j).OutWays[0].Kind);
                Assert.Equal(0, Of(sim, j).InPieceCount);
                var links = sim.BuildingLinks(j).ToList();
                Assert.Contains(links, l => l.Out && l.Side == side);
            }
        }

        [Fact]
        public void The_ghost_and_the_hover_show_a_touching_tower_fed_and_a_touching_maker_feeding()
        {
            var sim = Rich();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(7, 4, 2), 0));          // 2 by 2, its west edge on the junction
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(3, 3, 3), 270));            // 3 by 3, its front (east, turned) on the junction
            Assert.True(tower.Ok && mill.Ok, $"{tower} {mill}");
            G.Run(sim, 1);
            var ghost = sim.Check(new PlaceBuilding("belt_junction", T(6, 4), 0));
            Assert.Contains(ghost.Links, l => l.OtherId == tower.Id && l.OtherKind == "building" && l.Out && l.Side == 1);
            Assert.Contains(ghost.Links, l => l.OtherId == mill.Id && l.OtherKind == "building" && !l.Out && l.Side == 3);
            int j = Junction(sim, T(6, 4));
            G.Run(sim, 1);
            var hover = sim.BuildingLinks(j).ToList();
            Assert.Contains(hover, l => l.OtherId == tower.Id && l.Out);
            Assert.Contains(hover, l => l.OtherId == mill.Id && !l.Out);
            Assert.Equal(1, Of(sim, j).OutWayCount);                                           // and the items really go that way
            Assert.Equal(1, Of(sim, j).InFromCount);
        }

        [Fact]
        public void A_junction_feeds_a_touching_maker_at_its_back_and_not_at_its_side()
        {
            // turned 90 its back is east, on the junction; rules 78: at 0 that east side takes too; at 270 east is its front and never takes
            foreach (var (rotation, feeds) in new[] { (90, true), (0, true), (270, false) })
            {
                var sim = Rich(); sim.World.Rules = World.RulesOnePort - 1;   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
                var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(3, 3, 3), rotation));
                Assert.True(mill.Ok, mill.ToString());
                int j = Junction(sim, T(6, 4));
                G.Run(sim, 1);
                Assert.Equal(feeds ? 1 : 0, Of(sim, j).OutWayCount);
                Assert.Equal(feeds, sim.BuildingLinks(j).Any(l => l.OtherId == mill.Id && l.Out));
            }
        }

        [Fact]
        public void Two_junctions_touching_with_no_belt_on_either_do_not_link()
        {
            var sim = Rich();
            int a = Junction(sim, T(6, 4)), b = Junction(sim, T(7, 4));
            G.Run(sim, 1);
            Assert.Equal(0, Of(sim, a).OutWayCount + Of(sim, a).InFromCount);
            Assert.Equal(0, Of(sim, b).OutWayCount + Of(sim, b).InFromCount);
        }

        /// <summary>
        /// Two junctions in a row (Yassine, 8 Nov: "2 junctions in a row seems to be a problem"; decided: touching junctions link like a belt tile between them,
        /// the first gives into the second, any pairing). The first is a fork (a second way out, north) or a merge (a second way in, from the south); the
        /// second a fork (out east and north), a merge (out east, a second way in from the south) or a turn (its one way out goes north). Six items in from
        /// the west, one a second: all six come out somewhere past the line within 12 s of the last, and some pass the second.
        /// </summary>
        [Theory]
        [InlineData(0, "fork", "fork")] [InlineData(0, "fork", "merge")] [InlineData(0, "fork", "turn")]
        [InlineData(0, "merge", "fork")] [InlineData(0, "merge", "merge")] [InlineData(0, "merge", "turn")]
        [InlineData(1, "fork", "fork")] [InlineData(1, "fork", "merge")] [InlineData(1, "merge", "merge")] [InlineData(1, "merge", "turn")]
        [InlineData(2, "fork", "fork")] [InlineData(2, "merge", "merge")] [InlineData(2, "merge", "turn")]
        public void Two_junctions_in_a_row_pass_every_item(int gap, string first, string second)
        {
            var sim = Rich();
            int ax = 6, bx = 7 + gap;
            int a = Junction(sim, T(ax, 4));
            var ok = sim.Check(new PlaceBuilding("belt_junction", T(bx, 4), 0));
            Assert.True(ok.Ok, "the second beside the first: " + ok);
            Junction(sim, T(bx, 4));
            if (gap > 0) Belt(sim, T(ax + 1, 4), T(bx - 1, 4));
            int input = Belt(sim, T(2, 4), T(ax - 1, 4));
            if (first == "fork") Belt(sim, T(ax, 5), T(ax, 9)); else Belt(sim, T(ax, 0), T(ax, 3));
            if (second != "turn") Belt(sim, T(bx + 1, 4), T(bx + 5, 4));
            if (second != "merge") Belt(sim, T(bx, 5), T(bx, 9)); else Belt(sim, T(bx, 0), T(bx, 3));
            G.Run(sim, 1);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 6; i++) { Put(sim, input, wood); G.Run(sim, 20); }
            G.Run(sim, 20 * 12);
            int past = ItemsOn(sim, T(bx + 1, 4), T(bx + 5, 4)) + (second != "merge" ? ItemsOn(sim, T(bx, 5), T(bx, 9)) : 0);
            int own = first == "fork" ? ItemsOn(sim, T(ax, 5), T(ax, 9)) : 0;
            Assert.True(past > 0, $"nothing passed the second ({first} into {second}, gap {gap})");
            Assert.Equal(6, past + own);
            if (first == "merge") Assert.Equal(6, past);
        }

        [Fact]
        public void A_belt_one_tile_long_runs_the_way_it_was_dragged_between_two_junctions_and_alone_it_is_a_bad_shape()
        {
            foreach (bool east in new[] { true, false })
            {
                var sim = Rich();
                int a = Junction(sim, T(6, 4)), b = Junction(sim, T(8, 4));
                var r = sim.Apply(new PlaceBelt(east ? L(T(6, 4), T(8, 4)) : L(T(8, 4), T(6, 4))));    // dragged from one junction onto the other
                Assert.True(r.Ok, r.ToString());
                G.Run(sim, 1);
                Assert.True(sim.World.BeltPieces.TryResolve(r.Id, out int p));
                Assert.Equal(east ? 1 : 3, sim.World.BeltPieces.Items[p].Out);
                Assert.Equal(1, Of(sim, east ? a : b).OutWayCount);
                Assert.Equal(1, Of(sim, east ? b : a).InPieceCount);
            }
            var lone = Rich();
            Assert.Equal(Reasons.BadShape, lone.Check(new PlaceBelt(L(T(12, 4), T(12, 4)))).Reason);
        }

        [Fact]
        public void Two_junctions_head_on_do_not_pass_items_back_and_forth()
        {
            var sim = Rich();
            int a = Junction(sim, T(6, 4)), b = Junction(sim, T(7, 4));
            Belt(sim, T(2, 4), T(5, 4));                                                         // runs east into the first
            Belt(sim, T(11, 4), T(8, 4));                                                        // runs west into the second
            G.Run(sim, 1);
            Assert.Equal(0, Of(sim, a).OutWayCount);
            Assert.Equal(0, Of(sim, b).OutWayCount);
        }

        [Fact]
        public void A_fork_is_refused_and_an_old_save_places_junctions()
        {
            var sim = Rich();
            Assert.Equal("unknown_kind", sim.Check(new PlaceSplitter(T(6, 4), 0)).Reason);
            var log = CommandLog.Read(new[]
            {
                "{\"seed\": 1, \"map\": \"first.json\", \"ring\": 0}",
                "{\"tick\": 5, \"cmd\": \"PlaceSplitter\", \"args\": {\"Pos\": {\"x\": 13, \"y\": 9}, \"Rotation\": 90}}",
                "{\"tick\": 6, \"cmd\": \"PlaceBuilding\", \"args\": {\"Kind\": \"belt_merge\", \"Pos\": {\"x\": 13, \"y\": 13}, \"Rotation\": 180}}",
            });
            Assert.Empty(log.Problems);
            Assert.Equal(new PlaceBuilding("belt_junction", new Vec2(13, 9), 0), log.Commands[0].cmd);
            Assert.Equal(new PlaceBuilding("belt_junction", new Vec2(13, 13), 0), log.Commands[1].cmd);
            Assert.True(sim.Apply(log.Commands[0].cmd).Ok);
        }

        [Fact]
        public void An_overflow_junction_sends_everything_out_of_its_front_and_the_rest_only_when_the_front_is_full()
        {
            var c = G.Content();
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            var j = sim.Apply(new PlaceBuilding("belt_overflow", T(6, 4), 90));                 // front south at 0, turned 90: west
            Assert.True(j.Ok, j.ToString());
            int input = Belt(sim, T(6, 9), T(6, 5));                                             // in from the north
            Belt(sim, T(5, 4), T(3, 4));                                                         // its front, west: three tiles
            Belt(sim, T(7, 4), T(11, 4));                                                        // a side way, east
            G.Run(sim, 20 * 3);                                                                  // the belts built
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 4; i++) { Put(sim, input, wood); G.Run(sim, 20); }
            G.Run(sim, 20 * 6);
            Assert.Equal(4, ItemsOn(sim, T(3, 4), T(5, 4)));                                     // all four to the front
            Assert.Equal(0, ItemsOn(sim, T(7, 4), T(11, 4)));
            for (int i = 0; i < 10; i++) { Put(sim, input, wood); G.Run(sim, 20); }              // the front backs up (it leads nowhere)
            G.Run(sim, 20 * 10);
            Assert.True(ItemsOn(sim, T(7, 4), T(11, 4)) > 0, "the overflow went east once the front was full");
        }

        /// <summary>
        /// 26 Nov, FTT-098 (his words: "I had an overflow junction right next to a junction. The overflow junction never managed to send towards
        /// the junction even tho it should have as priority. When I added a belt between them it worked normally"). An overflow junction turned
        /// to face west, fed from the north, a side belt east; on its front a plain junction (touching, or one belt tile away) with a belt on
        /// west, and (busy) a second belt into it from the south. Busy and touching was his case: both junctions fed, and the belt marks along
        /// their row running both ways, they did not link (rules 126: the overflow's front decides). Four items into the overflow, one a second:
        /// all four go out of its front, through the junction, none east.
        /// </summary>
        [Theory]
        [InlineData(0, false)] [InlineData(1, false)] [InlineData(0, true)] [InlineData(1, true)]
        public void An_overflow_junction_sends_its_front_into_a_junction_beside_it(int gap, bool busy)
        {
            var (west, east) = OverflowIntoJunction(gap, busy, World.RulesNow);
            Assert.True(4 == west && 0 == east, $"gap {gap}, busy {busy}: {west} wood went west through the junction, {east} east");
        }

        /// <summary>Before rules 126 the touching pair, both fed, did not link: everything went out of the overflow's side.</summary>
        [Fact]
        public void Before_rules_126_a_busy_junction_beside_an_overflow_got_nothing() => Assert.Equal((0, 4), OverflowIntoJunction(0, true, World.RulesFrontJoins - 1));

        /// <summary>The layout of the two tests above; the wood that went west through the junction and east out of the overflow's side.</summary>
        static (int west, int east) OverflowIntoJunction(int gap, bool busy, int rules)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            const int X = 16;                                                                     // clear room west for the belt on
            int jx = X - 1 - gap;
            var ov = sim.Apply(new PlaceBuilding("belt_overflow", T(X, 4), 90));                // front west
            Assert.True(ov.Ok, ov.ToString());
            Junction(sim, T(jx, 4));
            if (gap > 0) Belt(sim, T(X, 4), T(jx, 4));                                           // one tile, dragged from the overflow onto the junction
            int input = Belt(sim, T(X, 9), T(X, 5));                                             // in from the north
            Belt(sim, T(jx - 1, 4), T(jx - 12, 4));                                              // on out of the junction, west
            Belt(sim, T(X + 1, 4), T(X + 5, 4));                                                        // the overflow's side way, east
            int other = busy ? Belt(sim, T(jx, -2), T(jx, 3)) : -1;                              // a second way into the junction, from the south
            G.Run(sim, 20 * 3);
            int wood = sim.State.ItemIndex("wood"), stone = sim.State.ItemIndex("stone");
            for (int i = 0; i < 4; i++)
                for (int t = 0; t < 4; t++) { if (t == 0) Put(sim, input, wood); if (busy) Put(sim, other, stone); G.Run(sim, 5); }
            G.Run(sim, 20 * 6);
            int west = 0, east = 0;
            var g = sim.World.Grid;
            for (int x = jx - 12; x <= X + 5; x++)
            {
                int b = sim.World.BeltOn(g.CellOf(T(x, 4)));
                if (b < 0) continue;
                ref readonly var piece = ref sim.World.BeltPieces.Items[b];
                for (int h = piece.Head, n = 0; h != -1 && n < piece.ItemCount; n++, h = sim.World.BeltItems.next[h])
                    if (sim.World.BeltItems.item[h] == wood) { if (x < jx) west++; else if (x > X) east++; }
            }
            return (west, east);
        }
    }
}
