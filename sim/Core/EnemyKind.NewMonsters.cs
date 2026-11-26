#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, rules 133 (FTT-211, his pick of new monsters on FTT-158): the row words that make them. Each is a general trait any row may
    /// carry; no code asks for a kind by name.
    /// </summary>
    public partial class EnemyKind
    {
        /// <summary>
        /// Only hits of these damage kinds hurt it (bits by DamageKind; content "hurtOnlyBy": ["lightning", "fire"]); any other hit passes
        /// through it (a PassedThrough event, no hurt, no effect), and a tower holding only such ammo does not aim at it. 0: every kind hurts.
        /// </summary>
        [SaveAdded(36)] public int HurtOnlyBy;

        /// <summary>A hit of this damage kind passes through it (HurtOnlyBy says it cannot hurt it).</summary>
        public bool PassesThrough(DamageKind kind) => HurtOnlyBy != 0 && (HurtOnlyBy & (1 << (int)kind)) == 0;

        /// <summary>
        /// The hoard rat: at a building holding items, each blow eats up to this many of them instead of hurting it (content "eats":
        /// {"itemsPerBlow"}; a StockEaten event each). A storehouse's own stock goes from the pile with it. Nothing left there: an ordinary blow.
        /// 0: it never eats. Its quarry is its "targets": "stocks" (EnemyTarget.Stocks).
        /// </summary>
        [SaveAdded(36)] public int EatsPerBlow;
    }
}
