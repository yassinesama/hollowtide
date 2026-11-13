using Xunit;

namespace Hollowtide.UI.Check
{
    // The guided start's missions (12 Nov, Yassine): big for 1.5 s, a glide into the log, a tick when done,
    // the next one after; one popup at a time.
    public class MissionPlanTests
    {
        [Fact]
        public void A_changed_instruction_flashes_gold_then_goes_plain()
        {
            Assert.Equal(0f, MissionPlan.Flash(-1f));
            Assert.True(MissionPlan.Flash(MissionPlan.FlashSeconds * 0.25f) > 0.8f);
            Assert.True(MissionPlan.Flash(MissionPlan.FlashSeconds * 0.75f) > 0.5f);
            Assert.Equal(0f, MissionPlan.Flash(MissionPlan.FlashSeconds));
            Assert.Equal(0f, MissionPlan.Flash(10f));
        }

        [Fact]
        public void A_mission_arriving_at_dusk_shows_big_while_the_dusk_banner_stays()
        {
            var p = new MissionPlan();
            // The dusk banner came up 20 s ago and is still on: it holds nothing.
            p.Update(0f, true, 4, "Hold until dawn", 0, 0, false, MissionPlan.PopupHolds(false, true, 20f));
            Assert.Equal(MissionPlan.Phase.Big, p.Now);
            // Its first seconds still hold one, and a toast does too.
            Assert.True(MissionPlan.PopupHolds(false, true, 1f));
            Assert.True(MissionPlan.PopupHolds(true, false, 0f));
            Assert.False(MissionPlan.PopupHolds(false, false, 0f));
            var q = new MissionPlan();
            q.Update(0f, true, 4, "Hold until dawn", 0, 0, false, MissionPlan.PopupHolds(false, true, 1f));
            Assert.Equal(MissionPlan.Phase.Waiting, q.Now);
            q.Update(3f, true, 4, "Hold until dawn", 0, 0, false, MissionPlan.PopupHolds(false, true, 4f));
            Assert.Equal(MissionPlan.Phase.Big, q.Now);
        }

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
            Assert.Equal(MissionPlan.Phase.Ticked, p.Now);
            p.Update(5.5f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Ticked, p.Now);     // the tick stays its 2.5 s
            p.Update(5.7f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Big, p.Now);
            Assert.Equal("Belt", p.Text);
        }

        [Fact]
        public void A_mission_done_at_once_still_shows_3_s_and_its_tick()
        {
            var p = new MissionPlan();
            p.Update(0f, true, 0, "Camp", 0, 0, false, false);
            p.Update(0.1f, true, 0, "Camp", 0, 0, true, false);      // its step passed at once
            p.Update(0.2f, true, 1, "Belt", 0, 0, false, false);     // and the next mission came
            p.Update(1.6f, true, 1, "Belt", 0, 0, false, false);
            p.Update(2.2f, true, 1, "Belt", 0, 0, false, false);     // docked
            p.Update(2.3f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Ticked, p.Now);          // it ticks before Belt shows
            p.Update(4.7f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Ticked, p.Now);
            p.Update(4.9f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Big, p.Now);              // 4.9 s on screen, at least 3
        }

        [Fact]
        public void The_steps_own_minimum_holds_a_mission_longer()
        {
            var p = new MissionPlan { MinShowSeconds = 8f };
            p.Update(0f, true, 0, "Camp", 0, 0, false, false);
            p.Update(2f, true, 0, "Camp", 0, 0, false, false);
            p.Update(3f, true, 0, "Camp", 0, 0, true, false);
            p.Update(3.1f, true, 1, "Belt", 0, 0, false, false);
            p.Update(6f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Ticked, p.Now);
            p.Update(8.1f, true, 1, "Belt", 0, 0, false, false);
            Assert.Equal(MissionPlan.Phase.Big, p.Now);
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
