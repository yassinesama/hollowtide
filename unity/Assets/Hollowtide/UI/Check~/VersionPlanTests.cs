using Xunit;

namespace Hollowtide.UI.Check
{
    // Which build is this (13 Nov, Yassine played an old build for an hour): the menu line and the strip stamp.
    public class VersionPlanTests
    {
        [Fact]
        public void The_menu_says_when_and_which_kind()
        {
            Assert.Equal("Build 13 Nov 23:09 · quick", VersionPlan.Menu("2026-11-13T23:09", "quick"));
            Assert.Equal("Build 3 Dec 07:05 · full", VersionPlan.Menu("2026-12-03T07:05:41", "full"));
            Assert.Equal("sim e26fa93", VersionPlan.Sim("e26fa93"));
        }

        // 27 Nov, FTT-355: a game on the online numbers says so.
        [Fact]
        public void The_line_says_live_numbers_when_the_game_runs_on_the_online_file()
        {
            Assert.Equal("sim e26fa93 · live numbers 4b1c2d0", VersionPlan.Sim("e26fa93", "4b1c2d0", true));
            Assert.Equal("sim e26fa93 · content 4b1c2d0", VersionPlan.Sim("e26fa93", "4b1c2d0", false));
        }

        [Fact]
        public void The_strip_stamp_is_short()
        {
            Assert.Equal("13 Nov 23:09 quick", VersionPlan.Strip("2026-11-13T23:09", "quick"));
            Assert.Equal("13 Nov 23:09", VersionPlan.Strip("2026-11-13T23:09", null));
        }

        [Fact]
        public void An_unknown_build_says_so_rather_than_nothing()
        {
            Assert.Equal("Build unknown", VersionPlan.Menu(null, "quick"));
            Assert.Equal("build unknown", VersionPlan.Strip("not a time", null));
            Assert.Equal("", VersionPlan.Sim(null));
        }

        [Fact]
        public void The_editor_and_the_content_commit_read_plainly()
        {
            Assert.Equal("Build: Unity editor", VersionPlan.Menu("editor", null));
            Assert.Equal("editor", VersionPlan.Strip("editor", null));
            Assert.Equal("sim e26fa93 · content 4b1c2d0", VersionPlan.Sim("e26fa93", "4b1c2d0"));
            Assert.Equal("content 4b1c2d0", VersionPlan.Sim(null, "4b1c2d0"));
        }
    }
}
