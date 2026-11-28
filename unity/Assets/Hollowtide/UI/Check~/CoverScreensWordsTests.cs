using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-442: the words a player reads on the screens, each rule checked on its own. A rule that breaks here is a sentence
    // on a button or a tooltip that goes wrong, silently, with no crash.
    public class CoverScreensWordsTests
    {
        [Fact]
        public void A_focus_button_shows_a_plain_word_and_an_unset_one_shows_off()
        {
            Assert.Equal("Weakest", FocusPlan.Label("lowest_hp"));
            Assert.Equal("Archers", FocusPlan.Label("ranged"));
            Assert.Equal("Off", FocusPlan.Label(null));
            Assert.Equal("some new rule", FocusPlan.Label("some_new_rule"));
        }

        [Fact]
        public void Every_focus_word_has_its_own_hover_line_and_an_unknown_one_says_click_again()
        {
            var seen = new HashSet<string>();
            foreach (var w in FocusPlan.Words) Assert.True(seen.Add(FocusPlan.Tip(w)), w + " shares its hover line");
            Assert.Equal("Finish off the enemy with the least health first", FocusPlan.Tip("lowest_hp"));
            Assert.Equal("Click the lit button again to go back to the normal choice", FocusPlan.Tip("off"));
        }

        [Fact]
        public void A_maker_waiting_names_the_first_item_it_is_short_of()
        {
            var missing = new Dictionary<string, int> { ["coal"] = 0, ["iron"] = 3 };
            Assert.Equal("Waiting for iron ore", MakerPlan.Stall("no_input", missing, k => k == "iron" ? "iron ore" : k));
            Assert.Equal("Waiting for its inputs", MakerPlan.Stall("waiting_for_input", null, null));
            Assert.Null(MakerPlan.Stall(null, null, null));
        }

        [Fact]
        public void A_maker_that_stopped_says_why_in_its_own_words_and_an_unknown_reason_says_stopped()
        {
            Assert.Equal("Output full", MakerPlan.Stall("output_full", null, null));
            Assert.Equal("Nothing left to gather here", MakerPlan.Stall("node_empty", null, null));
            Assert.Equal("At the unit cap", MakerPlan.Stall("unit_cap", null, null));
            Assert.Equal("Queue full", MakerPlan.Stall("queue_full", null, null));
            Assert.Equal("Stopped", MakerPlan.Stall("something_new", null, null));
        }

        [Fact]
        public void A_card_key_says_what_it_would_do_with_no_card_open()
        {
            Assert.Equal("Edit (the same action)", CardKeyPlan.Elsewhere(CardKeyPlan.Edit));
            Assert.Equal("attack-move (the same action)", CardKeyPlan.Elsewhere(CardKeyPlan.Attack));
            Assert.Equal("a bar letter", CardKeyPlan.Elsewhere("Q"));
        }

        [Fact]
        public void The_night_strip_adds_a_kind_that_comes_twice_and_drops_one_with_none()
        {
            var groups = new List<UiNightGroup>
            {
                new UiNightGroup { enemy = "runner", swarms = 2, count = 10 },
                new UiNightGroup { enemy = "bat", swarms = 1, count = 4 },
                new UiNightGroup { enemy = "runner", swarms = 0, count = 5 },
                new UiNightGroup { enemy = "ghoul", swarms = 3, count = 0 },
                null,
            };
            var kinds = NightWords.Kinds(groups);
            Assert.Equal(new List<(string, int)> { ("runner", 25), ("bat", 4) }, kinds);
            Assert.Empty(NightWords.Kinds(null));
        }

        [Fact]
        public void A_slope_refusal_names_the_item_and_the_level_when_it_has_one()
        {
            var w = new ReasonWords(k => k == "iron" ? "iron ore" : k);
            Assert.Equal("On a slope it needs stone, unlocked at level 2", w.Text("slope_needs_stone_2"));
            Assert.Equal("On a slope it needs iron ore", w.Text("slope_needs_iron"));
        }

        [Fact]
        public void A_locked_or_short_refusal_says_the_level_or_the_missing_item()
        {
            var w = new ReasonWords(k => k == "iron" ? "iron ore" : k);
            Assert.Equal("Needs level 3", w.Text("locked_3"));
            Assert.Equal("Not unlocked yet", w.Text("locked"));
            Assert.Equal("Not enough iron ore", w.Text("not_enough_iron"));
            Assert.Equal("Cannot do that here", w.Refused(""));
        }

        [Fact]
        public void The_wall_hint_asks_for_the_same_three_materials_on_keyboard_and_on_touch()
        {
            Assert.Equal(HintPlan.Lines.Length, HintPlan.TouchLines.Length);
            foreach (var token in new[] { "{wood}", "{stone}", "{block}" })
            {
                Assert.Contains(token, HintPlan.Lines[3]);
                Assert.Contains(token, HintPlan.TouchLines[3]);
            }
        }
    }
}
