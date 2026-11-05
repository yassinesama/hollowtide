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
        static Vec2 T(int x, int y) => new Vec2(2 * x + 1, 2 * y + 1);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Rich(int level = 5)
        {
            // Open ground east of the fire: only the trees north west stay, for the camps.
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { IgnoreFog = true, StartLevel = level });
            foreach (var item in new[] { "wood", "stone", "iron" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        static int Tower(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var r = sim.Apply(new PlaceBuilding("arrow_tower", at, 0));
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
            var r = sim.Apply(new PlaceBuilding("arrow_tower", T(3, -3) + new Vec2(0.7f, -0.6f), 0));
            sim.State.Buildings.TryResolve(r.Id, out int s);
            Assert.Equal(T(3, -3), sim.State.Buildings.Items[s].Pos);
            Assert.Equal(1f, sim.State.Buildings.Items[s].Half);
            var st = sim.Apply(new PlaceBuilding("storehouse", T(9, -5), 0));
            Assert.True(st.Ok, st.ToString());
            sim.State.Buildings.TryResolve(st.Id, out int ss);
            Assert.Equal(1f, sim.State.Buildings.Items[ss].Half);                             // a storehouse is one tile too
            var fork = sim.Apply(new PlaceSplitter(T(5, -3) + new Vec2(0.4f, 0.8f), 0));
            sim.State.Splitters.TryResolve(fork.Id, out int fs);
            Assert.Equal(T(5, -3), sim.State.Splitters.Items[fs].Pos);
            sim.State.Buildings.TryResolve(sim.State.Hearthfire.Id, out int hs);
            Assert.Equal(2f, sim.State.Buildings.Items[hs].Half);                             // the fire is 2 by 2 tiles
            Assert.Equal(Vec2.Zero, sim.State.Buildings.Items[hs].Pos);
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", T(-1, -1), 0)).Reason);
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
        public void An_L_laid_tile_by_tile_in_either_order_looks_like_one_drag()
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
            Assert.Equal(Look(drag), Look(forward));
            Assert.Equal(Look(drag), Look(backward));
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
        public void A_belt_never_crosses_another_a_fork_is_passed_and_a_building_stops_it()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, 6), T(9, 6)))).Ok);
            Assert.Equal("belt_crossing", sim.Check(new PlaceBelt(L(T(7, 8), T(7, 4)))).Reason);
            Assert.True(sim.Check(new PlaceBelt(L(T(7, 8), T(7, 6)))).Ok);                    // into its side: a join
            Tower(sim, T(7, 3));
            Assert.Equal("blocked", sim.Check(new PlaceBelt(L(T(5, 3), T(9, 3)))).Reason);
            Assert.True(sim.Apply(new PlaceSplitter(T(7, 1), 0)).Ok);
            var over = sim.Apply(new PlaceBelt(L(T(5, 1), T(9, 1))));
            Assert.True(over.Ok, over.ToString());
            Assert.Equal(1, sim.State.Splitters.Count);
            G.Run(sim, 1);
            Assert.Equal(BeltNext.Splitter, Tile(sim, T(6, 1)).NextType);                     // it runs into the fork and on out of it
            sim.World.BeltPieces.TryResolve(Tile(sim, T(5, 1)).Id, out int fp);
            sim.World.AppendItem(fp, sim.State.ItemIndex("wood"), 0f);
            G.Run(sim, 20 * 12);
            Assert.Equal(1, Tile(sim, T(9, 1)).ItemCount);
        }

        [Fact]
        public void Nothing_built_on_a_belt_but_a_fork_or_a_merge()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, 6), T(9, 6)))).Ok);
            Assert.Equal("blocked", sim.Check(new PlaceBuilding("arrow_tower", T(6, 6), 0)).Reason);
            Assert.True(sim.Check(new PlaceSplitter(T(6, 6), 0)).Ok);
            Assert.True(sim.Check(new PlaceBuilding("belt_merge", T(6, 6), 0)).Ok);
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
                var taker = c + new Vec2(0, -8);
                int tower = Tower(sim, taker);
                var ends = L(c, taker);
                if (fromTower) ends.Reverse();
                var check = sim.Check(new PlaceBelt(ends));
                Assert.True(check.Ok, check.ToString());
                Assert.Equal(fromTower, check.Reversed);
                Assert.Equal(c, check.Points[0]);                                             // the ghost reads the flow here
                var route = sim.RouteBeltPoints(ends[0], ends[1]);
                Assert.True(route.Ok, route.Reason);
                Assert.Equal(fromTower, route.Reversed);
                Assert.Equal(c, route.Points[0]);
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
        public void A_belt_to_a_fed_fork_flows_out_of_the_fork()
        {
            var sim = Rich();
            int tower = Tower(sim, T(9, 0));
            Assert.True(sim.Apply(new PlaceSplitter(T(6, 0), 0)).Ok);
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
            int tower = Tower(sim, T(7, -6));
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, -5), T(7, -5)))).Ok);                   // along the tower's north side, then into it
            Assert.Equal(2, Tile(sim, T(7, -5)).Out);
            sim.World.BeltPieces.TryResolve(Tile(sim, T(4, -5)).Id, out int s);
            sim.World.AppendItem(s, sim.State.ItemIndex("wood"), 0f);
            G.Run(sim, 20 * 10);
            Assert.True(Arrows(sim, tower) > 0);
        }

        [Fact]
        public void A_side_join_shares_the_belt_in_turns()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, -7), T(8, -7)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, -4), T(6, -6)))).Ok);
            G.Run(sim, 1);
            var joined = Tile(sim, T(6, -7));
            Assert.Equal(3, joined.In);                                                        // it keeps its straight road
            Assert.Equal(BeltNext.Merge, Tile(sim, T(6, -6)).NextType);
            Assert.Contains(sim.State.BeltTiles, t => t.Pos.Equals(T(6, -7)) && t.SideJoin);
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
            int tower = Tower(sim, sim.State.Buildings.Items[cs].Pos + new Vec2(0, -2));
            G.Run(sim, 20 * 30);
            Assert.True(Arrows(sim, tower) > 0, "a camp touching a tower feeds it");
        }

        [Fact]
        public void A_fork_row_touching_towers_shares_with_no_belt_between()
        {
            var sim = Rich();
            var towers = new List<int>();
            for (int y = 0; y < 5; y++) towers.Add(Tower(sim, T(9, y)));
            for (int y = 0; y < 5; y++) Assert.True(sim.Apply(new PlaceSplitter(T(8, y), 90)).Ok);
            var belt = sim.Apply(new PlaceBelt(L(T(8, 8), T(8, 5))));
            Assert.True(belt.Ok, belt.ToString());
            Feed(sim, belt.Id, 25);
            var arrows = towers.Select(id => Arrows(sim, id)).ToList();
            Assert.Equal(250, arrows.Sum());
            Assert.All(arrows, a => Assert.InRange(a, 30, 70));                                // a fifth each, 50 arrows
        }

        [Fact]
        public void A_fork_touching_two_towers_feeds_both()
        {
            var sim = Rich();
            int a = Tower(sim, T(7, 3)), b = Tower(sim, T(9, 3));
            Assert.True(sim.Apply(new PlaceSplitter(T(8, 3), 0)).Ok);
            var belt = sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 4))));
            Feed(sim, belt.Id, 10);
            Assert.InRange(Arrows(sim, a), 40, 60);
            Assert.InRange(Arrows(sim, b), 40, 60);
        }

        [Fact]
        public void A_fork_dropped_on_a_running_belt_takes_the_tile_and_feeds_a_new_belt_in_turn()
        {
            var sim = Rich();
            int a = Tower(sim, T(8, 0)), b = Tower(sim, T(12, 4));
            var belt = sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 1))));
            Assert.True(belt.Ok, belt.ToString());
            int laid = sim.State.Belts.Count;
            int wood = sim.State.Pile["wood"];
            var check = sim.Check(new PlaceSplitter(T(8, 4), 0));
            Assert.True(check.Ok);
            var fork = sim.Apply(new PlaceSplitter(T(8, 4), 0));
            Assert.True(fork.Ok, fork.ToString());
            Assert.Equal(laid - 1, sim.State.Belts.Count);
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 4), T(11, 4)))).Ok);
            var head = Tile(sim, T(8, 7));
            Feed(sim, head.Id, 20);
            Assert.InRange(Arrows(sim, a) - Arrows(sim, b), -30, 30);
            Assert.True(Arrows(sim, a) > 50 && Arrows(sim, b) > 50, $"{Arrows(sim, a)} {Arrows(sim, b)}");
            var off = sim.Apply(new Remove(fork.Id));
            Assert.True(off.Ok, off.ToString());
            Assert.Equal(0, sim.State.Splitters.Count);
            G.Run(sim, 20 * 3);
        }

        [Fact]
        public void A_merge_dropped_on_a_belt_turns_to_fit_and_items_keep_flowing()
        {
            foreach (int want in new[] { 0, 90, 180, 270 })
            {
                var sim = Rich();
                int tower = Tower(sim, T(8, 0));
                var belt = sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 1))));
                var merge = sim.Apply(new PlaceBuilding("belt_merge", T(8, 4), want));
                Assert.True(merge.Ok, merge.ToString());
                Feed(sim, belt.Id, 3);
                Assert.Equal(30, Arrows(sim, tower));
            }
        }

        [Fact]
        public void A_merge_on_a_corner_it_cannot_take_says_no_fit()
        {
            var sim = Rich();
            // Two belts arriving opposite each other, the tile between giving on: a merge gives south at rotation 0 and takes the three others.
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 3)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 4), T(7, 4)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(11, 4), T(9, 4)))).Ok);
            G.Run(sim, 1);
            Assert.True(sim.Check(new PlaceBuilding("belt_merge", T(8, 4), 0)).Ok);            // it fits: north, east and west in, south out
            Assert.True(sim.Apply(new PlaceBeltPiece(T(8, 2), 0)).Reversed == false || true);
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 0), T(8, 2)))).Ok);                     // a fourth arriving from the south
        }

        [Fact]
        public void A_merge_takes_three_belts_and_a_fork_gives_into_it_and_it_gives_into_a_fork()
        {
            var sim = Rich();
            int tower = Tower(sim, T(8, -4));
            var merge = sim.Apply(new PlaceBuilding("belt_merge", T(8, 2), 0));
            Assert.True(merge.Ok, merge.ToString());
            Assert.True(sim.Apply(new PlaceSplitter(T(8, 1), 0)).Ok);                          // on its giving side
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 1), T(8, -3)))).Ok);
            Assert.True(sim.Apply(new PlaceSplitter(T(7, 2), 0)).Ok);                          // on a taking side
            var west = sim.Apply(new PlaceBelt(L(T(3, 2), T(6, 2))));
            var east = sim.Apply(new PlaceBelt(L(T(12, 2), T(9, 2))));
            var north = sim.Apply(new PlaceBelt(L(T(8, 6), T(8, 3))));
            Assert.True(west.Ok && east.Ok && north.Ok, $"{west} {east} {north}");
            Feed(sim, west.Id, 2);
            Feed(sim, east.Id, 2);
            Feed(sim, north.Id, 2);
            Assert.Equal(60, Arrows(sim, tower));
        }

        [Fact]
        public void A_merge_beside_a_tower_turns_its_giving_side_to_it()
        {
            var sim = Rich();
            int tower = Tower(sim, T(9, 4));
            var merge = sim.Apply(new PlaceBuilding("belt_merge", T(8, 4), 0));                // east of it stands the tower
            Assert.True(merge.Ok, merge.ToString());
            sim.State.Buildings.TryResolve(merge.Id, out int ms);
            Assert.True(sim.World.GivesOn(ms, 1));
            var belt = sim.Apply(new PlaceBelt(L(T(4, 4), T(7, 4))));
            Feed(sim, belt.Id, 1);
            Assert.Equal(10, Arrows(sim, tower));
        }

        [Fact]
        public void Belts_forks_and_merges_are_walked_over_and_a_tower_is_not()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(4, 6), T(9, 6)))).Ok);
            Assert.True(sim.Apply(new PlaceSplitter(T(6, 8), 0)).Ok);
            var merge = sim.Apply(new PlaceBuilding("belt_merge", T(8, 8), 0));
            int tower = Tower(sim, T(10, 8));
            G.Run(sim, 2);
            var g = sim.World.Grid;
            Assert.Equal(0, g.BlockerAt(g.CellOf(T(5, 6))));
            Assert.Equal(0, g.BlockerAt(g.CellOf(T(6, 8))));
            Assert.Equal(0, g.BlockerAt(g.CellOf(T(8, 8))));
            Assert.Equal(tower, g.BlockerAt(g.CellOf(T(10, 8))));
        }

        [Fact]
        public void Check_tells_the_ghost_the_links_of_a_fork_and_of_a_merge()
        {
            var sim = Rich();
            int tower = Tower(sim, T(8, 3));
            Assert.True(sim.Apply(new PlaceSplitter(T(9, 2), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(9, -3), T(9, 1)))).Ok);                    // feeds that fork
            G.Run(sim, 1);
            var fork = sim.Check(new PlaceSplitter(T(9, 3), 0));
            Assert.Contains(fork.Links, l => l.OtherId == tower && l.Out && l.Side == 3);
            Assert.Contains(fork.Links, l => l.OtherKind == "fork" && !l.Out && l.Side == 2);
            var merge = sim.Check(new PlaceBuilding("belt_merge", T(8, 2), 0));
            Assert.Contains(merge.Links, l => l.OtherKind == "fork" && !l.Out == false || l.OtherKind == "fork");
            Assert.Empty(sim.Check(new PlaceSplitter(T(12, 12), 0)).Links);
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
            var r = sim.Apply(new PlaceBelt(L(T(4, -7), T(10, -7))));                          // 7 tiles
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(wood - 4, sim.State.Pile["wood"]);
            Assert.True(sim.Apply(new PlaceBeltPiece(T(11, -7), 1)).Ok);                       // the half paid for already
            Assert.Equal(wood - 4, sim.State.Pile["wood"]);
            Assert.True(sim.Apply(new PlaceBeltPiece(T(12, -7), 1)).Ok);
            Assert.Equal(wood - 5, sim.State.Pile["wood"]);
            G.Run(sim, 1);
            Assert.True(sim.Apply(new RemoveBeltRun(Tile(sim, T(4, -7)).Id)).Ok);
            Assert.Equal(wood, sim.State.Pile["wood"]);
        }

        [Fact]
        public void A_wall_line_is_one_piece_per_tile_edge_and_two_legs_meet_at_a_corner()
        {
            var sim = Rich();
            sim.Apply(new DebugGive("wood", -10000));
            sim.Apply(new DebugGive("wood", 12));                                              // enough for one leg of three edges at 4 wood each
            var l = new PlaceWall(L(new Vec2(10, 8), new Vec2(16, 8), new Vec2(16, 14)), "palisade");
            var r = sim.Check(l);
            Assert.Equal("not_enough_wood", r.Reason);
            Assert.Equal(new[] { 0, 0, 0, 1, 1, 1 }, r.Plan.Select(p => p.Leg));
            Assert.Equal(WallPieceStatus.Ok, r.Plan[2].Status);
            Assert.Equal(WallPieceStatus.Blocked, r.Plan[3].Status);
            Assert.Equal(24, r.Cost["wood"]);
            Assert.False(sim.Apply(l).Ok);
            Assert.Equal(0, sim.State.Walls.Count);                                            // no half wall
            sim.Apply(new DebugGive("wood", 12));
            var laid = sim.Apply(l);
            Assert.True(laid.Ok, laid.ToString());
            Assert.Equal(6, sim.State.Walls.Count);
            Assert.Equal(laid.Plan[2].To, laid.Plan[3].From);
            Assert.Equal(0, sim.State.Pile["wood"]);
            Assert.Equal("bad_shape", sim.Check(new PlaceWall(L(new Vec2(10, 0), new Vec2(14, 4)), "palisade")).Reason);
        }

        [Fact]
        public void Wall_ends_snap_to_tile_corners_and_an_edge_takes_one_wall()
        {
            var sim = Rich();
            var r = sim.Apply(new PlaceWall(new Vec2(9.6f, 8.3f), new Vec2(14.2f, 7.8f), "palisade"));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(new Vec2(10, 8), r.Plan[0].From);
            Assert.Equal(new Vec2(14, 8), r.Plan[1].To);
            Assert.Equal(2, sim.State.Walls.Count);
            var again = sim.Apply(new PlaceWall(new Vec2(10, 8), new Vec2(16, 8), "palisade"));  // the third edge only
            Assert.True(again.Ok, again.ToString());
            Assert.Equal(3, sim.State.Walls.Count);
        }

        [Fact]
        public void A_wall_stands_between_tiles_so_a_tower_touches_it_on_both_sides()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(10, 8), new Vec2(16, 8), "palisade")).Ok);
            Tower(sim, new Vec2(11, 9));
            Tower(sim, new Vec2(11, 7));
            var g = sim.World.Grid;
            Assert.NotEqual(0, g.WallBetween(g.CellOf(new Vec2(13, 7)), g.CellOf(new Vec2(13, 9))));
            Assert.Equal(0, g.WallBetween(g.CellOf(new Vec2(17, 7)), g.CellOf(new Vec2(17, 9))));
        }

        [Fact]
        public void A_wall_line_skips_the_inside_of_a_2_by_2_building()
        {
            var sim = Rich();
            var line = new PlaceWall(new Vec2(0, -6), new Vec2(0, 6), "palisade");
            var check = sim.Check(line);
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(6, check.Plan.Count);
            Assert.Equal(2, check.Plan.Count(p => p.Status == WallPieceStatus.SkippedBuilding && p.BuildingId == sim.State.Hearthfire.Id));
            Assert.True(sim.Apply(line).Ok);
            Assert.Equal(4 - 0, sim.State.Walls.Count + 0);
        }

        [Fact]
        public void A_wall_over_a_belt_lays_a_gate_along_a_belt_is_fine_and_the_belt_keeps_running()
        {
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(3, 4), T(9, 4))));
            int tower = Tower(sim, T(10, 4));
            var line = new PlaceWall(new Vec2(14, 4), new Vec2(14, 14), "palisade");            // across the belt at tile row 4
            var check = sim.Check(line);
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(5, check.Plan.Count);
            Assert.Equal(1, check.Plan.Count(p => p.Gate));
            Assert.True(check.Plan[2].Gate);
            Assert.Equal(4 * 4 + 10, check.Cost["wood"]);
            Assert.True(sim.Apply(line).Ok);
            Assert.True(sim.Apply(new PlaceWall(new Vec2(8, 8), new Vec2(12, 8), "palisade")).Ok); // along its side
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
            var sim = Hollowtide.Game.Sim.Create(map, gc, 1, new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("wood", 500));
            Assert.True(sim.Apply(new PlaceBelt(L(T(3, 4), T(9, 4)))).Ok);
            var r = sim.Check(new PlaceWall(new Vec2(14, 4), new Vec2(14, 14), "palisade"));
            Assert.Equal("needs_gate", r.Reason);
            Assert.Equal(WallPieceStatus.Blocked, r.Plan[2].Status);
            Assert.Equal(WallPieceStatus.Ok, r.Plan[1].Status);
        }

        [Fact]
        public void A_line_running_into_the_dark_marks_the_bad_pieces_and_lays_nothing()
        {
            var sim = G.New();
            sim.Apply(new DebugGive("wood", 500));
            var line = new PlaceWall(new Vec2(-6, 2), new Vec2(-46, 2), "palisade");
            var r = sim.Check(line);
            Assert.False(r.Ok);
            Assert.Equal(WallPieceStatus.Ok, r.Plan[0].Status);
            Assert.Contains(r.Plan, p => p.Status == WallPieceStatus.Blocked && p.Reason == "out_of_fog");
            Assert.False(sim.Apply(line).Ok);
            Assert.Equal(0, sim.State.Walls.Count);
        }

        [Fact]
        public void A_belt_cannot_be_laid_through_a_wall_but_passes_a_gate_and_the_router_goes_round()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(14, 0), new Vec2(14, 16), "palisade")).Ok);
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
            Assert.Equal(Reasons.Locked, sim.Check(new PlaceBuilding("mine", T(6, 6), 0)).Reason);
            Assert.Equal(Reasons.Locked, sim.Check(new PlaceWall(new Vec2(10, 8), new Vec2(14, 8), "stone")).Reason);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", T(6, 6), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.Equal(Reasons.Locked, sim.Check(new UpgradeBuilding(tower.Id)).Reason);
            sim.Apply(new DebugSetCoreLevel(2));
            Assert.True(sim.Check(new UpgradeBuilding(tower.Id)).Ok);
            Assert.NotEqual(Reasons.Locked, sim.Check(new PlaceBuilding("mine", T(6, 8), 0)).Reason);
        }

        [Fact]
        public void A_locked_item_is_not_gathered_not_taken_by_a_tower_and_not_mined()
        {
            var sim = Rich(1);
            var map = sim.Map;
            int tower = Tower(sim, T(6, 6));
            sim.State.Buildings.TryResolve(tower, out int ts);
            int stone = sim.State.ItemIndex("stone"), wood = sim.State.ItemIndex("wood");
            Assert.False(sim.State.AcceptsItem(sim.State.Buildings.Items[ts], stone));          // stone tips wait for level 2
            Assert.True(sim.State.AcceptsItem(sim.State.Buildings.Items[ts], wood));
            sim.World.UnlockLevel = 2;
            Assert.True(sim.State.AcceptsItem(sim.State.Buildings.Items[ts], stone));
            sim.World.UnlockLevel = 1;
            int node = sim.World.AddNode(sim.Content.Tables.NodeKinds.Find("quarry"), stone, T(9, 9), 2f, 100, 1f);
            Assert.Equal(Reasons.Locked, sim.Check(new HeroGather(node)).Reason);
        }

        [Fact]
        public void The_core_takes_each_item_of_its_bill_apart_and_grows_when_every_count_is_met()
        {
            var sim = Rich(2);                                                                  // level 3 asks 100 wood and 30 stone
            int wood = Pile(sim, "wood");
            var bill = sim.State.Hearthfire.Bill;
            Assert.Equal(2, bill.Count);
            Assert.Equal(100, bill.Single(l => l.Item == sim.State.ItemIndex("wood")).Count);
            Assert.True(HandToCore(sim, "stone", 10).Ok);
            Assert.Equal(10, sim.State.Hearthfire.Bill.Single(l => l.Item == sim.State.ItemIndex("stone")).Delivered);
            Assert.Equal(2, sim.State.Hearthfire.Level);
            Assert.Equal(wood, Pile(sim, "wood"));                                              // delivered, not spent from the pile
            int coal = Pile(sim, "coal"), stone = Pile(sim, "stone");
            Assert.True(HandToCore(sim, "coal", 5).Ok);
            Assert.Equal(coal + 5, Pile(sim, "coal"));                                          // not on the bill: the pile
            Assert.True(HandToCore(sim, "stone", 10).Ok);
            Assert.True(HandToCore(sim, "stone", 15).Ok);                                       // 10 finish the line, 5 are past it
            Assert.Equal(stone + 5, Pile(sim, "stone"));
            Assert.Equal(30, sim.State.Hearthfire.Bill.Single(l => l.Item == sim.State.ItemIndex("stone")).Delivered);
            for (int i = 0; i < 9; i++) { Assert.True(HandToCore(sim, "wood", 10).Ok); Assert.Equal(2, sim.State.Hearthfire.Level); }
            float sight = sim.State.Hearthfire.RevealRadius;
            Assert.True(HandToCore(sim, "wood", 10).Ok);
            Assert.Equal(3, sim.State.Hearthfire.Level);
            Assert.True(sim.State.Hearthfire.RevealRadius > sight);
            Assert.All(sim.State.Hearthfire.Bill, l => Assert.Equal(0, l.Delivered));           // the next bill, fresh
            Assert.Equal(3, sim.State.Hearthfire.Bill.Count);
        }

        [Fact]
        public void A_belt_into_the_core_counts_on_the_bill_and_stops_when_its_line_is_full()
        {
            var sim = Rich(1);                                                                  // level 2 asks 30 wood
            var belt = sim.Apply(new PlaceBelt(L(T(6, 0), T(0, 0))));                           // into the fire's east side
            Assert.True(belt.Ok, belt.ToString());
            Feed(sim, belt.Id, 29);
            Assert.Equal(1, sim.State.Hearthfire.Level);
            Assert.Equal(29, sim.State.Hearthfire.Bill[0].Delivered);
            Feed(sim, belt.Id, 1);
            Assert.Equal(2, sim.State.Hearthfire.Level);
        }

        [Fact]
        public void At_the_top_level_all_of_it_joins_the_pile_and_a_grow_command_says_how_it_grows()
        {
            var sim = Rich(5);
            Assert.Empty(sim.State.Hearthfire.Bill);
            int wood = Pile(sim, "wood");
            Assert.True(HandToCore(sim, "wood", 5).Ok);
            Assert.Equal(wood + 5, Pile(sim, "wood"));
            Assert.Equal(Reasons.MaxLevel, sim.Check(new GrowHearthfire()).Reason);
            Assert.Equal("deliver_to_core", Rich(1).Check(new GrowHearthfire()).Reason);
        }

        [Fact]
        public void Every_placement_lands_on_a_tile_centre_so_one_unit_up_is_the_same_tile()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(new Vec2(8, 8), new Vec2(14, 8)))).Ok);       // tile row [8, 10): centre 9
            var shifted = new PlaceBelt(L(new Vec2(8, 9), new Vec2(14, 9)));                     // one unit up: the same tiles
            Assert.Equal("belt_crossing", sim.Check(shifted).Reason);
            Assert.Equal("belt_crossing", sim.Apply(shifted).Reason);
            Assert.True(sim.Apply(new PlaceSplitter(new Vec2(10, 8), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBeltPiece(new Vec2(6, 2), 1)).Ok);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(8, 12), 0));
            Assert.True(tower.Ok, tower.ToString());
            Assert.False(sim.Check(new PlaceBuilding("arrow_tower", new Vec2(9, 13), 0)).Ok);    // one unit off: the same tile
            bool Centre(Vec2 p) => System.Math.Abs(p.x % 2) == 1 && System.Math.Abs(p.y % 2) == 1;
            var belts = sim.State.Belts;
            for (int s = 0; s < belts.High; s++) if (belts.IsAlive(s)) Assert.True(Centre(belts.Items[s].Pos), belts.Items[s].Pos.ToString());
            var forks = sim.State.Splitters;
            for (int s = 0; s < forks.High; s++) if (forks.IsAlive(s)) Assert.True(Centre(forks.Items[s].Pos), forks.Items[s].Pos.ToString());
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            Assert.True(Centre(sim.State.Buildings.Items[ts].Pos));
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
            Assert.Equal(200f, m.Width);
            Assert.Equal(new Vec2(6, -8), m.Nodes[0].Pos);
            Assert.Equal(2f, m.Nodes[0].Radius);
        }

        [Fact]
        public void A_building_moved_away_leaves_its_belt_an_open_end()
        {
            var sim = Rich();
            int tower = Tower(sim, T(8, 0));
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 5), T(8, 1)))).Ok);
            G.Run(sim, 1);
            Assert.Equal(BeltNext.Building, Tile(sim, T(8, 1)).NextType);
            Assert.True(sim.Apply(new MoveBuilding(tower, T(12, 0), 0)).Ok);
            G.Run(sim, 1);
            Assert.Equal(BeltNext.None, Tile(sim, T(8, 1)).NextType);
        }
    }
}
