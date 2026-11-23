#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (Yassine, "Days get shorter night by night": 180, 165, 150 ... 90 s for the days before nights 1 to 9, "after the winter it
    /// resets to summer time"), rules 108: seasons.json "daySecondsByNight" gives the day before each night its own length, and
    /// "daySecondsAfterList" says what comes past its end ("repeat": the list again; "last": its last length). The season's dayScale no longer
    /// sets the day then. Dusk and night lengths are unchanged.
    /// </summary>
    public class DayLengthTests
    {
        readonly ITestOutputHelper output;
        public DayLengthTests(ITestOutputHelper o) { output = o; }

        /// <summary>The length in seconds of each of the first days, the nights cleared at once (no waves), dusk 1 s.</summary>
        List<float> DayLengths(int days, JArray? byNight, string? after, int rules = World.RulesNow)
        {
            var c = G.Content();
            c.Seasons["duskSeconds"] = 1;
            foreach (var season in ((JObject)c.Seasons["seasons"]!).Properties()) ((JObject)season.Value)["dayScale"] = 0.75;
            if (byNight != null) c.Seasons["daySecondsByNight"] = byNight; else c.Seasons.Remove("daySecondsByNight");
            if (after != null) c.Seasons["daySecondsAfterList"] = after;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            var lengths = new List<float>();
            int start = sim.State.Clock.Phase == Phase.Day ? sim.TickCount : -1;
            var was = sim.State.Clock.Phase;
            for (int t = 0; t < SimTime.TicksPerSecond * 2000 && lengths.Count < days; t++)
            {
                sim.Tick();
                var now = sim.State.Clock.Phase;
                if (now == Phase.Day && was != Phase.Day) start = sim.TickCount;
                if (now != Phase.Day && was == Phase.Day && start >= 0) lengths.Add((sim.TickCount - start) / (float)SimTime.TicksPerSecond);
                was = now;
            }
            output.WriteLine($"rules {rules}, by night {byNight?.ToString(Newtonsoft.Json.Formatting.None) ?? "none"}, after {after ?? "none"}: days of " + string.Join(", ", lengths.Select(x => x.ToString("0"))) + " s");
            return lengths;
        }

        static void Near(IEnumerable<float> want, List<float> got)
        {
            var w = want.ToList();
            Assert.Equal(w.Count, got.Count);
            for (int i = 0; i < w.Count; i++) Assert.InRange(got[i], w[i] - 0.2f, w[i] + 0.2f);
        }

        [Fact]
        public void Each_day_takes_its_own_length_and_the_list_starts_again()
        {
            Near(new float[] { 9, 7, 5, 9, 7, 5, 9 }, DayLengths(7, new JArray(9, 7, 5), "repeat"));
        }

        [Fact]
        public void Past_the_list_the_last_length_holds()
        {
            Near(new float[] { 9, 7, 5, 5, 5 }, DayLengths(5, new JArray(9, 7, 5), "last"));
        }

        [Fact]
        public void Without_the_list_or_before_rules_108_the_season_scales_the_day()
        {
            float day = (float)G.Content().Seasons["daySeconds"], scale = 0.75f;   // the test's own scale (23 Nov: content dropped dayScale with the list)
            Assert.InRange(DayLengths(1, null, null)[0], day * scale - 0.2f, day * scale + 0.2f);
            Assert.InRange(DayLengths(1, new JArray(9, 7, 5), "repeat", World.RulesDayByNight - 1)[0], day * scale - 0.2f, day * scale + 0.2f);
        }

        [Fact]
        public void An_unknown_after_word_is_refused()
        {
            var c = G.Content();
            c.Seasons["daySecondsByNight"] = new JArray(9, 7);
            c.Seasons["daySecondsAfterList"] = "forever";
            Assert.Throws<ContentException>(() => GameContent.Build(c, 3, "desktop"));
        }
    }
}
