using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The game reports its own errors to the coordinating session (13 Nov night, Yassine: every error dealt with at the session's
    // next wake, awake or not). One durable file across runs and builds, appended to, never cleared by the game:
    //   ~/Library/Logs/hollowtide/errors-inbox.jsonl
    // One line per distinct error per run: {"time", "build": {"sim", "content", "kind": "quick"|"full"}, "run", "tick", "doing",
    // "type", "message", "stack"}. "doing" is the last command the player sent. Caught: Error, Exception and Assert log lines from
    // any thread (the draw steps' "step N threw" and the sim thread's exceptions log as those), the sim watchdog's stall lines,
    // unhandled exceptions, and a last line at quit when the run had errors. Never more than 50 lines a run. The reader keeps its
    // own cursor. Off on the web.
    public static class ErrorInbox
    {
        public const int MaxPerRun = 50;
        public static string Path => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library", "Logs", "hollowtide", "errors-inbox.jsonl");
        public static string RunName = "";          // the run log's file name, set by RunLog
        public static Func<int> TickNow = () => -1;
        public static volatile string Doing = "";   // the last command sent, set by RealSim
        static readonly object gate = new object();
        static readonly HashSet<string> seen = new HashSet<string>();
        static int written;
        static bool off;
        static readonly bool Tool = Array.IndexOf(Environment.GetCommandLineArgs(), "-logFile") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer) { off = true; return; }
            Application.logMessageReceivedThreaded += (text, stack, type) =>
            {
                bool counts = ErrorLog.Counts(type.ToString(), text);   // the same rule as the run's side file
                if (counts) Add(type.ToString(), text, stack);
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Add("Unhandled", e.ExceptionObject?.ToString(), "");
            Application.quitting += () => { lock (gate) if (written > 0) Write("quit", $"run ended with {written} errors reported", "", force: true); };
        }

        // A finding that is not an error (sim f0ec112: a night that hit its cap), in the inbox the same way: once per distinct text.
        public static void Finding(string type, string message) { if (off) return; lock (gate) { if (written >= MaxPerRun || !seen.Add(type + "|" + message)) return; Write(type, message, "", force: false); } }

        // A new run: its own 50 and its own distinct set.
        public static void NewRun(string runName) { lock (gate) { RunName = runName ?? ""; seen.Clear(); written = 0; } }

        static void Add(string type, string text, string stack)
        {
            if (off) return;
            string first = First(text);
            lock (gate)
            {
                if (written >= MaxPerRun || !seen.Add(type + "|" + first)) return;
                string at = First(stack);
                if (at.Length == 0 && text != null) foreach (var l in text.Split('\n')) if (l.TrimStart().StartsWith("at ")) { at = l.Trim(); break; }
                Write(type, first, at, force: false);
            }
        }

        static void Write(string type, string message, string stack, bool force)
        {
            if (!force && written >= MaxPerRun) return;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                int tick = -1; try { tick = TickNow(); } catch { }
                var line = new JObject
                {
                    ["time"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
                    ["build"] = new JObject { ["sim"] = Hollowtide.Game.SimBuild.Commit, ["content"] = Hollowtide.Game.SimBuild.ContentCommit, ["kind"] = ReplayStore.ExactBuild ? "full" : "quick" },
                    ["who"] = Tool ? "tool" : "player",   // a tool run (smoke, parade, bot record: they pass -logFile) or his own game
                    ["run"] = RunName, ["tick"] = tick, ["doing"] = Doing ?? "",
                    ["type"] = type, ["message"] = message, ["stack"] = stack ?? "",
                }.ToString(Formatting.None);
                File.AppendAllText(Path, line + "\n");
                if (!force) written++;
            }
            catch (Exception) { }   // the inbox never stops the game
        }

        static string First(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int i = s.IndexOf('\n');
            var t = (i < 0 ? s : s.Substring(0, i)).Trim();
            return t.Length > 400 ? t.Substring(0, 400) : t;
        }
    }
}
