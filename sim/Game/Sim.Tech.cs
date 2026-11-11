using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // The ember tree (DESIGN.md, 8 Nov evening, "The ember tree"): one ember per Hearthfire level from EmbersFromLevel, spent with Research(id) on a
    // technology of tech.json, a tier at a time per column. Its effect holds for the rest of the run. A save is its command log, so Research saves itself.
    public sealed partial class Sim
    {
        internal readonly List<string> researched = new List<string>();

        /// <summary>The technologies bought so far, in the order bought.</summary>
        public IReadOnlyList<string> Researched => researched;

        /// <summary>Embers earned so far: one per Hearthfire level from EmbersFromLevel (level 2 gives the first).</summary>
        public int EmbersEarned => Math.Max(0, hearthfireLevel - Content.EmbersFromLevel + 1);

        /// <summary>Embers to spend now.</summary>
        public int Embers => EmbersEarned - researched.Count;

        internal TechKind FindTech(string id)
        {
            foreach (var t in Content.Techs) if (t.Id == id) return t;
            return null;
        }

        /// <summary>Why a technology cannot be bought now, or null: unknown_kind, already, locked (a lower tier of its column not bought yet), no_ember.</summary>
        public string ResearchWhy(string id)
        {
            var t = FindTech(id);
            if (t == null) return Reasons.UnknownKind;
            if (researched.Contains(id)) return Reasons.Already;
            foreach (var o in Content.Techs)
                if (o.Column == t.Column && o.Tier < t.Tier && !researched.Contains(o.Id)) return Reasons.Locked;
            if (Embers <= 0) return Reasons.NoEmber;
            return null;
        }

        Result DoResearch(Research c, bool apply)
        {
            string why = ResearchWhy(c.Id);
            if (why != null) return Result.Fail(why);
            if (!apply) return Result.Success;
            researched.Add(c.Id);
            ApplyTech();
            events.Add((int)EventType.Researched, 0, Content.Techs.IndexOf(FindTech(c.Id)), Embers, 0, Map.Hearthfire);
            return Result.Success;
        }

        /// <summary>The sum (or product, for the multipliers) of every bought technology's amount for one effect; none bought: the given default.</summary>
        float TechAmount(string effect, float none, bool multiply)
        {
            float v = none;
            bool any = false;
            foreach (var id in researched)
            {
                var t = FindTech(id);
                if (t == null || t.Effect != effect) continue;
                v = any ? (multiply ? v * t.Amount : v + t.Amount) : t.Amount;
                any = true;
            }
            return v;
        }

        /// <summary>The hero carries this many per column: heroCarry's new total, or his own.</summary>
        internal int HeroStackMax => researched.Count == 0 ? Content.Hero.StackMax : Math.Max(Content.Hero.StackMax, (int)TechAmount(TechEffects.HeroCarry, Content.Hero.StackMax, false));

        float HeroRespawnScale => researched.Count == 0 ? 1f : TechAmount(TechEffects.HeroRespawnMul, 1f, true);
        float TreeRegrowScale => researched.Count == 0 ? 1f : TechAmount(TechEffects.TreeRegrowMul, 1f, true);
        float BeltTechScale => researched.Count == 0 ? 1f : 1f + TechAmount(TechEffects.BeltSpeedPct, 0f, false) / 100f;

        /// <summary>The hero's bow with the ember tree's damage on it (Content.BowShot itself is shared and never changed).</summary>
        ShotKind heroBow;

        /// <summary>Puts every bought technology into the world and the hero. Run after each Research; with none bought it leaves everything as content says.</summary>
        void ApplyTech()
        {
            var w = World;
            w.ShotDamageScale = 1f + TechAmount(TechEffects.ArrowDamagePct, 0f, false) / 100f;
            w.TowerRangeAdd = TechAmount(TechEffects.TowerRangeAdd, 0f, false) * GameContent.TileSize;
            w.ReloadScale = Math.Max(0.05f, 1f - TechAmount(TechEffects.TowerReloadPct, 0f, false) / 100f);
            w.AirShotsPerShot = Math.Max(1, (int)TechAmount(TechEffects.BallistaBoltsPerShot, 1f, false));
            w.RefinerSpeedScale = 1f + TechAmount(TechEffects.RefinerSpeedPct, 0f, false) / 100f;
            w.ExtractSpeedScale = 1f + TechAmount(TechEffects.MineSpeedPct, 0f, false) / 100f;
            w.LeadShot = TechAmount(TechEffects.CatapultLeadShot, 0f, false) > 0;
            if (w.ScaledProjectiles.Length != Content.Tables.Projectiles.Count)
            {
                // Arrows and bolts, by their projectile's name (arrow, stoneArrow, fireArrow, bolt, ironBolt...).
                w.ScaledProjectiles = new bool[Content.Tables.Projectiles.Count];
                for (int i = 0; i < w.ScaledProjectiles.Length; i++)
                {
                    string n = Content.Tables.Projectiles[i].ToLowerInvariant();
                    w.ScaledProjectiles[i] = n.Contains("arrow") || n.Contains("bolt");
                }
            }
            w.BeltSpeedScale = Season.BeltSpeedScale * BeltTechScale;
            w.RegrowMultiplier = Season.RegrowMultiplier * TreeRegrowScale;
            float bowMul = TechAmount(TechEffects.HeroBowDamageMul, 1f, true);
            heroBow = Content.BowShot.Copy();
            heroBow.Damage = Content.BowShot.Damage * bowMul;
            ApplyHeroSpeed();
            ApplyWeapon();
        }

        void ApplyHeroSpeed()
        {
            if (!HeroSlot(out int s)) return;
            World.Units.speed[s] = Content.Hero.Speed * (1f + TechAmount(TechEffects.HeroSpeedPct, 0f, false) / 100f);
        }
    }
}
