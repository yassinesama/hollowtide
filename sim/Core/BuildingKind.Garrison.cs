#nullable enable
namespace Hollowtide.Core
{
    public partial class BuildingKind
    {
        /// <summary>27 Nov, FTT-307: a barracks whose recipes are its "garrison" list (World.Garrison.cs); false for the old recipes taken in turns.</summary>
        [SaveAdded(41)] public bool Garrison;
    }
}
