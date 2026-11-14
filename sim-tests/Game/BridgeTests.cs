using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 7 Nov afternoon: belts cross on a bridge. T(x, y) is the centre of tile (x, y), on open ground east of the fire.
    public class BridgeTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);
        const int Second = 20;

        static MapData Open()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return map;
        }

        static Hollowtide.Game.Sim Rich() => G.Rich(5, map: Open());

        /// <summary>The shipping numbers: frames take time, a bridge costs its real price.</summary>
        static Hollowtide.Game.Sim Real()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(Open(), GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugGive("wood", 500));
            sim.Apply(new DebugGive("plank", 500));                                                 // a bridge costs planks since content d9fc833
            return sim;
        }

        static void Lay(Hollowtide.Game.Sim sim, params Vec2[] points)
        {
            var r = sim.Apply(new PlaceBelt(L(points)));
            Assert.True(r.Ok, r.ToString());
        }

        static int Pile(Hollowtide.Game.Sim sim, string item) => sim.World.Pile[sim.State.ItemIndex(item)];

        static ref BeltPiece Below(Hollowtide.Game.Sim sim, Vec2 at) => ref sim.World.BeltPieces.items[sim.World.BeltOn(sim.World.Grid.CellOf(at))];

        static ref BeltPiece Over(Hollowtide.Game.Sim sim, Vec2 at) => ref sim.World.BeltPieces.items[sim.World.BridgeOn(sim.World.Grid.CellOf(at))];

        static bool HasBridge(Hollowtide.Game.Sim sim, Vec2 at) => sim.World.BridgeOn(sim.World.Grid.CellOf(at)) >= 0;

        static void Put(Hollowtide.Game.Sim sim, Vec2 at, string item)
        {
            sim.World.BeltPieces.TryResolve(Below(sim, at).Id, out int slot);
            Assert.True(sim.World.AppendItem(slot, sim.State.ItemIndex(item), 0f));
        }

        static int ItemOn(Hollowtide.Game.Sim sim, in BeltPiece piece) => piece.ItemCount == 0 ? -1 : sim.World.BeltItems.item[piece.Head];

        [Fact]
        public void The_row_is_read_into_the_belt_data_and_is_no_building()
        {
            var sim = Real();
            Assert.True(sim.Content.Tables.Belt.BridgeAllowed);
            Assert.Equal(60f, sim.Content.Tables.Belt.BridgeHp);
            Assert.Equal(1f, sim.Content.Tables.Belt.BridgeBuildSeconds);
            Assert.True(sim.Content.Tables.FindBuilding("belt_bridge") < 0);
        }

        [Fact]
        public void The_ghost_marks_the_bridge_tile_and_its_price_and_the_line_pays_it()
        {
            var sim = Real();
            Lay(sim, T(4, 6), T(9, 6));
            var line = new PlaceBelt(L(T(7, 8), T(7, 4)));
            var ghost = sim.Check(line);
            Assert.True(ghost.Ok, ghost.ToString());
            Assert.Equal(new[] { T(7, 6) }, ghost.Bridges.ToArray());
            var t = sim.Content.Tables;
            string bridgeItem = t.Items[t.Belt.BridgeCost.Items[0]], tileItem = t.Items[t.Belt.CostPerTile.Items[0]];
            int bridgePrice = Cost.Charge(t.Belt.BridgeCost.Counts[0], 1f);
            Assert.Equal(bridgePrice, ghost.BridgeCost[bridgeItem]);
            int bridgeBefore = Pile(sim, bridgeItem), tileBefore = Pile(sim, tileItem);
            var laid = sim.Apply(line);
            Assert.True(laid.Ok, laid.ToString());
            Assert.Equal(new[] { T(7, 6) }, laid.Bridges.ToArray());
            int tilesPaid = Cost.Charge(t.Belt.CostPerTile.Counts[0] * 4, 1f);                      // four belt tiles and one bridge, each at its own price
            if (bridgeItem == tileItem) Assert.Equal(tileBefore - tilesPaid - bridgePrice, Pile(sim, tileItem));
            else { Assert.Equal(tileBefore - tilesPaid, Pile(sim, tileItem)); Assert.Equal(bridgeBefore - bridgePrice, Pile(sim, bridgeItem)); }
            Assert.True(HasBridge(sim, T(7, 6)));
            Assert.True(Over(sim, T(7, 6)).Bridge);
            Assert.False(Below(sim, T(7, 6)).Bridge);
            Assert.Equal(2, sim.State.BeltTiles.Count(t => t.Pos.Equals(T(7, 6))));
            Assert.Single(sim.State.BeltTiles, t => t.Pos.Equals(T(7, 6)) && t.Bridge);
        }

        [Fact]
        public void A_line_without_the_wood_for_its_bridge_is_refused_and_still_shows_it()
        {
            var sim = Real();
            Lay(sim, T(4, 6), T(9, 6));
            var t = sim.Content.Tables;
            string bridgeItem = t.Items[t.Belt.BridgeCost.Items[0]];
            sim.Apply(new DebugGive(bridgeItem, -Pile(sim, bridgeItem) + (bridgeItem == t.Items[t.Belt.CostPerTile.Items[0]] ? 1 : 0))); // the tiles fit, the tiles and the bridge do not
            var ghost = sim.Check(new PlaceBelt(L(T(7, 8), T(7, 4))));
            Assert.Equal("not_enough_" + bridgeItem, ghost.Reason);
            Assert.Single(ghost.Bridges);
        }

        [Fact]
        public void Both_lines_flow_through_the_crossing_and_never_mix()
        {
            var sim = Rich();
            Lay(sim, T(4, 6), T(9, 6));
            Lay(sim, T(7, 9), T(7, 3));
            G.Run(sim, 1);
            Put(sim, T(4, 6), "wood");
            Put(sim, T(7, 9), "stone");
            G.Run(sim, 30 * Second);
            Assert.Equal(sim.State.ItemIndex("wood"), ItemOn(sim, Below(sim, T(9, 6))));
            Assert.Equal(sim.State.ItemIndex("stone"), ItemOn(sim, Below(sim, T(7, 3))));
        }

        [Fact]
        public void The_router_goes_round_a_short_detour_and_bridges_a_long_one()
        {
            var sim = Rich();
            Lay(sim, T(7, 9), T(7, 5));                                                          // its end one tile off the line: two tiles round
            var round = sim.RouteBeltPoints(T(4, 5), T(10, 5));
            Assert.True(round.Ok, round.Reason);
            Assert.True(round.Points.Count > 2);
            Assert.Empty(sim.Check(new PlaceBelt(round.Points.ToList())).Bridges);

            var far = Rich();
            Lay(far, T(7, 14), T(7, 0));
            var over = far.RouteBeltPoints(T(4, 5), T(10, 5));
            Assert.True(over.Ok, over.Reason);
            Assert.Equal(2, over.Points.Count);
            Assert.Equal(new[] { T(7, 5) }, far.Check(new PlaceBelt(over.Points.ToList())).Bridges.ToArray());
        }

        [Fact]
        public void The_router_never_lays_four_bridges_in_a_row()
        {
            var sim = Rich();
            for (int x = 5; x <= 8; x++) Lay(sim, T(x, 14), T(x, 0));
            var over = sim.RouteBeltPoints(T(3, 5), T(10, 5));
            Assert.True(over.Ok, over.Reason);
            var laid = sim.Check(new PlaceBelt(over.Points.ToList()));
            Assert.True(laid.Ok, laid.ToString());
            Assert.True(laid.Bridges.Count <= World.MaxBridgesInRow);
        }

        [Fact]
        public void A_crossing_at_a_bend_of_either_belt_is_refused()
        {
            var sim = Rich();
            Lay(sim, T(7, 9), T(7, 6), T(10, 6));
            var standing = sim.Check(new PlaceBelt(L(T(7, 4), T(7, 7))));
            Assert.Equal(Reasons.NoCross, standing.Reason);
            Assert.Equal(T(7, 6), standing.CrossAt);

            var other = Rich();
            Lay(other, T(4, 6), T(10, 6));
            Assert.Equal(Reasons.NoCross, other.Check(new PlaceBelt(L(T(7, 8), T(7, 6), T(9, 6)))).Reason);
        }

        [Fact]
        public void Along_a_belt_stays_belt_crossing()
        {
            var sim = Rich();
            Lay(sim, T(4, 6), T(9, 6));
            Assert.Equal("belt_crossing", sim.Check(new PlaceBelt(L(T(2, 6), T(11, 6)))).Reason);
        }

        [Fact]
        public void A_merge_or_a_bridge_cannot_be_crossed_and_a_crossed_tile_takes_no_fork_or_merge()
        {
            var sim = Rich();
            Lay(sim, T(4, 6), T(9, 6));
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(7, 6), 0)).Ok);
            Assert.Equal(Reasons.NoCross, sim.Check(new PlaceBelt(L(T(7, 8), T(7, 4)))).Reason);

            var crossed = Rich();
            Lay(crossed, T(7, 9), T(7, 3));
            Lay(crossed, T(4, 6), T(10, 6));
            Assert.Equal(Reasons.NoCross, crossed.Check(new PlaceBeltPiece(T(7, 6), 1)).Reason);
            // A router on a crossing: refused up to rules level 7; from 8 (14 Nov evening, HisBuilds 20) it goes on and takes both belts.
            Assert.True(crossed.Check(new PlaceBuilding("belt_junction", T(7, 6), 0)).Ok);
            crossed.World.Rules = World.RulesCornerJoin - 1;
            Assert.Equal(Reasons.NoCross, crossed.Check(new PlaceBuilding("belt_junction", T(7, 6), 0)).Reason);
        }

        [Fact]
        public void Three_bridge_tiles_in_a_row_are_fine_and_four_refuse_the_line()
        {
            var sim = Rich();
            for (int x = 5; x <= 7; x++) Lay(sim, T(x, 9), T(x, 3));
            Assert.Equal(3, sim.Check(new PlaceBelt(L(T(4, 6), T(9, 6)))).Bridges.Count);
            Lay(sim, T(8, 9), T(8, 3));
            var four = sim.Check(new PlaceBelt(L(T(4, 6), T(9, 6))));
            Assert.Equal(Reasons.NoCross, four.Reason);
            Assert.Equal(T(8, 6), four.CrossAt);
        }

        [Fact]
        public void Take_down_on_a_crossed_tile_takes_the_bridge_then_the_belt_below()
        {
            var sim = Rich();
            Lay(sim, T(7, 9), T(7, 3));
            Lay(sim, T(4, 6), T(10, 6));
            int below = Below(sim, T(7, 6)).Id;
            string bridgeItem = sim.Content.Tables.Items[sim.Content.Tables.Belt.BridgeCost.Items[0]];
            int before = Pile(sim, bridgeItem), price = Cost.Charge(sim.Content.Tables.Belt.BridgeCost.Counts[0], 1f);
            Assert.True(sim.Apply(new Remove(below)).Ok);
            Assert.False(HasBridge(sim, T(7, 6)));
            Assert.Equal(below, Below(sim, T(7, 6)).Id);
            Assert.Equal(before + price, Pile(sim, bridgeItem));                                // the bridge's price back
            Assert.True(sim.Apply(new Remove(below)).Ok);
            Assert.True(sim.World.BeltOn(sim.World.Grid.CellOf(T(7, 6))) < 0);
        }

        [Fact]
        public void A_belt_taken_from_under_a_bridge_leaves_it_carrying_as_a_raised_belt()
        {
            var sim = Rich();
            Lay(sim, T(7, 9), T(7, 3));
            Lay(sim, T(4, 6), T(10, 6));
            int bridge = Over(sim, T(7, 6)).Id;
            G.Run(sim, 1);
            Assert.True(sim.Apply(new RemoveBeltRun(Below(sim, T(7, 5)).Id)).Ok);
            Assert.False(HasBridge(sim, T(7, 6)));
            Assert.Equal(bridge, Below(sim, T(7, 6)).Id);
            Assert.True(Below(sim, T(7, 6)).Bridge);
            G.Run(sim, 1);
            Put(sim, T(4, 6), "wood");
            G.Run(sim, 30 * Second);
            Assert.Equal(sim.State.ItemIndex("wood"), ItemOn(sim, Below(sim, T(10, 6))));
        }

        [Fact]
        public void A_bridge_rises_as_a_frame_and_says_it_is_a_bridge()
        {
            var sim = Real();
            Lay(sim, T(4, 6), T(9, 6));
            G.Run(sim, 2 * Second);
            Lay(sim, T(7, 8), T(7, 4));
            int id = Over(sim, T(7, 6)).Id;
            var started = G.Run(sim, 1);
            Assert.Contains(started, e => e.Type == (int)EventType.BuildStarted && e.Id == id && e.Other == 1);
            Assert.True(Over(sim, T(7, 6)).Rising);
            Assert.Equal(6f, Over(sim, T(7, 6)).Hp, 3);
            G.Run(sim, Second / 2);
            Assert.True(Over(sim, T(7, 6)).Rising);                                              // a belt tile would be up by now
            G.Run(sim, Second);
            Assert.False(Over(sim, T(7, 6)).Rising);
            Assert.Equal(60f, Over(sim, T(7, 6)).Hp, 3);
        }

        [Fact]
        public void A_frame_taken_down_gives_its_whole_price_back_at_once()
        {
            var sim = Real();
            Lay(sim, T(4, 6), T(9, 6));
            Lay(sim, T(7, 8), T(7, 4));
            string bridgeItem = sim.Content.Tables.Items[sim.Content.Tables.Belt.BridgeCost.Items[0]];
            int before = Pile(sim, bridgeItem), price = Cost.Charge(sim.Content.Tables.Belt.BridgeCost.Counts[0], 1f);
            Assert.True(sim.Apply(new Remove(Over(sim, T(7, 6)).Id)).Ok);
            Assert.False(HasBridge(sim, T(7, 6)));
            Assert.Equal(before + price, Pile(sim, bridgeItem));                                // the bridge's whole price
        }
    }
}
