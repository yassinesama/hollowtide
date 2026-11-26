#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 19 Nov night, rules 68 (Yassine, design 19 Nov: a siege engine throws a live small one over the walls; it lands, takes half its life,
    // and attacks where it fell): a thrower (EnemyKind.ThrowsKind) with a live one of that kind beside it
    // loads it instead of its own shot and throws it at what it aims at. In the air it is hit only by what hits flyers; it lands near the aim on
    // ground it can stand on, hurts what is around, loses a share of its full life, and from then on walks and fights as usual, wherever it fell.
    public sealed partial class World
    {
        public sealed class Flight
        {
            public int By;
            public float FromX, FromY, ToX, ToY, Left, Total, LandDamage, LandRadius, LifeLoss;
        }

        /// <summary>Thrown enemies in the air, by id.</summary>
        [SaveAdded(25)] Dictionary<int, Flight> flights;

        /// <summary>This enemy (slot) is in the air, thrown.</summary>
        internal bool Aloft(int s) => flights != null && flights.Count > 0 && flights.ContainsKey(Enemies.IdOf(s));

        /// <summary>Read by the snapshot and tests: the thrown one's flight, 0 to 1 done; -1 when it is not in the air.</summary>
        public float FlightDone(int enemyId) => flights != null && flights.TryGetValue(enemyId, out var f) ? 1f - f.Left / Math.Max(0.01f, f.Total) : -1f;

        /// <summary>
        /// A thrower about to shoot at aim: with a live one of its throwsKind within reach, it throws that one instead. True: thrown (the shot is spent).
        /// </summary>
        bool TryThrow(int s, EnemyKind k, Vec2 aim, EventBuffer events)
        {
            if (Rules < RulesThrow || k.ThrowsKind < 0) return false;
            var e = Enemies;
            var pos = new Vec2(e.x[s], e.y[s]);
            float reach = k.LoadReachTiles * Grid.CellSize + k.Radius;
            int best = -1; float bestD = float.MaxValue;
            int n = enemyBuckets.Query(pos, reach, queryBuffer);
            for (int i = 0; i < n; i++)
            {
                int o = queryBuffer[i];
                if (o == s || !e.IsAlive(o) || e.hp[o] <= 0 || e.kind[o] != k.ThrowsKind || Aloft(o)) continue;
                int oid = e.IdOf(o);
                if (Climbing(oid)) continue;
                float d = Vec2.Dist(pos, new Vec2(e.x[o], e.y[o]));
                if (d <= reach && (d < bestD || (d == bestD && oid < e.IdOf(best)))) { bestD = d; best = o; }
            }
            if (best < 0) return false;
            int id = e.IdOf(best);
            var from = new Vec2(e.x[best], e.y[best]);
            // Off its pile: it is in the sling now (the game layer hears of it too).
            if (piles != null && piles.TryGetValue(id, out var p)) { pileGrid?.Remove(PileKey(p.Wall, p.Slot, p.Row)); piles.Remove(id); }
            Hooks.PickedUp(this, id, e.kind[best], from, events);
            followOf?.Remove(id); escortOf?.Remove(id);   // rules 71: thrown, it is an escort no more
            float scatter = k.ThrowScatterTiles * Grid.CellSize;
            float ang = Rng.Range(0f, 6.2831853f), r = scatter * (float)Math.Sqrt(Rng.Range(0f, 1f));
            var to = LandingSpot(e.kind[best], new Vec2(aim.x + DetMath.Cos(ang) * r, aim.y + DetMath.Sin(ang) * r));
            float secs = Math.Max(0.2f, k.ThrowFlightSeconds);
            (flights ??= new Dictionary<int, Flight>())[id] = new Flight
            {
                By = e.IdOf(s), FromX = pos.x, FromY = pos.y, ToX = to.x, ToY = to.y, Left = secs, Total = secs,
                LandDamage = EnemyDamage(s, k.ThrowLandDamage), LandRadius = k.ThrowLandRadiusTiles * Grid.CellSize, LifeLoss = k.ThrowLifeLoss,
            };
            e.x[best] = pos.x; e.y[best] = pos.y;
            e.state[best] = (byte)EnemyState.Idle; e.targetId[best] = 0; e.windup[best] = 0; e.unstickLeft[best] = 0;
            e.laneX[best] = 0; e.laneY[best] = 0;
            events.Add(CoreEvents.Loaded, e.IdOf(s), e.kind[s], id, secs, to);   // Pos: where it will come down
            events.Add(CoreEvents.ShotFired, e.IdOf(s), CoreEvents.ThrownBody, id, secs, pos);
            e.state[s] = (byte)EnemyState.Attacking;
            FaceEnemy(s, aim - pos);
            e.attackCooldown[s] = 1f / Math.Max(0.01f, k.AttacksPerSecond);
            Hooks.AfterThrow(this, s, k);   // rules 79: the game layer's turn (its last escort gone, it may go on)
            return true;
        }

        /// <summary>19 Nov, rules 52 (a wave row's "follows"): enemy id to the kind it follows, from wherever it is (an escort its thrower; the game layer may give it other meanings).</summary>
        [SaveAdded(23)] internal Dictionary<int, int> followOf;

        /// <summary>This enemy follows that kind.</summary>
        public void Follows(int enemyId, int followedKind) { if (Rules >= RulesWaveRows) (followOf ??= new Dictionary<int, int>())[enemyId] = followedKind; }

        /// <summary>Rules 71: an escort's thrower, by the escort's id.</summary>
        [SaveAdded(25)] Dictionary<int, int> escortOf;
        /// <summary>Rules 74: seconds each escort has waited by a thrower that is not attacking.</summary>
        [SaveAdded(25)] Dictionary<int, float> escortWait;
        // how long an escort waits is its thrower's row (EnemyKind.EscortWaitSeconds)

        /// <summary>This thrower (id) still has a live escort.</summary>
        internal bool Escorted(int throwerId)
        {
            if (escortOf != null) foreach (var kv in escortOf) if (kv.Value == throwerId && Enemies.TryResolve(kv.Key, out int es) && Enemies.hp[es] > 0) return true;
            return false;
        }

        /// <summary>
        /// 19 Nov night, rules 71 (design: in world's scene none was loaded, the small ones outran the thrower): one whose wave row follows a kind that throws its
        /// kind is that thrower's ammo. It keeps beside the nearest such thrower, within its load reach, at its pace, and does nothing else until it is
        /// thrown; with no such thrower alive it goes on as a normal one. True: it stepped as an escort.
        /// </summary>
        bool EscortStep(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            int id = e.IdOf(s);
            if (!followOf.TryGetValue(id, out int fk) || fk < 0 || fk >= Tables.Enemies.Count || Tables.Enemies[fk].ThrowsKind != e.kind[s]) return false;
            int ts = -1;
            if (escortOf != null && escortOf.TryGetValue(id, out int tid) && e.TryResolve(tid, out int t0) && e.hp[t0] > 0) ts = t0;
            if (ts < 0)
            {
                ts = NearestAlive(fk, pos);
                if (ts < 0) { followOf.Remove(id); escortOf?.Remove(id); return false; }   // no thrower left: a normal one from here
                (escortOf ??= new Dictionary<int, int>())[id] = e.IdOf(ts);
            }
            var tk = Tables.Enemies[fk];
            var at = new Vec2(e.x[ts], e.y[ts]);
            float keep = Math.Max(0.5f, tk.LoadReachTiles * Grid.CellSize * 0.6f) + tk.Radius;
            if (Rules >= RulesStuckLob)
            {
                // 19 Nov night, rules 74 (content's night 6: 25 escorts boxed their thrower in on the dead soil): they keep behind it, and one
                // whose thrower has not attacked for EscortWaitSeconds goes on as a normal one.
                escortWait ??= new Dictionary<int, float>();
                escortWait.TryGetValue(id, out float waited);
                waited = e.state[ts] == (byte)EnemyState.Attacking ? 0f : waited + SimTime.Dt;
                if (waited >= tk.EscortWaitSeconds) { followOf.Remove(id); escortOf?.Remove(id); escortWait.Remove(id); return false; }
                escortWait[id] = waited;
                var face = Facing(ts);
                if (face.LengthSq > 1e-6f) at -= face.Normalized * keep;   // its place: behind the thrower
                keep = 1f;
            }
            float d0 = Vec2.Dist(pos, at);
            e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; e.windup[s] = 0;
            if (d0 <= keep) return true;
            float step = Math.Min(k.Speed * SimTime.Dt, d0 - keep * 0.8f);
            if (step > 0) MoveEnemy(s, k, pos, (at - pos).Normalized, step, events);
            return true;
        }

        /// <summary>
        /// A blow that comes down on a spot (a thrown one's landing, an enemy's splash shot): every building but the goal, wall piece and unit
        /// within radius takes damage (ForceHit, dealt by by), but the one with id except (already hit). Gives what was dealt.
        /// </summary>
        float HurtAround(Vec2 at, float radius, float damage, int except, EventBuffer events, int by = 0)
        {
            var hit = hurtAround ??= new List<int>(16);   // 23 Nov: one list kept, a night tick allocates nothing
            hit.Clear();
            // Rules 124: what comes down from the sky reaches its own floor and lower, never up a cliff. Buildings first, then walls and units, as always.
            foreach (var t in ThingsAround(at, radius, ReachWay.Fall, Around.Buildings)) if (t.Slot != goalSlot) hit.Add(Buildings.items[t.Slot].Id);
            foreach (var t in ThingsAround(at, radius, ReachWay.Fall, Around.Walls | Around.Units)) hit.Add(t.Kind == Around.Walls ? Walls.items[t.Slot].Id : Units.IdOf(t.Slot));
            float dealt = 0f;
            foreach (int hid in hit) if (hid != except && ForceHit(hid, damage, false, events, by)) dealt += damage;
            return dealt;
        }

        [NotSaved] List<int>? hurtAround, flameLit;   // the splash's and the sweeping flame's lists, kept

        /// <summary>
        /// 22 Nov, rules 99 (board hollowtide/necro-meteor, his meteor "of stones and fire"): an enemy whose shot has a splash (content
        /// "splashTiles") hurts what is round where it lands too, its own target aside (that one took the hit already).
        /// </summary>
        internal void EnemySplash(int enemyId, EnemyKind k, Vec2 at, float damage, int target, EventBuffer events)
        {
            float blast = BlastRadius(k);
            if (blast <= 0f) return;
            HurtAround(at, blast, damage, target, events, enemyId);
            if (Rules >= RulesSplashBurns && k.Shot!.SplashBurns) LightWoodAround(at, blast, enemyId, events);
            events.Add(CoreEvents.ProjectileLanded, enemyId, k.Shot!.Projectile, 0, blast, at);
        }

        /// <summary>
        /// 26 Nov (board hollowtide/windup-radius, for the meteor circle): how far round its landing spot this kind's shot hurts, in metres
        /// (content "splashTiles"), 0 when it hurts only what it strikes. The one answer the splash above and the picture both read.
        /// </summary>
        public float BlastRadius(EnemyKind k) => Rules >= RulesMeteor && k.Shot != null && k.Shot.Splash > 0f ? k.Shot.Splash : 0f;

        /// <summary>
        /// 22 Nov, rules 103 (his meteor: "heavy dmg to walls and burn wooden ones. Same for turret"): every wooden wall piece, building (the
        /// goal aside), belt tile and trap within radius of at catches fire and burns down in Tables.BurnSecondsWood, as in the dragon's flame
        /// (rules 64). Stone and iron do not burn.
        /// </summary>
        void LightWoodAround(Vec2 at, float radius, int by, EventBuffer events)
        {
            float secs = Math.Max(0.1f, Tables.BurnSecondsWood);
            foreach (var t in ThingsAround(at, radius, ReachWay.Fall, Around.Walls | Around.Buildings | Around.Belts | Around.Traps))   // rules 124: its own floor and lower
                switch (t.Kind)
                {
                    case Around.Walls:
                        ref Wall tw = ref Walls.items[t.Slot];
                        if (Tables.Walls[tw.Kind].Material == Materials.Wood) LightWall(by, ref tw, (tw.From + tw.To) * 0.5f, secs, WoodWallDps(0f, secs, tw), events);
                        break;
                    case Around.Buildings:
                        ref Building tb = ref Buildings.items[t.Slot];
                        if (t.Slot != goalSlot && tb.Material == 0) LightBuilding(by, ref tb, secs, tb.MaxHp / secs, events);
                        break;
                    case Around.Belts:
                        ref BeltPiece q = ref BeltPieces.items[t.Slot];
                        if (Vec2.Dist(at, q.Pos) <= radius) LightBelt(by, ref q, secs, q.MaxHp / secs, events);   // a belt tile by its middle, as always
                        break;
                    case Around.Traps:
                        ref Trap tt = ref Traps.items[t.Slot];
                        if (Tables.Traps[tt.Kind].Material == Materials.Wood) LightTrap(by, ref tt, secs, events);
                        break;
                }
        }

        /// <summary>The nearest spot to want this kind can stand on: open ground, no building, wall or rock (a spiral out to 8 tiles); want when none.</summary>
        Vec2 LandingSpot(int kind, Vec2 want)
        {
            var k = Tables.Enemies[kind];
            int c0 = Grid.CellOf(want);
            if (c0 >= 0 && Grid.InMap(want) && !Grid.Solid(c0, lakesFrozen) && Grid.blocker[c0] == 0 && CanStep(k, want, want)) return want;
            float cell = Grid.CellSize;
            for (int ring = 1; ring <= 8; ring++)
            {
                Vec2 best = default; float bestD = float.MaxValue; bool found = false;
                for (int dy = -ring; dy <= ring; dy++)
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                        var q = new Vec2(want.x + dx * cell, want.y + dy * cell);
                        if (!Grid.InMap(q)) continue;
                        int c = Grid.CellOf(q);
                        if (c < 0 || Grid.Solid(c, lakesFrozen) || Grid.blocker[c] != 0) continue;
                        var at = Grid.CellCentre(c);
                        if (!CanStep(k, at, at)) continue;
                        float d = Vec2.DistSq(at, want);
                        if (d < bestD) { bestD = d; best = at; found = true; }
                    }
                if (found) return best;
            }
            return want;
        }

        /// <summary>One tick of a thrown one in the air. False when it is not in the air (it steps as usual).</summary>
        bool StepFlight(int s, EnemyKind k, EventBuffer events)
        {
            var e = Enemies;
            int id = e.IdOf(s);
            if (!flights.TryGetValue(id, out var f)) return false;
            f.Left -= SimTime.Dt;
            float t = Math.Min(1f, 1f - f.Left / f.Total);
            e.x[s] = f.FromX + (f.ToX - f.FromX) * t;
            e.y[s] = f.FromY + (f.ToY - f.FromY) * t;
            e.state[s] = (byte)EnemyState.Idle;
            if (f.Left > 0) return true;
            flights.Remove(id);
            var at = new Vec2(f.ToX, f.ToY);
            e.x[s] = at.x; e.y[s] = at.y;
            // The landing: what is around takes the blow.
            float dealt = f.LandDamage > 0 && f.LandRadius > 0 ? HurtAround(at, f.LandRadius, f.LandDamage, 0, events) : 0f;
            e.hp[s] -= e.maxHp[s] * f.LifeLoss;
            events.Add(CoreEvents.ThrownLanded, id, e.kind[s], (int)Math.Round(Math.Max(0f, e.hp[s])), dealt, at);
            return true;
        }
    }
}
