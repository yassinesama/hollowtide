#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>27 Nov late, FTT-406: a row's "port" and whether it has one entry tile (World.Ports.cs says what they do). After "in", "out" and "doorTiles".</summary>
    public sealed partial class GameContent
    {
        static void ReadPort(GameBuildingKind bk, string name, JObject b)
        {
            bool oneIn = bk.InSides > 0 && (bk.InSides & (bk.InSides - 1)) == 0;
            bool overOneTile = bk.Size > TileSize * 1.01f || bk.Depth > TileSize * 1.01f;   // "tiles" and "depth", already read into Size and Depth
            bk.OnePort = oneIn && overOneTile && bk.DoorTiles == null && bk.Role != BuildingRole.Merge;
            if (b["port"] != null) bk.Port = (int)b["port"]!;   // left out: the field's -1, the middle tile
            if (b["port"] != null && !bk.OnePort) throw new ContentException($"{name} \"port\" needs \"in\" to name one side of a building over one tile");
            if (bk.OnePort && bk.OutSides > 0 && bk.OutSides != Sides.Rotate(bk.InSides, 180))
                throw new ContentException($"{name} \"out\" must be the side opposite its one \"in\": its exit is straight across from its entry");
        }
    }
}
