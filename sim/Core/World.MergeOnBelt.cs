using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // A merge dropped on a belt point, like a fork: the belt is cut there, every belt arriving at the point ends on one of its taking
    // sides, the one leaving starts from its giving side, and the merge is turned to fit when the player's turn does not.
    public sealed partial class World
    {
        /// <summary>While checking a merge on a belt: the belt point it sits on (those pieces do not count as running through it).</summary>
        Vec2? onBeltAt;

        readonly List<(int slot, int dir, int role)> mergeTouch = new List<(int, int, int)>(); // role: 0 arrives, 1 leaves, 2 passes through

        static int DirOf(Vec2 d) => Math.Abs(d.x) > Math.Abs(d.y) ? (d.x > 0 ? 1 : 3) : (d.y > 0 ? 0 : 2); // as a side: 0 north, 1 east, 2 south, 3 west
        static Vec2 Step(int side) => side == 0 ? new Vec2(0, 1) : side == 1 ? new Vec2(1, 0) : side == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);

        /// <summary>
        /// Can this kind (a merge) go on the belt point p? Null and the rotation to use, "not_on_belt" when no belt passes there (place it
        /// as any building), or a refusal: no_fit when the belts there cannot meet its sides, or the usual placement reasons.
        /// </summary>
        public string CheckMergeOnBelt(int kind, Vec2 p, int wantRotation, out int rotation)
        {
            rotation = wantRotation;
            mergeTouch.Clear();
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                int dir = DirOf(q.To - q.From);
                if (Vec2.DistSq(q.To, p) < 0.0025f) mergeTouch.Add((s, dir, 0));
                else if (Vec2.DistSq(q.From, p) < 0.0025f) mergeTouch.Add((s, dir, 1));
                else if (DistPointSegment(p, q.From, q.To) < 0.05f) mergeTouch.Add((s, dir, 2));
            }
            if (mergeTouch.Count == 0) return "not_on_belt";
            float half = Tables.Buildings[kind].Size * 0.5f;
            int outDir = -1, outs = 0;
            foreach (var t in mergeTouch)
            {
                if (t.role != 0) { outs++; outDir = t.dir; }
                // Room to cut: the half metre each side of the point must be on the piece.
                ref readonly BeltPiece q = ref BeltPieces.items[t.slot];
                if (t.role == 0 && q.Length < half + 0.05f) return "no_fit";
                if (t.role == 1 && q.Length < half + 0.05f) return "no_fit";
            }
            if (outs > 1) return "no_fit";
            if (outDir < 0) outDir = mergeTouch[0].dir; // only arrivals: it gives straight on
            // A rotation whose giving side faces downstream and whose taking sides take every arrival (it enters opposite its travel).
            int Fits(int rot)
            {
                int ins = Sides.Rotate(InSidesOf(kind), rot), outsBits = Sides.Rotate(OutSidesOf(kind), rot);
                if ((outsBits & (1 << outDir)) == 0) return -1;
                foreach (var t in mergeTouch) if (t.role != 1 && (ins & (1 << ((t.dir + 2) % 4))) == 0) return -1;
                return rot;
            }
            int chosen = Fits(((wantRotation % 360) + 360) % 360 / 90 * 90);
            for (int r = 0; r < 360 && chosen < 0; r += 90) chosen = Fits(r);
            if (chosen < 0) return "no_fit";
            rotation = chosen;
            onBeltAt = p;
            try { return CheckBuilding(kind, p, out _); }
            finally { onBeltAt = null; }
        }

        /// <summary>Puts a merge on the belt point p (checked first with CheckMergeOnBelt): cuts the belts there and lays it. Returns its id.</summary>
        public int AddMergeOnBelt(int kind, Vec2 p, int rotation)
        {
            float half = Tables.Buildings[kind].Size * 0.5f;
            // Cut a belt running through the point into two pieces meeting there.
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (DistPointSegment(p, q.From, q.To) < 0.05f && Vec2.DistSq(q.From, p) > 0.0025f && Vec2.DistSq(q.To, p) > 0.0025f) { SplitPiece(s, p); break; }
            }
            // Pull every end back half a metre, onto the merge's sides.
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref BeltPiece q = ref BeltPieces.items[s];
                var dir = Step(DirOf(q.To - q.From));
                if (Vec2.DistSq(q.To, p) < 0.0025f)
                {
                    q.To = p - dir * half;
                    q.Length -= half;
                    for (int it = q.Head; it != -1; it = BeltItems.next[it]) if (BeltItems.dist[it] > q.Length) BeltItems.dist[it] = q.Length;
                }
                else if (Vec2.DistSq(q.From, p) < 0.0025f)
                {
                    q.From = p + dir * half;
                    q.Length -= half;
                    for (int it = q.Head; it != -1; it = BeltItems.next[it]) BeltItems.dist[it] = Math.Max(0f, BeltItems.dist[it] - half);
                }
            }
            int id = AddBuilding(kind, p, rotation, -1);
            LinksChanged();
            return id;
        }
    }
}
