#nullable enable
namespace Hollowtide.Core
{
    // 20 Nov (his tower card review, board hollowtide/tower-card): what a building cost in all, the base of its repair price.
    public sealed partial class World
    {
        /// <summary>
        /// What this building cost in all: its price where it stands (PriceAt, the slope extra included over a ramp) and every step of its
        /// ladder it took (TierCount of its kind's Tiers, in order). A repair from rules 93 costs the share of life it lacks times this; taking
        /// it down from rules 94 gives this back (half for a ruin).
        /// </summary>
        public Cost Worth(in Building b)
        {
            var worth = PriceAt(b.Kind, b.Pos);
            var tiers = Tables.Buildings[b.Kind].Tiers;
            int taken = TierCount(b.Id);
            for (int i = 0; tiers != null && i < taken && i < tiers.Length; i++)
                if (tiers[i].Cost != null) worth = Cost.Sum(worth, tiers[i].Cost);
            return worth;
        }
    }
}
