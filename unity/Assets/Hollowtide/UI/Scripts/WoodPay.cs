using System;
using System.Collections.Generic;
using System.Text;

namespace Hollowtide.UI
{
    // Refined pays for raw at half (Yassine, 11 Nov; planks one for one since 8 Nov): one plank pays
    // two wood, one block pays two stone, in every cost, repair and rebuild. Raw goes first, the refined
    // fills only what is short, rounded up (3 wood short takes 2 planks). Refined a cost asks for by
    // name comes first; only the spare ones stand in. No Unity in here so a plain dotnet test checks it
    // (make ui-check). The name stays WoodPay: every caller already goes through it.
    public static class WoodPay
    {
        public const string Wood = "wood", Plank = "plank", Stone = "stone", Block = "block";
        public const int PerRefined = 2;   // raw one refined pays for

        // Raw item to the refined item that stands in for it.
        public static readonly Dictionary<string, string> RefinedFor = new Dictionary<string, string> { [Wood] = Plank, [Stone] = Block };

        static double Get(IDictionary<string, double> d, string k) => d.TryGetValue(k, out var v) ? v : 0;

        static double Spare(IDictionary<string, double> cost, Func<string, int> pile, string refined) => Math.Max(0, pile(refined) - Get(cost, refined));

        // How many of the refined item stand in for this raw item (0 when the raw covers it, or when
        // even the refined cannot make it up).
        public static double FromRefined(IDictionary<string, double> cost, Func<string, int> pile, string raw)
        {
            if (!RefinedFor.TryGetValue(raw, out var refined)) return 0;
            double rawShort = Get(cost, raw) - pile(raw);
            if (rawShort <= 1e-4) return 0;
            double need = Math.Ceiling(rawShort / PerRefined - 1e-6);
            return need <= Spare(cost, pile, refined) + 1e-4 ? need : 0;
        }

        // The old name: planks standing in for wood.
        public static double FromPlanks(IDictionary<string, double> cost, Func<string, int> pile) => FromRefined(cost, pile, Wood);

        // The first item the pile cannot pay, null when it pays all. A raw item is short only when its
        // spare refined cannot fill in.
        public static string FirstShort(IDictionary<string, double> cost, Func<string, int> pile)
        {
            foreach (var kv in cost)
                if (!RefinedFor.ContainsKey(kv.Key) && kv.Value > pile(kv.Key) + 1e-4) return kv.Key;
            foreach (var kv in cost)
                if (RefinedFor.ContainsKey(kv.Key) && ShortBy(cost, pile, kv.Key) > 1e-4) return kv.Key;
            return null;
        }

        // How much of an item is missing after the refined did what it could, in the raw item's count.
        public static double ShortBy(IDictionary<string, double> cost, Func<string, int> pile, string item)
        {
            if (!RefinedFor.TryGetValue(item, out var refined)) return Math.Max(0, Get(cost, item) - pile(item));
            return Math.Max(0, Get(cost, item) - pile(item) - Spare(cost, pile, refined) * PerRefined);
        }

        public static bool CanPay(IDictionary<string, double> cost, Func<string, int> pile) => FirstShort(cost, pile) == null;

        // What will be spent, in words: "10 wood", "4 wood + 3 planks", "3 planks" when no wood is left.
        // Without a pile, or when it cannot pay, the bill as asked.
        public static string Words(IDictionary<string, double> cost, Func<string, int> pile, Func<string, string> itemName)
        {
            string Name(string k) => itemName != null ? itemName(k) : k;
            var sb = new StringBuilder();
            foreach (var kv in cost)
            {
                if (sb.Length > 0) sb.Append(", ");
                double stand = pile != null ? FromRefined(cost, pile, kv.Key) : 0;
                if (stand <= 0) { sb.Append(Num(kv.Value)).Append(' ').Append(Name(kv.Key)); continue; }
                double rawSpent = Math.Max(0, Math.Min(kv.Value, pile(kv.Key)));
                if (rawSpent > 1e-4) sb.Append(Num(rawSpent)).Append(' ').Append(Name(kv.Key)).Append(" + ");
                sb.Append(Num(stand)).Append(' ').Append(Name(RefinedFor[kv.Key]));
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
        // it all, refined standing in for raw; otherwise names the first item short.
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
