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
        int LeftOver(int item, Coverage tonight, bool keepForGap = true)
        {
            int at = St.ItemIndex(T.Items[item]); if (at < 0) return 0;
            int left = St.PileByItem[at] - StoneKept(item);   // what the ordered stone chain still has to pay
            if (keepForGap && WidestGap(tonight) is string dk && BestFor(T, tonight, dk, TowerKinds()) is var (kind, n) && kind >= 0) left -= n * T.Buildings[kind].Cost.Count(item);
            var levels = sim.Content.HearthfireLevels;
            if (St.Hearthfire.Level < St.Hearthfire.MaxLevel && levels.Count > 0)
                left -= levels[Math.Max(1, Math.Min(St.Hearthfire.Level, levels.Count)) - 1].ToNext.Where(x => x.item == item).Sum(x => x.count);
            return left;
        }

        /// <summary>The steps standing towers can take, with what each adds a second to tonight's hardest group and whether what is left over pays it; the most damage an item of price first.</summary>
        List<(int id, float adds, bool paid, string why)> Steps() => Priced(true).Select(x => (x.id, x.adds, x.paid, x.why)).ToList();

        /// <summary>
        /// The steps with the damage each adds an item of its price (the price weighed as a tower's, plus the ammo its bigger store takes), the best
        /// first. keepForGap false: the step may spend what tonight's new towers would have taken (the step is the gap's answer then).
        /// </summary>
        List<(int id, float adds, bool paid, string why, float per)> Priced(bool keepForGap)
        {
            var list = new List<(int id, float adds, bool paid, string why, float per)>();
            var tonight = CoverNight(0);
            if (Hardest(tonight) is not var (e, count, known)) return list;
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
                foreach (int i in tier.Cost.Items.Distinct()) if (LeftOver(i, tonight, keepForGap) < tier.Cost.Count(i)) { why = St.PileByItem[St.ItemIndex(T.Items[i])] < tier.Cost.Count(i) ? "not_enough_" + T.Items[i] : $"the {T.Items[i]} in the pile is kept for tonight's towers and the fire's next level"; break; }
                var chk = why == "" ? sim.Check(new UpgradeBuilding(b.Id)) : Result.Success;
                if (why == "" && !chk.Ok && chk.Reason != Reasons.WalkToBuild) why = chk.Reason ?? "refused";
                float store = StoreItems(k) * (tier.StockScale > 0 ? tier.StockScale - 1 : 0);   // the more its store holds, the more ammo it eats
                list.Add((b.Id, adds, why == "", why, adds / Math.Max(1, Price(tier.Cost) + store)));
            }
            return list.OrderByDescending(x => x.per).ThenBy(x => x.id).ToList();
        }

        /// <summary>Tonight's hardest group (the widest gap's, else the most needed), or with no wave known a crowd of ten of the kind that walks.</summary>
        (EnemyKind e, int count, bool known)? Hardest(Coverage tonight)
        {
            var dk = WidestGap(tonight, 0) ?? tonight.ByKind.Where(x => x.Value.need > 0).OrderByDescending(x => x.Value.need - x.Value.have).Select(x => x.Key).FirstOrDefault();
            bool known = dk != null && tonight.Group.ContainsKey(dk); var walker = MainWalker();
            if (!known && walker == null) return null;
            return known ? (T.Enemies[tonight.Group[dk!].enemy], tonight.Group[dk!].count, true) : (walker!, 10, false);
        }

        /// <summary>A price in items, every item but wood at twice its count (as ClosersOf weighs a tower's).</summary>
        float Price(Cost c) { int wood = T.Items.Find("wood"); return c.Items.Distinct().Sum(i => (i == wood ? 1 : 2) * c.Count(i)); }

        /// <summary>The items a tower's store of its counted feed holds when full: the ammo a new tower eats before its first shot.</summary>
        float StoreItems(BuildingKind k) => CountedFeed(T, k) is ShotKind f && f.StoreMax > 0 ? (float)f.StoreMax / Math.Max(1, f.ShotsPerItem) : 0f;

        /// <summary>
        /// FTT-114, upgrade before building (his plan, 26 Nov): a step whose damage an item, its ammo counted, is at least the best new tower's
        /// for this gap (the tower's price plus the ammo its store eats) is taken instead of the tower, paid from the pile less the fire's next
        /// level only. True when a step was taken.
        /// </summary>
        bool StepBeforeTower(string need, int bestKind)
        {
            if (bestKind < 0 || Hardest(CoverNight(0)) is not var (e, count, _)) return false;
            var bk = T.Buildings[bestKind];
            float tower = TowerDps(T, bk, e, count, -1, true) / Math.Max(1, Price(bk.Cost) + StoreItems(bk));
            var steps = Priced(false);
            if (steps.Count > 0 && steps[0].per < tower) Log.Add($"no step for {need}: day {St.Clock.Day} t={St.Clock.Tick / 20}s the best step gives {steps[0].per:0.###} damage a second an item, a new {Words(bk.Name)} {tower:0.###}");
            foreach (var (id, adds, paid, _, per) in steps)
            {
                if (per < tower) break;
                if (!paid) continue;
                if (!sim.Apply(new UpgradeBuilding(id)).Ok) continue;
                St.Buildings.TryResolve(id, out int s); Credit.Touched(id, "upgrade");
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the tower at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) up a step rather than a new {Words(bk.Name)}: {per:0.###} damage a second an item against {tower:0.###}, {adds:0.#} more");
                return true;
            }
            return false;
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
