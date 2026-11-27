#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // FTT-288 (his words, 26 Nov: "when creating a storehouse I can put it on top of a belt, but when editing (moving) it I cannot"): placing a
    // new building and moving one follow one placement rule. For every kind, every belt layout and every turn, a new one placed over the belt and
    // one moved there from open ground get the same answer; where it is yes, the move takes the belt tiles under it as placing does.
    // T(x, y) is the centre of tile (x, y), on open ground east of the fire; the belt runs on row 6, the spot is tile (7, 6).
    public class EditOverBeltTests
    {
        readonly ITestOutputHelper output;
        public EditOverBeltTests(ITestOutputHelper output) => this.output = output;

        static Vec2 T(int x, int y) => G.T(x, y);
        static readonly Vec2 Spot = T(7, 6), Park = T(7, 15);

        /// <summary>The belt on row 6: through the spot, ending in it, or starting from it.</summary>
        static readonly Vec2[][] Layouts =
        {
            new[] { T(2, 6), T(12, 6) },
            new[] { T(2, 6), T(7, 6) },
            new[] { T(7, 6), T(12, 6) },
        };

        static Hollowtide.Game.Sim Ground(Vec2[] belt)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            map.Nodes.Add(new MapNode { Name = "probe_wood", Kind = "woods", Pos = T(7, 11), Radius = 0.5f, Amount = 500 });   // in reach of the spot and the park, for the lumber camp
            var sim = G.Rich(5, map: map, rules: World.RulesOnNode - 1);   // FTT-371: the circle gatherer, before rules 146 (a camp over a belt has no tree under it; only the camp changes at 146)
            var laid = sim.Apply(new PlaceBelt(new List<Vec2>(belt)));
            Assert.True(laid.Ok, laid.ToString());
            G.Run(sim, 2);
            return sim;
        }

        static Vec2 At(Hollowtide.Game.Sim sim, string kind, Vec2 p) => sim.SnapBuilding(p, sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(kind)].Size);

        static int BeltsUnder(Hollowtide.Game.Sim sim, int id)
        {
            var w = sim.World;
            w.Buildings.TryResolve(id, out int s);
            var b = w.Buildings.Items[s];
            w.FootTiles(b.Kind, b.Pos, b.Rotation, out int x0, out int y0, out int x1, out int y1);
            int n = 0;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (w.TileOut(y * w.Grid.Width + x) >= 0) n++;
            return n;
        }

        [Theory]
        [InlineData("storehouse")]
        [InlineData("lumber_camp")]
        [InlineData("sawmill")]
        [InlineData("arrow_tower")]
        [InlineData("combiner")]
        [InlineData("belt_junction")]
        [InlineData("belt_filter")]
        [InlineData("belt_overflow")]
        public void Placing_new_and_moving_onto_a_belt_give_the_same_answer(string kind)
        {
            int yes = 0;
            foreach (var belt in Layouts)
            {
                var fresh = Ground(belt);
                var moved = Ground(belt);
                int id = Parked(moved, kind);
                for (int rot = 0; rot < 360; rot += 90)
                {
                    var place = fresh.Check(new PlaceBuilding(kind, At(fresh, kind, Spot), rot));
                    var move = moved.Check(new MoveBuilding(id, At(moved, kind, Spot), rot));
                    output.WriteLine($"{kind} belt {belt[0]}..{belt[1]} turned {rot}: place {place.Reason ?? "yes"} ({place.Replaced}), move {move.Reason ?? "yes"} ({move.Replaced})");
                    Assert.True(place.Ok == move.Ok && place.Reason == move.Reason, $"{kind} turned {rot}, belt {belt[0]}..{belt[1]}: place says {place.Reason ?? "yes"}, move says {move.Reason ?? "yes"}");
                    Assert.Equal(place.Replaced, move.Replaced);
                    if (move.Ok && yes++ == 0) MoveOver(kind, belt, rot);
                }
            }
            Assert.True(yes > 0, $"{kind}: some layout and turn takes it over the belt");
        }

        /// <summary>A building of this kind put on open ground at the park and built, so a move is not refused as busy. Its id.</summary>
        static int Parked(Hollowtide.Game.Sim sim, string kind)
        {
            var parked = sim.Apply(new PlaceBuilding(kind, At(sim, kind, Park), 0));
            Assert.True(parked.Ok, $"{kind} parked: {parked}");
            G.Run(sim, 20 * 120);
            return parked.Id;
        }

        /// <summary>The move applied, in a game of its own: it takes the belt tiles under it as placing does and pays them back; the rest stays.</summary>
        static void MoveOver(string kind, Vec2[] belt, int rot)
        {
            var sim = Ground(belt);
            int id = Parked(sim, kind);
            int piecesBefore = sim.World.BeltPieces.Count;
            var check = sim.Check(new MoveBuilding(id, At(sim, kind, Spot), rot));
            var done = sim.Apply(new MoveBuilding(id, At(sim, kind, Spot), rot));
            Assert.True(done.Ok, done.ToString());
            Assert.Equal(check.Replaced, done.Replaced);
            Assert.Equal(0, BeltsUnder(sim, id));
            Assert.True(sim.World.BeltPieces.Count < piecesBefore, "the tiles under it are gone");
            Assert.True(sim.World.BeltPieces.Count > 0, "the belt outside it stays");
        }
    }
}
