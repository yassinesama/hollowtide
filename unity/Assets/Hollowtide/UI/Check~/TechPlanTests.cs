using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class TechPlanTests
    {
        static readonly List<TechRow> All = Hollowtide.UI.Test.TestTech.Rows();
        static TechRow T(string id) => All.Find(t => t.id == id);

        [Fact]
        public void Twelve_technologies_four_in_each_column_tiers_one_to_four()
        {
            Assert.Equal(12, All.Count);
            foreach (var c in TechPlan.Columns)
            {
                var col = TechPlan.Column(All, c);
                Assert.Equal(new[] { 1, 2, 3, 4 }, col.ConvertAll(t => t.tier).ToArray());
            }
        }

        [Fact]
        public void The_top_of_a_column_is_buyable_with_an_ember()
        {
            Assert.Equal(TechLook.Buyable, TechPlan.Look(T("sharp_arrows"), All, new List<string>(), 1));
            Assert.Equal(TechLook.NoEmber, TechPlan.Look(T("sharp_arrows"), All, new List<string>(), 0));
        }

        [Fact]
        public void A_column_opens_top_to_bottom()
        {
            var bought = new List<string> { "sharp_arrows" };
            Assert.Equal(TechLook.Bought, TechPlan.Look(T("sharp_arrows"), All, bought, 3));
            Assert.Equal(TechLook.Buyable, TechPlan.Look(T("long_sight"), All, bought, 3));
            Assert.Equal(TechLook.Locked, TechPlan.Look(T("fast_cranks"), All, bought, 3));
            Assert.Equal("After Long sight", TechPlan.Status(TechLook.Locked, TechPlan.Above(All, T("fast_cranks"))));
        }

        [Fact]
        public void A_column_does_not_wait_on_another_column()
        {
            Assert.Equal(TechLook.Buyable, TechPlan.Look(T("big_pack"), All, new List<string> { "sharp_arrows" }, 1));
        }

        [Fact]
        public void Content_columns_in_lower_case_still_fill_the_page_columns()
        {
            var lower = Hollowtide.UI.Test.TestTech.Rows();
            foreach (var t in lower) t.column = t.column.ToLowerInvariant();
            Assert.Equal(4, TechPlan.Column(lower, "Towers").Count);
            Assert.Equal(TechLook.Locked, TechPlan.Look(lower.Find(t => t.id == "long_sight"), lower, new List<string>(), 1));
        }

        [Fact]
        public void One_ember_a_core_level_from_level_two()
        {
            Assert.Equal(0, TechPlan.EmbersEarned(1));
            Assert.Equal(1, TechPlan.EmbersEarned(2));
            Assert.Equal(4, TechPlan.EmbersEarned(5));
        }

        [Fact]
        public void Ember_words()
        {
            Assert.Equal("No ember to spend", TechPlan.EmberWords(0));
            Assert.Equal("1 ember to spend", TechPlan.EmberWords(1));
            Assert.Equal("3 embers to spend", TechPlan.EmberWords(3));
        }
    }
}
