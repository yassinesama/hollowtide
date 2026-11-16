using Xunit;

namespace Hollowtide.UI.Check
{
    // The start menu: the abbey first and big (16 Nov, Yassine), the guided start, the normal game and both guided replays
    // always there.
    public class MenuPlanTests
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_abbey_is_always_the_one_big_choice_first(bool done)
        {
            // 16 Nov, Yassine: "I don't know where to click to have the abbey".
            var e = MenuPlan.Entries(done);
            Assert.True(e[0].big);
            Assert.Equal("map:abbey", e[0].mode);
            Assert.Equal("Play: The abbey", e[0].label);
            Assert.Equal("map:abbey", MenuPlan.BigMode(done));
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

    }
}
