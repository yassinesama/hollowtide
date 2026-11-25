#nullable enable
namespace Hollowtide.Core
{
    // 23 Nov, rules 113 (his "the arrows can't cross the material ... a curved shoot can reach ... Just not through it"; design: one flight for
    // every arrow): the numbers a tower's and a unit's arrow flies by (World.ShotHeight, checked by World.FlightClear like the enemies' arrows).
    public partial class Tables
    {
        /// <summary>Per projectile (Projectiles): its arc's lift per metre flown and its most, in metres (limits.json "shotFlights"); NaN for one not listed, which keeps its own way (bolts, rocks, lightning).</summary>
        [SaveAdded(28)] public float[] FlightArcPerMetre = new float[0], FlightArcMax = new float[0];
        /// <summary>How high above its ground a tower's and a unit's arrow leaves, and how high on a monster any arrow lands (limits.json "towerShotFromMetres", "unitShotFromMetres", "shotAimMetres").</summary>
        [SaveAdded(28)] public float TowerShotFromMetres, UnitShotFromMetres, AimAtEnemyMetres;
        /// <summary>25 Nov, rules 122 (his "Turret can't see through too"): how high rock stands above its own ground for an arrow's flight (limits.json "rockTopMetres"); a flight above it passes, one below stops.</summary>
        [SaveAdded(30)] public float RockTopMetres;
        /// <summary>Per building kind: the projectile with a flight its feeds shoot (-1: none, its shots keep their own way).</summary>
        [SaveAdded(28)] public int[] TowerFlight = new int[0];

        /// <summary>The projectile with a flight this building kind's arrows fly, -1 none (tables built by hand have no list).</summary>
        public int FlightOf(int buildingKind) => buildingKind >= 0 && buildingKind < TowerFlight.Length ? TowerFlight[buildingKind] : -1;

        /// <summary>This projectile flies on a checked arc.</summary>
        public bool HasFlight(int projectile) => projectile >= 0 && projectile < FlightArcPerMetre.Length && !float.IsNaN(FlightArcPerMetre[projectile]);
    }
}
