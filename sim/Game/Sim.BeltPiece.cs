using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // One belt tile at a time (DESIGN.md, 4 Nov second batch, option A): a 1 m piece from a whole metre point toward one side. It joins a
    // belt whose open end it starts on, and its end links like any belt end (a socket or fork within reach, another belt's start or side).
    public sealed partial class Sim
    {
        readonly List<RawBeltTile> previewRaw = new List<RawBeltTile>();
        readonly List<BeltTile> previewTiles = new List<BeltTile>(), previewAnswer = new List<BeltTile>();
        readonly Dictionary<long, int> previewIndex = new Dictionary<long, int>();

        /// <summary>The 1 m belt a PlaceBeltPiece lays, as the points PlaceBelt would take (snapped, the end on a socket or fork within reach).</summary>
        PlaceBelt PieceAsBelt(PlaceBeltPiece c)
        {
            var at = SnapPoint(c.Pos);
            int side = ((c.ToSide % 4) + 4) % 4;
            return (PlaceBelt)Snap(new PlaceBelt(new List<Vec2> { at, at + BeltShapes.Step(side) }));
        }

        Result DoPlaceBeltPiece(PlaceBeltPiece c, bool apply)
        {
            var belt = PieceAsBelt(c);
            var tiles = PreviewPieceTiles(belt.Points); // before laying it: the answer describes the change
            var r = DoPlaceBelt(belt, apply);
            var answer = new Result(r.Ok, r.Reason, r.Refund, r.Id) { Tiles = tiles, Points = belt.Points, Reversed = belt.Reversed }; // never touch the shared Success result
            return answer;
        }

        /// <summary>
        /// The tiles that change if this belt is laid: the new ones (IsNew) and the existing ones whose look changes (a straight that becomes
        /// a curve, an open end that becomes a plain tile). Worked out without touching the world. Reused by the next call: copy to keep.
        /// </summary>
        IReadOnlyList<BeltTile> PreviewPieceTiles(IReadOnlyList<Vec2> pts)
        {
            previewAnswer.Clear();
            var now = State.BeltTiles; // the current looks, for comparison
            BeltShapes.FromWorld(World, previewRaw);
            if (pts == null || pts.Count < 2) return previewAnswer;
            // The old open end where the new piece starts (or lands) is no longer an end.
            previewRaw.RemoveAll(t => t.OpenEnd && (Near(t.Pos, pts[0]) || Near(t.Pos, pts[pts.Count - 1])));
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var d = pts[i + 1] - pts[i];
                float len = Math.Abs(d.x) + Math.Abs(d.y);
                if (len < 0.01f) continue;
                byte o = BeltShapes.SideOf(d);
                var step = d * (1f / len);
                for (int k = 0; k < len - 0.01f; k++)
                {
                    var p = pts[i] + step * k;
                    previewRaw.RemoveAll(t => Near(t.Pos, p));
                    previewRaw.Add(new RawBeltTile { Pos = p, Out = o, IsNew = true });
                }
            }
            // Its end: an open end unless it lands on a belt, a fork or a socket.
            var end = pts[pts.Count - 1];
            var lastStep = pts[pts.Count - 1] - pts[pts.Count - 2];
            bool linked = World.NearestSplitter(end) >= 0 || World.NearestSocket(end, true, false, out _, out _, out _)
                          || previewRaw.Exists(t => !t.OpenEnd && Near(t.Pos, end));
            if (!linked) previewRaw.Add(new RawBeltTile { Pos = end, Out = BeltShapes.SideOf(lastStep), OpenEnd = true, IsNew = true });
            BeltShapes.Derive(previewRaw, previewTiles, previewIndex);
            foreach (var t in previewTiles)
            {
                if (t.IsNew) { previewAnswer.Add(t); continue; }
                // An existing tile next to the new ones whose look changes.
                bool beside = false;
                foreach (var n in previewTiles) if (n.IsNew && Vec2.DistSq(n.Pos, t.Pos) <= 1.01f) { beside = true; break; }
                if (!beside) continue;
                bool same = false;
                foreach (var o in now)
                    if (Near(o.Pos, t.Pos) && o.FromSide == t.FromSide && o.ToSide == t.ToSide && o.OpenEnd == t.OpenEnd && o.SideJoin == t.SideJoin) { same = true; break; }
                if (!same) previewAnswer.Add(t);
            }
            return previewAnswer;
        }

        static bool Near(Vec2 a, Vec2 b) => Vec2.DistSq(a, b) < 0.01f;
    }
}
