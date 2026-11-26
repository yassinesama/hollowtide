#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// need:reinforce (feed-the-towers-fight; his "stone walls and stone steps of towers must appear against fire"): what stands on the monsters' way
    /// to a stronger material. A wall piece takes the next kind of its chain, a tower the step of its ladder that changes its material, paid from what
    /// tonight's towers, the fire's next level and the stone chain leave. The wall piece they come to first goes first, then the towers; what burns
    /// before what does not. Steps that only add damage are need:upgrade's.
    /// </summary>
    public sealed partial class PlanBot
    {
        List<(int id, Vec2 at, string what, bool paid, string why)> Reinforcements()
        {
            var list = new List<(int id, Vec2 at, string what, bool paid, string why, int rank, float near)>();
            var w = sim.World; var open = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live); var tonight = CoverNight(0);
            var held = Ways().SelectMany(x => x.Hold.Count > 0 ? x.Hold.AsEnumerable().Reverse().Take(1) : x.Walk.Take(1)).ToList();
            float Near(Vec2 p) => held.Count == 0 ? Vec2.Dist(p, St.Hearthfire.Pos) : held.Min(q => Vec2.Dist(p, q));
            string Why(int id, Cost? price)
            {
                if (price != null) foreach (int i in price.Items.Distinct()) if (LeftOver(i, tonight) < price.Count(i)) return St.PileByItem[St.ItemIndex(T.Items[i])] < price.Count(i) ? "not_enough_" + T.Items[i] : $"the {T.Items[i]} in the pile is kept for tonight's towers and the fire's next level";
                var c = sim.Check(new UpgradeBuilding(id));
                return c.Ok || c.Reason == Reasons.WalkToBuild ? "" : c.Reason ?? "refused";
            }
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s)) continue;
                var x = w.Walls.items[s]; var mid = (x.From + x.To) * 0.5f; int next = T.Walls[x.Kind].UpgradeTo;
                if (next < 0 || !open.Any(q => Vec2.DistSq(q, mid) < 9)) continue;
                // a gate is made from a wall: it takes the stage of the wall kind of its material
                string stage = T.Walls[next].Name.StartsWith("gate") ? T.Walls.Select(k => k).FirstOrDefault(k => !k.Name.StartsWith("gate") && k.Level == T.Walls[next].Level && k.Material == T.Walls[next].Material && k.RepairItem == T.Walls[next].RepairItem)?.Name ?? T.Walls[next].Name : T.Walls[next].Name;
                if (Barred(stage)) continue;
                string why = Why(x.Id, T.Walls[next].UpgradeCost ?? w.WallCost(next, x.From, x.To, out _));
                list.Add((x.Id, mid, "wall to " + T.Walls[next].Name, why == "", why, T.Walls[x.Kind].Burns ? 0 : 2, Near(mid)));
            }
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s]; var k = T.Buildings[b.Kind];
                if (b.Wrecked || b.Rising || !St.IsTower(b) || k.Tiers == null || !open.Any(q => Vec2.DistSq(q, b.Pos) < 144)) continue;
                int step = w.TierCount(b.Id);
                // 26 Nov (FTT-168): since the upgrade ladders (25 Nov) a tower's first step is plank, still wood; it is the way to its stone step, so
                // it is taken for the stone it leads to (the tower never reached stone while only a step of stone itself was looked at)
                int toward = step; while (toward < k.Tiers.Length && k.Tiers[toward].Material == Materials.Wood) toward++;
                if (toward >= k.Tiers.Length) continue;
                string goal = Materials.Names[k.Tiers[toward].Material];
                if (Barred(goal == "iron" ? "reinforced" : "stone")) continue;   // the stage of the wall of that material
                string why = Why(b.Id, k.Tiers[step].Cost);
                list.Add((b.Id, b.Pos, Words(k.Name) + " to " + (toward == step ? goal : Materials.Names[k.Tiers[step].Material] + " on the way to " + goal), why == "", why, b.Material == Materials.Wood ? 1 : 3, Near(b.Pos)));
            }
            return list.OrderBy(x => x.rank).ThenBy(x => x.near).ThenBy(x => x.id).Select(x => (x.id, x.at, x.what, x.paid, x.why)).ToList();
        }

        /// <summary>What spots:reinforce reads: the steps the left over goods pay now, 0 and the reason when none.</summary>
        int ReinforceRoom()
        {
            var all = Reinforcements(); int n = all.Count(x => x.paid);
            if (n == 0) Blocked("need:reinforce", all.Count == 0 ? "nothing on the road has a stronger material the stage allows" : all[0].why);
            return n;
        }
        /// <summary>need:reinforce when the brain asks: the first piece the left over goods pay, or why not.</summary>
        void ReinforceNeed(string need)
        {
            string why = "nothing on the road has a stronger material the stage allows";
            foreach (var (id, at, what, paid, reason) in Reinforcements())
            {
                if (!paid) { why = reason; continue; }
                var r = sim.Apply(new UpgradeBuilding(id));
                if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                Credit.Touched(id, "reinforce");
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {what} at ({at.x:0.#},{at.y:0.#})"); return;
            }
            Blocked(need, why);
        }

        /// <summary>The share of the road's wall pieces and of its towers that can, which do not burn (need:reinforce's fact).</summary>
        float ReinforcedShare()
        {
            MeasureRoad(); int pieces = roadNow.pieces.Sum(), all = pieces + roadNow.towers;
            return all == 0 ? 1 : (pieces - roadNow.pieces[Materials.Wood] + roadNow.stoneTowers) / (float)all;
        }
    }
}
