#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his "supply takes time to arrive ... I don't want it to be stuck or build lumber jack non stop"; the concept learner's
    /// Scorer reads these): plain measured numbers about the game now, no "met or not" flag, read only. Supply counts what makers give a
    /// minute; projected counts what is ordered as there (makers and towers still rising). Each fact has a name the learner reads by.
    /// </summary>
    public sealed partial class PlanBot
    {
        public IReadOnlyList<(string Name, string What, float Value)> Facts()
        {
            var facts = new List<(string, string, float)>();
            var w = sim.World;
            // per item: what makers give a minute (built, and built plus rising) against what the towers use while they shoot
            var give = new Dictionary<int, float>(); var giveAll = new Dictionary<int, float>();
            var use = new Dictionary<int, float>(); var useAll = new Dictionary<int, float>();
            float landSeconds = 0;
            int ready = 0, fighting = 0, towers = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s]; var k = T.Buildings[b.Kind];
                if (b.Wrecked) continue;
                if (k.Role == BuildingRole.Extractor)
                {
                    int item = b.NodeSlot >= 0 && St.Nodes.IsAlive(b.NodeSlot) ? St.Nodes.Items[b.NodeSlot].Item : ItemOfExtractor(k);
                    if (item < 0) continue;
                    float g = GivesPerMinute(k);
                    giveAll[item] = giveAll.GetValueOrDefault(item) + g;
                    if (!b.Rising) give[item] = give.GetValueOrDefault(item) + g; else landSeconds = Math.Max(landSeconds, k.BuildSeconds);
                }
                else if (k.Role == BuildingRole.Refiner && k.Recipes.Length > 0)
                {
                    var r = k.Recipes[0];
                    for (int o = 0; o < r.Out.Length; o++)
                    {
                        float g = 60f * r.OutCount[o] / Math.Max(0.1f, r.Seconds);
                        giveAll[r.Out[o]] = giveAll.GetValueOrDefault(r.Out[o]) + g;
                        if (!b.Rising) give[r.Out[o]] = give.GetValueOrDefault(r.Out[o]) + g;
                    }
                }
                else if (k.Role == BuildingRole.Tower)
                {
                    int item = FeedItem(k);
                    float u = UsesPerMinute(T, k);
                    if (item >= 0) { useAll[item] = useAll.GetValueOrDefault(item) + u; if (!b.Rising) use[item] = use.GetValueOrDefault(item) + u; else landSeconds = Math.Max(landSeconds, k.BuildSeconds); }
                    if (b.Rising) continue;
                    towers++;
                    bool holds = b.Shots != null && b.Shots.Sum() > 0;
                    if (holds) ready++;
                    if (holds && b.TargetId != 0) fighting++;
                }
            }
            foreach (int item in give.Keys.Concat(giveAll.Keys).Concat(use.Keys).Concat(useAll.Keys).Distinct().OrderBy(i => i))
            {
                string name = T.Items[item];
                float g = give.GetValueOrDefault(item), u = use.GetValueOrDefault(item), ga = giveAll.GetValueOrDefault(item), ua = useAll.GetValueOrDefault(item);
                facts.Add(("supply:" + name, $"what makers give a minute over what towers use while shooting ({g:0} of {u:0})", Ratio(g, u)));
                facts.Add(("projected:" + name, $"the same once everything ordered stands ({ga:0} of {ua:0})", Ratio(ga, ua)));
                facts.Add(("lands:" + name, "minutes until what is ordered stands (its build time, at most)", landSeconds / 60f));
                int pile = item < St.PileByItem.Length ? St.PileByItem[item] : 0;
                facts.Add(("covers:" + name, $"minutes the pile ({pile}) covers what towers use beyond what makers give (99: no gap)", u > g ? Math.Min(99f, pile / (u - g)) : 99f));
            }
            float dusk = St.Clock.Phase == Phase.Day ? St.Clock.SecondsLeftInPhase / 60f : 0;
            facts.Add(("dusk", "minutes to the next dusk (0 at dusk and night)", dusk));
            facts.Add(("towers:ready", "towers holding shots", ready));
            facts.Add(("towers:fighting", "towers holding shots with a target now", fighting));
            facts.Add(("towers", "towers standing", towers));
            var lines = LinesOf(sim);
            facts.Add(("lines", "supply lines standing", lines.Count));
            if (lines.Count > 0)
            {
                var bal = lines.Select(l => Ratio(l.Given, l.Used)).ToList();
                facts.Add(("line:balance:worst", "the lowest of makers give over towers use, over the lines", bal.Min()));
                facts.Add(("line:balance:mean", "the mean of the same", bal.Average()));
                var full = lines.Select(l => l.Towers.Count == 0 ? 0f : l.Towers.Count(t => Full(t)) / (float)l.Towers.Count).ToList();
                facts.Add(("line:full:worst", "the highest share of a line's towers with a full store of shots", full.Max()));
                facts.Add(("line:full:mean", "the mean of the same", full.Average()));
                var stuck = lines.Select(l => l.Makers.Count == 0 ? 0f : l.Makers.Count(m => w.Buildings.TryResolve(m, out int x) && w.Buildings.items[x].Stall == StallReason.OutputFull) / (float)l.Makers.Count).ToList();
                facts.Add(("line:stuck:worst", "the highest share of a line's makers idle with their output full", stuck.Max()));
                facts.Add(("line:stuck:mean", "the mean of the same", stuck.Average()));
            }
            // need of line:maker: the worst line's makers (built and rising) against its towers' use
            facts.Add(("need:line:maker", "the worst line's makers give over its towers use (1 or more: met)", lines.Count == 0 ? 1f : lines.Min(l => Ratio(l.Given, l.Used))));
            foreach (var kv in actedDay) facts.Add(("acted:" + kv.Key, "1 when it acted today", kv.Value == St.Clock.Day ? 1f : 0f));
            return facts;
        }

        static float Ratio(float a, float b) => b <= 0 ? (a > 0 ? 9.99f : 1f) : Math.Min(9.99f, a / b);

        /// <summary>A tower's wood feed item when it has one, else its first feed.</summary>
        int FeedItem(BuildingKind k)
        {
            if (k.FeedByItem == null) return -1;
            int wood = T.Items.Find("wood");
            if (wood >= 0 && wood < k.FeedByItem.Length && k.FeedByItem[wood] != null) return wood;
            for (int i = 0; i < k.FeedByItem.Length; i++) if (k.FeedByItem[i] != null) return i;
            return -1;
        }
        /// <summary>A rising extractor has no node yet: a lumber camp gives wood, anything else counts once it stands.</summary>
        int ItemOfExtractor(BuildingKind k) => k.Name == "lumber_camp" ? T.Items.Find("wood") : -1;
        bool Full(int towerId)
        {
            if (!sim.World.Buildings.TryResolve(towerId, out int s)) return false;
            var b = sim.World.Buildings.items[s]; var k = T.Buildings[b.Kind];
            int item = FeedItem(k);
            if (item < 0 || b.Shots == null || item >= b.Shots.Length) return false;
            int max = k.FeedByItem[item].StoreMax > 0 ? k.FeedByItem[item].StoreMax : k.HopperMax * Math.Max(1, k.FeedByItem[item].ShotsPerItem);
            return b.Shots[item] + k.FeedByItem[item].ShotsPerItem > max;
        }
    }
}
