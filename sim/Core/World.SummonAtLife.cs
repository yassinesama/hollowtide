#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, rules 139 (his words on FTT-261: "spawn the boss monsters based on his hp, like 75% 2 hound, 50% drake, 25% ox and 0% just dies",
    /// and "spawn 2 runners and a blue archer when he has no other skills to throw, every second"). The rows say what and when
    /// (EnemyKind.SummonAtLife, IdleSummons); a full monster store holds a call back, never drops it: it comes the first tick there is room.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The calls by life, then the idle call. Both from rules 139; a row without the words does neither.</summary>
        void SummonsByLife(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            if (k.SummonAtLife != null) CallByLife(s, k, pos, events);
            if (k.IdleSummons != null && k.IdleSummonEverySeconds > 0) CallWhenIdle(s, k, pos, events);
        }

        /// <summary>Every entry whose life share it has fallen to, in order, once each. Allocates nothing.</summary>
        void CallByLife(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            var at = k.SummonAtLife!;
            int n = e.summonNext[s];
            while (n < k.Summons.Length && n < at.Length && e.hp[s] > 0 && e.hp[s] <= e.maxHp[s] * at[n])
            {
                int child = CallOne(s, k.Summons[n], n, pos, EnemyKind.SummonScale(k.SummonLife, n), EnemyKind.SummonScale(k.SummonDamage, n), EnemyKind.SummonScale(k.SummonSpeed, n), events);
                if (child == 0) break;                                           // the store is full: the same entry next tick
                events.Add(CoreEvents.Summoned, e.IdOf(s), k.Summons[n], child, n + 1, new Vec2(e.x[s], e.y[s]));
                n++;
            }
            e.summonNext[s] = n;
            e.nextSummon[s] = n < k.Summons.Length ? k.Summons[n] : -1;
            e.summonIn[s] = 0;                                                   // no clock: the bar shows the next kind only
        }

        /// <summary>The whole idle list, each IdleSummonEverySeconds, when none of its own blows is ready. A full store: the rest next tick.</summary>
        void CallWhenIdle(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            if (e.idleSummonIn[s] > 0) e.idleSummonIn[s] -= SimTime.Dt;
            if (e.idleSummonIn[s] > 0 || BlowReady(s)) return;
            var list = k.IdleSummons!;
            for (int n = 0; n < list.Length; n++)
                if (CallOne(s, list[n], n, pos, EnemyKind.SummonScale(k.IdleLife, n), EnemyKind.SummonScale(k.IdleDamage, n), EnemyKind.SummonScale(k.IdleSpeed, n), events) == 0) return;
            e.idleSummonIn[s] += k.IdleSummonEverySeconds;
        }

        /// <summary>Winding a blow up, or at its target with its blow ready to start.</summary>
        bool BlowReady(int s) => Enemies.windup[s] > 0 || (Enemies.state[s] == (byte)EnemyState.Attacking && Enemies.attackCooldown[s] <= 0);

        /// <summary>
        /// One called beside the caller, on its floor, of the night's strength times the coefficients; it leaves no body. EnemySpawned (Other the
        /// caller, Amount 2). 0 when the store is full (counted in Stats.SpawnsDelayed).
        /// </summary>
        int CallOne(int s, int kind, int n, Vec2 pos, float life, float damage, float speed, EventBuffer events)
        {
            var e = Enemies;
            var k = Tables.Enemies[e.kind[s]];
            float a = (e.summonNext[s] + n) * 2.4f;                              // each one on another side
            var spot = SameFloorSpot(pos, pos + new Vec2(DetMath.Cos(a), DetMath.Sin(a)) * (k.Radius + 2f));
            int child = SpawnEnemy(kind, spot, e.tag[s]);
            if (child == 0) { Stats.SpawnsDelayed++; return 0; }
            if (e.TryResolve(child, out int cs)) { e.raised[cs] = true; ScaleCalled(cs, life, damage, speed); }
            events.Add(CoreEvents.EnemySpawned, child, kind, e.IdOf(s), 2f, spot);
            return child;
        }

        /// <summary>Rules 132: a called one's life, hits and walking pace times its entry's coefficients (its own row is the one source of the rest).</summary>
        void ScaleCalled(int cs, float life, float damage, float speed)
        {
            var e = Enemies;
            e.hp[cs] *= life; e.maxHp[cs] *= life;
            e.strength[cs] *= damage;   // every hit it lands reads its strength (EnemyDamage, WallHit)
            e.pace[cs] = speed;         // WalkSpeed reads it
        }

        /// <summary>Rules 139: whether this one leaves a body for a summoner to raise (before: never a boss, a flyer or one raised once).</summary>
        bool LeavesBody(int s, EnemyKind k) => !Enemies.raised[s] && (Rules >= RulesSummonAtLife ? !k.Great || k.Raisable : !k.Great && !k.Flies);
    }
}
