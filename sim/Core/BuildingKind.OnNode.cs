#nullable enable
namespace Hollowtide.Core
{
    public partial class BuildingKind
    {
        /// <summary>
        /// 27 Nov, FTT-371 (his words: "the mine should be buildable only on top of a stone or coal ... and same for the tree"): a gatherer row
        /// with "onNode": true stands on top of one node of a kind it works, one gatherer per node, and gathers that node only (World.OnNode.cs).
        /// PullRadius (row "pullTiles"): when its node is bare, the closest full node of the same kind within this many metres is pulled onto its spot.
        /// </summary>
        [SaveAdded(47)] public bool OnNode;
        [SaveAdded(47)] public float PullRadius;
    }
}
