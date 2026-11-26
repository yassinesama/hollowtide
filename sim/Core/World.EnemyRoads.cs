using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // How an enemy walks its road: lanes, corridors, chasing, the cells it may step on, the walls on its way.
    public sealed partial class World
    {
        /// <summary>This wall or gate piece burns (wood, plank); false for stone, Ironbound, or one already gone.</summary>
        bool WallBurns(int wallId) => Walls.TryResolve(wallId, out int ws) && Tables.Walls[Walls.items[ws].Kind].Burns;

        /// <summary>17 Nov, rules 21: the first wall piece on this kind's road from cell c (next its next cell) whose crossing is within range of pos; 0: none (or something else blocks first).</summary>
        int WallOnRoad(EnemyKind k, FlowField field, int c, int next, Vec2 pos, float range)
        {
            int a = c, b = next;
            for (int guard = 0; guard < 64 && b >= 0 && b != a; guard++)
            {
                var mid = (Grid.CellCentre(a) + Grid.CellCentre(b)) * 0.5f;
                if (Vec2.Dist(pos, mid) > range) return 0;
                int bl = ThingAhead(k, a, b);
                if (bl != 0) return Ids.Kind(bl) == Ids.KindWall && PieceInShot(k, pos, range, bl) ? bl : 0;   // rules 111: a shooter's piece in reach and in a clear line
                a = b; b = field.NextCell(a);
            }
            return 0;
        }

        const float LaneFadeDistance = 16f;    // this near the goal a lane closes on the road

        /// <summary>
        /// A wave stays a front: an enemy with a lane reads the road's direction where its place on the centre line would be, so it walks beside the road
        /// and not into it. next becomes the tile that way. Rock, water, a cliff or a tile with no road ends the lane for good, so a pass is walked in file.
        /// </summary>
        bool LaneStep(int s, EnemyKind k, FlowField field, Vec2 pos, ref int next, out Vec2 dir)
        {
            dir = Vec2.Zero;
            if (!HasLane(s)) return false;
            var e = Enemies;
            float fade = Math.Min(1f, Vec2.Dist(pos, GoalPos) / LaneFadeDistance);
            var ghost = new Vec2(pos.x - e.laneX[s] * fade, pos.y - e.laneY[s] * fade);
            dir = BlendedDirection(field, ghost, Grid.CellOf(ghost));
            if (dir.LengthSq < 1e-6f) return false;
            float cell = Grid.CellSize;
            int ahead = Grid.CellOf(pos + dir * cell);
            if (!CanStep(k, pos, pos + dir * (cell * 0.5f)) || !Grid.InMap(pos + dir * cell) || Grid.Solid(ahead, lakesFrozen) || field.dist[ahead] == FlowField.Unreachable)
            {
                e.laneX[s] = 0; e.laneY[s] = 0;
                return false;
            }
            if (ahead != Grid.CellOf(pos)) next = ahead;
            return true;
        }

        /// <summary>Level 12: how far a marcher keeps its body from a cliff, rock or water beside the road, and how far to each side it looks for them.</summary>
        internal const float GroupClearance = 1f, CorridorLook = 16f;
        /// <summary>Level 12: a marcher looks to its sides once in this many ticks (staggered), 0.4 s.</summary>
        const int CorridorEvery = 8;

        /// <summary>How far this kind could walk from a in this direction, in steps of this length, up to max: open floor before the first cliff, rock, water or wall.</summary>
        internal float FreeAlong(EnemyKind k, Vec2 a, Vec2 dir, float max, float stepLength = 0.5f)
        {
            var prev = a;
            for (float d = stepLength; d <= max + 1e-3f; d += stepLength)
            {
                var p = a + dir * d;
                if (!Grid.InMap(p) || !CanStep(k, prev, p)) return d - stepLength;
                prev = p;
            }
            return max;
        }

        /// <summary>
        /// Level 12 (15 Nov, Yassine: "they should avoid the side walls (the canyon)", "organized huge groups"): a marcher keeps its place across the
        /// floor as a share of its width there, so a group narrows through a pass and widens after it in the same order, and stays GroupClearance off
        /// a cliff or rock beside the road. Where the floor is open on a side (wider than CorridorLook) it only keeps clear of the near side. It never
        /// gives its lane up: where its step would not go, it follows the road this tick.
        /// </summary>
        bool CorridorStep(int s, EnemyKind k, FlowField field, Vec2 pos, ref int next, out Vec2 dir)
        {
            dir = Vec2.Zero;
            if (!HasLane(s)) return false;
            var e = Enemies;
            int c = Grid.CellOf(pos);
            var d = BlendedDirection(field, pos, c);
            if (d.LengthSq < 1e-6f) return false;
            d = d.Normalized;
            var a = new Vec2(-d.y, d.x);
            // The look to the sides every CorridorEvery ticks (staggered by slot), the point it steers for kept in between.
            if (float.IsNaN(e.laneTX[s]) || (Tick + s) % CorridorEvery == 0)
            {
                float l = FreeAlong(k, pos, a * -1f, CorridorLook, 1f), r = FreeAlong(k, pos, a, CorridorLook, 1f);
                float margin = k.Radius + GroupClearance;
                float across = 0f;
                if (l < CorridorLook || r < CorridorLook)
                {
                    // The floor as far as it looks: an open side counts as CorridorLook away, so beside one wall a group spreads out from it up to
                    // twice that, and the inside of a bend is not hugged (it was, when only the near wall counted).
                    float half = Math.Max(0f, (l + r) * 0.5f - margin);
                    float fade = Math.Min(1f, Vec2.Dist(pos, GoalPos) / LaneFadeDistance);
                    across = (r - l) * 0.5f + e.laneFrac[s] * half * fade;
                    e.laneTX[s] = pos.x + a.x * across; e.laneTY[s] = pos.y + a.y * across;
                }
                else { e.laneTX[s] = 0f; e.laneTY[s] = float.PositiveInfinity; }   // open both sides: its old lane until the next look
            }
            float want = (e.laneTX[s] - pos.x) * a.x + (e.laneTY[s] - pos.y) * a.y;   // how far across (toward a) it should be from where it stands
            if (float.IsInfinity(e.laneTY[s]))
            {
                // No wall in sight either side: it keeps its lane off the road as before level 12 (the road read where its place on the centre
                // line would be), so a front on open ground keeps its width.
                float fade = Math.Min(1f, Vec2.Dist(pos, GoalPos) / LaneFadeDistance);
                var ghost = new Vec2(pos.x - e.laneX[s] * fade, pos.y - e.laneY[s] * fade);
                if (Grid.InMap(ghost))
                {
                    var g = BlendedDirection(field, ghost, Grid.CellOf(ghost));
                    if (g.LengthSq > 1e-6f) d = g.Normalized;
                }
                want = 0f;
            }
            float steer = Math.Abs(want) < 0.15f ? 0f : Math.Max(-1f, Math.Min(1f, want * 0.4f));
            dir = (d + a * steer).Normalized;
            if (!CanStep(k, pos, pos + dir * (Grid.CellSize * 0.5f))) dir = d;
            int ahead = Grid.CellOf(pos + dir * Grid.CellSize);
            if (ahead != c && Grid.InMap(pos + dir * Grid.CellSize) && field.dist[ahead] != FlowField.Unreachable) next = ahead;
            return true;
        }

        /// <summary>How far round, in cells each way, a hunter on foot looks for a walk to its quarry when the straight line is blocked.</summary>
        public const int ChaseSearch = 32;

        // The hunter's search buffers: made once, reused every tick (a stamp per search, so nothing is cleared).
        int[] chaseSeen, chaseFrom, chaseQueue;
        int chaseStamp;

        /// <summary>Can a walker of this kind walk the straight line from a to b (a quarter cell at a time)? Walls do not count: it breaks those.</summary>
        internal bool LineWalkable(EnemyKind k, Vec2 a, Vec2 b)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            var prev = a;
            for (int i = 1; i <= steps; i++)
            {
                var p = a + (b - a) * (i / (float)steps);
                int ca = Grid.CellOf(prev), cb = Grid.CellOf(p);
                if (ca != cb && Grid.InMap(p))
                {
                    if (Grid.Solid(cb, lakesFrozen) && !SwimsIn(k, cb)) return false;
                    if (!k.Climbs && Grid.CliffBetween(ca, cb)) return false;
                    if (DiagonalCorner(ca, cb, out int s1, out int s2) && ((Grid.Solid(s1, lakesFrozen) && !SwimsIn(k, s1)) || (Grid.Solid(s2, lakesFrozen) && !SwimsIn(k, s2)))) return false;
                }
                prev = p;
            }
            return true;
        }

        /// <summary>
        /// The first cell of the shortest four way walk from cell from to within reach of dest (half plus a cell and a half), through ground this kind
        /// can step on (walls count as open: it breaks them), within ChaseSearch cells; beyond that, toward the reachable cell nearest dest.
        /// -1 when it already stands as near as it can get.
        /// </summary>
        int[] chaseDist;

        /// <summary>
        /// 11 Nov night, walking distance target choice: the walk, in cells, from cell from to every cell this kind can reach within ChaseSearch cells
        /// (four ways, the same ground rule as ChaseNextCell: walls open, cliffs closed unless it climbs). Read with WalkCells; a fresh stamp each call.
        /// </summary>
        int WalkFill(EnemyKind k, int from) => ChaseFlood(k, from, true, default, -1f, out _, out _);

        /// <summary>
        /// The chase searches' one flood from cell from, four ways, over the cells ChaseStepOpen lets this kind step on. dist: each new cell
        /// keeps its walk in cells (chaseDist, for WalkFill); otherwise the cell it was reached from (chaseFrom, for ChaseNextCell). With a
        /// reach (reach2, its square, 0 or more) it stops on the first cell within it of dest (found) and keeps the cell nearest dest so far
        /// (closest, from to begin with). No delegate: a chase runs every tick and allocates nothing. Gives the search's stamp.
        /// </summary>
        int ChaseFlood(EnemyKind k, int from, bool dist, Vec2 dest, float reach2, out int found, out int closest)
        {
            int n = Grid.Width * Grid.Height;
            if (chaseSeen == null || chaseSeen.Length != n) { chaseSeen = new int[n]; chaseFrom = new int[n]; chaseQueue = new int[n]; chaseStamp = 0; }
            if (dist && (chaseDist == null || chaseDist.Length != n)) chaseDist = new int[n];
            int stamp = ++chaseStamp;
            int fx = from % Grid.Width, fy = from / Grid.Width;
            int head = 0, tail = 0;
            found = -1; closest = from;
            float closestD = reach2 >= 0f ? Vec2.DistSq(Grid.CellCentre(from), dest) : 0f;
            chaseSeen[from] = stamp; if (dist) chaseDist[from] = 0; else chaseFrom[from] = -1;
            chaseQueue[tail++] = from;
            while (head < tail)
            {
                int c = chaseQueue[head++];
                for (int d = 0; d < 4; d++)
                {
                    int nb = Neighbour(c, d);
                    if (!ChaseStepOpen(k, c, nb, fx, fy, stamp)) continue;
                    chaseSeen[nb] = stamp; if (dist) chaseDist[nb] = chaseDist[c] + 1; else chaseFrom[nb] = c;
                    chaseQueue[tail++] = nb;
                    if (reach2 < 0f) continue;
                    float dd = Vec2.DistSq(Grid.CellCentre(nb), dest);
                    if (dd <= reach2) { found = nb; return stamp; }
                    if (dd < closestD) { closestD = dd; closest = nb; }
                }
            }
            return stamp;
        }

        /// <summary>
        /// The chase searches' step from cell c to its neighbour nb (-1 off the map): not seen yet in this search, within ChaseSearch tiles of
        /// (fx, fy) where it started, not solid (water only for a swimmer), and no cliff between unless the kind climbs.
        /// </summary>
        bool ChaseStepOpen(EnemyKind k, int c, int nb, int fx, int fy, int stamp)
        {
            if (nb < 0 || chaseSeen[nb] == stamp) return false;
            int x = nb % Grid.Width, y = nb / Grid.Width;
            if (Math.Abs(x - fx) > ChaseSearch || Math.Abs(y - fy) > ChaseSearch) return false;
            if (Grid.Solid(nb, lakesFrozen) && !SwimsIn(k, nb)) return false;
            return (k.Climbs || !Grid.CliffBetween(c, nb)) && !(chaseWallsShut && Grid.WallBetween(c, nb) != 0);   // rules 117: a hunter's way round goes through holes
        }

        /// <summary>This enemy walks a lane (its place beside the road's centre line is set).</summary>
        bool HasLane(int s) => Enemies.laneX[s] != 0 || Enemies.laneY[s] != 0;

        /// <summary>The walk in cells to this cell from the last WalkFill, or -1 when it was not reached.</summary>
        int WalkCells(int stamp, int cell) => cell >= 0 && chaseSeen[cell] == stamp ? chaseDist[cell] : -1;

        int ChaseNextCell(EnemyKind k, int from, Vec2 dest, float half)
        {
            float reach = half + Grid.CellSize * 1.5f;
            chaseWallsShut = Rules >= RulesOwnWay; ChaseFlood(k, from, false, dest, reach * reach, out int found, out int closest); chaseWallsShut = false;
            if (found < 0) found = closest;                                   // the quarry is beyond the search: the reachable cell nearest it
            if (found == from) return -1;
            while (chaseFrom[found] != from && chaseFrom[found] >= 0) found = chaseFrom[found];
            return found;
        }

        /// <summary>Can a walker of this kind step from a to b? Not into rock, woods or open water, and not over a cliff unless it climbs.</summary>
        bool CanStep(EnemyKind k, Vec2 a, Vec2 b)
        {
            if (!Grid.InMap(b)) return !Grid.InMap(a); // spawned outside the map: free to walk in
            int ca = Grid.CellOf(a), cb = Grid.CellOf(b);
            if (ca == cb) return true;
            // Never into a blocked cell. One that ends up inside one (pushed into a tree) may only step out onto open ground, never
            // on through more rock or woods (that let a runner cross a sealed pass).
            if (Grid.Solid(cb, lakesFrozen) && !SwimsIn(k, cb)) return false;
            if (!k.Ethereal && Grid.WallBetween(ca, cb) != 0) return false;
            if (!k.Climbs && Grid.CliffBetween(ca, cb)) return false;
            // Across a corner: both side cells must be open too, or a walker slips between two rocks touching at a corner.
            if (DiagonalCorner(ca, cb, out int s1, out int s2) && !Grid.Solid(ca, lakesFrozen))
            {
                if ((Grid.Solid(s1, lakesFrozen) && !SwimsIn(k, s1)) || (Grid.Solid(s2, lakesFrozen) && !SwimsIn(k, s2))) return false;
                if (!k.Climbs && (Grid.CliffBetween(ca, s1) || Grid.CliffBetween(ca, s2))) return false;
            }
            return true;
        }

        /// <summary>The first standing wall piece (not a gate it could break any more easily than a wall: gates count too) crossed by the straight line from a to b, or 0.</summary>
        int WallOnLine(Vec2 a, Vec2 b)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (Grid.CellSize * 0.25f)));
            int prev = Grid.CellOf(a);
            for (int i = 1; i <= steps; i++)
            {
                var p = a + (b - a) * (i / (float)steps);
                int c = Grid.CellOf(p);
                if (c == prev) continue;
                int w = Grid.WallBetween(prev, c);
                if (w == 0 && prev % Grid.Width != c % Grid.Width && prev / Grid.Width != c / Grid.Width)
                {
                    // A diagonal step past a corner: shielded when both ways round the corner cross a wall.
                    DiagonalCorner(prev, c, out int s1, out int s2);
                    int w1 = Grid.WallBetween(prev, s1) != 0 ? Grid.WallBetween(prev, s1) : Grid.WallBetween(s1, c);
                    int w2 = Grid.WallBetween(prev, s2) != 0 ? Grid.WallBetween(prev, s2) : Grid.WallBetween(s2, c);
                    w = w1 != 0 && w2 != 0 ? w1 : 0;
                }
                if (w != 0 && Walls.TryResolve(w, out int ws) && Walls.items[ws].Hp > 0) return w;
                prev = c;
            }
            return 0;
        }

        /// <summary>A swimmer goes into lake and river water (and under ice).</summary>
        bool SwimsIn(EnemyKind k, int cell) => k.Swims != 0 && Grid.Swimmable(cell);

        /// <summary>A swimmer in the water now (lake or river, or a ford), for the harpoon pier and the skimming barrel.</summary>
        bool InWater(int s) => Tables.Enemies[Enemies.kind[s]].Swims != 0 && Grid.Swimmable(Grid.CellOf(Enemies.x[s], Enemies.y[s]));

        /// <summary>True when a and b touch only at a corner; s1 and s2 are the two cells beside that corner.</summary>
        bool DiagonalCorner(int a, int b, out int s1, out int s2)
        {
            int w = Grid.Width, ax = a % w, ay = a / w, bx = b % w, by = b / w;
            s1 = ay * w + bx; s2 = by * w + ax;
            return ax != bx && ay != by;
        }

        void MoveEnemy(int s, EnemyKind k, Vec2 pos, Vec2 dir, float step, EventBuffer events)
        {
            Enemies.windup[s] = 0; // on the move: a swing being wound up is dropped
            var e = Enemies; if (Rules >= RulesNewMonsters) dir = Formation(s, k, pos, dir);   // rules 133: a war drum's shielders take the front
            var to = new Vec2(F32.MulAdd(dir.x, step, pos.x), F32.MulAdd(dir.y, step, pos.y));   // rounded at each step on every runtime (F32)
            if (!k.Flies && !CanStep(k, pos, to))
            {
                // Rock, woods, water or a cliff ahead (a walker with no road heads straight on): slide along it, or stand.
                var alongX = new Vec2(to.x, pos.y);
                var alongY = new Vec2(pos.x, to.y);
                if (CanStep(k, pos, alongX)) to = alongX;
                else if (CanStep(k, pos, alongY)) to = alongY;
                else to = pos;
            }
            if (!k.Flies && !k.Ethereal && Rules >= RulesWallStandOff) to = KeepOffWalls(k, pos, to);
            e.x[s] = to.x;
            e.y[s] = to.y;
            if (k.IgnitesOnTouch) IgniteBelts(new Vec2(e.x[s], e.y[s]), k.Radius + 0.4f, e.IdOf(s), events);
            FaceEnemy(s, dir);
            e.state[s] = (byte)EnemyState.Walking;
            e.targetId[s] = 0;
        }
    }
}
