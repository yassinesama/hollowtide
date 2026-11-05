using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class SaveTests
    {
        static string Small()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7);
            G.Run(sim, 40);
            sim.Apply(new HeroMove(new Vec2(5, 5)));
            G.Run(sim, 40);
            return sim.SaveText();
        }

        [Fact]
        public void A_two_night_run_resumed_from_its_save_ends_with_the_same_hash()
        {
            var keep = new SimOptions { FireCannotGoOut = true };                               // so the run lasts two nights whatever the bot manages
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7, keep);
            var bot = new Bot(sim);
            while (sim.State.Clock.Day < 3 && sim.Outcome == Outcome.Running) { bot.Step(); sim.Tick(); }
            Assert.Equal(3, sim.State.Clock.Day);
            string save = sim.SaveText();
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), save, keep);
            Assert.False(back.ResumeDiffers);
            Assert.Equal(sim.TickCount, back.TickCount);
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.Equal(save, back.SaveText());                                                // a save of a resumed run is the same save
            for (int i = 0; i < 400; i++) { sim.Tick(); back.Tick(); }
            Assert.Equal(sim.Hash(), back.Hash());                                              // and it goes on the same
        }

        [Fact]
        public void A_save_runs_on_past_its_last_command()
        {
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), Small());
            Assert.Equal(80, back.TickCount);
            Assert.False(back.ResumeDiffers);
        }

        [Fact]
        public void A_plain_run_log_resumes_to_its_last_command()
        {
            string[] lines = Small().Split('\n');
            string log = lines[0] + "\n" + lines[1] + "\n";
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), log);
            Assert.Equal(40, back.TickCount);
            Assert.False(back.ResumeDiffers);
        }

        [Fact]
        public void A_last_line_cut_by_a_crash_is_dropped()
        {
            string[] lines = Small().Split('\n');
            string cut = lines[0] + "\n" + lines[1] + "\n" + lines[2].Substring(0, 6);
            Assert.Equal(40, Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), cut).TickCount);
        }

        [Fact]
        public void A_save_that_no_longer_plays_the_same_says_so()
        {
            string[] lines = Small().Split('\n');
            string other = lines[0] + "\n" + lines[2].Replace("\"hash\":\"", "\"hash\":\"0") + "\n";
            Assert.True(Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), other).ResumeDiffers);
        }

        [Fact]
        public void A_save_of_another_map_or_no_save_is_refused()
        {
            var hold = MapData.FromFile(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            Assert.Throws<ContentException>(() => Hollowtide.Game.Sim.Resume(hold, G.Content(), Small()));
            Assert.Throws<ContentException>(() => Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), ""));
            Assert.Throws<ContentException>(() => Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), "{\"seed\":1}\n{\"tick\":1,\"cmd\":\"Nothing\"}\n"));
        }

        [Fact]
        public void A_tutorial_save_comes_back_as_a_tutorial()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { Tutorial = true });
            G.Run(sim, 40);
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), sim.SaveText());
            Assert.True(back.State.Tutorial.Active);
            Assert.False(back.ResumeDiffers);
        }
    }
}
