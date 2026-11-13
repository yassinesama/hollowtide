using System.Collections.Generic;
using System.Linq;

namespace Hollowtide.UI
{
    // The replay viewer's rules with no Unity in them, so make ui-check counts them (13 Nov, Yassine): the five
    // speeds and their keys, where a mark sits on the scrub line, the time words, and the numbers panel's lines.
    public static class ReplayPlan
    {
        public static readonly int[] Speeds = { 1, 2, 3, 5, 10 };   // keys 1 to 5 pick them in this order
        public const float JumpSeconds = 10f;                       // left and right jump this far

        // Key 1 to 5 to a speed, 0 for any other key.
        public static int SpeedOfKey(int digit) => digit >= 1 && digit <= Speeds.Length ? Speeds[digit - 1] : 0;

        // Where a tick sits on the scrub line, 0 at the left end, 1 at the right.
        public static float At(int tick, int ticks) => ticks <= 0 ? 0f : System.Math.Max(0f, System.Math.Min(1f, tick / (float)ticks));

        // A click on the scrub line at x (0 to 1) asks for this tick.
        public static int TickAt(float x, int ticks) => (int)System.Math.Round(System.Math.Max(0f, System.Math.Min(1f, x)) * ticks);

        // The tick a jump lands on, inside the game.
        public static int Jump(int tick, int ticks, float tps, float seconds) => System.Math.Max(0, System.Math.Min(ticks, tick + (int)System.Math.Round(seconds * tps)));

        // "4:05 / 31:20".
        public static string Time(int tick, int ticks, float tps) => Clock(tick, tps) + " / " + Clock(ticks, tps);
        public static string Clock(int tick, float tps)
        {
            int s = tps <= 0 ? 0 : (int)(tick / tps);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        // The numbers panel: night, Hearthfire, then kills by source, most first ("Arrow towers 41").
        public static List<string> Lines(int night, float hp, float hpMax, IDictionary<string, int> killsBy, System.Func<string, string> name)
        {
            var lines = new List<string> { "Night " + night, "Hearthfire " + (int)System.Math.Ceiling(hp) + " of " + (int)System.Math.Ceiling(hpMax) };
            if (killsBy == null || killsBy.Count == 0) { lines.Add("No kills yet"); return lines; }
            foreach (var kv in killsBy.Where(k => k.Value > 0).OrderByDescending(k => k.Value).ThenBy(k => k.Key))
                lines.Add((name != null ? name(kv.Key) : kv.Key) + " " + kv.Value);
            return lines;
        }

        // A mark's colour group, so night marks and moment marks read apart on the line.
        public static bool IsNight(string kind) => kind == "night";
    }
}
