using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 17 Nov (design: "where is the trap"), the stake trap (TrapKind): placed as a strip of tiles in a row, crossed by enemies on foot, spent,
    // burnt by fire arrows, pushed by shields.
    public sealed partial class World
    {
        /// <summary>
        /// Why a strip of this kind from the tile at a to the tile at b cannot go down (null: it can), and its tiles' cells in order. The tiles are
        /// in one row or one column, 1 to MaxTiles of them, each on open ground of one floor (a road is ground), with no building, belt, fork,
        /// trap or enemy on it and no wall between two of them.
        /// </summary>
        public string CheckTrap(int kind, Vec2 a, Vec2 b, List<int> cells)
        {
            string why = TrapLine(kind, a, b, cells);
            if (why != null) return why;
            int floor = Grid.level[cells[0]];
            for (int i = 0; i < cells.Count; i++)
            {
                int c = cells[i];
                var centre = Grid.CellCentre(c);
                BlockedAt = centre;
                if (!Buildable(c)) return Unbuildable(c);
                if (Grid.level[c] != floor) return "cliff";
                if (i > 0 && Grid.WallBetween(cells[i - 1], c) != 0) return "blocked";
                if (forkAt[c] > 0 || beltAt[c] > 0) return "blocked";
                if (BuildingOn(c) >= 0) return "blocked";
                if (TrapOn(c) >= 0) return "blocked";
                if (EnemyOn(c)) return "enemy_in_the_way";
            }
            return null;
        }

        /// <summary>The cells of the drawn row, in order, or why the drag itself is wrong (kind, shape, length, map edge).</summary>
        string TrapLine(int kind, Vec2 a, Vec2 b, List<int> cells)
        {
            cells.Clear();
            if (kind < 0 || kind >= Tables.Traps.Count) return "unknown_kind";
            var k = Tables.Traps[kind];
            int ax = Grid.CellX(a.x), ay = Grid.CellY(a.y), bx = Grid.CellX(b.x), by = Grid.CellY(b.y);
            if (ax != bx && ay != by) return "bad_shape";
            int n = Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay)) + 1;
            if (k.MaxTiles > 0 && n > k.MaxTiles) return "too_long";   // 18 Nov: maxTiles 0, a line of any length
            int dx = Math.Sign(bx - ax), dy = Math.Sign(by - ay);
            for (int i = 0; i < n; i++)
            {
                int x = ax + dx * i, y = ay + dy * i;
                if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) return "out_of_map";
                cells.Add(y * Grid.Width + x);
            }
            return null;
        }

        /// <summary>
        /// 18 Nov, rules 37 (Yassine could not lay a row over his own trap): the drawn row tile by tile. tiles gets every cell of the row, why
        /// its reason per tile (null: a trap tile goes there), named for what is in the way: rock, forest, blocked (other ground no trap takes),
        /// trap_here, building_here, belt_in_the_way, enemy_in_the_way. The caller lays each stretch of free tiles on one floor with no wall
        /// between two of them as one trap. The result is why the drag itself is wrong, else null (even when no tile is free: the caller says so
        /// with the first tile's reason).
        /// </summary>
        public string PlanTrap(int kind, Vec2 a, Vec2 b, List<int> tiles, List<string> why)
        {
            why.Clear();
            string bad = TrapLine(kind, a, b, tiles);
            if (bad != null) return bad;
            for (int i = 0; i < tiles.Count; i++)
            {
                int c = tiles[i];
                string w = !Buildable(c) ? Unbuildable(c)
                    : forkAt[c] > 0 || beltAt[c] > 0 ? "belt_in_the_way"
                    : BuildingOn(c) >= 0 ? "building_here"
                    : TrapOn(c) >= 0 ? "trap_here"
                    : EnemyOn(c) ? "enemy_in_the_way" : null;
                why.Add(w);
            }
            return null;
        }

        /// <summary>The slot of a trap with a tile on this cell, or -1.</summary>
        public int TrapOn(int cell)
        {
            var at = Grid.CellCentre(cell);
            for (int s = 0; s < Traps.High; s++)
                if (Traps.IsAlive(s) && DistToStrip(at, Traps.items[s]) < Grid.CellSize * 0.5f) return s;
            return -1;
        }

        bool EnemyOn(int cell)
        {
            var at = Grid.CellCentre(cell);
            float half = Grid.CellSize * 0.5f;
            for (int s = 0; s < Enemies.High; s++)   // every one, not the buckets: they are sorted once a tick and one may have come since
            {
                if (!Enemies.IsAlive(s)) continue;
                float r = Tables.Enemies[Enemies.kind[s]].Radius;
                if (Math.Abs(Enemies.x[s] - at.x) < half + r && Math.Abs(Enemies.y[s] - at.y) < half + r) return true;
            }
            return false;
        }

        static float DistToStrip(Vec2 p, in Trap t)
        {
            var q = ClosestOnSegment(p, t.From, t.To);
            return Vec2.Dist(p, q);
        }

        /// <summary>18 Nov: where each trap's stakes point (0 north, 1 east, 2 south, 3 west), by trap id; none: north. Only the look.</summary>
        [SaveAdded(19)] Dictionary<int, int> trapFacing;

        /// <summary>Where this trap's stakes point, 0 north, 1 east, 2 south, 3 west.</summary>
        public int TrapFacing(int id) => trapFacing != null && trapFacing.TryGetValue(id, out int f) ? f : 0;

        /// <summary>The way a row from a to b faces when the player picks none: square to the row, away from the point given (the base).</summary>
        public static int TrapFacingAway(Vec2 a, Vec2 b, Vec2 from)
        {
            var mid = (a + b) * 0.5f;
            float dx = mid.x - from.x, dy = mid.y - from.y;
            bool alongX = Math.Abs(b.x - a.x) > Math.Abs(b.y - a.y), alongY = Math.Abs(b.y - a.y) > Math.Abs(b.x - a.x);
            bool northSouth = alongX || (!alongY && Math.Abs(dy) >= Math.Abs(dx));
            return northSouth ? (dy >= 0 ? 0 : 2) : (dx >= 0 ? 1 : 3);
        }

        /// <summary>Lays a strip checked by CheckTrap (cells in order) with its stakes pointing that way; the caller pays. Its id.</summary>
        public int AddTrap(int kind, List<int> cells, EventBuffer events, int facing)
        {
            int id = AddTrap(kind, cells, events);
            (trapFacing ??= new Dictionary<int, int>())[id] = ((facing % 4) + 4) % 4;
            return id;
        }

        /// <summary>
        /// A new strip's charges: 18 Nov, rules 42 (design: he pays per tile), the kind's charges for each of its tiles; before, the kind's
        /// charges whatever its length.
        /// </summary>
        public int TrapCharges(TrapKind k, int tiles) => Rules >= RulesTrapPerTile ? k.Charges * Math.Max(1, tiles) : k.Charges;

        /// <summary>Lays a strip checked by CheckTrap (cells in order); the caller pays. Its id.</summary>
        public int AddTrap(int kind, List<int> cells, EventBuffer events)
        {
            if (!Traps.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many traps");
            var k = Tables.Traps[kind];
            Traps.items[slot] = new Trap
            {
                Id = id, Kind = kind, Tiles = cells.Count, Charges = TrapCharges(k, cells.Count),
                From = Grid.CellCentre(cells[0]), To = Grid.CellCentre(cells[cells.Count - 1]),
            };
            LayoutVersion++;
            return id;
        }

        void TrapGone(int slot, int why, EventBuffer events)
        {
            events.Add(CoreEvents.TrapGone, Traps.items[slot].Id, why, 0, 0, Traps.items[slot].Mid);
            trapFacing?.Remove(Traps.items[slot].Id);
            Traps.slots.Free(slot);
            LayoutVersion++;
        }

        /// <summary>Takes a trap down (the player's remove): its cost back for the charges left, rounded down.</summary>
        string RemoveTrap(int id, bool refund, EventBuffer events)
        {
            if (!Traps.TryResolve(id, out int s)) return "no_target";
            ref Trap t = ref Traps.items[s];
            var k = Tables.Traps[t.Kind];
            if (refund && t.BurnLeft <= 0 && t.PushedBy == 0) Refund(k.Cost, t.Tiles * (float)t.Charges / Math.Max(1, TrapCharges(k, t.Tiles)), id, t.Mid);
            TrapGone(s, 3, events);
            return null;
        }

        void StepTraps(EventBuffer events)
        {
            float dt = SimTime.Dt;
            for (int s = 0; s < Traps.High; s++)
            {
                if (!Traps.IsAlive(s)) continue;
                ref Trap t = ref Traps.items[s];
                var k = Tables.Traps[t.Kind];
                if (t.BurnLeft > 0)
                {
                    t.BurnLeft -= dt;
                    if (t.BurnLeft <= 0) { TrapGone(s, 1, events); continue; }
                }
                if (t.PushedBy != 0) { if (Pushed(s, ref t, k, events)) continue; }
                if (t.BurnLeft <= 0) CatchFireArrow(s, ref t, events);
                if (t.PushedBy == 0) Impale(s, ref t, k, events);
            }
        }

        /// <summary>Every enemy on foot on the strip that it has not hit yet: impaled, a charge (BigCharges for a big one) used; a shield takes it up instead.</summary>
        void Impale(int slot, ref Trap t, TrapKind k, EventBuffer events)
        {
            var mid = t.Mid;
            float reach = Vec2.Dist(t.From, t.To) * 0.5f + Grid.CellSize;
            int n = enemyBuckets.Query(mid, reach, queryBuffer);
            int floor = Grid.level[Grid.CellOf(t.From)];
            for (int i = 0; i < n && Traps.IsAlive(slot); i++)
            {
                int e = queryBuffer[i];
                if (!StandingEnemy(e, out var ek) || ek.Flies || Aloft(e) || ek.Ethereal || ek.Stationary || Enemies.trapHit[e] == t.Id) continue;
                var at = new Vec2(Enemies.x[e], Enemies.y[e]);
                if (DistToStrip(at, t) > Grid.CellSize * 0.5f) continue;
                if (Grid.level[Grid.CellOf(at)] != floor) continue;                         // under it or over it on another floor
                Enemies.trapHit[e] = t.Id;
                if (ek.ShieldArcDegrees > 0 && !Enemies.shieldGone[e])
                {
                    t.PushedBy = Enemies.IdOf(e);
                    events.Add(CoreEvents.TrapPushed, t.Id, t.Kind, t.PushedBy, 0, mid);
                    return;
                }
                hitSource = t.Id;
                float dealt = DamageEnemy(e, k.Damage, k.Shot, events);
                hitSource = 0;
                if (k.StopSeconds > 0) Enemies.stunLeft[e] = Math.Max(Enemies.stunLeft[e], k.StopSeconds);
                bool big = ek.Great || ek.Radius >= k.BigRadius;
                t.Charges -= big ? k.BigCharges : 1;
                events.Add(CoreEvents.TrapSprung, t.Id, Math.Max(0, t.Charges), Enemies.IdOf(e), dealt, at);
                if (big) events.Add(CoreEvents.TrapSprungBig, t.Id, Math.Max(0, t.Charges), Enemies.IdOf(e), dealt, at);   // 18 Nov (sound): its heavier sound
                if (t.Charges <= 0) TrapGone(slot, 0, events);
            }
        }

        /// <summary>
        /// A shield pushes it: the strip moves to stand just ahead of that enemy. The first building, wall piece or unit of ours it touches takes
        /// PushDamage once and the trap is gone; when its pusher is gone it stays where it is and works again. True: it is gone.
        /// </summary>
        bool Pushed(int slot, ref Trap t, TrapKind k, EventBuffer events)
        {
            if (!Enemies.TryResolve(t.PushedBy, out int e) || Enemies.hp[e] <= 0 || Enemies.shieldGone[e]) { t.PushedBy = 0; return false; }
            var ek = Tables.Enemies[Enemies.kind[e]];
            var ahead = new Vec2(Enemies.headX[e], Enemies.headY[e]);
            if (ahead.LengthSq < 1e-6f) ahead = new Vec2(1, 0);
            var want = new Vec2(Enemies.x[e], Enemies.y[e]) + ahead * (ek.Radius + Grid.CellSize * 0.5f);
            var move = want - t.Mid;
            int fromCell = Grid.CellOf(t.Mid), toCell = Grid.CellOf(want);
            t.From = t.From + move; t.To = t.To + move;
            // What of ours it runs into: a wall between the cells it crossed, a building or a unit under the strip.
            if (fromCell != toCell && Grid.WallBetween(fromCell, toCell) != 0)
            {
                int wid = Grid.EdgeWall(fromCell, toCell);
                if (Walls.TryResolve(wid, out int ws)) { Walls.items[ws].Hp -= k.PushDamage; events.Add(CoreEvents.TrapHit, t.Id, t.Kind, wid, k.PushDamage, (Walls.items[ws].From + Walls.items[ws].To) * 0.5f); events.Add(CoreEvents.Hit, wid, (int)k.DamageKind, t.Id, k.PushDamage, (Walls.items[ws].From + Walls.items[ws].To) * 0.5f); }
                TrapGone(slot, 2, events);
                return true;
            }
            for (int b = 0; b < Buildings.High; b++)
            {
                if (!Buildings.IsAlive(b) || Buildings.items[b].Wrecked) continue;
                ref Building bd = ref Buildings.items[b];
                float half = Tables.Buildings[bd.Kind].Size * 0.5f + Grid.CellSize * 0.5f;
                var near = ClosestOnSegment(bd.Pos, t.From, t.To);
                if (Math.Abs(near.x - bd.Pos.x) > half || Math.Abs(near.y - bd.Pos.y) > half) continue;
                HurtBuilding(ref bd, k.PushDamage);
                events.Add(CoreEvents.Hit, bd.Id, (int)k.DamageKind, t.Id, k.PushDamage, bd.Pos);
                events.Add(CoreEvents.TrapHit, t.Id, t.Kind, bd.Id, k.PushDamage, bd.Pos);
                TrapGone(slot, 2, events);
                return true;
            }
            for (int u = 0; u < Units.High; u++)
            {
                if (!Units.IsAlive(u)) continue;
                var at = new Vec2(Units.x[u], Units.y[u]);
                if (DistToStrip(at, t) > Grid.CellSize * 0.5f + 0.3f) continue;
                if (!Units.invulnerable[u]) Units.hp[u] -= k.PushDamage;
                events.Add(CoreEvents.Hit, Units.IdOf(u), (int)k.DamageKind, t.Id, k.PushDamage, at);
                events.Add(CoreEvents.TrapHit, t.Id, t.Kind, Units.IdOf(u), k.PushDamage, at);
                TrapGone(slot, 2, events);
                return true;
            }
            return false;
        }

        /// <summary>The enemy in this slot is alive with hit points left; ek is its kind (null otherwise).</summary>
        bool StandingEnemy(int e, out EnemyKind ek)
        {
            ek = Enemies.IsAlive(e) && Enemies.hp[e] > 0 ? Tables.Enemies[Enemies.kind[e]] : null;
            return ek != null;
        }

        /// <summary>An archer with a fire arrow ready and the trap within its reach lets it fly at the trap: it burns BurnSeconds and is gone.</summary>
        internal void CatchFireArrow(int slot, ref Trap t, EventBuffer events)
        {
            var mid = t.Mid;
            int n = enemyBuckets.Query(mid, FireArrowReach, queryBuffer);
            for (int i = 0; i < n; i++)
            {
                int e = queryBuffer[i];
                if (!StandingEnemy(e, out var ek) || ek.FireArrowEverySeconds <= 0 || Enemies.fireArrowIn[e] > 0 || Enemies.drawLeft[e] > 0) continue;
                if (Vec2.Dist(new Vec2(Enemies.x[e], Enemies.y[e]), mid) > Math.Max(ek.AttackRange, 1f) || (HeightAround && !Reaches(ek, new Vec2(Enemies.x[e], Enemies.y[e]), mid, ReachWay.Flight))) continue;   // rules 124: its arrow flies as at a building
                var k = Tables.Traps[t.Kind];
                t.BurnLeft = Math.Max(0.05f, k.BurnSeconds);
                Enemies.fireArrowIn[e] = ek.FireArrowEverySeconds;
                events.Add(CoreEvents.FireArrow, Enemies.IdOf(e), Enemies.kind[e], t.Id, 0, mid);
                events.Add(CoreEvents.TrapBurning, t.Id, t.Kind, Enemies.IdOf(e), k.BurnSeconds, mid);
                return;
            }
        }

        /// <summary>How far round a trap fire archers are looked for (the longest archer's reach is checked per archer).</summary>
        const float FireArrowReach = 24f;
    }
}
