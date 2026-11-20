using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Strong and weak, from content only (19 Nov, Yassine: content JSON is the one source of every value and every "strong against /
    // weak against" line). A tower's "vs" gives a damage multiplier per monster class (missing: 1); strong is 1.5 or more, weak 0.5
    // or less (content's rule). A monster's class is its enemies.json "class". No Unity in here (make ui-check).
    public static class CounterPlan
    {
        public const double StrongAt = 1.5, WeakAt = 0.5;

        // The classes a "vs" table is strong against, the strongest first (then by name, so the order never jumps).
        public static List<string> Strong(Dictionary<string, object> vs) => Pick(vs, v => v >= StrongAt, true);
        // The classes it is weak against, the weakest first.
        public static List<string> Weak(Dictionary<string, object> vs) => Pick(vs, v => v <= WeakAt, false);

        static List<string> Pick(Dictionary<string, object> vs, System.Func<double, bool> keep, bool high)
        {
            var l = new List<(string c, double v)>();
            if (vs != null) foreach (var kv in vs) if (kv.Value is double d && keep(d)) l.Add((kv.Key, d));
            l.Sort((a, b) => a.v != b.v ? (high ? b.v.CompareTo(a.v) : a.v.CompareTo(b.v)) : string.CompareOrdinal(a.c, b.c));
            return l.ConvertAll(x => x.c);
        }

        // The monsters of those classes, in the classes' order, then content's own order; rows starting with "_" are notes.
        public static List<string> MonstersOf(Dictionary<string, object> enemies, IList<string> classes)
        {
            var l = new List<string>();
            if (enemies == null || classes == null) return l;
            foreach (var c in classes)
                foreach (var kv in enemies)
                    if (!kv.Key.StartsWith("_") && MiniJson.Str(kv.Value as Dictionary<string, object>, "class") == c && !l.Contains(kv.Key)) l.Add(kv.Key);
            return l;
        }

        // The tower rows strong against this class (the Book's "Answer with" pictures): every row with a "vs" of 1.5 or more for it.
        public static List<string> TowersStrongAgainst(Dictionary<string, object> buildings, string cls)
        {
            var l = new List<string>();
            if (buildings == null || string.IsNullOrEmpty(cls)) return l;
            foreach (var kv in buildings)
            {
                if (kv.Key.StartsWith("_")) continue;
                var vs = MiniJson.Obj(kv.Value as Dictionary<string, object>, "vs");
                if (vs != null && vs.TryGetValue(cls, out var v) && v is double d && d >= StrongAt) l.Add(kv.Key);
            }
            return l;
        }

        // How hard this tower hits a monster: its "vs" for the monster's class, 1 when it has none (20 Nov, the card's hover).
        public static double Factor(Dictionary<string, object> vs, Dictionary<string, object> enemies, string kind)
        {
            var row = enemies != null && kind != null && enemies.TryGetValue(kind, out var r) ? r as Dictionary<string, object> : null;
            string cls = MiniJson.Str(row, "class");
            return vs != null && cls != null && vs.TryGetValue(cls, out var v) && v is double d ? d : 1.0;
        }

        // The words on a monster's picture under Strong or Weak: "Bat: 2x damage".
        public static string Tip(string name, double factor) => name + ": " + factor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x damage";

        // A tower without "piercesDome": true is weak under a dome (content's rule, 19 Nov).
        public static bool WeakUnderDome(Dictionary<string, object> towerRow) => towerRow != null && towerRow.ContainsKey("vs") && !MiniJson.Bool(towerRow, "piercesDome");
    }
}
