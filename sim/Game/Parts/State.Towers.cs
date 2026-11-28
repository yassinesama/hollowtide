#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One ammo a tower holds: its item, and how many shots of it, with the most it can hold, both in shots.</summary>
    public struct TowerAmmoLine
    {
        public int Item, Shots, MaxShots;
        /// <summary>19 Nov night (the tutorial: see damage per ammo): one shot's damage with this ammo, and shots a second.</summary>
        public float Damage, ShotsPerSecond;
    }

    /// <summary>A tower's card: shots fired over the last minute, its reach in metres, the most shots a minute its current ammo allows, that ammo's damage a shot.</summary>
    public struct TowerStatsView { public float ShotsPerMinute, Range, MaxShotsPerMinute, DamagePerShot; }

    public sealed partial class State
    {
        public bool IsTower(in Building b) => t.Buildings[b.Kind].Role == BuildingRole.Tower;
        /// <summary>An arrow tower's arrows in store (its store feeds' shots), for the arrows bar.</summary>
        public int Arrows(in Building b)
        {
            var k = t.Buildings[b.Kind];
            int n = 0;
            if (k.FeedByItem != null) for (int i = 0; i < b.Shots.Length; i++) if (k.FeedByItem[i] != null && k.FeedByItem[i].StoreMax > 0) n += b.Shots[i];
            return n;
        }
        /// <summary>How full a tower is, 0 to 1 (10 Nov, for the ammo bar): every shot it holds over the largest store of any one of its feeds. 0 for other buildings.</summary>
        public float AmmoFraction(in Building b)
        {
            var k = t.Buildings[b.Kind];
            if (k.FeedByItem == null) return 0f;
            int shots = 0, max = 0;
            for (int item = 0; item < k.FeedByItem.Length; item++)
            {
                var f = k.FeedByItem[item];
                if (f == null) continue;
                shots += b.Shots[item] + b.Stock[item] * f.ShotsPerItem;
                max = Math.Max(max, sim.World.StoreOf(b, k, item));
            }
            return max <= 0 ? 0f : Math.Min(1f, (float)shots / max);
        }

        /// <summary>The ammo a tower holds, one line per item in the order it prefers them; only what it holds, in shots.</summary>
        public void TowerAmmo(in Building b, List<TowerAmmoLine> into)
        {
            into.Clear();
            var k = t.Buildings[b.Kind];
            if (k.FeedByItem == null) return;
            foreach (int item in k.FeedPriority) AddAmmoLine(b, k, item, into);
            for (int item = 0; item < k.FeedByItem.Length; item++)
                if (k.FeedByItem[item] != null && Array.IndexOf(k.FeedPriority, item) < 0) AddAmmoLine(b, k, item, into);
        }

        void AddAmmoLine(in Building b, BuildingKind k, int item, List<TowerAmmoLine> into)
        {
            var f = k.FeedByItem[item];
            int shots = b.Shots[item] + b.Stock[item] * f.ShotsPerItem;
            if (shots > 0) into.Add(new TowerAmmoLine { Item = item, Shots = shots, MaxShots = sim.World.StoreOf(b, k, item), Damage = f.Damage, ShotsPerSecond = f.ShotsPerSecond });
        }

        /// <summary>19 Nov night (the tutorial: damage per ammo): every ammo a tower kind takes, held or not, with a shot's damage and shots a second (Shots 0).</summary>
        public void AmmoOfKind(string kind, List<TowerAmmoLine> into)
        {
            into.Clear();
            int ki = t.FindBuilding(kind);
            if (ki < 0) return;
            var k = t.Buildings[ki];
            if (k.FeedByItem == null) return;
            for (int item = 0; item < k.FeedByItem.Length; item++)
            {
                var f = k.FeedByItem[item];
                if (f != null) into.Add(new TowerAmmoLine { Item = item, MaxShots = f.StoreMax > 0 ? f.StoreMax : k.HopperMax * f.ShotsPerItem, Damage = f.Damage, ShotsPerSecond = f.ShotsPerSecond });
            }
        }

        /// <summary>A tower's card: shots over the last minute, its reach (the ember tree's on top), the most it could fire with its current ammo, and that ammo's damage a shot.</summary>
        public TowerStatsView TowerStats(in Building b)
        {
            var k = t.Buildings[b.Kind];
            var v = new TowerStatsView { Range = sim.World.TowerReach(b) };
            if (b.ShotBuckets != null) v.ShotsPerMinute = LastMinute(b.ShotBuckets, 0, b.RateBucket);
            int ammo = b.Ammo >= 0 ? b.Ammo : b.LastShotItem;
            var feed = k.FeedByItem != null && ammo >= 0 && ammo < k.FeedByItem.Length ? k.FeedByItem[ammo] : null;
            if (feed != null)
            {
                v.MaxShotsPerMinute = sim.World.TowerShotsPerMinute(b, feed);   // FTT-176: the readers the shot itself uses (World.TowerPace.cs)
                v.DamagePerShot = sim.World.TowerShotDamage(b, feed);
            }
            return v;
        }
    }
}
