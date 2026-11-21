using System;
using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The leaderboard (21 Nov, card leaderboard): order, ties, rank, the name, the file both ways.
    public class RunBoardPlanTests
    {
        static RunLine L(string id, int nights, float seconds, int fire = 0, string device = "me", string date = "2026-11-21T10:00:00Z")
            => new RunLine { runId = id, nights = nights, seconds = seconds, fireHp = fire, device = device, name = id, date = date };

        [Fact]
        public void More_nights_win_then_seconds_then_fire()
        {
            var sorted = RunBoardPlan.Sorted(new[] { L("a", 7, 30), L("b", 8, 5), L("c", 7, 120), L("d", 7, 30, 400) });
            Assert.Equal(new[] { "b", "c", "d", "a" }, sorted.ConvertAll(r => r.runId).ToArray());
        }

        [Fact]
        public void A_full_tie_keeps_the_older_run_first()
        {
            var sorted = RunBoardPlan.Sorted(new[] { L("new", 5, 10, 0, "me", "2026-11-21T12:00:00Z"), L("old", 5, 10, 0, "me", "2026-11-20T12:00:00Z") });
            Assert.Equal("old", sorted[0].runId);
        }

        [Fact]
        public void Rank_counts_the_better_runs_and_itself_once()
        {
            var run = L("x", 7, 60);
            var all = new List<RunLine> { L("a", 9, 0), L("b", 7, 61), L("c", 3, 0), run };
            Assert.Equal(3, RunBoardPlan.Rank(all, run));
            Assert.Equal("Rank 3 of 4", RunBoardPlan.RankWords(3, all.Count));
            Assert.Equal(1, RunBoardPlan.Rank(new List<RunLine>(), run));
        }

        [Fact]
        public void Sending_a_run_again_replaces_it()
        {
            var first = L("x", 4, 10);
            var renamed = L("x", 4, 10); renamed.name = "Ana";
            var l = RunBoardPlan.Put(RunBoardPlan.Put(new[] { L("a", 2, 0) }, first), renamed);
            Assert.Equal(2, l.Count);
            Assert.Equal("Ana", l.Find(r => r.runId == "x").name);
        }

        [Fact]
        public void The_lit_line_is_this_devices_best()
        {
            var sorted = RunBoardPlan.Sorted(new[] { L("other", 9, 0, 0, "them"), L("mine-low", 2, 0), L("mine-best", 6, 0) });
            Assert.Equal("mine-best", RunBoardPlan.BestOf(sorted, "me").runId);
            Assert.Null(RunBoardPlan.BestOf(sorted, "nobody"));
        }

        [Fact]
        public void The_name_is_cleaned()
        {
            Assert.Equal("Keeper", RunBoardPlan.CleanName("   "));
            Assert.Equal("Keeper", RunBoardPlan.CleanName(null));
            Assert.Equal("Ana", RunBoardPlan.CleanName("  An\na "));
            Assert.Equal(16, RunBoardPlan.CleanName("a very long name for a board").Length);
        }

        [Fact]
        public void The_file_reads_back_what_it_wrote()
        {
            var r = L("x", 7, 120.5f, 340); r.name = "Ana \"the\" keeper"; r.map = "abbey"; r.build = "21 Nov 18:00 quick";
            r.cause = "ram"; r.killed = 142; r.built = 23; r.minutes = 41.5f;
            var (device, last, runs) = RunBoardPlan.FromJson(RunBoardPlan.ToJson("dev1", "Ana", new[] { r }));
            Assert.Equal("dev1", device);
            Assert.Equal("Ana", last);
            var b = Assert.Single(runs);
            Assert.Equal(r.name, b.name); Assert.Equal(7, b.nights); Assert.Equal(120.5f, b.seconds); Assert.Equal(340, b.fireHp);
            Assert.Equal("ram", b.cause); Assert.Equal(142, b.killed); Assert.Equal(23, b.built); Assert.Equal(41.5f, b.minutes);
            Assert.Equal("abbey", b.map); Assert.Equal("21 Nov 18:00 quick", b.build);
        }

        [Fact]
        public void A_broken_file_is_an_empty_board()
        {
            Assert.Empty(RunBoardPlan.FromJson("{not json").runs);
            Assert.Empty(RunBoardPlan.FromJson(null).runs);
            Assert.Null(RunBoardPlan.FromJson("").device);
        }

        [Fact]
        public void Only_a_lost_endless_real_run_counts()
        {
            var s = new UiRunScore { nightsSurvived = 3 };
            Assert.True(RunBoardPlan.Counts(s, 0, false, true));
            Assert.False(RunBoardPlan.Counts(null, 0, false, true));
            Assert.False(RunBoardPlan.Counts(new UiRunScore { won = true }, 0, false, true));
            Assert.False(RunBoardPlan.Counts(s, 6, false, true));    // a map with a last night
            Assert.False(RunBoardPlan.Counts(s, 0, true, true));     // the tutorial
            Assert.False(RunBoardPlan.Counts(s, 0, false, false));   // a test map
        }

        [Fact]
        public void The_line_comes_from_the_rules_score()
        {
            var s = new UiRunScore { nightsSurvived = 7, secondsInLastNight = 120, fireHpAtLastDawn = 300, cause = "ram", killed = 142, built = 23, secondsPlayed = 2460 };
            var l = RunBoardPlan.FromScore(s, "id", "  Ana ", "abbey", "b", new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Utc));
            Assert.Equal("Ana", l.name); Assert.Equal(7, l.nights); Assert.Equal(41f, l.minutes); Assert.Equal("2026-11-21T10:00:00Z", l.date);
            Assert.Equal("7 nights, 2:00 into night 8", RunBoardPlan.Held(l));
            Assert.Equal("Put out by a ram. 142 monsters killed, 23 buildings built, 41 minutes played.", RunBoardPlan.Summary(l, k => "a " + k));
            l.cause = null; l.killed = 1; l.built = 1; l.minutes = 1;
            Assert.Equal("1 monster killed, 1 building built, 1 minute played.", RunBoardPlan.Summary(l, null));
            // 21 Nov, the proof run lost in 21 s and read "0 minutes played".
            l.minutes = 0.35f;
            Assert.Equal("1 monster killed, 1 building built, under a minute played.", RunBoardPlan.Summary(l, null));
        }
    }
}
