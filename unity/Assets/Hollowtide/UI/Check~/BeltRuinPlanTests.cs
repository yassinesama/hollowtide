using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // 27 Nov, FTT-317: a ruined belt piece gets the same ruin label and the same Rebuild button as a building ruin.
    public class BeltRuinPlanTests
    {
        static readonly (int id, float x, float y)[] Gaps = { (11, 0f, 0f), (12, 10f, 0f), (13, 20f, 0f) };

        [Fact]
        public void Every_belt_gap_in_sight_gets_a_ruin_label_and_one_out_of_sight_does_not()
        {
            var labels = BeltRuinPlan.Labelled(Gaps, (x, y) => x < 15f);
            Assert.Equal(new[] { 11, 12 }, labels.ConvertAll(l => l.id));
            Assert.Equal(10f, labels[1].x);
        }

        [Fact]
        public void A_box_catches_the_gaps_whose_middle_it_holds()
        {
            Assert.Equal(new[] { 12 }, BeltRuinPlan.InBox(Gaps, (x, y) => x > 5f && x < 15f));
        }

        [Fact]
        public void A_belt_gap_under_fog_is_not_picked_by_a_box()
        {
            Assert.Equal(new[] { 12 }, BeltRuinPlan.InBox(Gaps, (x, y) => x < 25f, (x, y) => x > 5f && x < 15f));
        }

        [Fact]
        public void One_rebuild_all_carries_the_building_ruins_and_the_belt_gaps()
        {
            Assert.Equal(new[] { 4, 5, 11, 12 }, BeltRuinPlan.RebuildIds(new[] { 4, 5 }, new[] { 11, 12 }));
            Assert.Equal(new[] { 11 }, BeltRuinPlan.RebuildIds(new int[0], new[] { 11 }));
        }
    }
}
