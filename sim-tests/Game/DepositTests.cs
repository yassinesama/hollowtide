using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov, Yassine: at most 4 mines on one deposit ("This deposit already has 4 mines"); every deposit never runs out, the quarry too;
    // trees unchanged. The first map's iron_near at (-3, -17) has no other iron within a mine's reach.
    public class DepositTests
    {
        static readonly Vec2 Iron = new Vec2(-3, -17);

        static int IronNode(Hollowtide.Game.Sim sim)
        {
            var n = sim.World.Nodes;
            for (int s = 0; s < n.High; s++) if (n.IsAlive(s) && Vec2.Dist(n.Items[s].Pos, Iron) < 0.5f) return n.Items[s].Id;
            return 0;
        }

        /// <summary>Spots round the iron where a mine stands, nearest first.</summary>
        static IEnumerable<Vec2> Spots()
        {
            for (int r = 3; r <= 7; r++)
                for (int a = 0; a < 16; a++)
                {
                    double ang = a * System.Math.PI / 8;
                    yield return new Vec2((float)System.Math.Round(Iron.x + r * System.Math.Cos(ang)), (float)System.Math.Round(Iron.y + r * System.Math.Sin(ang)));
                }
        }

        [Fact]
        public void A_deposit_takes_four_mines_and_refuses_a_fifth_and_never_runs_out()
        {
            var sim = G.Rich(rules: World.RulesOnNode - 1);   // FTT-371: the circle gatherer, before rules 146 (four mines round one deposit; from 146 one stands on it)
            int node = IronNode(sim);
            Assert.NotEqual(0, node);
            var placed = new List<int>();
            string fifth = null;
            foreach (var p in Spots())
            {
                var c = sim.Check(new PlaceBuilding("mine", p, 0));
                if (placed.Count == 4) { if (c.Reason != "blocked" && c.Reason != "not_enough_plank") { fifth = c.Reason; break; } continue; }
                if (!c.Ok) continue;
                var r = sim.Apply(new PlaceBuilding("mine", p, 0));
                Assert.True(r.Ok, r.Reason);
                placed.Add(r.Id);
                G.Run(sim, 1);
            }
            Assert.Equal(4, placed.Count);
            Assert.Equal(Reasons.DepositFull, fifth);
            var info = sim.State.NodeInfo(node);
            Assert.Equal(4, info.Mines);
            Assert.Equal(4, info.MineCap);
            Assert.True(info.Unlimited);
            float before = info.Remaining;
            G.Run(sim, 20 * 60);                                                                     // four mines a minute on it
            Assert.Equal(before, sim.State.NodeInfo(node).Remaining);
            Assert.True(sim.Apply(new Remove(placed[0])).Ok);                                       // one taken down: room again
            G.Run(sim, 20 * 10);
            Assert.True(Spots().Any(p => sim.Check(new PlaceBuilding("mine", p, 0)).Ok));
        }

        [Fact]
        public void A_tree_has_no_mine_cap_and_still_runs_out()
        {
            var sim = G.Rich(map: G.Map());
            var n = sim.World.Nodes;
            int tree = -1;
            for (int s = 0; s < n.High && tree < 0; s++) if (n.IsAlive(s) && sim.State.NodeKindName(n.Items[s].Kind) == "woods") tree = s;
            Assert.True(tree >= 0);
            var info = sim.State.NodeInfo(n.Items[tree].Id);
            Assert.False(info.Unlimited);
            Assert.Equal(0, info.MineCap);
        }
    }
}
