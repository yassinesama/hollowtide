using System;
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
        public string Path { get; }
        StreamWriter writer;

        public static string Folder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library", "Logs", "hollowtide", "runs");

        RunLog(string path) { Path = path; }

        // Null on the web, when switched off, or when the folder cannot be written (the game goes on).
        public static RunLog Start(string map, ulong seed, int ring, string profile, bool web, bool tutorial = false, int guided = 0)
        {
            if (!Enabled || web) return null;
            try
            {
                Directory.CreateDirectory(Folder);
                string name = map.Replace("maps/", "").Replace('/', '-');
                var log = new RunLog(System.IO.Path.Combine(Folder, $"{DateTime.Now:yyyy-MM-dd-HHmmss}-{name}.jsonl"));
                log.writer = new StreamWriter(log.Path, false) { AutoFlush = true };
                // The sim's own format (Hollowtide.Game.CommandLog, CONTRACT.md section 5), so it never
                // drifts from shift-sim's replay: {"seed": 1, "map": "first.json", "ring": 0}.
                log.writer.WriteLine(Hollowtide.Game.CommandLog.Header(seed, name + ".json", ring, tutorial, false, guided));   // guided: which guided game ran, so a replay plays the same one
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


        public void Dispose() { try { writer?.Dispose(); } catch { } writer = null; }
    }
}
