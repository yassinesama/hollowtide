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
            // 16 Nov, Yassine: "I don't know where to click to have the abbey". 30 Nov (FTT-520): the tutorial sits above it, small.
            var e = MenuPlan.Entries(done);
            Assert.Equal("Tutorial (easy)", e[0].label);
            Assert.True(e[1].big);
            Assert.Equal("map:abbey", e[1].mode);
            Assert.Equal("Abbey (normal)", e[1].label);
            Assert.Equal("map:abbey", MenuPlan.BigMode(done));
            Assert.Single(e.FindAll(x => x.big));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Play_and_the_normal_games_are_always_there_and_one_tutorial_is_offered(bool done)
        {
            var e = MenuPlan.Entries(done);
            // FTT-520 (his ask 30 Nov): one tutorial entry, the abbey tutorial; no guided replays.
            Assert.Single(e.FindAll(x => x.mode.StartsWith("guided:")));
            Assert.Contains(e, x => x.mode == "guided:" && x.label == "Tutorial (easy)");
            Assert.Contains(e, x => x.mode == "exit" && x.label == "Exit game");
        }

        // FTT-515 (his ask 29 Nov): the menu offers exactly two maps, the abbey then the two rifts, and a "What is this game?" page.
        [Fact]
        public void The_menu_lists_exactly_the_two_maps_and_what_is_this_game()
        {
            var e = MenuPlan.Entries(false);
            var maps = e.FindAll(x => x.mode.StartsWith("map:")).ConvertAll(x => x.mode + " " + x.label);
            Assert.Equal(new System.Collections.Generic.List<string> { "map:abbey Abbey (normal)", "map:two-gates The two rifts (advanced)" }, maps);
            Assert.Contains(e, x => x.mode == MenuPlan.About && x.label == "What is this game?");
            Assert.DoesNotContain(e, x => x.mode == MenuPlan.Range || x.mode == MenuPlan.Board || x.mode == MenuPlan.Replays);
            string page = string.Join(" ", MenuPlan.AboutLines);
            foreach (var w in new[] { "factory", "tower defense", "rifts", "night", "undead", "gather", "Feed the towers", "survive" }) Assert.Contains(w, page);
        }

        [Fact]
        public void The_tutorial_is_switched_on_for_the_menu_the_first_ask_and_the_key() => Assert.True(MenuPlan.TutorialOffered);   // FTT-520

        [Fact]
        public void The_pause_menu_ends_with_exit_game() =>
            Assert.Equal(new[] { "Resume", "Restart", "Keys", "Back to menu", "Exit game" }, MenuPlan.Pause);

        // 21 Nov, the web on an iPhone held sideways (about 561 menu units tall): the menu shrinks to fit, never grows on a big screen.
        [Theory]
        [InlineData(900f, 1f)]
        [InlineData(700f, 1f)]
        [InlineData(561f, 0.8014f)]
        [InlineData(350f, 0.5f)]
        [InlineData(0f, 1f)]
        public void The_start_menu_fits_a_short_screen(float tall, float scale) =>
            Assert.Equal(scale, MenuPlan.FitScale(tall), 3);

        // 1 Dec: the menu is scaled about its middle, so its height must hold twice the logo's top, the highest thing on it.
        [Fact]
        public void The_logo_stays_on_screen_when_the_menu_is_fitted()
        {
            Assert.True(MenuPlan.LogoFoot < MenuPlan.LogoTop);
            foreach (float tall in new[] { 300f, 393f, 561f, 700f, 900f })
                Assert.True(MenuPlan.LogoTop * MenuPlan.FitScale(tall) <= tall / 2f, tall + " units tall: the logo's top is cut");
        }

    }
}
