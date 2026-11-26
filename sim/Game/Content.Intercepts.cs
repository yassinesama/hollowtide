#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>26 Nov, rules 134 (card lightning-rework): a tower row's "interceptsShots" (BuildingKind.Intercepts.cs says what it does).</summary>
    public sealed partial class GameContent
    {
        /// <summary>
        /// "interceptsShots": {"projectiles": ["skullRock", "meteor"], "waitSeconds": 4}: the enemy projectiles it zaps in the air and its wait
        /// after a zap. A name no enemy row of this content throws is left out (its monster is outside the map's rings); none at all, or a
        /// tower with no feed, is a load error.
        /// </summary>
        static void ReadIntercepts(GameTables t, GameBuildingKind bk, string name, JObject b)
        {
            if (!(b["interceptsShots"] is JObject zap)) return;
            string where = "buildings.json " + name + " interceptsShots";
            if (bk.Role != BuildingRole.Tower) throw new ContentException($"{where}: only a tower zaps shots");
            if (!(zap["projectiles"] is JArray names) || names.Count == 0) throw new ContentException($"{where}: \"projectiles\" lists the enemy shots it zaps");
            var list = new List<int>();
            foreach (var n in names) { int i = t.Projectiles.Find((string?)n ?? ""); if (i >= 0) list.Add(i); }
            bk.InterceptsProjectiles = list.ToArray();
            bk.InterceptWaitSeconds = Need(zap, "waitSeconds", where);
            if (bk.InterceptWaitSeconds <= 0) throw new ContentException($"{where}: waitSeconds must be above 0");
        }
    }
}
