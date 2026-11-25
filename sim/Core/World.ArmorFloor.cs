#nullable enable
using System;

namespace Hollowtide.Core
{
    /// <summary>
    /// 25 Nov, rules 120 (his words, last entry of docs/DESIGN.md: armour never brings a hit to 0): the one armour step, shared by the real hit and both
    /// expected hits, so what a tower expects and what it does cannot differ. A physical hit that does not pierce armour loses the target's
    /// armour, but never goes under ArmorLeavesAtLeast (the content's number; 0 keeps the old rule) and never above what it was before armour.
    /// A hit that is 0 before armour (immune) stays 0; a shield or a dome stops it after this step, as before.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The least a hit that armour cuts still does (limits.json "armorLeavesAtLeast"); 0: armour may bring it to 0. Set by the game at start and resume, like EnemyHpScale, never saved.</summary>
        [NotSaved] public float ArmorLeavesAtLeast;

        /// <summary>A hit after the target's armour.</summary>
        float AfterArmor(float hit, ShotKind shot, float armor)
        {
            if (shot.DamageKind != DamageKind.Physical || shot.ArmorPierce) return hit;
            return Math.Max(Math.Max(0f, hit - armor), Rules >= RulesArmorFloor ? Math.Min(hit, ArmorLeavesAtLeast) : 0f);
        }
    }
}
