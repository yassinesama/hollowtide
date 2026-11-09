using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 9 Nov, his 09:42 game: "when we have a curve in a belt, 90 degrees, all good, but if a junction is nearby it doesn't work anymore".
    // A belt east along row 6 from tile 3, turning north at tile 6 up to row 10. A junction standing beside it (not on it) must change nothing.
    public class JunctionBendTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);

        static Hollowtide.Game.Sim Bend(Vec2? junction)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { T(3, 6), T(6, 6), T(6, 10) })).Ok);
            if (junction != null)
            {
                var j = sim.Apply(new PlaceBuilding("belt_junction", junction.Value, 0));
                Assert.True(j.Ok, j.ToString());
            }
            G.Run(sim, 20 * 3);
            return sim;
        }

        static int Piece(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p) && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(at)) return p;
            return -1;
        }

        /// <summary>Puts 6 items on the first tile a second apart and waits 40 s: the items on the rising leg (tiles 6, 7 to 10), and on the whole line.</summary>
        static (int rise, int line) Through(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            int first = Piece(sim, T(3, 6));
            Assert.True(first >= 0);
            int wood = sim.State.ItemIndex("wood"), put = 0;
            for (int t = 0; t < 20 * 40; t++)
            {
                if (t % 20 == 0 && put < 6) { w.AppendItem(first, wood, 0f); put++; }
                sim.Tick();
            }
            int rise = 0, line = 0;
            for (int y = 7; y <= 10; y++) rise += w.BeltPieces.Items[Piece(sim, T(6, y))].ItemCount;
            for (int x = 3; x <= 6; x++) line += w.BeltPieces.Items[Piece(sim, T(x, 6))].ItemCount;
            return (rise, line + rise);
        }

        public static IEnumerable<object[]> Corners()
        {
            yield return new object[] { "none", -1, -1 };
            yield return new object[] { "outer east", 7, 6 };
            yield return new object[] { "outer south", 6, 5 };
            yield return new object[] { "inner", 5, 7 };
            yield return new object[] { "beside the leg", 4, 7 };
            yield return new object[] { "beside the rise", 7, 8 };
        }

        [Theory]
        [MemberData(nameof(Corners))]
        public void A_bend_flows_the_same_with_a_junction_beside_it(string where, int x, int y)
        {
            var sim = Bend(x < 0 ? (Vec2?)null : T(x, y));
            var bend = sim.World.BeltPieces.Items[Piece(sim, T(6, 6))];
            Assert.True(bend.In == 3 && bend.Out == 0, $"{where}: the bend takes from the west and gives north (in {bend.In}, out {bend.Out})");
            var (rise, line) = Through(sim);
            Assert.Equal(6, line);                                                                // none lost into the junction
            Assert.True(rise >= 6 - 2, $"{where}: {rise} of 6 got round the bend");             // they turned north and queue at the open end
        }
    }
}
