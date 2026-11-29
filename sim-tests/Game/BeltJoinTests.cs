using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 13 Nov evening, Yassine's belts by the forge ("it doesn't build the belt like it should, in the nice way it used to"): belt rule 2 (12 Nov,
    // e1dbc97) left a line drawn from the tile a belt's open end points into dry beside that belt, and a line ending on a belt's flank unjoined.
    // And "I can't build the router": a junction on a belt tile lying over a deposit was refused blocked.
    public class BeltJoinTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public BeltJoinTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static int PieceId(Hollowtide.Game.Sim sim, Vec2 p) => sim.World.BeltPieces.items[sim.World.BeltOn(sim.World.Grid.CellOf(p))].Id;
        static BeltTile TileAt(Hollowtide.Game.Sim sim, Vec2 p) => sim.State.BeltTiles.Last(t => Vec2.DistSq(t.Pos, p) < 0.01f && !t.Bridge);

        [Fact]
        public void A_line_drawn_from_the_tile_a_belt_end_points_into_continues_that_belt()
        {
            var sim = G.Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(1, 3), T(4, 3)))).Ok);
            var r = sim.Apply(new PlaceBelt(L(T(5, 3), T(5, 7))));
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 20);
            Assert.False(TileAt(sim, T(4, 3)).OpenEnd, "the old belt's end should run into the new line");
            Assert.Equal(3, TileAt(sim, T(5, 3)).FromSide);                                    // the new line's first tile takes from the west, where the belt comes in
        }

        [Fact]
        public void A_line_ending_on_the_flank_of_a_belt_joins_it()
        {
            var sim = G.Rich();
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 1), T(8, 7)))).Ok);
            var r = sim.Apply(new PlaceBelt(L(T(3, 4), T(7, 4))));
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 20);
            Assert.False(TileAt(sim, T(7, 4)).OpenEnd, "a belt ending on the side of another should feed it");
        }

        [Fact]
        public void A_line_started_beside_a_belt_that_runs_past_takes_nothing_from_it()
        {
            var sim = G.Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(1, 3), T(8, 3)))).Ok);                     // runs past (5, 4) eastward, its end far away
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 4), T(5, 8)))).Ok);
            G.Run(sim, 20);
            Assert.Equal(2, TileAt(sim, T(5, 4)).FromSide);                                    // from behind (south of a northward line), not from the belt beside it
            Assert.False(TileAt(sim, T(4, 3)).OpenEnd);
            Assert.Equal(1, TileAt(sim, T(5, 3)).ToSide);                                      // the running belt goes on east
        }

        [Fact]
        public void A_turned_maker_lists_a_way_out_only_on_the_side_it_really_gives_on()
        {
            // His crystal kiln at rotation 180 ("Nothing is coming out of the kiln"): a belt drawn out of its south side showed as its way out
            // (the blue arrow) while it gives only north. A sawmill gives south at 0, north at 180.
            var sim = G.Rich(rules: World.RulesOnePort - 1);   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            var at = G.Foot(6, 6, 3);
            var placed = sim.Apply(new PlaceBuilding("sawmill", at, 180));
            Assert.True(placed.Ok, placed.Reason);
            G.Run(sim, 20 * 6);
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 4), T(6, 1)))).Ok);                       // below it, drawn away from it
            G.Run(sim, 2);
            var links = sim.BuildingLinks(placed.Id).ToList();
            Assert.DoesNotContain(links, l => l.Out && l.Side == 2);                             // south: no way out there
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 8), T(6, 11)))).Ok);                      // above it, the side it gives on
            G.Run(sim, 2);
            Assert.Contains(sim.BuildingLinks(placed.Id).ToList(), l => l.Out && l.Side == 0);
        }

        [Fact]
        public void A_line_drawn_by_hand_over_a_belt_replaces_it_and_one_ending_on_a_tree_is_laid_up_to_it()
        {
            var sim = G.Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(1, 3), T(8, 3)))).Ok);
            G.Run(sim, 20);
            Assert.Equal("belt_crossing", sim.Check(new PlaceBelt(L(T(4, 3), T(4, 8)))).Reason);  // a scripted line (no drag fields): the old rule
            var over = sim.Apply(new PlaceBelt(L(T(4, 3), T(4, 8))) { PressedOn = 0, ReleasedOn = 0 });   // drawn by hand: starts mid-belt and goes north
            Assert.True(over.Ok, over.Reason);
            G.Run(sim, 20);
            Assert.Equal(0, TileAt(sim, T(4, 3)).ToSide);                                       // the tile it started on now runs north

            // His red line: a tree on the last tile refused the whole drag. Now each tile answers and the line is laid up to the tree.
            var map = G.Map();
            var tree = map.Nodes.Find(n => n.Kind == "woods");
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            tree.Pos = T(6, 6);
            map.Nodes.Add(tree);
            var sim2 = G.Rich(map: map);
            var check = sim2.Check(new PlaceBelt(L(T(6, 1), T(6, 6))) { PressedOn = 0, ReleasedOn = 0 });
            Assert.True(check.Ok, check.Reason);
            Assert.Equal(6, check.LineTiles.Count);
            int first = check.LineTiles.ToList().FindIndex(t => t.Status == "forest");            // the tree holds the tile its trunk stands on, and maybe the one before
            Assert.True(first >= 2, $"statuses {string.Join(",", check.LineTiles.Select(t => t.Status))}");
            Assert.All(check.LineTiles.Take(first), t => Assert.Equal("new", t.Status));
            Assert.Equal("forest", check.LineTiles[5].Status);
            var before = check.LineTiles[first - 1].Pos;
            Assert.True(check.LaidUpTo.HasValue && Vec2.DistSq(check.LaidUpTo.Value, before) < 0.01f);
            Assert.True(sim2.Apply(new PlaceBelt(L(T(6, 1), T(6, 6))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            Assert.Equal(-1, sim2.World.TileOut(sim2.World.Grid.CellOf(T(6, 6))));
            Assert.True(sim2.World.TileOut(sim2.World.Grid.CellOf(before)) >= 0);
        }

        [Fact]
        public void A_refused_line_names_each_tile_new_up_to_the_tree_that_refuses_it()
        {
            var map = G.Map();
            var tree = map.Nodes.Find(n => n.Kind == "woods");
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            tree.Pos = T(6, 6);
            map.Nodes.Add(tree);
            var sim = G.Rich(map: map);
            var check = sim.Check(new PlaceBelt(L(T(6, 1), T(6, 6))));
            Assert.Equal("forest", check.Reason);                                                // a scripted line (no drag fields) is refused whole
            Assert.Equal(6, check.LineTiles.Count);
            int first = check.LineTiles.ToList().FindIndex(t => t.Status == "forest");
            Assert.True(first >= 2, $"statuses {string.Join(",", check.LineTiles.Select(t => t.Status))}");
            Assert.All(check.LineTiles.Take(first), t => Assert.Equal("new", t.Status));
            Assert.Equal("forest", check.LineTiles[5].Status);
        }

        /// <summary>A rich game with a lumber camp on the first woods node that leaves room east and north, and the camp's position; null when none fits.</summary>
        static (Hollowtide.Game.Sim sim, Vec2 camp)? CampWithRoom()
        {
            var probe = G.Rich();
            for (int s = 0; s < probe.World.Nodes.High; s++)
            {
                if (!probe.World.Nodes.IsAlive(s) || probe.State.NodeKindName(probe.World.Nodes.items[s].Kind) != "woods") continue;
                var p = probe.World.Nodes.items[s].Pos;
                var at = new Vec2((float)System.Math.Round(p.x), (float)System.Math.Round(p.y));
                var sim = G.Rich();
                if (!sim.Apply(new PlaceBuilding("lumber_camp", at, 0)).Ok) continue;
                G.Run(sim, 20 * 6);
                var a = at + new Vec2(1.5f, 0.5f);                                               // the tile east of the camp
                var corner = a + new Vec2(3, 0);
                var end = corner + new Vec2(0, 3);
                var line = sim.Check(new PlaceBelt(L(a, corner, end)) { PressedOn = 0, ReleasedOn = 0 });
                var tower = sim.Check(new PlaceBuilding("arrow_tower", end + new Vec2(0.5f, 1.5f), 0));
                if (line.Ok && tower.Ok) return (sim, at);
            }
            return null;
        }

        [Fact]
        public void A_junction_on_any_tile_of_an_L_belt_corner_included_still_carries_the_wood_to_the_end()
        {
            // His stuck arrows, 13 Nov evening: a junction dropped on the corner of a belt; he fixed it by putting a plain bend back.
            var found = CampWithRoom();
            Assert.True(found.HasValue, "no camp with room on the map");
            for (int k = 0; k <= 6; k++)
            {
                var (sim, at) = CampWithRoom().Value;
                var a = at + new Vec2(1.5f, 0.5f);
                var corner = a + new Vec2(3, 0);
                var end = corner + new Vec2(0, 3);
                var tower = sim.Apply(new PlaceBuilding("arrow_tower", end + new Vec2(0.5f, 1.5f), 0));
                Assert.True(tower.Ok, tower.Reason);
                int campId = sim.World.BuildingIdAt(sim.World.Grid.CellOf(at + new Vec2(0.5f, 0.5f)));
                Assert.True(sim.Apply(new PlaceBelt(L(a, corner, end)) { PressedOn = campId, ReleasedOn = tower.Id }).Ok);   // drawn out of the camp
                G.Run(sim, 20 * 6);
                var tile = k <= 3 ? a + new Vec2(k, 0) : corner + new Vec2(0, k - 3);           // k = 3 is the corner
                var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, tile, 0));
                Assert.True(j.Ok, $"junction on tile {k} at {tile}: {j.Reason}");
                G.Run(sim, 20 * 60);
                sim.World.Buildings.TryResolve(tower.Id, out int ts);
                var tb = sim.World.Buildings.Items[ts];
                int held = tb.StockTotal + (tb.Shots == null ? 0 : tb.Shots.Sum());
                string links = string.Join(" ", sim.BuildingLinks(j.Id).Select(l => $"{(l.Out ? "out" : "in")}{"NESW"[l.Side]}:{l.OtherKind}"));
                string tiles = string.Join(" ", sim.State.BeltTiles.Where(t => Vec2.Dist(t.Pos, tile) < 2.6f).Select(t => $"({t.Pos.x},{t.Pos.y}){t.FromSide}>{t.ToSide}{(t.OpenEnd ? " open" : "")}"));
                sim.World.Buildings.TryResolve(j.Id, out int jsl);
                Assert.True(held > 0, $"junction on tile {k} ({(k == 3 ? "the corner" : "straight")}) at {tile}: the tower got nothing; junction rot {sim.World.Buildings.Items[jsl].Rotation} stock {sim.World.Buildings.Items[jsl].StockTotal} links {links}; tiles {tiles}");
            }
        }

        [Fact]
        public void Junctions_on_the_corner_and_every_tile_after_it_still_pass_the_wood_down_the_chain()
        {
            // His stuck arrows (22:23 game): a column of junctions, the top one dropped on the belt's bend; nothing passed down the column.
            var (sim, at) = CampWithRoom().Value;
            var a = at + new Vec2(1.5f, 0.5f);
            var corner = a + new Vec2(3, 0);
            var end = corner + new Vec2(0, 3);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", end + new Vec2(0.5f, 1.5f), 0));
            Assert.True(tower.Ok, tower.Reason);
            int campId = sim.World.BuildingIdAt(sim.World.Grid.CellOf(at + new Vec2(0.5f, 0.5f)));
            Assert.True(sim.Apply(new PlaceBelt(L(a, corner, end)) { PressedOn = campId, ReleasedOn = tower.Id }).Ok);
            G.Run(sim, 20 * 6);
            for (int k = 0; k <= 3; k++)
            {
                var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, corner + new Vec2(0, k), 0));
                Assert.True(j.Ok, $"junction {k}: {j.Reason}");
                G.Run(sim, 20);
            }
            G.Run(sim, 20 * 60);
            sim.World.Buildings.TryResolve(tower.Id, out int ts);
            var tb = sim.World.Buildings.Items[ts];
            Assert.True(tb.StockTotal + (tb.Shots == null ? 0 : tb.Shots.Sum()) > 0, "the tower at the end of the junction chain got nothing");
        }

        [Fact]
        public void A_camp_pressed_on_and_released_on_the_first_tile_of_a_belt_behind_it_feeds_it()
        {
            // His two camps (23:09 game): the belt was drawn from open ground beside them; joining the one behind its first tile was refused no_output.
            var (sim, at) = CampWithRoom().Value;
            var a = at + new Vec2(1.5f, 0.5f);
            Assert.True(sim.Apply(new PlaceBelt(L(a, a + new Vec2(4, 0))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(sim, 2);
            int campId = sim.World.BuildingIdAt(sim.World.Grid.CellOf(at + new Vec2(0.5f, 0.5f)));
            Assert.DoesNotContain(sim.BuildingLinks(campId).ToList(), l => l.Out);                  // drawn beside it: not fed
            var join = sim.Apply(new PlaceBelt(L(a - new Vec2(1, 0), a)) { PressedOn = campId, ReleasedOn = 0 });
            Assert.True(join.Ok, join.Reason);
            G.Run(sim, 2);
            Assert.Contains(sim.BuildingLinks(campId).ToList(), l => l.Out);
        }

        [Fact]
        public void A_loose_belt_end_joins_a_junction_placed_beside_it_and_a_linked_end_or_a_passing_belt_does_not()
        {
            var sim = G.Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 4), T(5, 4)))).Ok);                       // its end (5, 4) gives nowhere
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 8), T(10, 8)))).Ok);                      // runs past (6, 8)
            G.Run(sim, 2);
            Assert.True(sim.Apply(new PlaceBuilding(CommandLog.Junction, T(5, 5), 0) { ByPlayer = true }).Ok);         // north of the loose end
            Assert.True(sim.Apply(new PlaceBuilding(CommandLog.Junction, T(6, 9), 0) { ByPlayer = true }).Ok);         // north of the passing belt
            G.Run(sim, 2);
            Assert.Equal(0, TileAt(sim, T(5, 4)).ToSide);                                          // the loose end turned north into the junction
            Assert.Equal(1, TileAt(sim, T(6, 8)).ToSide);                                          // the passing belt still runs east
            Assert.False(TileAt(sim, T(5, 4)).OpenEnd);
        }

        [Fact]
        public void A_belt_drawn_by_hand_ending_beside_a_junction_joins_it()
        {
            var sim = G.Rich();
            Assert.True(sim.Apply(new PlaceBuilding(CommandLog.Junction, T(6, 5), 0)).Ok);
            G.Run(sim, 20);
            var r = sim.Apply(new PlaceBelt(L(T(2, 4), T(6, 4))) { PressedOn = 0, ReleasedOn = 0 });   // ends below the junction
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            Assert.Equal(0, TileAt(sim, T(6, 4)).ToSide);
            Assert.False(TileAt(sim, T(6, 4)).OpenEnd);
        }

        [Fact]
        public void A_two_tile_line_from_a_maker_onto_the_flank_of_a_belt_joins_it()
        {
            // His mason, 13 Nov evening (refused bad_shape three times): pressed on it, released on the belt running past its front.
            var sim = G.Rich();
            var saw = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0));             // gives south, its front tile (6, 5)
            Assert.True(saw.Ok, saw.Reason);
            G.Run(sim, 20 * 6);
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 4), T(10, 4)))).Ok);                     // runs east just below it
            G.Run(sim, 2);
            Assert.DoesNotContain(sim.BuildingLinks(saw.Id).ToList(), l => l.Out);            // a belt running past is not fed
            var join = sim.Apply(new PlaceBelt(L(T(6, 5), T(6, 4))) { PressedOn = saw.Id, ReleasedOn = 0 });
            Assert.True(join.Ok, join.Reason);
            G.Run(sim, 2);
            Assert.Contains(sim.BuildingLinks(saw.Id).ToList(), l => l.Out && l.Side == 2);
        }

        [Fact]
        public void A_line_pressed_on_open_ground_beside_a_camp_takes_nothing_from_it_and_one_pressed_on_the_camp_does()
        {
            var sim = G.Rich();
            int camp = 0;
            for (int s = 0; s < sim.World.Nodes.High && camp == 0; s++)
            {
                if (!sim.World.Nodes.IsAlive(s) || sim.State.NodeKindName(sim.World.Nodes.items[s].Kind) != "woods") continue;
                var p = sim.World.Nodes.items[s].Pos;
                var r = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2((float)System.Math.Round(p.x), (float)System.Math.Round(p.y)), 0));
                if (r.Ok) camp = r.Id;
            }
            Assert.NotEqual(0, camp);
            G.Run(sim, 20 * 6);
            sim.World.Buildings.TryResolve(camp, out int cs);
            var c = sim.World.Buildings.Items[cs].Pos;
            // A line from the tile east of the camp, drawn east, pressed on open ground: the camp behind it gives it nothing.
            var start = c + new Vec2(1.5f, 0.5f);
            var open = sim.Apply(new PlaceBelt(L(start, start + new Vec2(4, 0))) { PressedOn = 0, ReleasedOn = 0 });
            Assert.True(open.Ok, open.Reason);
            G.Run(sim, 2);
            Assert.DoesNotContain(sim.BuildingLinks(camp).ToList(), l => l.Out);
            // The same drag pressed on the camp: it takes from it.
            var sim2 = G.Rich();
            int camp2 = sim2.Apply(new PlaceBuilding("lumber_camp", c, 0)).Id;
            G.Run(sim2, 20 * 6);
            var from = sim2.Apply(new PlaceBelt(L(start, start + new Vec2(4, 0))) { PressedOn = camp2, ReleasedOn = 0 });
            Assert.True(from.Ok, from.Reason);
            G.Run(sim2, 2);
            Assert.Contains(sim2.BuildingLinks(camp2).ToList(), l => l.Out);
        }

        [Fact]
        public void Route_out_reaches_a_free_tile_and_route_in_reaches_a_building()
        {
            var sim = G.Rich(rules: World.RulesOnePort - 1);   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            var saw = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0));             // gives south
            Assert.True(saw.Ok, saw.Reason);
            G.Run(sim, 20 * 6);
            var outR = sim.RouteOut(saw.Id, T(10, 1));
            Assert.True(outR.Ok, outR.Reason);
            Assert.True(sim.Apply(new PlaceBelt(outR.Points.ToList())).Ok);
            var inR = sim.RouteIn(T(2, 12), saw.Id);                                            // takes north, east or west (rules 78)
            Assert.True(inR.Ok, inR.Reason);
            Assert.True(sim.Apply(new PlaceBelt(inR.Points.ToList())).Ok);
            G.Run(sim, 2);
            var links = sim.BuildingLinks(saw.Id).ToList();
            Assert.Contains(links, l => l.Out && l.Side == 2);
            Assert.Contains(links, l => !l.Out && l.Side != 2);
        }

        [Fact]
        public void A_junction_goes_on_every_belt_tile_including_tiles_over_a_deposit()
        {
            var map = G.Map();
            var rock = map.Nodes.Find(n => n.Kind != "woods");
            Assert.NotNull(rock);
            rock.Pos = T(6, 4);
            map.Nodes.RemoveAll(n => n != rock && Vec2.Dist(n.Pos, T(6, 4)) < 8f);
            var sim = G.Rich(map: map);
            sim.World.Rules = World.RulesRockBelts - 1;   // 29 Nov: before rules 162 a belt could lie over a deposit; from 162 it cannot (RockBeltTests)
            var line = sim.Apply(new PlaceBelt(L(T(2, 4), T(10, 4))));
            Assert.True(line.Ok, line.Reason);
            G.Run(sim, 20);
            for (int x = 3; x <= 9; x += 2)
            {
                var j = sim.Check(new PlaceBuilding(CommandLog.Junction, T(x, 4), 0));
                Assert.True(j.Ok || j.Reason.StartsWith("not_enough"), $"junction at tile {x}, 4: {j.Reason}");
            }
        }

        [Fact]
        public void A_line_drawn_again_over_the_same_belt_is_accepted_and_lays_nothing()
        {
            // His belt lab, 14 Nov: the leg he had just drawn, drawn again, was refused bad_shape ("Lines run north, south, east or west only").
            var sim = G.Rich(map: G.Treeless());
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(4, 6), T(4, 3))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(sim, 2);
            int tiles = sim.State.BeltTiles.Count;
            Assert.Equal(6, tiles);
            var again = sim.Apply(new PlaceBelt(L(T(4, 5), T(4, 3))) { PressedOn = 0, ReleasedOn = 0 });
            Assert.True(again.Ok, again.Reason);
            var whole = sim.Apply(new PlaceBelt(L(T(2, 6), T(4, 6), T(4, 3))) { PressedOn = 0, ReleasedOn = 0 });
            Assert.True(whole.Ok, whole.Reason);
            G.Run(sim, 2);
            Assert.Equal(tiles, sim.State.BeltTiles.Count);
            Assert.Equal(2, TileAt(sim, T(4, 4)).ToSide);                                          // still south
            var longer = sim.Apply(new PlaceBelt(L(T(4, 5), T(4, 1))) { PressedOn = 0, ReleasedOn = 0 });   // over it and on: laid as before
            Assert.True(longer.Ok, longer.Reason);
            G.Run(sim, 2);
            Assert.Equal(tiles + 2, sim.State.BeltTiles.Count);
            Assert.Equal(Reasons.BadShape, sim.Check(new PlaceBelt(L(T(8, 8), T(10, 10))) { PressedOn = 0, ReleasedOn = 0 }).Reason);   // a slant is still refused
        }

        [Fact]
        public void Holding_remove_on_a_belt_takes_its_whole_line_up_to_the_router_and_nothing_else()
        {
            // 14 Nov, Yassine removed 22 belt tiles one by one: the remove tool held on a belt takes the whole line, a click still one tile.
            var sim = G.Rich(map: G.Treeless());
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 4), T(10, 4))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 7), T(10, 7))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // another line beside it
            G.Run(sim, 2);
            var router = sim.Apply(new PlaceBuilding(CommandLog.Junction, T(6, 4), 0));
            Assert.True(router.Ok, router.Reason);
            G.Run(sim, 20 * 3);
            var joiner = sim.Apply(new PlaceBelt(L(T(4, 1), T(4, 4))) { PressedOn = 0, ReleasedOn = PieceId(sim, T(4, 4)) });   // a line joining on its side
            Assert.True(joiner.Ok, joiner.Reason);
            G.Run(sim, 2);
            Assert.NotEqual(0, sim.World.FlankInputs(sim.World.Grid.CellOf(T(4, 4))));
            int tiles = sim.State.BeltTiles.Count;
            int pressed = PieceId(sim, T(3, 4));
            Assert.True(sim.Apply(new Remove(pressed)).Ok);                                      // a click: one tile
            G.Run(sim, 2);
            Assert.Equal(tiles - 1, sim.State.BeltTiles.Count);
            var held = sim.Apply(new RemoveBeltRun(PieceId(sim, T(4, 4))));
            Assert.True(held.Ok, held.Reason);
            G.Run(sim, 2);
            Assert.DoesNotContain(sim.State.BeltTiles, t => t.Pos.y == T(4, 4).y && t.Pos.x > T(3, 4).x && t.Pos.x < T(6, 4).x);   // (4,4) and (5,4) went
            Assert.Contains(sim.State.BeltTiles, t => Vec2.DistSq(t.Pos, T(2, 4)) < 0.01f);                 // past the gap: another line now
            Assert.True(sim.World.Buildings.TryResolve(router.Id, out _));                                // the router stays
            Assert.Contains(sim.State.BeltTiles, t => Vec2.DistSq(t.Pos, T(8, 4)) < 0.01f);                 // and the belt beyond it
            Assert.Equal(9, sim.State.BeltTiles.Count(t => t.Pos.y == T(4, 7).y));                          // the line beside: all 9 tiles
            Assert.Equal(3, sim.State.BeltTiles.Count(t => t.Pos.x == T(4, 1).x && t.Pos.y < T(4, 4).y));   // the side joiner: all 3 tiles
        }

        /// <summary>A sawmill (gives south; its front row is y 6, the tile in front (6, 5)) the player put down or a bot did.</summary>
        static (Hollowtide.Game.Sim sim, int saw) Saw(bool byPlayer, int rules = World.RulesNow)
        {
            var sim = G.Rich(map: G.Treeless());
            sim.World.Rules = rules;
            var saw = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0) { ByPlayer = byPlayer ? true : (bool?)null });
            Assert.True(saw.Ok, saw.Reason);
            G.Run(sim, 20 * 6);
            return (sim, saw.Id);
        }

        [Fact]
        public void A_belt_drawn_away_from_a_maker_the_player_placed_is_fed_by_it()
        {
            // 14 Nov, Yassine: "M ----" flows. Drawn from the open tile in front of it (PressedOn 0), running straight away.
            var (sim, saw) = Saw(byPlayer: true);
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 5), T(6, 1))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(sim, 2);
            Assert.Contains(sim.BuildingLinks(saw).ToList(), l => l.Out && l.Side == 2);
        }

        [Fact]
        public void A_belt_passing_across_a_maker_s_front_is_not_fed_until_dragged_onto_and_then_it_joins()
        {
            // 14 Nov, Yassine: "M |" does not connect by itself; the drag from M onto it joins (drawn as a curve into the belt: BeltSideIn).
            var (sim, saw) = Saw(byPlayer: true); sim.World.Rules = World.RulesOnePort - 1;   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 5), T(10, 5))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // across its front, east
            G.Run(sim, 2);
            Assert.DoesNotContain(sim.BuildingLinks(saw).ToList(), l => l.Out);
            var join = sim.Apply(new PlaceBelt(L(T(6, 6), T(6, 5))) { PressedOn = saw, ReleasedOn = 0 });
            Assert.True(join.Ok, join.Reason);
            G.Run(sim, 2);
            Assert.Contains(sim.BuildingLinks(saw).ToList(), l => l.Out && l.Side == 2);
            Assert.Equal(1, TileAt(sim, T(6, 5)).ToSide);                                          // the belt still runs east
            Assert.NotEqual(0, sim.World.FlankInputs(sim.World.Grid.CellOf(T(6, 5))) & (1 << 0)); // world draws the join coming in from the north
        }

        /// <summary>
        /// 14 Nov, Yassine's lumber camp (run 2026-11-14-135512, tick 1572): a line from the maker, one tile out, one tile west, let go on open ground
        /// beside the first tile of a line running south (its way in faces that tile). Under rules 7 it runs on into that line, which keeps its way in
        /// and out. The same drag carried on onto the line's tile (as ui sends it now) joins the same way.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_line_from_a_maker_let_go_beside_a_belt_s_way_in_runs_on_into_it(bool ontoTheBelt)
        {
            var (sim, saw) = Saw(byPlayer: true); sim.World.Rules = World.RulesOnePort - 1;   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 4), T(5, 1))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // the line already there, south
            G.Run(sim, 2);
            var head = TileAt(sim, T(5, 4));
            var drag = ontoTheBelt ? L(T(6, 6), T(6, 5), T(5, 5), T(5, 4)) : L(T(6, 6), T(6, 5), T(5, 5));
            var r = sim.Apply(new PlaceBelt(drag) { PressedOn = saw, ReleasedOn = 0 });
            Assert.True(r.Ok, r.Reason);
            G.Run(sim, 2);
            Assert.Equal(2, TileAt(sim, T(5, 5)).ToSide);                                          // the stub's last tile turns south into the line
            Assert.False(TileAt(sim, T(5, 5)).OpenEnd);
            Assert.Equal(head.ToSide, TileAt(sim, T(5, 4)).ToSide);                                // the line it joined keeps its way out...
            Assert.Equal(head.FromSide, TileAt(sim, T(5, 4)).FromSide);                            // ...and its way in
            Assert.Contains(sim.BuildingLinks(saw).ToList(), l => l.Out && l.Side == 2);
        }

        [Fact]
        public void Under_rules_6_the_line_let_go_beside_a_belt_stays_a_stub()
        {
            var (sim, saw) = Saw(byPlayer: true, rules: World.RulesRunOnIntoBelt - 1);
            Assert.True(sim.Apply(new PlaceBelt(L(T(5, 4), T(5, 1))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(sim, 2);
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 6), T(6, 5), T(5, 5))) { PressedOn = saw, ReleasedOn = 0 }).Ok);
            G.Run(sim, 2);
            Assert.Equal(3, TileAt(sim, T(5, 5)).ToSide);                                          // west, an open end, as his game did
            Assert.True(TileAt(sim, T(5, 5)).OpenEnd);
        }

        /// <summary>
        /// 15 Nov, Yassine (HisBuilds 28, run 2026-11-15-140939, tick 13180, shot 14-20-58): "when a belt is passing near the output of a mine or
        /// building, and it is not connected to it, it is considered it and it outputs there. That's not what we want." His line from the unloader came
        /// along the sawmill's side and turned away from it on the tile in front of its output; the 14 Nov "M ----" rule fed that tile. From rules 13 a
        /// tile is fed that way only when its way in faces the building (the line begins there); a line that arrives from elsewhere and turns is passing.
        /// </summary>
        [Theory]
        [InlineData(World.RulesGroups, true)]
        [InlineData(World.RulesNow, false)]
        public void A_line_that_passes_and_turns_away_in_front_of_a_maker_is_not_fed_by_it(int rules, bool fed)
        {
            var (sim, saw) = Saw(byPlayer: true, rules: rules);
            Assert.True(sim.Apply(new PlaceBelt(L(T(3, 5), T(6, 5), T(6, 1))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // east under it, then south away
            G.Run(sim, 2);
            Assert.Equal(fed, sim.BuildingLinks(saw).Any(l => l.Out));
            // The mirror: a line passing the side it takes on, turning away there, does not feed it either.
            Assert.True(sim.Apply(new PlaceBelt(L(T(3, 9), T(7, 9), T(7, 12))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(sim, 2);
            Assert.DoesNotContain(sim.BuildingLinks(saw).ToList(), l => !l.Out);
        }

        [Fact]
        public void The_line_drawn_away_from_a_maker_from_open_ground_is_still_fed_and_one_drawn_from_it_that_turns_too()
        {
            var (sim, saw) = Saw(byPlayer: true); sim.World.Rules = World.RulesOnePort - 1;   // FTT-406: the 3x3 sawmill taking on any tile of a side, before rules 150
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 5), T(6, 1))) { PressedOn = 0, ReleasedOn = 0 }).Ok);                 // "M ----"
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 6), T(8, 5), T(10, 5))) { PressedOn = saw, ReleasedOn = 0 }).Ok);     // from it, turning on its first tile
            G.Run(sim, 2);
            Assert.Equal(2, sim.BuildingLinks(saw).Count(l => l.Out));
        }

        [Fact]
        public void A_bot_s_maker_or_a_game_under_the_older_rules_is_not_fed_by_a_belt_drawn_away_from_it()
        {
            var (bot, botSaw) = Saw(byPlayer: false);
            Assert.True(bot.Apply(new PlaceBelt(L(T(6, 5), T(6, 1))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(bot, 2);
            Assert.DoesNotContain(bot.BuildingLinks(botSaw).ToList(), l => l.Out);
            var (old, oldSaw) = Saw(byPlayer: true, rules: World.RulesFeedBeside - 1);
            Assert.True(old.Apply(new PlaceBelt(L(T(6, 5), T(6, 1))) { PressedOn = 0, ReleasedOn = 0 }).Ok);
            G.Run(old, 2);
            Assert.DoesNotContain(old.BuildingLinks(oldSaw).ToList(), l => l.Out);
        }
    }
}
