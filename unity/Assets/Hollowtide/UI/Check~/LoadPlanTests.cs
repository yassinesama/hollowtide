using Xunit;

namespace Hollowtide.UI.Check
{
    // Loading a save (13 Nov, Yassine: an old save replayed 7 nights with no way out): plain words and a real bar.
    public class LoadPlanTests
    {
        [Fact]
        public void An_old_save_says_it_replays_and_which_night()
        {
            var s = new UiLoadState { replaying = true, night = 3, nights = 7, tick = 3000, ticks = 7000 };
            Assert.Equal("This save is from an older version: replaying the game, night 3 of 7", LoadPlan.Doing(s));
            Assert.Equal(3000f / 7000f, LoadPlan.Fill(s), 3);
        }

        [Fact]
        public void The_bridge_numbers_read_as_a_percent_and_the_reason_in_player_words()
        {
            var s = UiLoadState.From(2500, 10000, "replay", "sim_hash_mismatch");
            Assert.Equal("This save is from an older version: replaying the game, 25%", LoadPlan.Doing(s));
            Assert.Equal("The map or the rules changed since this save", LoadPlan.Why("content changed"));
            Assert.Equal("This save cannot be opened as it is", LoadPlan.Why("state_unreadable"));
            Assert.Equal("Reading the save", LoadPlan.Doing(UiLoadState.From(10, 20, "state", null)));
        }

        [Fact]
        public void A_plain_load_reads_the_save_and_has_no_bar_without_numbers()
        {
            Assert.Equal("Reading the save", LoadPlan.Doing(new UiLoadState()));
            Assert.Equal("Reading the save", LoadPlan.Doing(null));
            Assert.Equal(-1f, LoadPlan.Fill(new UiLoadState()));
            Assert.Equal("This save is from an older version: replaying the game", LoadPlan.Doing(new UiLoadState { replaying = true }));
        }
    }
}
