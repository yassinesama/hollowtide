using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov, "A building placed over belts takes their place". T(x, y) is the centre of tile (x, y), on open ground east of the fire.
    // A sawmill (3 by 3) on tiles 6 to 8 by 5 to 7, centred on T(7, 6); the belt runs along row 6 from tile 2 to tile 12, through it.
    public class BuildOverBeltTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public BuildOverBeltTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);
        static readonly Vec2 Mill = T(7, 6);

        static Hollowtide.Game.Sim Rich()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(5, map: map);
        }

        static PlaceBuilding Sawmill(Hollowtide.Game.Sim sim) =>
            new PlaceBuilding("sawmill", sim.SnapBuilding(Mill, sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")].Size), 270); // turned: in from the west, out to the east (DESIGN.md, 8 Nov)

        /// <summary>Every belt piece by its tile, with where it leads: "building", "piece" or "none".</summary>
        static Dictionary<int, string> Links(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            var map = new Dictionary<int, string>();
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p))
                {
                    var q = w.BeltPieces.Items[p];
                    map[w.Grid.CellOf(q.Pos)] = q.NextType.ToString();
                }
            return map;
        }

        [Fact]
        public void A_sawmill_dropped_on_a_line_along_its_axis_splices_in()
        {
            // Yassine, 9 Nov 11:00: the sawmill on the camp to core line. Turned 270 it takes on the west and gives on the east, so the line passes in and out.
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6)))).Ok);
            G.Run(sim, 2);
            var check = sim.Check(Sawmill(sim));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(3, check.Replaced);
            Assert.Null(check.Warning);
            var r = sim.Apply(Sawmill(sim));
            Assert.True(r.Ok, r.ToString());
            Assert.True(r.Refund != null && r.Refund.ContainsKey("wood"), "the pieces under it are refunded");
            G.Run(sim, 20 * 6);
            Assert.Equal("Building", Links(sim)[sim.World.Grid.CellOf(T(5, 6))]);              // the line upstream feeds the mill
            int first = -1, last = -1;
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p))
                {
                    if (w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(T(2, 6))) first = p;
                    if (w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(T(12, 6))) last = p;
                }
            int wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            bool planks = false;
            for (int t = 0; t < 20 * 40 && !planks; t++)
            {
                if (t % 20 == 0) w.AppendItem(first, wood, 0f);
                sim.Tick();
                for (int it = w.BeltPieces.Items[last].Head; it != -1; it = w.BeltItems.next[it]) if (w.BeltItems.item[it] == plank) planks = true;
            }
            Assert.True(planks, "planks come out on the line downstream");
        }

        [Fact]
        public void A_belt_crossing_a_maker_sideways_refuses_naming_it()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6)))).Ok);
            G.Run(sim, 2);
            var kind = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")];
            var across = sim.Check(new PlaceBuilding("sawmill", sim.SnapBuilding(Mill, kind.Size), 0));   // in on the north, out on the south: the belt runs east
            Assert.False(across.Ok);
            Assert.Equal("belt_crosses_sawmill", across.Reason);
        }

        [Fact]
        public void A_tower_takes_a_line_that_ends_in_it_and_refuses_one_that_would_pass_through()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6)))).Ok);
            G.Run(sim, 2);
            var through = sim.Check(new PlaceBuilding("arrow_tower", G.Foot(6, 5, 2), 0));
            Assert.Equal("belt_crosses_arrow_tower", through.Reason);
            var ends = Rich();
            Assert.True(ends.Apply(new PlaceBelt(L(T(2, 6), T(7, 6)))).Ok);                    // the line ends on the tower's tile
            G.Run(ends, 2);
            var r = ends.Apply(new PlaceBuilding("arrow_tower", G.Foot(6, 5, 2), 0));
            Assert.True(r.Ok, r.ToString());
        }

        [Fact]
        public void A_splice_onto_a_line_carrying_what_it_does_not_take_warns()
        {
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6))));
            Assert.True(belt.Ok);
            G.Run(sim, 2);
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p) && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(T(7, 6))) w.AppendItem(p, sim.State.ItemIndex("stone"), 0f);
            var check = sim.Check(Sawmill(sim));
            Assert.True(check.Ok, check.ToString());
            int onLine = 0; for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p)) onLine += w.BeltPieces.Items[p].ItemCount;
            Assert.True("belt_item_not_taken_stone" == check.Warning, $"warning {check.Warning}, replaced {check.Replaced}, items on the line {onLine}"); // "this belt carries stone, the sawmill takes wood"
        }

        /// <summary>Items put on the belt piece at the first tile: how many ever reach the piece at the last tile within the seconds.</summary>
        static bool Reaches(Hollowtide.Game.Sim sim, Vec2 from, Vec2 to, float seconds)
        {
            var w = sim.World;
            int a = -1, b = -1;
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p))
                {
                    if (w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(from)) a = p;
                    if (w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(to)) b = p;
                }
            Assert.True(a >= 0 && b >= 0, "both ends are belt");
            int wood = sim.State.ItemIndex("wood");
            for (int t = 0; t < seconds * 20; t++)
            {
                if (t % 20 == 0) w.AppendItem(a, wood, 0f);
                sim.Tick();
                if (w.BeltPieces.Items[b].ItemCount > 0) return true;
            }
            return false;
        }

        static void Cut(Hollowtide.Game.Sim sim, params Vec2[] tiles)
        {
            var w = sim.World;
            foreach (var at in tiles)
                for (int p = 0; p < w.BeltPieces.High; p++)
                    if (w.BeltPieces.IsAlive(p) && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(at))
                        Assert.True(sim.Apply(new Remove(w.BeltPieces.IdOf(p))).Ok);
            G.Run(sim, 2);
        }

        [Fact]
        public void A_cut_belt_is_redrawn_round_a_building_and_rejoined()
        {
            var sim = Rich();
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6)))).Ok);
            Cut(sim, T(6, 6), T(7, 6), T(8, 6));                                                // the player takes the belt down first
            var mill = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(Mill, sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")].Size), 0));
            Assert.True(mill.Ok, mill.ToString());                                              // in on the north, out on the south: the cut ends stay open
            G.Run(sim, 20 * 5);
            var round = sim.Apply(new PlaceBelt(L(T(5, 6), T(5, 9), T(9, 9), T(9, 6))));          // from the upstream open end, over the mill, onto the other half
            Assert.True(round.Ok, round.ToString());
            G.Run(sim, 20);
            Assert.True(Reaches(sim, T(2, 6), T(12, 6), 30), "items go round the mill to the far end");
        }

        [Fact]
        public void An_open_end_dragged_onto_the_belt_right_after_it_rejoins_with_no_new_tile()
        {
            // His 266 s drag: the upstream half's open end at one tile, the other half starting on the next, one tile drag between them.
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6)))).Ok);
            Cut(sim, T(7, 6));
            Assert.True(sim.Apply(new PlaceBelt(L(T(6, 6), T(6, 8), T(8, 8)))).Ok);             // a detour that ends open beside the far half
            Cut(sim, T(6, 7), T(6, 8), T(7, 8), T(8, 8));                                       // taken back: T(6, 6) is an open end again, aimed north
            var join = sim.Check(new PlaceBelt(L(T(6, 6), T(7, 6))));
            Assert.True(join.Ok, join.ToString());
            var apply = sim.Apply(new PlaceBelt(L(T(6, 6), T(7, 6))));
            Assert.True(apply.Ok, apply.ToString());
            G.Run(sim, 20);
            Assert.True(Reaches(sim, T(2, 6), T(12, 6), 30), "rejoined");
        }

        [Fact]
        public void An_open_end_aimed_at_a_running_belts_side_joins_it_by_itself()
        {
            // His 266 s case: the cut half's open end aimed at the side of a belt fed from behind. Since side joins work (9 Nov) it joins with no drag.
            var sim = Rich();
            if (sim is Hollowtide.Game.Sim __s) __s.World.Rules = World.RulesMoons;   // side joins between lines: rules 17 and before (16 Nov, rules 18 has none)
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 3), T(8, 7)))).Ok);                     // the cut half, open end at T(8, 7) aimed north
            Assert.True(sim.Apply(new PlaceBelt(L(T(12, 8), T(4, 8)))).Ok);                    // the running belt, west along row 8, past its nose
            G.Run(sim, 20 * 3);
            Assert.True(Reaches(sim, T(8, 3), T(4, 8), 30), "the cut half's items reach the far end");
        }

        [Fact]
        public void A_wall_keeps_its_own_reason_before_the_belt()
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6)))).Ok);
            Assert.True(sim.Apply(new PlaceWall(new Vec2(7, 4), new Vec2(7, 9), "palisade")).Ok);
            var r = sim.Check(Sawmill(sim));
            Assert.False(r.Ok);
            Assert.Equal("blocked", r.Reason);
        }

        [Fact]
        public void A_building_on_open_ground_replaces_nothing()
        {
            var sim = Rich();
            var r = sim.Apply(Sawmill(sim));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(0, r.Replaced);
            Assert.Null(r.Refund);
        }
    }
}
