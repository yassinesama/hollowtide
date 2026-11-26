using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // The dead: corpses, raising and summoning, sweeping the fallen.
    public sealed partial class World
    {
        // ----- the dead -----

        const int MaxCorpses = 256;
        readonly List<Corpse> corpses = new List<Corpse>(MaxCorpses);
        /// <summary>The bodies on the ground, oldest first (10 Nov): draw them; a necromancer stands them up.</summary>
        public IReadOnlyList<Corpse> Corpses => corpses;

        /// <summary>A plain enemy's body stays where it fell for CorpseSeconds; a boss, a flyer or one already raised once leaves none.</summary>
        void LeaveCorpse(int s)
        {
            var k = Tables.Enemies[Enemies.kind[s]];
            if (k.Great || k.Flies || Enemies.raised[s]) return;
            if (corpses.Count >= MaxCorpses) corpses.RemoveAt(0);
            corpses.Add(new Corpse { Kind = Enemies.kind[s], Pos = new Vec2(Enemies.x[s], Enemies.y[s]), SecondsLeft = Tables.CorpseSeconds });
        }

        void AgeCorpses(float dt)
        {
            int keep = 0;
            for (int i = 0; i < corpses.Count; i++)
            {
                var c = corpses[i];
                c.SecondsLeft -= dt;
                if (c.SecondsLeft > 0) corpses[keep++] = c;
            }
            if (keep < corpses.Count) corpses.RemoveRange(keep, corpses.Count - keep);
        }

        /// <summary>
        /// The necromancer's call (10 Nov): every RaiseEverySeconds, each body within RaiseRadius stands up again as its own kind at full health of
        /// the night's strength, and the body is gone. EnemySpawned per raised one (Amount 1), then BossSpecial with the count.
        /// </summary>
        void Raise(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            e.raiseIn[s] -= SimTime.Dt;
            if (e.raiseIn[s] > 0) return;
            e.raiseIn[s] += k.RaiseEverySeconds;
            float r2 = k.RaiseRadius * k.RaiseRadius;
            int count = 0, keep = 0;
            for (int i = 0; i < corpses.Count; i++)
            {
                var c = corpses[i];
                if (Vec2.DistSq(c.Pos, pos) > r2 || !Reaches(pos, c.Pos, ReachWay.Floor)) { corpses[keep++] = c; continue; } // 11 Nov night: an aura, its own floor only
                int child = SpawnEnemy(c.Kind, c.Pos, e.tag[s]);
                if (child == 0) { corpses[keep++] = c; Stats.SpawnsDelayed++; continue; }
                if (Enemies.TryResolve(child, out int cs)) e.raised[cs] = true;
                events.Add(CoreEvents.EnemySpawned, child, c.Kind, e.IdOf(s), 1f, c.Pos);
                count++;
            }
            if (keep < corpses.Count) corpses.RemoveRange(keep, corpses.Count - keep);
            if (count > 0) Hooks.Raised(this, s, count, k.RaiseRadius, pos, events);
        }

        /// <summary>
        /// The necromancer's summons (10 Nov): every SummonEverySeconds the next kind of its Summons list stands up beside it at the night's
        /// strength, once each, weakest first, then no more. EnemySpawned (Other the caller, Amount 2) then Summoned.
        /// </summary>
        void Summon(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            e.summonIn[s] -= SimTime.Dt;
            if (e.summonIn[s] > 0) return;
            int n = e.summonNext[s];
            float a = n * 2.4f;                                                  // each one on another side
            var at = SameFloorSpot(pos, pos + new Vec2(DetMath.Cos(a), DetMath.Sin(a)) * (k.Radius + 2f));
            int child = SpawnEnemy(k.Summons[n], at, e.tag[s]);
            if (child == 0) { e.summonIn[s] = 1f; Stats.SpawnsDelayed++; return; } // the store is full: try again in a second
            e.summonIn[s] += k.SummonEverySeconds;
            e.summonNext[s] = n + 1;
            e.nextSummon[s] = n + 1 < k.Summons.Length ? k.Summons[n + 1] : -1;
            if (e.nextSummon[s] < 0) e.summonIn[s] = 0;                          // the list is done: nothing more to count down
            if (Enemies.TryResolve(child, out int cs))
            {
                e.raised[cs] = true;                                             // no body to raise again
                if (Rules >= RulesSummonScale) ScaleSummons(cs, k, n);
            }
            events.Add(CoreEvents.EnemySpawned, child, k.Summons[n], e.IdOf(s), 2f, at);
            events.Add(CoreEvents.Summoned, e.IdOf(s), k.Summons[n], child, n + 1, at);
        }

        /// <summary>
        /// 26 Nov, rules 132 (his order: the monster's own row is the one source, the summoner only adds coefficients): the n-th summons comes out as
        /// any of its kind on that night would, then its life, its hits and its walking pace are times its entry's "life", "damage", "speed".
        /// </summary>
        void ScaleSummons(int cs, EnemyKind caller, int n)
        {
            var e = Enemies;
            float life = EnemyKind.SummonScale(caller.SummonLife, n);
            e.hp[cs] *= life; e.maxHp[cs] *= life;
            e.strength[cs] *= EnemyKind.SummonScale(caller.SummonDamage, n);   // every hit it lands reads its strength (EnemyDamage, WallHit)
            e.pace[cs] = EnemyKind.SummonScale(caller.SummonSpeed, n);         // WalkSpeed reads it
        }

        /// <summary>A living enemy whose kind holds the phase open (HoldsPhase).</summary>
        public bool PhaseHeld()
        {
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && e.hp[s] > 0 && Tables.Enemies[e.kind[s]].HoldsPhase) return true;
            return false;
        }

        void SweepDead(EventBuffer events)
        {
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] > 0) continue;
                Stats.EnemiesKilled++;
                bool blew = BlastOnDeath(s, events);   // rules 54: killed with its fuse burning, it blows up; blown up, it leaves no body
                events.Add(CoreEvents.Died, e.IdOf(s), e.kind[s], 1, 0, new Vec2(e.x[s], e.y[s]));
                if (!blew) LeaveCorpse(s);
                LeaveKin(s, events);
                OnEnemyDied?.Invoke(e.IdOf(s), e.kind[s], e.tag[s]);
                e.slots.Free(s);
            }
            var u = Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s) || u.hp[s] > 0) continue;
                if (!u.special[s]) Stats.UnitsLost++;
                events.Add(CoreEvents.Died, u.IdOf(s), u.kind[s], u.special[s] ? 3 : 2, 0, new Vec2(u.x[s], u.y[s])); // 3: a special unit (the game says more)
                u.slots.Free(s);
            }
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue;
                ref Building b = ref Buildings.items[s];
                // At most one BuildingDamaged per building per second, carrying everything taken since the last one.
                if (b.PendingDamage > 0 && Tick - b.LastDamageEventTick >= SimTime.TicksPerSecond)
                {
                    events.Add(CoreEvents.BuildingDamaged, b.Id, b.Kind, 0, b.PendingDamage, b.Pos);
                    b.PendingDamage = 0;
                    b.LastDamageEventTick = Tick;
                }
                if (b.Hp > 0 || b.Protected) continue;
                WreckBuilding(s, events);
            }
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p) || BeltPieces.items[p].Hp > 0) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                events.Add(CoreEvents.BeltDestroyed, piece.Id, 0, piece.Bridge ? 1 : 0, 0, new Vec2((piece.From.x + piece.To.x) * 0.5f, (piece.From.y + piece.To.y) * 0.5f));
                beltGaps.Add(new BeltGap { From = piece.From, To = piece.To, Pos = piece.Pos, Out = piece.Out });
                FreeBeltTile(p, false, piece.Id, piece.Pos); // the items are lost
            }
            for (int p = 0; p < Splitters.High; p++)
            {
                if (!Splitters.IsAlive(p) || Splitters.items[p].Hp > 0) continue;
                events.Add(CoreEvents.BeltDestroyed, Splitters.items[p].Id, 1, 0, 0, Splitters.items[p].Pos);
                FreeForkTile(p);
            }
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref Wall w = ref Walls.items[s];
                if (WallsHold && !w.Rising) { w.Hp = w.MaxHp; w.BurnLeft = 0; w.BurnDps = 0; continue; }   // the Range: blows land, nothing falls
                if (w.Hp > 0) continue;
                Stats.WallsLost++;
                events.Add(CoreEvents.WallDestroyed, w.Id, w.Kind, w.BurnLeft > 0 ? 1 : 0, 0, new Vec2((w.From.x + w.To.x) * 0.5f, (w.From.y + w.To.y) * 0.5f));
                LeaveRuin(w);   // rules 40: a ruin stays on its edge, blocking nothing
                Walls.slots.Free(s);
                StructureChanged(fell: true);
            }
        }

        /// <summary>Called when an enemy dies: (id, kind, tag). Set once by the game layer at creation; must not allocate.</summary>
        public Action<int, int, int> OnEnemyDied;
    }
}
