using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The replay viewer (13 Nov, Yassine): keys 1 to 5 are speeds 1, 2, 3, 5, 10; marks sit where their tick is;
    // jumps stay inside the game; the numbers panel lists kills most first.
    public class ReplayPlanTests
    {
        [Theory]
        [InlineData(1, 1)] [InlineData(2, 2)] [InlineData(3, 3)] [InlineData(4, 5)] [InlineData(5, 10)] [InlineData(6, 0)] [InlineData(0, 0)]
        public void Keys_one_to_five_pick_the_speeds(int key, int speed) => Assert.Equal(speed, ReplayPlan.SpeedOfKey(key));

        [Fact]
        public void A_mark_sits_where_its_tick_is_and_a_click_asks_for_that_tick()
        {
            Assert.Equal(0.25f, ReplayPlan.At(250, 1000));
            Assert.Equal(1f, ReplayPlan.At(2000, 1000));
            Assert.Equal(0f, ReplayPlan.At(5, 0));
            Assert.Equal(250, ReplayPlan.TickAt(0.25f, 1000));
            Assert.Equal(1000, ReplayPlan.TickAt(1.4f, 1000));
        }

        [Fact]
        public void A_jump_stays_inside_the_game()
        {
            Assert.Equal(400, ReplayPlan.Jump(200, 1000, 20f, 10f));
            Assert.Equal(0, ReplayPlan.Jump(100, 1000, 20f, -10f));
            Assert.Equal(1000, ReplayPlan.Jump(950, 1000, 20f, 10f));
        }

        [Theory]
        [InlineData("yassine-valley-14", 14)] [InlineData("newcomer-mountain-hold-1", 1)] [InlineData("odd", -1)] [InlineData("", -1)]
        public void The_seed_is_the_number_at_the_end_of_the_id(string id, int seed) => Assert.Equal(seed, ReplayPlan.Seed(id));

        // 13 Nov, Yassine could not find yassine-valley-14 among twenty rows that all read alike.
        [Fact]
        public void The_list_names_each_seed_puts_playable_first_and_groups_by_bot_and_map()
        {
            ReplayPlan.Game G(string id, string who, string map, bool ok = true) => new ReplayPlan.Game { id = id, personality = who, map = map, reached = "night 4, Hearthfire lost", why = "best 1 of 20 for " + who + " on " + map, playable = ok, notPlayable = ok ? null : "made on build 812" };
            var rows = ReplayPlan.ListRows(new List<ReplayPlan.Game>
            {
                G("yassine-valley-14", "yassine", "valley"),
                G("newcomer-mountain-hold-1", "newcomer", "mountain-hold"),
                G("yassine-valley-old-3", "yassine", "valley", false),
                G("yassine-valley-1", "yassine", "valley"),
            });
            var lines = rows.ConvertAll(r => (r.heading ? "# " : "") + r.title);
            Assert.Equal(new[]
            {
                "# newcomer on mountain-hold", "newcomer, mountain-hold, seed 1",
                "# yassine on valley", "yassine, valley, seed 1", "yassine, valley, seed 14",
                "# " + ReplayPlan.OldBuildHead, "yassine, valley, seed 3",
            }, lines);
            Assert.Equal("best 1 of 20 for yassine on valley", rows[3].why);
            Assert.Equal("night 4, Hearthfire lost", rows[3].reached);
            Assert.Equal("made on build 812", rows[6].why);
            Assert.False(rows[6].playable);
        }

        // 23 Nov, Yassine: at a film's end he could not click anything. The last frame says so and offers to watch again.
        [Theory]
        [InlineData(37600, 37600, true)]
        [InlineData(37599, 37600, false)]
        [InlineData(0, 0, false)]   // not loaded yet: no end
        public void The_last_frame_is_the_end(int tick, int ticks, bool over) => Assert.Equal(over, ReplayPlan.Over(tick, ticks));

        // 23 Nov, design: a film of an older shape is greyed in the list with a short plain line, never the reader's error.
        [Fact]
        public void An_older_film_is_greyed_with_a_plain_line()
        {
            var rows = ReplayPlan.ListRows(new List<ReplayPlan.Game> { new ReplayPlan.Game { id = "film:a", personality = "bot", map = "valley", playable = false, notPlayable = ReplayPlan.OlderFilm } });
            var row = rows.Find(r => r.id == "film:a");
            Assert.False(row.playable);
            Assert.Equal("Recorded by an older version of the game", row.why);
        }

        // 24 Nov, his iPhone sideways: a long name ran over the next column. Columns are shares of the row and never touch.
        [Fact]
        public void A_rows_columns_stay_apart_inside_the_row()
        {
            var c = ReplayPlan.Columns;
            Assert.Equal(3, c.Length);
            Assert.True(c[0].from >= 0f && c[c.Length - 1].to <= 1f);
            for (int i = 0; i < c.Length; i++) Assert.True(c[i].from < c[i].to);
            for (int i = 1; i < c.Length; i++) Assert.True(c[i - 1].to < c[i].from);
            Assert.True(ReplayPlan.RowTextMin * 2 <= ReplayPlan.RowHeight);   // two lines of the smallest text fit
        }

        [Theory]
        [InlineData("Blank none", "abbey", "Blank none, abbey, lost night 6", "lost night 6")]
        [InlineData("Average bot", "abbey", "Average bot, abbey, lost night 1", "lost night 1")]
        [InlineData("yassine", "valley", "night 4, Hearthfire lost", "night 4, Hearthfire lost")]
        [InlineData("yassine", "", "yassine, lost night 2", "lost night 2")]
        public void The_reached_line_does_not_repeat_the_name(string who, string map, string reached, string shown) =>
            Assert.Equal(shown, ReplayPlan.Reached(new ReplayPlan.Game { personality = who, map = map, reached = reached }));

        // 24 Nov, his phone sideways: the panels covered the film. A clean view: a slim bar that fades and comes back on a tap.
        [Fact]
        public void The_slim_bar_is_at_most_twelve_percent_of_a_sideways_phone() => Assert.True(ReplayPlan.SlimBarHeight <= 0.12f * 561f);

        [Theory]
        [InlineData(0f, true, true)] [InlineData(2.9f, true, true)] [InlineData(3.1f, true, false)] [InlineData(60f, false, true)]   // paused: stays
        public void The_slim_bar_fades_three_seconds_after_a_touch_while_playing(float since, bool playing, bool shown) =>
            Assert.Equal(shown, ReplayPlan.BarShown(since, playing));

        [Theory]
        [InlineData(1, 2)] [InlineData(2, 3)] [InlineData(3, 5)] [InlineData(5, 10)] [InlineData(10, 1)] [InlineData(7, 1)]
        public void One_speed_button_cycles_the_five_speeds(int now, int next) => Assert.Equal(next, ReplayPlan.NextSpeed(now));

        [Fact]
        public void The_slim_top_line_says_time_monsters_fire_and_pile()
        {
            Assert.Equal("Night 3 of 12  ·  1:20 left  ·  14 monsters  ·  fire 480/500  ·  wood 120",
                ReplayPlan.SlimTop(true, 3, 12, 80f, 14, 479.5f, 500f, "wood 120"));
            Assert.Equal("Day 2  ·  fire 500/500", ReplayPlan.SlimTop(false, 2, 0, 0f, -1, 500f, 500f, ""));
        }

        [Fact]
        public void The_end_names_both_ways_out()
        {
            Assert.Contains("over", ReplayPlan.OverWords);
            Assert.Contains(ReplayPlan.WatchAgain, ReplayPlan.OverWords);
            Assert.Contains("Back to list", ReplayPlan.OverWords);
        }

        [Fact]
        public void Time_reads_minutes_and_seconds() => Assert.Equal("4:05 / 31:20", ReplayPlan.Time(4900, 37600, 20f));

        [Fact]
        public void The_numbers_list_kills_most_first()
        {
            var kills = new Dictionary<string, int> { ["hero"] = 3, ["arrow_tower"] = 41, ["catapult"] = 0 };
            Assert.Equal(new[] { "Night 4", "Hearthfire 312 of 500", "arrow_tower 41", "hero 3" }, ReplayPlan.Lines(4, 311.2f, 500f, kills, null));
            Assert.Equal("No kills yet", ReplayPlan.Lines(1, 500, 500, null, null)[2]);
        }
    }
}
