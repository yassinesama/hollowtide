#nullable enable
using System;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class Sim
    {
        /// <summary>
        /// 18 Nov (Yassine: "seems like I can't repair buildings"): a hurt building mended whole at once, for the share of its health it lacks
        /// times what it cost in all (rules 93, his tower card review: World.Worth, its price where it stands and every step of its ladder it
        /// took; before rules 93, its kind's repairShare of its build price), rounded up per item. A building at full life is refused
        /// not_damaged. The same reach rule as a wall's repair.
        /// </summary>
        Result DoRepairBuilding(RepairBuilding c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.Id, out int bs)) return Result.Fail(Reasons.NoTarget);
            ref Building b = ref World.Buildings.items[bs];
            var k = Content.Tables.Buildings[b.Kind];
            if (b.Wrecked) return Result.Fail("wrecked");
            if (c.Id == hearthfireId && World.Rules >= World.RulesFireNoMend) return Result.Fail(Reasons.FireNoMend);   // rules 105: the fire's wounds are for good
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            float missing = b.MaxHp - b.Hp;
            if (missing <= 0.01f || b.MaxHp <= 0) return Result.Fail(Reasons.NotDamaged);
            if (World.Rules >= World.RulesWalkToBuild && !InBuildCircle(b.Pos)) return Result.Fail(FarWhy(b.Pos));
            float share = Math.Min(1f, missing / b.MaxHp);
            bool worth = World.Rules >= World.RulesRepairWorth;
            var price = worth ? World.Worth(b) : k.Cost;
            float scale = worth ? share : Math.Max(0f, k.RepairShare) * share;
            string? lack = World.MissingReason(price, scale);
            if (lack != null) return new Result(false, lack) { Cost = PriceOf(price, scale), Missing = World.MissingOf(price, scale) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(price, scale), Pays = PaysFor(price, scale) };
            World.Pay(price, scale, b.Id, b.Pos);
            World.Mend(b.Id, missing);   // rules 101: whole at once by day, slowly at night
            events.Add((int)EventType.BuildingRepaired, b.Id, b.Kind, 0, missing, b.Pos);
            return new Result(true, null, null, b.Id) { Cost = PriceOf(price, scale), Pays = PaysFor(price, scale) };
        }
    }
}
