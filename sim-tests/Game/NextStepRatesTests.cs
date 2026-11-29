#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 28 Nov, FTT-501 (the rules half of FTT-488: the upgrade and building cards show top speed now and after the step, and a belt's speed).
    /// ItemRate.NextRatedMadePerMinute and NextRatedNeededPerMinute are the rated figures one step up; World.BeltTopRate is a belt step's most
    /// items a minute and its travel speed.
    /// </summary>
    public class NextStepRatesTests
    {
        /// <summary>A mason whose one step makes it half again as fast (the frozen row's step has no rateScale), standing; its id.</summary>
        static Hollowtide.Game.Sim Mason(out int id)
        {
            var sim = G.Rich(5, map: G.Treeless(), edit: c =>
            {
                // a ladder of one step of its own, whatever the content gives the mason (the live one has three)
                var step = (JObject)c.Buildings["mason"]!["tiers"]![0]!.DeepClone();
                step["rateScale"] = 1.5;
                c.Buildings["mason"]!["tiers"] = new JArray(step);
            });
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var it in sim.World.Tables.Items.Names) sim.Apply(new DebugGive(it, 900));
            var r = sim.Apply(new PlaceBuilding("mason", G.Foot(8, 8, 3), 0));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 20);
            id = r.Id;
            return sim;
        }

        static ItemRate Rate(Hollowtide.Game.Sim sim, int id, string item)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            var list = new List<ItemRate>();
            sim.State.BuildingStats(sim.World.Buildings.items[s], list);
            int i = sim.Content.Tables.Items.Find(item);
            return list.Single(x => x.Item == i);
        }

        [Fact]
        public void The_next_step_figure_is_what_the_card_says_once_the_step_is_taken_and_zero_at_the_top()
        {
            var sim = Mason(out int id);
            var before = Rate(sim, id, "block");
            Assert.True(before.RatedMadePerMinute > 0);
            Assert.Equal(before.RatedMadePerMinute * 1.5f, before.NextRatedMadePerMinute, 3);
            var stone = Rate(sim, id, "stone");
            Assert.True(stone.RatedNeededPerMinute > 0);
            Assert.Equal(stone.RatedNeededPerMinute * 1.5f, stone.NextRatedNeededPerMinute, 3);
            var up = sim.Apply(new UpgradeBuilding(id));
            Assert.True(up.Ok, up.ToString());
            G.Run(sim, 20 * 20);
            var after = Rate(sim, id, "block");
            Assert.Equal(before.NextRatedMadePerMinute, after.RatedMadePerMinute, 3);   // what it said is what it does
            Assert.Equal(0f, after.NextRatedMadePerMinute);                              // its one step taken: the top
            Assert.Equal(0f, Rate(sim, id, "stone").NextRatedNeededPerMinute);
        }

        [Fact]
        public void A_belt_steps_figures_are_its_tiles_speed_over_the_spacing_and_the_tile()
        {
            var sim = BeltTierTests.WithBelt(out var ids);
            var w = sim.World; var belt = w.Tables.Belt;
            Assert.True(w.BeltTopRate(0, out float plainItems, out float plainTiles));
            Assert.Equal(60f * belt.Speed / belt.Spacing, plainItems, 3);
            Assert.Equal(belt.Speed / w.Grid.CellSize, plainTiles, 3);
            for (int tier = 1; tier <= belt.Tiers!.Length; tier++)
            {
                w.StepBelts(new[] { ids[0] }, tier);                                     // the tile now stands at this step, as an upgrade leaves it
                Assert.True(w.BeltPieces.TryResolve(ids[0], out int s));
                float speed = w.BeltPieces.items[s].Speed;
                Assert.True(w.BeltTopRate(tier, out float items, out float tiles));
                Assert.Equal(60f * speed / belt.Spacing, items, 3);
                Assert.Equal(speed / w.Grid.CellSize, tiles, 3);
                Assert.Equal(plainItems * belt.Tiers[tier - 1].RateScale, items, 3);      // the iron step (rateScale 1.4) carries 1.4 times the plain belt
            }
            Assert.False(w.BeltTopRate(belt.Tiers.Length + 1, out float none, out _));
            Assert.Equal(0f, none);
        }
    }
}
