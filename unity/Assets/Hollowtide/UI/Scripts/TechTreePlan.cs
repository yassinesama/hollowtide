using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The ember tree as four branches (18 Nov, docs/tech-tree.md): Hero green, Towers blue, Economy yellow, Fortress red. A branch
    // opens with a root, then forks; buying one side of a fork locks the other sides for this game, and what needs a locked node
    // is locked too. Every row, cost, requirement and fork comes from content/tech.json; the state (bought, embers) from the sim.
    // No Unity in here (make ui-check).
    public enum TreeLook { Bought, Buyable, NoEmber, NeedsFirst, LockedByChoice, ComingSoon }

    public struct TreeSpot { public TechRow row; public int depth; public float x; }

    public static class TechTreePlan
    {
        public static readonly string[] Branches = { "hero", "towers", "economy", "fortress" };
        public static readonly string[] Titles = { "Hero", "Towers", "Economy", "Fortress" };
        public const string LockedWords = "locked by your choice";

        public static int BranchIndex(string branch)
        {
            for (int i = 0; i < Branches.Length; i++) if (string.Equals(Branches[i], branch, System.StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        // The row's branch; before content's tree lands, its old column (works is the economy).
        public static string BranchOf(TechRow t) =>
            !string.IsNullOrEmpty(t.branch) ? t.branch : string.Equals(t.column, "works", System.StringComparison.OrdinalIgnoreCase) ? "economy" : (t.column ?? "").ToLowerInvariant();

        static TechRow Find(IList<TechRow> all, string id) { foreach (var t in all) if (t.id == id) return t; return null; }

        // Locked: another side of its fork was bought, or something it needs is locked.
        public static bool Locked(TechRow t, IList<TechRow> all, ICollection<string> bought, int guard = 0)
        {
            if (t == null || guard > 32 || bought.Contains(t.id)) return false;
            if (!string.IsNullOrEmpty(t.fork))
                foreach (var o in all)
                    if (o.fork == t.fork && o.side != t.side && bought.Contains(o.id)) return true;
            foreach (var r in t.requires) if (Locked(Find(all, r), all, bought, guard + 1)) return true;
            return false;
        }

        // Some side of the fork has every one of its boosts bought.
        public static bool SideDone(IList<TechRow> all, string fork, ICollection<string> bought)
        {
            var sides = new Dictionary<string, bool>();
            foreach (var o in all)
                if (o.fork == fork) sides[o.side ?? ""] = (!sides.TryGetValue(o.side ?? "", out bool ok) || ok) && bought.Contains(o.id);
            foreach (var kv in sides) if (kv.Value) return true;
            return false;
        }

        // live: the effect names the game applies today (sim's list); null means all. Others are "coming soon" and not buyable.
        public static TreeLook Look(TechRow t, IList<TechRow> all, ICollection<string> bought, int embers, ICollection<string> live = null)
        {
            if (bought.Contains(t.id)) return TreeLook.Bought;
            if (live != null && !string.IsNullOrEmpty(t.effect) && !live.Contains(t.effect)) return TreeLook.ComingSoon;
            if (Locked(t, all, bought)) return TreeLook.LockedByChoice;
            foreach (var r in t.requires) if (!bought.Contains(r)) return TreeLook.NeedsFirst;
            if (!string.IsNullOrEmpty(t.requiresSideOf) && !SideDone(all, t.requiresSideOf, bought)) return TreeLook.NeedsFirst;
            return embers >= t.cost ? TreeLook.Buyable : TreeLook.NoEmber;
        }

        public static string Status(TreeLook look, int cost) =>
            look == TreeLook.Bought ? "Learnt" : look == TreeLook.ComingSoon ? "coming soon" : look == TreeLook.LockedByChoice ? LockedWords : look == TreeLook.NeedsFirst ? "Needs the one above"
            : (cost == 1 ? "1 ember" : cost + " embers") + (look == TreeLook.NoEmber ? ", not enough" : "");

        // One branch laid out top to bottom: depth from its longest chain of requirements, x in node widths from the middle.
        // A fork's sides sit side by side under it; a node with no fork sits under the middle of what it needs.
        public static List<TreeSpot> Layout(IList<TechRow> all, string branch)
        {
            var rows = new List<TechRow>();
            foreach (var t in all) if (string.Equals(BranchOf(t), branch, System.StringComparison.OrdinalIgnoreCase)) rows.Add(t);
            var depth = new Dictionary<string, int>();
            int Depth(TechRow t, int guard)
            {
                if (depth.TryGetValue(t.id, out int d)) return d;
                d = 0;
                if (guard < 32) foreach (var r in t.requires) { var p = Find(rows, r); if (p != null) d = System.Math.Max(d, Depth(p, guard + 1) + 1); }
                if (guard < 32 && !string.IsNullOrEmpty(t.requiresSideOf)) foreach (var o in rows) if (o.fork == t.requiresSideOf) d = System.Math.Max(d, Depth(o, guard + 1) + 1);
                depth[t.id] = d;
                return d;
            }
            var x = new Dictionary<string, float>();
            var spots = new List<TreeSpot>();
            var ordered = new List<TechRow>(rows);
            ordered.Sort((a, b) => Depth(a, 0).CompareTo(Depth(b, 0)));
            foreach (var t in ordered)
            {
                float at;
                if (!string.IsNullOrEmpty(t.fork))
                {
                    var sides = new List<string>();
                    foreach (var o in rows) if (o.fork == t.fork && !sides.Contains(o.side)) sides.Add(o.side);
                    at = sides.IndexOf(t.side) - (sides.Count - 1) / 2f;
                }
                else
                {
                    float sum = 0; int n = 0;
                    foreach (var r in t.requires) if (x.TryGetValue(r, out float px)) { sum += px; n++; }
                    at = n > 0 ? sum / n : 0f;
                }
                x[t.id] = at;
                spots.Add(new TreeSpot { row = t, depth = Depth(t, 0), x = at });
            }
            return spots;
        }
    }
}
