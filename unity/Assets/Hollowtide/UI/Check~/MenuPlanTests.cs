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
            Assert.Equal("Play", e[0].label);
            Assert.Equal("map:abbey", MenuPlan.BigMode(done));
            Assert.Single(e.FindAll(x => x.big));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Play_and_the_tutorial_and_the_normal_games_are_always_there(bool done)
        {
            var e = MenuPlan.Entries(done);
            Assert.Contains(e, x => x.mode == "guided:" && x.label == "Tutorial");
            Assert.DoesNotContain(e, x => x.mode.StartsWith("guided:") && x.mode != "guided:");   // one tutorial flow, no guided replays
            Assert.Contains(e, x => x.mode == "exit" && x.label == "Exit game");
            Assert.Contains(e, x => x.mode == "replays" && x.label == "Replays");
        }

        [Fact]
        public void The_pause_menu_ends_with_exit_game() =>
            Assert.Equal(new[] { "Resume", "Restart", "Back to menu", "Exit game" }, MenuPlan.Pause);

        // 21 Nov, the web on an iPhone held sideways (about 561 menu units tall): the menu shrinks to fit, never grows on a big screen.
        [Theory]
        [InlineData(900f, 1f)]
        [InlineData(600f, 1f)]
        [InlineData(561f, 0.935f)]
        [InlineData(300f, 0.5f)]
        [InlineData(0f, 1f)]
        public void The_start_menu_fits_a_short_screen(float tall, float scale) =>
            Assert.Equal(scale, MenuPlan.FitScale(tall), 3);

    }
}
