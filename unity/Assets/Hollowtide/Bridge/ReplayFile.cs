using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // A sim test or a player's game played back on screen (the Mac app's -replay <file>). The file is the
    // run log format, read by the sim's own CommandLog. A watchable test adds a last line that is not a
    // command, with its assertions in words. RealSim applies each command at its tick; the fields below
    // the line are written on the sim thread and read by the banner.
    public sealed class ReplayFile
    {
        internal Hollowtide.Game.CommandLog.Log Log;
        public string Path;
        // Plain copies for the World, which does not reference the sim.
        public string Map => Log.Map;
        public ulong Seed => Log.Seed;
        public int Ring => Log.Ring;
        public bool Tutorial => Log.Tutorial;
        // 16 Nov: the guided game a tutorial log plays: its own id when the log names one, else the guided map's name ("maps/guided-wood"
        // plays "guided-wood"), so a bench's guided run replays the same game on screen.
        public string GuidedId => Log.GuidedId ?? (Log.Tutorial && Log.Map != null && Log.Map.Replace("\\", "/").Contains("guided-") ? System.IO.Path.GetFileNameWithoutExtension(Log.Map) : null);
        public int CommandCount => Log.Commands.Count;
        public IReadOnlyList<string> Problems => Log.Problems;
        // The assertions in words, and the tick the test ended on (0 when the file does not say).
        public readonly List<string> Words = new List<string>();
        public int EndTick;
        // The world hash the test ended on, when the file says, to compare with this run's.
        public string ExpectedHash;
        // The box round every position in the commands, to frame the camera on.
        public bool HasBox;
        public Vector2 Min = new Vector2(float.MaxValue, float.MaxValue), Max = new Vector2(float.MinValue, float.MinValue);

        public volatile int Applied, Refused;
        public volatile bool Over;
        public volatile string Hash;

        public Vector2 Centre => (Min + Max) / 2f;
        // Far enough to see the whole box from the game's camera (40 degrees, wide screen), with a margin.
        public float Distance => Mathf.Max(14f, Mathf.Max((Max - Min).x, (Max - Min).y * 1.6f) * 1.05f);

        public static ReplayFile Load(string path)
        {
            var lines = File.ReadAllLines(path);
            var file = new ReplayFile { Path = path, Log = Hollowtide.Game.CommandLog.Read(lines) };
            bool header = true;
            foreach (var raw in lines)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                JObject o;
                try { o = JObject.Parse(raw); } catch (Exception) { continue; }
                bool isHeader = header && o["cmd"] == null;
                header = false;
                if (isHeader) continue;
                if (o["cmd"] != null) { file.Grow(o["args"]); continue; }
                // The last line: its words, under whichever name the test writer used, and its tick.
                var words = o["assertions"] ?? o["assert"] ?? o["words"];
                if (words is JArray list) foreach (var w in list) file.Words.Add((string)w);
                else if (words != null) file.Words.Add((string)words);
                if (o["tick"] != null) file.EndTick = (int)o["tick"];
                if (o["hash"] != null) file.ExpectedHash = (string)o["hash"];
            }
            return file;
        }

        // Every {"x": .., "y": ..} anywhere in a command's arguments.
        void Grow(JToken t)
        {
            if (t is JObject o)
            {
                if (o["x"] != null && o["y"] != null && o.Count == 2)
                {
                    var p = new Vector2((float)o["x"], (float)o["y"]);
                    Min = Vector2.Min(Min, p); Max = Vector2.Max(Max, p); HasBox = true;
                    return;
                }
                foreach (var kv in o) Grow(kv.Value);
            }
            else if (t is JArray a) foreach (var v in a) Grow(v);
        }
    }
}
