using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 16 Nov (Yassine through design: "play a night, read how he did, change the wave on the designer page, replay the same night"):
    /// the game and shift-sound's wave page talk through files in live/ at the repo root (git ignored). Only on his Mac, only when the
    /// app reads its maps from the repo (ContentSource.RepoMaps: never a test run, never a shipped app). Shape agreed with sound:
    ///   live/status.json   rewritten about once a second: map, night, phase, attempt, canRetry (+ retryWhy), tick, secondsLeft,
    ///                      fire, enemiesAlive, designSaved, lastCommand
    ///   live/results.json  {"version":1,"attempts":[...]}: a row when a night ends in trials (sim's NightResult, held or lost)
    ///   live/command.json  from the page: {"do":"retry_night","night","reload","id",...}; acted on once per id, deleted, answered in lastCommand
    /// Every file is written whole to a temp name, then renamed, so the page never reads half a file. The waves come from the repo's
    /// content/maps/&lt;map&gt;.json (the page rebuilds it on Save): a retry with reload sends that night's row with RetryNight, and each dusk
    /// sends the coming night's row with SetNightWave, so a Save made by day plays that same evening with no restart.
    /// </summary>
    public static class LiveLink
    {
        static string dir;
        static float nextStatus;
        static int lastPhase = -1;
        static string lastResultKey;
        static JObject lastCommand;
        static readonly HashSet<string> seenIds = new HashSet<string>();
        public static bool On => dir != null;

        static void Start()
        {
            if (dir != null || ContentSource.RepoMaps == null) return;
            var repo = Path.GetFullPath(Path.Combine(ContentSource.RepoMaps, "..", ".."));
            dir = Path.Combine(repo, "live");
            try { Directory.CreateDirectory(dir); Debug.Log("live link: writing " + dir); }
            catch (Exception e) { Debug.LogWarning("live link: off, " + e.Message); dir = null; }
        }

        /// <summary>Once a frame from the boot: status every second, a result when a night ends, the page's command, the dusk re-read.</summary>
        public static void Step(SimRunner runner)
        {
            Start();
            if (dir == null || runner == null || runner.Cur == null) return;
            var s = runner.Cur;
            try
            {
                if (s.Phase == 1 && lastPhase == 0 && s.Outcome == 0) DuskReread(runner);
                lastPhase = s.Phase;
                WriteResult(runner);
                ReadCommand(runner);
                if (Time.realtimeSinceStartup >= nextStatus) { nextStatus = Time.realtimeSinceStartup + 1f; WriteStatus(runner, s); }
            }
            catch (Exception e) { Debug.LogWarning("live link: " + e.Message); nextStatus = Time.realtimeSinceStartup + 5f; }
        }

        static string Now => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
        static string MapId(SimRunner r) => GameMaps.Id(r.MapName ?? "");

        static void WriteWhole(string name, JObject o)
        {
            var tmp = Path.Combine(dir, name + ".tmp");
            File.WriteAllText(tmp, o.ToString(Newtonsoft.Json.Formatting.Indented));
            var final = Path.Combine(dir, name);
            if (File.Exists(final)) File.Replace(tmp, final, null); else File.Move(tmp, final);
        }

        // The "saved" stamp of the design file the running map was rebuilt from (content/maps/<map>-waves-design.json), or null.
        static string DesignSaved(SimRunner r)
        {
            var f = Path.Combine(ContentSource.RepoMaps, MapId(r) + "-waves-design.json");
            if (!File.Exists(f)) return null;
            try { return Hollowtide.Game.MapWaves.DesignSaved(File.ReadAllText(f)); } catch { return null; }
        }

        // One night's row as the page wrote it in the repo's map (waves.nights, the entry whose "night" is n), as JSON; null when none.
        static string NightRow(SimRunner r, int n)
        {
            var f = Path.Combine(ContentSource.RepoMaps, MapId(r) + ".json");
            if (!File.Exists(f)) return null;
            return Hollowtide.Game.MapWaves.NightRow(File.ReadAllText(f), n);
        }

        static int Alive(RenderSnapshot s) { int a = 0; for (int i = 0; i < s.Enemies.High; i++) if (s.Enemies.Alive[i]) a++; return a; }

        static void WriteStatus(SimRunner r, RenderSnapshot s)
        {
            var nt = NightTrialsView.Now;
            string phase = UiGameBridge.MenuUp ? "menu" : s.Outcome != 0 ? "over" : s.Phase == 0 ? "day" : s.Phase == 1 ? "dusk" : "night";
            var o = new JObject
            {
                ["version"] = 1, ["written"] = Now, ["map"] = MapId(r), ["night"] = s.Day, ["phase"] = phase, ["attempt"] = nt.Attempt,
                ["canRetry"] = nt.CanRetry, ["tick"] = s.Tick, ["secondsLeft"] = Math.Round(s.SecondsLeftInPhase, 1),
                ["fire"] = new JObject { ["hp"] = Mathf.RoundToInt(s.HearthHp), ["max"] = Mathf.RoundToInt(s.HearthMaxHp) },
                ["enemiesAlive"] = Alive(s), ["designSaved"] = DesignSaved(r), ["lastCommand"] = lastCommand,
            };
            if (!nt.CanRetry) o["retryWhy"] = RetryWhy(nt);
            // 17 Nov (sound's wave page, "play from this night"): the nights of this game whose dusk is kept, to go to with goto_night.
            // Earlier runs' dusks (files in the run folder) are not offered yet: only this game's.
            if (nt.KeptDusks.Count > 0)
            {
                var run = RunLog.CurrentPath;
                o["restorable"] = new JObject { ["run"] = run != null ? Path.GetFileNameWithoutExtension(run) : MapId(r), ["nights"] = new JArray(nt.KeptDusks) };
            }
            if (nt.Waiting) o["waitingRetry"] = true;
            WriteWhole("status.json", o);
        }

        static string RetryWhy(NightTrialsView.Copy nt) => !nt.On ? "night trials are off in this game"
            : "no dusk kept yet: a night can be played again from its dusk once one has begun in this game (a resumed save keeps none)";

        // One night's result as a row of results.json (the sim's fields). Built on the sim's thread by NightTrialsView, from the sim's
        // own NightResult and the copy just filled from it.
        internal static JObject ResultRow(Hollowtide.Game.NightResult r, NightTrialsView.Copy c)
        {
            JObject ByRift(Dictionary<string, Dictionary<string, int>> d) { var o = new JObject(); foreach (var kv in d) { var k = new JObject(); foreach (var e in kv.Value) k[e.Key] = e.Value; o[kv.Key] = k; } return o; }
            JObject Flat<T>(Dictionary<string, T> d) { var o = new JObject(); foreach (var kv in d) o[kv.Key] = JToken.FromObject(kv.Value); return o; }
            return new JObject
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

        // A new NightResult from the sim (a night held at dawn or lost): one row in results.json.
        static void WriteResult(SimRunner r)
        {
            var nt = NightTrialsView.Now;
            if (nt.Result == null) return;
            string key = $"{nt.ResultNight}/{nt.ResultAttempt}/{nt.ResultLost}";
            if (key == lastResultKey) return;
            lastResultKey = key;
            var row = (JObject)nt.Result.DeepClone();
            row["map"] = MapId(r); row["written"] = Now; row["ended"] = Now; row["designSaved"] = DesignSaved(r);
            row["id"] = $"{MapId(r)}-n{nt.ResultNight}-a{nt.ResultAttempt}-{DateTime.UtcNow:yyyyMMddTHHmmssZ}";
            var file = Path.Combine(dir, "results.json");
            JObject doc = null;
            try { if (File.Exists(file)) doc = JObject.Parse(File.ReadAllText(file)); } catch { doc = null; }
            if (doc == null || !(doc["attempts"] is JArray)) doc = new JObject { ["version"] = 1, ["attempts"] = new JArray() };
            var list = (JArray)doc["attempts"];
            list.Add(row);
            while (list.Count > 200) list.RemoveAt(0);
            doc["written"] = Now;
            WriteWhole("results.json", doc);
            Debug.Log($"live link: night {nt.ResultNight} attempt {nt.ResultAttempt} {(nt.ResultLost ? "lost" : "held")}, written to results.json");
        }

        // Each dusk: the coming night's row from the repo's map, so a Save made by day plays tonight.
        static void DuskReread(SimRunner r)
        {
            if (!NightTrialsView.Now.On) return;
            int n = NightTrialsView.Now.NextNight;
            string wave;
            try { wave = NightRow(r, n); } catch (Exception e) { Debug.LogWarning($"live link: night {n} not read from the map: {e.Message}"); return; }
            if (wave == null) return;
            r.Ask(() => r.Sim is RealSim real && real.Sim != null ? (object)real.Sim.Apply(new Hollowtide.Game.SetNightWave(n, wave)) : null,
                res => Debug.Log($"live link: dusk, night {n}'s wave read again from the repo: " + (res is Hollowtide.Game.Result x ? (x.Ok ? "set" : "refused " + x.Reason) : "no sim")));
        }

        static void ReadCommand(SimRunner r)
        {
            var file = Path.Combine(dir, "command.json");
            if (!File.Exists(file)) return;
            JObject c;
            try { c = JObject.Parse(File.ReadAllText(file)); }
            catch { return; }   // half written: read it next frame
            try { File.Delete(file); } catch { }
            string id = (string)c["id"] ?? "", what = (string)c["do"] ?? "";
            if (id.Length == 0 || !seenIds.Add(id)) return;
            if (DateTime.TryParse((string)c["written"], null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var at) && (DateTime.UtcNow - at).TotalSeconds > 30)
            { Answer(id, "refused", "the command was older than 30 s"); return; }
            if (what == "goto_night") { GotoNight(r, c, id); return; }
            // 18 Nov (sound's map designer page): {"do": "play_map", "map": "<name>"} starts a new game on content/maps/<name>.json
            // (a map built by content's maker), read fresh from the content folder.
            if (what == "play_map")
            {
                string mp = (string)c["map"];
                if (string.IsNullOrEmpty(mp)) { Answer(id, "refused", "no map given"); return; }
                if (mp.StartsWith("maps/")) mp = mp.Substring(5);
                if (mp.EndsWith(".json")) mp = mp.Substring(0, mp.Length - 5);
                if (!ContentSource.LoadAll().ContainsKey("maps/" + mp)) { Answer(id, "refused", $"no map named {mp} in the content folder"); return; }
                var ub = UiGameBridge.Current;
                if (ub == null) { Answer(id, "refused", "the game screen is not up yet"); return; }
                ub.StartGame("map:" + mp, () => Answer(id, "done", $"a new game on {mp}"));
                return;
            }
            if (what != "retry_night") { Answer(id, "refused", $"the game does not know \"{what}\""); return; }
            var nt = NightTrialsView.Now;
            if (!nt.CanRetry) { Answer(id, "refused", RetryWhy(nt)); return; }
            string wave = null;
            if ((bool?)c["reload"] == true)
            {
                int n = (int?)c["night"] ?? nt.ResultNight;
                try { wave = NightRow(r, n); }
                catch (Exception e) { Answer(id, "refused", $"night {n} could not be read from the map: {e.Message}"); return; }
                if (wave == null) { Answer(id, "refused", $"the map has no night {n} in its waves"); return; }
            }
            // 16 Nov, sim asked (the 1e69c97 retry came back on attempt 1 with the old wave): the sim's attempt and tick right after
            // Apply on its thread, and again in the callback, with which sim object each read.
            r.Ask(() =>
                {
                    if (!(r.Sim is RealSim real) || real.Sim == null) return null;
                    var before = real.Sim.TickCount;
                    var x = real.Sim.Apply(new Hollowtide.Game.RetryNight(wave));
                    Debug.Log($"live link: retry applied on sim #{real.Sim.GetHashCode()}: ok {x.Ok} {x.Reason}, tick {before} then {real.Sim.TickCount}, attempt {real.Sim.State.NightAttempt}");
                    return (object)x;
                },
                res =>
                {
                    if (r.Sim is RealSim rs && rs.Sim != null) Debug.Log($"live link: retry callback on sim #{rs.Sim.GetHashCode()}: tick {rs.Sim.TickCount}, attempt {rs.Sim.State.NightAttempt} (read off the sim's thread)");
                    if (res is Hollowtide.Game.Result x && x.Ok) { Answer(id, "done", wave != null ? "the night starts again from its dusk with the saved wave" : "the night starts again from its dusk"); r.SetSpeed(Mathf.Max(1, r.Speed)); }
                    else Answer(id, "refused", res is Hollowtide.Game.Result y ? "the game refused: " + y.Reason : "no game running");
                });
        }

        // 17 Nov, goto_night (sound's page, sim 0afa27d GotoNight): back to night N's dusk of this game and on from there; with reload the
        // repo map's whole waves.nights goes with it (each row from N on replaces that night's wave). Refused: another map, a night with
        // no kept dusk (the nearest kept one offered), a map that cannot be read.
        static void GotoNight(SimRunner r, JObject c, string id)
        {
            string map = (string)c["map"];
            if (!string.IsNullOrEmpty(map) && map != MapId(r)) { Answer(id, "refused", $"the game has {MapId(r)} open, not {map}"); return; }
            int? want = (int?)c["night"];
            if (want == null) { Answer(id, "refused", "no night given"); return; }
            int n = want.Value;
            var kept = NightTrialsView.Now.KeptDusks;
            if (!kept.Contains(n)) { Answer(id, "refused", Nearest(kept, n)); return; }
            string waves = null;
            if ((bool?)c["reload"] == true)
            {
                try
                {
                    var f = Path.Combine(ContentSource.RepoMaps, MapId(r) + ".json");
                    waves = Hollowtide.Game.MapWaves.AllNights(File.ReadAllText(f));
                }
                catch (Exception e) { Answer(id, "refused", $"the map could not be read: {e.Message}"); return; }
                if (waves == null) { Answer(id, "refused", "the map has no waves.nights"); return; }
            }
            r.Ask(() => r.Sim is RealSim real && real.Sim != null ? (object)real.Sim.Apply(new Hollowtide.Game.GotoNight(n, waves, 0)) : null,
                res =>
                {
                    if (res is Hollowtide.Game.Result x && x.Ok) { Answer(id, "done", $"night {n} starts from its dusk" + (waves != null ? " with the saved waves" : "")); r.SetSpeed(Mathf.Max(1, r.Speed)); }
                    else if (res is Hollowtide.Game.Result y) Answer(id, "refused", y.Reason == "no_dusk_kept" ? Nearest(NightTrialsView.Now.KeptDusks, n) : "the game refused: " + y.Reason);
                    else Answer(id, "refused", "no game running");
                });
        }

        static string Nearest(List<int> kept, int n)
        {
            if (kept == null || kept.Count == 0) return $"night {n} cannot be gone to: no dusk is kept yet in this game";
            int best = kept[0]; foreach (var k in kept) if (Math.Abs(k - n) < Math.Abs(best - n)) best = k;
            return $"night {n} has no kept dusk in this game; the nearest is night {best}";
        }

        static void Answer(string id, string result, string why)
        {
            lastCommand = new JObject { ["id"] = id, ["result"] = result, ["why"] = why };
            Debug.Log($"live link: command {id} {result}: {why}");
            nextStatus = 0f;   // say it at once
        }
    }
}
