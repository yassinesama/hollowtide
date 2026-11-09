using System;
using System.Collections.Generic;
using System.Text;

namespace Hollowtide.UI
{
    // Planks pay for wood one for one in every cost, repair and rebuild: wood first, then planks
    // (Yassine, 8 Nov). No Unity in here so a plain dotnet test can check it (make ui-check).
    // A bill of 5 wood with 3 wood and 4 planks in the pile pays 3 wood and 2 planks; it is short
    // only when wood and spare planks together fall short. Planks a cost asks for by name come
    // first, only the planks left over stand in for wood.
    public static class WoodPay
    {
        public const string Wood = "wood", Plank = "plank";

        static double Get(IDictionary<string, double> d, string k) => d.TryGetValue(k, out var v) ? v : 0;

        // How many planks stand in for wood in this bill (0 when wood covers it, or when even the
        // planks cannot make it up).
        public static double FromPlanks(IDictionary<string, double> cost, Func<string, int> pile)
        {
            double woodShort = Get(cost, Wood) - pile(Wood);
            if (woodShort <= 0) return 0;
            double spare = pile(Plank) - Get(cost, Plank);
            return woodShort <= spare + 1e-4 ? woodShort : 0;
        }

        // The first item the pile cannot pay, null when it pays all. Wood is short only when the
        // spare planks cannot fill in.
        public static string FirstShort(IDictionary<string, double> cost, Func<string, int> pile)
        {
            foreach (var kv in cost)
                if (kv.Key != Wood && kv.Value > pile(kv.Key) + 1e-4) return kv.Key;
            double woodShort = Get(cost, Wood) - pile(Wood);
            if (woodShort > 1e-4 && woodShort > pile(Plank) - Get(cost, Plank) + 1e-4) return Wood;
            return null;
        }

        // How much of an item is missing after the planks did what they could.
        public static double ShortBy(IDictionary<string, double> cost, Func<string, int> pile, string item)
        {
            if (item != Wood) return Math.Max(0, Get(cost, item) - pile(item));
            double spare = Math.Max(0, pile(Plank) - Get(cost, Plank));
            return Math.Max(0, Get(cost, Wood) - pile(Wood) - spare);
        }

        public static bool CanPay(IDictionary<string, double> cost, Func<string, int> pile) => FirstShort(cost, pile) == null;

        // "3 wood (2 from planks), 2 stone": the bill in words, saying when planks fill in for wood.
        public static string Words(IDictionary<string, double> cost, Func<string, int> pile, Func<string, string> itemName)
        {
            var sb = new StringBuilder();
            double fromPlanks = pile != null ? FromPlanks(cost, pile) : 0;
            foreach (var kv in cost)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(Num(kv.Value)).Append(' ').Append(itemName != null ? itemName(kv.Key) : kv.Key);
                if (kv.Key == Wood && fromPlanks > 0) sb.Append(" (").Append(Num(fromPlanks)).Append(" from ").Append(itemName != null ? itemName(Plank) : "planks").Append(')');
            }
            return sb.ToString();
        }

        static string Num(double v) => Math.Abs(v - Math.Round(v)) < 1e-4 ? ((long)Math.Round(v)).ToString() : v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        // The same, from whole numbers.
        public static Dictionary<string, double> Of(IEnumerable<KeyValuePair<string, int>> cost)
        {
            var d = new Dictionary<string, double>();
            if (cost != null) foreach (var kv in cost) d[kv.Key] = (Get(d, kv.Key)) + kv.Value;
            return d;
        }
        public static Dictionary<string, double> Of(IEnumerable<KeyValuePair<string, float>> cost)
        {
            var d = new Dictionary<string, double>();
            if (cost != null) foreach (var kv in cost) d[kv.Key] = (Get(d, kv.Key)) + kv.Value;
            return d;
        }

        // A running bill (a row of buildings, a stamp): adds cost to spent when the pile still pays
        // it all, planks standing in for wood; otherwise names the first item short.
        public static bool Add(Dictionary<string, double> spent, IDictionary<string, double> cost, Func<string, int> pile, out string missing)
        {
            var total = new Dictionary<string, double>(spent);
            foreach (var kv in cost) total[kv.Key] = Get(total, kv.Key) + kv.Value;
            missing = FirstShort(total, pile);
            if (missing != null) return false;
            foreach (var kv in cost) spent[kv.Key] = Get(spent, kv.Key) + kv.Value;
            return true;
        }
    }
}
