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
    /// 27 Nov, FTT-421 (the bots measured a lumber camp at 27 wood a minute instead of 60): from rules 149 a thing a building holds during its
    /// hand-over counted in its output at once, so with outputCap 1 the camp waited for the hand-over before it started the next wood. The
    /// hand-over is only the picture of the thing moving out; from rules World.RulesHoldNotSlow a held thing no longer counts against the cap,
    /// and every gatherer keeps its row's pace whatever its handoverSeconds. The rows are the frozen camp and mine with the words written here.
    /// </summary>
    public class HoldNotSlowTests
    {
        readonly ITestOutputHelper output;
        public HoldNotSlowTests(ITestOutputHelper o) { output = o; }

        const int Second = SimTime.TicksPerSecond;

        static Hollowtide.Game.Sim New(string building, float handover, int rules) =>
            G.Rich(5, rules: rules, edit: c =>
            {
                var row = (JObject)c.Buildings[building]!;
                row["onNode"] = true; row.Remove("nodeReachTiles"); row.Remove("handoverSeconds");
                if (handover > 0) row["handoverSeconds"] = handover;
            });

        /// <summary>The building on the node of its kind nearest the fire, a free belt 4 tiles out from one of its sides, open at the end.</summary>
        static (int id, int endCell) Place(Hollowtide.Game.Sim sim, string building, string kind)
        {
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            var r = sim.Apply(new PlaceBuilding(building, G.OnNode(sim, building, kind, sim.State.Hearthfire.Pos), 0));
            Assert.True(r.Ok, r.ToString());
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(r.Id, out int b));
            w.Nodes.items[w.Buildings.items[b].NodeSlot].Remaining = 1e6f;   // trees enough for the whole run
            float ts = GameContent.TileSize;
            var pos = w.Buildings.items[b].Pos;
            int x0 = (int)System.Math.Floor(pos.x / ts) - 1, y0 = (int)System.Math.Floor(pos.y / ts) - 1;   // its 2 by 2 footprint's lower left tile
            foreach (var (from, to) in new[] { ((x0 + 2, y0), (x0 + 6, y0)), ((x0 - 1, y0), (x0 - 5, y0)), ((x0, y0 + 2), (x0, y0 + 6)), ((x0, y0 - 1), (x0, y0 - 5)) })
            {
                if (!sim.Apply(new PlaceBelt(new List<Vec2> { G.T(from.Item1, from.Item2), G.T(to.Item1, to.Item2) })).Ok) continue;
                G.Run(sim, 10 * Second);   // built, and the first item made
                return (r.Id, w.Grid.CellOf(G.T(to.Item1, to.Item2)));
            }
            throw new Xunit.Sdk.XunitException($"no free belt beside the {building}");
        }

        /// <summary>How many things the building made in the seconds, its belt's end taking whatever reaches it.</summary>
        static int Made(string building, string kind, float handover, int seconds, int rules = World.RulesNow)
        {
            var sim = New(building, handover, rules);
            var (id, end) = Place(sim, building, kind);
            var w = sim.World;
            int made = 0;
            for (int t = 0; t < seconds * Second; t++)
            {
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.ItemProduced && e.Id == id) made += (int)e.Amount;
                int last = w.BeltOn(end);
                if (w.BeltPieces.items[last].ItemCount > 0 && w.BeltItems.dist[w.BeltPieces.items[last].Head] >= w.BeltPieces.items[last].Length - 1e-3f) w.DropFrontItem(last);
            }
            return made;
        }

        [Theory]
        [InlineData("lumber_camp", "woods", 1.2f, 60)]
        [InlineData("mine", "quarry", 0.9f, 120)]
        public void A_hand_over_never_slows_a_gatherer(string building, string kind, float handover, int seconds)
        {
            int plain = Made(building, kind, 0f, seconds), held = Made(building, kind, handover, seconds);
            output.WriteLine($"{building} in {seconds} s: {plain} made with no hand-over, {held} with a {handover} s hand-over");
            Assert.InRange(held, plain - 1, plain + 1);
            if (building == "lumber_camp") Assert.InRange(plain, 57, 61);                 // its row: one wood a second
        }

        [Fact]
        public void Before_the_rules_a_held_thing_still_counted_against_the_cap()
        {
            int plain = Made("lumber_camp", "woods", 0f, 60, World.RulesHoldNotSlow - 1), held = Made("lumber_camp", "woods", 1.2f, 60, World.RulesHoldNotSlow - 1);
            output.WriteLine($"rules {World.RulesHoldNotSlow - 1}: {plain} plain, {held} held");
            Assert.True(held < plain - 10);
        }
    }
}
