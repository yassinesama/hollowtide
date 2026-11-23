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
        static void ReadShotFlights(ContentSet c, GameTables t)
        {
            int n = t.Projectiles.Count;
            t.FlightArcPerMetre = new float[n]; t.FlightArcMax = new float[n];
            for (int i = 0; i < n; i++) t.FlightArcPerMetre[i] = t.FlightArcMax[i] = float.NaN;
            if (c.Limits["shotFlights"] is JObject flights)
                foreach (var p in flights.Properties())
                {
                    int i = t.Projectiles.Find(p.Name);
                    if (i < 0) throw new ContentException("limits.json shotFlights names a projectile nothing shoots: " + p.Name);
                    if (!(p.Value is JObject f)) throw new ContentException("limits.json shotFlights." + p.Name + " is not a block");
                    t.FlightArcPerMetre[i] = J.F(f, "arcPerMetre", 0f); t.FlightArcMax[i] = J.F(f, "arcMaxMetres", 0f);
                }
            t.TowerShotFromMetres = J.F(c.Limits, "towerShotFromMetres", t.TowerShotFromMetres);
            t.UnitShotFromMetres = J.F(c.Limits, "unitShotFromMetres", t.UnitShotFromMetres);
            t.AimAtEnemyMetres = J.F(c.Limits, "shotAimMetres", t.AimAtEnemyMetres);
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
