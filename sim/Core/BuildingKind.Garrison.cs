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

        /// <summary>
        /// 27 Nov, FTT-324 (World.Garrison.Fed.cs): a garrison fed by an item (row "fed": "item", "windowSeconds", "soldiersPerItem"). The
        /// FedItem that came in during the last FedWindowSeconds, times SoldiersPerItem, is how many of its soldiers come out. FedItem -1: not fed.
        /// </summary>
        [SaveAdded(44)] public int FedItem = -1;
        [SaveAdded(44)] public float FedWindowSeconds;
        [SaveAdded(44)] public int SoldiersPerItem;

        /// <summary>
        /// 27 Nov, FTT-330 (World.Garrison.Arms.cs): a garrison's arms (row "ironArms": "unit", "instead", "extra"). The entry ArmsEntry, when
        /// ArmsIn are in its hopper (ArmsInCount each) as one of it is done, makes an ArmsUnit instead, which counts as one of that entry.
        /// ArmsUnit -1: no arms.
        /// </summary>
        [SaveAdded(46)] public int ArmsUnit = -1, ArmsEntry = -1;
        [SaveAdded(46)] public int[] ArmsIn = new int[0], ArmsInCount = new int[0];

        /// <summary>An item a garrison takes beside its recipes' own: its fed item or one of its arms. The one place that says so (taking by hand, the level it opens at).</summary>
        public bool GarrisonUses(int item) => Garrison && item >= 0 && (item == FedItem || System.Array.IndexOf(ArmsIn, item) >= 0);
    }
}
