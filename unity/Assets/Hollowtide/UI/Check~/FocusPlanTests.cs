using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Focus first and the enemy card (11 Nov).
    public class FocusPlanTests
    {
        // ONE focus row (19 Nov, Yassine, "again"): the hero lights the same slot a tower lights for the same meaning, and a
        // rule slot with no word of its meaning (Strongest, Furthest along) is not the hero's.
        [Fact]
        public void The_hero_and_a_tower_light_the_same_slot_for_the_same_choice()
        {
            for (int slot = 0; slot < FocusPlan.TowerRow.Length; slot++)
            {
                var (rule, focus) = FocusPlan.TowerRow[slot];
                int tower = FocusPlan.SlotOf(true, rule >= 0 ? rule : 0, focus);
                Assert.Equal(slot, tower);
                string hw = FocusPlan.HeroWord(slot);
                if (hw != null) Assert.Equal(slot, FocusPlan.SlotOf(false, 0, hw));
            }
            Assert.Null(FocusPlan.HeroWord(1));   // Strongest
            Assert.Null(FocusPlan.HeroWord(2));   // Furthest along
        }

        [Fact]
        public void A_mixed_selection_lights_nothing_and_says_so()
        {
            Assert.Equal(4, FocusPlan.CommonSlot(new[] { 4, 4, 4 }, out bool same));
            Assert.False(same);
            Assert.Equal(-1, FocusPlan.CommonSlot(new[] { 4, 0 }, out bool mixed));
            Assert.True(mixed);
        }

        [Fact]
        public void The_row_lights_the_word_they_all_share()
        {
            Assert.Equal("boss", FocusPlan.Common(new List<string> { "boss", "boss" }, out bool mixed));
            Assert.False(mixed);
            // The hero on flyers and an archer on nothing: they do not agree, nothing lit.
            Assert.Null(FocusPlan.Common(new List<string> { "flyers", null }, out mixed));
            Assert.True(mixed);
            Assert.Null(FocusPlan.Common(new List<string> { null, "" }, out mixed));
            Assert.False(mixed);
        }

        [Fact]
        public void A_click_on_the_lit_word_clears_it()
        {
            Assert.Null(FocusPlan.Click("boss", "boss"));
            Assert.Equal("ranged", FocusPlan.Click("boss", "ranged"));
            Assert.Equal("nearest", FocusPlan.Click(null, "nearest"));
        }

        [Fact]
        public void Every_sim_word_has_a_button_word()
        {
            foreach (var w in FocusPlan.Words) Assert.NotEqual(w, FocusPlan.Label(w));
            Assert.Equal("Archers", FocusPlan.Label("ranged"));
            Assert.Equal("Weakest", FocusPlan.Label("lowest_hp"));
        }

        [Fact]
        public void A_tower_lights_one_slot_in_its_merged_row()
        {
            // Target rule Strongest (0), no focus: the Strongest slot.
            Assert.Equal(1, FocusPlan.TowerLit(0, null));
            // Boss focus wins over the rule.
            Assert.Equal(4, FocusPlan.TowerLit(0, "boss"));
            Assert.Equal(6, FocusPlan.TowerLit(1, "ranged"));
            // The focus words that match a rule share its slot.
            Assert.Equal(3, FocusPlan.TowerLit(1, "lowest_hp"));
            Assert.Equal(5, FocusPlan.TowerLit(1, "flyers"));
            Assert.Equal(0, FocusPlan.TowerLit(1, "nearest"));
            // A kind name has no slot.
            Assert.Equal(-1, FocusPlan.TowerLit(1, "golem"));
        }

        [Fact]
        public void The_card_reads_the_special_and_its_wait()
        {
            Assert.Equal("Fire breath every 8 s, ready in 3 s", EnemyCardPlan.SpecialLine("breath", 8f, 3f, "Fire breath"));
            Assert.Equal("Fire breath every 8 s, ready now", EnemyCardPlan.SpecialLine("breath", 8f, 0f, "Fire breath"));
            Assert.Equal("Breath every 8 s", EnemyCardPlan.SpecialLine("breath", 8f, -1f));   // no name in content: the sim's word
            // A kind card has no live wait.
            Assert.Equal("Fire arrow every 3 s", EnemyCardPlan.SpecialLine("fire_arrow", 3f, -1f));
            Assert.Null(EnemyCardPlan.SpecialLine(null, 0f, -1f));
            Assert.Equal("Calls a boss every 60 s, ready in 12 s", EnemyCardPlan.SpecialLine("summon", 60f, 12.4f, "Calls a boss"));
        }

        [Fact]
        public void The_card_chips_say_what_a_hit_does()
        {
            Assert.Equal("immune", EnemyCardPlan.Mult(0f));
            Assert.Equal("x0.25", EnemyCardPlan.Mult(0.25f));
            Assert.Equal("x2", EnemyCardPlan.Mult(2f));
            Assert.Equal("x1.5", EnemyCardPlan.Mult(1.5f));
            var golem = new Dictionary<string, float> { { "pierce", 0.25f }, { "physical", 0f } };
            var chips = EnemyCardPlan.Chips(golem, false);
            Assert.Equal("physical immune", chips[0].words);
            Assert.Equal("pierce x0.25", chips[1].words);
            Assert.Equal("pierce", chips[1].kind);
            Assert.Empty(EnemyCardPlan.Chips(null, true));
        }

        [Fact]
        public void The_card_reads_resists_and_weaknesses()
        {
            var resists = new Dictionary<string, float> { { "frost", 0.75f }, { "fire", 0.5f } };
            Assert.Equal("fire 50%, frost 75%", EnemyCardPlan.Scales(resists, false));
            var weak = new Dictionary<string, float> { { "pierce", 1.25f }, { "fire", 1.5f } };
            Assert.Equal("fire 150%, pierce 125%", EnemyCardPlan.Scales(weak, true));
            Assert.Equal("", EnemyCardPlan.Scales(null, true));
            Assert.Equal("fire immune", EnemyCardPlan.Scales(new Dictionary<string, float> { { "fire", 0f } }, false));
            Assert.Equal("12 a hit, 1.5 hits a second", EnemyCardPlan.Damage(12f, 1.5f));
            Assert.Equal("Boss, Flies", EnemyCardPlan.Tags(true, true, false));
        }
    }
}
