#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// 25 Nov, rules 119 (his words, last entry of docs/DESIGN.md: an upgrade step holds more ammunition): how many shots of one ammunition a
    /// tower holds. A store feed (storeMax) holds its storeMax times its current step's StockScale, each step against the plain tower (never
    /// the steps multiplied together), rounded down; a step with no scale, or a game before rules 119, keeps the plain store. A hopper feed
    /// holds hopperMax items. Every reader of a tower's store asks here: the belt that offers an item, the full test, the light, the card.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The shots of this item this tower holds when full.</summary>
        public int StoreOf(in Building b, BuildingKind k, int item)
        {
            var f = k.FeedByItem[item];
            if (f.StoreMax <= 0) return k.HopperMax * f.ShotsPerItem;
            return Rules >= RulesTierStock ? ScaledStore(f.StoreMax, TierOf(b, k)) : f.StoreMax;
        }

        /// <summary>A plain store under a step: times its StockScale, rounded down (the content reader checks the same number).</summary>
        public static int ScaledStore(int storeMax, TowerTier? tier) =>
            tier == null || tier.StockScale <= 0 ? storeMax : (int)(storeMax * tier.StockScale + 1e-4f);
    }
}
