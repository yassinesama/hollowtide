using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A night ends when its wave is cleared, with a 5 minute cap (16 Nov). The strip shows "Enemies left: N" with the kinds
    // as pictures; with 5 or fewer left each one pulses on the minimap and Find walks the camera to the next (Yassine: "I'd
    // rather spot bugs and blocked char"); a cap bar only in the last minute. No Unity in here (make ui-check).
    // One spawn job still to come out (sim State.ToCome, f0ec112), by day or night: its rift (-1 none), kind, count and the
    // seconds before its next one comes out.
    public class UiComing { public int rift = -1; public string kind; public int count; public float seconds; }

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

        // What is still to come, kind to count.
        public static Dictionary<string, int> ByKind(IEnumerable<UiComing> list)
        {
            var d = new Dictionary<string, int>();
            if (list != null) foreach (var c in list) if (c != null && c.count > 0 && !string.IsNullOrEmpty(c.kind)) d[c.kind] = (d.TryGetValue(c.kind, out int n) ? n : 0) + c.count;
            return d;
        }
        public static int Count(IEnumerable<UiComing> list) { int n = 0; if (list != null) foreach (var c in list) if (c != null && c.count > 0) n += c.count; return n; }
        public static float Soonest(IEnumerable<UiComing> list) { float s = -1f; if (list != null) foreach (var c in list) if (c != null && c.count > 0 && (s < 0f || c.seconds < s)) s = c.seconds; return s; }
        public static List<int> Rifts(IEnumerable<UiComing> list)
        {
            var r = new List<int>();
            if (list != null) foreach (var c in list) if (c != null && c.count > 0 && c.rift >= 0 && !r.Contains(c.rift)) r.Add(c.rift);
            r.Sort();
            return r;
        }

        // By day (16 Nov, Yassine: "the rift never stops, day and night"): "Day attack: 6 in 0:20, rift 2", "Day attack: 3 out".
        // left: the game's count of the wave still out plus to come (-1 unknown: what is still to come).
        // side: a rift's side by compass from the main base (17 Nov), else "rift 2".
        public static string DayWords(int left, IList<UiComing> toCome, Func<int, string> side = null)
        {
            int coming = Count(toCome);
            int n = left >= 0 ? left : coming;
            float soon = Soonest(toCome);
            var rifts = Rifts(toCome);
            string w = "Day attack: " + n;
            if (coming > 0 && soon > 0.5f && coming == n) w += " in " + NightResultPlan.Clock(soon);
            else if (coming < n) w += " out";
            if (side != null)
            {
                var names = new List<string>();
                foreach (var r in rifts) { var n2 = side(r); if (!string.IsNullOrEmpty(n2) && !names.Contains(n2)) names.Add(n2); }
                if (names.Count > 0) return w + ", from the " + string.Join(" and the ", names);
            }
            if (rifts.Count == 1) w += ", rift " + (rifts[0] + 1);
            else if (rifts.Count > 1) w += ", rifts " + string.Join(" and ", rifts.ConvertAll(x => (x + 1).ToString()));
            return w;
        }
        public static bool DayShows(int left, IList<UiComing> toCome) => left > 0 || Count(toCome) > 0;

        // The guided step "night monsters are bigger": the two pictures' sides, the night one at its true ratio to the day one.
        public static (float day, float night) SizePictures(float daySize, float nightSize, float daySide)
        {
            if (daySize <= 0f || nightSize <= 0f) return (daySide, daySide);
            return (daySide, daySide * nightSize / daySize);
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
