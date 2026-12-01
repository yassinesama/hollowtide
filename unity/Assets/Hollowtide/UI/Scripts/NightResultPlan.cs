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
        // Damage (16 Nov, Yassine: "give me the total damage dealt" and its share): dealt per defence with KillsBy's keys, the
        // night's total, and what the fire and the walls took. 0 and empty until the game says.
        public Dictionary<string, int> damageBy = new Dictionary<string, int>();
        public int damageTotal, damageTakenFire, damageTakenWalls;
        public int damageTakenBuildings, damageTakenUnits, hitsBlocked;   // sim 2ebb3e5: hits a shield or an immunity stopped
        // How it ended (16 Nov): "cleared" or "cap", and what was still alive or to come at the cap.
        public string endedBy;
        public Dictionary<string, int> leftAtEnd = new Dictionary<string, int>();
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
            if (key.StartsWith("trap:")) return key.Substring(5);   // "trap:stake_trap" is the stake trap's picture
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

        // Time played (18 Nov): "1:23:45", or "23:45" under an hour.
        public static string PlayTime(float seconds)
        {
            int s = Math.Max(0, (int)seconds);
            string ms = (s / 60 % 60).ToString(s >= 3600 ? "00" : "0", CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
            return s >= 3600 ? (s / 3600) + ":" + ms : ms;
        }

        // "2:35".
        public static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)Math.Round(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // How much of the Hearthfire's health the night took, 0 to 1.
        public static float FireShare(UiNightResult r) => r.fireHpMax <= 0 ? 0f : Math.Max(0f, Math.Min(1f, r.fireHpLost / (float)r.fireHpMax));

        // "Hearthfire lost 120 of 500".
        public static string FireWords(UiNightResult r) => r.fireHpLost <= 0 ? "Main base untouched" : "Main base lost " + r.fireHpLost + " of " + r.fireHpMax;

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

        // One line per defence for the panel: its damage, its share of the night's total (0 to 1) and its kills, biggest damage
        // first. With no damage known (an older game) the share is its kills' share. Keys grouped by picture, as for kills.
        public struct Share { public string kind; public int damage, kills; public float share; }
        public static List<Share> Shares(UiNightResult r, int max)
        {
            var dmg = ByKiller(r.damageBy);
            var kills = ByKiller(r.killsBy);
            int total = 0; foreach (var v in dmg.Values) total += v;
            if (r.damageTotal > total) total = r.damageTotal;
            bool byDamage = total > 0;
            int killTotal = 0; foreach (var v in kills.Values) killTotal += v;
            var kinds = new HashSet<string>(dmg.Keys); foreach (var k in kills.Keys) kinds.Add(k);
            var list = new List<Share>();
            foreach (var k in kinds)
            {
                int d = dmg.TryGetValue(k, out var dv) ? dv : 0, n = kills.TryGetValue(k, out var kv) ? kv : 0;
                if (d <= 0 && n <= 0) continue;
                // With damage known, a source that dealt none has no bar (16 Nov: a "?" row at 0, the "other" kills of a burn, a fall or a crush).
                if (byDamage && d <= 0) continue;
                float s = byDamage ? d / (float)total : killTotal > 0 ? n / (float)killTotal : 0f;
                list.Add(new Share { kind = k, damage = d, kills = n, share = s });
            }
            list.Sort((a, b) => b.share != a.share ? b.share.CompareTo(a.share) : b.kills != a.kills ? b.kills.CompareTo(a.kills) : string.CompareOrdinal(a.kind, b.kind));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        // "1240, 46%" beside the bar; "11 killed" when no damage is known.
        public static string ShareWords(Share s, bool damageKnown) => damageKnown ? s.damage + ", " + (int)Math.Round(s.share * 100f) + "%" : s.kills + " killed";

        // "Damage dealt: 2700", or "Killed by" without damage.
        public static string DealtTitle(UiNightResult r)
        {
            int total = r.damageTotal; if (total <= 0 && r.damageBy != null) foreach (var v in r.damageBy.Values) total += v;
            return total > 0 ? "Damage dealt: " + total : "Killed by";
        }

        // The tip on the fire's words: what the fire and the walls took.
        // The fire took damage although no enemy is named as reaching it (16 Nov, sim: ranged shots, breaths and blows from an
        // enemy that died the same tick name no attacker), so "Nothing got through" would lie.
        public static bool FireHit(UiNightResult r) => r.fireHpLost > 0 || r.damageTakenFire > 0;
        public static string NothingThroughWords(UiNightResult r) => FireHit(r) ? "Hit from range: no enemy reached the main base, but it took " + Math.Max(r.fireHpLost, r.damageTakenFire) + " damage" : "Nothing got through";

        public static string TakenWords(UiNightResult r) => "The main base took " + r.damageTakenFire + " damage, the walls " + r.damageTakenWalls
            + ", other buildings " + r.damageTakenBuildings + ", units " + r.damageTakenUnits
            + (r.hitsBlocked > 0 ? ". " + r.hitsBlocked + (r.hitsBlocked == 1 ? " hit was" : " hits were") + " stopped by a shield or an immunity" : "");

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
