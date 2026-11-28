#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 28 Nov, FTT-422 (screens' guided wood game, seed 7: a lumber camp with two lines drawn out of it put every wood on one, none on the line to
    /// the sawmill, and the chapter stopped a plank short). From rules World.RulesHeldTurn a building whose things wait for their hand-over still
    /// gives down its ways in turn. The row is the frozen camp on its node, with the hand-over written here.
    /// </summary>
    public class SideBeltTakesTests
    {
        readonly ITestOutputHelper output;
        public SideBeltTakesTests(ITestOutputHelper o) { output = o; }

        const int Second = SimTime.TicksPerSecond;

        /// <summary>
        /// The wood that reached the end of each of the camp's two lines in a minute: one each drawn out of one of its sides. Each end takes whatever reaches it.
        /// </summary>
        static (int one, int other) Shares(float handover, int rules)
        {
            var sim = G.Rich(5, rules: rules, edit: c =>
            {
                var row = (JObject)c.Buildings["lumber_camp"]!;
                row["onNode"] = true; row.Remove("nodeReachTiles"); row.Remove("handoverSeconds");
                if (handover > 0) row["handoverSeconds"] = handover;
            });
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            var r = sim.Apply(new PlaceBuilding("lumber_camp", G.OnNode(sim, "lumber_camp", "woods", sim.State.Hearthfire.Pos), 0));
            Assert.True(r.Ok, r.ToString());
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(r.Id, out int b));
            w.Nodes.items[w.Buildings.items[b].NodeSlot].Remaining = 1e6f;   // trees enough for the whole run
            float ts = GameContent.TileSize;
            var pos = w.Buildings.items[b].Pos;
            int x0 = (int)System.Math.Floor(pos.x / ts) - 1, y0 = (int)System.Math.Floor(pos.y / ts) - 1;   // its 2 by 2 footprint's lower left tile
            // drawn out of the camp, as a drag from it does: the first two of its four sides with room for a line of four
            var lines = new[] { ((x0, y0 + 1), (x0, y0 + 5)), ((x0 + 1, y0), (x0 + 1, y0 - 4)), ((x0 + 1, y0 + 1), (x0 + 5, y0 + 1)), ((x0, y0), (x0 - 4, y0)) };
            var ends = new List<int>();
            foreach (var (from, to) in lines)
            {
                if (ends.Count == 2) break;
                var laid = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(from.Item1, from.Item2), G.T(to.Item1, to.Item2) }));
                if (laid.Ok) ends.Add(w.Grid.CellOf(G.T(to.Item1, to.Item2)));
            }
            Assert.Equal(2, ends.Count);
            G.Run(sim, 10 * Second);   // built, and the first wood made
            Assert.Equal(2, w.Buildings.items[b].OutWayCount);
            var got = new int[2];
            for (int t = 0; t < 60 * Second; t++)
            {
                sim.Tick();
                for (int i = 0; i < 2; i++)
                {
                    int last = w.BeltOn(ends[i]);
                    if (last >= 0 && w.BeltPieces.items[last].ItemCount > 0 && w.BeltItems.dist[w.BeltPieces.items[last].Head] >= w.BeltPieces.items[last].Length - 1e-3f) { w.DropFrontItem(last); got[i]++; }
                }
            }
            return (got[0], got[1]);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(1.2f)]
        public void A_camp_with_two_lines_out_feeds_both_in_turn(float handover)
        {
            var (one, other) = Shares(handover, World.RulesNow);
            output.WriteLine($"hand-over {handover} s: {one} wood down one line, {other} down the other in a minute");
            Assert.InRange(one + other, 55, 70);                                       // its row: one wood a second (plus the wood already on the lines)
            Assert.InRange(one, other - 2, other + 2);                                 // each line gets its turn
        }

        [Fact]
        public void Before_the_rules_a_held_thing_always_went_down_the_same_line()
        {
            var (one, other) = Shares(1.2f, World.RulesHeldTurn - 1);
            output.WriteLine($"rules {World.RulesHeldTurn - 1}: {one} wood down one line, {other} down the other in a minute");
            Assert.True(System.Math.Min(one, other) < 10, $"{one} and {other}");          // a few at the start, then all down one line
        }
    }
}
