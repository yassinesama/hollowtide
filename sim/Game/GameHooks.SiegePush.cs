using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 19 Nov night, rules 79 (Yassine: "they never reach the tower, they attack from so far, we get stale like this. Even if they destroy
    // everything, they can't win the game"): a siege engine always pushes the fight forward. After SiegeHoldSeconds lobbing from one spot, or once
    // its last escort is thrown, it rolls on its road for SiegeStep before it stops to lob again; once the rest of the night's wave is dead it rolls
    // straight in. Rolling, it shoots nothing but the fire, which it shoots as soon as the fire is in its reach. So every one ends the night inside
    // the towers' reach, dead, or shooting the fire.
    public sealed partial class GameHooks
    {
        /// <summary>Rules 79: seconds each siege engine has lobbed since its last roll, by id.</summary>
        [SaveAdded(25)] Dictionary<int, float> siegeClock;
        /// <summary>Rules 79: seconds of rolling left, by id (float.MaxValue: in to the fire).</summary>
        [SaveAdded(25)] Dictionary<int, float> siegeRoll;
        /// <summary>Rules 79: a rolling engine comes on until the fire is within this share of its reach.</summary>
        // how close it comes is its row's SiegeCloseShare
        [NotSaved] int siegeAloneTick = -1;
        [NotSaved] bool siegeAlone;
        /// <summary>Rules 79: tonight's wave had others than siege engines (seen alive since the light went); cleared by daylight.</summary>
        [SaveAdded(25)] bool siegeHadOthers;

        /// <summary>Read by the snapshot and tests: this siege engine is rolling forward (rules 79).</summary>
        public bool SiegeRolling(int enemyId) => siegeRoll != null && siegeRoll.TryGetValue(enemyId, out float left) && left > 0;

        /// <summary>At night, every enemy left that is part of the wave is a siege engine (the rest dead or gone). Once a tick.</summary>
        bool OnlySiegeLeft(World w)
        {
            if (siegeAloneTick == w.Tick) return siegeAlone;
            siegeAloneTick = w.Tick;
            siegeAlone = false;
            if (w.Daylight) { siegeHadOthers = false; return false; }
            var e = w.Enemies;
            bool any = false;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                var k = w.Tables.Enemies[e.kind[s]];
                if (k.Stationary || e.homeR[s] > 0) continue;
                if (!(k is GameEnemyKind g && g.SiegeWalls)) { siegeHadOthers = true; return false; }
                any = true;
            }
            return siegeAlone = any && siegeHadOthers;   // the rest of a wave that had others: a night of engines alone keeps its clock
        }

        /// <summary>Rules 79: start a roll of one step for this engine (a fresh clock after).</summary>
        void SiegeRollOn(World w, int s, GameEnemyKind k)
        {
            int id = w.Enemies.IdOf(s);
            (siegeRoll ??= new Dictionary<int, float>())[id] = k.SiegeStep / Math.Max(0.1f, k.Speed);
            siegeClock?.Remove(id);
        }

        /// <summary>
        /// Rules 79, called for a siege engine before it looks for something to lob at. True when it rolls this tick (it shoots nothing then, the
        /// world walks its road); shotFire is set when it shot the fire instead (its turn is done).
        /// </summary>
        bool SiegeRolls(World w, int s, GameEnemyKind k, Vec2 pos, float reach, EventBuffer events, out bool shotFire)
        {
            shotFire = false;
            var e = w.Enemies;
            int id = e.IdOf(s);
            float dt = SimTime.Dt;
            if (OnlySiegeLeft(w)) (siegeRoll ??= new Dictionary<int, float>())[id] = float.MaxValue;   // the rest of the wave is gone: in to the fire
            float left = siegeRoll != null && siegeRoll.TryGetValue(id, out float l) ? l : 0f;
            if (left > 0)
            {
                // The fire within SiegeCloseShare of its reach: it stops and shoots it (the end of its road). Close, not at full reach, so the towers
                // round the fire reach it there (a 22 m lob against an 18 m arrow tower).
                int goal = w.GoalSlot;
                if (goal >= 0 && w.Buildings.IsAlive(goal) && World.RectGap(pos, w.Buildings.items[goal]) <= reach * k.SiegeCloseShare)
                {
                    siegeRoll.Remove(id);
                    w.AttackBuilding(s, k, ref w.Buildings.items[goal], events);
                    shotFire = true;
                    return false;
                }
                if (left != float.MaxValue) { left -= dt; if (left <= 0) siegeRoll.Remove(id); else siegeRoll[id] = left; }
                e.state[s] = (byte)EnemyState.Walking;
                e.targetId[s] = 0;
                return true;
            }
            if (e.state[s] == (byte)EnemyState.Attacking)
            {
                siegeClock ??= new Dictionary<int, float>();
                siegeClock.TryGetValue(id, out float held);
                held += dt;
                if (held >= k.SiegeHoldSeconds) { SiegeRollOn(w, s, k); return true; }
                siegeClock[id] = held;
            }
            return false;
        }

        /// <summary>Rules 79: after a throw, a thrower with no escort left rolls on.</summary>
        void SiegeAfterThrow(World w, int s, GameEnemyKind k)
        {
            if (w.Rules < GameRules.RulesSiegePush || !k.SiegeWalls) return;
            var e = w.Enemies;
            if (w.Escorted(e.IdOf(s))) return;
            // one of its kind of ammo still about it (in twice its load reach) is thrown first
            var pos = new Vec2(e.x[s], e.y[s]);
            float near = (k.LoadReachTiles * w.Grid.CellSize + k.Radius) * 2f;
            for (int o = 0; o < e.High; o++)
                if (o != s && e.IsAlive(o) && e.hp[o] > 0 && e.kind[o] == k.ThrowsKind && !w.Aloft(o) && Vec2.Dist(pos, new Vec2(e.x[o], e.y[o])) <= near) return;
            SiegeRollOn(w, s, k);
        }
    }
}
