using Xunit;

namespace Hollowtide.UI.Check
{
    // The start menu (12 Nov, Yassine): the guided start first for a new player, the normal game and both
    // guided replays always there, the campaign first once both guided games are done.
    public class MenuPlanTests
    {
        [Fact]
        public void A_new_player_gets_the_guided_start_big()
        {
            var e = MenuPlan.Entries(false);
            Assert.True(e[0].big);
            Assert.Equal("guided:", e[0].mode);
            Assert.Equal("guided:", MenuPlan.BigMode(false));
            Assert.Single(e.FindAll(x => x.big));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Normal_game_and_both_replays_are_always_there(bool done)
        {
            var e = MenuPlan.Entries(done);
            Assert.Contains(e, x => x.mode == "campaign");
            Assert.Contains(e, x => x.mode == "endless");
            Assert.Contains(e, x => x.mode == "guided:guided-wood" && x.label == "Guided 1: wood and belts");
            Assert.Contains(e, x => x.mode == "guided:guided-stone" && x.label == "Guided 2: stone arrows");
            Assert.Contains(e, x => x.mode == "guided:");
            Assert.Contains(e, x => x.mode == "exit" && x.label == "Exit game");
            Assert.Contains(e, x => x.mode == "replays" && x.label == "Replays");
        }

        [Fact]
        public void The_pause_menu_ends_with_exit_game() =>
            Assert.Equal(new[] { "Resume", "Restart", "Back to menu", "Exit game" }, MenuPlan.Pause);

        [Fact]
        public void A_player_who_finished_both_gets_the_campaign_big()
        {
            Assert.Equal("campaign", MenuPlan.BigMode(true));
            Assert.Equal("Normal game: Campaign", MenuPlan.Entries(true)[0].label);
        }
    }
}
