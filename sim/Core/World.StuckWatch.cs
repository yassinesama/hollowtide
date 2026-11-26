#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 22 Nov (board hollowtide/enemy-stuck, his decision: in the strong bot's abbey film the ram and its group stood below the gate all of night
    // 9): the stuck watch. A monster on foot that has a road to the base, is not fighting and is not waiting on purpose (gathering, roaming,
    // escorting, keeping pace, walking a lane, sent to a point) must get somewhere: one that has not moved StuckMove metres in StuckSeconds is
    // written down with its tick and spot. The rules go on as before; the tests and the bot games read the list and fail on it. From rules 97
    // on (before it, one standing to fight could hold the others back for good).
    public sealed partial class World
    {
        /// <summary>One monster found stuck: when, which, what kind, where.</summary>
        public readonly struct StuckReport
        {
            public readonly int Tick, EnemyId, Kind;
            public readonly Vec2 Pos;
            public StuckReport(int tick, int enemyId, int kind, Vec2 pos) { Tick = tick; EnemyId = enemyId; Kind = kind; Pos = pos; }
            public override string ToString() => $"enemy {EnemyId} (kind {Kind}) stuck at ({Pos.x:0.0}, {Pos.y:0.0}) by tick {Tick}";
        }

        /// <summary>How far it must get, and in how long, to count as getting somewhere.</summary>
        public const float StuckMove = 1.5f, StuckSeconds = 20f;
        /// <summary>The list keeps the first this many.</summary>
        const int StuckKept = 256;

        /// <summary>Every monster found stuck so far this game, oldest first (the first StuckKept).</summary>
        [NotSaved] readonly List<StuckReport> stuck = new List<StuckReport>();
        public IReadOnlyList<StuckReport> Stuck => stuck;

        /// <summary>
        /// Set by the rules tests and the bot runs (never by the game): a monster found stuck throws at once, with its report, so the test or
        /// game that made it fails where it happened.
        /// </summary>
        public static bool StuckFails;

        /// <summary>After an enemy's turn: has it got somewhere? (see the head of this file)</summary>
        void WatchStuck(int s, EnemyKind k)
        {
            var e = Enemies;
            var pos = new Vec2(e.x[s], e.y[s]);
            if (Rules < RulesPassFighters || !WatchedForStuck(s, k, pos) || Vec2.Dist(pos, new Vec2(e.stuckX[s], e.stuckY[s])) > StuckMove)
            {
                e.stuckX[s] = pos.x; e.stuckY[s] = pos.y; e.stuckFor[s] = 0;
                return;
            }
            e.stuckFor[s] += SimTime.Dt;
            // 26 Nov (night10-stuck-runner: the abbey's wall at y -16 held a crowd of runners, the drakes broke it two seconds before the
            // count ran out, and one at the back that had not moved yet was reported): once a second the count asks whether its way is
            // open and starts again when it is shut, so a report means StuckSeconds standing with the way open at every check. A shut moment
            // shorter than a second, between two checks that both find it open, is not seen (wallblow-edges, Codex build 7): on purpose, since
            // WayOpen walks every wall, building and queue and a crowd of hundreds stands here; the way was open on both sides of it anyway.
            if ((Tick + s) % SimTime.TicksPerSecond == 0 && !WayOpen(s, k, pos)) { e.stuckFor[s] = 0; return; }
            if (e.stuckFor[s] < StuckSeconds) return;
            e.stuckFor[s] = 0;
            if (!WayOpen(s, k, pos)) return;   // it waits for something in front: a wall, a building, the fire it has reached
            var report = new StuckReport(Tick, e.IdOf(s), e.kind[s], pos);
            if (stuck.Count < StuckKept) stuck.Add(report);
            if (StuckFails) throw new InvalidOperationException("stuck watch: " + report + " although its road is open (" + Tables.Enemies[e.kind[s]].Name + ", state " + (EnemyState)e.state[s] + ")");
        }

        /// <summary>One the watch looks at now: on foot, with a road, not fighting and not waiting on purpose.</summary>
        bool WatchedForStuck(int s, EnemyKind k, Vec2 pos)
        {
            var e = Enemies;
            int id = e.IdOf(s);
            if (k.Flies || k.Stationary || k.Speed * StuckSeconds < StuckMove * 4f || goalSlot < 0 || e.state[s] == (byte)EnemyState.Attacking || (e.effects[s] & (byte)(Effects.Frozen | Effects.Stunned)) != 0) return false;
            if (WaitsOnPurpose(s)) return false;   // a walk out of a pocket (unstick) that gets nowhere counts
            if (e.chaseId[s] != 0) return false;   // a hunter after a unit or a building: its own walk, not the road
            int c = Grid.CellOf(pos);
            return c >= 0 && FieldAt(e.kind[s], c).dist[c] != FlowField.Unreachable;
        }

        /// <summary>It stands or walks its own way on purpose: gathering, roaming, sent to a point, escorting, keeping pace, walking a lane, thrown.</summary>
        bool WaitsOnPurpose(int s)
        {
            var e = Enemies;
            int id = e.IdOf(s);
            if (e.gatherer[s] || e.homeR[s] > 0 || (MarchTag != 0 && e.tag[s] == MarchTag)) return true;
            return (escortOf != null && escortOf.ContainsKey(id)) || (paceBreak != null && paceBreak.ContainsKey(id)) || (laneOf != null && laneOf.ContainsKey(id)) || (flights != null && flights.ContainsKey(id));
        }

        /// <summary>
        /// Looked at once it has stood StuckSeconds: nothing in front of it on purpose. A breaker with something picked to break that nobody
        /// strikes is stuck wherever it stands. Else: not at the fire (within its reach of the goal plus
        /// StuckRoom), no wall line or building within StuckRoom of its body, and its road's next StuckLookCells steps cross no wall and
        /// enter no building.
        /// </summary>
        bool WayOpen(int s, EnemyKind k, Vec2 pos)
        {
            var e = Enemies;
            if (k.Breaker && e.smashId[s] != 0 && SmashAlive(e.smashId[s]) && !SomeoneStrikes(e.smashId[s])) return true;   // its wall to break, and nobody breaks it
            if (goalSlot >= 0 && RectGap(pos, Buildings.items[goalSlot]) <= k.AttackRange + k.Radius + StuckRoom) return false;
            for (int w = 0; w < Walls.High; w++)
                if (Walls.IsAlive(w) && Vec2.Dist(pos, ClosestOnSegment(pos, Walls.items[w].From, Walls.items[w].To)) <= k.Radius + StuckRoom) return false;
            for (int b = 0; b < Buildings.High; b++)
                if (Buildings.IsAlive(b) && !Buildings.items[b].Wrecked && RectGap(pos, Buildings.items[b]) <= k.Radius + StuckRoom) return false;
            if (QueuedAtAFight(s, pos)) return false;   // 23 Nov: packed in a crowd whose front breaks a wall: waiting its turn
            return RoadClear(s, pos, StuckLookCells);   // one queued at a wall it or others break or pile is waiting, not stuck
        }

        /// <summary>
        /// 23 Nov (map's abbey NightTrials run on rules 106: fifteen runners packed behind four breaking a wall, the road of the ones behind
        /// already round the wall's end, all "walking", none moving): one in a crowd that reaches, body to body, an enemy striking something
        /// is queued. Body to body: centres within both bodies plus QueueGap. At most QueueLook enemies are visited.
        /// </summary>
        internal bool QueuedAtAFight(int s, Vec2 pos)
        {
            var e = Enemies;
            var seen = queueSeen ??= new List<int>(QueueLook);
            seen.Clear();
            seen.Add(s);
            for (int i = 0; i < seen.Count && seen.Count < QueueLook; i++)
            {
                int a = seen[i];
                float ra = Tables.Enemies[e.kind[a]].Radius;
                for (int o = 0; o < e.High && seen.Count < QueueLook; o++)
                {
                    if (!e.IsAlive(o) || e.hp[o] <= 0 || seen.Contains(o)) continue;
                    float reach = ra + Tables.Enemies[e.kind[o]].Radius + QueueGap;
                    float dx = e.x[o] - e.x[a], dy = e.y[o] - e.y[a];
                    if (dx * dx + dy * dy > reach * reach) continue;
                    if (e.state[o] == (byte)EnemyState.Attacking && e.targetId[o] != 0) return true;
                    seen.Add(o);
                }
            }
            return false;
        }

        [NotSaved] List<int>? queueSeen;
        /// <summary>The most enemies a queue is followed through, and the gap between two bodies that still counts as touching (metres).</summary>
        const int QueueLook = 64;
        const float QueueGap = 0.6f;

        /// <summary>Some enemy is striking this wall or building now (those queued behind it wait their turn).</summary>
        bool SomeoneStrikes(int targetId)
        {
            var e = Enemies;
            for (int o = 0; o < e.High; o++) if (e.IsAlive(o) && e.state[o] == (byte)EnemyState.Attacking && e.targetId[o] == targetId) return true;
            return false;
        }

        /// <summary>Its road's next cells steps from where it stands cross no wall and enter no building but the goal.</summary>
        bool RoadClear(int s, Vec2 pos, int cells)
        {
            int c = Grid.CellOf(pos);
            if (c < 0) return false;
            var field = FieldAt(Enemies.kind[s], c);
            if (field.dist[c] == FlowField.Unreachable) return false;
            for (int step = 0; step < cells; step++)
            {
                int n = field.NextCell(c);
                if (n < 0) break;
                if (Grid.WallBetween(c, n) != 0 || (Grid.blocker[n] != 0 && Grid.blocker[n] != GoalId)) return false;
                c = n;
            }
            return true;
        }

        /// <summary>How many road steps ahead must be free for the way to count as open.</summary>
        const int StuckLookCells = 6;
        /// <summary>Metres of room round its body that must be clear of walls, buildings and the fire's reach.</summary>
        const float StuckRoom = 2f;
    }
}
