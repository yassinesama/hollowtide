using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The words on the enemy card (docs/DESIGN.md, 11 Nov): name, health, damage, speed, what it
    // resists, what it is weak to, its special and its cooldown. Pure, tested in Check~.
    public static class EnemyCardPlan
    {
        // The card's title: the row's displayName; the rules' card name is the kind's id (RIFT_OX on his shot), so it only stands when it is not that id.
        public static string Title(string cardName, string kind, string displayName)
        {
            if (!string.IsNullOrEmpty(displayName)) return displayName;
            if (!string.IsNullOrEmpty(cardName) && cardName != kind) return cardName;
            return (kind ?? "").Replace('_', ' ');
        }

        // The special's name: content's "specialName" for the monster (19 Nov, one source rule), else the sim's word as it is.
        public static string SpecialName(string special, string contentName = null)
        {
            if (string.IsNullOrEmpty(special)) return null;
            if (!string.IsNullOrEmpty(contentName)) return contentName;
            return char.ToUpperInvariant(special[0]) + special.Substring(1).Replace('_', ' ');
        }

        // "Fire breath every 8 s, ready in 3 s", "..., ready now", or without the wait on a kind card (-1).
        public static string SpecialLine(string special, float everySeconds, float inSeconds, string contentName = null)
        {
            var name = SpecialName(special, contentName);
            if (name == null) return null;
            var line = everySeconds > 0f ? name + " every " + Secs(everySeconds) : name;
            if (inSeconds < 0f) return line;
            return line + (inSeconds <= 0.05f ? ", ready now" : ", ready in " + Secs(inSeconds));
        }

        // "fire 50%, frost 75%": what it takes from each damage kind, smallest first for resists,
        // biggest first for weaknesses. Empty when none.
        public static string Scales(IDictionary<string, float> scales, bool weak)
        {
            if (scales == null || scales.Count == 0) return "";
            var list = new List<KeyValuePair<string, float>>(scales);
            list.Sort((a, b) => weak ? b.Value.CompareTo(a.Value) : a.Value.CompareTo(b.Value));
            var parts = new List<string>();
            foreach (var kv in list) parts.Add(kv.Key.Replace('_', ' ') + " " + (kv.Value <= 0f ? "immune" : Pct(kv.Value)));
            return string.Join(", ", parts);
        }

        // What a hit of a damage kind does, on a chip beside its picture (14 Nov, Yassine): "x0.25", "x2", "immune" at 0.
        public static string Mult(float scale)
        {
            if (scale <= 0f) return "immune";
            float r = (float)System.Math.Round(scale, 2, System.MidpointRounding.AwayFromZero);
            return "x" + r.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        // The chips of one row, in the order Scales uses: resists smallest first, weaknesses biggest first.
        public static List<(string kind, string words)> Chips(IDictionary<string, float> scales, bool weak)
        {
            var chips = new List<(string kind, string words)>();
            if (scales == null) return chips;
            var list = new List<KeyValuePair<string, float>>(scales);
            list.Sort((a, b) => weak ? b.Value.CompareTo(a.Value) : a.Value.CompareTo(b.Value));
            foreach (var kv in list) chips.Add((kv.Key, kv.Key.Replace('_', ' ') + " " + Mult(kv.Value)));
            return chips;
        }

        // Damage and how often: "12 a hit, 1.5 hits a second".
        public static string Damage(float damage, float attacksPerSecond)
        {
            var d = Round(damage) + " a hit";
            return attacksPerSecond > 0f ? d + ", " + One(attacksPerSecond) + (attacksPerSecond == 1f ? " hit a second" : " hits a second") : d;
        }

        // Tags under the name: "Boss", "Flies", "Only towers can hurt it".
        public static string Tags(bool boss, bool flies, bool onlyTowersHurt)
        {
            var parts = new List<string>();
            if (boss) parts.Add("Boss");
            if (flies) parts.Add("Flies");
            if (onlyTowersHurt) parts.Add("Only towers can hurt it");
            return string.Join(", ", parts);
        }

        public static string Pct(float scale) => Round(scale * 100f) + "%";
        static string Secs(float s) => (s < 10f ? One(s) : Round(s).ToString()) + " s";
        static int Round(float v) => (int)System.Math.Round(v, System.MidpointRounding.AwayFromZero);
        static string One(float v)
        {
            float r = (float)System.Math.Round(v, 1, System.MidpointRounding.AwayFromZero);
            return r == (int)r ? ((int)r).ToString() : r.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
