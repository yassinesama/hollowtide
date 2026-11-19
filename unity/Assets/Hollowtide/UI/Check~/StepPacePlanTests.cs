using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class StepPacePlanTests
    {
        static void Run(StepPacePlan p, float from, float to, bool active, string key, bool done = false)
        {
            for (float t = from; t <= to + 1e-4f; t += 0.1f) p.Update(t, active, key, key + " words", null, 0, 6, done);
        }

        [Fact]
        public void A_step_done_fast_still_shows_four_seconds_then_done_then_the_next()
        {
            var p = new StepPacePlan();
            Run(p, 0f, 1f, true, "a");
            Assert.Equal(StepPacePlan.Look.Showing, p.Now);
            Run(p, 1.1f, 3f, true, "b");   // the game passed a at 1 s
            Assert.Equal("a", p.Head.key);
            Assert.Equal(StepPacePlan.Look.Showing, p.Now);
            Run(p, 3.1f, 4.6f, true, "b");  // a shown from 0.5 s: done from 4.5 s
            Assert.Equal(StepPacePlan.Look.Done, p.Now);
            Run(p, 4.7f, 6.2f, true, "b");
            Assert.Equal("b", p.Head.key);
            Assert.Equal(StepPacePlan.Look.Showing, p.Now);
            Assert.Equal("a", p.Previous.key);
        }

        [Fact]
        public void A_step_already_true_is_skipped_without_a_flash()
        {
            var p = new StepPacePlan();
            Run(p, 0f, 0.2f, true, "a");
            Assert.Equal(StepPacePlan.Look.Wait, p.Now);
            Run(p, 0.3f, 2f, true, "b");     // a lasted 0.3 s: skipped
            Assert.Equal("b", p.Head.key);
            Assert.Null(p.Previous);
        }

        [Fact]
        public void Done_says_its_sound_once_and_the_end_clears_the_card()
        {
            var p = new StepPacePlan();
            int done = 0, fresh = 0;
            for (float t = 0f; t < 12f; t += 0.1f)
            {
                p.Update(t, t < 6f, "a", "words", null, 0, 1, false);
                if (p.Event == "step_done") done++;
                if (p.Event == "step_new") fresh++;
            }
            Assert.Equal(1, done);
            Assert.Equal(1, fresh);
            Assert.Equal(StepPacePlan.Look.None, p.Now);
        }
    }
}
