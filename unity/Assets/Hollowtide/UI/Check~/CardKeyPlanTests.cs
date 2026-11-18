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

        [Fact]
        public void The_same_action_keeps_its_global_key()
        {
            Assert.Equal("X", CardKeyPlan.TakeDown);
            Assert.Equal(BarKeyMap.AttackMoveKey, CardKeyPlan.Attack);
            Assert.Equal("E", CardKeyPlan.Edit);
            Assert.Equal("R", CardKeyPlan.Rebuild);
            Assert.Equal(new[] { "X", "X" }.Length, CardKeyPlan.Twice(new[] { "X", "E", "X", "X" }).Count + 1);
        }
    }
}
