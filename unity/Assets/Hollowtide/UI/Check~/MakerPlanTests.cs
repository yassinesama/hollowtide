using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // Makers that make sense (10 Nov): stocks, stall words, the barracks queue.
    public class MakerPlanTests
    {
        static string Name(string item) => item == "coal" ? "coal" : item;

        [Fact]
        public void Stocks_read_count_over_cap()
        {
            Assert.Equal("7/10", MakerPlan.Stock(7, 10));
            Assert.Equal("7", MakerPlan.Stock(7, 0));
            Assert.True(MakerPlan.Full(10, 10));
            Assert.False(MakerPlan.Full(9, 10));
            Assert.False(MakerPlan.Full(3, 0));
        }

        [Fact]
        public void Stall_words_are_plain()
        {
            Assert.Equal("Output full", MakerPlan.Stall("output_full", null, Name));
            Assert.Equal("Waiting for coal", MakerPlan.Stall("no_input", new Dictionary<string, int> { ["coal"] = 2 }, Name));
            Assert.Equal("Waiting for its inputs", MakerPlan.Stall("no_input", null, Name));
            Assert.Equal("At the unit cap", MakerPlan.Stall("unit_cap", null, Name));
            Assert.Equal("Paused", MakerPlan.Stall("paused", new Dictionary<string, int> { ["coal"] = 2 }, Name));
            // Running: no words; a short item still says what it waits for.
            Assert.Null(MakerPlan.Stall(null, null, Name));
            Assert.Equal("Waiting for coal", MakerPlan.Stall("none", new Dictionary<string, int> { ["coal"] = 1 }, Name));
            Assert.Equal("Stopped", MakerPlan.Stall("something_new", null, Name));
        }

        [Fact]
        public void The_queue_shows_five_and_counts_the_rest()
        {
            var q = MakerPlan.Queue(new List<string> { "archer", "knight", "archer", "archer", "knight", "archer", "knight" });
            Assert.Equal(5, q.shown.Count);
            Assert.Equal(2, q.more);
            Assert.Empty(MakerPlan.Queue(null).shown);
        }

        [Fact]
        public void Rectangles_wrap_to_the_card()
        {
            Assert.Equal(4, MakerPlan.PerRow(230f));
            Assert.Equal(1, MakerPlan.PerRow(10f));
        }
    }
}
