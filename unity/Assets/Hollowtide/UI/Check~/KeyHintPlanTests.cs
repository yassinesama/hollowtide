using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class KeyHintPlanTests
    {
        static KeyHintPlanTests() => BarPlanContentTests.Apply();   // the bar letters are content's (17 Nov)

        static string Name(string k) => k == "belt" ? "Belt" : k == "lumber_camp" ? "Lumber camp" : k == "belt_junction" ? "Junction" : k;

        [Fact]
        public void The_belt_step_presses_B_and_draws_a_belt()
        {
            var h = KeyHintPlan.For(new[] { "bar:lumber_camp", "place:lumber_camp", "belt" }, new[] { "bar:lumber_camp", "place:lumber_camp" }, "Draw a belt from it to the main base.", Name, null, k => k == "belt");
            Assert.NotNull(h);
            Assert.Equal("B", h.Value.key);
            Assert.Equal("belt", h.Value.kind);
            Assert.Equal("Press B, that is a belt", h.Value.words);
            Assert.True(h.Value.beltExample);
        }

        [Fact]
        public void A_bar_item_is_taught_as_its_two_numbers()
        {
            var h = KeyHintPlan.For(new[] { "belt" }, new string[0], "Draw a belt", Name, k => k == "belt" ? "1 then 1" : null);
            Assert.Equal("1", h.Value.key);
            Assert.Equal("1", h.Value.key2);
            Assert.Equal("Press 1 then 1, that is a belt", h.Value.words);
            Assert.True(KeyHintPlan.PressedFirst(0.05f));
            Assert.False(KeyHintPlan.PressedSecond(0.05f));
            Assert.True(KeyHintPlan.PressedSecond(KeyHintPlan.Period / 2f + 0.05f));
        }

        [Fact]
        public void A_bar_kind_new_on_this_step_gets_its_letter()
        {
            var h = KeyHintPlan.For(new[] { "hero:move", "bar:lumber_camp", "place:lumber_camp" }, new[] { "hero:move" }, "Build a lumber camp", Name, null, k => k == "belt");
            Assert.Equal("L", h.Value.key);
            Assert.Equal("Press L, that is a lumber camp", h.Value.words);
            Assert.False(h.Value.beltExample);
        }

        [Fact]
        public void Nothing_new_with_a_key_gives_no_hint()
        {
            var both = new[] { "belt", "bar:belt_junction" };
            Assert.Null(KeyHintPlan.For(both, both, "Feed the tower", Name));
            Assert.Null(KeyHintPlan.For(new[] { "hero:move" }, null, "Walk", Name));
            Assert.Null(KeyHintPlan.For(null, null, null, Name));
        }

        [Fact]
        public void A_step_that_names_Tab_teaches_the_weapon()
        {
            var h = KeyHintPlan.For(new[] { "hero:move" }, new[] { "hero:move" }, "His bow fires by itself, Tab gives the axe.", Name);
            Assert.Equal("Tab", h.Value.key);
            Assert.Equal(KeyHintPlan.WeaponPoint, h.Value.point);
            Assert.Null(h.Value.kind);
            Assert.Contains("bow", h.Value.words);
            Assert.Contains("axe", h.Value.words);
            // "Table" is not the key.
            Assert.Null(KeyHintPlan.For(new[] { "hero:move" }, new[] { "hero:move" }, "Set the Table", Name));
        }

        // 16 Nov, Yassine: "the lumber jack and gather are still blinking when I finished".
        [Fact]
        public void A_step_lights_only_what_it_brings_in_and_nothing_once_done()
        {
            var before = new[] { "bar:lumber_camp", "place:lumber_camp" };
            var now = new[] { "bar:lumber_camp", "place:lumber_camp", "belt", "select:lumber_camp" };
            Assert.Equal(new[] { "belt" }, KeyHintPlan.Lit(now, before, false).ToArray());
            // A step that only still allows earlier things lights nothing; a done step or the end of the game lights nothing.
            Assert.Empty(KeyHintPlan.Lit(now, now, false));
            Assert.Empty(KeyHintPlan.Lit(now, before, true));
            Assert.Empty(KeyHintPlan.Lit(null, before, false));
            Assert.Empty(KeyHintPlan.Lit(new[] { "hero:move" }, null, false));
        }

        [Fact]
        public void The_key_goes_down_at_the_start_of_every_period()
        {
            Assert.True(KeyHintPlan.Pressed(0f));
            Assert.False(KeyHintPlan.Pressed(0.5f));
            Assert.True(KeyHintPlan.Pressed(KeyHintPlan.Period + 0.1f));
        }

        // FTT-479: a step that allows "focus" keeps the Focus first row on the screen; every other step still hides it.
        [Fact]
        public void A_step_that_allows_focus_keeps_the_focus_row_and_other_steps_hide_it()
        {
            Assert.True(KeyHintPlan.StepKeepsPanel("FocusRow", new List<string> { "hero:gather", "focus" }));
            Assert.False(KeyHintPlan.StepKeepsPanel("FocusRow", new List<string> { "hero:gather", "units:call" }));
            Assert.False(KeyHintPlan.StepKeepsPanel("FocusRow", null));
        }

        [Fact]
        public void The_focus_token_keeps_only_the_focus_row_and_no_other_hidden_panel()
        {
            var allow = new List<string> { "focus", "hero:weapon" };
            foreach (var panel in new[] { "Minimap", "Group", "GroupList", "Stamps", "PileMenu", "AdminPanel", "EnemyCard", "night holder" })
                Assert.False(KeyHintPlan.StepKeepsPanel(panel, allow), panel);
        }
    }
}
