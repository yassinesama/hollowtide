using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // The upgrade ladder of a building: how many steps it has taken, the step it stands at, the next one.
    public sealed partial class World
    {
        /// <summary>How many steps of its ladder each building has taken, by building id (none: 0).</summary>
        [SaveAdded(26)] Dictionary<int, int> towerTier;
        /// <summary>The steps of its ladder this building has taken (0 none).</summary>
        public int TierCount(int buildingId) => towerTier != null && towerTier.TryGetValue(buildingId, out int n) ? n : 0;
        internal void SetTier(int buildingId, int tier) => (towerTier ??= new Dictionary<int, int>())[buildingId] = tier;
        /// <summary>The step of its ladder a building stands at (its row's tiers), null as built.</summary>
        public TowerTier TierOf(in Building b, BuildingKind k) { int n = TierCount(b.Id); return n > 0 && k.Tiers != null && n <= k.Tiers.Length ? k.Tiers[n - 1] : null; }
        /// <summary>The next step of its ladder for this building, null at the top or with no ladder.</summary>
        public TowerTier NextTier(in Building b) { var k = Tables.Buildings[b.Kind]; int n = TierCount(b.Id); return k.Tiers != null && n < k.Tiers.Length ? k.Tiers[n] : null; }
        /// <summary>
        /// Of the steps a building has taken (taken: true) or of its whole ladder (false), how many keep its material. The picture for the
        /// screen counts these as its "tier" and shows the material apart (its level): two faces of the one ladder.
        /// </summary>
        public int PlainTiers(in Building b, bool taken)
        {
            var tiers = Tables.Buildings[b.Kind].Tiers;
            if (tiers == null) return 0;
            int upTo = taken ? Math.Min(TierCount(b.Id), tiers.Length) : tiers.Length, n = 0;
            for (int i = 0; i < upTo; i++) if (tiers[i].Material == 0) n++;
            return n;
        }
    }
}
