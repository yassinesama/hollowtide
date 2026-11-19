using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 19 Nov night (his order, the Range: "let me build infinitely"): lanes a map lists. Every EverySeconds a line of Count of one kind comes out
    // at a lane's start, walks to its end and leaves there (EnemyLeft: no death, no body). On the way each does what its kind does to what is in
    // its reach (a shooter shoots, a blow lands), and otherwise keeps to its lane.
    public sealed partial class World
    {
        public sealed class Lane
        {
            public int Kind, Count;
            public float Every, Timer, Width;
            public Vec2 From, To;
        }

        [SaveAdded(26)] List<Lane> lanes;
        /// <summary>19 Nov night (the Range, content "wallsHold"): every wall is whole again at the end of each tick, so none ever falls.</summary>
        [SaveAdded(26)] public bool WallsHold;
        /// <summary>19 Nov night (him: "the enemy shouldn't attack the turret, just run past"): lane walkers only walk (content "lanePassive", on by default in a range block).</summary>
        [SaveAdded(26)] public bool LanePassive;
        /// <summary>Which lane each enemy walks, by id.</summary>
        [SaveAdded(26)] Dictionary<int, int> laneOf;

        public IReadOnlyList<Lane> Lanes => (IReadOnlyList<Lane>)lanes ?? Array.Empty<Lane>();

        /// <summary>A lane: count of this kind every so many seconds, from start to end. The first line comes at once.</summary>
        public void AddLane(int kind, int count, float everySeconds, Vec2 from, Vec2 to, float width = 0f)
            => (lanes ??= new List<Lane>()).Add(new Lane { Kind = kind, Count = Math.Max(1, count), Every = Math.Max(0.5f, everySeconds), From = from, To = to, Width = Math.Max(0f, width) });

        /// <summary>The lane this enemy walks, -1 none.</summary>
        public int LaneOf(int enemyId) => laneOf != null && laneOf.TryGetValue(enemyId, out int l) ? l : -1;

        /// <summary>Per lane walker by id: how far along its lane it was last tick, and how long it has made no way.</summary>
        [SaveAdded(26)] Dictionary<int, (float done, float stuck)> laneStuck;
        [NotSaved] List<int> laneGone;

        /// <summary>
        /// 19 Nov night (design: the Range's walls hold, so the B lanes would pile up): one that has made no way along its lane for one spawn
        /// period leaves as if it reached the end (EnemyLeft, Amount 1: held), so every lane gets the same groups at the same instants.
        /// </summary>
        void LeaveWhenHeld(EventBuffer events)
        {
            if (laneOf == null || laneOf.Count == 0) return;
            laneStuck ??= new Dictionary<int, (float, float)>();
            (laneGone ??= new List<int>()).Clear();
            foreach (var kv in laneOf)
            {
                if (!Enemies.TryResolve(kv.Key, out int s) || kv.Value < 0 || kv.Value >= lanes.Count) { laneGone.Add(kv.Key); continue; }
                var ln = lanes[kv.Value];
                var dir = (ln.To - ln.From).Normalized;
                float done = (Enemies.x[s] - ln.From.x) * dir.x + (Enemies.y[s] - ln.From.y) * dir.y;
                laneStuck.TryGetValue(kv.Key, out var st);
                float stuck = done > st.done + 0.05f ? 0f : st.stuck + SimTime.Dt;
                if (stuck >= ln.Every && Enemies.hp[s] > 0)
                {
                    events.Add(CoreEvents.EnemyLeft, kv.Key, Enemies.kind[s], kv.Value, 1f, new Vec2(Enemies.x[s], Enemies.y[s]));
                    Enemies.slots.Free(s);
                    laneGone.Add(kv.Key);
                    continue;
                }
                laneStuck[kv.Key] = (Math.Max(done, st.done), stuck);
            }
            foreach (int id in laneGone) { laneOf.Remove(id); laneStuck.Remove(id); }
        }

        void StepLanes(EventBuffer events)
        {
            if (Rules >= RulesLaneHeld) LeaveWhenHeld(events);
            for (int li = 0; li < lanes.Count; li++)
            {
                var ln = lanes[li];
                ln.Timer -= SimTime.Dt;
                if (ln.Timer > 0) continue;
                ln.Timer += ln.Every;
                var along = (ln.To - ln.From).Normalized;
                var side = new Vec2(-along.y, along.x);
                float gap = Math.Max(1f, Tables.Enemies[ln.Kind].Radius * 2f + 0.2f);
                if (ln.Width > 0 && ln.Count > 1) gap = Math.Min(gap, ln.Width / ln.Count);   // the line fits the lane's width (they crowd if it is narrow)
                for (int i = 0; i < ln.Count; i++)
                {
                    var at = ln.From + side * ((i - (ln.Count - 1) * 0.5f) * gap);
                    int id = SpawnEnemy(ln.Kind, at, 0);
                    if (id == 0) continue;
                    (laneOf ??= new Dictionary<int, int>())[id] = li;
                    events.Add(CoreEvents.EnemySpawned, id, ln.Kind, 0, 3f, at);   // Amount 3: a lane's
                }
            }
        }

        /// <summary>How far along this lane a point lies, in metres from its start.</summary>
        float LaneDone(int lane, float x, float y)
        {
            var ln = lanes[lane];
            var dir = (ln.To - ln.From).Normalized;
            return (x - ln.From.x) * dir.x + (y - ln.From.y) * dir.y;
        }

        /// <summary>One tick of a lane walker: toward its lane's end (along the lane, keeping its place across it); at the end it leaves. True: it moved or left.</summary>
        bool LaneWalk(int s, EnemyKind k, Vec2 pos, int lane, float step, EventBuffer events)
        {
            if (lane < 0 || lanes == null || lane >= lanes.Count) return false;
            var ln = lanes[lane];
            var along = (ln.To - ln.From).Normalized;
            float done = (pos.x - ln.From.x) * along.x + (pos.y - ln.From.y) * along.y, len = Vec2.Dist(ln.From, ln.To);
            if (done >= len - 0.5f)
            {
                var e = Enemies;
                int id = e.IdOf(s);
                events.Add(CoreEvents.EnemyLeft, id, e.kind[s], lane, 0, pos);
                laneOf.Remove(id); laneStuck?.Remove(id);
                e.slots.Free(s);   // gone: no death, no body, nothing dropped
                return true;
            }
            Enemies.state[s] = (byte)EnemyState.Walking;
            // rules 89: one sheltering under a dome keeps inside it along the lane: never more than the inner ring ahead of its holder
            if (Rules >= RulesLaneDomes && shelterOf != null && shelterOf.TryGetValue(Enemies.IdOf(s), out int holder) && Enemies.TryResolve(holder, out int hs))
            {
                float lead = done + step - LaneDone(lane, Enemies.x[hs], Enemies.y[hs]);
                float keep = Tables.Enemies[Enemies.kind[hs]].DomeRadius * DomeKeepIn;
                if (lead > keep) step = Math.Max(0f, step - (lead - keep));
                // and across the lane: pushed aside by the crowd, it steps back toward the holder's line
                var side = new Vec2(-along.y, along.x);
                float off = (pos.x - Enemies.x[hs]) * side.x + (pos.y - Enemies.y[hs]) * side.y;
                float sideKeep = keep * 0.5f;
                var walk = along * step;
                if (Math.Abs(off) > sideKeep) walk = walk - side * (Math.Sign(off) * Math.Min(Math.Abs(off) - sideKeep, Tables.Enemies[Enemies.kind[s]].Speed * SimTime.Dt));
                float wlen = (float)Math.Sqrt(walk.LengthSq);
                if (wlen <= 1e-5f) return true;   // it waits for the holder to come on
                MoveEnemy(s, k, pos, walk * (1f / wlen), wlen, events);
                return true;
            }
            MoveEnemy(s, k, pos, along, step, events);
            return true;
        }
    }
}
