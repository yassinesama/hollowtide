using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads the belt rows of content/buildings.json.
    public sealed partial class GameContent
    {
        /// <summary>False when the belt or the splitter is above the build's ring: placing one is refused.</summary>
        public bool BeltAllowed = true, SplitterAllowed; // the fork is gone from the build bar (7 Nov, the junction): only a content "splitter" row brings it back

        /// <summary>The belt's own rows (belt, belt_water, belt_bridge, splitter). True: the row was one of them.</summary>
        static GameBeltRow BeltRowOf(JObject b) => new GameBeltRow { Ring = J.I(b, "ring", 1), Level = J.I(b, "level", 1), Retired = J.B(b, "retired", false) };

        static bool ReadBeltRow(GameContent g, GameTables t, string name, JObject b, int maxRing)
        {
            if (name == "belt")
            {
                g.BeltAllowed = J.I(b, "ring", 1) <= maxRing;
                t.BeltRow = BeltRowOf(b);
                t.Belt.CostPerTile = CostOf(t, b["costPerTile"] ?? b["costPerMetre"]);
                t.Belt.Speed = NeedLen(b, "speed", "buildings.json belt");
                t.Belt.Spacing = NeedLen(b, "spacing", "buildings.json belt");
                t.Belt.PieceHp = Need(b, "hp", "buildings.json belt");
                t.Belt.BuildSeconds = J.F(b, "buildSeconds", 0); t.Belt.Tiers = ReadTiers(t, name, b); for (int i = 0; t.Belt.Tiers != null && i < t.Belt.Tiers.Length; i++) t.Belt.Tiers[i].BurnScale = Need((JObject)b["tiers"][i], "burnScale", "buildings.json belt tier");   // rules 131: the belt's ladder, as every building's; each step says how it burns
                return true;
            }
            if (name == "belt_water") { t.BeltWaterRow = BeltRowOf(b); t.Belt.WaterAllowed = J.I(b, "ring", 1) <= maxRing; t.Belt.WaterCost = CostOf(t, b["costPerTile"]); t.Belt.WaterLevel = J.I(b, "level", 1); return true; }
            if (name == "belt_bridge") { t.BeltBridgeRow = BeltRowOf(b); t.Belt.BridgeAllowed = J.I(b, "ring", 1) <= maxRing; t.Belt.BridgeCost = CostOf(t, b["costPerTile"]); t.Belt.BridgeHp = Need(b, "hp", "buildings.json belt_bridge"); t.Belt.BridgeBuildSeconds = J.F(b, "buildSeconds", 0); return true; }
            if (name == "belt_elevator") { ReadElevatorRow(t, b, maxRing); return true; } if (name == "splitter") { t.Belt.SplitterCost = CostOf(t, b["cost"]); t.Belt.SplitterHp = Need(b, "hp", "buildings.json splitter"); t.Belt.SplitterBuildSeconds = J.F(b, "buildSeconds", 0); g.SplitterAllowed = J.I(b, "ring", 1) <= maxRing; return true; }
            return false;
        }
    }
}
