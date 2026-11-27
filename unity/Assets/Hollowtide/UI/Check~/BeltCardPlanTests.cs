using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // 26 Nov, FTT-221: the belt card's words and the two upgrade buttons, from a ladder shaped like the belt row's (plank, stone, iron).
    public class BeltCardPlanTests
    {
        static List<UiStep> Ladder() => new List<UiStep>
        {
            new UiStep { name = "Plank", hp = 60f, burnScale = 0.5f },
            new UiStep { name = "Stone", material = "stone", hp = 100f, burnScale = 0f, unlockLevel = 2 },
            new UiStep { name = "Iron", material = "iron", hp = 100f, burnScale = 0f, rateScale = 1.4f, unlockLevel = 3 },
        };

        // FTT-251, his shot: the burn line printed over the title because the belt card never placed it.
        [Fact]
        public void The_burn_line_sits_above_the_buttons_and_under_the_info_with_or_without_a_step_row()
        {
            foreach (bool step in new[] { false, true })
            {
                float hintTop = BeltCardPlan.HintY(step) + BeltCardPlan.HintH;
                Assert.True(BeltCardPlan.HintY(step) >= 44f, "above the buttons at 10 (28 high), and the step row's foot at 44");
                Assert.True(hintTop <= BeltCardPlan.InfoBottom(step), $"under the info line (step row: {step})");
                Assert.True(BeltCardPlan.InfoBottom(step) < BeltCardPlan.Height(step) - 22f, "the info is under the title");
            }
        }

        // FTT-251 proof build 9742328e: the scene counted the build bar's "Belts" tab as a second title and looked for the price inside
        // the button, but the card shows each step's price as a bill (pictures with have and need) under its head. The scene's reading
        // now lives here: titles are texts that are not on a button, and a step's price is a number beside its head.
        [Fact]
        public void One_card_title_is_counted_without_the_bar_tab_and_a_head_has_its_price_beside_it()
        {
            var screen = new List<(string text, bool onButton)> { ("Belts", true), ("BELT", false), ("Step 0 of 3", false), ("Whole run to Plank", true) };
            Assert.Equal(1, BeltCardPlan.TitleCount(screen, "Belt"));
            screen.Add(("BELTS", false));   // not the card title, not counted
            Assert.Equal(1, BeltCardPlan.TitleCount(screen, "Belt"));
            screen.Add(("BELT", false));   // a second card title is counted
            Assert.Equal(2, BeltCardPlan.TitleCount(screen, "Belt"));
            Assert.Equal(1, BeltCardPlan.TitleCount(new List<(string, bool)> { ("PLANK BELT", false), ("Belts", true) }, "Plank belt"));
            Assert.True(BeltCardPlan.HasPriceBeside(new[] { "Whole run to Plank", "0/3" }));
            Assert.False(BeltCardPlan.HasPriceBeside(new[] { "Whole run to Plank" }));
        }

        [Fact]
        public void The_belt_card_reads_the_ladder_through_the_one_ladder_plan()
        {
            var l = Ladder();
            for (int taken = 0; taken <= 3; taken++)
            {
                var (cur, next) = LadderPlan.After(l, taken);
                Assert.Same(cur, BeltCardPlan.Current(l, taken));
                Assert.Same(next, BeltCardPlan.Next(l, taken));
            }
            // A building's level and tier reach the same steps through the walk: level 2 with no plain tier is the first material step taken
            // only after the plain one, so the walk stops at Plank; both ways agree where they overlap.
            Assert.Same(LadderPlan.After(l, 0).next, LadderPlan.Next(l, 1, 0));
        }

        [Fact]
        public void A_plain_tile_is_a_plain_belt_and_its_next_step_is_the_first()
        {
            var l = Ladder();
            Assert.Null(BeltCardPlan.Current(l, 0));
            Assert.Equal("Plank", BeltCardPlan.Next(l, 0).name);
            Assert.Equal("Belt", BeltCardPlan.Title("Belt", null));
            Assert.Equal("Burns", BeltCardPlan.Burn(null));
            Assert.Equal("Normal speed", BeltCardPlan.Speed(null));
        }

        [Fact]
        public void Each_step_shows_its_life_speed_and_burning_from_the_ladder()
        {
            var l = Ladder();
            var plank = BeltCardPlan.Current(l, 1);
            Assert.Equal("Plank belt", BeltCardPlan.Title("Belt", plank));
            Assert.Equal("Life 60", BeltCardPlan.Life(plank));
            Assert.Equal("Burns for 50% as long", BeltCardPlan.Burn(plank));
            Assert.Equal("Never burns", BeltCardPlan.Burn(BeltCardPlan.Current(l, 2)));
            var iron = BeltCardPlan.Current(l, 3);
            Assert.Equal("Carries 40% faster", BeltCardPlan.Speed(iron));
            Assert.Equal("Never burns", BeltCardPlan.Burn(iron));
        }

        // FTT-290 (his words: "no point upgrading just some, we upgrade them all or nothing"): the card has ONE step button, Upgrade, and it
        // steps the whole selected run; the one-tile button and the Whole run button are gone. It vanishes at the top of the ladder.
        [Fact]
        public void The_card_has_one_upgrade_button_for_the_whole_selected_run_and_none_at_the_top()
        {
            var l = Ladder();
            Assert.Equal(new[] { "Upgrade to Plank" }, BeltCardPlan.StepButtons(BeltCardPlan.Next(l, 0)));
            Assert.Equal(new[] { "Upgrade to Iron" }, BeltCardPlan.StepButtons(BeltCardPlan.Next(l, 2)));
            Assert.Empty(BeltCardPlan.StepButtons(BeltCardPlan.Next(l, 3)));
            Assert.Empty(BeltCardPlan.StepButtons(null));
        }

        [Fact]
        public void A_belt_row_with_no_ladder_has_no_steps_and_no_button()
        {
            Assert.Null(BeltCardPlan.Next(null, 0));
            Assert.Null(BeltCardPlan.Current(new List<UiStep>(), 1));
            Assert.Null(BeltCardPlan.Next(new List<UiStep>(), 0));
        }
    }
}
