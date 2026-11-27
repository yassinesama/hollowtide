#nullable enable
using System;

namespace Hollowtide.Bridge
{
    /// <summary>
    /// 27 Nov, FTT-331 (for the drawing of his barracks: counted on the wall by day, out at dusk, running at night, home at dawn). Filled by
    /// SnapshotFiller.Garrison.cs from World.Garrison.Picture.cs; read only, nothing here changes the game.
    /// </summary>
    public sealed partial class RenderSnapshot
    {
        /// <summary>How many garrison entries a barracks shows (its list's first ones, in order).</summary>
        public const int MaxGarrison = 4;

        /// <summary>Per building, at building * MaxGarrison + entry: the entry's unit kind (-1 no entry, and on every other building) and how many of it are inside now.</summary>
        public int[] BuildingGarrisonUnit { get; private set; } = Array.Empty<int>();
        public int[] BuildingGarrisonInside { get; private set; } = Array.Empty<int>();

        /// <summary>Per building: its door open while one of its soldiers goes in or has just come out; its bell ringing while one of its soldiers fights a monster.</summary>
        public bool[] BuildingDoorOpen { get; private set; } = Array.Empty<bool>();
        public bool[] BuildingBellRinging { get; private set; } = Array.Empty<bool>();

        /// <summary>Per unit slot (as Units): the garrison barracks the soldier belongs to (also when that barracks is gone), 0 for any other unit.</summary>
        public int[] UnitBarracks { get; private set; } = Array.Empty<int>();

        void MakeGarrison(Caps caps)
        {
            BuildingGarrisonUnit = new int[caps.Buildings * MaxGarrison]; BuildingGarrisonInside = new int[caps.Buildings * MaxGarrison];
            BuildingDoorOpen = new bool[caps.Buildings]; BuildingBellRinging = new bool[caps.Buildings];
            UnitBarracks = new int[caps.Units];
        }
    }
}
