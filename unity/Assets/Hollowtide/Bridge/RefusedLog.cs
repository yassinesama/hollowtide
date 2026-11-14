using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Bridge
{
    // The player's refused clicks (13 Nov evening, Yassine's yes; docs/DESIGN.md "Queue for the next release"). A side file
    // beside the run log, the same name plus .refused.jsonl:
    //   ~/Library/Logs/hollowtide/runs/<yyyy-MM-dd-HHmmss>-<map>.refused.jsonl
    // It is never part of the command record and no replay reads it: replays read the .jsonl only, and the refused commands are
    // in there already as the sim saw them. One line per attempt that did not happen:
    //   {"tick": 1234, "from": "sim", "tried": "PlaceBuilding", "kind": "sawmill", "at": [12.5, 40.0],
    //    "reason": "forest", "words": "That is a wall of trees", "args": {...}}
    // "from" is "sim" (the sim refused a command the screen sent) or "screen" (the screen blocked the click before sending).
    // "words" is the sentence the player was shown. Opened on the first refusal, so a run with none leaves no file.
    // No Unity in here, so a plain dotnet check can drive it (unity/tools/refusedcheck).
    public sealed class RefusedLog : IDisposable
    {
        public string Path { get; }
        StreamWriter writer;
        bool failed;
        readonly object gate = new object();   // the sim thread writes sim refusals, the main thread writes screen ones

        // The words the player reads for a reason code. The bridge sets it to the screen's own table (UiCatalog.Words), so the
        // file holds the very sentence shown; until then a table with plain item names.
        public static Func<string, string> Words = new Hollowtide.UI.ReasonWords(item => item.Replace('_', ' ')).Refused;
        public static Action<string> Warn = _ => { };

        public RefusedLog(string runLogPath)
        {
            Path = runLogPath.EndsWith(".jsonl") ? runLogPath.Substring(0, runLogPath.Length - ".jsonl".Length) + ".refused.jsonl" : runLogPath + ".refused.jsonl";
        }

        // A command the sim answered no to. What was tried and where come from the command's own fields (Kind, Pos, From, ...).
        public void Sim(int tick, Hollowtide.Game.Command command, string reason)
        {
            if (command == null) return;
            var args = JObject.Parse(Hollowtide.Game.CommandLog.Line(tick, command))["args"] as JObject;
            Write(Line(tick, "sim", command.GetType().Name, KindOf(args), AtOf(args), reason, Words(reason), args));
        }

        // A click the screen stopped before sending. tried: the tool ("PlaceBuilding", "PlaceBelt", "PlaceWall", "MoveUnits", ...);
        // kind: the building, wall or unit kind, or null; at: the world spot clicked, or null; words: the sentence it showed.
        public void Screen(int tick, string tried, string kind, float[] at, string reason, string words)
            => Write(Line(tick, "screen", tried, kind, at, reason, string.IsNullOrEmpty(words) ? Words(reason) : words, null));

        public static string Line(int tick, string from, string tried, string kind, float[] at, string reason, string words, JObject args)
        {
            var o = new JObject { ["tick"] = tick, ["from"] = from, ["tried"] = tried ?? "" };
            if (!string.IsNullOrEmpty(kind)) o["kind"] = kind;
            if (at != null) o["at"] = new JArray(at[0], at[1]);
            o["reason"] = reason ?? "";
            o["words"] = words ?? "";
            if (args != null) o["args"] = args;
            return o.ToString(Formatting.None);
        }

        // The command's kind field, whichever name it carries.
        static string KindOf(JObject args)
        {
            if (args == null) return null;
            foreach (var name in new[] { "Kind", "kind", "Building", "WallKind", "Item" })
                if (args.TryGetValue(name, out var v) && v.Type == JTokenType.String) return (string)v;
            return null;
        }

        // The command's place: the first field that is a point ({"x", "y"}), in the order a placement names them.
        static float[] AtOf(JObject args)
        {
            if (args == null) return null;
            foreach (var name in new[] { "Pos", "At", "Position", "From", "Target", "To" })
                if (args.TryGetValue(name, out var v) && v is JObject p && p["x"] != null && p["y"] != null)
                    return new[] { (float)p["x"], (float)p["y"] };
            // A belt: where its drag started (the whole line is in args.Points).
            if (args["Points"] is JArray pts && pts.Count > 0 && pts[0] is JObject first && first["x"] != null) return new[] { (float)first["x"], (float)first["y"] };
            foreach (var prop in args.Properties())
                if (prop.Value is JObject p && p["x"] != null && p["y"] != null) return new[] { (float)p["x"], (float)p["y"] };
            return null;
        }

        void Write(string line)
        {
            lock (gate)
            {
                if (failed) return;
                try
                {
                    if (writer == null) writer = new StreamWriter(Path, true) { AutoFlush = true };
                    writer.WriteLine(line);
                }
                catch (Exception e) { failed = true; Warn("refused log off: " + e.Message); }
            }
        }

        public void Dispose() { lock (gate) { try { writer?.Dispose(); } catch { } writer = null; } }
    }
}
