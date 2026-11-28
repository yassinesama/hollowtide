using System;
using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // FTT-442: the small readers behind the screens (the tech tree's branches, the leaderboard's rows, the file parser).
    public class CoverScreensDataTests
    {
        [Fact]
        public void A_tech_branch_is_found_whatever_its_case_and_an_unknown_one_is_minus_one()
        {
            Assert.Equal(0, TechTreePlan.BranchIndex("hero"));
            Assert.Equal(3, TechTreePlan.BranchIndex("FORTRESS"));
            Assert.Equal(-1, TechTreePlan.BranchIndex("magic"));
            Assert.Equal(TechTreePlan.Branches.Length, TechTreePlan.Titles.Length);
        }

        [Fact]
        public void A_leaderboard_row_says_its_place_name_nights_and_clock_and_a_single_night_is_singular()
        {
            var many = new RunLine { name = "Ana", nights = 7, seconds = 120f };
            var one = new RunLine { name = "Bo", nights = 1, seconds = 65f };
            Assert.Equal("1.  Ana  7 nights  2:00", RunBoardPlan.Row(1, many));
            Assert.Equal("2.  Bo  1 night  1:05", RunBoardPlan.Row(2, one));
        }

        [Fact]
        public void A_rank_never_reads_as_beyond_the_count_and_a_bad_date_is_blank()
        {
            Assert.Equal("Rank 3 of 12", RunBoardPlan.RankWords(3, 12));
            Assert.Equal("Rank 5 of 5", RunBoardPlan.RankWords(5, 2));
            Assert.Equal("21 Nov", RunBoardPlan.Day("2026-11-21T10:00:00Z"));
            Assert.Equal("", RunBoardPlan.Day("not a date"));
        }

        [Fact]
        public void The_parser_reads_escaped_text_in_a_string()
        {
            var o = MiniJson.Obj(MiniJson.Parse("{\"a\":\"x\\ny\\t\\u0041\\\"\"}"));
            Assert.Equal("x\ny\tA\"", MiniJson.Str(o, "a"));
        }

        [Fact]
        public void A_broken_file_reads_as_nothing_and_never_crashes_the_screen()
        {
            Assert.Null(MiniJson.Parse("{\"a\":1 \"b\":2}"));
            Assert.Null(MiniJson.Parse("[1 2]"));
            Assert.Null(MiniJson.Parse("{\"a\":"));
            Assert.Null(MiniJson.Parse(""));
        }
    }
}
