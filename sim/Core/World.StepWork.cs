#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// Rules 141 (FTT-297, his pick 26 Nov): an upgrade step's "rateScale" speeds up a maker's recipe and a gatherer's seconds per item, as it
    /// already did a tower's reload and a store's giving (rules 125). The one reader of a working building's pace: the work itself
    /// (World.Belts.cs) and the card's figures (State) ask these, never the row's seconds alone.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The step's rateScale for a maker or a gatherer from rules 141, 1 before.</summary>
        public float StepWorkScale(in Building b) => Rules >= RulesStepWork ? TowerRateScale(b) : 1f;

        /// <summary>A maker's recipe pace: the tech's refiner speed times its step.</summary>
        public float MakerSpeed(in Building b, BuildingKind k) => RecipeSpeed(k) * StepWorkScale(b);

        /// <summary>A gatherer's pace: the mine speed tech (not for a few node camp) times its step.</summary>
        public float GatherSpeed(in Building b, BuildingKind k) => (k.FewNodes > 0 ? 1f : ExtractSpeedScale) * StepWorkScale(b);

        /// <summary>
        /// 28 Nov, FTT-501 (the card's "after the step"): the pace the next step of its ladder would give against the pace now, under the same
        /// rules as the pace itself (giving: a store or unloader's, rules 125; else a maker or gatherer's, rules 141), so a card multiplies its
        /// rated figure by it. 1 when its rules do not scale by step; 0 at the top of its ladder or with no ladder.
        /// </summary>
        public float NextStepPaceRatio(in Building b, bool giving)
        {
            var next = NextTier(b);
            if (next == null) return 0f;
            if (giving ? Rules < RulesGiveRate : Rules < RulesStepWork) return 1f;
            return next.RateScale / System.Math.Max(1e-4f, TowerRateScale(b));
        }
    }
}
