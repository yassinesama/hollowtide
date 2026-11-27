#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>27 Nov, FTT-307 (his answer FTT-305: "we can select how many of what we want"): how many of one garrison unit a barracks keeps, 0 to its most.</summary>
    public record SetGarrisonWanted(int BarracksId, string Unit, int Count) : Command;

    public static partial class Reasons
    {
        /// <summary>A wanted count below 0 or above the most its garrison keeps of that unit.</summary>
        public const string OutsideGarrison = "outside_garrison";
        /// <summary>27 Nov, FTT-323: an order to a garrison soldier, who takes none (it fights on its own around its barracks).</summary>
        public const string Soldier = "garrison_soldier";
    }

    public sealed partial class Sim
    {
        Result DoSetGarrisonWanted(SetGarrisonWanted c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.BarracksId, out int bs)) return Result.Fail(Reasons.NoTarget);
            var k = Content.Tables.Buildings[World.Buildings.items[bs].Kind];
            int unit = Content.Tables.FindUnit(c.Unit), entry = -1;
            if (k.Garrison) for (int r = 0; r < k.Recipes.Length; r++) if (k.Recipes[r].UnitKind == unit) entry = r;
            if (entry < 0) return Result.Fail(Reasons.NoTarget);
            if (c.Count < 0 || c.Count > k.Recipes[entry].Max) return Result.Fail(Reasons.OutsideGarrison);
            if (apply) World.SetGarrisonWanted(c.BarracksId, entry, c.Count);
            return Result.Success;
        }
    }
}
