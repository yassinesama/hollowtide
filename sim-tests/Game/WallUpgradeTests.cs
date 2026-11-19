using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov, "Walls upgrade in place": a stronger wall dragged over a weaker one turns it into the stronger wall where it stands,
    // at the stronger wall's price; a gate in a stone line is a stone gate and upgrades with its wall. Open ground east of the fire.
    public class WallUpgradeTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);

        /// <summary>The real content: each wall's gate is the row gate_<wall> (gate_plank, gate_stone).</summary>
        static Hollowtide.Game.Sim Sim()
        {
            var c = G.Content();
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = World.RulesOneStep - 1 };   // stone straight over wood: the rules before 41 (one step a time: WallRuinTests)
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static string KindOn(Hollowtide.Game.Sim sim, Vec2 a, Vec2 b)
        {
            var w = sim.World;
            for (int s = 0; s < w.Walls.High; s++)
                if (w.Walls.IsAlive(s) && Vec2.Dist((w.Walls.Items[s].From + w.Walls.Items[s].To) * 0.5f, (a + b) * 0.5f) < 0.1f)
                    return sim.Content.Tables.Walls[w.Walls.Items[s].Kind].Name;
            return null;
        }

        [Fact]
        public void Stone_dragged_over_a_palisade_upgrades_it_in_place_and_lays_the_rest()
        {
            var sim = Sim();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(10, 10), new Vec2(14, 10), "palisade")).Ok);   // four pieces
            var w = sim.World;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = w.Walls.items[s].MaxHp * 0.5f; // half mended
            var check = sim.Check(new PlaceWall(new Vec2(10, 10), new Vec2(16, 10), "stone"));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(4, check.Upgraded);
            Assert.Equal(4, check.Plan.Count(p => p.Status == WallPieceStatus.Upgrade));
            Assert.Equal(2, check.Plan.Count(p => p.Status == WallPieceStatus.Ok));
            var bare = sim.Check(new PlaceWall(new Vec2(10, 20), new Vec2(16, 20), "stone"));    // six new pieces on bare ground
            Assert.Equal(bare.Cost["block"], check.Cost["block"]);                              // an upgrade pays the stone wall's own price
            var r = sim.Apply(new PlaceWall(new Vec2(10, 10), new Vec2(16, 10), "stone"));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(4, r.Upgraded);
            for (int x = 10; x < 16; x++) Assert.Equal("stone", KindOn(sim, new Vec2(x, 10), new Vec2(x + 1, 10)));
            int stone = sim.Content.Tables.FindWall("stone");
            for (int s = 0; s < w.Walls.High; s++)
                if (w.Walls.IsAlive(s) && w.Walls.items[s].UpgradedFrom >= 0) Assert.Equal(0.5f, w.Walls.items[s].Hp / w.Walls.items[s].MaxHp, 3); // its mend share kept
        }

        [Fact]
        public void A_wall_over_the_same_or_a_stronger_one_is_skipped()
        {
            var sim = Sim();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(10, 10), new Vec2(14, 10), "stone")).Ok);
            var check = sim.Check(new PlaceWall(new Vec2(10, 10), new Vec2(14, 10), "palisade"));
            Assert.False(check.Ok);
            Assert.All(check.Plan, p => { Assert.Equal(WallPieceStatus.Skipped, p.Status); Assert.Equal("same_or_better", p.Reason); });
            Assert.Equal(0, check.Upgraded);
        }

        [Fact]
        public void A_stone_line_over_a_belt_lays_a_stone_gate_and_a_wooden_gate_upgrades_with_its_wall()
        {
            var sim = Sim();
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { T(12, 6), T(12, 14) })).Ok);   // across row 10
            var r = sim.Apply(new PlaceWall(new Vec2(8, 10), new Vec2(17, 10), "stone"));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal("gate_stone", KindOn(sim, new Vec2(12, 10), new Vec2(13, 10)));

            var wood = Sim();
            Assert.True(wood.Apply(new PlaceBelt(new List<Vec2> { T(12, 6), T(12, 14) })).Ok);
            Assert.True(wood.Apply(new PlaceWall(new Vec2(8, 10), new Vec2(17, 10), "palisade")).Ok);
            Assert.Equal("gate", KindOn(wood, new Vec2(12, 10), new Vec2(13, 10)));
            var up = wood.Apply(new PlaceWall(new Vec2(8, 10), new Vec2(17, 10), "stone"));
            Assert.True(up.Ok, up.ToString());
            Assert.Equal(9, up.Upgraded);                                                       // six wall pieces and the three gate pieces
            Assert.Equal("gate_stone", KindOn(wood, new Vec2(12, 10), new Vec2(13, 10)));
            Assert.Equal("stone", KindOn(wood, new Vec2(8, 10), new Vec2(9, 10)));
        }

        [Fact]
        public void Reinforce_steps_a_gate_up_one_edge_at_a_time_keeping_its_health_share()
        {
            // DESIGN.md, 8 Nov night, "Gates reinforce like walls": the card's Reinforce sends the next gate over one edge. Since one wood (15 Nov)
            // the ladder is the wooden gate (with the plank gate's numbers) then the stone gate.
            var sim = Sim();
            Assert.True(sim.Apply(new PlaceWall(new Vec2(10, 10), new Vec2(13, 10), "gate")).Ok);    // three gate pieces
            var w = sim.World;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) w.Walls.items[s].Hp = w.Walls.items[s].MaxHp * 0.5f;
            var mid = (new Vec2(11, 10), new Vec2(12, 10));
            var check = sim.Check(new PlaceWall(mid.Item1, mid.Item2, "gate_stone"));
            Assert.True(check.Ok, check.ToString());
            Assert.Equal(1, check.Upgraded);
            Assert.Single(check.Plan);                                                          // only the edge asked, not a gate's width from it
            Assert.True(sim.Apply(new PlaceWall(mid.Item1, mid.Item2, "gate_stone")).Ok);
            Assert.Equal("gate_stone", KindOn(sim, mid.Item1, mid.Item2));
            Assert.Equal("gate", KindOn(sim, new Vec2(10, 10), new Vec2(11, 10)));
            for (int s = 0; s < w.Walls.High; s++)
                if (w.Walls.IsAlive(s) && w.Walls.items[s].UpgradedFrom >= 0) Assert.Equal(0.5f, w.Walls.items[s].Hp / w.Walls.items[s].MaxHp, 3);
            var down = sim.Check(new PlaceWall(mid.Item1, mid.Item2, "gate"));
            Assert.False(down.Ok);
            Assert.Equal("same_or_better", down.Plan.Single().Reason);
            Assert.NotEqual("unknown_kind", sim.Check(new PlaceWall(new Vec2(10, 10), new Vec2(11, 10), "gate_plank")).Reason);   // 18 Nov: the plank gate is back (content 6453624d)
            var jump = sim.Check(new PlaceWall(new Vec2(10, 10), new Vec2(11, 10), "gate_stone"));   // wooden straight to stone, as a wall can
            Assert.True(jump.Ok, jump.ToString());
        }
    }
}
