using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 16 Nov, his wave tuning on the abbey: "I want to play, then see how I perform during the night, tweak the numbers and try the night again".
    /// Night trials keeps the game at each dusk; RetryNight brings it back with the wave given; a night result comes at dawn and on defeat; a
    /// defeat waits for a retry; and the run file plays back to the same game.
    /// </summary>
    public class NightTrialsTests
    {
        static MapData Abbey() => MapData.FromFile(Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "maps", "abbey-17nov.json"));   // 18 Nov: the abbey these were written for (content 935181ab moved its rifts)

        static Hollowtide.Game.Sim New() => G.New(map: Abbey(), o: new SimOptions { StartLevel = 2 });

        static void ToNight(Hollowtide.Game.Sim sim, int night)
        {
            while (sim.State.Clock.Day < night) Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            for (int t = 0; t < 20 * 300 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
        }

        static void ToDawn(Hollowtide.Game.Sim sim)
        {
            for (int t = 0; t < 20 * 400 && sim.State.Clock.Phase == Phase.Night && !sim.State.WaitingRetry; t++) sim.Tick();
        }

        static int MapRunners(int night)
        {
            int n = 0;
            foreach (Newtonsoft.Json.Linq.JObject row in (Newtonsoft.Json.Linq.JArray)Abbey().Raw["waves"]["nights"])
                if ((int)row["night"] == night)
                    foreach (var rift in ((Newtonsoft.Json.Linq.JObject)row["byRift"]).Properties())
                        if (rift.Name == "rift_a" || night >= 2)
                            foreach (Newtonsoft.Json.Linq.JObject e in (Newtonsoft.Json.Linq.JArray)rift.Value) if ((string)e["enemy"] == "runner") n += (int)e["count"];
            return n;
        }

        static int Sum(System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, int>> d, string kind) => d.Values.Sum(x => x.TryGetValue(kind, out int n) ? n : 0);

        [Fact]
        public void A_night_gives_its_result_and_a_retry_plays_it_again_from_dusk_with_the_new_wave()
        {
            var sim = New();
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);                     // night 1 is 100 runners since a7ec1f9: the base must hold for the result to come at dawn
            Assert.True(sim.State.CanRetryNight);                                       // 17 Nov: the opening night is kept from the start (was no_night_to_retry)
            ToNight(sim, 1);
            int duskTick = sim.TickCount;
            int buildings = sim.World.Buildings.Count;
            Assert.True(sim.State.CanRetryNight);
            ToDawn(sim);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            var r = sim.State.NightResult;
            Assert.NotNull(r);
            Assert.Equal(1, r.Night);
            Assert.Equal(1, r.Attempt);
            Assert.False(r.Lost);
            Assert.True(Sum(r.Spawned, "runner") >= MapRunners(1), $"night 1: {Sum(r.Spawned, "runner")} runners, the map's {MapRunners(1)} and any day runners still out at dusk");
            Assert.Equal(Sum(r.Spawned, "runner"), Sum(r.Killed, "runner") + Sum(r.Left, "runner"));   // every one ends dead or still out
            Assert.Equal(r.Killed.Values.Sum(k => k.Values.Sum()), r.KillsBy.Values.Sum());              // every kill, of any kind, has its killer (the night may bring more than runners)
            Assert.True(r.Seconds > 0);

            Assert.True(sim.State.CanRetryNight);                                       // the night just ended
            var retry = sim.Apply(new RetryNight("{\"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 5, \"groups\": 1}], \"rift_b\": []}}"));
            Assert.True(retry.Ok, retry.ToString());
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.Clock.Day);
            Assert.Equal(2, sim.State.NightAttempt);
            Assert.True(System.Math.Abs(sim.TickCount - duskTick) <= 1, $"back at dusk: {sim.TickCount} against {duskTick}");
            Assert.Equal(buildings, sim.World.Buildings.Count);
            ToDawn(sim);
            r = sim.State.NightResult;
            Assert.Equal(2, r.Attempt);
            Assert.Equal(5, Sum(r.Spawned, "runner"));
            Assert.Equal("bad_wave", sim.Apply(new RetryNight("{\"byRift\": {\"rift_a\": [{\"enemy\": \"dragonfly\", \"count\": 5}]}}")).Reason);
        }

        [Fact]
        public void A_defeat_in_trials_gives_the_result_waits_and_a_retry_still_works()
        {
            var sim = New();
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            ToNight(sim, 1);
            for (int t = 0; t < 20 * 5; t++) sim.Tick();
            sim.World.GoalRef.Hp = 0;
            sim.Tick();
            Assert.True(sim.State.WaitingRetry);
            Assert.Equal(Outcome.Running, sim.Outcome);
            Assert.True(sim.State.NightResult.Lost);
            int stood = sim.TickCount;
            sim.Tick();
            Assert.Equal(stood, sim.TickCount);                                        // time stands until the retry
            Assert.True(sim.Apply(new RetryNight(null)).Ok);
            Assert.False(sim.State.WaitingRetry);
            Assert.Equal(2, sim.State.NightAttempt);
            Assert.True(sim.State.Hearthfire.Hp > 0);
            sim.Tick();
            Assert.True(sim.TickCount > 0);
        }

        [Fact]
        public void Set_night_wave_changes_a_night_not_yet_begun_and_refuses_the_one_under_way()
        {
            var sim = New();                                                            // night 0 under way
            Assert.Equal("night_started", sim.Apply(new SetNightWave(0, "{\"byRift\": {\"rift_a\": []}}")).Reason);
            Assert.True(sim.Apply(new SetNightWave(2, "{\"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 4}], \"rift_b\": [{\"enemy\": \"bat\", \"count\": 3}]}}")).Ok);
            var wave = sim.ComingWave(2, out _);
            Assert.Equal(4, wave.Where(e => e.Enemy == sim.Content.Tables.FindEnemy("runner")).Sum(e => e.Count));
            Assert.Equal(3, wave.Where(e => e.Enemy == sim.Content.Tables.FindEnemy("bat")).Sum(e => e.Count));
        }

        [Fact]
        public void The_run_file_with_a_retry_plays_back_to_the_same_game()
        {
            var sim = New();
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            ToNight(sim, 1);
            for (int t = 0; t < 20 * 20; t++) sim.Tick();
            Assert.True(sim.Apply(new RetryNight("{\"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 8, \"groups\": 2, \"secondsApart\": 5}], \"rift_b\": []}}")).Ok);
            for (int t = 0; t < 20 * 30; t++) sim.Tick();
            var log = CommandLog.Read(sim.SaveText().Split('\n'));
            var again = New();
            foreach (var (tick, cmd) in log.Commands)
            {
                while (again.TickCount < tick) again.Tick();
                again.Apply(cmd);
            }
            while (again.TickCount < sim.TickCount) again.Tick();
            Assert.Equal(sim.TickCount, again.TickCount);
            Assert.Equal(sim.Hash(), again.Hash());
        }

        /// <summary>ui, the abbey's opening night (16 Nov): trials switched on with the night under way listed 2 kills for 6 deaths. Every death counts.</summary>
        [Fact]
        public void Trials_switched_on_during_the_opening_night_count_every_death()
        {
            var sim = New();
            for (int t = 0; t < 20 * 8; t++) sim.Tick();                                       // some runners are out before the counting starts
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            ToDawn(sim);
            var r = sim.State.NightResult;
            Assert.NotNull(r);
            Assert.Equal(0, r.Night);
            int spawned = r.Spawned.Values.Sum(x => x.Values.Sum()), killed = r.Killed.Values.Sum(x => x.Values.Sum()), left = r.Left.Values.Sum(x => x.Values.Sum());
            Assert.True(spawned > 0 && spawned <= MapRunners(0) + 50, $"{spawned}");                    // those killed before the counting began are not in it
            Assert.Equal(spawned, killed + left);
            Assert.Equal(killed, r.KillsBy.Values.Sum());
        }

        /// <summary>Yassine (16 Nov): "the hero ends up being 'Other' in the list of kills", and "give me the total damage dealt".</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_heros_kills_and_damage_read_as_the_hero_and_the_damage_adds_up(bool sword)
        {
            var sim = New();
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0)).Ok);
            ToNight(sim, 1);
            if (sword) Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            var hero = sim.State.Hero.Pos;
            int runner = sim.Content.Tables.FindEnemy("runner");
            var ids = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 4; i++) ids.Add(sim.World.SpawnEnemy(runner, hero + new Vec2(1.5f + i * 0.5f, 1f), 1));
            for (int t = 0; t < 20 * 30; t++) sim.Tick();
            var r = sim.nightLive ?? sim.State.NightResult;                                    // night 1 under way
            string me = sword ? "hero:sword" : "hero:bow";
            Assert.True(r.KillsBy.TryGetValue(me, out int k) && k > 0, $"kills: {string.Join(", ", r.KillsBy.Select(x => x.Key + " " + x.Value))}");
            Assert.False(r.KillsBy.ContainsKey("other"), $"kills: {string.Join(", ", r.KillsBy.Select(x => x.Key + " " + x.Value))}");
            Assert.True(r.DamageBy[me] > 0);
            Assert.Equal(r.DamageBy.Values.Sum(), r.DamageTotal, 1);
        }

        /// <summary>
        /// 16 Nov (world, regression after 2ebb3e5): trials on from the start, the opening night to its cap, dusk called by hand, night 1 to
        /// dawn, then a retry with night 1's row: it must be back at night 1's dusk on attempt 2, and give its result.
        /// </summary>
        [Fact]
        public void Worlds_retry_after_the_opening_night_goes_back_to_night_ones_dusk()
        {
            var sim = G.New(map: Abbey(), o: new SimOptions { IgnoreFog = true });
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            for (int t = 0; t < 20 * 200 && sim.State.Clock.Phase == Phase.Night; t++) sim.Tick();
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.True(sim.Apply(new DebugSetPhase("Dusk")).Ok);
            var row = "{\"night\": 1, \"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 100, \"groups\": 2}], \"rift_b\": []}}";
            var set = sim.Apply(new SetNightWave(1, row));                                     // world's live link: the row read again at dusk (100 then; 12 at the retry)
            Assert.True(set.Ok, set.ToString());
            for (int t = 0; t < 20 * 120 && sim.State.Clock.Phase != Phase.Night; t++) sim.Tick();
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.Clock.Day);
            int dusk = sim.TickCount;
            ToDawn(sim);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.NightResult.Night);
            Assert.True(sim.State.CanRetryNight);
            var retry = sim.Apply(new RetryNight("{\"night\": 1, \"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 12, \"groups\": 1, \"secondsApart\": 5}], \"rift_b\": []}, \"day\": {\"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 8, \"groups\": 2}], \"rift_b\": []}}}"));
            Assert.True(retry.Ok, retry.ToString());
            Assert.True(System.Math.Abs(sim.TickCount - dusk) <= 1, $"back at dusk: {sim.TickCount} against {dusk}");
            Assert.Equal(2, sim.State.NightAttempt);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.NotNull(sim.State.ToCome);                                                  // world: State's scratch lists came back null from the restore
            Assert.True(sim.State.NightEnemiesLeft >= 0);
            for (int t = 0; t < 20 * 10; t++) sim.Tick();
            Assert.Equal(2, sim.State.NightAttempt);
            ToDawn(sim);
            Assert.Equal(1, sim.State.NightResult.Night);
            Assert.Equal(2, sim.State.NightResult.Attempt);
            Assert.True(Sum(sim.State.NightResult.Spawned, "runner") < 100, $"the retry's 12 runners and the day's leftovers, not the 100 set at dusk: {Sum(sim.State.NightResult.Spawned, "runner")}");
        }

        /// <summary>
        /// 17 Nov (Yassine's run 2026-11-17-115356-abbey: four "Replay this night" on the opening night, all no_night_to_retry): the abbey opens
        /// at night, so no dusk was ever kept. The game before night 0's first wave is kept at the start; a retry during night 0, or after its end
        /// panel, plays night 0 again as attempt 2 with the wave given.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_opening_night_replays_like_any_other(bool afterItsEnd)
        {
            var sim = G.New(map: Abbey(), o: new SimOptions { IgnoreFog = true });
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Equal(0, sim.State.Clock.Day);
            for (int t = 0; t < 5; t++) sim.Tick();                                           // world turns trials on a few ticks in
            Assert.True(sim.Apply(new NightTrials(true)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.State.CanRetryNight);
            if (afterItsEnd)
            {
                ToDawn(sim);
                Assert.Equal(Phase.Day, sim.State.Clock.Phase);
                Assert.Equal(0, sim.State.NightResult.Night);
                Assert.True(sim.State.CanRetryNight);
            }
            else for (int t = 0; t < 20 * 20; t++) sim.Tick();
            var retry = sim.Apply(new RetryNight("{\"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 3, \"groups\": 1}], \"rift_b\": []}}"));
            Assert.True(retry.Ok, retry.ToString());
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Equal(0, sim.State.Clock.Day);
            Assert.True(sim.TickCount <= 1, $"back before the first wave: tick {sim.TickCount}");
            Assert.Equal(2, sim.State.NightAttempt);
            Assert.NotNull(sim.State.ToCome);
            ToDawn(sim);
            var r = sim.State.NightResult;
            Assert.Equal(0, r.Night);
            Assert.Equal(2, r.Attempt);
            Assert.Equal(3, Sum(r.Spawned, "runner"));                                      // the wave given, not the map's 20
        }

        const string Folder = "[{\"night\": 1, \"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 5, \"groups\": 1}], \"rift_b\": []}}, {\"night\": 2, \"byRift\": {\"rift_a\": [{\"enemy\": \"runner\", \"count\": 3, \"groups\": 1}], \"rift_b\": []}}]";

        /// <summary>17 Nov (design, his wave balancing): go to any night this game reached, the folder's waves from that night on, the attempts counted per night.</summary>
        [Fact]
        public void Goto_night_brings_back_an_earlier_dusk_with_the_folders_waves_and_counts_attempts_per_night()
        {
            var sim = New();
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);                     // trials off: the dusks are kept all the same
            ToNight(sim, 1);
            int dusk1 = sim.TickCount;
            ToDawn(sim);
            ToNight(sim, 2);
            Assert.Equal(new[] { 0, 1, 2 }, sim.State.KeptDusks.ToArray());
            Assert.NotNull(sim.DuskState(1));
            Assert.Equal("no_dusk_kept", sim.Apply(new GotoNight(5, null, 0)).Reason);
            Assert.Equal("bad_wave", sim.Apply(new GotoNight(1, "[{\"night\": 1, \"byRift\": {\"rift_a\": [{\"enemy\": \"dragonfly\", \"count\": 5}]}}]", 0)).Reason);

            var go = sim.Apply(new GotoNight(1, Folder, 0));
            Assert.True(go.Ok, go.ToString());
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.Clock.Day);
            Assert.True(System.Math.Abs(sim.TickCount - dusk1) <= 1, $"back at night 1's dusk: {sim.TickCount} against {dusk1}");
            Assert.True(sim.State.NightTrialsOn);
            Assert.Equal(2, sim.State.NightAttempt);                                    // night 1 was played once (trials off), this is its second
            ToDawn(sim);
            var r = sim.State.NightResult;
            Assert.Equal(1, r.Night);
            Assert.Equal(2, r.Attempt);
            Assert.Equal(5, Sum(r.Spawned, "runner"));                                  // the folder's night 1
            ToNight(sim, 2);
            Assert.Equal(2, sim.State.NightAttempt);                                    // night 2 too had been played once
            ToDawn(sim);
            Assert.Equal(3, Sum(sim.State.NightResult.Spawned, "runner"));              // the folder's night 2

            var log = CommandLog.Read(sim.SaveText().Split('\n'));                      // the run file plays back to the same game
            var again = New();
            foreach (var (tick, cmd) in log.Commands)
            {
                while (again.TickCount < tick) again.Tick();
                again.Apply(cmd);
            }
            while (again.TickCount < sim.TickCount) again.Tick();
            Assert.Equal(sim.Hash(), again.Hash());
        }

        [Fact]
        public void Goto_night_to_tonight_plays_on_into_it_counting_the_attempts_of_another_run()
        {
            var sim = New();                                                            // a game loaded at night 1's day, or a new one
            for (int t = 0; t < 20 * 400 && !(sim.State.Clock.Phase == Phase.Day && sim.State.Clock.Day == 1); t++) sim.Tick();
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            var go = sim.Apply(new GotoNight(1, Folder, 3));
            Assert.True(go.Ok, go.ToString());
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);                             // no dusk came back: it plays on
            ToNight(sim, 1);
            Assert.Equal(4, sim.State.NightAttempt);
            Assert.Equal("no_dusk_kept", sim.Apply(new GotoNight(3, null, 0)).Reason);
        }
    }
}
