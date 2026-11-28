using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/enemies.json: each enemy row, what it takes, whom it targets and what it prefers.
    public sealed partial class GameContent
    {
        /// <summary>The enemy kind marked guardsRift: one sits on each rift and its death closes that rift. -1 when none at this ring.</summary>
        public int RiftGuardKind = -1;

        /// <summary>Every enemy row of the ring, as its typed kind.</summary>
        static void ReadEnemies(ContentSet c, GameContent g, GameTables t, int maxRing)
        {
            foreach (var p in c.Enemies.Properties())
            {
                var e = (JObject)p.Value;
                if (J.I(e, "ring", 1) > maxRing) continue;
                var k = new GameEnemyKind
                {
                    Name = p.Name, Hp = J.F(e, "hp", 10), Speed = Len(e, "speed", 3), Damage = J.F(e, "damage", 1),
                    AttacksPerSecond = J.F(e, "attacksPerSecond", 1), Armor = J.F(e, "armor", 0),
                    Radius = Len(e, "size", 0.8f) * 0.5f, SeeksWeakSpot = J.B(e, "seeksWeakSpot", false), Flies = J.B(e, "flies", false), Ethereal = J.B(e, "ethereal", false), Climbs = J.B(e, "climbs", false),
                    AttackRange = Len(e, "range", Len(e, "attackRange", Len(e, "reach", 1.0f))), // metres beyond its own edge; default contact
                    WindupSeconds = J.F(e, "windupSeconds", 0),
                    Stationary = J.B(e, "stationary", false), Targets = Target(J.S(e, "targets"), p.Name),
                    IgnitesOnTouch = J.B(e, "ignitesOnTouch", false), FreezesTowerSeconds = J.F(e, "freezesTowerSeconds", 0), FreezeAuraRadius = Len(e, "freezeAuraRadius", 3f),
                    Boss = J.B(e, "boss", false), Breaker = Behaviour(J.S(e, "behaviour"), p.Name),
                    FreezeOncePerTower = J.B(e, "freezeOncePerTower", false),
                    // The four bosses (DESIGN.md, 7 Nov): each key absent means off.
                    LeapsWallLevel = J.I(e, "leapsWallLevel", 0), LeapSeconds = J.F(e, "leapSeconds", 1),
                    // The 8 Nov rules: each boss breaks a basic base its own way.
                    BreathEverySeconds = J.F(e, "breathEverySeconds", 12), BreathLength = Len(e, "breathTiles", 0), BreathHalfAngle = J.F(e, "breathDegrees", 60) * 0.5f,
                    BreathBurnSeconds = J.F(e, "breathBurnSeconds", 6), BreathBurnPerSecond = J.F(e, "breathBurnPerSecond", 0), BreathStoneScale = J.F(e, "breathStoneScale", 0.1f),
                    BreathUnitBurnPerSecond = J.F(e, "breathUnitBurnPerSecond", 0), ChargeThrow = Len(e, "chargeThrowTiles", 0), ChargeTrampleDamage = J.F(e, "chargeTrampleDamage", 0),
                    SmashEverySeconds = J.F(e, "smashEverySeconds", 0), SmashRadius = Len(e, "smashTiles", 0), SmashDamage = J.F(e, "smashDamage", 0), SmashKillsUnits = J.B(e, "smashKillsUnits", false),
                    ChargeWithin = Len(e, "chargeWithinTiles", 0), ChargeSpeedScale = J.F(e, "chargeSpeedScale", 2), ChargeDamage = J.F(e, "chargeDamage", 0), ChargeRecoverySeconds = J.F(e, "chargeRecoverySeconds", 3), ChargeBackOff = Len(e, "chargeBackOffTiles", 0),
                    IgnoresTowers = J.B(e, "ignoresTowers", false),
                };
                if (J.B(e, "onlyTowersHurt", false)) { k.TakesFromUnits = 0f; k.TakesFromOther = 0f; }
                if (J.B(e, "guardsRift", false)) { k.Stationary = true; if (g.RiftGuardKind < 0) g.RiftGuardKind = t.Enemies.Count; }
                for (int d = 0; d < DamageKinds.Count; d++) k.DamageMultiplier[d] = 1f;
                if (e["weakTo"] is JObject weak) foreach (var w in weak.Properties()) k.DamageMultiplier[(int)Damage(w.Name, p.Name)] *= (float)w.Value;
                if (e["resist"] is JObject res) foreach (var r in res.Properties()) k.DamageMultiplier[(int)Damage(r.Name, p.Name)] *= Math.Max(0f, 1f - (float)r.Value);
                k.DamageToBuildings = J.F(e, "damageToBuildings", -1);
                k.WallDamageScale = J.F(e, "wallDamageScale", 1f); k.HurtFloor = J.F(e, "hurtFloor", 0f);
                k.DomeRadius = Len(e, "domeRadiusTiles", 0); k.DomeCapacity = J.I(e, "domeCapacity", 0); k.DomeGather = Len(e, "domeGatherTiles", 0); k.DomeCrackSeconds = J.F(e, "domeCrackSeconds", 3f);
                if (k.DomeGather <= 0) k.DomeGather = k.DomeRadius * 3f;
                k.PileClimbs = J.B(e, "pileClimbs", false); k.ClimbSeconds = J.F(e, "climbSeconds", 1f);
                k.BlastRadius = Len(e, "blastRadiusTiles", 0); k.BlastDamage = J.F(e, "blastDamage", 0); k.BlastWallDamage = J.F(e, "blastWallDamage", 0); k.FuseSeconds = J.F(e, "fuseSeconds", 1f);
                k.ClubReach = J.F(e, "clubReachTiles", 0f) * TileSize;
                k.KeepApart = J.F(e, "keepApartTiles", 0f) * TileSize;
                k.SiegeWalls = J.B(e, "siegeWalls", false); k.BreathSweepDegrees = J.F(e, "breathSweepDegrees", 0); k.BreathReachUpMetres = J.F(e, "breathReachUpMetres", 0);
                if (e["vsMaterial"] is JObject vm) { k.VsMaterial = new float[] { 1f, 1f, 1f }; foreach (var m in vm.Properties()) { int mi = Array.IndexOf(Materials.Names, m.Name); if (mi >= 0) k.VsMaterial[mi] = (float)m.Value; } }
                if (J.S(e, "class") is string cls) { int ci = t.EnemyClasses.IndexOf(cls); if (ci < 0) { ci = t.EnemyClasses.Count; t.EnemyClasses.Add(cls); } k.Class = ci; }
                // A ranged enemy's own arrow (feel, 8 Nov): its row's "projectile" (23 Nov, audit: no name typed here any more, the row names it).
                string own = J.S(e, "projectile");
                if (own != null)
                {
                    int pi = t.Projectiles.Add(own);
                    k.Shot = new GameShotKind { Projectile = pi, Damage = k.DamageToBuildings >= 0 ? k.DamageToBuildings : k.Damage, ShotsPerSecond = k.AttacksPerSecond, ProjectileSpeed = Speed(e, "enemies.json " + p.Name), Splash = Len(e, "splashTiles", 0), SplashBurns = J.B(e, "splashBurns", false) };   // rules 99: "splashTiles", what round where it lands is hurt too
                }
                if (e["dives"] is JObject dive)
                {
                    k.DiveEverySeconds = J.F(dive, "everySeconds", 6);
                    k.DiveTakes = Math.Max(1, J.I(dive, "takesItems", 1));
                    if (dive["targets"] is JArray dt)
                        foreach (var v in dt)
                        {
                            string what = (string)v;
                            if (what == "belt") k.DiveBelts = true;
                            else if (what == "refiner") k.DiveRefiners = true;
                            else throw new ContentException($"{p.Name}: dives targets are belt and refiner, not {what}");
                        }
                }
                switch (J.S(e, "swims"))
                {
                    case null: break;
                    case "also": k.Swims = 1; break;
                    case "only": k.Swims = 2; break;
                    default: throw new ContentException($"{p.Name}: swims is \"also\" or \"only\", not {J.S(e, "swims")}");
                }
                if (e["shield"] is JObject shield)
                {
                    k.ShieldArcDegrees = J.F(shield, "arcDegrees", 180);
                    k.ShieldFrontTakes = Math.Max(0f, Math.Min(1f, J.F(shield, "frontTakes", 0)));
                    k.ShieldBackTakes = Math.Max(0f, J.F(shield, "backTakes", 1));
                    if (shield["blocks"] is JArray blocks) foreach (var bk in blocks) k.ShieldBlocks |= 1 << (int)Damage((string)bk, p.Name + " shield");
                }
                k.ShieldBurns = J.B(e, "shieldBurns", false);
                k.Rank = J.I(e, "rank", -1);   // 17 Nov, right of way
                k.NoStagger = J.B(e, "noStagger", false); k.FinishesBlow = J.B(e, "finishesBlow", false);
                k.FireArrowEverySeconds = J.F(e, "fireArrowEverySeconds", 0);
                k.FireArrowDamage = J.F(e, "fireArrowDamage", 0);
                k.RaiseEverySeconds = J.F(e, "raiseEverySeconds", 0);
                k.RaiseRadius = Len(e, "raiseRadius", 6);
                k.SummonEverySeconds = J.F(e, "summonEverySeconds", 0);
                k.HoldsPhase = J.B(e, "holdsNight", false);
                if (e["immune"] is JArray imm) foreach (var i in imm) k.DamageMultiplier[(int)Damage((string)i, p.Name)] = 0f;
                k.Ring = J.I(e, "ring", 1); ReadEnemyNeeds(k, e, "enemies.json " + p.Name);
                t.Enemies.Add(k);
            }
        }

        /// <summary>What an enemy row says of other enemies and of items (on death, summons, junk, throws, spawns): read once every kind is known.</summary>
        static void LinkEnemies(ContentSet c, GameTables t)
        {
            foreach (var p in c.Enemies.Properties())
            {
                int ki = t.FindEnemy(p.Name);
                if (ki < 0) continue;
                if (p.Value["onDeath"] is JObject od)
                {
                    t.Enemies[ki].OnDeathKind = t.FindEnemy(J.S(od, "enemy"));
                    if (t.Enemies[ki].OnDeathKind < 0) throw new ContentException($"{p.Name}: onDeath names an unknown enemy {J.S(od, "enemy")}");
                    t.Enemies[ki].OnDeathCount = J.I(od, "count", 1);
                }
                LinkSummonAtLife(c, t, ki, p.Value, p.Name);                  // rules 139: by life, when idle, raisable (Content.SummonAtLife.cs)
                if (p.Value["summons"] is JArray sl)                          // the necromancer's calls, in order; one outside the run's ring is left out
                {
                    var list = new List<int>();
                    var life = new List<float>(); var damage = new List<float>(); var speed = new List<float>();
                    ReadSummonList(c, t, sl, p.Name, list, life, damage, speed);   // 26 Nov: a plain name, or {"enemy", "life", "damage", "speed"} all written
                    t.Enemies[ki].Summons = list.ToArray();
                    t.Enemies[ki].SummonLife = life.ToArray(); t.Enemies[ki].SummonDamage = damage.ToArray(); t.Enemies[ki].SummonSpeed = speed.ToArray();
                }
                if (p.Value["throwsJunk"] is JObject tj)
                {
                    var jk = t.Enemy(ki);
                    jk.JunkItem = t.Items.Find(J.S(tj, "item") ?? "");
                    if (jk.JunkItem < 0) throw new ContentException($"{p.Name}: throwsJunk names an unknown item {J.S(tj, "item")}");
                    jk.JunkEverySeconds = J.F(tj, "everySeconds", 4f); jk.JunkRange = J.F(tj, "rangeTiles", 8f) * TileSize; jk.JunkCount = Math.Max(1, J.I(tj, "count", 1));
                }
                if (p.Value["throws"] is JObject th)
                {
                    var tk = t.Enemies[ki];
                    tk.ThrowsKind = t.FindEnemy(J.S(th, "enemy"));
                    tk.LoadReachTiles = J.F(th, "loadReachTiles", 3f); tk.ThrowLandDamage = J.F(th, "landDamage", 0f); tk.ThrowLandRadiusTiles = J.F(th, "landRadiusTiles", 1.5f);
                    tk.EscortWaitSeconds = Need(th, "escortWaitSeconds", p.Name + " throws"); tk.ThrowLifeLoss = J.F(th, "lifeLoss", 0.5f); tk.ThrowScatterTiles = J.F(th, "scatterTiles", 1.5f); tk.ThrowFlightSeconds = J.F(th, "flightSeconds", 1.5f);
                }
                if (!(p.Value["spawns"] is JObject sp)) continue;
                var k = t.Enemies[ki];
                k.SpawnsKind = t.FindEnemy(J.S(sp, "enemy"));
                k.SpawnEverySeconds = J.F(sp, "everySeconds", 3);
                k.SpawnsCount = J.I(sp, "count", 1);
            }
        }

        /// <summary>Every unit row of the ring.</summary>
        /// <summary>22 Nov, rules 98: each enemy row's "takes" (EnemyKind.TakesFromTowers and the rest), read once the unit kinds are known.</summary>
        static void ReadTakes(ContentSet c, GameTables t)
        {
            foreach (var p in c.Enemies.Properties())
            {
                int ek = t.FindEnemy(p.Name);
                if (ek < 0 || !(((JObject)p.Value)["takes"] is JObject takes)) continue;
                var k = t.Enemies[ek];
                foreach (var share in takes.Properties())
                {
                    float v = (float)share.Value;
                    if (v < 0) throw new ContentException($"enemy {p.Name} takes {share.Name} {v}: a share is 0 or more");
                    if (share.Name == "towers") k.TakesFromTowers = v;
                    else if (share.Name == "units") k.TakesFromUnits = v;
                    else if (share.Name == "other") k.TakesFromOther = v;
                    else
                    {
                        int uk = t.FindUnit(share.Name);
                        if (uk < 0) throw new ContentException($"enemy {p.Name} takes names {share.Name}: towers, units, other or a unit kind");
                        if (k.TakesFromUnitKind == null) { k.TakesFromUnitKind = new float[t.Units.Count]; for (int i = 0; i < t.Units.Count; i++) k.TakesFromUnitKind[i] = float.NaN; }
                        k.TakesFromUnitKind[uk] = v;
                    }
                }
            }
        }

        /// <summary>19 Nov, rules 52: "prefers", building names a shooter takes first.</summary>
        static void ReadPrefers(ContentSet c, GameTables t)
        {
            foreach (var ek in t.Enemies)
            {
                if (!(c.Enemies[ek.Name] is JObject er) || !(er["prefers"] is JArray pr)) continue;
                var list = new List<int>();
                foreach (var n in pr) { int bi = t.FindBuilding((string)n); if (bi >= 0) list.Add(bi); }
                ek.Prefers = list.ToArray();
            }
        }

        static bool Behaviour(string name, string where)
        {
            switch (name)
            {
                case null: case "walker": return false;
                case "breaker": return true;
                default: throw new ContentException($"{where}: unknown behaviour {name} (walker, breaker)");
            }
        }

        static EnemyTarget Target(string name, string where)
        {
            switch (name)
            {
                case null: case "hearthfire": return EnemyTarget.Goal;
                case "extractor": return EnemyTarget.Extractors;
                case "units": return EnemyTarget.Units;
                case "nearest_building": return EnemyTarget.AnyBuilding;
                case "none": return EnemyTarget.Nothing;
                case "tower_or_refiner": return EnemyTarget.TowerOrRefiner;
                case "least_guarded": return EnemyTarget.LeastGuarded;
                case "walls": return EnemyTarget.Walls; case "stocks": return EnemyTarget.Stocks;   // rules 107; rules 133 the hoard rat
                default: throw new ContentException($"{where}: unknown targets value {name} (hearthfire, extractor, units, nearest_building, tower_or_refiner, least_guarded, walls, stocks, none)");
            }
        }
    }
}
