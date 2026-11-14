using Hollowtide.Core;

namespace Hollowtide.Bridge
{
    // Which buildings show an ammo line on their card (13 Nov, Yassine's shot: the crystal kiln, a maker, said "nothing to fire").
    // The snapshot's BuildingShowsAmmo is "FeedByItem != null", but Tables.Seal gives every building a feed table (all empty but a
    // tower's), so every building came out true. A tower, by its role, is the only one that fires what it is fed.
    // No Unity in here: unity/tools/ammocheck runs it over every building kind.
    public static class AmmoRule
    {
        public static bool ShowsAmmo(BuildingKind kind) => kind != null && kind.Role == BuildingRole.Tower;
    }
}
