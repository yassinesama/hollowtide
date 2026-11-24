#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>need:upgrade (feed-the-towers-fight): a standing tower up a step of its ladder.</summary>
    public sealed partial class PlanBot
    {
        /// <summary>Towers the pile can put up a step now (the game's own check): what spots:upgrade reads, 0 and the reason when it can pay none.</summary>
        List<int> UpgradeIds() => AllBuildingIds().Where(i => St.Buildings.TryResolve(i, out int s) && !St.Buildings.Items[s].Wrecked && !St.Buildings.Items[s].Rising && St.IsTower(St.Buildings.Items[s])
                                      && T.Buildings[St.Buildings.Items[s].Kind].Tiers != null && sim.World.TierCount(i) < T.Buildings[St.Buildings.Items[s].Kind].Tiers.Length).OrderBy(i => sim.World.TierCount(i)).ToList();
        int UpgradeRoom()
        {
            int n = 0; string why = "";
            foreach (int i in UpgradeIds()) { var c = sim.Check(new UpgradeBuilding(i)); if (c.Ok || c.Reason == Reasons.WalkToBuild) n++; else if (why == "") why = c.Reason ?? "refused"; }
            if (n == 0 && why != "") Blocked("need:upgrade", why);
            return n;
        }
        /// <summary>need:upgrade when the brain asks: one standing tower up a step, the lowest first, or why not.</summary>
        void UpgradeNeed()
        {
            string why = "no tower has a step left";
            foreach (int id in UpgradeIds())
            {
                var r = sim.Apply(new UpgradeBuilding(id));
                if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                St.Buildings.TryResolve(id, out int s); Credit.Touched(id, "upgrade");
                Did("upgrade", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the tower at ({St.Buildings.Items[s].Pos.x:0},{St.Buildings.Items[s].Pos.y:0}) up a step"); return;
            }
            Blocked("need:upgrade", why);
        }
    }
}
