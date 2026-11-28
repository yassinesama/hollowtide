using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/hero.json: the hero, his unit kind and his bow and sword.
    public sealed partial class GameContent
    {
        public HeroConfig Hero = new HeroConfig();

        public int HeroUnitKind = -1;
        public ShotKind BowShot, SwordShot;

        /// <summary>The hero is a special unit; its two weapons are shots built from hero.json.</summary>
        static void ReadHero(ContentSet c, GameContent g, GameTables t)
        {
            var h = c.Hero;
            g.Hero = new HeroConfig
            {
                Speed = Len(h, "speed", 6), Hp = J.F(h, "hp", 150), StackMax = J.I(h, "stackMax", 10),
                AuraRadius = Len(h, "auraRadius", 6), AuraSpeedBonus = J.F(h, "auraSpeedBonus", 0.5f),
                BowDamage = J.F(h, "bowDamage", 10), BowRange = Len(h, "bowRange", 9), BowShotsPerSecond = J.F(h, "bowShotsPerSecond", 1),
                BowDamageKind = Damage(J.S(h, "bowDamageKind") ?? "pierce", "hero"),
                SwordDamage = J.F(h, "swordDamage", 25), SwordRange = Len(h, "swordRange", 1.8f), SwordHitsPerSecond = J.F(h, "swordHitsPerSecond", 1.2f), SwordArcDegrees = J.F(h, "swordArcDegrees", 120), SwordStaggerSeconds = J.F(h, "swordStaggerSeconds", 0.5f),
                SwordDamageKind = Damage(J.S(h, "swordDamageKind") ?? "physical", "hero"),
                GatherSecondsPerItem = J.F(h, "gatherSecondsPerItem", 1), LoadSecondsPerItem = J.F(h, "loadSecondsPerItem", 0.2f),
                RevealRadius = Len(h, "revealRadius", 10), RespawnSeconds = J.F(h, "respawnSeconds", 20), BuildRadius = Len(h, "buildRadius", 0),
            };
            g.Hero.NightBuildRadius = Len(h, "nightBuildRadius", g.Hero.BowRange);
            g.Hero.WinterBuildRadius = Len(h, "winterBuildRadius", g.Hero.NightBuildRadius);
            g.Hero.NightShrinkFrom = J.S(h, "nightShrinkFrom") ?? "winter";
            g.Hero.NightShrinkSeconds = J.F(h, "nightShrinkSeconds", 0); ReadHeroNeeds(h, g.Hero);
            int arrow = t.Projectiles.Add("arrow");
            g.BowShot = new GameShotKind { Projectile = arrow, Damage = g.Hero.BowDamage, ShotsPerSecond = g.Hero.BowShotsPerSecond, DamageKind = g.Hero.BowDamageKind, ProjectileSpeed = Speed(h, "hero.json") };
            g.SwordShot = new GameShotKind { Projectile = -1, Damage = g.Hero.SwordDamage, ShotsPerSecond = g.Hero.SwordHitsPerSecond, DamageKind = g.Hero.SwordDamageKind, ConeDegrees = g.Hero.SwordArcDegrees, Swing = g.Hero.SwordArcDegrees > 0 };
            g.BowShot.Vs = g.SwordShot.Vs = Vs(t, h["vs"], null);   // rules 58
            g.SwordShot.Vs = Vs(t, h["swordVs"], g.BowShot.Vs);      // 19 Nov night (content: the axe kills a catapult in two blows, the bow does not): the sword's own, else "vs"
            g.HeroUnitKind = t.Units.Count;
            t.Units.Add(new UnitKind { Name = "hero", Hp = g.Hero.Hp, Speed = g.Hero.Speed, Range = g.Hero.BowRange, HitsAir = true, Shot = g.BowShot });
            t.UnitRing.Add(1);
        }
    }
}
