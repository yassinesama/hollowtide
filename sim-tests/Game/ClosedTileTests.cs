#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov, rules 114 (the fight session's stuck hero on the abbey: he stood on a tile a tree had grown back on, Idle with no path, every
    /// order accepted and none walked): a tree does not grow back while one of ours or a monster stands on a tile it would hold; and any unit
    /// of ours on a tile it cannot stand on, whatever closed it, steps out to the nearest open tile.
    /// </summary>
    public class ClosedTileTests
    {
        readonly ITestOutputHelper output;
        public ClosedTileTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>A sim with the tree nearest the hero felled to a stump and the hero standing on its tile.</summary>
        static (Hollowtide.Game.Sim sim, int tree, Vec2 spot) HeroOnStump(int rules)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true, Rules = rules });
            var w = sim.World;
            var h = sim.State.Hero.Pos;
            int best = -1; float bd = float.MaxValue;
            for (int s = 0; s < w.Nodes.High; s++)
            {
                if (!w.Nodes.IsAlive(s) || !w.Blocks(w.Nodes.items[s].Kind) || w.Nodes.items[s].RegrowPerSecond <= 0) continue;
                float d = Vec2.Dist(w.Nodes.items[s].Pos, h);
                if (d < bd) { bd = d; best = s; }
            }
            Assert.True(best >= 0, "a tree that grows back");
            ref Node n = ref w.Nodes.items[best];
            n.Remaining = 0f;
            n.RegrowPerSecond = n.MaxAmount;   // back on its feet within a second
            w.StructureChanged();
            var spot = w.Grid.CellCentre(w.Grid.CellOf(n.Pos));
            Assert.True(w.Grid.OpenForUnits(w.Grid.CellOf(spot), false, 0), "a stump's tile is open");
            Assert.True(w.Units.TryResolve(sim.State.Hero.Id, out int hs));
            w.Units.x[hs] = spot.x; w.Units.y[hs] = spot.y; w.Units.orderX[hs] = spot.x; w.Units.orderY[hs] = spot.y;
            return (sim, w.Nodes.IdOf(best), spot);
        }

        [Fact]
        public void A_tree_waits_to_grow_back_while_someone_stands_on_its_tile()
        {
            var (sim, tree, spot) = HeroOnStump(World.RulesNow);
            var w = sim.World;
            G.Run(sim, Ticks * 3);
            Assert.True(w.Nodes.TryResolve(tree, out int ns));
            output.WriteLine($"with the hero on it: the tree holds {w.Nodes.items[ns].Remaining:0.00}");
            Assert.True(w.Nodes.items[ns].Remaining < 1f, "it waits");
            Assert.True(sim.Apply(new HeroMove(spot + new Vec2(8, 0))).Ok);
            G.Run(sim, Ticks * 4);
            Assert.True(w.Nodes.TryResolve(tree, out ns));
            Assert.True(w.Nodes.items[ns].Remaining >= 1f, "once he left, it grew back");
        }

        [Fact]
        public void A_unit_on_a_tile_that_closed_under_it_steps_out_and_walks_on_an_order()
        {
            var (sim, tree, spot) = HeroOnStump(World.RulesNow);
            var w = sim.World;
            Assert.True(w.Nodes.TryResolve(tree, out int ns));
            w.Nodes.items[ns].Remaining = w.Nodes.items[ns].MaxAmount;   // closed under him, as an older rules level let it
            w.StructureChanged();
            Assert.False(w.Grid.OpenForUnits(w.Grid.CellOf(spot), false, 0), "his tile is closed");
            G.Run(sim, 2);
            Assert.True(w.Units.TryResolve(sim.State.Hero.Id, out int hs));
            var at = new Vec2(w.Units.x[hs], w.Units.y[hs]);
            Assert.True(w.Grid.OpenForUnits(w.Grid.CellOf(at), false, 0), "he stepped out to an open tile");
            var to = at + new Vec2(6, 0);
            Assert.True(sim.Apply(new HeroMove(to)).Ok);
            G.Run(sim, Ticks * 3);
            w.Units.TryResolve(sim.State.Hero.Id, out hs);
            float moved = Vec2.Dist(new Vec2(w.Units.x[hs], w.Units.y[hs]), at);
            output.WriteLine($"stepped out to {at - spot} from the tree's tile, then walked {moved:0.0} m on the order");
            Assert.True(moved > 2f, "he walks");
        }

        [Fact]
        public void Before_rules_114_the_tree_grew_back_on_him()
        {
            var (sim, tree, _) = HeroOnStump(World.RulesClosedTile - 1);
            G.Run(sim, Ticks * 3);
            Assert.True(sim.World.Nodes.TryResolve(tree, out int ns));
            Assert.True(sim.World.Nodes.items[ns].Remaining >= 1f);
        }
    }
}
