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

        [OffFact, Trait("speed", "slow")]  // 79 s: the whole-game check, run once a day (the fast set before each commit skips it: --filter speed!=slow)
        public void A_two_night_run_resumed_from_its_save_ends_with_the_same_hash()
        {
            var keep = TestGame.Options(so => so.FireCannotGoOut = true);                               // so the run lasts two nights whatever the bot manages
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
        public void A_save_with_no_commands_on_mountain_hold_resumes_on_that_map_with_the_same_hash()
        {
            string text = System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            var web = TestGame.Options(so => { so.MaxRing = 0; so.Profile = "web"; });
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(text, "maps/mountain-hold"), G.Content(), 12345678901234567890UL, web);
            for (int i = 0; i < 197; i++)
            {
                sim.Tick();
                var s = sim.State;                                                              // what the screen reads every tick
                Assert.NotNull(s.EnemyRoad);
                Assert.NotNull(s.NextNight);
                Assert.True(s.Clock.Tick >= 0 && s.Hearthfire.Hp > 0 && s.Hero.Hp > 0 && s.Enemies.High >= 0);
            }
            string save = sim.SaveText();
            var log = CommandLog.Read(save.Split('\n'));
            Assert.Equal("mountain-hold.json", log.Map);
            Assert.Empty(log.Commands);
            var back = Hollowtide.Game.Sim.Resume(MapData.FromJson(text, "maps/mountain-hold"), G.Content(), save, web);
            Assert.False(back.ResumeDiffers);
            Assert.Equal(197, back.TickCount);
            Assert.Equal(sim.Hash(), back.Hash());
        }

        [Fact]
        public void A_map_read_under_the_wrong_key_saves_the_wrong_name_and_resumes_differing()
        {
            // The web bug of 5 Nov: Mountain hold read with the old default key, so its save named first.json and came back on the first map.
            string text = System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            var web = TestGame.Options(so => { so.MaxRing = 0; so.Profile = "web"; });
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(text, "maps/first"), G.Content(), 1, web);
            G.Run(sim, 197);
            string save = sim.SaveText();
            Assert.Equal("first.json", CommandLog.Read(save.Split('\n')).Map);
            Assert.True(Hollowtide.Game.Sim.Resume(G.Map(), G.Content(), save, web).ResumeDiffers);
        }

        [Fact]
        public void A_ring_patch_for_the_first_map_stays_off_mountain_hold()
        {
            var map = MapData.FromFile(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, TestGame.Options(so => so.MaxRing = 0));
            Assert.Empty(sim.Map.Ruins);                                                        // the patch brings two ruins of the first map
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
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.ContentWithFirstNight(), 1, TestGame.Options(so => { so.Tutorial = true; so.GuidedId = "first-night"; }));
            G.Run(sim, 40);
            var back = Hollowtide.Game.Sim.Resume(G.Map(), G.ContentWithFirstNight(), sim.SaveText());
            Assert.True(back.State.Tutorial.Active);
            Assert.False(back.ResumeDiffers);
        }
    }
}
