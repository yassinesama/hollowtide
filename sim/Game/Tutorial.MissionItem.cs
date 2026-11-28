#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class TutorialView
    {
        /// <summary>28 Nov (FTT-475, his rule: the step goal is a bar under the text with the item's icon, "0 / 5 stone"): the item the
        /// mission's count counts (the step's or the mission's pass "item", "wood"); null when it counts no item or nothing. Set with the
        /// count in Tutorial.FillMission, at every refresh, so it is not saved.</summary>
        [NotSaved] public string? MissionItem;
    }
}
