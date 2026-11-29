using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 29 Nov, rules 162 (his words: "I shouldn't be able to build anything and also belts on top of rocks"): a rock or ore holds its tiles
    // against belts and belt pieces too, as trees always did. T(x, y) is the centre of tile (x, y).
    public class RockBeltTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);

        /// <summary>Open ground with one stone rock on tile 4, 3 (no tree on the map).</summary>
        static Hollowtide.Game.Sim OneRock()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            var rock = map.Nodes.Find(n => n.Kind == "quarry");
            map.Nodes.RemoveAll(n => n.Kind == "quarry");
            rock.Pos = T(4, 3);
            map.Nodes.Add(rock);
            return G.Rich(map: map);
        }

        [Fact]
        public void A_rock_takes_no_belt_and_no_belt_piece()
        {
            var sim = OneRock();
            Assert.Equal(World.RockInTheWay, sim.Check(new PlaceBelt(new List<Vec2> { T(1, 3), T(7, 3) })).Reason);
            Assert.Equal(World.RockInTheWay, sim.Check(new PlaceBeltPiece(T(4, 3), 1)).Reason);
            Assert.True(sim.Check(new PlaceBelt(new List<Vec2> { T(1, 6), T(7, 6) })).Ok, "a belt beside the rock is fine");
        }
    }
}
