using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 13 Nov (the tournament and world's replay viewer count alike): damage dealt to enemies and kills, by who dealt them, from a tick's
    /// events. Sources: hero_bow, hero_sword, units, a building kind with the projectile it last fired (arrow_tower/stone_arrow, catapult/rock),
    /// or other (a wall's thorns, sunlight, a fall). A kill goes to whoever hit that enemy last. Call Observe with each Tick's events.
    /// </summary>
    public sealed class SourceCounter
    {
        readonly Sim sim;
        readonly Dictionary<int, int> lastShot = new Dictionary<int, int>();
        readonly Dictionary<int, string> lastHit = new Dictionary<int, string>();
        /// <summary>Totals over the run.</summary>
        public readonly SortedDictionary<string, float> DamageBy = new SortedDictionary<string, float>(StringComparer.Ordinal);
        public readonly SortedDictionary<string, int> KillsBy = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Damage the walls took from enemies (the time they bought), and units of ours that died.</summary>
        public float WallDamageTaken;
        public int UnitsLost;
        /// <summary>Called for each counted hit and kill (source, damage or 0, true for a kill), for a caller that splits by night.</summary>
        public Action<string, float, bool> OnCount;
        /// <summary>Called for each kill with its source and the enemy kind killed (archer kills by source, 13 Nov).</summary>
        public Action<string, int> OnKill;

        public SourceCounter(Sim sim) { this.sim = sim; }

        public void Observe(ReadOnlySpan<SimEvent> events)
        {
            foreach (var e in events)
            {
                switch (e.Type)
                {
                    case CoreEvents.ShotFired: lastShot[e.Id] = e.Kind; break;
                    case CoreEvents.Hit:
                        if (Ids.Kind(e.Id) == Ids.KindEnemy)
                        {
                            string src = Source(e.Other);
                            DamageBy[src] = (DamageBy.TryGetValue(src, out var d) ? d : 0) + e.Amount;
                            lastHit[e.Id] = src;
                            OnCount?.Invoke(src, e.Amount, false);
                        }
                        else if (Ids.Kind(e.Id) == Ids.KindWall) WallDamageTaken += e.Amount;
                        break;
                    case CoreEvents.Died:
                        if (e.Other == 1)
                        {
                            string src = lastHit.TryGetValue(e.Id, out var s) ? s : "other";
                            lastHit.Remove(e.Id);
                            KillsBy[src] = (KillsBy.TryGetValue(src, out var k) ? k : 0) + 1;
                            OnCount?.Invoke(src, 0, true);
                            OnKill?.Invoke(src, e.Kind);
                        }
                        else if (e.Other == 2) UnitsLost++;
                        break;
                }
            }
        }

        /// <summary>Who an attacker id is, as a source name.</summary>
        public string Source(int id)
        {
            if (id == 0) return "other";
            if (id == sim.State.Hero.Id) return sim.State.Hero.Weapon == Weapon.Sword ? "hero_sword" : "hero_bow";
            if (Ids.Kind(id) == Ids.KindUnit) return "units";
            if (Ids.Kind(id) == Ids.KindBuilding && sim.World.Buildings.TryResolve(id, out int s))
            {
                var t = sim.Content.Tables;
                string kind = t.Buildings[sim.World.Buildings.Items[s].Kind].Name;
                return lastShot.TryGetValue(id, out int pk) && pk >= 0 ? kind + "/" + t.Projectiles[pk] : kind;
            }
            return "other";
        }
    }
}
