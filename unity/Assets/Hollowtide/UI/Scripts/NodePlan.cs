using System;

namespace Hollowtide.UI
{
    // Clicking a resource shows what is left (13 Nov, Yassine, "deposits and mines"): trees as a bar of units left out
    // of the most it holds, a deposit that never runs out as "Unlimited", and how many mines dig it of the most allowed.
    // No Unity in here, so make ui-check counts it.
    public static class NodePlan
    {
        public static bool IsTrees(string kind) => kind == "woods";

        // "Trees", or "Iron ore deposit" from the item's name.
        public static string Title(string kind, Func<string, string> itemName)
        {
            if (IsTrees(kind)) return "Trees";
            string n = itemName != null ? itemName(kind) : kind;
            return string.IsNullOrEmpty(n) ? "Deposit" : char.ToUpperInvariant(n[0]) + n.Substring(1) + " deposit";
        }

        // How full the bar is, 0 to 1; -1 when there is no bar (unlimited, or the most is not known yet).
        public static float Fill(int left, int max, bool unlimited) => unlimited || max <= 0 ? -1f : Math.Max(0f, Math.Min(1f, left / (float)max));

        // "34 of 50 left", "34 left" before the game says the most, "Unlimited", "Nothing left".
        public static string Left(int left, int max, bool unlimited)
        {
            if (unlimited) return "Unlimited";
            if (left <= 0) return "Nothing left";
            return max > 0 ? left + " of " + max + " left" : left + " left";
        }

        // "Mines here: 2 of 4"; null for trees, or before the game sends the count.
        public static string Mines(string kind, int mines, int cap)
        {
            if (IsTrees(kind) || cap <= 0) return null;
            return "Mines here: " + mines + " of " + cap;
        }

        // Said on the mine's card and while placing one.
        public const string MinesShare = "Several mines can dig one deposit";
    }
}
