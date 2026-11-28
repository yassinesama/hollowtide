using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads what a tower is fed and what a shot does: its upgrade ladder, feeds, effects, damage kinds and materials.
    public sealed partial class GameContent
    {
        /// <summary>
        /// A row's upgrade ladder, its "tiers": each step's name, "price", what a tower's "rateScale", "damageScale" and "rangeScale" are from
        /// then on, its health ("hp": that many, or "hpScale": times what it had), its "model", the "material" it turns the building into
        /// ("stone", "iron"; such a step takes the game's stone or iron health scale and fire level unless it writes "hpScale" or
        /// "unlockLevel"). Null: no ladder. The keys of the two old ladders are refused: one ladder, one place.
        /// </summary>
        static TowerTier[] ReadTiers(GameTables t, string name, JObject b)
        {
            foreach (string old in new[] { "stoneUpgradeCost", "ironUpgradeCost", "levelDamage", "levelRange", "levelRate" })
                if (b[old] != null) throw new ContentException($"{name}: \"{old}\" is the old upgrade ladder; write the step in \"tiers\"");
            if (!(b["tiers"] is JArray tiers) || tiers.Count == 0) return null;
            var list = new TowerTier[tiers.Count];
            for (int ti = 0; ti < tiers.Count; ti++)
            {
                var tr = (JObject)tiers[ti];
                list[ti] = new TowerTier
                {
                    Name = J.S(tr, "name") ?? ("tier" + (ti + 1)), Model = J.S(tr, "model"), Cost = CostOf(t, tr["price"] ?? tr["cost"]),
                    RateScale = J.F(tr, "rateScale", 1f), DamageScale = J.F(tr, "damageScale", 1f), RangeScale = J.F(tr, "rangeScale", 1f),
                    Hp = J.F(tr, "hp", 0f), HpScale = J.F(tr, "hpScale", 0f), StockScale = J.F(tr, "stockScale", 0f), UnlockLevel = J.I(tr, "unlockLevel", -1),
                    Material = J.S(tr, "material") == null ? (byte)0 : MaterialOf(J.S(tr, "material"), Materials.Wood),
                };
                if (J.S(tr, "material") != null && list[ti].Material == Materials.Wood) throw new ContentException($"{name} tier {list[ti].Name}: material is stone or iron, not {J.S(tr, "material")}");
            }
            return list;
        }

        /// <summary>A tower's feeds (one way of shooting per item it takes) and which it uses first.</summary>
        static void ReadTowerFeeds(GameTables t, GameBuildingKind bk, string name, JObject b, bool[] itemAllowed)
        {
            bk.FeedByItem = new ShotKind[t.Items.Count];
            bk.Vs = Vs(t, b["vs"], null);   // rules 58: the tower's own, kept for the readers outside the rules (Catalog)
            var priority = new List<int>();
            if (b["feedPriority"] is JArray fp)
                foreach (var x in fp) { int it = t.Items.Find((string)x); if (it >= 0) priority.Add(it); }
            if (b["feeds"] is JObject feeds)
                foreach (var f in feeds.Properties())
                {
                    int item = t.Items.Find(f.Name);
                    if (item < 0) throw new ContentException($"{name} feeds on unknown item {f.Name}");
                    if (!itemAllowed[item]) continue;
                    bk.FeedByItem[item] = Feed(t, (JObject)f.Value, "buildings.json " + name + " feeds." + f.Name);
                    bk.FeedByItem[item].Vs = Vs(t, ((JObject)f.Value)["vs"], bk.Vs); bk.FeedByItem[item].Item = item;   // rules 58: the feed's own, else the tower's; rules 136: the ammo it is
                }
            // feedPriority from content, best first; without it, the feeds in the order they are written (the last is the best,
            // since content lists plain arrows, then iron, then fire).
            if (priority.Count == 0 && b["feeds"] is JObject fo)
            {
                var names = new List<string>();
                foreach (var f in fo.Properties()) names.Add(f.Name);
                for (int i = names.Count - 1; i >= 0; i--) { int it = t.Items.Find(names[i]); if (it >= 0 && bk.FeedByItem[it] != null) priority.Add(it); }
            }
            priority.RemoveAll(it => bk.FeedByItem[it] == null);
            bk.FeedPriority = priority.ToArray();
        }

        static DamageKind Damage(string name, string where)
        {
            if (!DamageKinds.TryParse(name, out var k)) throw new ContentException($"{where}: unknown damage kind {name}");
            return k;
        }

        static OnHit Effect(string name, out bool pierce)
        {
            pierce = false;
            switch (name)
            {
                case null: return OnHit.None;
                case "burn": return OnHit.Burn;
                case "slow": return OnHit.Slow;
                case "freeze": return OnHit.Freeze;
                case "stun": return OnHit.Stun;
                case "pierce": pierce = true; return OnHit.None;
                default: throw new ContentException("unknown effect " + name);
            }
        }

        /// <summary>19 Nov, rules 58: a "vs" block as a multiplier per monster class (1 where not listed); fallback when there is no block.</summary>
        /// <summary>19 Nov night, rules 64: a "material" word (wood, stone, iron), else the fallback.</summary>
        static byte MaterialOf(string name, byte fallback) { int i = name == null ? -1 : Array.IndexOf(Materials.Names, name); return i >= 0 ? (byte)i : fallback; }

        static float[] Vs(Tables t, JToken v, float[] fallback)
        {
            if (!(v is JObject o)) return fallback;
            var a = new float[t.EnemyClasses.Count];
            for (int i = 0; i < a.Length; i++) a[i] = 1f;
            foreach (var p in o.Properties()) { int ci = t.EnemyClasses.IndexOf(p.Name); if (ci >= 0) a[ci] = (float)p.Value; }
            return a;
        }

        static ShotKind Feed(Tables t, JObject f, string where)
        {
            string proj = J.S(f, "projectile");
            var s = new GameShotKind
            {
                WritesShotsPerItem = f["shotsPerItem"] != null, WritesDamage = f["damage"] != null,
                Projectile = proj == null ? -1 : t.Projectiles.Add(proj),
                Damage = J.F(f, "damage", 1), ShotsPerSecond = J.F(f, "shotsPerSecond", 1),
                DamageKind = Damage(J.S(f, "damageKind") ?? "physical", where),
                Effect = Effect(J.S(f, "effect"), out bool pierce),
                EffectSeconds = J.F(f, "effectSeconds", 2), Splash = Len(f, "splashRadius", 0),
                ConeDegrees = J.F(f, "coneDegrees", 0), Chain = J.I(f, "chain", 0), PierceCount = Math.Max(1, J.I(f, "pierceCount", 1)), PierceAir = Math.Max(0, J.I(f, "pierceAir", 0)), CracksDome = J.B(f, "cracksDome", false), Skims = J.B(f, "skims", false), FullUpToHp = J.F(f, "fullUpToHp", 0),
                ShotsPerItem = Math.Max(1, J.I(f, "shotsPerItem", 1)), StoreMax = J.I(f, "storeMax", 0),
            };
            s.ArmorPierce = pierce;
            s.ProjectileSpeed = proj == null ? 0 : Speed(f, where); ReadShotNeeds(s, f, where);
            ReadEffectNumbers(s, f);
            return s;
        }

        /// <summary>
        /// The effect's own numbers, when content gives them: burnDamagePerSecond, burnSeconds, slowFactor (0.6 means 60 percent speed),
        /// slowSeconds, freezeSeconds, stunSeconds. Missing ones fall back to effectSeconds, half the hit's damage per second for a burn,
        /// and 0.5 for a slow.
        /// </summary>
        static void ReadEffectNumbers(ShotKind s, JObject f)
        {
            switch (s.Effect)
            {
                case OnHit.Burn: s.EffectAmount = J.F(f, "burnDamagePerSecond", 0); s.EffectSeconds = J.F(f, "burnSeconds", s.EffectSeconds); break;
                case OnHit.Slow: s.EffectAmount = J.F(f, "slowFactor", 0); s.EffectSeconds = J.F(f, "slowSeconds", s.EffectSeconds); break;
                case OnHit.Freeze: s.EffectSeconds = J.F(f, "freezeSeconds", s.EffectSeconds); break;
                case OnHit.Stun: s.EffectSeconds = J.F(f, "stunSeconds", s.EffectSeconds); break;
            }
        }
    }
}
