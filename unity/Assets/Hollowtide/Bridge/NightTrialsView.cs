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
            // Sim 2ebb3e5: damage the defence dealt, by who (overkill left out), hits a shield or immunity stopped, and what the enemies hit.
            public Dictionary<string, int> DamageBy = new Dictionary<string, int>();
            public int DamageTotal, HitsBlocked, DamageTakenFire, DamageTakenWalls, DamageTakenBuildings, DamageTakenUnits;
            // Sim f0ec112 (rules 19): why the night ended ("cleared" or "cap") and, at the cap, who was still out by kind; and live,
            // the enemies of the night still alive or to come (-1 by day), what is still to come out by kind, the cap's seconds left.
            public string EndedBy = "cleared";
            public Dictionary<string, int> LeftAtEnd = new Dictionary<string, int>();
            public int EnemiesLeft = -1, DayAttackLeft = -1;
            public float CapSecondsLeft = -1f;
            public List<(int rift, string kind, int count, float seconds)> ToCome = new List<(int, string, int, float)>();
            public float DaySize = 1f, NightSize = 1f;
            // Sim 19c584d (ui a3bc99a): the tutorial helper's place, where the unit pointed at must go (the snapshot does not carry it).
            public bool TutHasPlace; public float TutPlaceX, TutPlaceY;
            // Sim 338ab6d (rules 25): far orders the hero walks to, in order, and whether he is walking to the first.
            public List<Hollowtide.UI.UiQueuedBuild> BuildQueue = new List<Hollowtide.UI.UiQueuedBuild>();
            public bool WalkingToBuild;
            // Sim 0afa27d (goto_night): the nights whose dusk this game keeps, to go back to (State.KeptDusks).
            public List<int> KeptDusks = new List<int>();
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
        static readonly HashSet<string> saidThrows = new HashSet<string>();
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
            // 16 Nov: a throw in Take comes back as the answer (SimRunner.AnswerChecks); it was dropped without a word, so after a
            // retry the copy froze on attempt 1 while the sim was on attempt 2. Now said once per distinct message.
            runner.Ask(() => Take(runner), c =>
            {
                asking = false;
                if (c is Copy copy) Now = copy;
                else if (c is System.Exception e && saidThrows.Add(e.Message)) UnityEngine.Debug.LogError("night trials view: the copy threw: " + e);
            });
        }

        // On the sim's thread.
        static object Take(SimRunner runner)
        {
            if (!(runner.Sim is RealSim real) || real.Sim == null) return null;
            var st = real.Sim.State;
            var c = new Copy { On = st.NightTrialsOn, CanRetry = st.CanRetryNight, Waiting = st.WaitingRetry, Attempt = st.NightAttempt, NextNight = st.NextNightNumber, NightsSurvived = st.NightsSurvived };
            var sc = st.Score;
            if (sc != null) { c.HasScore = true; c.ScoreWon = sc.Won; c.ScoreNights = sc.NightsSurvived; c.ScoreFireHp = sc.FireHpAtLastDawn; c.ScoreSeconds = sc.SecondsInLastNight; }
            // The live extras each on their own: one that throws is said and skipped, never the whole copy.
            void Part(string name, System.Action f) { try { f(); } catch (System.Exception e) { if (saidThrows.Add(name + e.Message)) UnityEngine.Debug.LogError($"night trials view: {name} threw: {e}"); } }
            Part("enemies left", () => { c.EnemiesLeft = st.NightEnemiesLeft; c.DayAttackLeft = st.DayAttackLeft; c.CapSecondsLeft = st.NightCapSecondsLeft; });
            Part("to come", () => { foreach (var j in st.ToCome) c.ToCome.Add((j.rift, (j.kind >= 0 ? st.EnemyKindName(j.kind) : null) ?? "?", j.count, j.seconds)); });
            Part("sizes", () => { c.DaySize = st.DaySize; c.NightSize = st.NightSize; });
            Part("tutorial place", () => { var tv = st.Tutorial; if (tv != null) { c.TutHasPlace = tv.HasPlace; c.TutPlaceX = tv.Place.x; c.TutPlaceY = tv.Place.y; } });
            Part("capped", () => Capped(real, st));
            Part("kept dusks", () => { c.KeptDusks.Clear(); var k = st.KeptDusks; if (k != null) c.KeptDusks.AddRange(k); });
            Part("build queue", () =>
            {
                c.WalkingToBuild = st.WalkingToBuild;
                foreach (var q in st.BuildQueue)
                {
                    var u = new Hollowtide.UI.UiQueuedBuild { spot = new UnityEngine.Vector2(q.Pos.x, q.Pos.y) };
                    switch (q.Command)
                    {
                        case Hollowtide.Game.PlaceBuilding pb: u.kind = pb.Kind; u.pos = new UnityEngine.Vector2(pb.Pos.x, pb.Pos.y); u.rotation = pb.Rotation; break;
                        case Hollowtide.Game.PlaceWall pw: u.wall = true; u.kind = pw.Kind; u.from = new UnityEngine.Vector2(pw.From.x, pw.From.y); u.to = new UnityEngine.Vector2(pw.To.x, pw.To.y); break;
                        case Hollowtide.Game.RepairWall rw: u.repairId = rw.Id; break;
                        // rules 27: a belt walked along, its tiles still to lay (ui 7881fed draws them as a pale line); spot stays the sim's first stop.
                        case Hollowtide.Game.PlaceBelt bl: u.kind = Hollowtide.Game.Catalog.BeltId; u.belt = new List<UnityEngine.Vector2>(bl.Points.Count); foreach (var p in bl.Points) u.belt.Add(new UnityEngine.Vector2(p.x, p.y)); break;
                    }
                    c.BuildQueue.Add(u);
                }
            });
            var r = st.NightResult;
            if (r != null)
            {
                c.EndedBy = r.EndedBy ?? "cleared";
                foreach (var kv in r.LeftAtEnd) c.LeftAtEnd[kv.Key] = kv.Value;
                c.ResultNight = r.Night; c.ResultAttempt = r.Attempt; c.ResultLost = r.Lost; c.Seconds = r.Seconds;
                c.FireHpLost = r.FireHpStart - r.FireHpLeft; c.FireHpMax = r.FireHpMax; c.HeroDeaths = r.HeroDeaths;
                foreach (var kv in r.KillsBy) c.KillsBy[kv.Key] = kv.Value;
                foreach (var kv in r.ReachedFire) c.Through[kv.Key] = kv.Value;
                foreach (var kv in r.WallsLost) c.WallsLost += kv.Value;
                foreach (var kv in r.BuildingsLost) c.BuildingsLost += kv.Value;
                foreach (var kv in r.DamageBy) c.DamageBy[kv.Key] = (int)System.Math.Round(kv.Value);
                c.DamageTotal = (int)System.Math.Round(r.DamageTotal); c.HitsBlocked = r.HitsBlocked;
                c.DamageTakenFire = (int)System.Math.Round(r.DamageTakenFire); c.DamageTakenWalls = (int)System.Math.Round(r.DamageTakenWalls);
                c.DamageTakenBuildings = (int)System.Math.Round(r.DamageTakenBuildings); c.DamageTakenUnits = (int)System.Math.Round(r.DamageTakenUnits);
                JObject ByRift(Dictionary<string, Dictionary<string, int>> d) { var o = new JObject(); foreach (var kv in d) { var k = new JObject(); foreach (var e in kv.Value) k[e.Key] = e.Value; o[kv.Key] = k; } return o; }
                JObject Flat<T>(Dictionary<string, T> d) { var o = new JObject(); foreach (var kv in d) o[kv.Key] = JToken.FromObject(kv.Value); return o; }
                c.Result = new JObject
                {
                    ["night"] = r.Night, ["attempt"] = r.Attempt, ["outcome"] = r.Lost ? "lost" : "held", ["seconds"] = System.Math.Round(r.Seconds, 1),
                    ["baseHp"] = new JObject { ["start"] = r.FireHpStart, ["left"] = r.FireHpLeft, ["max"] = r.FireHpMax },
                    ["heroDeaths"] = r.HeroDeaths, ["wallsLost"] = Flat(r.WallsLost), ["buildingsLost"] = Flat(r.BuildingsLost),
                    ["spawned"] = ByRift(r.Spawned), ["killed"] = ByRift(r.Killed), ["left"] = ByRift(r.Left),
                    ["reachedFire"] = Flat(r.ReachedFire), ["killsBy"] = Flat(r.KillsBy), ["ammoSpent"] = Flat(r.AmmoSpent), ["bossHpLeft"] = Flat(r.BossHpLeft),
                    ["endedBy"] = c.EndedBy, ["leftAtEnd"] = Flat(c.LeftAtEnd),
                    ["damageBy"] = Flat(c.DamageBy), ["damageTotal"] = c.DamageTotal, ["hitsBlocked"] = c.HitsBlocked,
                    ["damageTaken"] = new JObject { ["fire"] = c.DamageTakenFire, ["walls"] = c.DamageTakenWalls, ["buildings"] = c.DamageTakenBuildings, ["units"] = c.DamageTakenUnits },
                };
            }
            return c;
        }

        // Sim f0ec112: a night that reached its 300 s cap is a finding (sim's NightCapped; State.CapSurvivors names who was still out).
        // Each one, once: a line in the run's side file <run>.capped.jsonl beside the run log, and one in the errors inbox.
        static object lastCap;
        static void Capped(RealSim real, Hollowtide.Game.State st)
        {
            var list = st.CapSurvivors;
            if (list == null || ReferenceEquals(list, lastCap)) return;
            bool first = lastCap == null && list.Count == 0;
            lastCap = list;
            if (first) return;
            var who = new JArray();
            var byKind = new Dictionary<string, int>();
            foreach (var e in list)
            {
                who.Add(new JObject { ["id"] = e.Id, ["kind"] = e.Kind, ["state"] = e.State, ["x"] = System.Math.Round(e.Pos.x, 1), ["y"] = System.Math.Round(e.Pos.y, 1), ["stillSeconds"] = System.Math.Round(e.StillSeconds, 1) });
                byKind.TryGetValue(e.Kind ?? "?", out int n); byKind[e.Kind ?? "?"] = n + 1;
            }
            var parts = new List<string>(); foreach (var kv in byKind) parts.Add(kv.Value + " " + kv.Key);
            string words = $"night capped at day {st.Clock.Day}: {list.Count} still out ({string.Join(", ", parts)})";
            try
            {
                var run = RunLog.CurrentPath;
                if (run != null)
                {
                    string side = System.IO.Path.ChangeExtension(run, null) + ".capped.jsonl";
                    System.IO.File.AppendAllText(side, new JObject { ["time"] = System.DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"), ["day"] = st.Clock.Day, ["survivors"] = who }.ToString(Newtonsoft.Json.Formatting.None) + "\n");
                }
            }
            catch (System.Exception) { }
            ErrorInbox.Finding("NightCapped", words);
            UnityEngine.Debug.Log("night trials: " + words);
        }
    }
}
