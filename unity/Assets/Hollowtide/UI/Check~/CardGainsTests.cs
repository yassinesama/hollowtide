using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // 20 Nov, his tower-card review: the Upgrade button's hover gives each number now, the gain in green and the result
    // ("Damage a shot 25 +3 = 28"), from the ladder's steps (what each step multiplies the row's own numbers by).
    public class CardGainsTests
    {
        static UiStep Tier(string name, float rate = 1f, float damage = 1f, float range = 1f, float hp = 0f) =>
            new UiStep { name = name, rateScale = rate, damageScale = damage, rangeScale = range, hp = hp };
        static UiStep To(string material, float damage, float rate = 1f, float range = 1f, float hpScale = 0f) =>
            new UiStep { name = material, material = material, damageScale = damage, rateScale = rate, rangeScale = range, hpScale = hpScale };

        [Fact]
        public void The_step_taken_last_is_the_one_whose_numbers_hold_now()
        {
            var both = new List<UiStep> { Tier("Braced", 1.4f), To("stone", 1.25f), To("iron", 1.6f) };
            Assert.Null(LadderPlan.Current(both, 1, 0));                  // as built: no step yet
            Assert.Equal("Braced", LadderPlan.Current(both, 1, 1).name);
            Assert.Equal("stone", LadderPlan.Current(both, 2, 1).name);
            Assert.Equal("iron", LadderPlan.Current(both, 3, 1).name);
        }

        [Fact]
        public void Each_number_reads_now_plus_gain_equals_after()
        {
            // An arrow tower as built: 20 damage, 30 shots a minute, 20 m, 200 health; Braced: rate x1.4, damage x1.25, 250 health.
            var g = LadderPlan.Gains(null, Tier("Braced", 1.4f, 1.25f, 1f, 250f), 20f, 30f, 20f, 200f);
            Assert.Equal(new[] { "Damage a shot", "Shots a minute", "Health" }, g.ConvertAll(x => x.what).ToArray());   // range does not change: no line
            Assert.Equal("Damage a shot 20 +5 = 25", LadderPlan.Line(g[0], null));
            Assert.Equal("Shots a minute 30 <color=#7fd36b>+12</color> = 42", LadderPlan.Line(g[1], "#7fd36b"));
            Assert.Equal("Health 200 +50 = 250", LadderPlan.Line(g[2], null));
        }

        [Fact]
        public void A_step_multiplies_the_rows_own_numbers_not_the_step_before()
        {
            // Stone x1.25 damage taken; iron x1.6: 25 damage now is 20 of the row's own, so iron makes it 32.
            var g = LadderPlan.Gains(To("stone", 1.25f), To("iron", 1.6f, 1f, 1f, 2f), 25f, 0f, 0f, 400f);
            Assert.Equal("Damage a shot 25 +7 = 32", LadderPlan.Line(g[0], null));
            Assert.Equal("Health 400 +400 = 800", LadderPlan.Line(g[1], null));   // HpScale: times what it has
            Assert.Empty(LadderPlan.Gains(null, null, 20f, 30f, 20f, 200f));      // the top: nothing to gain
        }

        [Fact]
        public void A_strong_or_weak_monster_says_how_hard_it_is_hit_on_hover()
        {
            Assert.Equal("Bat: 2x damage", CounterPlan.Tip("Bat", 2.0));
            Assert.Equal("Knight: 0.25x damage", CounterPlan.Tip("Knight", 0.25));
            var vs = new Dictionary<string, object> { ["flyer"] = 2.0, ["armoured"] = 0.25 };
            var enemies = new Dictionary<string, object> { ["bat"] = new Dictionary<string, object> { ["class"] = "flyer" } };
            Assert.Equal(2.0, CounterPlan.Factor(vs, enemies, "bat"));
            Assert.Equal(1.0, CounterPlan.Factor(vs, enemies, "nobody"));
        }

        [Fact]
        public void The_upgrade_buttons_picture_is_named_after_the_step()
        {
            // shift-audit's step icons (20 Nov): the step's own model, else <kind>_<material>; a tier with no model has none.
            Assert.Equal("arrow_tower_plank", LadderPlan.PictureOf("arrow_tower", new UiStep { name = "Braced", model = "arrow_tower_plank" }));
            Assert.Equal("catapult_stone", LadderPlan.PictureOf("catapult", new UiStep { name = "Stone", material = "stone" }));
            Assert.Null(LadderPlan.PictureOf("mason", new UiStep { name = "Tier" }));
            Assert.Null(LadderPlan.PictureOf("mason", null));
        }

        [Fact]
        public void The_ammo_the_next_shot_uses_is_the_first_loaded_in_the_games_order()
        {
            Assert.Equal("stone_arrow", CardPlan.NextShot(new[] { ("iron_arrow", 0), ("stone_arrow", 4), ("wood", 9) }));
            Assert.Null(CardPlan.NextShot(new[] { ("iron_arrow", 0) }));
        }
    }
}
