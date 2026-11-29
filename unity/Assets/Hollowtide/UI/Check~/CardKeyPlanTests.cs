using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class CardKeyPlanTests
    {
        [Fact]
        public void No_card_has_two_actions_on_one_key()
        {
            foreach (var kv in CardKeyPlan.Cards) Assert.True(CardKeyPlan.Twice(kv.Value).Count == 0, kv.Key + " uses " + string.Join(", ", CardKeyPlan.Twice(kv.Value)) + " twice");
        }

        [Fact]
        public void With_only_the_hero_selected_every_bar_number_and_letter_picks_from_the_bar()
        {
            foreach (var key in BarKeyTests.EveryBarKey())
            {
                Assert.False(CardKeyPlan.Wins(key, thingSelected: false), key + " is taken by a card with only the hero selected");
                Assert.True(BarKeyMap.Picks(key, true), key + " does not pick from the bar");
            }
            foreach (var card in CardKeyPlan.Cards.Values)
                foreach (var key in card) Assert.False(key.Length == 1 && char.IsDigit(key[0]), key + ": the numbers are the bar's");
            foreach (var key in CardKeyPlan.Cards["hero"]) Assert.DoesNotContain(key, BarKeyTests.EveryBarKey());
        }

        // FTT-257, his ask: X with a building selected must not take it down.
        [Fact]
        public void X_with_a_thing_selected_never_fires_a_card_button_so_nothing_is_taken_down()
        {
            Assert.Equal("", CardKeyPlan.TakeDown);   // the card's Take down has no key; the button still works by click
            foreach (var kv in CardKeyPlan.Cards)
            {
                Assert.DoesNotContain(BarKeyMap.TakeDownKey, kv.Value);
                Assert.DoesNotContain(CardKeyPlan.TakeDown, kv.Value);
            }
            // A card key fires only the button bound to its letter (CardKeys.Bind skips an empty key), so with no card on X the key falls through to the bar.
            Assert.True(BarKeyMap.Picks(BarKeyMap.TakeDownKey, true), "X still picks the Take down tool from the bar");
        }

        [Fact]
        public void The_same_action_keeps_its_global_key()
        {
            Assert.Equal(BarKeyMap.AttackMoveKey, CardKeyPlan.Attack);
            Assert.Equal("E", CardKeyPlan.Edit);
            Assert.Equal("R", CardKeyPlan.Rebuild);
            Assert.Equal(new[] { "X", "X" }.Length, CardKeyPlan.Twice(new[] { "X", "E", "X", "X" }).Count + 1);
        }

        // FTT-477 (his call 28 Nov: no teleport to the base): no card shows a Shift+H key, and the plan has no Recall key left.
        [Fact]
        public void No_card_carries_the_recall_key_shift_h()
        {
            foreach (var card in CardKeyPlan.Cards)
                foreach (var key in card.Value) Assert.NotEqual("Shift+H", key);
            Assert.Null(typeof(CardKeyPlan).GetField("Recall"));
        }
    }
}
