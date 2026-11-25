#nullable enable
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    public sealed partial class GameContent
    {
        /// <summary>
        /// 23 Nov, rules 113: limits.json "shotFlights" ({"projectile": {"arcPerMetre", "arcMaxMetres"}}), the heights an arrow leaves and lands
        /// at, and which projectile each tower's arrows fly (Tables.TowerFlight). Once every projectile and building is known.
        /// </summary>
        /// <summary>25 Nov, rules 122: limits.json "rocks", the shape every rock tile's height is worked out from (Tables.RockFloorMetres and on); each number is needed.</summary>
        static void ReadRocks(JObject limits, GameTables t)
        {
            if (!(limits["rocks"] is JObject r)) throw new ContentException("limits.json: \"rocks\" is missing (the shape of rock, a block the rules need)");
            const string row = "limits.json rocks";
            t.RockFloorMetres = Need(r, "floorMetres", row); t.RockBlockMetres = Need(r, "blockMetres", row); t.RockRidgeMetres = Need(r, "ridgeMetres", row);
            t.PeakEveryBlocks = (int)Need(r, "peakEveryBlocks", row); t.PeakWideBlocks = Need(r, "peakWideBlocks", row); t.PeakMinDepthBlocks = (int)Need(r, "peakMinDepthBlocks", row);
            t.PeakMaxDepthBlocks = (int)Need(r, "peakMaxDepthBlocks", row); t.PeakTallPerWide = Need(r, "peakTallPerWide", row); t.PeakTall = Need(r, "peakTall", row);
            t.PeakTallPerDepth = Need(r, "peakTallPerDepth", row); t.PeakTallSpread = Need(r, "peakTallSpread", row);
        }

        static void ReadShotFlights(ContentSet c, GameTables t)
        {
            int n = t.Projectiles.Count;
            t.FlightArcPerMetre = new float[n]; t.FlightArcMax = new float[n];
            for (int i = 0; i < n; i++) t.FlightArcPerMetre[i] = t.FlightArcMax[i] = float.NaN;
            if (c.Limits["shotFlights"] is JObject flights)
                foreach (var p in flights.Properties())
                {
                    int i = t.Projectiles.Find(p.Name);
                    if (i < 0) continue;   // map: a ring's slice of the content may shoot none of a name the full game shoots
                    if (!(p.Value is JObject f)) throw new ContentException("limits.json shotFlights." + p.Name + " is not a block");
                    t.FlightArcPerMetre[i] = J.F(f, "arcPerMetre", 0f); t.FlightArcMax[i] = J.F(f, "arcMaxMetres", 0f);
                }
            t.TowerShotFromMetres = Need(c.Limits, "towerShotFromMetres", "limits.json");
            t.UnitShotFromMetres = Need(c.Limits, "unitShotFromMetres", "limits.json");
            t.AimAtEnemyMetres = Need(c.Limits, "shotAimMetres", "limits.json");
            ReadRocks(c.Limits, t);   // rules 122
            t.TowerFlight = new int[t.Buildings.Count];
            for (int b = 0; b < t.Buildings.Count; b++)
            {
                t.TowerFlight[b] = -1;
                var feeds = t.Buildings[b].FeedByItem;
                if (feeds == null) continue;
                foreach (var s in feeds) if (s != null && t.HasFlight(s.Projectile)) { t.TowerFlight[b] = s.Projectile; break; }
            }
        }
    }
}
