#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 26 Nov, FTT-261 (his "the necromancer barely acts, no meteor seen"): REPLAY_NECRO=1 on make replay. Each second a necromancer lives (a kind
    /// that raises the dead), one line: where it is, its life, what it is doing and at what, its next throw, its next summons, how far the nearest
    /// wall is, how many monsters live against the store's size. Each throw, summons and raise as it happens. At each dusk and dawn, the living
    /// monsters by kind, with how many shelter on dead soil, roam or are doomed by the light: what fills the store.
    /// </summary>
    public static class NecroTrace
    {
        static int lastPhase = -1;
        static int lastDelayed;

        public static bool On => Environment.GetEnvironmentVariable("REPLAY_NECRO") == "1";

        public static void After(Hollowtide.Game.Sim sim, ReadOnlySpan<SimEvent> events)
        {
            var w = sim.World;
            var e = w.Enemies;
            int tick = sim.TickCount;
            foreach (var ev in events)
            {
                if (ev.Type == CoreEvents.Summoned) Console.WriteLine($"NECRO t={tick} SUMMONED {Name(w, ev.Kind)} (number {(int)ev.Amount})");
                else if (ev.Type == CoreEvents.EnemySpawned && ev.Amount == 1f && IsNecro(w, ev.Other)) Console.WriteLine($"NECRO t={tick} RAISED {Name(w, ev.Kind)}");
                else if (ev.Type == CoreEvents.AttackWindup && IsNecro(w, ev.Id)) Console.WriteLine($"NECRO t={tick} WIND UP at ({ev.Pos.x:0.0},{ev.Pos.y:0.0})");
                else if (ev.Type == CoreEvents.EnemyShot && IsNecro(w, ev.Id)) Console.WriteLine($"NECRO t={tick} THROW at building {ev.Other}");
                else if (ev.Type == CoreEvents.ProjectileLanded && IsNecro(w, ev.Id)) Console.WriteLine($"NECRO t={tick} METEOR LANDED at ({ev.Pos.x:0.0},{ev.Pos.y:0.0})");
            }
            int phase = (int)sim.State.Clock.Phase;
            if (phase != lastPhase) { Census(sim, tick, phase); lastPhase = phase; }
            if (Mill && tick % 100 == 0 && sim.State.Clock.Phase == Phase.Night) MillLine(sim, tick);
            if (tick % 20 != 0) return;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                var k = w.Tables.Enemies[e.kind[s]];
                if (k.RaiseEverySeconds <= 0) continue;
                var pos = new Vec2(e.x[s], e.y[s]);
                float wall = float.MaxValue;
                for (int i = 0; i < w.Walls.High; i++)
                    if (w.Walls.IsAlive(i)) wall = Math.Min(wall, Vec2.Dist(pos, World.ClosestOnSegment(pos, w.Walls.items[i].From, w.Walls.items[i].To)));
                int alive = 0;
                for (int o = 0; o < e.High; o++) if (e.IsAlive(o) && e.hp[o] > 0) alive++;
                int delayed = w.Stats.SpawnsDelayed - lastDelayed; lastDelayed = w.Stats.SpawnsDelayed;
                Console.WriteLine($"NECRO t={tick} day {sim.State.Clock.Day} {sim.State.Clock.Phase} id {e.IdOf(s)} at ({pos.x:0.0},{pos.y:0.0}) life {e.hp[s]:0}/{e.maxHp[s]:0} {(EnemyState)e.state[s]} target {e.targetId[s]} throw in {e.attackCooldown[s]:0.0}s summons {e.summonNext[s]}/{k.Summons.Length} in {e.summonIn[s]:0.0}s wall {(wall == float.MaxValue ? "none" : wall.ToString("0.0") + "m")} reach {k.AttackRange + k.Radius:0.0}m monsters {alive}/{e.Capacity} spawns refused {delayed}");
            }
        }

        static void Census(Hollowtide.Game.Sim sim, int tick, int phase)
        {
            var w = sim.World; var e = w.Enemies;
            var byKind = new Dictionary<string, int[]>();   // alive, on dead soil, gatherer, roamer, doomed, wave (tag > 0)
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                string n = w.Tables.Enemies[e.kind[s]].Name;
                if (!byKind.TryGetValue(n, out var c)) byKind[n] = c = new int[6];
                c[0]++;
                if (w.OnDeadSoil(new Vec2(e.x[s], e.y[s]))) c[1]++;
                if (e.gatherer[s]) c[2]++;
                if (e.homeR[s] > 0) c[3]++;
                if (e.doomed[s]) c[4]++;
                if (e.tag[s] > 0) c[5]++;
            }
            Console.WriteLine($"CENSUS t={tick} day {sim.State.Clock.Day} {(Phase)phase}: {byKind.Values.Sum(c => c[0])} monsters (alive, dead soil, sheltering, roaming, doomed, from a wave)");
            foreach (var kv in byKind.OrderByDescending(kv => kv.Value[0]).Take(12))
                Console.WriteLine($"  {kv.Key}: {string.Join(" ", kv.Value)}");
        }

        /// <summary>REPLAY_MILL=1 (monsters-mill): every 5 s of night, by kind, how many live, attack, walk or wait, and how many moved under 1 m since the last line (and where those stand on average).</summary>
        public static bool Mill => Environment.GetEnvironmentVariable("REPLAY_MILL") == "1";
        static readonly Dictionary<int, Vec2> lastAt = new Dictionary<int, Vec2>();

        static void MillLine(Hollowtide.Game.Sim sim, int tick)
        {
            var w = sim.World; var e = w.Enemies;
            var rows = new Dictionary<string, (int n, int att, int walk, int idle, int still, float sx, float sy, float gain)>();
            var fire = w.GoalPos;
            var seen = new Dictionary<int, Vec2>();
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                int id = e.IdOf(s); var p = new Vec2(e.x[s], e.y[s]); seen[id] = p;
                string n = w.Tables.Enemies[e.kind[s]].Name;
                rows.TryGetValue(n, out var r); r.n++;
                var st = (EnemyState)e.state[s];
                if (st == EnemyState.Attacking) r.att++; else if (st == EnemyState.Walking) r.walk++; else r.idle++;
                if (lastAt.TryGetValue(id, out var was)) { r.gain += Vec2.Dist(was, fire) - Vec2.Dist(p, fire); if (st != EnemyState.Attacking && Vec2.Dist(was, p) < 1f) { r.still++; r.sx += p.x; r.sy += p.y; } }
                rows[n] = r;
            }
            lastAt.Clear(); foreach (var kv in seen) lastAt[kv.Key] = kv.Value;
            Console.WriteLine($"MILL t={tick} " + string.Join(" | ", rows.OrderByDescending(kv => kv.Value.n).Take(8).Select(kv => $"{kv.Key} {kv.Value.n} (att {kv.Value.att} walk {kv.Value.walk} idle {kv.Value.idle}, closer {kv.Value.gain / kv.Value.n:0.0}m, still {kv.Value.still}{(kv.Value.still > 0 ? $" near ({kv.Value.sx / kv.Value.still:0},{kv.Value.sy / kv.Value.still:0})" : "")})")));
        }

        static bool IsNecro(World w, int id) => w.Enemies.TryResolve(id, out int s) && w.Tables.Enemies[w.Enemies.kind[s]].RaiseEverySeconds > 0;
        static string Name(World w, int kind) => kind >= 0 && kind < w.Tables.Enemies.Count ? w.Tables.Enemies[kind].Name : kind.ToString();
    }
}
