using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One tower's count against one enemy kind: since built (or the last reset) and over the last 20 s.</summary>
    public sealed class TowerCount
    {
        public int Tower, EnemyKind;
        public float Damage, Damage20;
        public int Kills, Kills20, Shots, Shots20;
    }

    /// <summary>All the towers' count against one lane (Lane its index in the map's list, Id its name): to compare A, B and C.</summary>
    public sealed class LaneCount
    {
        public int Lane; public string Id;
        public float Damage, Damage20;
        public int Kills, Kills20;
        /// <summary>Since the start or a reset: the lane's monsters that got away (reached the end, or were held a spawn period at a wall).</summary>
        public int Left;
    }

    // 19 Nov night (his order, the Range: "let me build infinitely"): a map's own settings (lanes, an endless pile, no fire to lose, no fog) and,
    // with "towerCounters", each tower's damage, kills and shots by enemy kind, since built and over the last 20 s, reset by ResetTowerCounters.
    public sealed partial class Sim
    {
        void MapSettings()
        {
            if (Map.EndlessPile)
            {
                // 19 Nov night (his Range refused every building: content's start pile was empty, and endless only stops spending): an endless
                // map starts with plenty of every item, so whatever it lists as its start pile, everything is affordable from the first tick.
                World.EndlessPile = true;
                for (int i = 0; i < Content.Tables.Items.Count; i++)
                {
                    int have = World.PileOf(i);
                    if (have < EndlessPileStock) World.AddToPile(i, EndlessPileStock - have);
                }
            }
            if (Map.BuildAnywhere) buildRadius = 0f;
            if (Map.WallsHold) World.WallsHold = true;
            if (Map.LanePassive) World.LanePassive = true;   // as DebugBuildRadius(0): no circle round the hero
            if (Map.RevealAll) World.Fog.RevealAll();
            if (Map.Lanes != null)
                foreach (var l in Map.Lanes)
                {
                    int k = Content.Tables.FindEnemy(l.Enemy);
                    if (k < 0) throw new ContentException($"the map's lane {l.Id}: no enemy {l.Enemy}");
                    World.AddLane(k, l.Count, l.Every, l.From, l.To, l.Width);
                }
        }

        /// <summary>What an endless map holds of each item from its first tick (never spent).</summary>
        public const int EndlessPileStock = 99999;

        // ----- tower counters -----

        const int CountSeconds = 20;
        sealed class Counter
        {
            public float Damage; public int Kills, Shots;
            public float[] DamageBy = new float[CountSeconds]; public int[] KillsBy = new int[CountSeconds], ShotsBy = new int[CountSeconds];
        }

        /// <summary>By tower id, then enemy kind (-1: shots, whose target kind is not known when they leave).</summary>
        [SaveAdded(26)] Dictionary<int, Dictionary<int, Counter>> towerCounts;
        /// <summary>Who hit each enemy last (a tower id), for its kill.</summary>
        [SaveAdded(26)] Dictionary<int, int> lastTowerHit;
        [SaveAdded(26)] Dictionary<int, int> enemyKindSeen;
        [NotSaved] List<TowerCount> towerCountView;
        /// <summary>By lane index: what all the towers did to that lane's walkers.</summary>
        [SaveAdded(26)] Dictionary<int, Counter> laneCounts;
        [NotSaved] List<LaneCount> laneCountView;

        Counter LaneCounter(int lane)
        {
            laneCounts ??= new Dictionary<int, Counter>();
            if (!laneCounts.TryGetValue(lane, out var c)) laneCounts[lane] = c = new Counter();
            return c;
        }

        Counter CounterOf(int tower, int kind)
        {
            towerCounts ??= new Dictionary<int, Dictionary<int, Counter>>();
            if (!towerCounts.TryGetValue(tower, out var byKind)) towerCounts[tower] = byKind = new Dictionary<int, Counter>();
            if (!byKind.TryGetValue(kind, out var c)) byKind[kind] = c = new Counter();
            return c;
        }

        /// <summary>After the world's step: hits, kills and shots by the towers, from this tick's events.</summary>
        void CountTowers(int from)
        {
            if (!Map.TowerCounters) return;
            int second = (World.Tick / SimTime.TicksPerSecond) % CountSeconds;
            if (World.Tick % SimTime.TicksPerSecond == 0 && towerCounts != null)
                foreach (var byKind in towerCounts.Values) foreach (var c in byKind.Values) { c.DamageBy[second] = 0; c.KillsBy[second] = 0; c.ShotsBy[second] = 0; }
            if (World.Tick % SimTime.TicksPerSecond == 0 && laneCounts != null)
                foreach (var c in laneCounts.Values) { c.DamageBy[second] = 0; c.KillsBy[second] = 0; }
            var e = World.Enemies;
            enemyKindSeen ??= new Dictionary<int, int>();
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) enemyKindSeen[e.IdOf(s)] = e.kind[s];
            int end = events.Count;
            for (int i = from; i < end; i++)
            {
                var ev = events.Span[i];
                if (ev.Type == CoreEvents.Hit && Ids.Kind(ev.Other) == Ids.KindBuilding && Ids.Kind(ev.Id) == Ids.KindEnemy && IsTower(ev.Other))
                {
                    int kind = enemyKindSeen.TryGetValue(ev.Id, out int ek) ? ek : -1;
                    var c = CounterOf(ev.Other, kind);
                    c.Damage += ev.Amount; c.DamageBy[second] += ev.Amount;
                    int lane = World.LaneOf(ev.Id);
                    if (lane >= 0) { var lc = LaneCounter(lane); lc.Damage += ev.Amount; lc.DamageBy[second] += ev.Amount; }
                    (lastTowerHit ??= new Dictionary<int, int>())[ev.Id] = ev.Other;
                }
                else if (ev.Type == CoreEvents.Died && ev.Other == 1 && lastTowerHit != null && lastTowerHit.TryGetValue(ev.Id, out int killer))
                {
                    var c = CounterOf(killer, ev.Kind);
                    c.Kills++; c.KillsBy[second]++;
                    int lane = World.LaneOf(ev.Id);
                    if (lane >= 0) { var lc = LaneCounter(lane); lc.Kills++; lc.KillsBy[second]++; }
                    lastTowerHit.Remove(ev.Id);
                }
                else if (ev.Type == CoreEvents.ShotFired && Ids.Kind(ev.Id) == Ids.KindBuilding && IsTower(ev.Id))
                {
                    int kind = ev.Other != 0 && enemyKindSeen.TryGetValue(ev.Other, out int sk) ? sk : -1;
                    var c = CounterOf(ev.Id, kind);
                    c.Shots++; c.ShotsBy[second]++;
                }
                else if (ev.Type == CoreEvents.EnemyLeft)
                {
                    lastTowerHit?.Remove(ev.Id); enemyKindSeen.Remove(ev.Id);
                    if (ev.Other >= 0) LaneCounter(ev.Other).Shots++;   // a lane's Counter keeps its "left" in Shots (a lane fires nothing)
                }
            }
            if (World.Tick % (SimTime.TicksPerSecond * 30) == 0)   // forget the gone
            {
                var gone = new List<int>();
                foreach (var id in enemyKindSeen.Keys) if (!e.TryResolve(id, out _)) gone.Add(id);
                foreach (var id in gone) { enemyKindSeen.Remove(id); lastTowerHit?.Remove(id); }
            }
        }

        bool IsTower(int id) => World.Buildings.TryResolve(id, out int s) && Content.Tables.Buildings[World.Buildings.items[s].Kind].Role == BuildingRole.Tower;

        /// <summary>Every tower's counts by enemy kind (EnemyKind -1: shots at a target already gone). Reused: copy to keep. Empty unless the map has "towerCounters".</summary>
        public List<TowerCount> TowerCounts()
        {
            towerCountView ??= new List<TowerCount>();
            int n = 0;
            if (towerCounts != null)
                foreach (var kv in towerCounts)
                    foreach (var kk in kv.Value)
                    {
                        if (n == towerCountView.Count) towerCountView.Add(new TowerCount());
                        var v = towerCountView[n++];
                        var c = kk.Value;
                        v.Tower = kv.Key; v.EnemyKind = kk.Key; v.Damage = c.Damage; v.Kills = c.Kills; v.Shots = c.Shots;
                        float d = 0; int k = 0, sh = 0;
                        for (int i = 0; i < CountSeconds; i++) { d += c.DamageBy[i]; k += c.KillsBy[i]; sh += c.ShotsBy[i]; }
                        v.Damage20 = d; v.Kills20 = k; v.Shots20 = sh;
                    }
            if (towerCountView.Count > n) towerCountView.RemoveRange(n, towerCountView.Count - n);
            return towerCountView;
        }

        /// <summary>Every lane's counts, in the map's order. Reused: copy to keep. Empty unless the map has the counters on.</summary>
        public List<LaneCount> LaneCounts()
        {
            laneCountView ??= new List<LaneCount>();
            laneCountView.Clear();
            if (!Map.TowerCounters) return laneCountView;
            for (int i = 0; i < World.Lanes.Count; i++)
            {
                var v = new LaneCount { Lane = i, Id = Map.Lanes != null && i < Map.Lanes.Count ? Map.Lanes[i].Id : "lane_" + i };
                if (laneCounts != null && laneCounts.TryGetValue(i, out var c))
                {
                    v.Damage = c.Damage; v.Kills = c.Kills; v.Left = c.Shots;
                    for (int s = 0; s < CountSeconds; s++) { v.Damage20 += c.DamageBy[s]; v.Kills20 += c.KillsBy[s]; }
                }
                laneCountView.Add(v);
            }
            return laneCountView;
        }

        // ----- endless ammo -----

        /// <summary>The ammo chosen for each tower by id (an item), on a map with "endlessAmmo".</summary>
        [SaveAdded(26)] Dictionary<int, int> towerAmmo;

        /// <summary>The ammo this tower fires on an endless-ammo map: its chosen one, else the first it prefers. -1 not a tower.</summary>
        public int TowerAmmoOf(int id)
        {
            if (!World.Buildings.TryResolve(id, out int s)) return -1;
            var k = Content.Tables.Buildings[World.Buildings.items[s].Kind];
            if (k.Role != BuildingRole.Tower || k.FeedByItem == null) return -1;
            if (towerAmmo != null && towerAmmo.TryGetValue(id, out int chosen)) return chosen;
            return DefaultAmmo(k);
        }

        /// <summary>The best it takes: the first of its preference list (the tables put the strongest first), else the last item it takes.</summary>
        static int DefaultAmmo(BuildingKind k)
        {
            if (k.FeedPriority.Length > 0) return k.FeedPriority[0];
            for (int i = k.FeedByItem.Length - 1; i >= 0; i--) if (k.FeedByItem[i] != null) return i;
            return -1;
        }

        void KeepTowersFull()
        {
            var b = World.Buildings; var t = Content.Tables;
            for (int s = 0; s < b.High; s++)
            {
                if (!b.IsAlive(s)) continue;
                ref Building bd = ref b.items[s];
                var k = t.Buildings[bd.Kind];
                if (k.Role != BuildingRole.Tower || k.FeedByItem == null || bd.Wrecked || bd.Stock == null) continue;
                int item = towerAmmo != null && towerAmmo.TryGetValue(bd.Id, out int c) ? c : DefaultAmmo(k);
                if (item < 0) continue;
                for (int i = 0; i < bd.Stock.Length; i++)
                    if (i != item) { bd.Stock[i] = 0; if (bd.Shots != null && i < bd.Shots.Length) bd.Shots[i] = 0; }
                int full = Math.Max(1, k.HopperMax);
                bd.Stock[item] = full; bd.StockTotal = full;
            }
        }

        Result DoSetTowerAmmo(SetTowerAmmo c, bool apply)
        {
            if (!Map.EndlessAmmo) return Result.Fail(Reasons.NotEndlessAmmo);
            if (!World.Buildings.TryResolve(c.Id, out int s)) return Result.Fail(Reasons.NotATower);
            var k = Content.Tables.Buildings[World.Buildings.items[s].Kind];
            if (k.Role != BuildingRole.Tower || k.FeedByItem == null) return Result.Fail(Reasons.NotATower);
            int item = Content.Tables.Items.Find(c.Item ?? "");
            if (item < 0 || item >= k.FeedByItem.Length || k.FeedByItem[item] == null) return Result.Fail(Reasons.NotItsAmmo);
            if (apply) (towerAmmo ??= new Dictionary<int, int>())[c.Id] = item;
            return Result.Success;
        }

        Result DoResetTowerCounters(ResetTowerCounters c, bool apply)
        {
            if (apply)
            {
                if (c.Id == 0) { towerCounts?.Clear(); laneCounts?.Clear(); }
                else towerCounts?.Remove(c.Id);
            }
            return Result.Success;
        }
    }
}
