using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The ember tree with no Unity in it, so a plain dotnet test can check it (make ui-check).
    // Twelve technologies in three columns (DESIGN.md "The ember tree", 8 Nov). One ember a core
    // level from level 2; an ember buys one technology; each column opens top to bottom.
    public class TechRow
    {
        public string id, column, name, line, effect;
        public int tier;          // 1 is the top of its column
        public float amount;
        // The four branch tree (18 Nov, content tech.json): its branch, price in embers, the ids it needs first, the fork it
        // belongs to and its side there (buying one side locks the others), and the tower family it boosts when it has one.
        public string branch, fork, side, family;
        public string requiresSideOf;   // a finisher: needs every boost of whichever side of this fork was picked (content, 18 Nov)
        public int cost = 1;
        public List<string> requires = new List<string>();
        public TechRow() { }
        public TechRow(string id, string column, int tier, string name, string line) { this.id = id; this.column = column; this.tier = tier; this.name = name; this.line = line; }
    }

    // How a node looks: bought (gold), buyable (lit), no ember to pay (grey), or the one above it
    // in its column is not bought yet (grey).
    public enum TechLook { Bought, Buyable, NoEmber, Locked }

    public static class TechPlan
    {
        public static readonly string[] Columns = { "Towers", "Hero", "Works" };

        // The twelve as DESIGN.md has them, until the bridge reads content/tech.json.
        public static List<TechRow> Defaults() => new List<TechRow>
        {
            new TechRow("sharp_arrows", "Towers", 1, "Sharp arrows", "Arrows and bolts hit 25 percent harder."),
            new TechRow("long_sight", "Towers", 2, "Long sight", "Every tower sees 2 m further."),
            new TechRow("fast_cranks", "Towers", 3, "Fast cranks", "Every tower reloads 20 percent faster."),
            new TechRow("twin_bolts", "Towers", 4, "Twin bolts", "The ballista mast fires two bolts a shot."),
            new TechRow("big_pack", "Hero", 1, "Big pack", "The hero carries 15 instead of 10."),
            new TechRow("quick_boots", "Hero", 2, "Quick boots", "The hero walks 25 percent faster."),
            new TechRow("hunters_bow", "Hero", 3, "Hunter's bow", "The hero's bow hits twice as hard."),
            new TechRow("second_wind", "Hero", 4, "Second wind", "The hero comes back from death twice as fast."),
            new TechRow("sharp_saws", "Works", 1, "Sharp saws", "Refiners work 20 percent faster."),
            new TechRow("deep_picks", "Works", 2, "Deep picks", "Mines dig 25 percent faster."),
            new TechRow("green_shoots", "Works", 3, "Green shoots", "Trees grow back twice as fast."),
            new TechRow("quick_belts", "Works", 4, "Quick belts", "Belts run 25 percent faster."),
        };

        // What the bought technologies add for one effect (content's "effect" and "amount", e.g. towerRangeAdd 2),
        // so a tower's range ring after Long sight is the range it really has (12 Nov sweep).
        public static float Added(IList<TechRow> all, IList<string> researched, string effect)
        {
            float sum = 0f;
            if (all == null || researched == null) return 0f;
            foreach (var t in all) if (t.effect == effect && researched.Contains(t.id)) sum += t.amount;
            return sum;
        }

        // content/tech.json writes "towers", the page heads "Towers": the same column.
        public static bool SameColumn(string a, string b) => string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);

        // One column, top first.
        public static List<TechRow> Column(IList<TechRow> all, string column)
        {
            var list = new List<TechRow>();
            foreach (var t in all) if (SameColumn(t.column, column)) list.Add(t);
            list.Sort((a, b) => a.tier.CompareTo(b.tier));
            return list;
        }

        // The one right above it in its column, null at the top.
        public static TechRow Above(IList<TechRow> all, TechRow t)
        {
            TechRow best = null;
            foreach (var o in all)
                if (SameColumn(o.column, t.column) && o.tier < t.tier && (best == null || o.tier > best.tier)) best = o;
            return best;
        }

        public static TechLook Look(TechRow t, IList<TechRow> all, ICollection<string> bought, int embers)
        {
            if (bought != null && bought.Contains(t.id)) return TechLook.Bought;
            var above = Above(all, t);
            if (above != null && (bought == null || !bought.Contains(above.id))) return TechLook.Locked;
            return embers > 0 ? TechLook.Buyable : TechLook.NoEmber;
        }

        // The small word on the node: "Learnt", "1 ember", "After Sharp arrows", "Level up the core".
        public static string Status(TechLook look, TechRow above) =>
            look == TechLook.Bought ? "Learnt"
            : look == TechLook.Buyable ? "1 ember"
            : look == TechLook.Locked ? "After " + (above != null ? above.name : "the one above")
            : "Level up the Hearthfire";

        // Embers a core level gives in all, one a level from level 2.
        public static int EmbersEarned(int coreLevel) => coreLevel >= 2 ? coreLevel - 1 : 0;

        // "2 embers to spend", "No ember to spend".
        public static string EmberWords(int embers) => embers <= 0 ? "No ember to spend" : embers == 1 ? "1 ember to spend" : embers + " embers to spend";
    }
}
