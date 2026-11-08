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
        public void A_sawmill_dropped_on_a_belt_takes_its_place_and_links_as_if_laid_after()
        {
            var sim = Rich();
            var belt = sim.Apply(new PlaceBelt(L(T(2, 6), T(12, 6))));
            Assert.True(belt.Ok, belt.ToString());
            var check = sim.Check(Sawmill(sim));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(3, check.Replaced);                                                   // the ghost says how many it replaces
            int wood = sim.State.Pile.TryGetValue("wood", out int wv) ? wv : 0;
            Assert.NotNull(check.Refund);                                                       // and what comes back, before it is placed
            var r = sim.Apply(Sawmill(sim));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(3, r.Replaced);
            Assert.True(r.Refund != null && r.Refund.ContainsKey("wood"), "the pieces' wood comes back");
            Assert.Equal(check.Refund.OrderBy(kv => kv.Key), r.Refund.OrderBy(kv => kv.Key));         // Check said it right
            G.Run(sim, 2);
            var w = sim.World;
            for (int x = 6; x <= 8; x++) Assert.False(Links(sim).ContainsKey(w.Grid.CellOf(T(x, 6))), $"no belt left under the mill at tile {x}");

            // The same belts laid after the mill, in two pieces: every link must be the same.
            var reference = Rich();
            Assert.True(reference.Apply(Sawmill(reference)).Ok);
            Assert.True(reference.Apply(new PlaceBelt(L(T(2, 6), T(5, 6)))).Ok);
            Assert.True(reference.Apply(new PlaceBelt(L(T(9, 6), T(12, 6)))).Ok);
            G.Run(reference, 2);
            Assert.Equal(Links(reference).OrderBy(kv => kv.Key), Links(sim).OrderBy(kv => kv.Key));
            Assert.Equal("Building", Links(sim)[w.Grid.CellOf(T(5, 6))]);                     // the belt in feeds the mill
        }

        [Fact]
        public void Walls_and_trees_still_block_a_building_over_belts()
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
