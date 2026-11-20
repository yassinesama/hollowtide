using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>18 Nov (Yassine: "seems like I can't repair buildings"): RepairBuilding mends a hurt building whole for its share of the build price.</summary>
    public class BuildingRepairTests
    {
        [Fact]
        public void A_tower_at_half_health_is_mended_for_a_quarter_of_its_price()
        {
            // 20 Nov: the rule of 18 Nov (repairShare 0.5 of the build price), kept for games begun before rules 93; from 93 a repair costs the
            // missing share of all it cost (RepairWorthTests).
            var sim = G.Rich(rules: World.RulesRepairWorth - 1);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire));
            var placed = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(6.5f, 6.5f), 0));
            Assert.True(placed.Ok, placed.ToString());
            G.Run(sim, 20 * 10);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(placed.Id, out int s));
            Assert.Equal(Reasons.NotDamaged, sim.Check(new RepairBuilding(placed.Id)).Reason);
            w.Buildings.items[s].Hp = w.Buildings.items[s].MaxHp * 0.5f;
            var k = sim.Content.Tables.Buildings[w.Buildings.items[s].Kind];
            float price = k.Cost.Counts[0];                                     // the arrow tower: wood
            string item = sim.Content.Tables.Items[k.Cost.Items[0]];
            int before = w.PileOf(k.Cost.Items[0]);
            var r = sim.Apply(new RepairBuilding(placed.Id));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(w.Buildings.items[s].MaxHp, w.Buildings.items[s].Hp);
            Assert.Equal((int)System.Math.Ceiling(price * 0.5f * 0.5f), before - w.PileOf(k.Cost.Items[0]));   // repairShare 0.5 times half its health
            Assert.Equal((int)System.Math.Ceiling(price * 0.25f), r.Cost[item]);
        }
    }
}
