using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/units.json: our units.
    public sealed partial class GameContent
    {
        static void ReadUnits(ContentSet c, GameTables t, int maxRing)
        {
            foreach (var p in c.Units.Properties())
            {
                var u = (JObject)p.Value;
                if (J.I(u, "ring", 1) > maxRing) continue;
                var shot = new GameShotKind
                {
                    Projectile = u["projectile"] == null || u["projectile"].Type == JTokenType.Null ? -1 : t.Projectiles.Add((string)u["projectile"]),
                    Damage = J.F(u, "damage", 5), ShotsPerSecond = J.F(u, "attacksPerSecond", 1),
                    DamageKind = Damage(J.S(u, "damageKind") ?? "physical", p.Name), Effect = Effect(J.S(u, "effect"), out bool pierce),
                    EffectSeconds = J.F(u, "effectSeconds", 2), ConeDegrees = J.F(u, "coneDegrees", 0),
                };
                shot.ArmorPierce = pierce;
                shot.Vs = Vs(t, u["vs"], null);   // rules 58
                if (shot.Projectile >= 0) shot.ProjectileSpeed = Speed(u, "units.json " + p.Name);
                ReadEffectNumbers(shot, u);
                var uk = new UnitKind
                {
                    Name = p.Name, Hp = J.F(u, "hp", 50), Speed = Len(u, "speed", 3), Range = Len(u, "range", 6),
                    Radius = Len(u, "size", 0.8f) * 0.5f, HitsAir = J.B(u, "hitsAir", false), Blocks = J.B(u, "blocks", false), Shot = shot,
                    RevealRadius = Len(u, "revealRadius", 6),
                };
                if (u["weakTo"] is JObject uw) foreach (var w in uw.Properties()) uk.DamageMultiplier[(int)Damage(w.Name, p.Name)] *= (float)w.Value;
                if (u["resist"] is JObject ur) foreach (var r in ur.Properties()) uk.DamageMultiplier[(int)Damage(r.Name, p.Name)] *= Math.Max(0f, 1f - (float)r.Value);
                t.Units.Add(uk);
                t.UnitRing.Add(J.I(u, "ring", 1));
            }
        }
    }
}
