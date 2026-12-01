using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 7 Nov afternoon: the belts decide a building's sides; since 8 Nov ("Makers take in at the back and give out at the front")
    // a maker has one axis, in at north and out at south at rotation 0, turned clockwise: 270 takes from the west and gives east, 180 takes
    // from the south and gives north. T(x, y) is the centre of tile (x, y), on open ground east of the fire.
    // A sawmill (3 by 3) stands on tiles 6 to 8 by 5 to 7 here, centred on T(7, 6).
    public class FreeSidesTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public FreeSidesTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);
        static readonly Vec2 Mill = T(7, 6);
        const int Second = 20;

        static Hollowtide.Game.Sim Rich(int rules = World.RulesNow)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(5, map: map, rules: rules);
        }

        static int Sawmill(Hollowtide.Game.Sim sim, int rotation = 0)
        {
            var r = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(Mill, sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")].Size), rotation));
            Assert.True(r.Ok, r.ToString());
            return r.Id;
        }

        static int Lay(Hollowtide.Game.Sim sim, params Vec2[] points)
        {
            var r = sim.Apply(new PlaceBelt(L(points)));
            Assert.True(r.Ok, r.ToString());
            return r.Id;
        }

        static void Wood(Hollowtide.Game.Sim sim, int pieceId, int count)
        {
            G.Run(sim, 1);
            sim.World.BeltPieces.TryResolve(pieceId, out int slot);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < count; i++) { Assert.True(sim.World.AppendItem(slot, wood, 0f)); G.Run(sim, Second); }
        }

        /// <summary>What has come to rest on this line, its tiles from first to last.</summary>
        static int Carried(Hollowtide.Game.Sim sim, int item, params Vec2[] tiles)
        {
            int n = 0;
            foreach (var at in tiles)
            {
                int s = sim.World.BeltOn(sim.World.Grid.CellOf(at));
                Assert.True(s >= 0, $"a belt at {at}");
                for (int it = sim.World.BeltPieces.items[s].Head; it != -1; it = sim.World.BeltItems.next[it])
                    if (sim.World.BeltItems.item[it] == item) n++;
            }
            return n;
        }

        static ref Building B(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Buildings.TryResolve(id, out int s)); return ref sim.World.Buildings.items[s]; }

        [Fact]
        public void Wood_in_from_the_west_and_planks_out_to_the_east_in_a_straight_line()
        {
            var sim = Rich();
            int mill = Sawmill(sim, 270);
            var near = T(5, 6);
            int feed = Lay(sim, T(2, 6), near);
            Lay(sim, T(9, 6), T(12, 6));
            Wood(sim, feed, 6);
            G.Run(sim, 40 * Second);
            Assert.True(Carried(sim, sim.State.ItemIndex("plank"), T(9, 6), T(10, 6), T(11, 6), T(12, 6)) > 0);
            Assert.True(B(sim, mill).OutWayCount == 1);
        }

        [Fact]
        public void Wood_in_from_the_south_and_planks_out_to_the_north()
        {
            var sim = Rich();
            Sawmill(sim, 180);
            int feed = Lay(sim, T(7, 1), T(7, 4));
            Lay(sim, T(7, 8), T(7, 11));
            Wood(sim, feed, 6);
            G.Run(sim, 40 * Second);
            Assert.True(Carried(sim, sim.State.ItemIndex("plank"), T(7, 8), T(7, 9), T(7, 10), T(7, 11)) > 0);
        }

        [Fact]
        public void Only_the_front_gives_a_belt_from_the_side_starts_nothing()
        {
            var sim = Rich(World.RulesOnePort - 1);   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            Sawmill(sim, 270);
            int feed = Lay(sim, T(2, 6), T(5, 6));
            Lay(sim, T(9, 6), T(12, 6));
            Assert.Equal("out_of_in_side", sim.Check(new PlaceBelt(L(T(7, 7), T(7, 11)))).Reason); // out of its north side, which takes (rules 78)
            Lay(sim, T(7, 8), T(7, 11));                                                          // from an open start just beside it
            Wood(sim, feed, 12);
            G.Run(sim, 60 * Second);
            int plank = sim.State.ItemIndex("plank");
            int east = Carried(sim, plank, T(9, 6), T(10, 6), T(11, 6), T(12, 6)), north = Carried(sim, plank, T(7, 8), T(7, 9), T(7, 10), T(7, 11));
            Assert.True(east > 0 && north == 0, $"east {east}, north {north}");
        }

        [Fact]
        public void Only_the_back_takes_a_belt_into_the_side_is_refused()
        {
            var sim = Rich(World.RulesMakerSides - 1);   // before rules 78 (three sides take since)
            int mill = Sawmill(sim, 270);
            int west = Lay(sim, T(2, 6), T(5, 6));
            Assert.Equal("no_input", sim.Check(new PlaceBelt(L(T(7, 1), T(7, 5)))).Reason);     // into its south side
            Wood(sim, west, 1);
            G.Run(sim, 10 * Second);
            Assert.True(B(sim, mill).OutTotal + B(sim, mill).StockTotal > 0);
        }

        [Fact]
        public void A_belt_alongside_carries_nothing_in_or_out()
        {
            var sim = Rich(World.RulesBeltEndSide - 1);   // its feed stops at the west side, which rules 166 refuses (OnePortTests)
            int mill = Sawmill(sim);
            Lay(sim, T(4, 8), T(10, 8));                                                          // past the north side, from an open start
            int feed = Lay(sim, T(2, 6), T(5, 6));
            Wood(sim, feed, 3);
            G.Run(sim, 30 * Second);
            Assert.Equal(0, B(sim, mill).OutWayCount);
            Assert.Equal(0, Carried(sim, sim.State.ItemIndex("plank"), T(4, 8), T(5, 8), T(6, 8), T(7, 8), T(8, 8), T(9, 8), T(10, 8)));
            Assert.DoesNotContain(sim.BuildingLinks(mill), l => l.Side == 0);
        }

        [Fact]
        public void A_line_turning_away_beside_a_building_keeps_its_road()
        {
            var sim = Rich();
            int mill = Sawmill(sim);
            int feed = Lay(sim, T(4, 8), T(7, 8), T(7, 11));                                      // along the north side, then north, away from it
            G.Run(sim, 1);
            Assert.Equal(0, B(sim, mill).OutWayCount);
            Wood(sim, feed, 1);
            G.Run(sim, 30 * Second);
            Assert.Equal(1, Carried(sim, sim.State.ItemIndex("wood"), T(7, 11)));
        }

        [Fact]
        public void Only_the_rotation_facing_the_line_carries_it()
        {
            foreach (int rotation in new[] { 0, 90, 180, 270 })
            {
                var sim = Rich(World.RulesMakerSides - 1);
                Sawmill(sim, rotation);
                var feed = sim.Check(new PlaceBelt(L(T(2, 6), T(6, 6))));                     // ends in its west side
                var take = sim.Check(new PlaceBelt(L(T(8, 6), T(12, 6))));
                Assert.Equal(rotation == 270, feed.Ok);                                           // west is its back only at 270
                Assert.Equal(rotation == 270, take.Ok);                                           // east is its front only at 270
            }
            // rules 78: every side but the front takes; the front (west at 90) refuses a belt brought in
            foreach (int rotation in new[] { 0, 90, 180, 270 })
            {
                var sim = Rich(World.RulesOnePort - 1);   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
                Sawmill(sim, rotation);
                var feed = sim.Check(new PlaceBelt(L(T(2, 6), T(6, 6))));
                var take = sim.Check(new PlaceBelt(L(T(8, 6), T(12, 6))));
                if (rotation == 90) Assert.Equal("into_out_side", feed.Reason); else Assert.True(feed.Ok, $"feed at {rotation}");
                Assert.Equal(rotation == 270, take.Ok);
            }
        }

        [Fact]
        public void Links_tell_which_belts_connect_on_the_ghost_and_on_the_building()
        {
            var sim = Rich();
            Lay(sim, T(2, 6), T(5, 6));
            Lay(sim, T(9, 6), T(12, 6));
            var kind = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")];
            var ghost = sim.Check(new PlaceBuilding("sawmill", sim.SnapBuilding(Mill, kind.Size), 270));
            Assert.True(ghost.Ok, ghost.ToString());
            Assert.Contains(ghost.Links, l => l.OtherKind == "belt" && !l.Out && l.Side == 3);
            Assert.Contains(ghost.Links, l => l.OtherKind == "belt" && l.Out && l.Side == 1);
            int mill = Sawmill(sim, 270);
            G.Run(sim, 1);
            Assert.Contains(sim.BuildingLinks(mill), l => !l.Out && l.Side == 3);
            Assert.Contains(sim.BuildingLinks(mill), l => l.Out && l.Side == 1);
        }

        [Fact]
        public void Makers_read_their_axis_the_rest_keep_every_side_and_the_junction_takes_and_gives_on_all_sides()
        {
            var o = TestGame.Options(so => so.StartLevel = 5);
            var built = GameContent.Build(G.Content(), o.MaxRing, o.Profile);
            for (int k = 0; k < built.Tables.Buildings.Count; k++)
            {
                var b = built.Tables.Buildings[k];
                if (b.Role == BuildingRole.Refiner) { Assert.Contains(b.InSides, new[] { Sides.North, Sides.North | Sides.East | Sides.West }); Assert.Equal(Sides.South, b.OutSides); } // two kind makers take in on three sides (content 48e5741)
                else if (b.Role != BuildingRole.Merge) { Assert.Equal(-1, b.InSides); Assert.Equal(-1, b.OutSides); }
            }
            var junction = built.Tables.Buildings[built.Tables.FindBuilding("belt_junction")];
            Assert.Equal(Sides.All, World.InSidesFor(junction));
            Assert.Equal(Sides.All, World.OutSidesFor(junction));
        }

        [Fact]
        public void An_old_log_placing_a_turned_building_replays_the_same()
        {
            var log = new Command[] { new PlaceBuilding("sawmill", G.Foot(6, 5, 3), 90), new PlaceBelt(L(T(7, 8), T(7, 12))), new PlaceBelt(L(T(2, 6), T(5, 6))) };
            var one = Rich();
            var two = Rich();
            foreach (var c in log) { Assert.True(one.Apply(c).Ok); Assert.True(two.Apply(c).Ok); G.Run(one, 20); G.Run(two, 20); }
            G.Run(one, 200);
            G.Run(two, 200);
            Assert.Equal(one.Hash(), two.Hash());
        }
    }

    // A new line under a bridge standing alone (BridgeTests has the rest).
    public class UnderABridgeTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Lone()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            Assert.True(sim.Apply(new PlaceBelt(L(T(7, 9), T(7, 3)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, 6), T(10, 6)))).Ok);
            G.Run(sim, 1);
            int cell = sim.World.Grid.CellOf(T(7, 5));
            Assert.True(sim.Apply(new RemoveBeltRun(sim.World.BeltPieces.items[sim.World.BeltOn(cell)].Id)).Ok);
            return sim;
        }

        [Fact]
        public void A_broken_lower_belt_is_laid_again_under_the_bridge_and_both_flow()
        {
            var sim = Lone();
            var w = sim.World;
            int cell = w.Grid.CellOf(T(7, 6));
            int bridge = w.BeltPieces.items[w.BeltOn(cell)].Id;
            var ghost = sim.Check(new PlaceBelt(L(T(7, 9), T(7, 3))));
            Assert.True(ghost.Ok, ghost.ToString());
            Assert.Empty(ghost.Bridges);
            int wood = sim.World.Pile[sim.State.ItemIndex("wood")];
            Assert.True(sim.Apply(new PlaceBelt(L(T(7, 9), T(7, 3)))).Ok);
            Assert.False(w.BeltPieces.items[w.BeltOn(cell)].Bridge);
            Assert.Equal(bridge, w.BeltPieces.items[w.BridgeOn(cell)].Id);
            Assert.Equal(wood - 2, sim.World.Pile[sim.State.ItemIndex("wood")]);                  // seven plain tiles at a quarter wood, the bridge costs nothing more
            G.Run(sim, 1);
            int stone = sim.State.ItemIndex("stone"), item = sim.State.ItemIndex("wood");
            var starts = new[] { (T(7, 9), stone), (T(4, 6), item) };
            foreach (var (at, what) in starts)
            {
                int slot = w.BeltOn(w.Grid.CellOf(at));
                Assert.True(w.AppendItem(slot, what, 0f));
            }
            G.Run(sim, 30 * 20);
            Assert.Equal(stone, w.BeltItems.item[w.BeltPieces.items[w.BeltOn(w.Grid.CellOf(T(7, 3)))].Head]);
            Assert.Equal(item, w.BeltItems.item[w.BeltPieces.items[w.BeltOn(w.Grid.CellOf(T(10, 6)))].Head]);
        }

        [Fact]
        public void One_tile_laid_under_it_works_too_and_a_bend_there_is_refused()
        {
            var sim = Lone();
            Assert.Equal(Reasons.NoCross, sim.Check(new PlaceBelt(L(T(7, 8), T(7, 6), T(9, 6)))).Reason);
            var tile = sim.Apply(new PlaceBeltPiece(T(7, 6), 2));
            Assert.True(tile.Ok, tile.ToString());
            int cell = sim.World.Grid.CellOf(T(7, 6));
            Assert.True(sim.World.BridgeOn(cell) >= 0);
            Assert.Equal(2, sim.World.BeltPieces.items[sim.World.BeltOn(cell)].Out);
        }

        [Fact]
        public void The_router_walks_under_it_at_a_plain_tile()
        {
            var sim = Lone();
            var route = sim.RouteBeltPoints(T(7, 9), T(7, 3));
            Assert.True(route.Ok, route.Reason);
            Assert.Equal(2, route.Points.Count);
            Assert.Empty(sim.Check(new PlaceBelt(route.Points.ToList())).Bridges);
        }
    }
}
