#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 26 Nov (FTT-251, his game showed a belt card with no Upgrade): one reader of a ladder for the screens. A building's steps come from its
    /// kind; the belt's row has no building kind (its ladder lives in the shared BeltSpec), so Catalog adds those steps through the same reader.
    /// </summary>
    public sealed partial class BuildingRow
    {
        /// <summary>The steps of a ladder (null none), each with its price.</summary>
        internal void AddSteps(Catalog c, TowerTier[]? tiers)
        {
            if (tiers == null) return;
            foreach (var tier in tiers) Steps.Add(new StepRow { Tier = tier, Price = c.Price(tier.Cost) });
        }
    }
}
