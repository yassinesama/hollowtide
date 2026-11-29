#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 29 Nov, card FTT-509 (his ask): while he places a mine or a camp, the ghost shows a line to the exact rock or tree it will work and
    /// that node's item, because he thought a mine would dig copper and it dug silver. The node is the one the place check chose
    /// (World.CheckSpot's NodeSlot: the nearest in reach, or the next deposit with room), passed on here, never guessed by the screens.
    /// </summary>
    public sealed partial class Result
    {
        /// <summary>PlaceBuilding of an extractor that fits (Check and Apply): where the node it will work stands. Null otherwise.</summary>
        public Vec2? WorksAt { get; internal set; }
        /// <summary>PlaceBuilding: the item that node gives (copper_ore, silver_ore, wood...), with WorksAt. Null otherwise.</summary>
        public string? WorksItem { get; internal set; }
    }

    public sealed partial class Sim
    {
        /// <summary>The node the last DoPlaceBuilding's spot check chose, -1 when none (set by DoPlaceBuilding, read once by DoPlaceBuildingCommand).</summary>
        int placingNode = -1;

        /// <summary>An extractor that fits: its result says which node it will work and what that node gives.</summary>
        void FillWorksNode(Result placed, int kind)
        {
            int s = placingNode;
            placingNode = -1;
            if (!placed.Ok || s < 0 || Content.Tables.Buildings[kind].Role != BuildingRole.Extractor || !World.Nodes.IsAlive(s)) return;
            var n = World.Nodes.Get(s);
            placed.WorksAt = n.Pos;
            placed.WorksItem = n.Item >= 0 ? Content.Tables.Items[n.Item] : null;
        }
    }
}
