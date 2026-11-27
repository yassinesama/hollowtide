#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 26 Nov, rules 131 (belt tiers): the whole belt run of this tile (World.BeltRun: the tiles that hand on to each other; a junction, a
    /// building or a side join ends it) one step up the belt's ladder: to the run's lowest step plus one, the tiles already there or above
    /// left as they are, and so is the part outside the build circle. Paid per tile that steps, at that step's price ("price" on the belt row's
    /// tier). Refusals as UpgradeBuilding on one belt tile (which steps that tile alone): no_target, too far, unknown_kind (no ladder),
    /// top_tier, locked_&lt;level&gt;, busy, not_plain_belt (a bridge or water tile), not_enough_&lt;item&gt;. Cost and Pays say the price.
    /// </summary>
    public record UpgradeBeltRun(int Id) : Command;

    public sealed partial class Sim
    {
        /// <summary>One belt tile (run false) or its whole run (UpgradeBeltRun) one step up the belt's ladder, paid per tile.</summary>
        Result DoUpgradeBelts(int id, bool run, bool apply)
        {
            if (Ids.Kind(id) != Ids.KindBelt || !World.BeltPieces.TryResolve(id, out int first)) return Result.Fail(Reasons.NoTarget);
            var at = World.BeltPieces.items[first].Pos;
            if (!InBuildCircle(at)) return Result.Fail(FarWhy(at));
            var all = new List<int>();
            if (run) World.BeltRun(id, all); else all.Add(id);
            World.AddElevatorPartners(all);   // rules 147: an elevator steps whole
            var inReach = new List<int>();
            int lowest = int.MaxValue;   // FTT-237: the lowest plain tile only; a bridge or water tile (step 0, its own price) never seeds it
            foreach (int t in all)
            {
                if (!World.BeltPieces.TryResolve(t, out int s) || !InBuildCircle(World.BeltPieces.items[s].Pos)) continue;
                inReach.Add(t);
                if (!World.BeltPieces.items[s].Bridge && !World.BeltPieces.items[s].Water) lowest = Math.Min(lowest, World.BeltPieces.items[s].Tier);
            }
            int to = lowest == int.MaxValue ? 1 : lowest + 1;   // no plain tile: BeltStepsTo says not_plain_belt
            var stepping = new List<int>();
            string? why = World.BeltStepsTo(inReach, to, stepping);
            if (why != null) return Result.Fail(why);
            var tier = Content.Tables.Belt.Tiers![to - 1];
            if (tier.UnlockLevel > 0 && !LevelReached(tier.UnlockLevel)) return Result.Fail(Reasons.LockedAt(tier.UnlockLevel));
            float tiles = World.BeltTileWeight(stepping);   // rules 147: an elevator pays countsAsBeltTiles tiles
            string? lack = World.MissingForTiles(tiles, 0, tier.Cost);
            if (lack != null) return new Result(false, lack) { Cost = PriceOf(tier.Cost, tiles), Missing = World.MissingOf(tier.Cost, tiles) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(tier.Cost, tiles), Pays = PaysFor(tier.Cost, tiles) };
            World.PayTiles(tiles, id, at, tier.Cost);
            World.StepBelts(stepping, to);
            return Result.Made(id);
        }
    }
}
