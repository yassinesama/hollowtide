#nullable enable

namespace Hollowtide.Bridge
{
    public sealed partial class RenderSnapshot
    {
        /// <summary>28 Nov (FTT-475): the item the tutorial's mission counts ("wood"), for the bar under the step's text; null none.
        /// Filled from TutorialView.MissionItem beside the mission's count (SnapshotFiller).</summary>
        public string? TutMissionItem;
    }
}
