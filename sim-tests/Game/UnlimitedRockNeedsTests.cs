#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 29 Nov, his play (angry): a mine showed "Rocks in reach 4 / 30 needed: they will run out" although rock never runs out (limits.json
    // depositsUnlimited). The count of nodes a gatherer needs (Sim.NodesNeeded) summed the regrowth of every kind it works, quarry included,
    // and never asked World.Unlimited. A kind that never runs out needs nothing to grow back: a mine needs 0 and is placed with no few_trees.
    public class UnlimitedRockNeedsTests
    {
        readonly ITestOutputHelper output;
        public UnlimitedRockNeedsTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void A_mine_by_rock_that_never_runs_out_needs_none_and_gets_no_warning()
        {
            var sim = G.Rich();
            var w = sim.World;
            var t = sim.Content.Tables;
            int mine = t.FindBuilding("mine");
            Result? placed = null;
            int rocks = 0;
            for (int s = 0; s < w.Nodes.High && placed == null; s++)
            {
                if (!w.Nodes.IsAlive(s)) continue;
                var n = w.Nodes.Get(s);
                if (n.Kind < 0 || !t.Buildings[mine].Works(n.Kind) || !w.Unlimited(n.Kind)) continue;
                rocks++;
                // A spot the rules take beside this rock: tiles round it, nearest first.
                for (int r = 1; r <= 4 && placed == null; r++)
                    for (int dy = -r; dy <= r && placed == null; dy++)
                        for (int dx = -r; dx <= r && placed == null; dx++)
                        {
                            var c = sim.Check(new PlaceBuilding("mine", sim.SnapBuilding(new Vec2(n.Pos.x + dx, n.Pos.y + dy), w.FootHalf(mine, 0).x * 2f), 0));
                            if (c.Ok) placed = c;
                        }
            }
            Assert.True(rocks > 0, "the map has no rock that never runs out");
            Assert.NotNull(placed);
            output.WriteLine($"mine: {placed!.InReach} in reach, {placed.Needed} needed, warning {placed.Warning ?? "-"}");
            Assert.Equal(0, placed.Needed);
            Assert.NotEqual(Reasons.FewTrees, placed.Warning);
        }
    }
}
