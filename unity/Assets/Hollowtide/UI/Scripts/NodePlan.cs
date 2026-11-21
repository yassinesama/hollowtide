using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Clicking a resource shows what is left (13 Nov, Yassine, "deposits and mines"): trees as a bar of units left out
    // of the most it holds, a deposit that never runs out as "Unlimited", and how many mines dig it of the most allowed.
    // No Unity in here, so make ui-check counts it.
    public static class NodePlan
    {
        // What the rules know of each node kind (21 Nov, checks B1f and the one reader rule): which kinds are trees (cut down by
        // the hero) and which item each gives. The rules read nodes.json; the bridge hands the facts in with Hand once a run, so
        // the screens neither type a node name nor read that file a second time.
        static readonly HashSet<string> treeKinds = new HashSet<string>();
        static readonly Dictionary<string, string> gives = new Dictionary<string, string>();
        public static void Hand(IEnumerable<string> trees, IEnumerable<KeyValuePair<string, string>> items)
        {
            treeKinds.Clear(); gives.Clear();
            if (trees != null) foreach (var k in trees) if (k != null) treeKinds.Add(k);
            if (items != null) foreach (var kv in items) if (kv.Key != null && kv.Value != null) gives[kv.Key] = kv.Value;
        }
        public static bool IsTrees(string kind) => kind != null && treeKinds.Contains(kind);
        public static string Gives(string kind) => kind != null && gives.TryGetValue(kind, out var i) ? i : null;

        // "Trees", or "Iron ore deposit" from the name of the item it gives.
        public static string Title(bool trees, string itemName)
        {
            if (trees) return "Trees";
            return string.IsNullOrEmpty(itemName) ? "Deposit" : char.ToUpperInvariant(itemName[0]) + itemName.Substring(1) + " deposit";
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
        public static string Mines(bool trees, int mines, int cap)
        {
            if (trees || cap <= 0) return null;
            return "Mines here: " + mines + " of " + cap;
        }

        // Said on the mine's card and while placing one.
        public const string MinesShare = "Several mines can dig one deposit";
    }
}
