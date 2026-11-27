#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 27 Nov, FTT-340 (his "slow down enemies and kill those that raid"): the garrisons' part of the night's record, what the reward reads.
    /// SoldierSlowSeconds: once a second, each monster in a barracks' ring with a soldier on it (the soldier's focus) adds the share of a
    /// second's walk at its row's speed it did not make (it stood: 1; it walked on at full speed: 0). RaidersKilledBySoldiers: raiders (Raider)
    /// whose last hit came from a garrison soldier. FishSpent and GearSpent: since the night before began, as RepairCost is counted, the fish
    /// that came into our barracks and the items the soldiers made took (each new soldier: its entry's inputs, and its arms when armed).
    /// </summary>
    public sealed partial class PlanBot
    {
        public sealed partial class NightLine
        {
            public float SoldierSlowSeconds; public int RaidersKilledBySoldiers, FishSpent, GearSpent;
        }

        readonly Dictionary<int, Vec2> enemyWas = new Dictionary<int, Vec2>();
        readonly Dictionary<int, bool> lastHitSoldier = new Dictionary<int, bool>();
        readonly HashSet<int> soldiersSeen = new HashSet<int>();
        int fishTickSeen = -1, fishSince, gearSince;

        /// <summary>Once a second, day and night: new soldiers' gear and the fish come in since the last second.</summary>
        void GarrisonSecond()
        {
            var w = sim.World;
            if (w.soldierOf != null)
                foreach (var kv in w.soldierOf)
                {
                    if (!soldiersSeen.Add(kv.Key) || !w.Units.TryResolve(kv.Key, out int us) || !w.Buildings.TryResolve(Math.Abs(kv.Value), out int bs)) continue;
                    var k = T.Buildings[w.Buildings.items[bs].Kind]; int unit = w.Units.kind[us];
                    var r = k.Recipes.FirstOrDefault(x => x.UnitKind == unit) ?? (k.ArmsUnit == unit && k.ArmsEntry >= 0 ? k.Recipes[k.ArmsEntry] : null);
                    if (r != null) gearSince += r.InCount.Sum();
                    if (k.ArmsUnit == unit) gearSince += k.ArmsInCount.Sum();
                }
            if (w.fedTicks != null)
            {
                int newest = fishTickSeen;
                foreach (var ticks in w.fedTicks.Values) foreach (int t in ticks) if (t > fishTickSeen) { fishSince++; newest = Math.Max(newest, t); }
                fishTickSeen = newest;
            }
        }
        void GarrisonNightStarts(NightLine n) { n.FishSpent = fishSince; n.GearSpent = gearSince; fishSince = gearSince = 0; }

        /// <summary>Once a second at night: the walk monsters lost to soldiers in a barracks' ring.</summary>
        void NightGarrison(NightLine n)
        {
            var w = sim.World; var u = w.Units;
            var on = new HashSet<int>();
            if (w.soldierOf != null && w.soldierOf.Count > 0)
                for (int s = 0; s < u.High; s++)
                    if (u.IsAlive(s) && u.hp[s] > 0 && u.focus[s] != 0 && w.IsSoldier(u.IdOf(s))) on.Add(u.focus[s]);
            var rings = OurBarracks().Select(b => (door: w.Buildings.items[b.slot].Rally, ring: RingOf(b.k))).ToList();
            var now = new Dictionary<int, Vec2>();
            for (int s = 0; s < w.Enemies.High; s++)
            {
                if (!w.Enemies.IsAlive(s) || w.Enemies.hp[s] <= 0) continue;
                int id = w.Enemies.IdOf(s); var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]); now[id] = p;
                if (!on.Contains(id) || !enemyWas.TryGetValue(id, out var was) || !rings.Any(r => Vec2.Dist(p, r.door) <= r.ring)) continue;
                float walk = T.Enemies[w.Enemies.kind[s]].Speed * w.Grid.CellSize;
                if (walk > 0) n.SoldierSlowSeconds += Math.Max(0, 1 - Vec2.Dist(p, was) / walk);
            }
            enemyWas.Clear(); foreach (var kv in now) enemyWas[kv.Key] = kv.Value;
        }

        /// <summary>Each event at night: who hit each monster last, and a raider's death by a soldier's hand.</summary>
        void GarrisonEvent(NightLine n, SimEvent e)
        {
            if (Ids.Kind(e.Id) != Ids.KindEnemy) return;
            if (e.Type == CoreEvents.Hit) lastHitSoldier[e.Id] = sim.World.IsSoldier(e.Other);
            else if (e.Type == CoreEvents.Died && e.Other == 1)
            {
                if (lastHitSoldier.TryGetValue(e.Id, out bool bySoldier) && bySoldier && e.Kind >= 0 && e.Kind < T.Enemies.Count && Raider(T.Enemies[e.Kind])) n.RaidersKilledBySoldiers++;
                lastHitSoldier.Remove(e.Id);
            }
        }
    }
}
