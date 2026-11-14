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
        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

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
        public void A_junction_goes_on_every_belt_tile_including_tiles_over_a_deposit()
        {
            var map = G.Map();
            var rock = map.Nodes.Find(n => n.Kind != "woods");
            Assert.NotNull(rock);
            rock.Pos = T(6, 4);
            map.Nodes.RemoveAll(n => n != rock && Vec2.Dist(n.Pos, T(6, 4)) < 8f);
            var sim = G.Rich(map: map);
            var line = sim.Apply(new PlaceBelt(L(T(2, 4), T(10, 4))));
            Assert.True(line.Ok, line.Reason);
            G.Run(sim, 20);
            for (int x = 3; x <= 9; x += 2)
            {
                var j = sim.Check(new PlaceBuilding(CommandLog.Junction, T(x, 4), 0));
                Assert.True(j.Ok || j.Reason.StartsWith("not_enough"), $"junction at tile {x}, 4: {j.Reason}");
            }
        }
    }
}
