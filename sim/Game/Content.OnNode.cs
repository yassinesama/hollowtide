#nullable enable
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>27 Nov, FTT-371: a gatherer row's "onNode" and "pullTiles" (World.OnNode.cs says what they do).</summary>
    public sealed partial class GameContent
    {
        static void ReadOnNode(GameBuildingKind bk, JObject b)
        {
            bk.OnNode = J.B(b, "onNode", false);
            bk.NodeReach = J.I(b, "nodeReachTiles", 0);   // FTT-408: 0, not written, on top only
            bk.PullRadius = J.F(b, "pullTiles", 0) * TileSize;
        }
    }
}
