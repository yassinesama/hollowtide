using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 17 Nov, rules 29 (Yassine: "the ox should be a little smarter and try to smash walls that actually lead to the main base, not residuals of
    /// walls"): its road weighs walls, and it charges only the first piece that road crosses. A stub with open ground round it is walked round;
    /// a ring round the base is still charged.
    /// </summary>
    public class OxRouteTests
    {
        readonly ITestOutputHelper output;
        public OxRouteTests(ITestOutputHelper o) { output = o; }

        /// <summary>The walls laid (by their corners round the fire), the ox from the north: hit points the walls lost in 40 s.</summary>
        int charges;

        float WallLoss(int rules, params (Vec2 a, Vec2 b)[] lines)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            foreach (var (a, b) in lines) { var r = sim.Apply(new PlaceWall(h + a, h + b, "palisade")); Assert.True(r.Ok, r.ToString()); }
            G.Run(sim, 20 * 10);
            float Total() { float t = 0; for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s)) t += sim.World.Walls.items[s].Hp; return t; }
            int pieces = sim.World.Walls.Count;
            float before = Total();
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("rift_ox", h + new Vec2(0, 34), 1, 1f)).Ok);
            var e = sim.World.Enemies;
            charges = 0;
            for (int k = 0; k < 40; k++)
            {
                foreach (var ev in G.Run(sim, 20)) if (ev.Type == CoreEvents.ChargeStarted) charges++;
                if (k % 5 != 0) continue;
                for (int q = 0; q < e.High; q++) if (e.IsAlive(q) && sim.Content.Tables.Enemies[e.kind[q]].Boss) output.WriteLine($"  {k}s ox ({e.x[q] - h.x:0.0},{e.y[q] - h.y:0.0}) {(EnemyState)e.state[q]} target {e.targetId[q]} charge {e.chargeLeft[q]:0.0}");
            }
            float lost = before - Total() + (pieces - sim.World.Walls.Count) * 600f;
            output.WriteLine($"rules {rules}: walls lost {lost:0} hp");
            return lost;
        }

        [Fact]
        public void Pieces_beside_an_open_gap_are_walked_past_not_charged()
        {
            var left = (new Vec2(-14, 14), new Vec2(-3, 14));
            var right = (new Vec2(3, 14), new Vec2(14, 14));
            WallLoss(World.RulesOxRoute - 1, left, right);
            Assert.True(charges > 0, "before, it charged a piece of the line beside the gap");
            WallLoss(World.RulesOxRoute, left, right);
            Assert.Equal(0, charges);                                             // it walks round by the gap
        }

        [Fact]
        public void A_ring_round_the_base_is_still_charged()
        {
            var c = new[] { new Vec2(-8, -8), new Vec2(8, -8), new Vec2(8, 8), new Vec2(-8, 8) };
            Assert.True(WallLoss(World.RulesOxRoute, (c[0], c[1]), (c[1], c[2]), (c[2], c[3]), (c[3], c[0])) > 0, "the ring stands between it and the base");
            Assert.True(charges > 0, "it charges the ring");
        }
    }
}
