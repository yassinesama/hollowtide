using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class DrawPlanTests
    {
        [Fact]
        public void Every_step_of_world_has_a_plain_line_after_its_label()
        {
            foreach (var (list, isSwitch) in new[] { (DrawPlan.DefaultSwitches, true), (DrawPlan.DefaultViews, false) })
            {
                var ids = new HashSet<string>();
                foreach (var (id, label) in list)
                {
                    Assert.True(ids.Add(id), "twice: " + id);
                    Assert.True(DrawPlan.HasWords(id, isSwitch), "no words: " + id);
                    var w = DrawPlan.Words(id, label, isSwitch);
                    Assert.StartsWith(label + ": ", w);
                    Assert.DoesNotContain("—", w);
                    Assert.DoesNotContain("–", w);
                }
            }
            Assert.Equal(6, DrawPlan.DefaultSwitches.Length);
            Assert.Equal(8, DrawPlan.DefaultViews.Length);
            Assert.Equal(DrawPlan.Normal, DrawPlan.DefaultViews[0].id);
            Assert.Contains("every object is drawn a second time, slightly bigger and black", DrawPlan.Words("outlines", "Black outlines", true));
        }

        [Fact]
        public void A_step_world_renamed_keeps_its_words_and_a_new_one_shows_its_label()
        {
            Assert.StartsWith("Outlines: every object", DrawPlan.Words("outlines", "Outlines", true));
            Assert.Equal("Bloom", DrawPlan.Words("bloom", "Bloom", true));
            // The same id as a switch and as a view: two different lines.
            Assert.NotEqual(DrawPlan.Words("corner_shading", "x", true), DrawPlan.Words("corner_shading", "x", false));
        }

        [Fact]
        public void The_big_line_gives_the_frame_time()
        {
            Assert.Equal("16.4 ms a picture", DrawPlan.Numbers(16.4f));
        }
    }
}
