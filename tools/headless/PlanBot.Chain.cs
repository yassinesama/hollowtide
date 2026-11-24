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
        /// <summary>The makers need:stone has ordered and not yet paid for (none until the layout planner's LayChain exists).</summary>
        readonly List<int> chainOrdered = new List<int>();
        /// <summary>What the ordered makers of the stone chain still have to pay of this item: nothing else may spend it (fight's LeftOver asks).</summary>
        public int StoneKept(int item) => chainOrdered.Sum(k => T.Buildings[k].Cost.Count(item));

        static void StoneNames(List<(string, string)> names)
        {
            names.Add(("stone:blocks:rate", "blocks a minute the standing masons give, held to what the standing mines bring"));
            names.Add(("stone:blocks:seconds", "seconds until the pile holds the blocks the fire's next level asks, at that rate (0: it holds them or asks none, 999: never)"));
            names.Add(("stone:mines:spots", "quarries in reach of the camps' ground, out of the archers' reach, that could take a mine now (the fire's level counts)"));
        }
        int stoneTick0 = -1; float stoneRate, stoneSeconds, stoneSpots;
        void MeasureStone(List<(string, string, float)> facts)
        {
            if (stoneTick0 < 0 || sim.TickCount - stoneTick0 >= 10 * SimTime.TicksPerSecond)
            {
                stoneTick0 = sim.TickCount;
                int block = T.Items.Find("block"), stone = T.Items.Find("stone");
                stoneRate = Math.Min(ChainGives(block), BlocksFrom(ChainGives(stone), block, stone));
                int lacks = 0; var missing = sim.Check(new GrowHearthfire()).Missing;
                if (missing != null && block >= 0) missing.TryGetValue(T.Items[block], out lacks);
                stoneSeconds = lacks <= 0 ? 0 : stoneRate <= 0 ? 999 : Math.Min(999, 60f * lacks / stoneRate);
                stoneSpots = MineSpots(stone);
            }
            facts.Add(("stone:blocks:rate", "", stoneRate)); facts.Add(("stone:blocks:seconds", "", stoneSeconds)); facts.Add(("stone:mines:spots", "", stoneSpots));
        }
        /// <summary>What the standing makers of an item could give of it a minute, all fed.</summary>
        float ChainGives(int item)
        {
            float sum = 0;
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (item < 0 || !St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s]; var k = T.Buildings[b.Kind];
                if (b.Wrecked || b.Rising || b.Paused) continue;
                if (k.Role == BuildingRole.Extractor && b.NodeSlot >= 0 && St.Nodes.IsAlive(b.NodeSlot) && St.Nodes.Items[b.NodeSlot].Item == item)
                {
                    var g = St.Nodes.Items[b.NodeSlot];
                    sum += 60f * (k.FewNodes > 0 ? 1f : sim.World.ExtractSpeedScale) * g.Purity / Math.Max(0.01f, g.SecondsPerItem > 0 ? g.SecondsPerItem : k.SecondsPerItem);
                }
                if (k.Role == BuildingRole.Refiner)
                    foreach (var r in k.Recipes) { int o = Array.IndexOf(r.Out, item); if (o >= 0) { sum += 60f * sim.World.RefinerSpeedScale / Math.Max(0.1f, r.Seconds) * r.OutCount[o]; break; } }
            }
            return sum;
        }
        /// <summary>The blocks that much stone a minute becomes, by the row that makes blocks of it (0 when none does).</summary>
        float BlocksFrom(float stoneRate, int block, int stone)
        {
            if (block < 0 || stone < 0) return 0;
            foreach (int k in Enumerable.Range(0, T.Buildings.Count).Where(i => !T.Buildings[i].Retired && T.Buildings[i].Role == BuildingRole.Refiner))
                foreach (var r in T.Buildings[k].Recipes)
                {
                    int o = Array.IndexOf(r.Out, block), i = Array.IndexOf(r.In, stone);
                    if (o >= 0 && i >= 0) return stoneRate / Math.Max(1, r.InCount[i]) * r.OutCount[o];
                }
            return 0;
        }
        /// <summary>Grounds of the item that a mine row could stand on now, on a safe cell, with the fire's level.</summary>
        int MineSpots(int item)
        {
            int n = 0; var safe = SafeGrid();
            for (int i = 0; item >= 0 && i < St.Nodes.High; i++)
            {
                if (!St.Nodes.IsAlive(i) || St.Nodes.Items[i].Item != item) continue;
                var p = St.Nodes.Items[i].Pos;
                if (!safe.Contains(((int)Math.Round(p.x), (int)Math.Round(p.y)))) continue;
                foreach (int k in Enumerable.Range(0, T.Buildings.Count))
                {
                    var row = T.Buildings[k];
                    if (row.Retired || row.Role != BuildingRole.Extractor || Barred(row.Name) || !row.Works(St.Nodes.Items[i].Kind)) continue;
                    var c = sim.Check(new PlaceBuilding(row.Name, p, 0));
                    if (c.Ok || c.Reason == Reasons.WalkToBuild || (c.Reason ?? "").StartsWith("not_enough")) { n++; break; }
                }
            }
            return n;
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
