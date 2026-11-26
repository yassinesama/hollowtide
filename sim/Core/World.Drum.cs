#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// 26 Nov, rules 133 (FTT-211, his words: "monsters near it go faster AND hit harder ... the enemies should be in their best positioning"):
    /// the war drummer's pack (EnemyKind.DrumRadius says what each number does). Worked out once a tick from where everyone stands, kept for
    /// nothing (not saved: a restored game works it out again on its next tick). Read through WalkSpeed, EnemyDamage and MoveEnemy.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>One drum's pack this tick (scratch, rebuilt every tick).</summary>
        struct DrumPack
        {
            public int Slot; public Vec2 Pos, Ahead, Side; public float Radius, Pace, Line, Front; public int Members;
            public List<int> Shields;
        }

        [NotSaved] DrumPack[] drums = new DrumPack[0];
        [NotSaved] int drumCount;
        /// <summary>Per enemy slot: its pack's index in drums (-1 none), and for a shielder its place in the front line.</summary>
        [NotSaved] int[] drumOf = new int[0], drumPlace = new int[0];
        /// <summary>Per enemy slot: it stands in the outer half of its drum's reach (DrumPace holds back one ahead there, so the pack keeps together).</summary>
        [NotSaved] bool[] drumEdge = new bool[0];
        [NotSaved] int drumTick = -1;
        [NotSaved] bool drumBuilding;

        /// <summary>Works out every pack for this tick, once.</summary>
        void DrumsNow()
        {
            if (drumTick == Tick) return;
            drumTick = Tick; drumBuilding = true;
            var e = Enemies;
            if (drumOf.Length < e.High) { drumOf = new int[Math.Max(e.High, drumOf.Length * 2)]; drumPlace = new int[drumOf.Length]; drumEdge = new bool[drumOf.Length]; }
            for (int s = 0; s < e.High; s++) { drumOf[s] = -1; drumPlace[s] = -1; drumEdge[s] = false; }
            drumCount = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                var k = Tables.Enemies[e.kind[s]];
                if (k.DrumRadius <= 0) continue;
                if (drumCount == drums.Length) Array.Resize(ref drums, Math.Max(4, drums.Length * 2));
                ref var d = ref drums[drumCount++];
                d.Shields ??= new List<int>();
                d.Slot = s; d.Pos = new Vec2(e.x[s], e.y[s]); d.Radius = k.DrumRadius; d.Shields.Clear(); d.Members = 0; d.Pace = float.MaxValue;
                var head = new Vec2(e.headX[s], e.headY[s]);
                if (Rules >= RulesDrumRoad) { var road = DrumRoad(s, d.Pos); if (head.LengthSq < 1e-6f || road.LengthSq < 1e-6f || (head.x * road.x + head.y * road.y) < DrumRoadCos * head.Length * road.Length) head = road; }   // rules 135: never turned off its road
                if (head.LengthSq < 1e-6f) head = GoalPos - d.Pos;
                d.Ahead = head.LengthSq < 1e-6f ? new Vec2(0, -1) : head.Normalized;
                d.Side = new Vec2(-d.Ahead.y, d.Ahead.x);
            }
            if (drumCount == 0) { drumBuilding = false; return; }
            // each living monster joins the nearest drum in reach on the drummer's own floor (a drummer its own)
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                var at = new Vec2(e.x[s], e.y[s]);
                int best = -1; float bestD = float.MaxValue;
                for (int i = 0; i < drumCount; i++)
                {
                    float d2 = drums[i].Slot == s ? -1f : Vec2.DistSq(at, drums[i].Pos);
                    if (d2 <= drums[i].Radius * drums[i].Radius && d2 < bestD && (d2 < 0f || Reaches(drums[i].Pos, at, ReachWay.Floor))) { bestD = d2; best = i; }
                }
                if (best < 0) continue;
                drumOf[s] = best;
                ref var pack = ref drums[best];
                drumEdge[s] = bestD > pack.Radius * pack.Radius * 0.5f;
                pack.Members++;
                var k = Tables.Enemies[e.kind[s]];
                if (k.ShieldArcDegrees > 0 && !e.shieldGone[s] && pack.Slot != s)
                {
                    pack.Shields.Add(s);
                    pack.Pace = Math.Min(pack.Pace, WalkSpeed(s));   // its own pace (drumBuilding: no drum in it)
                }
            }
            for (int n = 0; n < drumCount; n++)
            {
                ref var d = ref drums[n];
                var dk = Tables.Enemies[e.kind[d.Slot]];
                if (d.Shields.Count == 0) { d.Pace = 0f; continue; }
                d.Pace *= dk.DrumSpeedScale;
                // the front line, side by side from left to right as they stand (slot order breaks a tie), each a body wide
                var line = d;   // a copy for the sort (same Shields list)
                d.Shields.Sort((a, b) =>
                {
                    float la = Side(line, a), lb = Side(line, b);
                    return la < lb ? -1 : la > lb ? 1 : a.CompareTo(b);
                });
                d.Front = dk.DrumFront; d.Line = float.MaxValue;
                for (int i = 0; i < d.Shields.Count; i++) { drumPlace[d.Shields[i]] = i; d.Line = Math.Min(d.Line, AheadOf(d, d.Shields[i])); }
            }
            drumBuilding = false;
        }

        /// <summary>
        /// Rules 135 (FTT-252, fight's trace): the drummer's road to the goal (its kind's road field), for the way its pack faces when its own
        /// heading points back from that road (the crowd or a cliff turned it); otherwise the pack keeps its heading. It aims at the cell
        /// DrumRoadCells along that road, so it does not wobble with each cell's centre. No road known: straight at the goal.
        /// </summary>
        Vec2 DrumRoad(int s, Vec2 pos)
        {
            int c = Grid.CellOf(pos), at = -1;
            var field = FieldAt(Enemies.kind[s], c);
            for (int i = 0; i < DrumRoadCells; i++) { int next = field.NextCell(c); if (next < 0 || next == c) break; at = c = next; }
            return at >= 0 ? Grid.CellCentre(at) - pos : GoalPos - pos;
        }

        /// <summary>How many cells down its road a drummer looks for the way its pack faces (DrumRoad).</summary>
        const int DrumRoadCells = 4;

        /// <summary>A drummer heading more than 60 degrees off its road is taken as turned by the crowd or a cliff: its pack faces the road instead.</summary>
        const float DrumRoadCos = 0.5f;

        /// <summary>How far ahead of the drummer (the pack's way) this one stands; behind is below 0.</summary>
        float AheadOf(in DrumPack d, int s) => (Enemies.x[s] - d.Pos.x) * d.Ahead.x + (Enemies.y[s] - d.Pos.y) * d.Ahead.y;

        float Side(in DrumPack d, int s) => (Enemies.x[s] - d.Pos.x) * d.Side.x + (Enemies.y[s] - d.Pos.y) * d.Side.y;

        /// <summary>Where the i-th shielder of a pack stands: DrumFront ahead of the drummer, the line centred on it, a body wide each.</summary>
        Vec2 FrontSpot(in DrumPack d, int s, int i)
        {
            var dk = Tables.Enemies[Enemies.kind[d.Slot]];
            float width = Tables.Enemies[Enemies.kind[s]].Radius * 2f;
            float across = (i - (d.Shields.Count - 1) * 0.5f) * width;
            return d.Pos + d.Ahead * dk.DrumFront + d.Side * across;
        }

        /// <summary>
        /// A walker's pace near a drum (WalkSpeed passes its own pace in): with shielders, the pack's one pace; at half of it a monster not
        /// yet behind the shield line (the rearmost shielder), or the drummer while that line is less than DrumFront ahead of it, so the
        /// shielders get in front. Read from where each stands now, nothing kept. Without shielders, its own times the drum's speedScale.
        /// </summary>
        float DrumPace(int s, float walk)
        {
            if (drumBuilding) return walk;
            DrumsNow();
            if (drumCount == 0 || s >= drumOf.Length || drumOf[s] < 0) return walk;
            var d = drums[drumOf[s]];
            if (d.Shields.Count == 0) return walk * Tables.Enemies[Enemies.kind[d.Slot]].DrumSpeedScale;
            if (walk <= 0f) return walk;   // held still (frozen, a charge's recovery): the drum does not move it
            if (drumPlace[s] >= 0) return d.Pace;
            float ahead = AheadOf(d, s);
            bool waits = d.Slot == s ? d.Line < d.Front - 1f   // the line a metre short of its place: the drummer lets it pull ahead
                : ahead > d.Line - 1f || (ahead > 0f && drumEdge[s]);   // in front of the line, or wandering out of the drum's reach ahead
            return waits ? d.Pace * 0.5f : d.Pace;
        }

        /// <summary>A blow's scale near a drum: the drum's damageScale for its pack, not the drummer; 1 elsewhere.</summary>
        float DrumHit(int s)
        {
            DrumsNow();
            if (drumCount == 0 || s >= drumOf.Length || drumOf[s] < 0) return 1f;
            var d = drums[drumOf[s]];
            return d.Slot == s ? 1f : Tables.Enemies[Enemies.kind[d.Slot]].DrumDamageScale;
        }

        /// <summary>
        /// A shielder of a pack steers to its place in the front line, still walking the pack's way. Anyone else of a pack with shielders
        /// caught in front of the line (a metre behind it, as DrumPace measures) falls back to the drummer's side of it, out of the shields'
        /// way. The drummer and the rest as they were. From rules 135 "in front" is measured along the drummer's road (DrumRoad).
        /// </summary>
        Vec2 Formation(int s, EnemyKind k, Vec2 pos, Vec2 dir)
        {
            if (Enemies.chargeLeft[s] > 0f || Enemies.backLeft[s] > 0f) return dir;   // FTT-237: a charge and its back off keep their own line
            DrumsNow();
            if (drumCount == 0 || s >= drumOf.Length || drumOf[s] < 0) return dir;
            var d = drums[drumOf[s]];
            if (drumPlace[s] < 0)
            {
                if (d.Shields.Count == 0 || d.Slot == s || AheadOf(d, s) <= d.Line - 1f) return dir;
                var back = d.Pos + d.Side * (Side(d, s) * 0.5f) - pos;   // beside the drummer, closer in
                return back.LengthSq < 1e-6f ? dir : back.Normalized;
            }
            var to = FrontSpot(d, s, drumPlace[s]) - pos;
            if (to.LengthSq < 0.04f) return dir;
            var want = to.Normalized + d.Ahead * 0.5f; if (Rules >= RulesDrumRoad && want.LengthSq > 1e-6f && AheadOf(d, s) >= 0f) want = dir * 1.5f + want.Normalized;   // to its place, leaning the pack's way; rules 135: once level with the drummer, never more than about 34 degrees off its own road (a shield turned across a narrow way jams the pack)
            return want.LengthSq < 1e-6f ? dir : want.Normalized;
        }

        /// <summary>The drum's beat: a DrumBeat event every DrumBeatSeconds (spread by slot, so two drums do not beat as one).</summary>
        void DrumBeat(int s, EnemyKind k, Vec2 pos, EventBuffer events)
        {
            int every = Math.Max(1, (int)Math.Round(k.DrumBeatSeconds * SimTime.TicksPerSecond));
            if ((Tick + s * 7) % every != 0) return;
            DrumsNow();
            int members = 1;
            for (int n = 0; n < drumCount; n++) if (drums[n].Slot == s) members = drums[n].Members;
            events.Add(CoreEvents.DrumBeat, Enemies.IdOf(s), Enemies.kind[s], members, k.DrumRadius, pos);
        }
    }
}
