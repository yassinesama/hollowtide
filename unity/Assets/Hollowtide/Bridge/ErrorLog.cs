using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Bridge
{
    // Every distinct error of a run, once, in a small side file beside the run log (13 Nov night: a draw step threw 152400 times in
    // his game and nobody saw it until he said "laggy"):
    //   ~/Library/Logs/hollowtide/runs/<yyyy-MM-dd-HHmmss>-<map>.errors.jsonl
    // One line per distinct message: {"tick": 1234, "type": "Error", "message": "...", "stack": "first stack line"}. Caught ones too:
    // any log line of type Error, Exception or Assert, and any line saying a part " threw". The same message again is not written
    // (a count goes on the line written at the run's end). Opened on the first error, so a clean run leaves no file. A session can
    // watch the file instead of reading the whole Player.log.
    public sealed class ErrorLog : IDisposable
    {
        public string Path { get; }
        readonly object gate = new object();
        readonly Dictionary<string, int> seen = new Dictionary<string, int>();
        StreamWriter writer;
        bool failed;
        public static Func<int> TickNow = () => -1;

        public ErrorLog(string runLogPath)
        {
            Path = runLogPath.EndsWith(".jsonl") ? runLogPath.Substring(0, runLogPath.Length - ".jsonl".Length) + ".errors.jsonl" : runLogPath + ".errors.jsonl";
        }

        // Whether a log line counts: an error, an exception or an assert, or a line saying a part threw (caught and logged as such).
        // A plain log line counts only when it reports a failure itself (a step that threw, a stall); never a check's own words, like
        // the parade's "no exceptions: ok 0 exceptions or draw steps that threw" (the first quick build 3 smoke).
        public static bool Counts(string type, string text) =>
            type == "Error" || type == "Exception" || type == "Assert"
            || (text != null && (System.Text.RegularExpressions.Regex.IsMatch(text, @"^\S.* step \d+ (threw|has thrown)") || text.StartsWith("sim watchdog: no step")));

        public void Note(string type, string text, string stack)
        {
            if (!Counts(type, text)) return;
            string first = FirstLine(text);
            lock (gate)
            {
                if (failed) return;
                if (seen.TryGetValue(first, out int n)) { seen[first] = n + 1; return; }
                seen[first] = 1;
                try
                {
                    if (writer == null) writer = new StreamWriter(Path, true) { AutoFlush = true };
                    // The first stack line: from the log's own stack, else the first "at" line inside the message (a caught exception
                    // printed with its stack, like "step N threw ... at ...").
                    string at = FirstLine(stack);
                    if (string.IsNullOrEmpty(at) && text != null)
                        foreach (var l in text.Split('\n')) if (l.TrimStart().StartsWith("at ")) { at = l.Trim(); break; }
                    writer.WriteLine(new JObject { ["tick"] = TickNow(), ["type"] = type, ["message"] = first, ["stack"] = at ?? "" }.ToString(Formatting.None));
                }
                catch (Exception) { failed = true; }
            }
        }

        static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int i = s.IndexOf('\n');
            return (i < 0 ? s : s.Substring(0, i)).Trim();
        }

        // At the run's end: how often each one came, when more than once.
        public void Dispose()
        {
            lock (gate)
            {
                try
                {
                    if (writer != null)
                        foreach (var kv in seen)
                            if (kv.Value > 1) writer.WriteLine(new JObject { ["tick"] = TickNow(), ["type"] = "count", ["message"] = kv.Key, ["times"] = kv.Value }.ToString(Formatting.None));
                    writer?.Dispose();
                }
                catch { }
                writer = null;
            }
        }
    }
}
