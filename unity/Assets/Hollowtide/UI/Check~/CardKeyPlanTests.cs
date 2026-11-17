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
        public void The_same_action_keeps_its_global_key()
        {
            Assert.Equal("X", CardKeyPlan.TakeDown);
            Assert.Equal(BarKeyMap.AttackMoveKey, CardKeyPlan.Attack);
            Assert.Equal("E", CardKeyPlan.Edit);
            Assert.Equal("R", CardKeyPlan.Rebuild);
            Assert.Equal("1", CardKeyPlan.Slot(0));
            Assert.Equal(new[] { "X", "X" }.Length, CardKeyPlan.Twice(new[] { "X", "E", "X", "X" }).Count + 1);
        }
    }
}
