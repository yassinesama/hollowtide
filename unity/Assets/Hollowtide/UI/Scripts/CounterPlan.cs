using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Strong and weak, from content only (19 Nov, Yassine: content JSON is the one source of every value and every "strong against /
    // weak against" line). A tower's "vs" gives a damage multiplier per monster class (missing: 1); strong is 1.5 or more, weak 0.5
    // or less (content's rule). 21 Nov (check B5c): the multipliers, each monster's class and piercesDome are the rules' (their Catalog,
    // handed in by the bridge through UiCatalog), never read from a row here. No Unity in here (make ui-check).
    public static class CounterPlan
    {
        public const double StrongAt = 1.5, WeakAt = 0.5;

        // The classes a "vs" table is strong against, the strongest first (then by name, so the order never jumps).
        public static List<string> Strong(IDictionary<string, double> vs) => Pick(vs, v => v >= StrongAt, true);
        // The classes it is weak against, the weakest first.
        public static List<string> Weak(IDictionary<string, double> vs) => Pick(vs, v => v <= WeakAt, false);

        static List<string> Pick(IDictionary<string, double> vs, Func<double, bool> keep, bool high)
        {
            var l = new List<(string c, double v)>();
            if (vs != null) foreach (var kv in vs) if (keep(kv.Value)) l.Add((kv.Key, kv.Value));
            l.Sort((a, b) => a.v != b.v ? (high ? b.v.CompareTo(a.v) : a.v.CompareTo(b.v)) : string.CompareOrdinal(a.c, b.c));
            return l.ConvertAll(x => x.c);
        }

        // The monsters of those classes, in the classes' order, then the monsters' own order.
        public static List<string> MonstersOf(IEnumerable<string> monsters, Func<string, string> classOf, IList<string> classes)
        {
            var l = new List<string>();
            if (monsters == null || classOf == null || classes == null) return l;
            foreach (var c in classes)
                foreach (var m in monsters)
                    if (classOf(m) == c && !l.Contains(m)) l.Add(m);
            return l;
        }

        // The towers strong against this class (the Book's "Answer with" pictures): every tower with a "vs" of 1.5 or more for it.
        public static List<string> TowersStrongAgainst(IEnumerable<KeyValuePair<string, Dictionary<string, double>>> towers, string cls)
        {
            var l = new List<string>();
            if (towers == null || string.IsNullOrEmpty(cls)) return l;
            foreach (var kv in towers)
                if (kv.Value != null && kv.Value.TryGetValue(cls, out var v) && v >= StrongAt) l.Add(kv.Key);
            return l;
        }

        // How hard this tower hits a monster of this class: its "vs" for it, 1 when it has none (20 Nov, the card's hover).
        public static double Factor(IDictionary<string, double> vs, string cls) => vs != null && cls != null && vs.TryGetValue(cls, out var v) ? v : 1.0;

        // The words on a monster's picture under Strong or Weak: "Bat: 2x damage".
        public static string Tip(string name, double factor) => name + ": " + factor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x damage";

        // A tower that fights (it has a "vs") and does not pierce domes is weak under a dome (content's rule, 19 Nov).
        public static bool WeakUnderDome(bool fights, bool piercesDome) => fights && !piercesDome;
    }
}
