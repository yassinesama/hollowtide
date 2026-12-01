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
            Assert.Single(e.FindAll(x => x.mode == MenuPlan.TutorialMap));
            Assert.Contains(e, x => x.mode == MenuPlan.TutorialMap && x.label == "Tutorial (easy)");   // 1 Dec: the abbey with his base and the tour
            Assert.Contains(e, x => x.mode == "exit" && x.label == "Exit game");
        }

        // FTT-515 (his ask 29 Nov): the menu offers exactly two maps, the abbey then the two rifts, and a "What is this game?" page.
        [Fact]
        public void The_menu_lists_exactly_the_two_maps_and_what_is_this_game()
        {
            var e = MenuPlan.Entries(false);
            var maps = e.FindAll(x => x.mode.StartsWith("map:")).ConvertAll(x => x.mode + " " + x.label);
            Assert.Equal(new System.Collections.Generic.List<string> { "map:abbey-start Tutorial (easy)", "map:abbey Abbey (normal)", "map:two-gates The two rifts (hard)" }, maps);   // 1 Dec: the tutorial is a map too (abbey-start)
            Assert.Contains(e, x => x.mode == MenuPlan.About && x.label == "What is this game?");
            Assert.DoesNotContain(e, x => x.mode == MenuPlan.Range || x.mode == MenuPlan.Board || x.mode == MenuPlan.Replays);
            string page = string.Join(" ", MenuPlan.AboutLines);
            foreach (var w in new[] { "factory", "tower defense", "rifts", "night", "undead", "gather", "Feed the towers", "survive" }) Assert.Contains(w, page);
        }

        // 1 Dec, FTT-526 (his words: "we should have the Abbey tutorial (easy), Abbey (normal), but I don't see the Two rift (hard), should have
        // 3 things there"): three game buttons, each with its own entry's mode, keys 2, 3, 4, one under the other with room for its line.
        [Fact]
        public void The_menu_offers_three_games_with_their_own_keys_and_rows()
        {
            var g = MenuPlan.Games(false);
            Assert.Equal(new[] { "map:abbey-start", "map:abbey", "map:two-gates" }, g.ConvertAll(x => x.mode).ToArray());
            Assert.Equal(new[] { 2, 3, 4 }, new[] { MenuPlan.GameKey(0), MenuPlan.GameKey(1), MenuPlan.GameKey(2) });
            foreach (var x in g) Assert.False(string.IsNullOrEmpty(x.line), x.label + " has no line");
            for (int i = 1; i < g.Count; i++) Assert.True(MenuPlan.GameY(i - 1) - MenuPlan.GameY(i) >= 90f, "rows " + (i - 1) + " and " + i + " overlap");
            Assert.True(MenuPlan.LogoFoot >= 222f, "the logo sits on Continue");
        }

        // 1 Dec (his play: "The replay button is on top of another one"): About, Replays and Exit stand side by side, never on each other.
        [Fact]
        public void The_footer_buttons_stand_side_by_side()
        {
            var widths = new System.Collections.Generic.List<float> { 220f, 160f, 160f };
            var xs = MenuPlan.RowXs(widths, MenuPlan.FooterGap);
            for (int i = 1; i < xs.Length; i++)
                Assert.True(xs[i] - widths[i] / 2f >= xs[i - 1] + widths[i - 1] / 2f + MenuPlan.FooterGap - 0.01f, "buttons " + (i - 1) + " and " + i + " overlap");
            Assert.Equal(0f, xs[0] - widths[0] / 2f + (xs[2] + widths[2] / 2f), 3);   // centred
        }

        [Fact]
        public void The_tutorial_is_switched_on_for_the_menu_the_first_ask_and_the_key() => Assert.True(MenuPlan.TutorialOffered);   // FTT-520

        [Fact]
        public void The_pause_menu_ends_with_exit_game() =>
            Assert.Equal(new[] { "Resume", "Restart", "Keys", "Back to menu", "Exit game" }, MenuPlan.Pause);

        // 21 Nov, the web on an iPhone held sideways (about 561 menu units tall): the menu shrinks to fit, never grows on a big screen.
        [Theory]
        // share: the screen's height as a share of the menu's (MenuPlan.ChoicesTall); 0 no screen.
        [InlineData(1.5f, 1f)]
        [InlineData(1f, 1f)]
        [InlineData(0.75f, 0.75f)]
        [InlineData(0.5f, 0.5f)]
        [InlineData(0f, 1f)]
        public void The_start_menu_fits_a_short_screen(float share, float scale) =>
            Assert.Equal(scale, MenuPlan.FitScale(share * MenuPlan.ChoicesTall), 3);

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
