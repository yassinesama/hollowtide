using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Under attack and enemy spotted (10 Nov).
    public class AlertPlanTests
    {
        [Fact]
        public void The_day_list_numbers_its_tasks_and_says_what_is_missing()
        {
            Assert.Equal("Build 4 lumber camps and a sawmill", DayListPlan.Line("camps", "Build 4 lumber camps and a sawmill"));
            Assert.Equal("Level up", DayListPlan.Line("level_up", null));
            Assert.Equal("2. Link them", DayListPlan.Numbered(2, "Link them", true));
            Assert.Equal("Tonight: runners", DayListPlan.Numbered(4, "Tonight: runners", false));
            var price = new System.Collections.Generic.Dictionary<string, int> { ["wood"] = 200 };
            Assert.Equal("Needs wood 120/200", DayListPlan.Needs(price, i => 120, i => i));
            Assert.Null(DayListPlan.Needs(price, i => 300, i => i));
            Assert.Null(DayListPlan.Needs(null, i => 0, i => i));
        }

        [Fact]
        public void A_boss_alert_names_the_boss_and_says_get_ready()
        {
            Assert.Equal("Necromancer is coming. Get ready", AlertPlan.Boss("{boss} is coming. Get ready", "Necromancer"));
            Assert.Equal("Necromancer is here. Get ready", AlertPlan.Boss("{boss} is here. Get ready", "Necromancer"));
            Assert.Equal("A boss is coming. Get ready", AlertPlan.Boss(null, null));
            Assert.Equal("A boss is coming. Get ready", AlertPlan.Words("boss_here", null));
            Assert.True(AlertPlan.IsBoss("boss_coming"));
            Assert.False(AlertPlan.IsBoss("air"));
        }

        [Fact]
        public void Flyers_coming_say_aerial_attack_spotted()
        {
            Assert.Equal("Aerial attack spotted", AlertPlan.Air(null));
            Assert.Equal("Flyers incoming", AlertPlan.Air("Flyers incoming"));
            Assert.Equal("Aerial attack spotted", AlertPlan.Words("air", null));
            Assert.False(AlertPlan.IsRed("air"));
        }

        [Fact]
        public void Every_alert_state_has_words_even_a_new_one()
        {
            Assert.Equal("Wall under attack", AlertPlan.Words("attack", "wall"));
            Assert.Equal("Runners spotted", AlertPlan.Words("march", "runners"));
            Assert.Equal("Rift opening", AlertPlan.Words("rift_opening", null));
            Assert.True(AlertPlan.IsRed("attack"));
            Assert.False(AlertPlan.IsRed("march"));
        }

        [Fact]
        public void The_newest_ping_still_showing_wins()
        {
            Assert.Equal(2, AlertPlan.Latest(new List<float> { 6f, 3f, 1f }, AlertPlan.AttackSeconds));
            // Older than 8 s: gone.
            Assert.Equal(-1, AlertPlan.Latest(new List<float> { 9f, 12f }, AlertPlan.AttackSeconds));
            Assert.Equal(-1, AlertPlan.Latest(new List<float>(), AlertPlan.AttackSeconds));
        }

        [Fact]
        public void The_ring_grows_and_starts_again_each_second()
        {
            Assert.Equal(3f, AlertPlan.RingPixels(0f), 3);
            Assert.Equal(8f, AlertPlan.RingPixels(0.5f), 3);
            Assert.Equal(8f, AlertPlan.RingPixels(2.5f), 3);
        }

        [Fact]
        public void The_chips_say_what()
        {
            Assert.Equal("Wall under attack", AlertPlan.UnderAttack("wall"));
            Assert.Equal("Under attack", AlertPlan.UnderAttack(null));
            Assert.Equal("Runners spotted", AlertPlan.Spotted("runners"));
            Assert.Equal("Enemy spotted", AlertPlan.Spotted(null));
        }
    }
}
