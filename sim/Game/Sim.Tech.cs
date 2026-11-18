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

        /// <summary>
        /// Embers earned so far: EmbersPerLevel per Hearthfire level from EmbersFromLevel (level 2 gives the first), and from the tree of 18 Nov
        /// EmbersPerNight at each dawn after a night survived and EmbersFirstBoss once the first boss falls.
        /// </summary>
        public int EmbersEarned => Math.Max(0, hearthfireLevel - Content.EmbersFromLevel + 1) * Content.EmbersPerLevel + nightsSurvived * Content.EmbersPerNight + (firstBossDown ? Content.EmbersFirstBoss : 0);

        /// <summary>18 Nov: the first boss has fallen (its ember).</summary>
        [SaveAdded(15)] internal bool firstBossDown;

        /// <summary>Embers to spend now (a row's Cost each).</summary>
        public int Embers
        {
            get
            {
                int spent = 0;
                foreach (var id in researched) { var t = FindTech(id); spent += t != null ? Math.Max(0, t.Cost) : 1; }
                return EmbersEarned - spent;
            }
        }

        /// <summary>The side picked in this fork, or null.</summary>
        public string SidePicked(string fork)
        {
            foreach (var id in researched) { var t = FindTech(id); if (t != null && t.Fork == fork && t.Side != null) return t.Side; }
            return null;
        }

        void WatchFirstBoss(int from)
        {
            var span = events.Span;
            for (int i = from; i < span.Length; i++)
                if (span[i].Type == CoreEvents.Died && span[i].Other == 1 && span[i].Kind >= 0 && span[i].Kind < Content.Tables.Enemies.Count && Content.Tables.Enemies[span[i].Kind].Boss) { firstBossDown = true; return; }
        }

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
            if (t.Branch == null)
            {
                foreach (var o in Content.Techs)
                    if (o.Branch == null && o.Column == t.Column && o.Tier < t.Tier && !researched.Contains(o.Id)) return Reasons.Locked;
            }
            else
            {
                // 18 Nov, the tree: another side of its fork bought locks it; what it requires (and the whole side picked in a fork) comes first.
                if (t.Fork != null) { string picked = SidePicked(t.Fork); if (picked != null && picked != t.Side) return Reasons.Locked; }
                if (t.Requires != null) foreach (var r in t.Requires) if (!researched.Contains(r)) return Reasons.NeedsFirst;
                if (t.RequiresSideOf != null)
                {
                    string side = SidePicked(t.RequiresSideOf);
                    if (side == null) return Reasons.NeedsFirst;
                    foreach (var o in Content.Techs) if (o.Fork == t.RequiresSideOf && o.Side == side && !researched.Contains(o.Id)) return Reasons.NeedsFirst;
                }
            }
            if (Embers < Math.Max(1, t.Cost)) return Reasons.NoEmber;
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
            // 18 Nov, the tree: damage and reload boosts per tower family (a row with no family: every tower).
            float[] dmg = null, rel = null;
            foreach (var id in researched)
            {
                var t = FindTech(id);
                if (t == null || (t.Effect != TechEffects.TowerDamagePct && !(t.Effect == TechEffects.TowerReloadPct && t.Family != null))) continue;
                var arr = t.Effect == TechEffects.TowerDamagePct ? (dmg ??= Ones()) : (rel ??= Ones());
                for (int k = 0; k < arr.Length; k++)
                {
                    var bk = Content.Tables.Buildings[k];
                    if (bk.Role != BuildingRole.Tower || (t.Family != null && bk.Family != t.Family)) continue;
                    arr[k] = t.Effect == TechEffects.TowerDamagePct ? arr[k] + t.Amount / 100f : Math.Max(0.05f, arr[k] - t.Amount / 100f);
                }
            }
            w.KindDamageScale = dmg; w.KindReloadScale = rel;
            w.TowerRangeAdd = TechAmount(TechEffects.TowerRangeAdd, 0f, false) * GameContent.TileSize;
            w.ReloadScale = Math.Max(0.05f, 1f - FamilyLess(TechEffects.TowerReloadPct) / 100f);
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

        float[] Ones() { var a = new float[Content.Tables.Buildings.Count]; for (int i = 0; i < a.Length; i++) a[i] = 1f; return a; }

        /// <summary>The sum of an effect's amounts over bought rows with no family (every tower).</summary>
        float FamilyLess(string effect)
        {
            float v = 0;
            foreach (var id in researched) { var t = FindTech(id); if (t != null && t.Effect == effect && t.Family == null) v += t.Amount; }
            return v;
        }

        /// <summary>18 Nov, the tree: a number some row sets outright (the largest bought), or the given one.</summary>
        internal float TechAtLeast(string effect, float own)
        {
            foreach (var id in researched) { var t = FindTech(id); if (t != null && t.Effect == effect) own = Math.Max(own, t.Amount); }
            return own;
        }

        void ApplyHeroSpeed()
        {
            if (!HeroSlot(out int s)) return;
            World.Units.speed[s] = Content.Hero.Speed * (1f + TechAmount(TechEffects.HeroSpeedPct, 0f, false) / 100f);
        }
    }
}
