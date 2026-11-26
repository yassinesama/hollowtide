#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, rules 139 (FTT necro-hp-summons, his words on FTT-261): a summoner calls by its life, not by a clock, and calls small ones
    /// while none of its own blows is ready. General row words; no kind is named in code.
    /// </summary>
    public partial class EnemyKind
    {
        /// <summary>
        /// Beside Summons, one per entry: the entry is called once, the first tick its caller's life is at or under this share of its full life
        /// (content "summonsAtLife": [{"lifeBelow": 0.75, "summons": [...]}, ...], highest first). Several shares passed by one blow are called
        /// on the same tick. At 0 it dies and calls nothing more. null: the clock (SummonEverySeconds) calls them instead.
        /// </summary>
        [SaveAdded(39)] public float[]? SummonAtLife;

        /// <summary>
        /// The small ones it calls, all of them each IdleSummonEverySeconds, on a tick where none of its own blows is ready (not winding one up,
        /// not standing at its target with its blow ready). Content "summonsWhenIdle": {"everySeconds", "summons": [entries as in "summons"]}.
        /// IdleLife, IdleDamage, IdleSpeed are each entry's coefficients. null or 0 seconds: none.
        /// </summary>
        [SaveAdded(39)] public int[]? IdleSummons;
        [SaveAdded(39)] public float[]? IdleLife, IdleDamage, IdleSpeed;
        [SaveAdded(39)] public float IdleSummonEverySeconds;

        /// <summary>
        /// A boss whose body stays where it fell for a summoner to raise (content "raisable": true). Under rules 139 every other monster that is
        /// not a boss leaves a body, flyers too; a boss leaves one only with this word.
        /// </summary>
        [SaveAdded(39)] public bool Raisable;
    }
}
