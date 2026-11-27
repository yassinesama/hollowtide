#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>27 Nov, rules 147, FTT-381: PlaceBelt across a cliff edge lays an elevator (World.Elevator.cs says what it is).</summary>
    public sealed partial class Result
    {
        /// <summary>PlaceBelt (Check and Apply, also when refused): how many elevators the line lays; each is two tiles of LineTiles, status "elevator".</summary>
        public int Elevators { get; internal set; }
        /// <summary>PlaceBelt: what all of Elevators cost together (the row's price once each), item name to count. Null when there are none.</summary>
        public IReadOnlyDictionary<string, int>? ElevatorCost { get; internal set; }
    }

    public sealed partial class Sim
    {
        /// <summary>The fire has reached the elevator row's level: a line may lay one (the world asks; it does not know levels).</summary>
        bool ElevatorsUnlocked => LevelReached(Content.Tables.Belt.ElevatorLevel);
    }

    public sealed partial class GameContent
    {
        /// <summary>The row belt_elevator: every number read with Need (cost, hp, countsAsBeltTiles, maxRiseTiles, level); buildSeconds 0 when not written.</summary>
        static void ReadElevatorRow(GameTables t, JObject b, int maxRing)
        {
            const string row = "buildings.json belt_elevator";
            t.Belt.ElevatorAllowed = J.I(b, "ring", 1) <= maxRing;
            t.Belt.ElevatorLevel = NeedInt(b, "level", row);
            if (b["cost"] == null) throw new ContentException($"{row}: \"cost\" is missing (its price once per elevator)");
            t.Belt.ElevatorCost = CostOf(t, b["cost"]);
            t.Belt.ElevatorHp = Need(b, "hp", row);
            t.Belt.ElevatorTiles = Need(b, "countsAsBeltTiles", row);
            t.Belt.ElevatorMaxRise = Need(b, "maxRiseTiles", row);
            t.Belt.ElevatorBuildSeconds = J.F(b, "buildSeconds", 0);
        }
    }
}
