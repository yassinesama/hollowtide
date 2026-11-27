#nullable enable
namespace Hollowtide.Core
{
    /// <summary>27 Nov, FTT-307: an entry of a barracks' "garrison" list is a unit recipe with these two more (World.Garrison.cs says how).</summary>
    public sealed partial class Recipe
    {
        /// <summary>The most of this unit the barracks keeps ("max"); 0 for a recipe that is not a garrison entry.</summary>
        [SaveAdded(41)] public int Max;

        /// <summary>The fire level from which it is made ("fromLevel"); 0 any.</summary>
        [SaveAdded(41)] public int FromLevel;
    }
}
