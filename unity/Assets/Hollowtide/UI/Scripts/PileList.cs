using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Which kinds the pile shows (9 Nov): every kind it holds more than zero of, arrows included.
    // The catalog's order first, then any kind the catalog does not list yet, by name, so a new
    // item from content shows up instead of hiding. No Unity in here, so the plain checks run it.
    public static class PileList
    {
        public static List<string> Kinds(IList<string> order, IDictionary<string, int> pile)
        {
            var list = new List<string>();
            if (pile == null) return list;
            if (order != null)
                foreach (var k in order)
                    if (pile.TryGetValue(k, out int n) && n > 0) list.Add(k);
            list.AddRange(Unlisted(order, pile));
            return list;
        }

        // Every kind the pile holds that the catalog does not list.
        public static List<string> Unlisted(IList<string> order, IDictionary<string, int> pile)
        {
            var known = new HashSet<string>(order ?? new List<string>());
            var extra = new List<string>();
            if (pile != null) foreach (var kv in pile) if (kv.Value > 0 && !known.Contains(kv.Key)) extra.Add(kv.Key);
            extra.Sort(System.StringComparer.Ordinal);
            return extra;
        }
    }
}
