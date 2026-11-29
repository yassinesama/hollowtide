#nullable enable

namespace Hollowtide.Game
{
    /// <summary>
    /// 27 Nov, FTT-371: the first map's hand layout puts its camps and mines beside the trees and rocks. Once the rows stand them on their
    /// node (World.OnNode.cs), that layout no longer fits, and the bot plays the generic plan, which puts each gatherer on its node.
    /// </summary>
    public sealed partial class Bot
    {
        bool GatherersOnNodes()
        {
            var t = sim.Content.Tables;
            foreach (var node in new[] { "woods", "quarry" })
            {
                int k = t.FindBuilding(ExtractorFor(node));
                if (k >= 0 && sim.World.OnNodeNow(t.Buildings[k]) && !sim.World.BesideNow(t.Buildings[k])) return true;   // rules 156: beside them, the hand layout fits again
            }
            return false;
        }
    }
}
