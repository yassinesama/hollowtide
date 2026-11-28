using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-455: a store's counter is as big as it can be without lying over another building (the gallery's packed stores).
    // Label: 86 by 20 at scale 1, standing on y 100. Its half widths: 73 at 1.7, 58 at 1.35, 43 at 1, 32 at 0.75.
    public class StoreLabelScaleTests
    {
        static float Scale(params (int id, float x, float foot, float top)[] others) =>
            MakerPlan.StoreLabelScale(1, 500f, 100f, 86f, 20f, new List<(int id, float x, float foot, float top)>(others));

        [Fact]
        public void A_store_with_nothing_near_keeps_its_big_counter()
        {
            Assert.Equal(1.7f, Scale());
        }

        [Fact]
        public void A_store_never_shrinks_for_itself()
        {
            Assert.Equal(1.7f, Scale((1, 500f, 60f, 160f)));
        }

        [Fact]
        public void A_building_just_inside_the_big_counter_makes_it_one_step_smaller()
        {
            Assert.Equal(1.35f, Scale((2, 565f, 60f, 160f)));
        }

        [Fact]
        public void A_nearer_building_makes_it_normal_size_and_a_building_right_behind_makes_it_small()
        {
            Assert.Equal(1f, Scale((2, 550f, 60f, 160f)));
            Assert.Equal(0.75f, Scale((2, 510f, 60f, 160f)));
        }

        [Fact]
        public void A_building_whose_whole_line_is_below_or_above_the_counter_is_no_neighbour()
        {
            Assert.Equal(1.7f, Scale((2, 510f, 20f, 90f)));    // its top is under the counter's foot
            Assert.Equal(1.7f, Scale((3, 510f, 200f, 260f)));  // its foot is above the counter's top (100 + 34)
        }
    }
}
