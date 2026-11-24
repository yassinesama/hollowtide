#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 24 Nov (his "no ratio typed anywhere"): what it takes to make an item at a rate, as a tree of makers, read from the rows at each ask: a
    /// refiner's recipe (in, out, seconds), an extractor's seconds per item, the ground this map has. Numbers only, it lays nothing: where the
    /// makers and their belts go is the layout planner's (feed-the-towers-belts).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>Count makers of one kind giving Item, together up to Rate a minute, fed by Inputs (an extractor: none, its ground holds Item).</summary>
        public sealed class ChainNode
        {
            public int Kind, Count, Item, Recipe = -1;
            /// <summary>What these makers give a minute, all working (at least what was asked).</summary>
            public float Rate;
            public readonly List<ChainNode> Inputs = new List<ChainNode>();
            public IEnumerable<ChainNode> All() => new[] { this }.Concat(Inputs.SelectMany(i => i.All()));
        }

        /// <summary>
        /// The tree that gives this item at this rate a minute, the fewest makers of all ways; null when no row makes it or no ground of this map
        /// holds what it needs. allowed: the kinds that may be built (null: every one not retired).
        /// </summary>
        public static ChainNode? PlanChain(Sim sim, int item, float perMinute, Func<int, bool>? allowed = null) => PlanChain(sim, item, perMinute, allowed, new HashSet<int>());
        static ChainNode? PlanChain(Sim sim, int item, float perMinute, Func<int, bool>? allowed, HashSet<int> making)
        {
            if (item < 0 || perMinute <= 0 || !making.Add(item)) return null;   // a recipe that needs its own good is no way to make it
            var T = sim.Content.Tables; ChainNode? best = null;
            for (int k = 0; k < T.Buildings.Count; k++)
            {
                var row = T.Buildings[k];
                if (row.Retired || (allowed != null && !allowed(k))) continue;
                if (row.Role == BuildingRole.Extractor && GroundGives(sim, row, item) is float each && each > 0)
                {
                    Keep(new ChainNode { Kind = k, Item = item, Count = Times(perMinute, each), Rate = each * Times(perMinute, each) });
                }
                if (row.Role != BuildingRole.Refiner) continue;
                for (int r = 0; r < row.Recipes.Length; r++)
                {
                    var rec = row.Recipes[r]; int o = Array.IndexOf(rec.Out, item);
                    if (o < 0 || rec.UnitKind >= 0) continue;
                    float gives = 60f * sim.World.RefinerSpeedScale / Math.Max(0.1f, rec.Seconds) * rec.OutCount[o];
                    var n = new ChainNode { Kind = k, Item = item, Recipe = r, Count = Times(perMinute, gives), Rate = gives * Times(perMinute, gives) };
                    bool all = true;
                    // the inputs feed what is asked, not what the makers could give at most
                    for (int i = 0; i < rec.In.Length && all; i++)
                    {
                        var child = PlanChain(sim, rec.In[i], perMinute / rec.OutCount[o] * rec.InCount[i], allowed, making);
                        if (child == null) all = false; else n.Inputs.Add(child);
                    }
                    if (all) Keep(n);
                }
            }
            making.Remove(item);
            return best;
            void Keep(ChainNode n) { if (best == null || n.All().Sum(x => x.Count) < best.All().Sum(x => x.Count)) best = n; }
        }
        static int Times(float asked, float each) => Math.Max(1, (int)Math.Ceiling(asked / Math.Max(0.001f, each) - 0.0001f));

        /// <summary>
        /// What one such extractor gives of the item a minute on the ground of this map it can work, the mean over that ground (its purity and own
        /// seconds, the rules' own sum in World.Belts); 0 when no ground holds it.
        /// </summary>
        static float GroundGives(Sim sim, BuildingKind row, int item)
        {
            var st = sim.State; float sum = 0; int n = 0;
            for (int i = 0; i < st.Nodes.High; i++)
            {
                if (!st.Nodes.IsAlive(i)) continue;
                var g = st.Nodes.Items[i];
                if (g.Item != item || !row.Works(g.Kind)) continue;
                sum += 60f * (row.FewNodes > 0 ? 1f : sim.World.ExtractSpeedScale) * g.Purity / Math.Max(0.01f, g.SecondsPerItem > 0 ? g.SecondsPerItem : row.SecondsPerItem); n++;
            }
            return n == 0 ? 0 : sum / n;
        }
    }
}
