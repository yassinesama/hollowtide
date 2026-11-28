#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/limits.json: the game wide numbers.
    public sealed partial class GameContent
    {
        /// <summary>The stone upgrade's hit point scale (limits.json stoneHpScale, default 2).</summary>
        public float StoneHpScale = 2f;
        /// <summary>17 Nov: level 3 (iron) hit points, times the stone ones (limits.json "ironHpScale").</summary>
        [SaveAdded(12)] public float IronHpScale = 1.5f;
        /// <summary>limits.json: World.CrowdSpacingScale unless SimOptions sets one.</summary>
        public float CrowdSpacing = DefaultCrowdSpacing;
        public const float DefaultCrowdSpacing = 1.25f;
        /// <summary>limits.json: how wide a rift's portal is, in world units, and the seconds a group takes to walk out of it.</summary>
        public float PortalWidth = 10f, PortalSpawnSeconds;
        /// <summary>15 Nov, level 12: how many of a night's leftovers shelter on the dead soil at dawn, per rift (limits.shelterPerRift); the rest burn.</summary>
        [SaveAdded(2)] public int ShelterPerRift;
        /// <summary>16 Nov, rules 19: the longest a night lasts (limits.json "nightCapSeconds"); it ends sooner when cleared. Reaching it is a finding.</summary>
        [SaveAdded(8)] public float NightCapSeconds;
        /// <summary>
        /// 18 Nov (design: tune his next nights without restarting his game): limits.json "enemyCountScale" multiplies every wave row's count
        /// from the next dusk (rounded up; bosses not), "enemyHpScale" and "enemyDamageScale" every enemy's health and hits on top of the rows.
        /// Read fresh at every start and resume (content, not the save). 1 by default.
        /// </summary>
        [SaveAdded(22)] public float EnemyCountScale, EnemyHpScale, EnemyDamageScale;

        public int TicksPerFrameCap = 4;

        /// <summary>limits.json: the sizes of the stores, the tuning knobs, the forms of the enemies by day, night and moon.</summary>
        static void ReadLimits(ContentSet c, GameContent g, GameTables t, string profile)
        {
            var lim = new Limits();
            g.StoneHpScale = J.F(c.Limits, "stoneHpScale", 2f);
            g.IronHpScale = J.F(c.Limits, "ironHpScale", 1.5f);
            t.MinesPerDeposit = J.I(c.Limits, "minesPerDeposit", 4);
            g.NightCapSeconds = Need(c.Limits, "nightCapSeconds", "limits.json");
            t.BurnSecondsWood = Need(c.Limits, "burnSecondsWood", "limits.json");   // 19 Nov night, rules 64
            g.EnemyCountScale = Need(c.Limits, "enemyCountScale", "limits.json"); g.EnemyHpScale = Need(c.Limits, "enemyHpScale", "limits.json"); g.EnemyDamageScale = Need(c.Limits, "enemyDamageScale", "limits.json"); g.ArmorLeavesAtLeast = Need(c.Limits, "armorLeavesAtLeast", "limits.json");   // 18 Nov: tuning knobs   // 16 Nov, rules 19: a night ends on clear, at most this long
            if (c.Limits["enemyForms"] is JObject forms)   // 16 Nov, day and night forms and moon nights
            {
                float F(string form, string key) => forms[form] is JObject o ? J.F(o, key, 1f) : 1f;
                t.DaySpeed = F("day", "speed"); t.DayDamage = F("day", "damage"); t.DayHp = F("day", "hp"); t.DaySize = F("day", "size");
                t.NightSpeed = F("night", "speed"); t.NightDamage = F("night", "damage"); t.NightHp = F("night", "hp"); t.NightSize = F("night", "size");
                t.FullMoonSpeed = F("fullMoon", "speed"); t.FullMoonDamage = F("fullMoon", "damage"); t.FullMoonHp = F("fullMoon", "hp"); t.FullMoonSize = F("fullMoon", "size");
                t.BloodMoonSpeed = F("bloodMoon", "speed"); t.BloodMoonDamage = F("bloodMoon", "damage"); t.BloodMoonHp = F("bloodMoon", "hp"); t.BloodMoonSize = F("bloodMoon", "size");
            }
            t.DepositsUnlimited = J.B(c.Limits, "depositsUnlimited", true);
            t.TrackStepPct = J.I(c.Limits, "trackStepPct", 100);   // 20 Nov: walkers keep to the map's drawn roads
            t.HighGroundReachPct = Need(c.Limits, "highGroundReachPct", "limits.json");   // 20 Nov, rules 95: a tower on high ground reaches further down
            g.CrowdSpacing = J.F(c.Limits, "crowdSpacing", g.CrowdSpacing);
            g.PortalWidth = J.F(c.Limits, "portalWidthTiles", 5f) * TileSize;
            g.ShelterPerRift = NeedInt(c.Limits, "shelterPerRift", "limits.json");
            // 20 Nov, rules 92 (his pick B): building on a slope pays an extra in stone, a fifth of its price, at least 2
            t.RampSurchargeItem = t.Items.Find(J.S(c.Limits, "rampSurchargeItem") ?? "stone");
            t.RampSurchargePct = J.F(c.Limits, "rampSurchargePct", 20f);
            t.RampSurchargeMin = J.I(c.Limits, "rampSurchargeMin", 2);
            t.NightWorkSlow = J.F(c.Limits, "nightWorkSlow", 1f);   // 22 Nov, rules 101: repair and rebuild at night
            t.RampSideStepMetres = J.F(c.Limits, "rampSideStepMetres", 0f);   // 22 Nov, rules 102: off a slope's side
            t.ShotFromMetres = Need(c.Limits, "enemyShotFromMetres", "limits.json"); t.ShotAimMetres = Need(c.Limits, "enemyShotAimMetres", "limits.json"); t.ShotArcPerMetre = Need(c.Limits, "enemyShotArcPerMetre", "limits.json"); t.ShotArcMaxMetres = Need(c.Limits, "enemyShotArcMaxMetres", "limits.json");   // 23 Nov, rules 112: an enemy arrow's flight
            g.PortalSpawnSeconds = Need(c.Limits, "portalSpawnSeconds", "limits.json"); ReadLimitNeeds(c.Limits, g, t);
            StoreSizes(c.Limits, lim); g.WallsMendAtNight = J.B(c.Limits, "wallsMendAtNight", false);   // rules 116   // the same on every platform; a platform's block gives only its drawing pace
            if (c.Limits[profile] is JObject lp) g.TicksPerFrameCap = J.I(lp, "ticksPerFrameCap", g.TicksPerFrameCap);
            t.Limits = lim;
        }
    }
}
