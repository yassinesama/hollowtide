#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// need:upgrade (feed-the-towers-fight): a standing tower up a step of its ladder. The step that adds the most damage an item of its price to
    /// tonight's hardest group goes first, by the coverage's own arithmetic, and it is paid only from what is left over: what the towers that close
    /// tonight's gap and the fire's next level ask stays in the pile (24 Nov: steps spent the planks the volleys need, and a night 3 was lost).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>What the pile holds of an item above the towers that close tonight's gap (the best by price, as many as it takes) and the fire's next level.</summary>
        int LeftOver(int item, Coverage tonight)
        {
            int at = St.ItemIndex(T.Items[item]); if (at < 0) return 0;
            int left = St.PileByItem[at] - StoneKept(item);   // what the ordered stone chain still has to pay
            if (WidestGap(tonight) is string dk && BestFor(T, tonight, dk, TowerKinds()) is var (kind, n) && kind >= 0) left -= n * T.Buildings[kind].Cost.Count(item);
            var levels = sim.Content.HearthfireLevels;
            if (St.Hearthfire.Level < St.Hearthfire.MaxLevel && levels.Count > 0)
                left -= levels[Math.Max(1, Math.Min(St.Hearthfire.Level, levels.Count)) - 1].ToNext.Where(x => x.item == item).Sum(x => x.count);
            return left;
        }

        /// <summary>The steps standing towers can take, with what each adds a second to tonight's hardest group and whether what is left over pays it; the most damage an item of price first.</summary>
        List<(int id, float adds, bool paid, string why)> Steps()
        {
            var list = new List<(int id, float adds, bool paid, string why, float per)>();
            var tonight = CoverNight(0);
            var dk = WidestGap(tonight, 0) ?? tonight.ByKind.Where(x => x.Value.need > 0).OrderByDescending(x => x.Value.need - x.Value.have).Select(x => x.Key).FirstOrDefault();
            // no wave known: a crowd of the kind that walks, shot the whole time
            bool known = dk != null && tonight.Group.ContainsKey(dk); var walker = MainWalker();
            if (!known && walker == null) return new List<(int, float, bool, string)>();
            var e = known ? T.Enemies[tonight.Group[dk!].enemy] : walker!; int count = known ? tonight.Group[dk!].count : 10;
            foreach (var (b, able) in Shooting(NightFloor))
            {
                var k = T.Buildings[b.Kind]; int step = sim.World.TierCount(b.Id);
                if (k.Tiers == null || step >= k.Tiers.Length) continue;
                var tier = k.Tiers[step];
                // a step to a stronger material that adds damage is a step like any other (design, 24 Nov: 300 to 640 blocks stood unspent at nightfalls 7 to 9
                // while the night asked more), where the stage allows the wall of that material; what stands on the road stays need:reinforce's too
                if (tier.Material != 0 && Barred(Materials.Names[tier.Material] == "iron" ? "reinforced" : "stone")) continue;
                float adds = TowerDps(T, k, e, count, FeedNow(b)) * (tier.DamageScale * tier.RateScale - StepScale(b)) * able * (known ? ShotShare(b, e, NightFloor) : 1);
                if (adds <= 0.01f) continue;
                string why = "";
                foreach (int i in tier.Cost.Items.Distinct()) if (LeftOver(i, tonight) < tier.Cost.Count(i)) { why = St.PileByItem[St.ItemIndex(T.Items[i])] < tier.Cost.Count(i) ? "not_enough_" + T.Items[i] : $"the {T.Items[i]} in the pile is kept for tonight's towers and the fire's next level"; break; }
                var chk = why == "" ? sim.Check(new UpgradeBuilding(b.Id)) : Result.Success;
                if (why == "" && !chk.Ok && chk.Reason != Reasons.WalkToBuild) why = chk.Reason ?? "refused";
                list.Add((b.Id, adds, why == "", why, adds / Math.Max(1, tier.Cost.Items.Distinct().Sum(i => tier.Cost.Count(i)))));
            }
            return list.OrderByDescending(x => x.per).ThenBy(x => x.id).Select(x => (x.id, x.adds, x.paid, x.why)).ToList();
        }

        /// <summary>The damage a second the next step would add (the first the pile pays from what is left over), 0: none.</summary>
        float NextStepAdds() => Steps().Where(x => x.paid).Select(x => x.adds).FirstOrDefault();

        /// <summary>What spots:upgrade reads: steps the left over goods pay now, 0 and the reason when none.</summary>
        int UpgradeRoom()
        {
            var steps = Steps(); int n = steps.Count(x => x.paid);
            if (n == 0) Blocked("need:upgrade", steps.Count == 0 ? "no tower that shoots tonight's monsters has a step left" : steps[0].why);
            return n;
        }
        /// <summary>need:upgrade when the brain asks: the paid step that adds the most damage an item, or why not.</summary>
        void UpgradeNeed()
        {
            string why = "no tower that shoots tonight's monsters has a step left";
            foreach (var (id, adds, paid, reason) in Steps())
            {
                if (!paid) { why = reason; continue; }
                var r = sim.Apply(new UpgradeBuilding(id));
                if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                St.Buildings.TryResolve(id, out int s); Credit.Touched(id, "upgrade");
                Did("upgrade", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the tower at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) up a step, {adds:0.#} damage a second more"); return;
            }
            Blocked("need:upgrade", why);
        }
    }
}
