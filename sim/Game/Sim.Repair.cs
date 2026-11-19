using System;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class Sim
    {
        /// <summary>
        /// 18 Nov (Yassine: "seems like I can't repair buildings"): a hurt building mended whole at once, for its kind's repairShare of its build
        /// price times the share of its health it lacks (half the price for one at no health, by default), rounded up per item. The same reach
        /// rule as a wall's repair.
        /// </summary>
        Result DoRepairBuilding(RepairBuilding c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.Id, out int bs)) return Result.Fail(Reasons.NoTarget);
            ref Building b = ref World.Buildings.items[bs];
            var k = Content.Tables.Buildings[b.Kind];
            if (b.Wrecked) return Result.Fail("wrecked");
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            float missing = b.MaxHp - b.Hp;
            if (missing <= 0.01f || b.MaxHp <= 0) return Result.Fail(Reasons.NotDamaged);
            if (World.Rules >= World.RulesWalkToBuild && !InBuildCircle(b.Pos)) return Result.Fail(FarWhy(b.Pos));
            float scale = Math.Max(0f, k.RepairShare) * Math.Min(1f, missing / b.MaxHp);
            var price = k.Cost;
            string lack = World.MissingReason(price, scale);
            if (lack != null) return new Result(false, lack) { Cost = PriceOf(price, scale), Missing = World.MissingOf(price, scale) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(price, scale), Pays = PaysFor(price, scale) };
            World.Pay(price, scale, b.Id, b.Pos);
            b.Hp = b.MaxHp;
            events.Add((int)EventType.BuildingRepaired, b.Id, b.Kind, 0, missing, b.Pos);
            return new Result(true, null, null, b.Id) { Cost = PriceOf(price, scale), Pays = PaysFor(price, scale) };
        }
    }
}
