using System;

namespace Hollowtide.Core
{
    // What the big ones do besides walking and hitting (DESIGN.md, 7 Nov, four bosses): a leap over a low wall, a breath that freezes
    // the nearest belt run, a smash that wrecks what it stands next to, kin left behind on death, and hide only towers get through.
    // Each is a field on the enemy kind; a kind without them does none of it.
    public sealed partial class World
    {
        /// <summary>How close (metres beyond its body) a smasher must stand to what it wrecks.</summary>
        public const float SmashReach = 0.6f;

        /// <summary>
        /// The breath and the smash, and a leap under way. True when the enemy does nothing else this tick (it is in the air).
        /// Allocates nothing.
        /// </summary>
        bool StepAbilities(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            var e = Enemies;
            float dt = SimTime.Dt;
            if (e.leapLeft[s] > 0)
            {
                e.leapLeft[s] -= dt;
                float t = k.LeapSeconds > 0 ? Math.Min(1f, 1f - e.leapLeft[s] / k.LeapSeconds) : 1f;
                if (e.leapLeft[s] <= 0) t = 1f;
                e.x[s] = e.leapFromX[s] + (e.leapToX[s] - e.leapFromX[s]) * t;
                e.y[s] = e.leapFromY[s] + (e.leapToY[s] - e.leapFromY[s]) * t;
                e.state[s] = (byte)EnemyState.Walking;
                e.targetId[s] = 0;
                return true;
            }
            if (k.BreathEverySeconds > 0 && k.BeltFreezeSeconds > 0)
            {
                e.abilityIn[s] -= dt;
                if (e.abilityIn[s] <= 0)
                {
                    e.abilityIn[s] += k.BreathEverySeconds;
                    FreezeNearestRun(s, k, pos, events);
                }
            }
            if (k.SmashEverySeconds > 0)
            {
                if (e.abilityIn[s] > 0) e.abilityIn[s] -= dt;
                if (e.abilityIn[s] <= 0 && SmashBeside(s, k, pos, events)) e.abilityIn[s] = k.SmashEverySeconds;
            }
            return false;
        }

        /// <summary>
        /// A wall this kind leaps instead of breaking: it takes off from where it stands and lands just past the wall, LeapSeconds later.
        /// False when it does not leap this one (too high a level, or nothing to land on past it).
        /// </summary>
        bool StartLeap(int s, EnemyKind k, int wallId, EventBuffer events)
        {
            if (k.LeapsWallLevel <= 0 || !Walls.TryResolve(wallId, out int ws)) return false;
            ref readonly Wall w = ref Walls.items[ws];
            if (Tables.Walls[w.Kind].Level > k.LeapsWallLevel) return false;
            var e = Enemies;
            var pos = new Vec2(e.x[s], e.y[s]);
            var at = ClosestOnSegment(pos, w.From, w.To);
            var away = at - pos;
            if (away.LengthSq < 1e-6f) away = new Vec2(DetMath.Cos(e.facing[s] * 3.14159265f / 180f), DetMath.Sin(e.facing[s] * 3.14159265f / 180f));
            var land = at + away.Normalized * (k.Radius + 0.5f);
            if (!Grid.InMap(land) || Grid.Solid(Grid.CellOf(land), lakesFrozen)) return false;
            e.leapLeft[s] = Math.Max(SimTime.Dt, k.LeapSeconds);
            e.leapFromX[s] = pos.x; e.leapFromY[s] = pos.y;
            e.leapToX[s] = land.x; e.leapToY[s] = land.y;
            e.facing[s] = away.AngleDegrees;
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
            e.windup[s] = 0;
            events.Add(CoreEvents.EnemyLeapt, e.IdOf(s), e.kind[s], wallId, k.LeapSeconds, land);
            return true;
        }

