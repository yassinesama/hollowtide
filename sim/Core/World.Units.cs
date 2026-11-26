#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Your own units: their step, their orders, and their way round walls.
    public sealed partial class World
    {
        // ----- units -----

        void StepUnits(EventBuffer events)
        {
            float dt = SimTime.Dt;
            var u = Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s) || u.hp[s] <= 0) continue;
                if (u.cooldown[s] > 0) u.cooldown[s] -= dt;
                u.idle[s] = IdleReason.None; // set again below if it stops (11 Nov night)
                u.stepFromX[s] = u.x[s]; u.stepFromY[s] = u.y[s];       // for MoveX, MoveY (12 Nov, screen only)
                if ((u.focus[s] != 0 || u.attackMove[s]) && StepOrdered(s, events)) continue;
                var pos = new Vec2(u.x[s], u.y[s]);
                var order = new Vec2(u.orderX[s], u.orderY[s]);
                float d = Vec2.Dist(pos, order);
                if (d > 0.25f)
                {
                    float step = Math.Min(d, u.speed[s] * UnitSpeedScale * dt);
                    var dir = UnitDirection(pos, order, d);
                    // Walls (not gates) and open water stop our own people: never step into one from outside it.
                    int here = Grid.CellOf(pos), there = Grid.CellOf(pos.x + dir.x * step, pos.y + dir.y * step);
                    if (there != here && (StopsUnits(there) || Grid.CliffBetween(here, there) || Grid.WallStopsUnits(here, there)))
                    {
                        // 19 Nov night, rules 84: a step that cuts a corner into what stops it slides along whichever side is open instead (on a slope's
                        // top row beside the plateau's cliff, the step north is open while the corner is a cliff).
                        if (Rules >= RulesRampFootprint && DiagonalCorner(here, there, out int c1, out int c2))
                        {
                            bool open1 = !StopsUnits(c1) && !Grid.CliffBetween(here, c1) && !Grid.WallStopsUnits(here, c1);
                            bool open2 = !StopsUnits(c2) && !Grid.CliffBetween(here, c2) && !Grid.WallStopsUnits(here, c2);
                            int hx = here % Grid.Width;
                            if (open1 || open2)
                            {
                                // c1/c2: the side cells; move only along the axis that leads into the open one
                                int open = open1 ? c1 : c2;
                                if (open % Grid.Width != hx) u.x[s] = F32.MulAdd(dir.x, step, u.x[s]); else u.y[s] = F32.MulAdd(dir.y, step, u.y[s]);
                                u.state[s] = (byte)UnitState.Walking;
                                continue;
                            }
                        }
                        u.state[s] = (byte)UnitState.Idle; u.idle[s] = IdleReason.NoPath; continue;
                    }
                    if (DiagonalCorner(here, there, out int side1, out int side2) && !StopsUnits(here)
                        && (StopsUnits(side1) || StopsUnits(side2) || Grid.CliffBetween(here, side1) || Grid.CliffBetween(here, side2)))
                    {
                        // Squeezing past a corner: slide along whichever side is open instead.
                        if (!StopsUnits(side1) && !Grid.CliffBetween(here, side1) && !Grid.WallStopsUnits(here, side1)) { u.x[s] = F32.MulAdd(dir.x, step, u.x[s]); }
                        else if (!StopsUnits(side2) && !Grid.CliffBetween(here, side2) && !Grid.WallStopsUnits(here, side2)) { u.y[s] = F32.MulAdd(dir.y, step, u.y[s]); }
                        else { u.state[s] = (byte)UnitState.Idle; u.idle[s] = IdleReason.NoPath; continue; }
                        u.state[s] = (byte)UnitState.Walking;
                        continue;
                    }
                    u.x[s] = F32.MulAdd(dir.x, step, u.x[s]); u.y[s] = F32.MulAdd(dir.y, step, u.y[s]);
                    u.facing[s] = dir.AngleDegrees;
                    u.state[s] = (byte)UnitState.Walking;
                    u.targetId[s] = 0;
                    // On the march behind a leader: a running fight, shooting at half the rate. A special unit (the one the player steers)
                    // keeps shooting at the full rate while it walks.
                    if ((u.following[s] || u.special[s]) && u.cooldown[s] <= 0 && !u.holdFire[s])
                    {
                        int mt = FindForUnit(s, new Vec2(u.x[s], u.y[s]), u.range[s]);
                        if (mt >= 0)
                        {
                            var ms = shots[u.shot[s]];
                            u.targetId[s] = Enemies.IdOf(mt);
                            Fire(ms, ms.Damage, u.IdOf(s), new Vec2(u.x[s], u.y[s]), mt, u.hitsAir[s], u.range[s], events);
                            u.cooldown[s] = (u.special[s] ? 1f : 2f) / Math.Max(0.01f, ms.ShotsPerSecond);
                            u.lastShotTick[s] = Tick;
                        }
                    }
                    continue;
                }
                if (u.holdFire[s]) { u.state[s] = (byte)UnitState.Idle; u.targetId[s] = 0; continue; } // busy hands: no shooting
                var shot = shots[u.shot[s]];
                // 13 Nov (the bot tournament: melee units dealt nothing): a blow's reach is from body to body. Enemies stood 1.8 m off, centre to
                // centre, hitting a unit whose 1.5 m never reached them; a melee unit's reach adds MeleeBodies for the two bodies touching.
                float reach = u.range[s] <= UnitMeleeRange && !u.special[s] ? u.range[s] + MeleeBodies : u.range[s];   // the player's own keeps his blade's own reach
                int target = FindForUnit(s, pos, reach);
                if (target < 0) { u.state[s] = (byte)UnitState.Idle; u.targetId[s] = 0; u.idle[s] = IdleReason.NoTarget; continue; }
                u.state[s] = (byte)UnitState.Attacking;
                u.targetId[s] = Enemies.IdOf(target);
                u.facing[s] = new Vec2(Enemies.x[target] - pos.x, Enemies.y[target] - pos.y).AngleDegrees;
                if (u.cooldown[s] > 0) continue;
                Fire(shot, shot.Damage, u.IdOf(s), pos, target, u.hitsAir[s], reach, events);
                u.cooldown[s] = 1f / Math.Max(0.01f, shot.ShotsPerSecond);
                u.lastShotTick[s] = Tick;
            }
            AimAndMove();
        }

        /// <summary>
        /// 12 Nov, for the screen only (the weapon faces the target, the legs the walk): after the step, each unit's move this tick as a unit vector,
        /// and the enemy it aims at: its target this tick, else the one it last shot while that one lives and stays within its range plus half a metre.
        /// Reads the step, changes nothing in it.
        /// </summary>
        void AimAndMove()
        {
            var u = Units;
            for (int s = 0; s < u.High; s++)
            {
                if (!u.IsAlive(s)) continue;
                float dx = u.x[s] - u.stepFromX[s], dy = u.y[s] - u.stepFromY[s];
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len > 1e-4f) { u.moveX[s] = dx / len; u.moveY[s] = dy / len; } else { u.moveX[s] = 0; u.moveY[s] = 0; }
                if (u.targetId[s] != 0 && Ids.Kind(u.targetId[s]) == Ids.KindEnemy) { u.aimId[s] = u.targetId[s]; continue; }
                int aim = u.aimId[s];
                if (aim == 0) continue;
                float reach = u.range[s] + 0.5f;
                if (!Enemies.TryResolve(aim, out int es) || Enemies.hp[es] <= 0 || Vec2.DistSq(new Vec2(u.x[s], u.y[s]), new Vec2(Enemies.x[es], Enemies.y[es])) > reach * reach) u.aimId[s] = 0;
            }
        }

        /// <summary>How much farther than its own range a unit on an attack-move sees an enemy to go for.</summary>
        public const float AttackMoveSight = 4f;

        /// <summary>
        /// The 10 Nov orders. A unit with a focus enemy walks to its own range of it and shoots it until it dies, then stands (or, on an attack-move,
        /// walks on to its end point). On an attack-move with no focus it takes the first enemy within its range plus AttackMoveSight, and drops
        /// the attack-move once it stands at the end point. True when it fought this tick (the plain step is skipped); false lets it walk.
        /// </summary>
        bool StepOrdered(int s, EventBuffer events)
        {
            var u = Units;
            var pos = new Vec2(u.x[s], u.y[s]);
            int es = -1;
            if (u.focus[s] != 0)
            {
                bool gone = !Enemies.TryResolve(u.focus[s], out es) || Enemies.hp[es] <= 0 || (!u.hitsAir[s] && Tables.Enemies[Enemies.kind[es]].Flies);
                if (gone)
                {
                    u.focus[s] = 0; es = -1;
                    if (u.attackMove[s]) { u.orderX[s] = u.destX[s]; u.orderY[s] = u.destY[s]; }
                    else { u.orderX[s] = pos.x; u.orderY[s] = pos.y; }
                }
            }
            if (es < 0 && u.attackMove[s])
            {
                int t = FindForUnit(s, pos, u.range[s] + AttackMoveSight);
                if (t >= 0) { u.focus[s] = Enemies.IdOf(t); es = t; }
                else
                {
                    var dest = new Vec2(u.destX[s], u.destY[s]);
                    u.orderX[s] = dest.x; u.orderY[s] = dest.y;
                    if (Vec2.Dist(pos, dest) <= 0.3f) u.attackMove[s] = false;
                    return false;
                }
            }
            if (es < 0) return false;
            var ep = new Vec2(Enemies.x[es], Enemies.y[es]);
            float d = Vec2.Dist(pos, ep);
            float reach = u.range[s] + Tables.Enemies[Enemies.kind[es]].Radius * 0.5f;
            if (d > reach)
            {
                var stand = ep + (pos - ep) / Math.Max(1e-4f, d) * (u.range[s] * 0.8f);
                u.orderX[s] = stand.x; u.orderY[s] = stand.y;
                return false;
            }
            // 23 Nov, rules 113 (design: an ordered target is no way through the rock): its arrow's flight blocked, it walks toward it.
            int flight = UnitFlightOf(s);
            if (flight >= 0 && !Reaches(pos, es, ReachWay.Flight, Tables.UnitShotFromMetres, flight)) { u.orderX[s] = ep.x; u.orderY[s] = ep.y; return false; }
            u.orderX[s] = pos.x; u.orderY[s] = pos.y;
            u.state[s] = (byte)UnitState.Attacking;
            u.targetId[s] = u.focus[s];
            u.facing[s] = (ep - pos).AngleDegrees;
            if (u.holdFire[s] || u.cooldown[s] > 0) return true;
            var shot = shots[u.shot[s]];
            Fire(shot, shot.Damage, u.IdOf(s), pos, es, u.hitsAir[s], u.range[s] + 1f, events);
            u.cooldown[s] = 1f / Math.Max(0.01f, shot.ShotsPerSecond);
            u.lastShotTick[s] = Tick;
            return true;
        }

        /// <summary>Gives units and towers their 10 Nov orders: attack this enemy (focus) or attack-move to a point. Clears both with focus 0 and no point.</summary>
        internal void OrderUnit(int s, int focus, Vec2? attackMoveTo)
        {
            var u = Units;
            u.following[s] = false;
            u.focus[s] = focus;
            u.attackMove[s] = attackMoveTo != null;
            if (attackMoveTo != null) { u.destX[s] = attackMoveTo.Value.x; u.destY[s] = attackMoveTo.Value.y; u.orderX[s] = u.destX[s]; u.orderY[s] = u.destY[s]; }
        }

        // ----- your own units find their way round walls -----

        const int UnitFieldCount = 8;
        FlowField[] unitFields;
        int[] unitFieldGoal, unitFieldVersion, unitFieldUsed;
        /// <summary>Goes up whenever a wall or building appears or goes, or the lakes freeze or thaw: cached unit fields are then stale.</summary>
        internal int structureVersion;

        /// <summary>
        /// Which way a unit should step toward its order: straight when nothing solid is in the way,
        /// otherwise along a flow field toward the order's cell (walls solid, gates open). Fields are cached, eight at most.
        /// </summary>
        Vec2 UnitDirection(Vec2 pos, Vec2 order, float d)
        {
            var straight = (order - pos) / d;
            if (LineOpenForUnits(pos, order)) return straight;
            int goal = Grid.CellOf(order);
            if (!Grid.OpenForUnits(goal, lakesFrozen, 0))
            {
                // Ordered onto a wall, a building or a tree: find the way to the open cell beside it nearest to us, then walk at it.
                int near = NearestOpenBeside(goal, pos);
                if (near < 0 || near == Grid.CellOf(pos)) return straight;
                goal = near;
            }
            var field = UnitField(goal);
            int c = Grid.CellOf(pos);
            int next = field.NextCell(c);
            if (next < 0) return straight;
            return (Grid.CellCentre(next) - pos).Normalized;
        }

        /// <summary>The open cell within two cells of goal nearest to pos (ties to the lower index), or -1.</summary>
        int NearestOpenBeside(int goal, Vec2 pos)
        {
            int w = Grid.Width, gx = goal % w, gy = goal / w, best = -1;
            float bd = float.MaxValue;
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = gx + dx, y = gy + dy;
                    if (x < 0 || y < 0 || x >= w || y >= Grid.Height) continue;
                    int c = y * w + x;
                    if (!Grid.OpenForUnits(c, lakesFrozen, 0)) continue;
                    float d = Vec2.DistSq(Grid.CellCentre(c), pos) + 4f * (dx * dx + dy * dy); // close to the goal first, then to us
                    if (d < bd) { bd = d; best = c; }
                }
            return best;
        }

        bool LineOpenForUnits(Vec2 a, Vec2 b)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Min(128, Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.5f))));
            int last = Grid.CellOf(a);
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                int c = Grid.CellOf(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
                if (c == last) continue;
                if (last >= 0 && DiagonalCorner(last, c, out int s1, out int s2) && (!Grid.OpenForUnits(s1, lakesFrozen, 0) || !Grid.OpenForUnits(s2, lakesFrozen, 0))) return false;
                // 22 Nov, rules 104 (map's abbey west way: the player's leader stuck bouncing at a slope foot's corner): a diagonal past a cliff
                // corner is not a straight way, as the units' road (FlowField) never takes one. Before, the line from one spot looked open and
                // the next spot's did not, so the unit stepped forward and was sent back for ever.
                if (Rules >= RulesCornerLine && last >= 0 && DiagonalCorner(last, c, out s1, out s2) && (Grid.CliffBetween(last, s1) || Grid.CliffBetween(last, s2) || Grid.CliffBetween(s1, c) || Grid.CliffBetween(s2, c))) return false;
                if (last >= 0 && (Grid.CliffBetween(last, c) || Grid.WallStopsUnits(last, c))) return false;
                last = c;
                if (!Grid.OpenForUnits(c, lakesFrozen, 0)) return false;
            }
            return true;
        }

        FlowField UnitField(int goalCell)
        {
            if (unitFields == null)
            {
                // Made on first need, so a world with no walls never pays for them.
                unitFields = new FlowField[UnitFieldCount];
                unitFieldGoal = new int[UnitFieldCount];
                unitFieldVersion = new int[UnitFieldCount];
                unitFieldUsed = new int[UnitFieldCount];
                for (int i = 0; i < UnitFieldCount; i++) { unitFields[i] = new FlowField(Grid); unitFieldGoal[i] = -1; }
            }
            int oldest = 0;
            for (int i = 0; i < UnitFieldCount; i++)
            {
                if (unitFieldGoal[i] == goalCell && unitFieldVersion[i] == structureVersion) { unitFieldUsed[i] = Tick; return unitFields[i]; }
                if (unitFieldUsed[i] < unitFieldUsed[oldest]) oldest = i;
            }
            unitFields[oldest].BuildForUnits(goalCell, lakesFrozen);
            unitFieldGoal[oldest] = goalCell;
            unitFieldVersion[oldest] = structureVersion;
            unitFieldUsed[oldest] = Tick;
            return unitFields[oldest];
        }

        /// <summary>A cell our people cannot step into: open water, rock, woods, a tree. Walls stand on edges: Grid.WallStopsUnits.</summary>
        bool StopsUnits(int cell) => Grid.Solid(cell, lakesFrozen);

        /// <summary>What a walker going from cell to ahead must break first: a wall on the edge between them, else what stands on that cell, belts and merges too.</summary>
        int ThingAhead(EnemyKind k, int cell, int ahead)
        {
            // A big body looks further than the next cell: walk there one side at a time so no wall edge on the way is skipped.
            int gw = Grid.Width, cx = cell % gw, cy = cell / gw, ax = ahead % gw, ay = ahead / gw;
            for (int guard = 0; guard < 16 && Math.Max(Math.Abs(ax - cx), Math.Abs(ay - cy)) > 1; guard++)
            {
                int nx = cx, ny = cy;
                if (Math.Abs(ax - cx) >= Math.Abs(ay - cy)) nx += Math.Sign(ax - cx); else ny += Math.Sign(ay - cy);
                int t = ThingNext(k, cy * gw + cx, ny * gw + nx);
                if (t != 0) return t;
                cx = nx; cy = ny;
            }
            return ThingNext(k, cy * gw + cx, ahead);
        }

        int ThingNext(EnemyKind k, int cell, int ahead)
        {
            int w = Grid.WallBetween(cell, ahead);
            if (w != 0) return w;
            if (Grid.blocker[ahead] != 0) return k.IgnoresTowers && IsTower(Grid.blocker[ahead]) ? 0 : Grid.blocker[ahead];
            if (k.AttacksNothing) return 0;                                 // nothing stops it on a belt: it walks over
            if (beltAt[ahead] > 0) return BeltPieces.items[beltAt[ahead] - 1].Id;
            if (forkAt[ahead] > 0) return Splitters.items[forkAt[ahead] - 1].Id;
            if (buildingAt[ahead] <= 0 || !Working(buildingAt[ahead] - 1)) return 0;
            if (k.IgnoresTowers && Tables.Buildings[Buildings.items[buildingAt[ahead] - 1].Kind].Role == BuildingRole.Tower) return 0; // a kind that ignores towers walks round them
            return Buildings.items[buildingAt[ahead] - 1].Id;
        }

        bool IsTower(int id) => Ids.Kind(id) == Ids.KindBuilding && Buildings.TryResolve(id, out int b) && Tables.Buildings[Buildings.items[b].Kind].Role == BuildingRole.Tower;
    }
}
