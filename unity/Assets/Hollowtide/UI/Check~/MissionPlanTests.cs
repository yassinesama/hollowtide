using Xunit;

namespace Hollowtide.UI.Check
{
    // The guided start's missions (12 Nov, Yassine): big for 1.5 s, a glide into the log, a tick when done,
    // the next one after; one popup at a time.
    public class MissionPlanTests
    {
        [Fact]
        public void A_mission_shows_big_then_docks_with_its_count()
        {
            var p = new MissionPlan();
            p.Update(0f, true, 0, "Build 3 towers", 0, 3, false, false);
            Assert.Equal(MissionPlan.Phase.Big, p.Now);
            p.Update(1.4f, true, 0, "Build 3 towers", 0, 3, false, false);
            Assert.Equal(MissionPlan.Phase.Big, p.Now);
            p.Update(1.5f, true, 0, "Build 3 towers", 0, 3, false, false);
            Assert.True(p.BigShown >= MissionPlan.BigSeconds);
            p.Update(2.2f, true, 0, "Build 3 towers", 1, 3, false, false);
            Assert.Equal(MissionPlan.Phase.Docked, p.Now);
            Assert.Equal("Build 3 towers 1/3", p.LogLine);
        }

        [Fact]
        public void Done_ticks_then_the_next_comes_big()
        {
            var p = new MissionPlan();
            p.Update(0f, true, 0, "Camp", 0, 0, false, false);
            p.Update(2f, true, 0, "Camp", 0, 0, false, false);   // big over, the glide starts
            p.Update(3f, true, 0, "Camp", 0, 0, false, false);   // docked
            Assert.Equal(MissionPlan.Phase.Docked, p.Now);
            p.Update(3.1f, true, 0, "Camp", 0, 0, true, false);
            Assert.Equal(MissionPlan.Phase.Ticked, p.Now);
            p.Update(3.5f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Ticked, p.Now);     // the tick stays its second
            p.Update(4.2f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Big, p.Now);
            Assert.Equal("Belt", p.Text);
        }

        [Fact]
        public void One_popup_at_a_time()
        {
            var p = new MissionPlan();
            p.Update(0f, true, 0, "Camp", 0, 0, false, otherPopup: true);
            Assert.Equal(MissionPlan.Phase.Waiting, p.Now);
            p.Update(1f, true, 0, "Camp", 0, 0, false, otherPopup: false);
            Assert.Equal(MissionPlan.Phase.Big, p.Now);
            Assert.True(p.HoldsOthers);
        }

        [Fact]
        public void No_count_shows_the_words_alone() => Assert.Equal("Camp", MissionPlan.Line("Camp", 0, 0));
    }
}
