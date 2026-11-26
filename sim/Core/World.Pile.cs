using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 19 Nov night, rules 61 (Yassine, the pile redesign, DESIGN.md 19 Nov night): a kind that piles ("pileClimbs") stopped by a wall takes a
    // spot on the wall's face, spread along its whole length, in rows: row 0 touches the wall and strikes it, row 1 stands behind row 0, and so on;
    // each joins the shallowest row with room near it, so the wall fills along its length before it gets thick. Where a spot is ClimbRows deep
    // (rows 0 to ClimbRows-1 all held), those further back climb: over each row in front (ClimbedOn), onto the wall top (ClimbTop) and down
    // the far side (ClimbLanded), ClimbSeconds a stage, through real positions, shootable all the way. A wall kind that blocks climbers stops
    // them on its top (ClimbBlocked): they slide back to the rear and try again. Rows move up as the front dies.
    public sealed partial class World
    {
        /// <summary>One piler's place at a wall: the piece, the spot along it, the row and the side; a climb under way.</summary>
        public sealed class PileSpot
        {
            public int Wall, Slot, Row, Side;
            /// <summary>The climb: -1 none; else the stage under way (0.. the rows in front, then the top, then down or back).</summary>
            public int Stage = -1;
            public float StageLeft, StageTime, FromX, FromY, ToX, ToY, RetryIn;
            /// <summary>The stage the climb reaches the wall top at; past it, the landing (or the slide back for a wall that blocks).</summary>
            public int TopStage;
        }

        [SaveAdded(23)] Dictionary<int, PileSpot> piles;
        /// <summary>Who holds each spot this tick: (wall, slot, row) to enemy id. Rebuilt every tick in slot order.</summary>
        [NotSaved] Dictionary<long, int> pileGrid;
        [NotSaved] bool pileStriking;

        /// <summary>The row this enemy stands in at a wall (0 touches it), -1 none. Read by the snapshot.</summary>
        public int PileRow(int enemyId) => piles != null && piles.TryGetValue(enemyId, out var p) ? p.Row : -1;
        /// <summary>This enemy is climbing over its pile now.</summary>
        public bool Climbing(int enemyId) => piles != null && piles.TryGetValue(enemyId, out var p) && p.Stage >= 0;

        // how many rows deep a pile grows is the wall kind's PileMaxRows
        const float PileReach = 3f;   // how far along the wall a newcomer looks for room: the spot it reached, a few bodies either side

        static long PileKey(int wall, int slot, int row) => ((long)wall << 20) | ((long)(slot & 0xFFF) << 8) | (long)(row & 0xFF);

        float PileWidth(EnemyKind k) => k.Radius * 2f + 0.1f;

        int SlotsOn(in Wall w, EnemyKind k) => Math.Max(1, (int)Math.Floor(Vec2.Dist(w.From, w.To) / PileWidth(k)));

        /// <summary>Where a spot stands: along the piece, off its face on that side by the body and the stand-off, a body further back per row.</summary>
        Vec2 PileSpotAt(in Wall w, EnemyKind k, int slot, int row, int side)
        {
            int n = SlotsOn(w, k);
            var along = w.From + (w.To - w.From) * ((slot + 0.5f) / n);
            var d = (w.To - w.From).Normalized;
            var normal = new Vec2(-d.y, d.x) * side;
            return along + normal * (k.Radius + WallStandOff + 0.05f + row * (k.Radius * 2f + 0.05f));
        }

        Vec2 PileTop(in Wall w, EnemyKind k, int slot)
        {
            int n = SlotsOn(w, k);
            return w.From + (w.To - w.From) * ((slot + 0.5f) / n);
        }

        static int SideOf(in Wall w, Vec2 p)
        {
            var d = w.To - w.From;
            float cross = d.x * (p.y - w.From.y) - d.y * (p.x - w.From.x);
            return cross >= 0 ? 1 : -1;
        }

        /// <summary>Each tick, before the enemies: who holds which spot, in slot order (the same on every run).</summary>
        void BuildPileGrid()
        {
            if (piles == null || piles.Count == 0) { pileGrid?.Clear(); return; }
            (pileGrid ??= new Dictionary<long, int>()).Clear();
            var e = Enemies;
            List<int> gone = null;
            foreach (var kv in piles) if (!e.TryResolve(kv.Key, out int s) || e.hp[s] <= 0 || !Walls.TryResolve(kv.Value.Wall, out _)) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null) { gone.Sort(); foreach (int id in gone) piles.Remove(id); }
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || !piles.TryGetValue(e.IdOf(s), out var p)) continue;
                long key = PileKey(p.Wall, p.Slot, p.Row);
                if (!pileGrid.ContainsKey(key)) pileGrid[key] = e.IdOf(s);
            }
        }

        /// <summary>
        /// 19 Nov night, rules 63 (his 02:05 run): this wall piece, or one of its line, stands across the enemy's own road within a few tiles: its
        /// road goes through, so there is no way round worth taking. False when the road goes round it.
        /// </summary>
        bool WallBlocksRoad(int s, EnemyKind k, Vec2 pos, int wallId)
        {
            int c = Grid.CellOf(pos);
            var field = FieldAt(Enemies.kind[s], c);
            int next = field.NextCell(c);
            if (next < 0) return true;   // no road known: what stops it is in its way
            int on = WallOnRoad(k, field, c, next, pos, k.Radius + Grid.CellSize * 4f);
            if (on == 0) return false;
            if (on == wallId) return true;
            // Another piece of the same straight line counts: the crowd reaches the wall along its face.
            if (!Walls.TryResolve(on, out int a) || !Walls.TryResolve(wallId, out int b)) return false;
            ref readonly Wall wa = ref Walls.items[a]; ref readonly Wall wb = ref Walls.items[b];
            bool sameLine = Math.Abs(wa.From.y - wa.To.y) < 0.01f ? Math.Abs(wb.From.y - wb.To.y) < 0.01f && Math.Abs(wa.From.y - wb.From.y) < 0.01f
                                                                 : Math.Abs(wb.From.x - wb.To.x) < 0.01f && Math.Abs(wa.From.x - wb.From.x) < 0.01f;
            return sameLine;
        }

        bool PileHeld(int wall, int slot, int row) => pileGrid != null && pileGrid.ContainsKey(PileKey(wall, slot, row));

        /// <summary>Stopped by a wall: take the best spot near (the shallowest row first, then the nearest). False: it acts as before.</summary>
        /// <summary>Rules 72: how far along a wall a piler walks for a spot one row shallower.</summary>
        const float PileSpreadMetres = 20f;

        bool PileJoin(int s, EnemyKind k, int wallId, EventBuffer events)
        {
            if (Rules < RulesPileRows || !k.PileClimbs || pileStriking) return false;
            int id = Enemies.IdOf(s);
            if (piles != null && piles.ContainsKey(id)) return false;
            if (!Walls.TryResolve(wallId, out int ws0)) return false;
            var at0 = new Vec2(Enemies.x[s], Enemies.y[s]);
            if (Rules >= RulesPilersGoRound && !WallBlocksRoad(s, k, at0, wallId)) return false;   // rules 63: a way round: it takes it, no pile
            var pos = new Vec2(Enemies.x[s], Enemies.y[s]);
            // 19 Nov night, rules 72 (Yassine via design: a crowd stacked three deep where it arrived on a 40 m wall): it weighs every spot along the
            // wall within PileSpreadMetres, and one row deeper costs as much as walking that far along it, so the face fills before the rows deepen.
            bool spread = Rules >= RulesPileSpread;
            int bestWall = 0, bestSlot = 0, bestRow = 0, bestSide = 0;
            float bestCost = float.MaxValue;
            for (int q = 0; q < Walls.High; q++)
            {
                if (!Walls.IsAlive(q) || Walls.items[q].Hp <= 0) continue;
                ref readonly Wall w = ref Walls.items[q];
                if (DistPointSegment(pos, w.From, w.To) > (spread ? PileSpreadMetres + PileReach : PileReach)) continue;
                int side = SideOf(w, pos);
                int n = SlotsOn(w, k);
                for (int slot = 0; slot < n; slot++)
                    for (int row = 0; row < Tables.Walls[w.Kind].PileMaxRows; row++)
                    {
                        if (PileHeld(w.Id, slot, row)) continue;
                        var at = PileSpotAt(w, k, slot, row, side);
                        if (!Reaches(pos, at, ReachWay.Floor) || !Grid.InMap(at) || Grid.Solid(Grid.CellOf(at), lakesFrozen)) break;
                        float cost = row * (spread ? PileSpreadMetres : 1000f) + Vec2.Dist(pos, at);
                        if (cost < bestCost) { bestCost = cost; bestWall = w.Id; bestSlot = slot; bestRow = row; bestSide = side; }
                        break;   // the shallowest free row of this spot is its only offer
                    }
            }
            if (bestWall == 0) return false;
            (piles ??= new Dictionary<int, PileSpot>())[id] = new PileSpot { Wall = bestWall, Slot = bestSlot, Row = bestRow, Side = bestSide };
            (pileGrid ??= new Dictionary<long, int>())[PileKey(bestWall, bestSlot, bestRow)] = id;
            return PileStep(s, k, events);
        }

        /// <summary>A piler's tick at its wall: walk to its spot, strike from row 0, move up as rows free, climb where the spot is deep enough.</summary>
        bool PileStep(int s, EnemyKind k, EventBuffer events)
        {
            if (piles == null || piles.Count == 0) return false;
            int id = Enemies.IdOf(s);
            if (!piles.TryGetValue(id, out var p)) return false;
            if (!Walls.TryResolve(p.Wall, out int ws)) { piles.Remove(id); return false; }
            ref readonly Wall w = ref Walls.items[ws];
            var e = Enemies;
            var pos = new Vec2(e.x[s], e.y[s]);
            if (p.Stage >= 0) { StepClimb(s, k, p, ws, events); return true; }
            // Rules 63 (his night 2: a piece broke, the archers walked through the hole and the pile kept striking): once a second it looks
            // again; when the wall no longer closes its road (a hole opened, a way round), it leaves the pile and goes.
            if (Rules >= RulesPilersGoRound && (Tick + s) % SimTime.TicksPerSecond == 0 && !WallBlocksRoad(s, k, pos, p.Wall))
            {
                pileGrid?.Remove(PileKey(p.Wall, p.Slot, p.Row));
                piles.Remove(id);
                return false;
            }
            if (p.RetryIn > 0) p.RetryIn -= SimTime.Dt;
            // Move up when the row in front of its spot is free.
            if (p.Row > 0 && !PileHeld(p.Wall, p.Slot, p.Row - 1))
            {
                pileGrid.Remove(PileKey(p.Wall, p.Slot, p.Row));
                p.Row--;
                pileGrid[PileKey(p.Wall, p.Slot, p.Row)] = id;
            }
            var spot = PileSpotAt(w, k, p.Slot, p.Row, p.Side);
            float gap = Vec2.Dist(pos, spot);
            if (gap > 0.15f)
            {
                float speed = k.Speed * FormMul(s, 0) * ((e.effects[s] & (byte)Effects.Slowed) != 0 ? e.slowFactor[s] : 1f);
                MoveEnemy(s, k, pos, (spot - pos).Normalized, Math.Min(gap, speed * SimTime.Dt), events);
                return true;
            }
            if (p.Row == 0)
            {
                pileStriking = true;
                try { AttackBlocker(s, k, p.Wall, events); } finally { pileStriking = false; }
                return true;
            }
            int need = Tables.Walls[w.Kind].ClimbRows;
            bool deep = need > 0 && p.Row >= need && p.RetryIn <= 0;
            for (int r = 0; deep && r < need; r++) if (!PileHeld(p.Wall, p.Slot, r)) deep = false;
            if (deep)
            {
                p.Stage = 0; p.TopStage = p.Row;
                BeginStage(s, k, p, w);
                events.Add(CoreEvents.ClimbStarted, id, e.kind[s], p.Wall, p.Row, pos);
                if ((piledWalls ??= new HashSet<int>()).Add(p.Wall)) events.Add(CoreEvents.PileFormed, p.Wall, w.Kind, id, need, PileTop(w, k, p.Slot));
                return true;
            }
            e.state[s] = (byte)EnemyState.Idle; e.targetId[s] = 0; e.windup[s] = 0;
            return true;
        }

        /// <summary>The next stage's ends: over the row in front (rows Row-1 down to 0), then the wall top, then the far side (or back to the rear).</summary>
        void BeginStage(int s, EnemyKind k, PileSpot p, in Wall w)
        {
            var e = Enemies;
            var from = new Vec2(e.x[s], e.y[s]);
            Vec2 to;
            int over = p.TopStage - 1 - p.Stage;   // the row it steps onto now, while one is left in front
            if (over >= 0) to = PileSpotAt(w, k, p.Slot, over, p.Side);
            else if (p.Stage == p.TopStage) to = PileTop(w, k, p.Slot);
            else
            {
                var d = (w.To - w.From).Normalized;
                var normal = new Vec2(-d.y, d.x) * p.Side;
                to = Tables.Walls[w.Kind].BlocksClimbers ? PileSpotAt(w, k, p.Slot, p.TopStage, p.Side) : PileTop(w, k, p.Slot) - normal * (k.Radius + WallStandOff + 0.2f);
            }
            p.FromX = from.x; p.FromY = from.y; p.ToX = to.x; p.ToY = to.y;
            bool back = over < 0 && p.Stage > p.TopStage && Tables.Walls[w.Kind].BlocksClimbers;
            p.StageTime = p.StageLeft = Math.Max(SimTime.Dt, k.ClimbSeconds * (back ? Math.Max(1, p.TopStage) : 1));   // sliding back down the whole pile takes a stage a row
            e.state[s] = (byte)EnemyState.Walking; e.targetId[s] = 0; e.windup[s] = 0;
            FaceEnemy(s, to - from);
        }

        void StepClimb(int s, EnemyKind k, PileSpot p, int ws, EventBuffer events)
        {
            var e = Enemies;
            ref readonly Wall w = ref Walls.items[ws];
            p.StageLeft -= SimTime.Dt;
            float t = p.StageTime > 0 ? Math.Min(1f, 1f - p.StageLeft / p.StageTime) : 1f;
            e.x[s] = p.FromX + (p.ToX - p.FromX) * t;
            e.y[s] = p.FromY + (p.ToY - p.FromY) * t;
            if (p.StageLeft > 0) return;
            int id = e.IdOf(s);
            var at = new Vec2(e.x[s], e.y[s]);
            int over = p.TopStage - 1 - p.Stage;
            if (over >= 0)
            {
                // It stands on the head of the one in that row (the clonk).
                int under = pileGrid != null && pileGrid.TryGetValue(PileKey(p.Wall, p.Slot, over), out int u) ? u : 0;
                if (under != 0) events.Add(CoreEvents.ClimbedOn, id, e.kind[s], under, over, at);   // only on a head (sound's clonk)
            }
            else if (p.Stage == p.TopStage)
            {
                events.Add(CoreEvents.ClimbTop, id, e.kind[s], p.Wall, 0, at);
                if (Tables.Walls[w.Kind].BlocksClimbers) events.Add(CoreEvents.ClimbBlocked, id, e.kind[s], p.Wall, 0, at);
            }
            else
            {
                if (Tables.Walls[w.Kind].BlocksClimbers) { p.Stage = -1; p.RetryIn = Tables.Walls[w.Kind].ClimbRetrySeconds; return; }   // back at the rear; it tries again
                events.Add(CoreEvents.ClimbLanded, id, e.kind[s], p.Wall, 0, at);
                piles.Remove(id);   // over: it goes on as before from the far side
                pileGrid?.Remove(PileKey(p.Wall, p.Slot, p.Row));
                return;
            }
            p.Stage++;
            BeginStage(s, k, p, w);
        }
    }
}
