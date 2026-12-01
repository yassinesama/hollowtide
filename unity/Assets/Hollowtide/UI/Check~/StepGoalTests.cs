using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-475 (his rules 28 Nov evening): a game word in the tutorial's step text shows its square icon beside the word; the step's goal is a
    // bar under the text with the item's icon and "0 / 5 stone", never a count in the card's title.
    public class StepGoalTests
    {
        static string Name(string id) => id == "hearthfire" ? "the main base" : id;

        [Fact]
        public void A_marked_word_gets_its_icon_and_keeps_its_name_beside_it()
        {
            var pieces = StepLinePlan.WithNames(StepLinePlan.Pieces("Right click a tree to chop {wood}."), Name);
            int at = pieces.FindIndex(p => p.icon);
            Assert.True(at >= 0);
            Assert.Equal("wood", pieces[at].text);
            Assert.False(pieces[at + 1].icon);
            Assert.Equal("wood", pieces[at + 1].text);
            Assert.Equal(".", pieces[at + 2].text);
            Assert.True(pieces[at + 2].glued);
        }

        [Fact]
        public void A_building_word_shows_its_shown_name_beside_its_icon()
        {
            var pieces = StepLinePlan.WithNames(StepLinePlan.Pieces("Unload at {hearthfire} now"), Name);
            Assert.Equal(new[] { "Unload", "at", "hearthfire", "the main base", "now" }, pieces.ConvertAll(p => p.text).ToArray());
        }

        [Fact]
        public void The_goal_count_sits_in_the_bar_not_in_the_title()
        {
            var plan = new MissionPlan();
            plan.Update(0f, true, 1, "Gather by hand", 0, 5, false, false);
            plan.Update(5f, true, 1, "Gather by hand", 0, 5, false, false);
            Assert.Equal("Gather by hand", plan.Title);
            Assert.DoesNotContain("0/5", plan.Title);
            Assert.Equal("0 / 5 stone", MissionPlan.BarWords(plan.Count, plan.Total, "stone"));
        }

        [Fact]
        public void A_mission_with_no_count_has_no_bar_words_and_no_item_shows_the_count_alone()
        {
            Assert.Equal("", MissionPlan.BarWords(0, 0, "wood"));
            Assert.Equal("1 / 3", MissionPlan.BarWords(1, 3, null));
            Assert.Equal("5 / 5 wood", MissionPlan.BarWords(7, 5, "wood"));
        }
    }
}
