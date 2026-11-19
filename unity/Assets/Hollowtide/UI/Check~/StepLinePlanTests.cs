using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class StepLinePlanTests
    {
        static string Name(string id) => id == "wood" ? "Wood" : id == "lumber_camp" ? "Lumber camp" : id;

        [Fact]
        public void An_icon_sits_among_the_words()
        {
            var p = StepLinePlan.Pieces("The turret needs {wood} to shoot.");
            Assert.Equal(6, p.Count);
            Assert.True(p[3].icon); Assert.Equal("wood", p[3].text); Assert.False(p[3].glued);
            Assert.False(p[4].glued);
            Assert.Equal("The turret needs Wood to shoot.", StepLinePlan.Plain("The turret needs {wood} to shoot.", Name));
        }

        [Fact]
        public void Punctuation_stays_on_its_icon()
        {
            var p = StepLinePlan.Pieces("We need more {wood}.");
            Assert.Equal(".", p[p.Count - 1].text);
            Assert.True(p[p.Count - 1].glued);
            Assert.Equal("Click the Lumber camp, then its card.", StepLinePlan.Plain("Click the {lumber_camp}, then its card.", Name));
        }

        [Fact]
        public void A_line_without_braces_is_words()
        {
            Assert.Equal("Build a wall", StepLinePlan.Plain("Build a wall", Name));
            Assert.Empty(StepLinePlan.Pieces(null));
            Assert.Equal("a {b", StepLinePlan.Plain("a {b", Name));
        }

        [Fact]
        public void Step_words_count_from_one()
        {
            Assert.Equal("Step 2 of 6", StepLinePlan.StepWords(1, 6));
            Assert.Equal("", StepLinePlan.StepWords(0, 1));
        }

        [Fact]
        public void The_checklist_shows_its_first_open_row()
        {
            var rows = new List<(bool, bool)> { (true, true), (true, false), (false, false), (true, false) };
            Assert.Equal((1, 1, 3), StepLinePlan.Current(rows));
            Assert.Equal((-1, 0, 1), StepLinePlan.Current(new List<(bool, bool)> { (true, true) }));
        }
    }
}
