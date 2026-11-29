#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One item on the core's bill: how many it asks and how many of those the pile holds now.</summary>
    /// <summary>
    /// One line of the core's bill: the item, how many, how many the pile holds toward it. On the wood line (planks pay for wood, 8 Nov evening)
    /// Delivered counts the spare planks too, each worth two wood (11 Nov); since one wood (16 Nov) there are none.
    /// </summary>
    /// <summary>
    /// What a maker or barracks is doing (the card, 8 Nov night): the recipe it works (index in its kind's recipes, -1 idle), the unit kind that recipe
    /// makes (-1 for items), how far along (0 to 1), and why it waits when idle.
    /// </summary>
    public struct JobView { public int Recipe, UnitKind; public float Progress; public StallReason Stall; }

    /// <summary>
    /// 10 Nov, the maker card: one line per recipe. Item is its first output (-1 for a unit), Unit its unit kind (-1 for items), Progress 0 to 1 while it
    /// cooks (Running), Short how many items it still lacks to start (0: ready or running), ShortItem the first item it lacks (-1 none) and ShortOfItem
    /// how many of that one ("waiting for coal"), Queued (a barracks) how many more of this unit the stock on
    /// hand makes, at most its queue (5).
    /// </summary>
    public struct MakeLine { public int Recipe, Item, Unit; public float Progress; public bool Running; public int Short; public int ShortItem, ShortOfItem; public int Queued;
        /// <summary>11 Nov: what this recipe makes a minute (items, or units for a barracks) with the bought boosts, and without them.</summary>
        public float PerMinute, BasePerMinute; }

    /// <summary>11 Nov: a bought technology that boosts this building now: its id, its effect (tech.json) and its amount.</summary>
    public struct BoostLine { public string TechId, Effect; public float Amount; }

    /// <summary>
    /// 11 Nov, a building's numbers with the bought boosts and without them (Plain). A maker: PerMinute for its running (or first) recipe;
    /// an extractor: items a minute from the node it works; a tower: ShotsPerMinute and Range for the ammo it holds (or its first), and
    /// DamageScale (1 when no boost touches its shots). Zero where it does not apply.
    /// </summary>
    public struct BuildingRates { public float PerMinute, PlainPerMinute, ShotsPerMinute, PlainShotsPerMinute, Range, PlainRange, DamageScale; }

    /// <summary>One stock line on the maker card: an item, how many it holds, the most it holds.</summary>
    public struct StockLine { public int Item, Count, Cap; }

    /// <summary>An item a waiting maker still lacks for its nearest recipe, and how many short.</summary>
    public struct ItemShort { public int Item, Short; }

    /// <summary>One line of a building card: an item, how many it made and how many it used over the last minute.</summary>
    /// <summary>
    /// Per item, made and used per minute: live over the last minute, and (16 Nov, Yassine: "the theoretical one when it is at full speed") rated,
    /// what it makes or eats a minute working without pause in its state now (kind, level, node, techs, its recipe's cycle).
    /// </summary>
    public struct ItemRate
    {
        public int Item; public float MadePerMinute, NeededPerMinute, RatedMadePerMinute, RatedNeededPerMinute;
        /// <summary>28 Nov, FTT-501: the rated figures after its next upgrade step (World.NextStepPaceRatio); 0 at the top of its ladder, and for a tower.</summary>
        public float NextRatedMadePerMinute, NextRatedNeededPerMinute;
    }

    public sealed partial class State
    {
        /// <summary>
        /// The building card (8 Nov evening): per item, what this building made and used over the last minute (six 10 s buckets). Into is cleared
        /// and filled with the items that moved; nothing allocated once the list has grown.
        /// </summary>
        public void BuildingStats(in Building b, List<ItemRate> into)
        {
            into.Clear();
            if (b.ShotBuckets == null) { Rated(b, into); return; }   // nothing counted yet: the rated figures alone
            int n = World.RateBuckets;
            for (int item = 0; item < t.Items.Count; item++)
            {
                int made = LastMinute(b.MadeBuckets, item * n, b.RateBucket), used = LastMinute(b.UsedBuckets, item * n, b.RateBucket);
                if (made > 0 || used > 0) into.Add(new ItemRate { Item = item, MadePerMinute = made, NeededPerMinute = used });
            }
            Rated(b, into);
        }

        /// <summary>16 Nov: every item this building can make or eat, with its rated rate a minute at full speed, into the list (merged by item).</summary>
        void Rated(in Building b, List<ItemRate> into)
        {
            var w = sim.World;
            var k = t.Buildings[b.Kind];
            // what the next step multiplies this building's pace by (FTT-501); a tower's figures are its shots, not on this ladder of pace
            float next = k.Role == BuildingRole.Tower ? 0f : w.NextStepPaceRatio(b, giving: k.Role == BuildingRole.Unloader);
            void Add(int item, float made, float needed)
            {
                if (item < 0) return;
                for (int i = 0; i < into.Count; i++)
                    if (into[i].Item == item)
                    {
                        var r = into[i];
                        r.RatedMadePerMinute = Math.Max(r.RatedMadePerMinute, made); r.RatedNeededPerMinute = Math.Max(r.RatedNeededPerMinute, needed);
                        r.NextRatedMadePerMinute = Math.Max(r.NextRatedMadePerMinute, made * next); r.NextRatedNeededPerMinute = Math.Max(r.NextRatedNeededPerMinute, needed * next);
                        into[i] = r; return;
                    }
                into.Add(new ItemRate { Item = item, RatedMadePerMinute = made, RatedNeededPerMinute = needed, NextRatedMadePerMinute = made * next, NextRatedNeededPerMinute = needed * next });
            }
            switch (k.Role)
            {
                case BuildingRole.Extractor:
                    if (b.NodeSlot >= 0 && b.NodeSlot < w.Nodes.High && w.Nodes.IsAlive(b.NodeSlot))
                    {
                        ref readonly Node n = ref w.Nodes.Items[b.NodeSlot];
                        float sec = n.SecondsPerItem > 0 ? n.SecondsPerItem : k.SecondsPerItem;
                        Add(n.Item, 60f * w.GatherSpeed(b, k) * n.Purity / Math.Max(0.01f, sec), 0);
                    }
                    break;
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                    foreach (var rec in k.Recipes)
                    {
                        float cycles = 60f * w.MakerSpeed(b, k) /Math.Max(0.01f, rec.Seconds);
                        for (int i = 0; i < rec.Out.Length; i++) Add(rec.Out[i], rec.OutCount[i] * cycles, 0);
                        for (int i = 0; i < rec.In.Length; i++) Add(rec.In[i], 0, rec.InCount[i] * cycles);
                    }
                    break;
                case BuildingRole.Tower:
                    for (int item = 0; item < k.FeedByItem.Length; item++)
                    {
                        var f = k.FeedByItem[item];
                        if (f == null) continue;
                        float shotsPerMinute = w.TowerShotsPerMinute(b, f) * (b.RateScale > 0 ? b.RateScale : 1f);   // FTT-176: the step and techs as the shot reads them, times the aura
                        Add(item, 0, shotsPerMinute / Math.Max(1, f.ShotsPerItem));
                    }
                    break;
                case BuildingRole.Unloader:
                    if (b.UnloaderItem >= 0) Add(b.UnloaderItem, 60f * w.GiveRateScale(b) / Math.Max(0.01f, k.SecondsPerItem), 0);   // FTT-172: the step's pace, as StepGiveOut
                    break;
            }
        }

        /// <summary>
        /// The card's "what is it making": its current job, and when idle the items it waits for (into: for the recipe it is nearest to starting,
        /// the fewest items short, ties to the first listed). Nothing for a building with no recipes.
        /// </summary>
        public JobView BuildingJob(in Building b, List<ItemShort> waitingFor)
        {
            waitingFor.Clear();
            var k = t.Buildings[b.Kind];
            var v = new JobView { Recipe = b.Recipe, UnitKind = -1, Progress = b.Recipe >= 0 ? b.Progress : 0f, Stall = b.Stall };
            if (k.Recipes == null || k.Recipes.Length == 0) { v.Recipe = -1; return v; }
            if (b.Recipe >= 0) { v.UnitKind = k.Recipes[b.Recipe].UnitKind; return v; }
            int best = -1, bestShort = int.MaxValue;
            for (int r = 0; r < k.Recipes.Length; r++)
            {
                var rec = k.Recipes[r];
                int sh = 0;
                for (int i = 0; i < rec.In.Length; i++) sh += Math.Max(0, rec.InCount[i] - b.Stock[rec.In[i]]);
                if (sh < bestShort) { bestShort = sh; best = r; }
            }
            if (best >= 0)
            {
                var rec = k.Recipes[best];
                for (int i = 0; i < rec.In.Length; i++)
                {
                    int sh = rec.InCount[i] - b.Stock[rec.In[i]];
                    if (sh > 0) waitingFor.Add(new ItemShort { Item = rec.In[i], Short = sh });
                }
            }
            return v;
        }

        /// <summary>
        /// 10 Nov, the maker card: a line per recipe (progress, running, items short), its input stock (one line per item any recipe takes, a shared
        /// one once) and its output stock, each with its cap. The building's own Stall says why it waits. Lists are cleared; nothing for a non-maker.
        /// </summary>
        static float RecipePerMinute(Recipe rec, float scale)
        {
            int n = rec.UnitKind >= 0 ? 1 : 0;
            for (int i = 0; i < rec.OutCount.Length; i++) n += rec.OutCount[i];
            return rec.Seconds > 0 ? 60f * n * scale / rec.Seconds : 0f;
        }

        /// <summary>11 Nov: the bought technologies that boost this building now (the list is cleared first). Empty for a building no boost touches.</summary>
        public void Boosts(in Building b, List<BoostLine> into)
        {
            into.Clear();
            var k = t.Buildings[b.Kind];
            foreach (var id in sim.researched)
            {
                var tech = sim.FindTech(id);
                if (tech == null || !Boosts(k, tech.Effect)) continue;
                into.Add(new BoostLine { TechId = tech.Id, Effect = tech.Effect, Amount = tech.Amount });
            }
        }

        bool Boosts(BuildingKind k, string effect)
        {
            switch (effect)
            {
                case TechEffects.RefinerSpeedPct: return k.Role == BuildingRole.Refiner;
                case TechEffects.MineSpeedPct: return k.Role == BuildingRole.Extractor && k.FewNodes == 0; // camps keep their own pace
                case TechEffects.TowerRangeAdd:
                case TechEffects.TowerReloadPct: return k.Role == BuildingRole.Tower;
                case TechEffects.ArrowDamagePct: return k.Role == BuildingRole.Tower && FeedsScaled(k);
                case TechEffects.BallistaBoltsPerShot: return k.Role == BuildingRole.Tower && !k.HitsGround;
                case TechEffects.CatapultLeadShot: return k.Role == BuildingRole.Tower && FeedsSplash(k);
                default: return false;
            }
        }

        bool FeedsScaled(BuildingKind k)
        {
            var sp = sim.World.ScaledProjectiles;
            if (k.FeedByItem != null) foreach (var f in k.FeedByItem) if (f != null && f.Projectile >= 0 && f.Projectile < sp.Length && sp[f.Projectile]) return true;
            return false;
        }

        static bool FeedsSplash(BuildingKind k)
        {
            if (k.FeedByItem != null) foreach (var f in k.FeedByItem) if (f != null && f.Splash > 0) return true;
            return false;
        }

        /// <summary>11 Nov: this building's rates with the bought boosts and without them (see BuildingRates).</summary>
        public BuildingRates Rates(in Building b)
        {
            var r = new BuildingRates { DamageScale = 1f };
            var k = t.Buildings[b.Kind];
            var w = sim.World;
            switch (k.Role)
            {
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                    if (k.Recipes != null && k.Recipes.Length > 0)
                    {
                        var rec = k.Recipes[b.Recipe >= 0 ? b.Recipe : 0];
                        r.PlainPerMinute = RecipePerMinute(rec, 1f);
                        r.PerMinute = RecipePerMinute(rec, w.MakerSpeed(b, k));
                    }
                    break;
                case BuildingRole.Extractor:
                    if (b.NodeSlot >= 0 && w.Nodes.IsAlive(b.NodeSlot))
                    {
                        var n = w.Nodes.Items[b.NodeSlot];
                        float sec = Math.Max(0.01f, n.SecondsPerItem > 0 ? n.SecondsPerItem : k.SecondsPerItem);
                        r.PlainPerMinute = 60f * n.Purity / sec;
                        r.PerMinute = r.PlainPerMinute * w.GatherSpeed(b, k);
                    }
                    break;
                case BuildingRole.Tower:
                    {
                        ShotKind? shot = null;
                        if (b.Ammo >= 0 && b.Ammo < k.FeedByItem.Length) shot = k.FeedByItem[b.Ammo];
                        if (shot == null && k.FeedByItem != null) foreach (var f in k.FeedByItem) if (f != null) { shot = f; break; }
                        r.PlainRange = k.Range;
                        r.Range = w.TowerReach(b);
                        if (shot == null) break;
                        r.PlainShotsPerMinute = 60f * shot.ShotsPerSecond * w.TowerRateScale(b);   // FTT-176: its step counts; the techs are what plain leaves out
                        r.ShotsPerMinute = w.TowerShotsPerMinute(b, shot) * (!k.HitsGround ? Math.Max(1, w.AirShotsPerShot) : 1);
                        var sp = w.ScaledProjectiles;
                        if (shot.Projectile >= 0 && shot.Projectile < sp.Length && sp[shot.Projectile]) r.DamageScale = w.ShotDamageScale;
                        break;
                    }
            }
            return r;
        }

        public void MakerCard(in Building b, List<MakeLine> makes, List<StockLine> ins, List<StockLine> outs)
        {
            makes.Clear(); ins.Clear(); outs.Clear();
            var k = t.Buildings[b.Kind];
            if (k.Recipes == null || k.Recipes.Length == 0) return;
            for (int r = 0; r < k.Recipes.Length; r++)
            {
                var rec = k.Recipes[r];
                int sh = 0, shortItem = -1, shortOf = 0;
                if (b.Recipe != r)
                    for (int i = 0; i < rec.In.Length; i++)
                    {
                        int lack = Math.Max(0, rec.InCount[i] - b.Stock[rec.In[i]]);
                        sh += lack;
                        if (lack > 0 && shortItem < 0) { shortItem = rec.In[i]; shortOf = lack; }
                    }
                int queued = 0;
                if (k.QueueMax > 0 && rec.UnitKind >= 0)
                {
                    queued = k.QueueMax;
                    for (int i = 0; i < rec.In.Length; i++) queued = Math.Min(queued, b.Stock[rec.In[i]] / Math.Max(1, rec.InCount[i]));
                }
                float plain = RecipePerMinute(rec, 1f), boosted = RecipePerMinute(rec, sim.World.RecipeSpeed(k));
                makes.Add(new MakeLine { Recipe = r, Item = rec.Out.Length > 0 ? rec.Out[0] : -1, Unit = rec.UnitKind, Progress = b.Recipe == r ? b.Progress : 0f, Running = b.Recipe == r, Short = sh, ShortItem = shortItem, ShortOfItem = shortOf, Queued = queued, PerMinute = boosted, BasePerMinute = plain });
                for (int i = 0; i < rec.In.Length; i++)
                {
                    bool seen = false;
                    foreach (var l in ins) if (l.Item == rec.In[i]) seen = true;
                    if (!seen) ins.Add(new StockLine { Item = rec.In[i], Count = b.Stock[rec.In[i]], Cap = k.CapOf(rec.In[i]) });
                }
                for (int i = 0; i < rec.Out.Length; i++)
                {
                    bool seen = false;
                    foreach (var l in outs) if (l.Item == rec.Out[i]) seen = true;
                    if (!seen) outs.Add(new StockLine { Item = rec.Out[i], Count = b.Out[rec.Out[i]], Cap = k.OutputCap });
                }
            }
        }

        /// <summary>The sum of the buckets still inside the last minute (those not counted into since they passed are skipped, without touching them).</summary>
        int LastMinute(int[] buckets, int at, int lastBucket)
        {
            int n = World.RateBuckets, now = sim.World.Tick / World.RateBucketTicks, sum = 0;
            for (int i = 0; i < n; i++)
            {
                int bucket = lastBucket - i; // the buckets it holds, newest first
                if (now - bucket < n) sum += buckets[at + ((bucket % n) + n) % n];
            }
            return sum;
        }

        /// <summary>The node an extractor is working now (to show the axe on that tree), or 0.</summary>
        public int WorkingNodeId(in Building b) => b.NodeSlot >= 0 && sim.World.Nodes.IsAlive(b.NodeSlot) ? sim.World.Nodes.IdOf(b.NodeSlot) : 0;
        public BuildingKind BuildingKindOf(in Building b) => t.Buildings[b.Kind];
        /// <summary>The items this building takes from a belt or the hero's hands.</summary>
        public bool AcceptsItem(in Building b, int item) => sim.World.Accepts(b, item);
    }
}
