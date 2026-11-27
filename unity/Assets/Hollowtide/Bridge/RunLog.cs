using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Bridge
{
    // Every command the sim applies in the Mac app, so a bug seen in Yassine's game can be replayed
    // on the command line (shift-sim's `make headless -- replay <file>`). One file per run, named at
    // the run's start and on every restart:
    //   ~/Library/Logs/hollowtide/runs/<yyyy-MM-dd-HHmmss>-<map>.jsonl
    // Written with the sim's own CommandLog: the first line {"seed": 1, "map": "first.json", "ring": 0},
    // then one line per applied command {"tick": 1234, "cmd": "PlaceBelt", "args": {...}}.
    // Flushed line by line, so a crash keeps everything up to it. Off on the web (no files there).
    public sealed class RunLog : IDisposable
    {
        public static bool Enabled = true;
        // The run log being written now (PerfLog writes <run>.perf.jsonl beside it); null between runs or when off.
        public static string CurrentPath => current?.Path;
        public string Path { get; }
        StreamWriter writer;
        // The player's refused clicks, in a side file beside this one (<name>.refused.jsonl), never in this record (13 Nov).
        public RefusedLog Refused { get; private set; }
        // Every distinct error of this run, once (<name>.errors.jsonl, 13 Nov night). Fed from Unity's log on any thread.
        public ErrorLog Errors { get; private set; }
        static RunLog current;
        static bool hooked;
        static void OnLog(string text, string stack, UnityEngine.LogType type)
        {
            var log = current;
            if (log?.Errors == null) return;
            if (text != null && text.StartsWith("run log")) return;
            log.Errors.Note(type.ToString(), text, stack);
        }

        public static string Folder => DataDir.Runs;   // -datadir: a test copy's own folder (DataDir)

        RunLog(string path) { Path = path; }

        // Null on the web, when switched off, or when the folder cannot be written (the game goes on).
        // The state snapshots (RealSim.Snapshot, <run>.<tick>.state) of the last 5 runs that have any are kept; older ones go, once per launch.
        static bool pruned;
        static void PruneSnapshots()
        {
            if (pruned) return;
            pruned = true;
            try
            {
                var runs = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var f in Directory.GetFiles(Folder, "*.state"))
                {
                    string name = System.IO.Path.GetFileName(f);
                    int dot = name.LastIndexOf('.', name.Length - 7);   // <run>.<tick>.state
                    if (dot <= 0) continue;
                    string run = name.Substring(0, dot);
                    if (!runs.TryGetValue(run, out var list)) runs[run] = list = new List<string>();
                    list.Add(f);
                }
                int drop = runs.Count - 5, gone = 0;
                foreach (var kv in runs) { if (drop-- <= 0) break; foreach (var f in kv.Value) { File.Delete(f); gone++; } }
                if (gone > 0) UnityEngine.Debug.Log($"snapshots: {gone} files of older runs deleted, the last 5 runs kept");
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("snapshots: not pruned: " + e.Message); }
        }

        public static RunLog Start(string map, ulong seed, int ring, string profile, bool web, bool tutorial = false, int guided = 0, int rules = Hollowtide.Core.World.RulesNow)
        {
            if (!Enabled || web) return null;
            try
            {
                Directory.CreateDirectory(Folder);
                PruneSnapshots();
                string name = map.Replace("maps/", "").Replace('/', '-');
                var log = new RunLog(System.IO.Path.Combine(Folder, $"{DateTime.Now:yyyy-MM-dd-HHmmss}-{name}.jsonl"));
                log.writer = new StreamWriter(log.Path, false) { AutoFlush = true };
                log.Refused = new RefusedLog(log.Path);
                log.Errors = new ErrorLog(log.Path);
                ErrorInbox.NewRun(System.IO.Path.GetFileName(log.Path));
                current = log;
                if (!hooked) { hooked = true; UnityEngine.Application.logMessageReceivedThreaded += OnLog; }
                RefusedLog.Warn = UnityEngine.Debug.LogWarning;
                // The sim's own format (Hollowtide.Game.CommandLog, CONTRACT.md section 5), so it never
                // drifts from shift-sim's replay: {"seed": 1, "map": "first.json", "ring": 0}.
                // guided: which guided game ran, so a replay plays the same one. "build": "quick" marks a Mono run (make quick, 13 Nov
                // evening): Mono rounds decimals its own way, so a headless replay of its log may drift from what he saw.
                var header = JObject.Parse(Hollowtide.Game.CommandLog.Header(seed, name + ".json", ring, tutorial, false, guided, rules));
                if (!ReplayStore.ExactBuild) header["build"] = "quick";
                // FTT-355: the numbers this game really runs on (the live file's stamps when live rows are in use)
                header["content"] = ContentSource.InUseCommit;
                if (ContentSource.LiveStamp is { } live) { header["content_tree"] = live.Tree; header["live"] = live.Made; }
                log.writer.WriteLine(header.ToString(Formatting.None));
                UnityEngine.Debug.Log("run log: " + log.Path);
                return log;
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("run log off: " + e.Message); return null; }
        }

        // One applied command: {"tick": 1234, "cmd": "PlaceBelt", "args": {...}}, the tick before the
        // Tick() that follows (the sim's TickCount when Apply is called).
        public void Command(int tick, Hollowtide.Game.Command command)
        {
            if (writer == null || command == null) return;
            try { writer.WriteLine(Hollowtide.Game.CommandLog.Line(tick, command)); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("run log line skipped: " + e.Message); }
        }


        public void Dispose() { try { writer?.Dispose(); } catch { } writer = null; Refused?.Dispose(); Errors?.Dispose(); if (current == this) current = null; }
    }
}
