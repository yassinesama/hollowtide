using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov, rules 26 (Yassine: "Priority junction can replace junction or vice versa, no need to remove and then add"): an overflow junction
    /// put on a junction swaps it in place, and back: the same piece, its lines still joined, wood still going through, the price difference
    /// settled. Under 25 it was refused.
    /// </summary>
    public class SwapPieceTests
    {
        [Theory]
        [InlineData(World.RulesWalkToBuild, false)]
        [InlineData(World.RulesNow, true)]
        public void A_junction_kind_put_on_another_swaps_it_in_place_and_the_line_keeps_flowing(int rules, bool swaps)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, Rules = rules }, map: G.Treeless());
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugGive("wood", 500));
            var belt = sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { G.T(4, 8), G.T(14, 8) }));
            Assert.True(belt.Ok, belt.ToString());
            var j = sim.Apply(new PlaceBuilding("belt_junction", G.T(9, 8), 0) { ByPlayer = true });
            Assert.True(j.Ok, j.ToString());
            G.Run(sim, 20);
            int wood = sim.State.ItemIndex("wood");
            int pile = sim.World.PileOf(wood);
            var swap = sim.Apply(new PlaceBuilding("belt_overflow", G.T(9, 8), 90) { ByPlayer = true });   // its front east, the way the line goes
            if (!swaps) { Assert.False(swap.Ok); return; }
            Assert.True(swap.Ok, swap.ToString());
            Assert.Equal(j.Id, swap.Id);                                                      // the same piece
            Assert.True(sim.World.Buildings.TryResolve(j.Id, out int s));
            Assert.Equal("belt_overflow", sim.State.BuildingKindName(sim.World.Buildings.Items[s].Kind));
            // The price difference paid or given back, in wood, by the rows' own prices (the junction's price changed on 19 Nov: read, not typed).
            int WoodOf(string kind) { var cost = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(kind)].Cost; int at = System.Array.IndexOf(cost.Items, wood); return at < 0 ? 0 : (int)cost.Counts[at]; }
            Assert.Equal(pile + WoodOf("belt_junction") - WoodOf("belt_overflow"), sim.World.PileOf(wood));
            var w = sim.World;
            int first = Enumerable.Range(0, w.BeltPieces.High).First(p => w.BeltPieces.IsAlive(p) && w.BeltPieces.Items[p].Cell == w.Grid.CellOf(G.T(4, 8)));
            int last = Enumerable.Range(0, w.BeltPieces.High).First(p => w.BeltPieces.IsAlive(p) && w.BeltPieces.Items[p].Cell == w.Grid.CellOf(G.T(13, 8)));
            int seen = 0;
            for (int t = 0; t < 20 * 20; t++)
            {
                if (t % 10 == 0) w.AppendItem(first, wood, 0f);
                sim.Tick();
                if (w.BeltPieces.Items[last].ItemCount > 0) seen++;
            }
            Assert.True(seen > 0, "wood still goes through it to the line's end");
            var back = sim.Apply(new PlaceBuilding("belt_junction", G.T(9, 8), 0) { ByPlayer = true });   // and back
            Assert.True(back.Ok, back.ToString());
            Assert.Equal(j.Id, back.Id);
        }
    }
}
