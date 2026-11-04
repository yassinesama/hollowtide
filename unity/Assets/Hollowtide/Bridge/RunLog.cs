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
    // The first line is the run (seed, map, ring, profile); then one line per applied command:
    //   {"tick":123,"type":"PlaceBuilding","cmd":{"Kind":"arrow_tower","Pos":{"x":4,"y":-6},"Rotation":0,"Material":0},"ok":true,"reason":null}
    // Flushed line by line, so a crash keeps everything up to it. Off on the web (no files there).
    public sealed class RunLog : IDisposable
    {
        public static bool Enabled = true;
        public string Path { get; }
        StreamWriter writer;
        static readonly JsonSerializer Json = JsonSerializer.Create(new JsonSerializerSettings { ReferenceLoopHandling = ReferenceLoopHandling.Ignore });

        public static string Folder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library", "Logs", "hollowtide", "runs");

        RunLog(string path) { Path = path; }

        // Null on the web, when switched off, or when the folder cannot be written (the game goes on).
        public static RunLog Start(string map, ulong seed, int ring, string profile, bool web)
        {
            if (!Enabled || web) return null;
            try
            {
                Directory.CreateDirectory(Folder);
                string name = map.Replace("maps/", "").Replace('/', '-');
                var log = new RunLog(System.IO.Path.Combine(Folder, $"{DateTime.Now:yyyy-MM-dd-HHmmss}-{name}.jsonl"));
                log.writer = new StreamWriter(log.Path, false) { AutoFlush = true };
                log.writer.WriteLine(new JObject { ["run"] = true, ["map"] = map, ["seed"] = seed.ToString(), ["ring"] = ring, ["profile"] = profile, ["started"] = DateTime.Now.ToString("o") }.ToString(Formatting.None));
                UnityEngine.Debug.Log("run log: " + log.Path);
                return log;
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("run log off: " + e.Message); return null; }
        }

        public void Command(int tick, object command, bool ok, string reason)
        {
            if (writer == null || command == null) return;
            try
            {
                var line = new JObject { ["tick"] = tick, ["type"] = command.GetType().Name, ["cmd"] = JObject.FromObject(command, Json), ["ok"] = ok, ["reason"] = reason };
                writer.WriteLine(line.ToString(Formatting.None));
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("run log line skipped: " + e.Message); }
        }

        // A free line next to the commands (the F10 layout file's name, a note).
        public void Note(string what, JToken data)
        {
            if (writer == null) return;
            try { writer.WriteLine(new JObject { ["note"] = what, ["data"] = data }.ToString(Formatting.None)); } catch { }
        }

        public void Dispose() { try { writer?.Dispose(); } catch { } writer = null; }
    }
}
