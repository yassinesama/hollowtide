using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 16 Nov, night trials (sim da11eec): what the screen and the live/ files read of sim's trials, copied on the sim's own thread twice a
    /// second (the sim may tick on its thread: its State is never read from the main one). NightTrials(true) goes to the sim at each run
    /// start when the game reads its maps from his folder (ContentSource.RepoMaps: his Mac, never a test run or a shipped app).
    /// </summary>
    public static class NightTrialsView
    {
        public sealed class Copy
        {
            public bool On, CanRetry, Waiting;
            public int Attempt = 1, NextNight;
            /// <summary>The last result as JSON for live/results.json (sim's fields), null until a night ends in trials.</summary>
            public JObject Result;
            public int ResultNight = -1, ResultAttempt, ResultSeconds;
            public bool ResultLost;
            public int FireHpLost, FireHpMax, HeroDeaths, WallsLost, BuildingsLost;
            public Dictionary<string, int> KillsBy = new Dictionary<string, int>(), Through = new Dictionary<string, int>();
            public float Seconds;
            // 16 Nov, the abbey without end (sim a6de28c): nights survived so far, and the run's score once the run is over (null before).
            public int NightsSurvived;
            public bool HasScore, ScoreWon;
            public int ScoreNights, ScoreFireHp;
            public float ScoreSeconds;
        }

        public static Copy Now = new Copy();
        static float next;
        static bool asking;
        static int trialsSentFor = -1;

        public static void Poll(SimRunner runner)
        {
            if (runner == null || !(runner.Sim is RealSim)) return;
            // Night trials on for his folder's games, once per run (a restart makes a new sim).
            if (ContentSource.RepoMaps != null && trialsSentFor != runner.RunNumber)
            {
                trialsSentFor = runner.RunNumber;
                runner.Ask(() => runner.Sim is RealSim r && r.Sim != null ? (object)r.Sim.Apply(new Hollowtide.Game.NightTrials(true)).Ok : false,
                    ok => UnityEngine.Debug.Log("night trials: " + (ok is bool b && b ? "on (his folder's game)" : "the sim refused")));
            }
            if (asking || UnityEngine.Time.realtimeSinceStartup < next) return;
            next = UnityEngine.Time.realtimeSinceStartup + 0.5f;
            asking = true;
            runner.Ask(() => Take(runner), c => { asking = false; if (c is Copy copy) Now = copy; });
        }

        // On the sim's thread.
        static object Take(SimRunner runner)
        {
            if (!(runner.Sim is RealSim real) || real.Sim == null) return null;
            var st = real.Sim.State;
            var c = new Copy { On = st.NightTrialsOn, CanRetry = st.CanRetryNight, Waiting = st.WaitingRetry, Attempt = st.NightAttempt, NextNight = st.NextNightNumber, NightsSurvived = st.NightsSurvived };
            var sc = st.Score;
            if (sc != null) { c.HasScore = true; c.ScoreWon = sc.Won; c.ScoreNights = sc.NightsSurvived; c.ScoreFireHp = sc.FireHpAtLastDawn; c.ScoreSeconds = sc.SecondsInLastNight; }
            var r = st.NightResult;
            if (r != null)
            {
                c.ResultNight = r.Night; c.ResultAttempt = r.Attempt; c.ResultLost = r.Lost; c.Seconds = r.Seconds;
                c.FireHpLost = r.FireHpStart - r.FireHpLeft; c.FireHpMax = r.FireHpMax; c.HeroDeaths = r.HeroDeaths;
                foreach (var kv in r.KillsBy) c.KillsBy[kv.Key] = kv.Value;
                foreach (var kv in r.ReachedFire) c.Through[kv.Key] = kv.Value;
                foreach (var kv in r.WallsLost) c.WallsLost += kv.Value;
                foreach (var kv in r.BuildingsLost) c.BuildingsLost += kv.Value;
                JObject ByRift(Dictionary<string, Dictionary<string, int>> d) { var o = new JObject(); foreach (var kv in d) { var k = new JObject(); foreach (var e in kv.Value) k[e.Key] = e.Value; o[kv.Key] = k; } return o; }
                JObject Flat<T>(Dictionary<string, T> d) { var o = new JObject(); foreach (var kv in d) o[kv.Key] = JToken.FromObject(kv.Value); return o; }
                c.Result = new JObject
                {
                    ["night"] = r.Night, ["attempt"] = r.Attempt, ["outcome"] = r.Lost ? "lost" : "held", ["seconds"] = System.Math.Round(r.Seconds, 1),
                    ["baseHp"] = new JObject { ["start"] = r.FireHpStart, ["left"] = r.FireHpLeft, ["max"] = r.FireHpMax },
                    ["heroDeaths"] = r.HeroDeaths, ["wallsLost"] = Flat(r.WallsLost), ["buildingsLost"] = Flat(r.BuildingsLost),
                    ["spawned"] = ByRift(r.Spawned), ["killed"] = ByRift(r.Killed), ["left"] = ByRift(r.Left),
                    ["reachedFire"] = Flat(r.ReachedFire), ["killsBy"] = Flat(r.KillsBy), ["ammoSpent"] = Flat(r.AmmoSpent), ["bossHpLeft"] = Flat(r.BossHpLeft),
                };
            }
            return c;
        }
    }
}
