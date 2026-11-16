using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hollowtide.UI
{
    // How a night went (16 Nov, Yassine tunes waves by replaying a night): set by the game at dawn or on defeat, kept until
    // the next dusk. Filled from the sim's State.NightResult.
    public class UiNightResult
    {
        public int night, attempt = 1;
        public bool lost;
        public float seconds;
        public int fireHpLost, fireHpMax;
        public Dictionary<string, int> killsBy = new Dictionary<string, int>();   // sim's KillsBy as it is: "arrow_tower+stone_arrow", "unit:knight", "hero:sword", "hero:bow", "other"
        public Dictionary<string, int> through = new Dictionary<string, int>();   // enemy kind to how many reached the Hearthfire
        public int heroDeaths, wallsLost, buildingsLost;
    }

    // The end of night panel's words and order. No Unity in here so a plain dotnet test checks it (make ui-check).
    public static class NightResultPlan
    {
        public const string Hero = "hero", Other = "other";

        // Who killed, as the picture the panel shows (sim's KillsBy keys, 16 Nov): "arrow_tower+stone_arrow" is the arrow tower
        // (the ammo after the plus is not a picture), "unit:knight" the knight, "hero:sword" and "hero:bow" both the hero,
        // "other" stays "other" (the "?" tile).
        public static string Killer(string key)
        {
            if (string.IsNullOrEmpty(key)) return Other;
            if (key.StartsWith("hero")) return Hero;
            if (key.StartsWith("unit:")) return key.Substring(5);
            int plus = key.IndexOf('+');
            return plus > 0 ? key.Substring(0, plus) : key;
        }

        // KillsBy with the keys of one picture added together (the hero's bow and sword are one hero).
        public static Dictionary<string, int> ByKiller(Dictionary<string, int> killsBy)
        {
            var d = new Dictionary<string, int>();
            if (killsBy == null) return d;
            foreach (var kv in killsBy) { string k = Killer(kv.Key); d[k] = (d.TryGetValue(k, out int n) ? n : 0) + kv.Value; }
            return d;
        }

        // "Night 3 held", "Night 3 lost".
        public static string Title(UiNightResult r) => SeasonWords.NightName(r.night) + (r.lost ? " lost" : " held");

        // "Try 2" from the second attempt on, "" on the first.
        public static string Attempt(int attempt) => attempt > 1 ? "Try " + attempt : "";

        // The line on the strip during a night: "Night 3, try 2", "" on a first try.
        public static string NightLine(int night, int attempt) => attempt > 1 ? SeasonWords.NightName(night) + ", try " + attempt : "";

        // "2:35".
        public static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)Math.Round(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // How much of the Hearthfire's health the night took, 0 to 1.
        public static float FireShare(UiNightResult r) => r.fireHpMax <= 0 ? 0f : Math.Max(0f, Math.Min(1f, r.fireHpLost / (float)r.fireHpMax));

        // "Hearthfire lost 120 of 500".
        public static string FireWords(UiNightResult r) => r.fireHpLost <= 0 ? "Hearthfire untouched" : "Hearthfire lost " + r.fireHpLost + " of " + r.fireHpMax;

        // Biggest first, ties by name, at most max entries; zero counts dropped.
        public static List<(string kind, int count)> Top(Dictionary<string, int> counts, int max)
        {
            var list = new List<(string, int)>();
            if (counts == null) return list;
            foreach (var kv in counts) if (kv.Value > 0) list.Add((kv.Key, kv.Value));
            list.Sort((a, b) => b.Item2 != a.Item2 ? b.Item2.CompareTo(a.Item2) : string.CompareOrdinal(a.Item1, b.Item1));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        // The small facts under the bars: "Hero fell twice", "4 wall pieces lost", "1 building lost"; empty ones left out.
        public static List<string> Losses(UiNightResult r)
        {
            var l = new List<string>();
            if (r.heroDeaths == 1) l.Add("Hero fell once");
            else if (r.heroDeaths == 2) l.Add("Hero fell twice");
            else if (r.heroDeaths > 2) l.Add("Hero fell " + r.heroDeaths + " times");
            if (r.wallsLost > 0) l.Add(r.wallsLost + (r.wallsLost == 1 ? " wall piece lost" : " wall pieces lost"));
            if (r.buildingsLost > 0) l.Add(r.buildingsLost + (r.buildingsLost == 1 ? " building lost" : " buildings lost"));
            return l;
        }
    }
}
