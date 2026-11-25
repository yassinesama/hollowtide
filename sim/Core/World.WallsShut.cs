#nullable enable
namespace Hollowtide.Core
{
    public sealed partial class World
    {
        /// <summary>24 Nov: set by the game layer before every step (its rules 116, walls by day only): while true no tower mends a wall. Not saved: set again each tick.</summary>
        [NotSaved] public bool WallsShut;
    }
}
