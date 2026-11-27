#nullable enable
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>27 Nov, FTT-346: the words of a nodes.json row read beside its item and its seconds (Content.cs AddNodeKind).</summary>
    public sealed partial class GameContent
    {
        /// <summary>
        /// Node kinds whose row says "workFromEdge": true. The hero works one from the nearest walkable tile just outside its circle,
        /// turned to its middle (he fishes a pond from its bank), never from inside it (Sim.Hero.Bank.cs).
        /// </summary>
        public readonly HashSet<string> NodeWorkFromEdge = new HashSet<string>();

        static void ReadNodeWords(GameContent g, string name, JObject? row)
        {
            if (row != null && J.B(row, "workFromEdge", false)) g.NodeWorkFromEdge.Add(name);
        }
    }
}
