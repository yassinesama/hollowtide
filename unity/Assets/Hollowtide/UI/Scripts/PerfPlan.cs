using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The performance numbers (14 Nov, Yassine: "I want to see in game some numbers somewhere ... to see the actual perfs of
    // important metrics to track"): the rolling frame times, the limits that turn a number orange or red, the words of each
    // line and its one line hover tip in plain words. No Unity here, so make ui-check counts it.
    public static class PerfPlan
    {
        public const string PrefKey = "perf.panel";
        public const string SwitchOn = "Show performance numbers: on", SwitchOff = "Show performance numbers: off";
        public const string KeyName = "F4";
        public const float Refresh = 0.5f;               // the panel's numbers change twice a second
        public const float FrameOrangeMs = 20f, FrameRedMs = 33f, MemoryOrangeMb = 2000f;

        public enum Level { Fine, Orange, Red }

        public static Level Frame(float ms) => ms > FrameRedMs ? Level.Red : ms > FrameOrangeMs ? Level.Orange : Level.Fine;
        public static Level Memory(float mb) => mb > MemoryOrangeMb ? Level.Orange : Level.Fine;
        public static Level Sim(bool late) => late ? Level.Red : Level.Fine;

        // The last frames' times, for the average and the worst of the last seconds.
        public sealed class Frames
        {
            readonly float[] ms;
            int count, next;
            public Frames(int keep = 120) { ms = new float[keep]; }
            public void Add(float frameMs) { ms[next] = frameMs; next = (next + 1) % ms.Length; if (count < ms.Length) count++; }
            public float Average { get { if (count == 0) return 0f; float s = 0f; for (int i = 0; i < count; i++) s += ms[i]; return s / count; } }
            public float Worst { get { float w = 0f; for (int i = 0; i < count; i++) if (ms[i] > w) w = ms[i]; return w; } }
            public float PerSecond => Average > 0f ? 1000f / Average : 0f;
        }

        // One line: its words, its colour level and its hover tip.
        public struct Line { public string words, tip; public Level level; }

        static string One(float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        static string Whole(float v) => ((int)System.Math.Round(v)).ToString();

        // The panel's lines. hasSim false (no sample from the game yet): one waiting line in place of the game's numbers.
        // slowest is the game's own words, "belts 3.1 ms".
        public static List<Line> Lines(Frames f, float totalMb, float heapMb, bool hasSim, float simMs, float simWorstMs, float behindTicks,
            int beltItems, int enemies, int buildings, int drawn, string slowest)
        {
            bool late = behindTicks > 0f;
            var lines = new List<Line>
            {
                new Line { words = Whole(f.PerSecond) + " frames a second", level = Frame(f.Average),
                    tip = "Pictures drawn each second. 60 is smooth, under 30 feels slow." },
                new Line { words = "Frame " + One(f.Average) + " ms, worst " + One(f.Worst) + " ms", level = Frame(f.Worst),
                    tip = "Time to draw one picture, average and slowest of the last seconds. Over 20 ms is orange, over 33 red." },
            };
            if (hasSim)
            {
                lines.Add(new Line { words = "Sim step " + One(simMs) + " ms, worst " + One(simWorstMs) + " ms" + (late ? ", late " + Whole(behindTicks) + " steps" : ""), level = Sim(late),
                    tip = late ? "The game's rules cannot keep up with the speed: things move slower than they should." : "Time the game's rules take for one step. Red when they cannot keep up." });
                lines.Add(new Line { words = beltItems + " belt items, " + enemies + " enemies", level = Level.Fine,
                    tip = "Items riding on belts and enemies on the map now. More of them means more work each step." });
                lines.Add(new Line { words = buildings + " buildings, " + drawn + " drawn", level = Level.Fine,
                    tip = "Buildings placed, and things the screen drew in the last picture." });
                if (!string.IsNullOrEmpty(slowest))
                    lines.Add(new Line { words = "Slowest part: " + slowest, level = Level.Fine, tip = "The part of the picture that took the most time." });
            }
            else lines.Add(new Line { words = "Sim numbers: waiting for the game", level = Level.Fine, tip = "The game sends its numbers every 5 seconds." });
            lines.Add(new Line { words = "Memory " + Whole(totalMb) + " MB, heap " + Whole(heapMb) + " MB", level = Memory(totalMb),
                tip = "Memory the game uses, and the part its code manages itself. Over 2000 MB is orange." });
            return lines;
        }
    }
}
