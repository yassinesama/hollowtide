#nullable enable
namespace Hollowtide.Core
{
    public partial class BuildingKind
    {
        /// <summary>27 Nov, FTT-307: a barracks whose recipes are its "garrison" list (World.Garrison.cs); false for the old recipes taken in turns.</summary>
        [SaveAdded(41)] public bool Garrison;

        /// <summary>
        /// 27 Nov, FTT-323 (World.Garrison.Night.cs): a garrison's ring. Called to fight, a monster within AlertTiles of its door sends its
        /// soldiers; one past LeashTiles from the door drops its monster and walks back; strolling, they keep within StrollTiles; at most
        /// WarriorsPerMonster of them on one monster, a great one (a boss) takes any number. Tiles of the map's grid.
        /// </summary>
        [SaveAdded(42)] public float AlertTiles, LeashTiles, StrollTiles;
        [SaveAdded(42)] public int WarriorsPerMonster;
    }
}
