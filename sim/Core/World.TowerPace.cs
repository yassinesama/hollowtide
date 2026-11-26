#nullable enable
using System;

namespace Hollowtide.Core
{
    // 26 Nov, FTT-176: a tower's pace and hit, worked out once. The shot itself (StepTowers) and every card line (State.Rated, State.Rates,
    // State.TowerStats) read these, so a card says what the step and the techs really do.
    public sealed partial class World
    {
        /// <summary>Seconds between two shots of this feed: the reload techs (ReloadScale, the family's KindReloadScale) over the row's pace times the step's rateScale. A boost on the building itself (b.RateScale) is not in it: it drains the wait faster.</summary>
        public float TowerReloadSeconds(in Building b, ShotKind shot) => ReloadScale * KindScale(KindReloadScale, b.Kind) / Math.Max(0.01f, shot.ShotsPerSecond * TowerRateScale(b));

        /// <summary>Shots a minute at full speed with this feed, from TowerReloadSeconds (no aura).</summary>
        public float TowerShotsPerMinute(in Building b, ShotKind shot) => 60f / Math.Max(1e-4f, TowerReloadSeconds(b, shot));

        /// <summary>One shot's damage with this feed: the projectile's tech (ShotDamageScale), the step's damageScale and the family's KindDamageScale.</summary>
        public float TowerShotDamage(in Building b, ShotKind shot)
        {
            float damage = shot.Projectile >= 0 && shot.Projectile < ScaledProjectiles.Length && ScaledProjectiles[shot.Projectile] ? shot.Damage * ShotDamageScale : shot.Damage;
            damage *= TowerDamageScale(b) * KindScale(KindDamageScale, b.Kind);
            return damage;
        }
    }
}