        /// <summary>The breath: the belt tile nearest to it and every tile of its run, up and down the line, stop for BeltFreezeSeconds.</summary>
        void FreezeNearestRun(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                float d = Vec2.DistSq(pos, BeltPieces.items[p].Pos);
                if (d < best) { best = d; nearest = p; }
            }
            if (nearest < 0) return;
            float seconds = k.BeltFreezeSeconds;
            int count = 0;
            // Down the line, then up it; a tile already given this breath ends the walk (a loop).
            for (int p = nearest, steps = 0; p >= 0 && steps < BeltPieces.High; steps++)
            {
                ref BeltPiece q = ref BeltPieces.items[p];
                if (q.FrozenLeft == seconds && steps > 0) break;
                q.FrozenLeft = seconds;
                count++;
                p = q.NextType == BeltNext.Piece && BeltPieces.IsAlive(q.NextSlot) ? q.NextSlot : -1;
            }
            for (int p = UpOf(nearest), steps = 0; p >= 0 && steps < BeltPieces.High; steps++)
            {
                ref BeltPiece q = ref BeltPieces.items[p];
                if (q.FrozenLeft == seconds) break;
                q.FrozenLeft = seconds;
                count++;
                p = UpOf(p);
            }
            ref readonly BeltPiece n = ref BeltPieces.items[nearest];
            events.Add(CoreEvents.BeltsFrozen, n.Id, count, Enemies.IdOf(s), seconds, n.Pos);
        }

        /// <summary>The belt tile that hands its items to this one (the one on its in side pointing at it), or -1.</summary>
        int UpOf(int piece)
        {
            ref readonly BeltPiece q = ref BeltPieces.items[piece];
            int n = Neighbour(q.Cell, q.In);
            if (n < 0) return -1;
            int a = beltAt[n] - 1, b = bridgeAt[n] - 1;
            if (a >= 0 && BeltPieces.items[a].NextType == BeltNext.Piece && BeltPieces.items[a].NextSlot == piece) return a;
            if (b >= 0 && BeltPieces.items[b].NextType == BeltNext.Piece && BeltPieces.items[b].NextSlot == piece) return b;
            return -1;
        }

        /// <summary>The smash: the nearest building or wall it stands next to is wrecked outright (never the goal). False when nothing is that close.</summary>
        bool SmashBeside(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            float reach = k.Radius + SmashReach;
            int building = -1, wall = -1;
            float best = float.MaxValue;
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Working(b) || b == goalSlot) continue;
                ref readonly Building tb = ref Buildings.items[b];
                if (tb.Protected) continue;
                float gap = RectGap(pos, tb);
                if (gap <= reach && gap < best) { best = gap; building = b; }
            }
            for (int w = 0; w < Walls.High; w++)
            {
                if (!Walls.IsAlive(w)) continue;
                ref readonly Wall tw = ref Walls.items[w];
                float gap = Vec2.Dist(pos, ClosestOnSegment(pos, tw.From, tw.To));
                if (gap <= reach && gap < best) { best = gap; wall = w; building = -1; }
            }
            int id = Enemies.IdOf(s);
            if (wall >= 0)
            {
                ref Wall tw = ref Walls.items[wall];
                tw.Hp = 0;
                events.Add(CoreEvents.Smashed, tw.Id, tw.Kind, id, 0, (tw.From + tw.To) * 0.5f);
                return true;
            }
            if (building >= 0)
            {
                ref Building tb = ref Buildings.items[building];
                tb.Hp = 0;
                events.Add(CoreEvents.Smashed, tb.Id, tb.Kind, id, 0, tb.Pos);
                return true;
            }
            return false;
        }

        /// <summary>A shot from anything but a tower does nothing to a kind only towers hurt.</summary>
        bool ShrugsOff(EnemyKind k, int sourceId)
        {
            if (!k.OnlyTowersHurt) return false;
            return !(Ids.Kind(sourceId) == Ids.KindBuilding && Buildings.TryResolve(sourceId, out int b) && Tables.Buildings[Buildings.items[b].Kind].Role == BuildingRole.Tower);
        }

        /// <summary>A kind that leaves kin behind: on its death (not by daylight) they stand up on its spot.</summary>
        void LeaveKin(int s, EventBuffer events)
        {
            var e = Enemies;
            var k = Tables.Enemies[e.kind[s]];
            if (k.OnDeathKind < 0 || k.OnDeathCount <= 0) return;
            if (e.doomed[s] && e.tag[s] >= 0 && e.doomLeft[s] <= 0) return; // the light took it: nothing stands up
            var pos = new Vec2(e.x[s], e.y[s]);
            for (int c = 0; c < k.OnDeathCount; c++)
            {
                var at = new Vec2(pos.x + Rng.Range(-1f, 1f), pos.y + Rng.Range(-1f, 1f));
                int child = SpawnEnemy(k.OnDeathKind, at);
                if (child == 0) Stats.SpawnsDelayed++;
                else events.Add(CoreEvents.EnemySpawned, child, k.OnDeathKind, e.IdOf(s), 0, at);
            }
        }
    }
}
