using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The one tile rule (DESIGN.md, 5 Nov 13:20). T(x, y) is the centre of tile (x, y): tile 0, 0 touches the fire's north east corner.
    public class TileTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public TileTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Rich(int level = 5)
        {
            // Open ground east of the fire: only the trees north west stay, for the camps.
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(level, map: map);
        }

        /// <summary>An arrow tower (2 by 2) whose lower left tile is the tile at "at".</summary>
        static int Tower(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var r = sim.Apply(new PlaceBuilding("arrow_tower", at + new Vec2(0.5f, 0.5f), 0));
            Assert.True(r.Ok, r.ToString());
            return r.Id;
        }

        static int Arrows(Hollowtide.Game.Sim sim, int id)
        {
            sim.State.Buildings.TryResolve(id, out int s);
            return sim.State.Arrows(sim.State.Buildings.Items[s]);
        }

        static BeltPiece Tile(Hollowtide.Game.Sim sim, Vec2 at)
        {
            int s = sim.World.BeltOn(sim.World.Grid.CellOf(at));
            Assert.True(s >= 0, $"a belt tile at {at}");
            return sim.World.BeltPieces.Items[s];
        }

        static void Feed(Hollowtide.Game.Sim sim, int piece, int logs)
        {
            G.Run(sim, 1);
            sim.World.BeltPieces.TryResolve(piece, out int bp);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < logs; i++) { sim.World.AppendItem(bp, wood, 0f); G.Run(sim, 20); }
            G.Run(sim, 20 * 15);
        }

        [Fact]
        public void Everything_stands_on_whole_tiles()
        {
            var sim = Rich();
            var r = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(3, -3, 2) + new Vec2(0.3f, -0.4f), 0));
            sim.State.Buildings.TryResolve(r.Id, out int s);
            Assert.Equal(G.Foot(3, -3, 2), sim.State.Buildings.Items[s].Pos);                 // 2 by 2: on the nearest tile corner
            Assert.Equal(1f, sim.State.Buildings.Items[s].Half);
            var st = sim.Apply(new PlaceBuilding("storehouse", G.Foot(9, -5, 4), 0));
            Assert.True(st.Ok, st.ToString());
            sim.State.Buildings.TryResolve(st.Id, out int ss);
            Assert.Equal(2f, sim.State.Buildings.Items[ss].Half);                             // a storehouse is 4 by 4
            var junction = sim.Apply(new PlaceBuilding("belt_junction", T(5, -3) + new Vec2(0.4f, 0.3f), 0));
            sim.State.Buildings.TryResolve(junction.Id, out int js);
            Assert.Equal(T(5, -3), sim.State.Buildings.Items[js].Pos);
            sim.State.Buildings.TryResolve(sim.State.Hearthfire.Id, out int hs);
            Assert.Equal(2f, sim.State.Buildings.Items[hs].Half);                             // the fire is 4 by 4 tiles
            Assert.Equal(Vec2.Zero, sim.State.Buildings.Items[hs].Pos);
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", G.Foot(-1, -1, 2), 0)).Reason);
        }

        [Fact]
        public void A_belt_lays_every_tile_it_walks_and_turns_inside_a_tile()
        {
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(6, 6), T(9, 6), T(9, 4))));
            Assert.True(belt.Ok, belt.ToString());
            Assert.Equal(6, sim.State.Belts.Count);
            G.Run(sim, 1);
            var tiles = sim.State.BeltTiles;
            Assert.Equal(6, tiles.Count);
            var corner = tiles.Single(t => t.IsCorner);
            Assert.Equal(T(9, 6), corner.Pos);
            Assert.Equal(3, corner.FromSide);                                                 // in from the west
            Assert.Equal(2, corner.ToSide);                                                   // out to the south
            Assert.Single(tiles, t => t.OpenEnd);
            Assert.Equal(T(9, 4), tiles.Single(t => t.OpenEnd).Pos);
        }

        [Fact]
        public void An_L_laid_tile_by_tile_in_path_order_looks_like_one_drag_and_in_reverse_still_carries()
        {
            string Look(Hollowtide.Game.Sim s)
            {
                G.Run(s, 1);
                return string.Join(";", s.State.BeltTiles.OrderBy(t => t.Pos.x).ThenBy(t => t.Pos.y).Select(t => $"{t.Pos} {t.FromSide} {t.ToSide} {t.OpenEnd}"));
            }
            var drag = Rich();
            Assert.True(drag.Apply(new PlaceBelt(L(T(6, 6), T(8, 6), T(8, 4)))).Ok);
            var forward = Rich();
            foreach (var (at, side) in new[] { (T(6, 6), 1), (T(7, 6), 1), (T(8, 6), 2), (T(8, 5), 2), (T(8, 4), 2) })
                Assert.True(forward.Apply(new PlaceBeltPiece(at, side)).Ok);
            var backward = Rich();
            foreach (var (at, side) in new[] { (T(8, 4), 2), (T(8, 5), 2), (T(8, 6), 2), (T(7, 6), 1), (T(6, 6), 1) })
                Assert.True(backward.Apply(new PlaceBeltPiece(at, side)).Ok);
            Assert.Equal(Look(drag), Look(forward));                                           // each piece continues the end pointing into it
            // 12 Nov, belt rule 2: laid backwards, the corner tile was laid first and takes from behind; it never turns afterwards, so the line
            // coming in joins it from the side (items take turns) and still reaches the end.
            G.Run(backward, 1);
            Assert.Equal(1, backward.State.BeltTiles.Count(t => t.OpenEnd));
        }

        [Fact]
        public void Check_of_a_piece_answers_the_new_tile_and_the_tiles_whose_look_changes()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBeltPiece(T(6, 6), 1)).Ok);
            G.Run(sim, 1);
            var check = sim.Check(new PlaceBeltPiece(T(7, 6), 1));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(2, check.Tiles.Count);
            Assert.Contains(check.Tiles, t => t.IsNew && t.Pos.Equals(T(7, 6)) && t.OpenEnd);
            Assert.Contains(check.Tiles, t => !t.IsNew && t.Pos.Equals(T(6, 6)) && !t.OpenEnd);
            Assert.Equal(1, sim.State.Belts.Count);                                           // only a question
            Assert.Single(sim.State.BeltTiles);
        }

        [Fact]
        public void A_belt_rides_over_another_and_a_building_stops_it()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, 6), T(9, 6)))).Ok);
            Assert.Single(sim.Check(new PlaceBelt(L(T(7, 8), T(7, 4)))).Bridges);
            var beside = sim.Check(new PlaceBelt(L(T(7, 8), T(7, 6))));                       // up to its side: it joins it (9 Nov, side joins work)
            Assert.True(beside.Ok);
            Assert.False(beside.EndsBesideBelt);
            Tower(sim, T(7, 3));
            Assert.Equal(Reasons.NoCross, sim.Check(new PlaceBelt(L(T(5, 3), T(9, 3)))).Reason);
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(7, 1), 0)).Ok);
            Assert.False(sim.Check(new PlaceBelt(L(T(5, 1), T(9, 1)))).Ok);                    // a junction is a building: a belt goes into it and out of it
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 1), T(6, 1)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 1), T(9, 1)))).Ok);
            G.Run(sim, 1);
            Assert.Equal(BeltNext.Building, Tile(sim, T(6, 1)).NextType);                     // it runs into the junction and on out of it
            sim.World.BeltPieces.TryResolve(Tile(sim, T(5, 1)).Id, out int fp);
            sim.World.AppendItem(fp, sim.State.ItemIndex("wood"), 0f);
            G.Run(sim, 20 * 12);
            Assert.Equal(1, Tile(sim, T(9, 1)).ItemCount);
        }

        [Fact]
        public void A_building_on_a_belt_is_refused_and_a_junction_takes_one_tile()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, 6), T(9, 6)))).Ok);
            var tower = sim.Check(new PlaceBuilding("arrow_tower", G.Foot(6, 6, 2), 0));       // 9 Nov: a line would pass through the tower
            Assert.Equal("belt_crosses_arrow_tower", tower.Reason);
            Assert.True(sim.Check(new PlaceBuilding("belt_junction", T(6, 6), 0)).Ok);          // a junction still drops onto one belt tile
        }

        [Fact]
        public void A_belt_between_a_camp_and_a_tower_flows_to_the_tower_whichever_way_it_was_dragged()
        {
            foreach (bool fromTower in new[] { false, true })
            {
                var sim = Rich();
                var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 11), 0));
                Assert.True(camp.Ok, camp.ToString());
                sim.State.Buildings.TryResolve(camp.Id, out int cs);
                var c = sim.State.Buildings.Items[cs].Pos;
                var taker = c + new Vec2(0, -5);                                              // both 2 by 2: three tiles between
                int tower = Tower(sim, taker);
                var ends = L(c, taker);
                if (fromTower) ends.Reverse();
                var check = sim.Check(new PlaceBelt(ends));
                Assert.True(check.Ok, check.ToString());
                Assert.Equal(fromTower, check.Reversed);
                var edge = c + new Vec2(0.5f, -0.5f);                                         // the camp's edge tile the drag leaves from
                Assert.Equal(edge, check.Points[0]);                                          // the ghost reads the flow here
                var route = sim.RouteBeltPoints(ends[0], ends[1]);
                Assert.True(route.Ok, route.Reason);
                Assert.Equal(fromTower, route.Reversed);
                Assert.Equal(edge, route.Points[0]);
                Assert.True(sim.Apply(new PlaceBelt(ends)).Ok);
                Assert.Equal(3, sim.State.Belts.Count);                                       // only the tiles between
                Assert.True(sim.State.Belts.Items.ToArray().Where(b => b.Id != 0).All(b => b.Out == 2));
                G.Run(sim, 20 * 30);
                Assert.True(Arrows(sim, tower) > 0, "wood arrives");
            }
        }

        [Fact]
        public void RouteBelt_named_from_the_tower_to_the_camp_runs_from_the_camp()
        {
            var sim = Rich();
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 11), 0));
            sim.State.Buildings.TryResolve(camp.Id, out int cs);
            int tower = Tower(sim, sim.State.Buildings.Items[cs].Pos + new Vec2(4, -8));
            var route = sim.RouteBelt(tower, camp.Id);
            Assert.True(route.Ok, route.Reason);
            Assert.True(route.Reversed);
            var right = sim.RouteBelt(camp.Id, tower);
            Assert.False(right.Reversed);
            Assert.Equal(right.Points, route.Points);
            var laid = sim.Apply(new PlaceBelt(new List<Vec2>(right.Points)));
            Assert.True(laid.Ok, laid.ToString());
            G.Run(sim, 20 * 40);
            Assert.True(Arrows(sim, tower) > 0, "wood arrives down the route");
            Assert.Equal("no_output", sim.RouteBelt(tower, tower).Reason);
        }

        [Fact]
        public void The_router_goes_round_what_stands_in_the_way()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 4), T(12, 4)))).Ok);
            var road = sim.RouteBeltPoints(T(8, 7), T(8, 1));                                  // straight down would cut the belt
            Assert.True(road.Ok, road.Reason);
            Assert.True(road.Points.Count > 2, "it bends round the belt's end");
            Assert.Null(sim.World.CheckBelt(road.Points, out _));
        }

        [Fact]
        public void A_belt_to_a_fed_junction_flows_out_of_it()
        {
            var sim = Rich();
            int tower = Tower(sim, T(9, 0));
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(6, 0), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 4), T(6, 1)))).Ok);
            G.Run(sim, 1);
            var belt = sim.Apply(new PlaceBelt(L(T(9, 0), T(6, 0))));
            Assert.True(belt.Ok, belt.ToString());
            Assert.True(belt.Reversed);
            Assert.Equal(1, Tile(sim, T(7, 0)).Out);
        }

        [Fact]
        public void Two_empty_points_keep_the_drag_and_one_end_is_enough()
        {
            foreach (var (a, b) in new[] { (5, 8), (8, 5) })
            {
                var sim = Rich();
                Assert.True(sim.Apply(new PlaceBelt(L(T(a, -5), T(b, -5)))).Ok);
                Assert.Equal(a < b ? 1 : 3, Tile(sim, T(6, -5)).Out);
            }
            var one = Rich();
            Tower(one, T(9, -5));
            var r = one.Apply(new PlaceBelt(L(T(9, -5), T(6, -5))));                           // out of a tower's side onto open ground
            Assert.True(r.Reversed);
            Assert.Equal(1, Tile(one, T(7, -5)).Out);
        }

        [Fact]
        public void A_single_tile_follows_its_neighbours()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, -5), T(6, -5)))).Ok);
            G.Run(sim, 1);
            var after = sim.Apply(new PlaceBeltPiece(T(7, -5), 3));                            // drawn toward the open end: it carries on from it
            Assert.True(after.Ok, after.ToString());
            Assert.True(after.Reversed);
            Assert.Equal(1, Tile(sim, T(7, -5)).Out);
            G.Run(sim, 1);
            var before = sim.Apply(new PlaceBeltPiece(T(4, -5), 3));                           // drawn away from the belt's first tile: it feeds it
            Assert.True(before.Ok, before.ToString());
            Assert.Equal(1, Tile(sim, T(4, -5)).Out);
        }

        [Fact]
        public void An_open_end_turns_when_placed_on_or_carried_on_from()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, -5), T(7, -5)))).Ok);
            G.Run(sim, 1);
            Assert.True(sim.Apply(new PlaceBelt(L(T(7, -5), T(7, -3)))).Ok);
            Assert.Equal(0, Tile(sim, T(7, -5)).Out);
            G.Run(sim, 1);
            Assert.Equal("belt_crossing", sim.Check(new PlaceBeltPiece(T(6, -5), 2)).Reason); // a running tile stays
        }

        [Fact]
        public void A_belt_ending_beside_a_taking_side_turns_into_it()
        {
            var sim = Rich();
            int tower = Tower(sim, T(7, -7));
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, -5), T(7, -5)))).Ok);                   // along the tower's north side, then into it
            Assert.Equal(2, Tile(sim, T(7, -5)).Out);
            sim.World.BeltPieces.TryResolve(Tile(sim, T(4, -5)).Id, out int s);
            sim.World.AppendItem(s, sim.State.ItemIndex("wood"), 0f);
            G.Run(sim, 20 * 10);
            Assert.True(Arrows(sim, tower) > 0);
        }

        [Fact]
        public void A_belt_against_a_belts_side_joins_it_with_no_merge()
        {
            // Yassine, 9 Nov: side joins work (the 5 Nov rule withdrawn). Was: it stopped there until a merge went on that tile.
            var sim = Rich();
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            var trunk = sim.Apply(new PlaceBelt(L(T(4, -7), T(9, -7))));
            int tower = Tower(sim, T(10, -7));
            var side = sim.Check(new PlaceBelt(L(T(6, -4), T(6, -6))));
            Assert.True(side.Ok, side.ToString());
            Assert.False(side.EndsBesideBelt);
            var laid = sim.Apply(new PlaceBelt(L(T(6, -4), T(6, -6))));
            G.Run(sim, 1);
            Assert.Equal(3, Tile(sim, T(6, -7)).In);                                           // the trunk keeps its straight road
            Assert.Equal(BeltNext.Piece, Tile(sim, T(6, -6)).NextType);                        // the side belt hands on to it
            Feed(sim, laid.Id, 2);
            G.Run(sim, 20 * 15);
            Assert.True(Arrows(sim, tower) > 0);                                                // its wood reached the tower down the trunk
        }

        [Fact]
        public void A_belt_into_a_junction_feeds_it_and_a_belt_drawn_out_of_it_takes_from_it()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(6, 8), 0)).Ok);
            var into = sim.Check(new PlaceBelt(L(T(2, 8), T(5, 8))));
            Assert.True(into.Ok, into.ToString());
            Assert.False(into.EndsBesideBelt);
            var j = sim.Apply(new PlaceBuilding("belt_junction", T(6, 12), 0));
            Assert.True(j.Ok);
            var from = sim.Apply(new PlaceBelt(L(T(6, 12), T(7, 12), T(7, 15))));                // drawn out of the junction east, then north (12 Nov: started inside it)
            Assert.True(from.Ok, from.ToString());
            G.Run(sim, 1);
            sim.State.Buildings.TryResolve(j.Id, out int js);
            Assert.Equal(1, sim.State.Buildings.Items[js].OutWayCount);
        }

        [Fact]
        public void A_building_gives_nothing_to_a_belt_running_past_its_side()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(new Vec2(-13, 9), new Vec2(-5, 9)))).Ok);       // passes under the camp's giving side
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-9, 11), 0));
            Assert.True(camp.Ok, camp.ToString());
            G.Run(sim, 1);
            sim.State.Buildings.TryResolve(camp.Id, out int cs);
            Assert.Equal(0, sim.State.Buildings.Items[cs].OutWayCount);
        }

        [Fact]
        public void A_stopped_belt_keeps_its_items_a_spacing_apart_over_the_tile_edges()
        {
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(4, -7), T(7, -7))));
            sim.World.BeltPieces.TryResolve(belt.Id, out int s);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 40; i++) { sim.World.SeedBeltItem(belt.Id, wood, 0f); G.Run(sim, 12); }
            G.Run(sim, 20 * 20);
            var at = new List<Vec2>();
            for (int i = 0; i < sim.State.BeltItems.High; i++) if (sim.State.BeltItems.IsAlive(i)) at.Add(sim.State.BeltItemPosition(i));
            at.Sort((a, b) => a.x.CompareTo(b.x));
            Assert.True(at.Count > 5);
            for (int i = 0; i + 1 < at.Count; i++) Assert.True(at[i + 1].x - at[i].x > sim.Content.Tables.Belt.Spacing * 0.9f, $"{at[i]} and {at[i + 1]}");
        }

        [Fact]
        public void Touching_tiles_feed_each_other_with_no_belt()
        {
            var sim = Rich();
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-7, 11), 0));       // gives south
            sim.State.Buildings.TryResolve(camp.Id, out int cs);
            int tower = Tower(sim, sim.State.Buildings.Items[cs].Pos + new Vec2(-0.5f, -2.5f)); // the 2 by 2 just south of the 2 by 2 camp
            G.Run(sim, 20 * 30);
            Assert.True(Arrows(sim, tower) > 0, "a camp touching a tower feeds it");
        }

        [Fact]
        public void A_junction_touching_two_towers_feeds_both()
        {
            var sim = Rich();
            sim.World.Rules = World.RulesStillTake - 1;   // its feeding tile touches both towers: from rules 43 a tower beside it takes first (StillBeltTakeTests)
            int a = Tower(sim, T(6, 3)), b = Tower(sim, T(9, 3));                              // 2 by 2, one each side of the junction
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(8, 3), 0)).Ok);
            var belt = sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 4))));
            Feed(sim, belt.Id, 10);
            Assert.InRange(Arrows(sim, a), 40, 60);
            Assert.InRange(Arrows(sim, b), 40, 60);
        }

        [Fact]
        public void A_junction_dropped_on_a_running_belt_takes_the_tile_and_feeds_a_new_belt_in_turn()
        {
            var sim = Rich();
            int a = Tower(sim, T(8, -1)), b = Tower(sim, T(12, 4));
            var belt = sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 1))));
            Assert.True(belt.Ok, belt.ToString());
            int laid = sim.State.Belts.Count;
            int wood = sim.State.Pile["wood"];
            var check = sim.Check(new PlaceBuilding("belt_junction", T(8, 4), 0));
            Assert.True(check.Ok);
            var fork = sim.Apply(new PlaceBuilding("belt_junction", T(8, 4), 0));
            Assert.True(fork.Ok, fork.ToString());
            Assert.Equal(laid - 1, sim.State.Belts.Count);
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 4), T(11, 4)))).Ok);
            var head = Tile(sim, T(8, 7));
            Feed(sim, head.Id, 20);
            Assert.InRange(Arrows(sim, a) - Arrows(sim, b), -30, 30);
            Assert.True(Arrows(sim, a) > 50 && Arrows(sim, b) > 50, $"{Arrows(sim, a)} {Arrows(sim, b)}");
            var off = sim.Apply(new Remove(fork.Id));
            Assert.True(off.Ok, off.ToString());
            G.Run(sim, 20 * 3);
        }

        [Fact]
        public void A_junction_dropped_on_a_belt_at_any_rotation_keeps_items_flowing()
        {
            foreach (int want in new[] { 0, 90, 180, 270 })
            {
                var sim = Rich();
                int tower = Tower(sim, T(8, -1));
                var belt = sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 1))));
                var merge = sim.Apply(new PlaceBuilding("belt_junction", T(8, 4), want));
                Assert.True(merge.Ok, merge.ToString());
                Feed(sim, belt.Id, 3);
                Assert.Equal(30, Arrows(sim, tower));
            }
        }

        [Fact]
        public void A_junction_fits_where_three_belts_arrive_at_a_tile()
        {
            var sim = Rich();
            // Two belts arriving opposite each other, the tile between giving on: a merge gives south at rotation 0 and takes the three others.
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 3)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 4), T(7, 4)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(11, 4), T(9, 4)))).Ok);
            G.Run(sim, 1);
            Assert.True(sim.Check(new PlaceBuilding("belt_junction", T(8, 4), 0)).Ok);            // north, east and west in, south out
        }

        [Fact]
        public void A_junction_where_four_belts_arrive_takes_them_all_and_holds()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 4)))).Ok);                     // flows south, its last tile at (8, 4)
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 1), T(8, 3)))).Ok);                     // flows north into it, head on
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 4), T(7, 4)))).Ok);                     // and one from each flank: no side is left to give by
            Assert.True(sim.Apply(new PlaceBelt(L(T(11, 4), T(9, 4)))).Ok);
            G.Run(sim, 1);
            var j = sim.Apply(new PlaceBuilding("belt_junction", T(8, 4), 0));                // no way out: it takes nothing, the belts wait
            Assert.True(j.Ok, j.ToString());
            G.Run(sim, 1);
            sim.State.Buildings.TryResolve(j.Id, out int js);
            Assert.Equal(4, sim.State.Buildings.Items[js].InPieceCount);
            Assert.Equal(0, sim.State.Buildings.Items[js].OutWayCount);
        }

        [Fact]
        public void A_junction_takes_three_belts_into_one()
        {
            var sim = Rich();
            int tower = Tower(sim, T(8, -4));
            var merge = sim.Apply(new PlaceBuilding("belt_junction", T(8, 2), 0));
            Assert.True(merge.Ok, merge.ToString());
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 1), T(8, -3)))).Ok);
            var west = sim.Apply(new PlaceBelt(L(T(3, 2), T(7, 2))));
            var east = sim.Apply(new PlaceBelt(L(T(12, 2), T(9, 2))));
            var north = sim.Apply(new PlaceBelt(L(T(8, 6), T(8, 3))));
            Assert.True(west.Ok && east.Ok && north.Ok, $"{west} {east} {north}");
            Feed(sim, west.Id, 2);
            Feed(sim, east.Id, 2);
            Feed(sim, north.Id, 2);
            Assert.Equal(60, Arrows(sim, tower));
        }

        [Fact]
        public void A_junction_beside_a_tower_gives_into_it()
        {
            var sim = Rich();
            int tower = Tower(sim, T(9, 4));
            var merge = sim.Apply(new PlaceBuilding("belt_junction", T(8, 4), 0));                // east of it stands the tower
            Assert.True(merge.Ok, merge.ToString());
            sim.State.Buildings.TryResolve(merge.Id, out int ms);
            Assert.True(sim.World.GivesOn(ms, 1));
            var belt = sim.Apply(new PlaceBelt(L(T(4, 4), T(7, 4))));
            Feed(sim, belt.Id, 1);
            Assert.Equal(10, Arrows(sim, tower));
        }

        [Fact]
        public void Belts_and_junctions_are_walked_over_and_a_tower_is_not()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, 6), T(9, 6)))).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(6, 8), 0)).Ok);
            var merge = sim.Apply(new PlaceBuilding("belt_junction", T(8, 8), 0));
            int tower = Tower(sim, T(10, 8));
            G.Run(sim, 2);
            var g = sim.World.Grid;
            Assert.Equal(0, g.BlockerAt(g.CellOf(T(5, 6))));
            Assert.Equal(0, g.BlockerAt(g.CellOf(T(6, 8))));
            Assert.Equal(0, g.BlockerAt(g.CellOf(T(8, 8))));
            Assert.Equal(tower, g.BlockerAt(g.CellOf(T(10, 8))));
        }

        [Fact]
        public void Check_tells_the_ghost_the_belts_of_a_junction()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(9, -3), T(9, 1)))).Ok);                    // will feed it from the south
            Assert.True(sim.Apply(new PlaceBelt(L(T(10, 2), T(13, 2)))).Ok);                   // will take from it on the east
            G.Run(sim, 1);
            var ghost = sim.Check(new PlaceBuilding("belt_junction", T(9, 2), 0));
            Assert.Contains(ghost.Links, l => l.OtherKind == "belt" && !l.Out && l.Side == 2);
            Assert.Contains(ghost.Links, l => l.OtherKind == "belt" && l.Out && l.Side == 1);
            Assert.Empty(sim.Check(new PlaceBuilding("belt_junction", T(12, 12), 0)).Links);
        }

        [Fact]
        public void A_tile_comes_off_with_its_items_and_a_run_comes_off_whole()
        {
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(4, -7), T(10, -7))));
            sim.World.BeltPieces.TryResolve(belt.Id, out int s);
            int wood = sim.State.ItemIndex("wood");
            for (int i = 0; i < 8; i++) { sim.World.AppendItem(s, wood, 0f); G.Run(sim, 14); }
            G.Run(sim, 20 * 3);
            var mid = Tile(sim, T(7, -7));
            var off = sim.Apply(new Remove(mid.Id));
            Assert.True(off.Ok, off.ToString());
            Assert.Equal(6, sim.State.Belts.Count);
            G.Run(sim, 1);
            var run = sim.Apply(new RemoveBeltRun(Tile(sim, T(4, -7)).Id));
            Assert.True(run.Ok, run.ToString());
            Assert.Equal(3, sim.State.Belts.Count);                                            // the part before the gap only
            Assert.Equal("no_target", sim.Apply(new RemoveBeltRun(mid.Id)).Reason);
        }

        [Fact]
        public void Half_a_wood_a_tile_never_pays_or_refunds_more_than_the_tiles_are_worth()
        {
            var sim = Rich();
            int wood = sim.State.Pile["wood"];
            var r = sim.Apply(new PlaceBelt(L(T(4, -7), T(10, -7))));                          // 7 tiles at a quarter wood: 1.75, 2 paid
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(wood - 2, sim.State.Pile["wood"]);
            Assert.True(sim.Apply(new PlaceBeltPiece(T(11, -7), 1)).Ok);                       // the quarter paid for already
            Assert.Equal(wood - 2, sim.State.Pile["wood"]);
            Assert.True(sim.Apply(new PlaceBeltPiece(T(12, -7), 1)).Ok);
            Assert.Equal(wood - 3, sim.State.Pile["wood"]);
            G.Run(sim, 1);
            Assert.True(sim.Apply(new RemoveBeltRun(Tile(sim, T(4, -7)).Id)).Ok);
            Assert.Equal(wood, sim.State.Pile["wood"]);
        }

        [Fact]
        public void A_wall_line_is_one_piece_per_tile_edge_and_two_legs_meet_at_a_corner()
        {
            var sim = Rich();
            sim.Apply(new DebugGive("wood", -10000));
            sim.Apply(new DebugGive("plank", -10000));                                           // no planks to stand in for wood
            sim.Apply(new DebugGive("wood", 6));                                               // enough for one leg of three edges at 2 wood each
            var l = new PlaceWall(L(new Vec2(5, 4), new Vec2(8, 4), new Vec2(8, 7)), "palisade");
            var r = sim.Check(l);
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(new[] { 0, 0, 0, 1, 1, 1 }, r.Plan.Select(p => p.Leg));
            Assert.Equal(WallPieceStatus.Ok, r.Plan[2].Status);
            Assert.Equal(WallPieceStatus.Blocked, r.Plan[3].Status);
            Assert.Equal("not_enough_wood", r.Plan[3].Reason);
            Assert.Equal(6, r.Cost["wood"]);                                                   // the edges it lays
            Assert.True(sim.Apply(l).Ok);
            Assert.Equal(3, sim.State.Walls.Count);
            Assert.Equal(0, sim.State.Pile["wood"]);
            Assert.False(sim.Apply(l).Ok);                                                     // nothing left to pay with
            sim.Apply(new DebugGive("wood", 6));
            var laid = sim.Apply(l);
            Assert.True(laid.Ok, laid.ToString());
            Assert.Equal(6, sim.State.Walls.Count);
            Assert.Equal(laid.Plan[2].To, laid.Plan[3].From);
            Assert.Equal(0, sim.State.Pile["wood"]);
            Assert.Equal("bad_shape", sim.Check(new PlaceWall(L(new Vec2(5, 0), new Vec2(7, 2)), "palisade")).Reason);
        }

        [Fact]
        public void Wall_ends_snap_to_tile_corners_and_an_edge_takes_one_wall()
        {
            var sim = Rich();
            var r = sim.Apply(new PlaceWall(new Vec2(4.8f, 4.3f), new Vec2(7.2f, 3.8f), "palisade"));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(new Vec2(5, 4), r.Plan[0].From);
            Assert.Equal(new Vec2(7, 4), r.Plan[1].To);
            Assert.Equal(2, sim.State.Walls.Count);
            var again = sim.Apply(new PlaceWall(new Vec2(5, 4), new Vec2(8, 4), "palisade"));   // the third edge only
            Assert.True(again.Ok, again.ToString());
            Assert.Equal(3, sim.State.Walls.Count);
        }

        [Fact]
        public void A_wall_stands_between_tiles_so_a_tower_touches_it_on_both_sides()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(5, 4), new Vec2(8, 4), "palisade")).Ok);
            Tower(sim, T(5, 4));                                                               // 2 by 2 north of the wall
            Tower(sim, T(5, 2));                                                               // and south of it
            var g = sim.World.Grid;
            Assert.NotEqual(0, g.WallBetween(g.CellOf(T(6, 3)), g.CellOf(T(6, 4))));
            Assert.Equal(0, g.WallBetween(g.CellOf(T(8, 3)), g.CellOf(T(8, 4))));
        }

        [Fact]
        public void A_wall_line_skips_the_inside_of_a_building()
        {
            var sim = Rich();
            var line = new PlaceWall(new Vec2(0, -6), new Vec2(0, 6), "palisade");             // through the 4 by 4 core
            var check = sim.Check(line);
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(12, check.Plan.Count);
            Assert.Equal(4, check.Plan.Count(p => p.Status == WallPieceStatus.SkippedBuilding && p.BuildingId == sim.State.Hearthfire.Id));
            Assert.True(sim.Apply(line).Ok);
            Assert.Equal(8, sim.State.Walls.Count);
        }

        [Fact]
        public void A_wall_over_a_belt_lays_a_gate_along_a_belt_is_fine_and_the_belt_keeps_running()
        {
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(3, 4), T(9, 4))));
            int tower = Tower(sim, T(10, 4));
            var line = new PlaceWall(new Vec2(7, 2), new Vec2(7, 7), "palisade");               // across the belt at tile row 4
            var check = sim.Check(line);
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(5, check.Plan.Count);
            Assert.Equal(3, check.Plan.Count(p => p.Gate));                                    // a gate is 3 long, centred on the belt
            Assert.True(check.Plan[1].Gate && check.Plan[2].Gate && check.Plan[3].Gate);
            var walls = sim.Content.Tables.Walls;
            int wood = sim.Content.Tables.Items.Find("wood");
            Assert.Equal(2 * walls[walls.FindIndex(k => k.Name == "palisade")].CostPerTile.Count(wood) + 3 * ((walls[walls.FindIndex(k => k.Name == "gate")].FixedCost.Count(wood) + 2) / 3), check.Cost["wood"]); // the palisade's gate is wood (content 228e02a); rules 47: its price is for the whole gate, a third a piece
            Assert.True(sim.Apply(line).Ok);
            Assert.True(sim.Apply(new PlaceWall(new Vec2(4, 5), new Vec2(6, 5), "palisade")).Ok);   // along its side
            Feed(sim, belt.Id, 2);
            Assert.Equal(20, Arrows(sim, tower));
        }

        [Fact]
        public void With_no_gate_at_this_ring_the_stretch_over_a_belt_says_needs_gate()
        {
            var gc = GameContent.Build(G.Content(), 3);
            foreach (var wk in gc.Tables.Walls) wk.BeltsCross = false;
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = Hollowtide.Game.Sim.Create(map, gc, 1, TestGame.Options());
            sim.Apply(new DebugGive("wood", 500));
            Assert.True(sim.Apply(new PlaceBelt(L(T(3, 4), T(9, 4)))).Ok);
            var r = sim.Check(new PlaceWall(new Vec2(7, 2), new Vec2(7, 7), "palisade"));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal("needs_gate", r.Plan[2].Reason);
            Assert.Equal(WallPieceStatus.Blocked, r.Plan[2].Status);
            Assert.Equal(WallPieceStatus.Ok, r.Plan[1].Status);
        }

        [Fact]
        public void A_long_line_lays_its_edges_and_pays_per_edge()
        {
            var sim = G.New();
            sim.Apply(new DebugGive("wood", 500));
            var line = new PlaceWall(new Vec2(-3, 1), new Vec2(-43, 1), "palisade");
            var walls = sim.Content.Tables.Walls;
            int per = walls[walls.FindIndex(k => k.Name == "palisade")].CostPerTile.Count(sim.Content.Tables.Items.Find("wood"));
            var r = sim.Check(line);
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(WallPieceStatus.Ok, r.Plan[0].Status);
            int laid = r.Plan.Count(p => p.Status == WallPieceStatus.Ok);
            Assert.Equal(laid * per, r.Cost["wood"]);                                          // per edge, from content
            int wood = sim.State.Pile["wood"];
            Assert.True(sim.Apply(line).Ok);
            Assert.Equal(laid, sim.State.Walls.Count);
            Assert.Equal(wood - laid * per, sim.State.Pile["wood"]);
        }

        [Fact]
        public void A_belt_cannot_be_laid_through_a_wall_but_passes_a_gate_and_the_router_goes_round()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(7, 0), new Vec2(7, 8), "palisade")).Ok);
            Assert.Equal("blocked", sim.Check(new PlaceBelt(L(T(4, 4), T(10, 4)))).Reason);
            var round = sim.RouteBeltPoints(T(4, 4), T(10, 4));
            Assert.True(round.Ok, round.Reason);
            Assert.True(round.Points.Count > 2);
            Assert.Null(sim.World.CheckBelt(round.Points, out _));
        }

        static int Pile(Hollowtide.Game.Sim sim, string item) => sim.State.Pile[item];

        /// <summary>Puts items on the hero's back and has him hand them to the core.</summary>
        static Result HandToCore(Hollowtide.Game.Sim sim, string item, int count, int secondsToWait = 20)
        {
            sim.slotItem[0] = sim.State.ItemIndex(item); sim.slotCount[0] = count;
            sim.slotItem[1] = -1; sim.slotCount[1] = 0;
            G.Run(sim, 1);
            var r = sim.Apply(new HeroUnload(sim.State.Hearthfire.Id));
            if (r.Ok) G.Run(sim, 20 * secondsToWait);
            return r;
        }

        [Fact]
        public void A_locked_building_wall_and_upgrade_say_locked()
        {
            var sim = Rich(1);
            Assert.Equal("locked_2", sim.Check(new PlaceBuilding("mine", G.Foot(6, 6, 2), 0)).Reason);
            Assert.Equal("locked_2", sim.Check(new PlaceWall(new Vec2(10, 8), new Vec2(14, 8), "stone")).Reason);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(6, 6, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.Equal("locked_3", sim.Check(new UpgradeBuilding(tower.Id)).Reason);
            sim.Apply(new DebugSetCoreLevel(3));
            Assert.True(sim.Check(new UpgradeBuilding(tower.Id)).Ok);
            Assert.NotEqual("locked_2", sim.Check(new PlaceBuilding("mine", G.Foot(6, 8, 2), 0)).Reason);
        }

        [Fact]
        public void A_locked_item_is_not_gathered_not_taken_by_a_tower_and_not_mined()
        {
            var sim = Rich(1);
            var map = sim.Map;
            int tower = Tower(sim, T(6, 6));
            sim.State.Buildings.TryResolve(tower, out int ts);
            int stone = sim.State.ItemIndex("stone"), wood = sim.State.ItemIndex("wood");
            int ammo = sim.State.ItemIndex("stone_arrow");
            Assert.False(sim.State.AcceptsItem(sim.State.Buildings.Items[ts], ammo));           // stone arrows wait for level 2
            Assert.True(sim.State.AcceptsItem(sim.State.Buildings.Items[ts], wood));
            sim.World.UnlockLevel = 2;
            Assert.True(sim.State.AcceptsItem(sim.State.Buildings.Items[ts], ammo));
            Assert.False(sim.State.AcceptsItem(sim.State.Buildings.Items[ts], stone));          // stone alone never
            sim.World.UnlockLevel = 1;
            int node = sim.World.AddNode(sim.Content.Tables.NodeKinds.Find("quarry"), stone, T(9, 9), 2f, 100, 1f);
            Assert.Equal("locked_2", sim.Check(new HeroGather(node)).Reason);
        }

        [Fact]
        public void Wood_streamed_by_a_belt_into_the_core_raises_the_pile_one_for_one()
        {
            var sim = Rich(1);
            var belt = sim.Apply(new PlaceBelt(L(T(6, 0), T(0, 0))));                           // into the fire's east side
            Assert.True(belt.Ok, belt.ToString());
            int wood = Pile(sim, "wood");
            Feed(sim, belt.Id, 40);
            Assert.Equal(wood + 40, Pile(sim, "wood"));
            Assert.Equal(1, sim.State.Hearthfire.Level);                                        // levelling is a choice
        }

        [Fact]
        public void Wood_handed_by_the_hero_raises_the_pile_one_for_one()
        {
            var sim = Rich(1);
            int wood = Pile(sim, "wood");
            Assert.True(HandToCore(sim, "wood", 10).Ok);
            Assert.Equal(wood + 10, Pile(sim, "wood"));
            Assert.Equal(1, sim.State.Hearthfire.Level);
        }

        [Fact]
        public void Grow_with_the_pile_short_is_refused_and_takes_nothing()
        {
            var sim = Rich(2);
            G.Run(sim, 1);
            var bill = sim.State.Hearthfire.Bill;
            Assert.True(bill.Count >= 2);
            var names = sim.Content.Tables.Items;
            string shortOf = names[bill[bill.Count - 1].Item], other = names[bill[0].Item];
            int need = bill[bill.Count - 1].Count;
            sim.Apply(new DebugGive(shortOf, need - 10 - Pile(sim, shortOf)));
            int kept = Pile(sim, other);
            var r = sim.Apply(new GrowHearthfire());
            Assert.Equal("not_enough_" + shortOf, r.Reason);
            Assert.Equal(10, r.Missing[shortOf]);
            Assert.False(r.Missing.ContainsKey(other));
            Assert.Equal(kept, Pile(sim, other));
            Assert.Equal(need - 10, Pile(sim, shortOf));
            Assert.Equal(2, sim.State.Hearthfire.Level);
        }

        [Fact]
        public void Grow_with_enough_takes_exactly_the_bill()
        {
            var sim = Rich(2);
            G.Run(sim, 1);
            var bill = sim.State.Hearthfire.Bill;
            Assert.NotEmpty(bill);
            var names = sim.Content.Tables.Items;
            var left = bill.Select(l => (name: names[l.Item], after: Pile(sim, names[l.Item]) - l.Count, count: l.Count, delivered: l.Delivered)).ToList();
            Assert.All(left, l => Assert.Equal(l.count, l.delivered));                          // the pile holds it
            float sight = sim.State.Hearthfire.RevealRadius;
            Assert.True(sim.Apply(new GrowHearthfire()).Ok);
            Assert.All(left, l => Assert.Equal(l.after, Pile(sim, l.name)));
            Assert.Equal(3, sim.State.Hearthfire.Level);
            Assert.True(sim.State.Hearthfire.RevealRadius > sight);
            Assert.NotEmpty(sim.State.Hearthfire.Bill);                                         // the next bill
        }

        [Fact]
        public void At_the_top_level_all_of_it_joins_the_pile_and_grow_says_max_level()
        {
            var sim = Rich(5);
            Assert.Empty(sim.State.Hearthfire.Bill);
            int wood = Pile(sim, "wood");
            Assert.True(HandToCore(sim, "wood", 5).Ok);
            Assert.Equal(wood + 5, Pile(sim, "wood"));
            Assert.Equal(Reasons.MaxLevel, sim.Check(new GrowHearthfire()).Reason);
        }

        [Fact]
        public void Every_placement_lands_on_a_tile_centre_so_one_unit_up_is_the_same_tile()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(new Vec2(4, 4), new Vec2(7, 4)))).Ok);         // tile row [4, 5): centre 4.5
            var shifted = new PlaceBelt(L(new Vec2(4, 4.4f), new Vec2(7, 4.4f)));                // a little up: the same tiles
            Assert.Equal("belt_crossing", sim.Check(shifted).Reason);
            Assert.Equal("belt_crossing", sim.Apply(shifted).Reason);
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", new Vec2(5, 4), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBeltPiece(new Vec2(3, 1), 1)).Ok);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(4, 6), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.False(sim.Check(new PlaceBuilding("arrow_tower", new Vec2(4.4f, 6.3f), 0)).Ok); // a little off: the same corner
            bool Centre(Vec2 p) => System.Math.Abs(System.Math.Abs(p.x % 1) - 0.5f) < 1e-4f && System.Math.Abs(System.Math.Abs(p.y % 1) - 0.5f) < 1e-4f;
            var belts = sim.State.Belts;
            for (int s = 0; s < belts.High; s++) if (belts.IsAlive(s)) Assert.True(Centre(belts.Items[s].Pos), belts.Items[s].Pos.ToString());
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            var tp = sim.State.Buildings.Items[ts].Pos;
            Assert.True(tp.x % 1 == 0 && tp.y % 1 == 0, "a 2 by 2 stands on a tile corner");
        }

        [Fact]
        public void An_item_crossing_a_junction_takes_one_tiles_time_and_slides_from_the_in_side_to_the_out_side()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(3, 4), T(9, 4)))).Ok);
            var junction = sim.Apply(new PlaceBuilding("belt_junction", T(6, 4), 0));
            Assert.True(junction.Ok);
            int feeder = -1;
            for (int s = 0; s < sim.State.Belts.High; s++)
                if (sim.State.Belts.IsAlive(s) && sim.State.Belts.Items[s].Pos.Equals(T(5, 4))) feeder = sim.State.Belts.IdOf(s);
            Assert.True(sim.World.SeedBeltItem(feeder, sim.State.ItemIndex("wood"), 1.9f));
            var forks = sim.State.Buildings;
            Assert.True(forks.TryResolve(junction.Id, out int fork));
            var tile = forks.Items[fork].Pos;
            float last = float.MinValue, first = 0;
            int ticks = 0;
            for (int i = 0; i < 20 * 5; i++)
            {
                sim.Tick();
                if (forks.Items[fork].CrossCount == 0) continue;
                var at = sim.State.MergeItemPos(forks.Items[fork], 0);
                Assert.Equal(tile.y, at.y);                                                     // a straight way through
                Assert.True(at.x >= last, $"{at.x} after {last}");
                if (ticks == 0) first = at.x;
                last = at.x;
                ticks++;
            }
            float half = sim.State.TileSize / 2, seconds = sim.State.TileSize / sim.Content.Tables.Belt.Speed;
            Assert.InRange(first, tile.x - half, tile.x - half + 0.2f);
            Assert.InRange(last, tile.x + half - 0.2f, tile.x + half);
            Assert.InRange(ticks, seconds * 20 - 2, seconds * 20 + 2);
            Assert.Equal(0, forks.Items[fork].CrossCount);
        }

        [Fact]
        public void A_full_belt_keeps_its_rate_through_a_junction()
        {
            int Delivered(bool fork)
            {
                var sim = Rich();
                var belt = sim.Apply(new PlaceBelt(L(T(3, 4), T(9, 4))));
                Assert.True(belt.Ok, belt.ToString());
                int tower = Tower(sim, T(10, 4));
                if (fork) Assert.True(sim.Apply(new PlaceBuilding("belt_junction", T(6, 4), 0)).Ok);
                int start = -1;
                for (int s = 0; s < sim.State.Belts.High; s++)
                    if (sim.State.Belts.IsAlive(s) && sim.State.Belts.Items[s].Pos.Equals(T(3, 4))) start = sim.State.Belts.IdOf(s);
                int wood = sim.State.ItemIndex("wood"), arrived = 0;
                for (int i = 0; i < 20 * 20; i++)
                {
                    sim.World.SeedBeltItem(start, wood, 0f);
                    foreach (var e in sim.Tick()) if (e.Type == CoreEvents.ItemArrived && e.Id == tower) arrived++;
                }
                return arrived;
            }
            Assert.InRange(Delivered(true), Delivered(false) - 2, Delivered(false) + 2);
        }

        [Fact]
        public void The_hero_loads_no_item_above_the_level_and_an_unload_says_why_it_cannot()
        {
            var sim = Rich(1);
            int tower = Tower(sim, T(6, 6));
            Assert.Equal("locked_2", sim.Check(new HeroLoad(sim.State.Hearthfire.Id, "stone")).Reason);
            Assert.True(sim.Check(new HeroLoad(sim.State.Hearthfire.Id, "wood")).Ok);
            sim.slotItem[0] = sim.State.ItemIndex("stone"); sim.slotCount[0] = 5;
            sim.slotItem[1] = -1; sim.slotCount[1] = 0;
            Assert.Equal(Reasons.WrongItem, sim.Check(new HeroUnload(tower)).Reason);           // stone is no ammo
            sim.slotItem[0] = sim.State.ItemIndex("stone_arrow");
            Assert.Equal("locked_2", sim.Check(new HeroUnload(tower)).Reason);
            sim.slotItem[0] = sim.State.ItemIndex("wood"); sim.slotCount[0] = 500;
            G.Run(sim, 1);
            Assert.True(sim.Apply(new HeroUnload(tower)).Ok);
            var seen = new List<SimEvent>();
            for (int i = 0; i < 20 * 400 && seen.Count == 0; i++)
                foreach (var e in sim.Tick().ToArray()) if (e.Type == (int)EventType.HeroUnloadRefused) seen.Add(e);
            Assert.Single(seen);                                                                // the tower filled while he stood there
            Assert.Equal(tower, seen[0].Other);
            Assert.Equal(0f, seen[0].Amount);
            Assert.Equal(Reasons.TargetFull, sim.Check(new HeroUnload(tower)).Reason);
        }

        [Fact]
        public void A_ruin_gives_only_what_is_open_when_it_is_cleared()
        {
            int Loot(int level, string item)
            {
                var map = G.Map();
                map.Ruins.RemoveRange(1, map.Ruins.Count - 1);
                map.Ruins[0].Pos = map.Hearthfire + new Vec2(4, 0);
                map.Ruins[0].Reward = new Dictionary<string, int> { { "stone", 7 } };
                var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, TestGame.Options(so => so.StartLevel = level));
                int before = sim.State.Pile[item];
                sim.Apply(new HeroMove(map.Ruins[0].Pos));
                G.Run(sim, 20 * 10);
                return sim.State.Pile[item] - before;
            }
            Assert.Equal(7, Loot(1, "wood"));
            Assert.Equal(0, Loot(1, "stone"));
            Assert.Equal(7, Loot(2, "stone"));
        }

        [Fact]
        public void A_map_says_the_level_the_core_starts_at_before_its_prebuilt_list_is_placed()
        {
            var j = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            Assert.Equal(1, MapData.FromJson(j.ToString(), "maps/first").StartLevel);
            j["startLevel"] = 3;
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options());
            Assert.Equal(3, sim.State.Hearthfire.Level);
            var ask = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options(so => so.StartLevel = 2));
            Assert.Equal(2, ask.State.Hearthfire.Level);
        }

        [Fact]
        public void A_junction_links_a_belt_whose_back_faces_it_not_one_that_only_runs_beside()
        {
            foreach (bool corner in new[] { true, false })
            {
                var sim = Rich();
                Assert.True(sim.Apply(corner ? new PlaceBelt(L(T(6, 12), T(6, 8), T(10, 8))) : new PlaceBelt(L(T(6, 12), T(6, 4)))).Ok);
                var other = sim.Apply(new PlaceBelt(L(corner ? T(6, 7) : T(7, 8), corner ? T(2, 7) : T(11, 8)))); // its first tile touches the junction's tile on a free side
                Assert.True(other.Ok, other.ToString());
                var check = sim.Check(new PlaceBuilding("belt_junction", T(6, 8), 0));
                Assert.True(check.Ok, check.ToString());
                // 12 Nov, belt rule 2: the straight belt's back faces the junction's tile, so it takes from it; the corner one only runs beside it.
                if (corner) Assert.DoesNotContain(check.Links, l => l.OtherId == other.Id && l.Out);
                else Assert.Contains(check.Links, l => l.OtherId == other.Id && l.Out);
                var j = sim.Apply(new PlaceBuilding("belt_junction", T(6, 8), 0));
                Assert.True(j.Ok);
                G.Run(sim, 1);
                sim.State.Buildings.TryResolve(j.Id, out int js);
                Assert.Equal(corner ? 1 : 2, sim.State.Buildings.Items[js].OutWayCount);
            }
        }

        [Fact]
        public void A_node_holds_its_own_tile_and_no_other()
        {
            var sim = G.New();                                                                  // a boulder at (-11, 1)
            sim.Apply(new DebugGive("wood", 200));
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-11, 1), 0)).Reason);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-9, 1), 0)).Ok);
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", new Vec2(-11, 3), 0)).Ok);
            Assert.Equal(World.RockInTheWay, sim.Check(new PlaceBelt(L(new Vec2(-13, 1), new Vec2(-9, 1)))).Reason);   // 29 Nov, rules 162 (his words): no belt over a rock either
        }

        [Fact]
        public void A_wrecked_outpost_sees_no_wave_and_a_closed_rift_shows_none()
        {
            var sim = G.New(o: TestGame.Options(), tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 1; c.Calendar.DuskSeconds = 300; });
            sim.Apply(new DebugGive("wood", 900)); sim.Apply(new DebugGive("plank", 900)); sim.Apply(new DebugGive("block", 900));
            var rift = sim.State.Rifts[0];
            var outpost = sim.Apply(new PlaceBuilding("outpost", rift.Pos + new Vec2(4, 8), 0));
            Assert.True(outpost.Ok, outpost.ToString());
            Assert.True(sim.OutpostSees(rift.Pos));
            sim.World.Buildings.TryResolve(outpost.Id, out int s);
            sim.World.Buildings.items[s].Wrecked = true;
            Assert.False(sim.OutpostSees(rift.Pos));
            G.Run(sim, 20 * 2);
            Assert.True(rift.Visible);
            Assert.NotEmpty(rift.NextWave);
            sim.CloseRift(0);
            G.Run(sim, 2);
            Assert.False(rift.Open);
            Assert.False(rift.Visible);
            Assert.Empty(rift.NextWave);
        }

        [Fact]
        public void Nothing_is_rebuilt_on_top_of_an_enemy()
        {
            var sim = Rich();
            int tower = Tower(sim, T(6, 6));
            sim.World.Buildings.TryResolve(tower, out int s);
            sim.World.Buildings.items[s].Wrecked = true;
            int e = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), T(6, 6), -1);
            Assert.NotEqual(0, e);
            Assert.Equal(Reasons.UnderAttack, sim.Check(new Rebuild(tower)).Reason);
            sim.World.Enemies.TryResolve(e, out int es);
            sim.World.Enemies.x[es] += 5;
            Assert.True(sim.Check(new Rebuild(tower)).Ok);
        }

        [Fact]
        public void A_map_cannot_prebuild_above_its_level_and_a_level_survives_a_map_ring()
        {
            var j = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "equilibrium.json")));
            Assert.Equal(5, Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options()).State.Hearthfire.Level);
            j["startLevel"] = 1;
            var e = Assert.Throws<ContentException>(() => Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options()));
            Assert.Contains("needs core level", e.Message);
            var first = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            first["maxRing"] = 0;
            Assert.Equal(3, Hollowtide.Game.Sim.Create(MapData.FromJson(first.ToString(), "maps/first"), G.Content(), 1, TestGame.Options(so => so.StartLevel = 3)).State.Hearthfire.Level);
        }

        // 1 Dec (his words: "copy all the buildings even stone ones and have them there level 1"; "I've also removed some trees"): a start set
        // with "anyLevel" lays a building above the map's level, and its "cleared" places take the trees there away before anything is laid.
        [Fact]
        public void A_start_set_with_anyLevel_stands_above_the_level_and_its_cleared_trees_are_gone()
        {
            var j = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            var probe = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options());
            Assert.Equal(1, probe.State.Hearthfire.Level);
            float tile = GameContent.TileSize;
            // a free spot for a 2 tile tower near the fire, and one tree of the map
            Vec2 spot = default; bool found = false;
            for (int dx = 4; dx < 14 && !found; dx++) for (int dy = -6; dy <= 6 && !found; dy++)
            {
                var at = probe.Map.Hearthfire + new Vec2(dx, dy);
                if (probe.Check(new PlaceBuilding("arrow_tower", at, 0)).Ok) { spot = at; found = true; }
            }
            Assert.True(found);
            Vec2 tree = default; int alive = 0;
            for (int s = 0; s < probe.World.Nodes.High; s++) if (probe.World.Nodes.IsAlive(s)) { alive++; tree = probe.World.Nodes.items[s].Pos; }
            Assert.True(alive > 0);
            var block = new JObject { ["buildings"] = new JArray(new JObject { ["kind"] = "ballista_mast", ["pos"] = new JArray(spot.x / tile, spot.y / tile) }) };
            j["prebuilt"] = block;
            j["startLevel"] = 1;
            var refused = Assert.Throws<ContentException>(() => Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options()));
            Assert.Contains("needs core level", refused.Message);   // without anyLevel: refused as before
            block["anyLevel"] = true;
            var cleared = new JArray(); cleared.Add(new JArray(tree.x / tile, tree.y / tile)); block["cleared"] = cleared;   // Add: a JArray given to new JArray() is spread
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, TestGame.Options());
            Assert.Equal(1, sim.State.Hearthfire.Level);
            int mast = sim.Content.Tables.FindBuilding("ballista_mast"), masts = 0;
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.World.Buildings.items[s].Kind == mast) masts++;
            Assert.Equal(1, masts);
            int now = 0; bool there = false;
            for (int s = 0; s < sim.World.Nodes.High; s++) if (sim.World.Nodes.IsAlive(s)) { now++; there |= Vec2.Dist(sim.World.Nodes.items[s].Pos, tree) < 0.01f; }
            Assert.Equal(alive - 1, now);
            Assert.False(there);
        }

        [Fact]
        public void Our_sine_matches_the_real_one()
        {
            for (float a = -20f; a < 20f; a += 0.037f)
            {
                Assert.InRange(DetMath.Sin(a), (float)System.Math.Sin(a) - 2e-5f, (float)System.Math.Sin(a) + 2e-5f);
                Assert.InRange(DetMath.Cos(a), (float)System.Math.Cos(a) - 2e-5f, (float)System.Math.Cos(a) + 2e-5f);
            }
        }

        [Fact]
        public void The_heros_arrows_fly_as_fast_as_a_towers()
        {
            var gc = GameContent.Build(G.Content(), 3);
            var tower = gc.Tables.Buildings[gc.Tables.FindBuilding("arrow_tower")];
            float towerSpeed = System.Array.Find(tower.FeedByItem, f => f != null).ProjectileSpeed;
            Assert.Equal(towerSpeed, gc.BowShot.ProjectileSpeed);
            Assert.Equal(24f, gc.BowShot.ProjectileSpeed);                                     // as tuned, the tiles did not change it
        }

        [Fact]
        public void An_open_end_beside_what_goes_up_does_not_turn_into_it()
        {
            foreach (string what in new[] { "belt_junction", "arrow_tower" })
            {
                var sim = Rich();
                var belt = sim.Apply(new PlaceBelt(L(T(4, 8), T(8, 8))));                       // flows east, its open end at (8, 8)
                Assert.True(belt.Ok, belt.ToString());
                G.Run(sim, 1);
                var spot = T(8, 7);                                                             // south of the open end, the belt not aimed at it
                int tower;
                if (what == "belt_junction")
                {
                    var check = sim.Check(new PlaceBuilding(what, spot, 0));
                    Assert.DoesNotContain(check.Links, l => !l.Out && l.Side == 0);
                    Assert.True(sim.Apply(new PlaceBuilding(what, spot, 0)).Ok);
                    tower = Tower(sim, T(8, 5));
                }
                else tower = Tower(sim, T(8, 6));                                               // 2 by 2: its top left tile is the spot
                G.Run(sim, 1);
                Assert.Equal(1, Tile(sim, T(8, 8)).Out);                                       // 12 Nov, belt rule 2: it keeps going east
                Feed(sim, belt.Id, 3);
                Assert.Equal(0, Arrows(sim, tower));                                            // to feed it, draw the end into it
            }
        }

        [Fact]
        public void A_tile_a_belt_leaves_from_or_a_lone_stub_does_not_turn()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBeltPiece(T(8, 8), 1)).Ok);                          // nothing feeds it
            G.Run(sim, 1);
            Tower(sim, T(8, 6));
            G.Run(sim, 1);
            Assert.Equal(1, Tile(sim, T(8, 8)).Out);
        }

        [Fact]
        public void The_combiner_makes_stone_arrows_and_they_reach_the_tower_beside_it()
        {
            var sim = Rich(2);
            var combiner = sim.Apply(new PlaceBuilding("combiner", G.Foot(6, 6, 3), 270));        // turned: its front faces east
            Assert.True(combiner.Ok, combiner.ToString());
            int tower = Tower(sim, T(9, 6));                                                    // it gives east
            G.Run(sim, 1);
            sim.State.Buildings.TryResolve(combiner.Id, out int cs);
            var ev = new EventBuffer(64);
            Assert.True(sim.World.Insert(ref sim.World.Buildings.items[cs], sim.State.ItemIndex("plank"), ev));          // 8 Nov: one plank, not wood
            Assert.True(sim.World.Insert(ref sim.World.Buildings.items[cs], sim.State.ItemIndex("stone"), ev));
            G.Run(sim, 20 * 4);
            Assert.Equal(30, Arrows(sim, tower));
            sim.State.Buildings.TryResolve(tower, out int ts);
            var lines = new List<TowerAmmoLine>();
            sim.State.TowerAmmo(sim.State.Buildings.Items[ts], lines);
            Assert.Equal(sim.State.ItemIndex("stone_arrow"), Assert.Single(lines).Item);
        }

        [Fact]
        public void A_wave_of_twelve_comes_out_whole_and_reaches_the_line_together()
        {
            var sim = G.New();
            int runner = sim.Content.Tables.FindEnemy("runner");
            sim.World.AddSpawnGroups(sim.State.Rifts[0].Pos, runner, 12, 1, 0, -1);
            G.Run(sim, 1);
            Assert.Equal(0, sim.World.PendingSpawns);
            var first = new Dictionary<int, int>();
            var e = sim.State.Enemies;
            for (int t = 0; t < 20 * 90 && first.Count < 12; t++)
            {
                sim.Tick();
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || sim.Content.Tables.Enemies[e.Kind[s]].Stationary) continue;
                    if (Vec2.Dist(new Vec2(e.X[s], e.Y[s]), Vec2.Zero) < 30 && !first.ContainsKey(e.IdOf(s))) first[e.IdOf(s)] = t;
                }
            }
            Assert.Equal(12, first.Count);
            Assert.InRange(first.Values.Max() - first.Values.Min(), 0, 60);                    // 2.3 s as measured with bodies kept apart: the crowd spreads on the way
        }

        [Fact]
        public void A_wave_in_groups_comes_group_by_group()
        {
            var sim = G.New();
            sim.World.AddSpawnGroups(sim.State.Rifts[0].Pos, sim.Content.Tables.FindEnemy("runner"), 10, 3, 8f, -1);
            G.Run(sim, 2);
            Assert.Equal(6, sim.World.PendingSpawns);                                           // 4 first: the rest goes with the first groups
            G.Run(sim, 20 * 8);
            Assert.Equal(3, sim.World.PendingSpawns);
            G.Run(sim, 20 * 8);
            Assert.Equal(0, sim.World.PendingSpawns);
        }

        [Fact]
        public void The_admin_rate_comes_out_in_batches()
        {
            var sim = G.New();
            Assert.Equal(10f, sim.State.SpawnBatchSeconds);
            Assert.True(sim.Apply(new DebugSetSpawnRate("runner", 30)).Ok);
            G.Run(sim, 20 * 10 - 1);
            Assert.Equal(0, sim.rateSpawned);
            G.Run(sim, 1);
            Assert.Equal(5, sim.rateSpawned);                                                   // 30 a minute: 5 at once
            G.Run(sim, 20 * 10);
            Assert.Equal(10, sim.rateSpawned);
            Assert.True(sim.Apply(new DebugSetSpawnBatch(5)).Ok);
            G.Run(sim, 20 * 5);
            Assert.Equal(12, sim.rateSpawned);                                                  // 2.5 owed: 2 now, the half waits
            G.Run(sim, 20 * 5);
            Assert.Equal(15, sim.rateSpawned);
            Assert.Equal(Reasons.BadShape, sim.Check(new DebugSetSpawnBatch(0)).Reason);
        }

        [Fact]
        public void A_tower_takes_a_stone_arrow_while_it_has_room_for_thirty_shots()
        {
            var sim = Rich(2);
            int tower = Tower(sim, T(6, 6));
            sim.World.Buildings.TryResolve(tower, out int ts);
            ref Building b = ref sim.World.Buildings.items[ts];
            int ammo = sim.State.ItemIndex("stone_arrow");
            var ev = new EventBuffer(16);
            Assert.True(sim.World.Insert(ref b, ammo, ev));
            Assert.Equal(30, b.Shots[ammo]);                                                    // one item is thirty shots
            b.Shots[ammo] = 70;
            Assert.True(sim.World.Insert(ref b, ammo, ev));                                     // room for exactly thirty
            Assert.Equal(100, b.Shots[ammo]);
            b.Shots[ammo] = 71;
            Assert.False(sim.World.Insert(ref b, ammo, ev));                                    // room for twenty nine: no
        }

        [Fact]
        public void A_tower_with_both_shoots_stone_first_and_the_damage_is_contents()
        {
            var sim = Rich();
            int tower = Tower(sim, T(6, 6));
            sim.World.Buildings.TryResolve(tower, out int ts);
            int wood = sim.State.ItemIndex("wood"), ammo = sim.State.ItemIndex("stone_arrow");
            var ev = new EventBuffer(16);
            Assert.True(sim.World.Insert(ref sim.World.Buildings.items[ts], wood, ev));
            Assert.True(sim.World.Insert(ref sim.World.Buildings.items[ts], ammo, ev));
            var k = sim.Content.Tables.Buildings[sim.World.Buildings.Items[ts].Kind];
            int runner = sim.Content.Tables.FindEnemy("runner");
            Assert.Equal(ammo, sim.World.AmmoFor(sim.World.Buildings.Items[ts], k, runner));
            var lines = new List<TowerAmmoLine>();
            sim.State.TowerAmmo(sim.State.Buildings.Items[ts], lines);
            Assert.Equal(ammo, lines[0].Item);                                                  // best first
            var zero = GameContent.Build(G.Content(), 0).Tables;                                // the numbers Yassine meant are ring 0's
            var row = zero.Buildings[zero.FindBuilding("arrow_tower")];
            float hp = zero.Enemies[zero.FindEnemy("runner")].Hp;
            Assert.True(row.FeedByItem[zero.Items.Find("stone_arrow")].Damage >= hp, "one stone shot kills a runner");
            Assert.Equal(4, (int)System.Math.Ceiling(hp / row.FeedByItem[zero.Items.Find("wood")].Damage)); // four wood hits
        }

        [Fact]
        public void The_grid_cell_is_the_tile()
        {
            var sim = Rich();
            Assert.Equal(GameContent.TileSize, sim.World.Grid.CellSize);
            Assert.Equal(GameContent.TileSize, sim.State.TileSize);
        }

        [Fact]
        public void Content_marked_in_tiles_reads_the_same_as_world_units()
        {
            var tiles = GameContent.Build(G.Content(), 3);                                      // the live content counts tiles
            var cs = G.Content();
            cs.Limits.Remove("lengthsIn");
            cs.Buildings["arrow_tower"]["range"] = (float)cs.Buildings["arrow_tower"]["range"] * GameContent.TileSize;
            cs.Hero["speed"] = (float)cs.Hero["speed"] * GameContent.TileSize;
            cs.Buildings["belt"]["speed"] = (float)cs.Buildings["belt"]["speed"] * GameContent.TileSize;
            var world = GameContent.Build(cs, 3);
            int k = world.Tables.FindBuilding("arrow_tower");
            Assert.Equal(world.Tables.Buildings[k].Range, tiles.Tables.Buildings[k].Range);
            Assert.Equal(world.Hero.Speed, tiles.Hero.Speed);
            Assert.Equal(world.Tables.Belt.Speed, tiles.Tables.Belt.Speed);
            Assert.Equal(tiles.Tables.Buildings[k].Range, GameContent.Build(G.Content(), 3).Tables.Buildings[k].Range); // the next set reads tiles again
        }

        [Fact]
        public void A_map_marked_in_tiles_scales_its_positions_and_lengths()
        {
            var j = Newtonsoft.Json.Linq.JObject.Parse("{\"lengthsIn\":\"tiles\",\"width\":100,\"height\":70,\"hearthfire\":{\"pos\":[0,0]},\"nodes\":[{\"id\":\"a\",\"kind\":\"woods\",\"pos\":[3,-4],\"radius\":1}]}");
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tile-map-" + System.Guid.NewGuid().ToString("N") + ".json");
            System.IO.File.WriteAllText(path, j.ToString());
            var m = MapData.FromFile(path);
            System.IO.File.Delete(path);
            Assert.Equal(100f, m.Width);                                                        // a tile is a metre
            Assert.Equal(new Vec2(3, -4), m.Nodes[0].Pos);
            Assert.Equal(1f, m.Nodes[0].Radius);
        }

        [Fact]
        public void A_building_moved_away_leaves_its_belt_an_open_end()
        {
            var sim = Rich();
            int tower = Tower(sim, T(8, -1));
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 5), T(8, 1)))).Ok);
            G.Run(sim, 1);
            Assert.Equal(BeltNext.Building, Tile(sim, T(8, 1)).NextType);
            Assert.True(sim.Apply(new MoveBuilding(tower, T(12, 0), 0)).Ok);
            G.Run(sim, 1);
            Assert.Equal(BeltNext.None, Tile(sim, T(8, 1)).NextType);
        }
    }
}
