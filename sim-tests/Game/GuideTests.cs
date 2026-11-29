using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 29 Nov, rules 163 (his in-game guide on the abbey): "guide" advice rows show one after another, each once the row before is done.
    public class GuideTests
    {
        static (Hollowtide.Game.Sim sim, List<string> fired) Guide(int rules)
        {
            var c = G.Content();
            c.Advice = JObject.Parse("{\"advice\": [" +
                "{\"id\": \"g_wait\", \"when\": \"guide\", \"line\": \"a\", \"doneSeconds\": 5}," +
                "{\"id\": \"g_wood\", \"when\": \"guide\", \"line\": \"b\", \"doneStock\": {\"wood\": 500}}," +
                "{\"id\": \"g_last\", \"when\": \"guide\", \"line\": \"c\"}]}");
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            return (sim, new List<string>());
        }

        static void Run(Hollowtide.Game.Sim sim, List<string> fired, int seconds)
        {
            for (int t = 0; t < 20 * seconds; t++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == (int)EventType.AdviceFired) fired.Add(sim.AdviceIdList[ev.Id]);
        }

        [Fact]
        public void Each_guide_row_shows_only_after_the_one_before_is_done()
        {
            var (sim, fired) = Guide(World.RulesNow);
            Run(sim, fired, 2);
            Assert.Equal(new[] { "g_wait" }, fired);                 // the first row at once
            Run(sim, fired, 6);
            Assert.Equal(new[] { "g_wait", "g_wood" }, fired);       // 5 s later the second
            Run(sim, fired, 10);
            Assert.Equal(new[] { "g_wait", "g_wood" }, fired);       // not done: 500 wood not in stock
            Assert.True(sim.Apply(new DebugGive("wood", 600)).Ok);
            Run(sim, fired, 2);
            Assert.Equal(new[] { "g_wait", "g_wood", "g_last" }, fired);
        }

        [Fact]
        public void The_guide_waits_for_the_day()
        {
            // 29 Nov: building advice belongs to the day, and a night tick allocates nothing (GameTests.A_night_tick_allocates_nothing).
            var (sim, _) = Guide(World.RulesNow);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var phases = new List<string>();
            for (int t = 0; t < 20 * 30; t++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == (int)EventType.AdviceFired && sim.AdviceIdList[ev.Id].StartsWith("g_")) phases.Add(sim.State.Clock.Phase.ToString());
            Assert.NotEmpty(phases);                                  // it does show, once the day is back
            Assert.All(phases, p => Assert.Equal("Day", p));
        }

        [Fact]
        public void A_game_before_rules_163_shows_no_guide()
        {
            var (sim, fired) = Guide(World.RulesGuide - 1);
            Run(sim, fired, 10);
            Assert.Empty(fired);
        }
    }
}
