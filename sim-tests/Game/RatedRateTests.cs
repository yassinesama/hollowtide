using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>16 Nov (Yassine: "I don't need the live one, but the theoretical one when it is at full speed"): a building's rated rates, there from its first second.</summary>
    public class RatedRateTests
    {
        [Fact]
        public void A_new_camp_and_tower_show_their_full_speed_rates_before_anything_moved()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("wood", 500));
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", G.OnNode(sim, "lumber_camp", "woods", new Vec2(-7, 9)), 0));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            Assert.True(camp.Ok && tower.Ok, $"{camp} {tower}");
            sim.Tick();
            int wood = sim.State.ItemIndex("wood");
            var rates = new List<ItemRate>();
            Assert.True(sim.World.Buildings.TryResolve(camp.Id, out int cs));
            sim.State.BuildingStats(sim.World.Buildings.Items[cs], rates);
            var c = rates.Single(r => r.Item == wood);
            Assert.True(c.RatedMadePerMinute > 0, "a camp's wood a minute at full speed");
            Assert.Equal(0, c.MadePerMinute);                                                  // nothing made yet: the live figure waits
            Assert.True(sim.World.Buildings.TryResolve(tower.Id, out int ts));
            sim.State.BuildingStats(sim.World.Buildings.Items[ts], rates);
            Assert.True(rates.Single(r => r.Item == wood).RatedNeededPerMinute > 0, "a tower's wood a minute when it shoots without pause");
        }
    }
}
