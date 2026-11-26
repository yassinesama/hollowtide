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
    }
}
