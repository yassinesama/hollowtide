using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A night ends when its wave is cleared, with a 5 minute cap (16 Nov). The strip shows "Enemies left: N" with the kinds
    // as pictures; with 5 or fewer left each one pulses on the minimap and Find walks the camera to the next (Yassine: "I'd
    // rather spot bugs and blocked char"); a cap bar only in the last minute. No Unity in here (make ui-check).
    public static class NightLeftPlan
    {
        public const int FewLeft = 5;
        public const float CapBarSeconds = 60f;

        // Kind to count: the ones alive now plus the ones still to come, biggest first, ties by name.
        public static List<(string kind, int count)> Kinds(IEnumerable<string> aliveKinds, IDictionary<string, int> toCome)
        {
            var d = new Dictionary<string, int>();
            if (aliveKinds != null) foreach (var k in aliveKinds) if (!string.IsNullOrEmpty(k)) d[k] = (d.TryGetValue(k, out int n) ? n : 0) + 1;
            if (toCome != null) foreach (var kv in toCome) if (kv.Value > 0) d[kv.Key] = (d.TryGetValue(kv.Key, out int n) ? n : 0) + kv.Value;
            var list = new List<(string, int)>();
            foreach (var kv in d) list.Add((kv.Key, kv.Value));
            list.Sort((a, b) => b.Item2 != a.Item2 ? b.Item2.CompareTo(a.Item2) : string.CompareOrdinal(a.Item1, b.Item1));
            return list;
        }

        // The count the strip shows: the game's when it says, else what is alive.
        public static int Left(int gameSays, int alive) => gameSays >= 0 ? gameSays : alive;

        public static string Words(int left) => "Enemies left: " + Math.Max(0, left);

        // The few left are marked and found one by one.
        public static bool Few(int left) => left > 0 && left <= FewLeft;

        // The cap bar shows only in the last minute before the cap; its fill is the time left over that minute.
        public static bool CapBar(float capSecondsLeft) => capSecondsLeft >= 0f && capSecondsLeft <= CapBarSeconds;
        public static float CapFill(float capSecondsLeft) => Math.Max(0f, Math.Min(1f, capSecondsLeft / CapBarSeconds));

        // Find: the next one after the last found, round and round.
        public static int Next(int count, int last) => count <= 0 ? -1 : (last + 1) % count;

        // The end panel's line: "Cleared in 1:42", or "Ended at the cap, 3 left: 2 runners, 1 bat".
        public static string EndWords(string endedBy, float seconds, IDictionary<string, int> leftAtEnd, Func<string, string> name)
        {
            if (endedBy != "cap") return "Cleared in " + NightResultPlan.Clock(seconds);
            int n = 0; var parts = new List<string>();
            if (leftAtEnd != null)
                foreach (var kv in leftAtEnd)
                {
                    if (kv.Value <= 0) continue;
                    n += kv.Value;
                    string nm = name != null ? name(kv.Key) : kv.Key;
                    parts.Add(kv.Value + " " + (kv.Value == 1 && nm.EndsWith("s") ? nm.Substring(0, nm.Length - 1) : nm));
                }
            return "Ended at the cap, " + n + " left" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
        }
    }
}
