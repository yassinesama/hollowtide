using System;
using System.Collections.Generic;
using System.Text;

namespace Hollowtide.UI
{
    // A price shown in full (18 Nov, Yassine: "show me WHAT is missing"): every item of it with what he has and what it needs,
    // green when there is enough and red when not, always visible; the button greyed with the missing amounts spelled once, or the
    // base level it waits for. Stone stands in for blocks the way the game pays (WoodPay).
    public static class PricePlan
    {
        public struct Row { public string item; public int have, need; public bool enough; }

        public static List<Row> Rows(IDictionary<string, int> cost, Func<string, int> pile)
        {
            var rows = new List<Row>();
            if (cost == null) return rows;
            var d = WoodPay.Of(cost);
            foreach (var kv in cost)
                rows.Add(new Row { item = kv.Key, have = pile != null ? pile(kv.Key) : 0, need = kv.Value, enough = pile == null || WoodPay.ShortBy(d, pile, kv.Key) <= 1e-4 });
            return rows;
        }

        // "Missing 38 blocks, 4 planks"; null when nothing is missing.
        public static string Missing(IDictionary<string, int> cost, Func<string, int> pile, Func<string, string> itemName)
        {
            if (cost == null || pile == null) return null;
            var d = WoodPay.Of(cost);
            var sb = new StringBuilder();
            foreach (var kv in cost)
            {
                int shortBy = (int)Math.Ceiling(WoodPay.ShortBy(d, pile, kv.Key) - 1e-4);
                if (shortBy <= 0) continue;
                sb.Append(sb.Length == 0 ? "Missing " : ", ").Append(shortBy).Append(' ').Append(Plural(itemName != null ? itemName(kv.Key) : kv.Key, shortBy).ToLowerInvariant());
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }

        // The game's lock on a level ("locked_2"): "Needs base level 2"; null for any other reason.
        public static string Lock(string reason)
        {
            if (string.IsNullOrEmpty(reason) || !reason.StartsWith("locked")) return null;
            return reason.Length > 7 ? "Needs base level " + reason.Substring(7) : "Needs a higher base level";
        }

        // The button's words: the action when it can be done, else the lock, else what is missing, else the game's own words.
        public static string Button(string label, bool ok, string reason, string missing, string reasonWords)
        {
            if (ok) return label;
            return Lock(reason) ?? missing ?? (string.IsNullOrEmpty(reasonWords) ? label : label + ": " + reasonWords.ToLowerInvariant());
        }

        static string Plural(string name, int n) => n == 1 || name.EndsWith("s") ? name : name + "s";
    }
}
