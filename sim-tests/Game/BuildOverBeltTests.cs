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
        public void A_building_never_sits_on_a_belt_the_ghost_says_belt_in_the_way()
        {
            // 9 Nov (his 09:27 game: a sawmill dropped on the stone belt cut it and starved the combiner): the belt stays, the building is refused.
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6))));
            Assert.True(belt.Ok, belt.ToString());
            G.Run(sim, 2);
            var before = Links(sim);
            var check = sim.Check(Sawmill(sim));
            Assert.False(check.Ok);
            Assert.Equal("belt_in_the_way", check.Reason);
            var r = sim.Apply(Sawmill(sim));
            Assert.Equal("belt_in_the_way", r.Reason);
            G.Run(sim, 2);
            Assert.Equal(before.OrderBy(kv => kv.Key), Links(sim).OrderBy(kv => kv.Key));       // every piece still there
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
        public void An_open_end_aimed_at_a_running_belts_side_is_no_longer_bad_shape_and_a_merge_there_joins_them()
        {
            // His 266 s drag exactly: the stone belt's cut end aimed north at the first tile of a belt fed from behind (the sawmill then);
            // one tile drag between them was bad_shape. Now it is taken and ends beside that belt (no side joins, 5 Nov): a merge on the tile joins.
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 3), T(8, 7)))).Ok);                     // the cut half, open end at T(8, 7) aimed north
            Assert.True(sim.Apply(new PlaceBelt(L(T(12, 8), T(4, 8)))).Ok);                    // the running belt, west along row 8, past its nose
            G.Run(sim, 20 * 2);
            var check = sim.Check(new PlaceBelt(L(T(8, 7), T(8, 8))));
            Assert.True(check.Ok, check.ToString());
            Assert.True(check.EndsBesideBelt, "the ghost says: drop a merge on the other belt");
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 7), T(8, 8)))).Ok);
            var merge = sim.Apply(new PlaceBuilding("belt_junction", T(8, 8), 0));
            Assert.True(merge.Ok, merge.ToString());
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
