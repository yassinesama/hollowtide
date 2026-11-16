using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // His 13:27 game (9 Nov): "I built the whole belt to the base, then I add the fork in front of lumber jack 2 and it breaks how it was."
    // Dropping a junction on a tile of a running belt keeps the line flowing as before, on a straight tile, on a corner, two in a row.
    public class JunctionDropTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public JunctionDropTests() => Fixtures.UsePlanks();

        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Rich()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            return G.Rich(5, map: map);
        }

        static int Piece(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++) if (w.BeltPieces.IsAlive(p) && !w.BeltPieces.Items[p].Bridge && w.Grid.CellOf(w.BeltPieces.Items[p].Pos) == w.Grid.CellOf(at)) return p;
            return -1;
        }

        /// <summary>Feeds the first tile an item a second for the seconds; how many items ever reached the last tile's piece.</summary>
        static int Reached(Hollowtide.Game.Sim sim, Vec2 first, Vec2 last, float seconds)
        {
            var w = sim.World;
            int a = Piece(sim, first), b = Piece(sim, last), seen = 0, before = 0;
            Assert.True(a >= 0 && b >= 0);
            int wood = sim.State.ItemIndex("wood");
            for (int t = 0; t < seconds * 20; t++)
            {
                if (t % 20 == 0) w.AppendItem(a, wood, 0f);
                sim.Tick();
                int now = w.BeltPieces.Items[b].ItemCount;
                if (now > before) seen += now - before;
                before = now;
            }
            return seen;
        }

        [Theory]
        [InlineData("mid line", 6, 8, -1, -1)]
        [InlineData("on the corner", 8, 8, -1, -1)]
        [InlineData("just before the corner", 8, 7, -1, -1)]
        [InlineData("two in a row, before and on the corner", 8, 7, 8, 8)]
        public void A_junction_dropped_on_a_running_belt_keeps_it_flowing(string where, int x1, int y1, int x2, int y2)
        {
            var sim = Rich();
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 3), T(8, 8)))).Ok);                     // north up column 8
            Assert.True(sim.Apply(new PlaceBelt(L(T(8, 8), T(16, 8)))).Ok);                    // then east from the corner, as he drew it
            G.Run(sim, 20 * 2);
            var j = sim.Apply(new PlaceBuilding("belt_junction", T(x1, y1), 0));
            Assert.True(j.Ok, where + ": " + j);
            if (x2 >= 0) { var k = sim.Apply(new PlaceBuilding("belt_junction", T(x2, y2), 0)); Assert.True(k.Ok, where + ": " + k); }
            G.Run(sim, 20 * 2);
            Reached(sim, T(8, 3), T(16, 8), 20);
            int east = 0;
            for (int x = 10; x <= 16; x++) east += sim.World.BeltPieces.Items[Piece(sim, T(x, 8))].ItemCount;
            Assert.True(east >= 10, where + $": the line still carries east past the junction ({east} items on the east leg)");
        }

        [Fact]
        public void His_13_27_game_camp_two_still_reaches_the_base_after_both_junctions_and_the_sawmill()
        {
            // Mountain hold, his commands: camp 1 stands west of the corner, camp 2 below; junction before the corner, then on it, then a sawmill east.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, new SimOptions { MaxRing = 3, IgnoreFog = true });
            foreach (var item in new[] { "wood", "plank", "stone" }) sim.Apply(new DebugGive(item, 300));
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-17, -22), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-17, -28), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(new Vec2(-15.5f, -27.5f), new Vec2(-15.5f, -21.5f)))).Ok);
            Assert.True(sim.Apply(new PlaceBelt(L(new Vec2(-15.5f, -21.5f), new Vec2(-1.5f, -21.5f)))).Ok);
            G.Run(sim, 20 * 5);
            var w = sim.World;
            int corner = Piece(sim, new Vec2(-15.5f, -21.5f));
            Assert.Equal(2, w.BeltPieces.Items[corner].In);                                       // before: it takes from the south
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", new Vec2(-15.5f, -22.5f), 0)).Ok);
            G.Run(sim, 2);
            corner = Piece(sim, new Vec2(-15.5f, -21.5f));
            Assert.Equal(2, w.BeltPieces.Items[corner].In);                                       // after: still from the south (the junction), not camp 1 on its west
            G.Run(sim, 20 * 10);
            int Packed()
            {
                int n = 0;
                for (int y = -27; y <= -24; y++) { int p = Piece(sim, new Vec2(-15.5f, y + 0.5f)); if (p >= 0) n += w.BeltPieces.Items[p].ItemCount; }
                return n;
            }
            Assert.True(Packed() <= 5, $"camp 2's line is not packed ({Packed()} items on its four tiles)");
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", new Vec2(-15.5f, -21.5f), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("sawmill", new Vec2(-12.5f, -21.5f), 270)).Ok);
            G.Run(sim, 20 * 20);
            Assert.True(Packed() <= 5, $"still flowing after the corner junction and the sawmill ({Packed()} items)");
        }
    }
}
