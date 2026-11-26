#nullable enable

namespace Hollowtide.Core
{
    // 18 Nov, rules 41 (Yassine: "no skipping levels"), made one rule for walls and belts on 26 Nov (shift-audit's condition on
    // docs/why/BeltTiers.md): a thing dragged or ordered over one of its own ladder becomes only the next step up.
    public sealed partial class World
    {
        /// <summary>Why a piece is not upgraded: more than one step above what stands there, or not above it at all.</summary>
        public const string OneStepReason = "one_step", SameOrBetterReason = "same_or_better";

        /// <summary>
        /// The upgrade verdict walls and belts share: wanted when it is the next step (next); NotOneStep when it is stronger but further up;
        /// -1 when it is the same or weaker (skipped).
        /// </summary>
        static int StepVerdict(int wanted, int next, bool stronger) => wanted == next ? wanted : stronger ? NotOneStep : -1;

        /// <summary>The refusal word of a verdict, or null when it steps up.</summary>
        static string? StepWhy(int verdict) => verdict == NotOneStep ? OneStepReason : verdict < 0 ? SameOrBetterReason : null;
    }
}
