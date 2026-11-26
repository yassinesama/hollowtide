using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Day roamers: their home, their form under the moons, their shelter at dawn.
    public sealed partial class World
    {
        // ----- day roamers -----

        /// <summary>How near a day roamer notices a unit (a special one too), a building or a belt and goes for it.</summary>
        float RoamSight => Tables.RoamSight;   // limits "roamSightTiles"

        /// <summary>Is this point on dead soil (daylight spares an enemy there).</summary>
        /// <summary>
        /// 15 Nov, level 12 (his day 5: 1839 runners standing on the dead soil): at dawn, of the night's wave still alive on the dead soil, the first
        /// cap of each spawn point (the nearest one, by slot) wait there on a short leash until the dark and march first then; the rest burn as off it.
        /// The gathering by day is gone, so this is all that stands on the map by day besides the day roamers.
        /// </summary>
        public void ShelterAtDawn(List<Vec2> portals, int cap, EventBuffer events)
        {
            Releasing = false;
            if (portals.Count == 0) return;
            var kept = new int[portals.Count];
            var e = Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0 || e.doomed[s] || e.tag[s] <= 0) continue;   // a wave's (a negative tag is spared by day anyway)
                var k = Tables.Enemies[e.kind[s]];
                if (k.Stationary) continue;
                var p = new Vec2(e.x[s], e.y[s]);
                if (!OnDeadSoil(p)) continue;                                                  // off it, daylight burns it as ever
                int near = 0;
                for (int r = 1; r < portals.Count; r++) if (Vec2.DistSq(p, portals[r]) < Vec2.DistSq(p, portals[near])) near = r;
                if (kept[near] < cap)
                {
                    kept[near]++;
                    e.homeX[s] = p.x; e.homeY[s] = p.y; e.homeR[s] = ShelterLeash; e.wanderIn[s] = 0;
                    e.gatherer[s] = true; e.releaseIn[s] = 0;
                }
                else
                {
                    e.doomed[s] = true;
                    e.doomLeft[s] = LightKillSeconds;
                    events.Add(CoreEvents.LightBurnStarted, e.IdOf(s), e.kind[s], 0, LightKillSeconds, p);
                }
            }
        }

        /// <summary>How far a sheltering leftover strays from where dawn found it.</summary>
        float ShelterLeash => Tables.ShelterLeash;   // limits "shelterLeashTiles"

        /// <summary>16 Nov, rules 17: tonight's form for every enemy at night (Forms.Night, FullMoon or BloodMoon), set by the game at the night's start.</summary>
        [SaveAdded(7)] public byte MoonTonight = Forms.Night;
        /// <summary>16 Nov: daylight still burns enemies in this game though the rules have day forms (a guided game: its scripted nights end on a dawn that clears them).</summary>
        [SaveAdded(8)] public bool DawnBurns;

        /// <summary>An enemy's form now: by day the day form, on its dead soil the night form; at night tonight's (a moon's on a moon night).</summary>
        public byte FormOf(int s)
        {
            if (!Daylight) return Rules >= RulesMoons ? MoonTonight : Forms.Night;
            return Rules >= RulesMoons && OnDeadSoil(new Vec2(Enemies.x[s], Enemies.y[s])) ? Forms.Night : Forms.Day;
        }

        /// <summary>The form's number for this enemy (0 speed, 1 damage, 2 hp, 3 size); 1 before rules 17.</summary>
        public float FormMul(int s, int what) => Rules < RulesMoons ? 1f : Tables.FormValue(FormOf(s), what);

        /// <summary>
        /// 26 Nov: the one walking pace of an enemy now, metres a second: its row's speed, times its form's, times its slow while slowed, times its own
        /// pace (a summons' "speed" coefficient, rules 132; 1 for everyone else). A charge's run and the unstick walk keep the row's speed.
        /// </summary>
        internal float WalkSpeed(int s)
        {
            var e = Enemies;
            float own = e.pace[s] > 0 ? e.pace[s] : 1f;
            float walk = Tables.Enemies[e.kind[s]].Speed * FormMul(s, 0) * ((e.effects[s] & (byte)Effects.Slowed) != 0 ? e.slowFactor[s] : 1f) * own; return Rules >= RulesNewMonsters ? DrumPace(s, walk) : walk;   // rules 133: a war drum's pack walks at its pack pace
        }

        public bool OnDeadSoil(Vec2 p)
        {
            int c = Grid.CellOf(p);
            return c >= 0 && Grid.deadSoil[c];
        }

        /// <summary>Makes this enemy a day roamer (10 Nov): it stays within radius metres of home and goes for what comes close.</summary>
        public void SetHome(int id, Vec2 home, float radius)
        {
            if (!Enemies.TryResolve(id, out int s)) return;
            Enemies.homeX[s] = home.x; Enemies.homeY[s] = home.y; Enemies.homeR[s] = Math.Max(0.1f, radius); Enemies.wanderIn[s] = 0;
        }

        /// <summary>
        /// A day roamer: a unit (a special one too) within RoamSight and not far past its leash, it goes for (the fight itself is the plain unit-in-reach
        /// rule); else the nearest building, wall or belt within RoamSight, it walks up to and hits; else it strolls to a random point within its leash.
        /// </summary>
        void StepRoamer(int s, EnemyKind k, Vec2 pos, float reach, float step, EventBuffer events)
        {
            var e = Enemies;
            var home = new Vec2(e.homeX[s], e.homeY[s]);
            float leash = e.homeR[s];
            int u = NearestUnit(pos, RoamSight);
            if (u >= 0 && Vec2.Dist(home, new Vec2(Units.x[u], Units.y[u])) <= leash + RoamSight)
            {
                MoveEnemy(s, k, pos, (new Vec2(Units.x[u], Units.y[u]) - pos).Normalized, step, events);
                return;
            }
            int sid = k.AttacksNothing ? 0 : FindSmash(pos, RoamSight, k);
            if (sid != 0 && sid != GoalId)
            {
                Vec2 at;
                if (Buildings.TryResolve(sid, out int sb))
                {
                    ref Building tb = ref Buildings.items[sb];
                    at = tb.Pos;
                    if (RectGap(pos, tb) <= reach) { AttackBuilding(s, k, ref tb, events); return; }
                }
                else if (Walls.TryResolve(sid, out int ws))
                {
                    at = ClosestOnSegment(pos, Walls.items[ws].From, Walls.items[ws].To);
                    if (Vec2.Dist(pos, at) <= reach + 0.3f) { AttackBlocker(s, k, sid, events); return; }
                }
                else if (BeltPieces.TryResolve(sid, out int bp))
                {
                    ref BeltPiece tp = ref BeltPieces.items[bp];
                    at = ClosestOnSegment(pos, tp.From, tp.To);
                    if (Vec2.Dist(pos, at) <= reach + 0.3f) { HitBeltThing(s, k, ref tp.Hp, sid, at, events); return; }
                }
                else if (Splitters.TryResolve(sid, out int sp))
                {
                    ref Splitter ts = ref Splitters.items[sp];
                    at = ts.Pos;
                    if (Vec2.Dist(pos, at) <= reach + 0.3f) { HitBeltThing(s, k, ref ts.Hp, sid, at, events); return; }
                }
                else at = pos;
                if (Vec2.DistSq(at, pos) > 1e-4f) { MoveEnemy(s, k, pos, (at - pos).Normalized, step, events); return; }
            }
            // Nothing near: stroll. A new point every RoamWanderSeconds or on arrival; one it cannot reach is given up when the time runs out.
            e.wanderIn[s] -= SimTime.Dt;
            var to = new Vec2(e.wanderX[s], e.wanderY[s]);
            if (e.wanderIn[s] <= 0 || Vec2.Dist(pos, to) < 1f)
            {
                float a = Rng.Range(0f, 6.2831853f), r = leash * (float)Math.Sqrt(Rng.Range(0f, 1f));
                to = new Vec2(home.x + DetMath.Cos(a) * r, home.y + DetMath.Sin(a) * r);
                e.wanderX[s] = to.x; e.wanderY[s] = to.y; e.wanderIn[s] = Tables.RoamWanderSeconds;
            }
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
            if (Vec2.Dist(pos, to) > 0.5f) MoveEnemy(s, k, pos, (to - pos).Normalized, step * Tables.RoamStrollShare, events); // a stroll, not a march
        }
    }
}
