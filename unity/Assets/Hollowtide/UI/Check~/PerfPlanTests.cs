using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The performance numbers (14 Nov, Yassine): limits, rolling frame times and the lines.
    public class PerfPlanTests
    {
        [Fact]
        public void Numbers_turn_orange_then_red_past_the_limits()
        {
            Assert.Equal(PerfPlan.Level.Fine, PerfPlan.Frame(16.6f));
            Assert.Equal(PerfPlan.Level.Orange, PerfPlan.Frame(25f));
            Assert.Equal(PerfPlan.Level.Red, PerfPlan.Frame(40f));
            Assert.Equal(PerfPlan.Level.Orange, PerfPlan.Memory(2100f));
            Assert.Equal(PerfPlan.Level.Fine, PerfPlan.Memory(900f));
            Assert.Equal(PerfPlan.Level.Red, PerfPlan.Sim(true));
        }

        [Fact]
        public void Frames_keep_the_average_and_the_worst()
        {
            var f = new PerfPlan.Frames(4);
            foreach (var ms in new[] { 10f, 20f, 30f, 40f, 50f }) f.Add(ms);   // the 10 falls out
            Assert.Equal(35f, f.Average, 3);
            Assert.Equal(50f, f.Worst, 3);
        }

        [Fact]
        public void Every_line_has_words_and_a_plain_tip()
        {
            var f = new PerfPlan.Frames();
            f.Add(16f);
            var lines = PerfPlan.Lines(f, 900f, 120f, true, 3f, 9f, 4f, 240, 12, 80, 2500, "belts 3.1 ms");
            Assert.Equal(7, lines.Count);   // frames, frame time, sim, items, buildings, slowest part, memory
            Assert.Contains("late", lines[2].words);
            Assert.Equal(PerfPlan.Level.Red, lines[2].level);
            foreach (var l in lines) { Assert.False(string.IsNullOrEmpty(l.words)); Assert.False(string.IsNullOrEmpty(l.tip)); }
            // No sample from the game yet: one waiting line in their place.
            Assert.Contains(PerfPlan.Lines(f, 900f, 120f, false, 0f, 0f, 0f, 0, 0, 0, 0, null), l => l.words.Contains("waiting"));
        }
    }
}
