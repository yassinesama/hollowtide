#nullable enable
namespace Hollowtide.Core
{
    /// <summary>26 Nov, rules 134 (card lightning-rework): a tower that shoots enemy shots out of the air. World.Intercepts.cs says how.</summary>
    public partial class BuildingKind
    {
        /// <summary>
        /// The projectiles of enemies it zaps in the air (indices in Tables.Projectiles; content "interceptsShots": {"projectiles": [...],
        /// "waitSeconds"}). Null: it zaps nothing.
        /// </summary>
        [SaveAdded(37)] public int[]? InterceptsProjectiles;

        /// <summary>Seconds a tower of this kind waits after a zap before it can zap again, so one tower cannot stop every stone.</summary>
        [SaveAdded(37)] public float InterceptWaitSeconds;
    }
}
