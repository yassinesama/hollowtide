using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public enum WallPieceStatus : byte
    {
        /// <summary>It will be laid.</summary>
        Ok = 0,
        /// <summary>It cannot be laid: Reason says why (blocked, out_of_fog, bad_shape). One blocked piece refuses the whole line.</summary>
        Blocked = 1,
        /// <summary>A building stands here: the line stops at its edges and the building closes the gap. Nothing is laid, BuildingId says which.</summary>
        SkippedBuilding = 2,
    }

    /// <summary>One stretch of a drawn wall line, in order from its start: a wall piece, a gate over a belt, or a building it skips.</summary>
    public struct WallPiece
    {
        public Vec2 From, To;
        /// <summary>The wall kind laid here (Tables.Walls index), the gate kind for a gate; -1 for a skipped building.</summary>
        public int Kind;
        public bool Gate;
        public WallPieceStatus Status;
        public string Reason;
        public int BuildingId;
    }

    // A drawn wall line may cross buildings and belts: across a building it stops at both edges (the building closes the gap),
    // across a belt it lays a gate so the belt keeps running.
    public sealed partial class World
    {
        /// <summary>
        /// The part of the segment a to b inside the rectangle, as distances from a (Liang and Barsky clipping). False when it misses.
        /// </summary>
        public static bool ClipSegment(Vec2 a, Vec2 b, Vec2 min, Vec2 max, out float t0, out float t1)
        {
            float len = Vec2.Dist(a, b);
            t0 = 0; t1 = 1;
            float dx = b.x - a.x, dy = b.y - a.y;
            float[] p = { -dx, dx, -dy, dy };
            float[] q = { a.x - min.x, max.x - a.x, a.y - min.y, max.y - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-6f) { if (q[i] < 0) return false; continue; }
                float r = q[i] / p[i];
                if (p[i] < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
                else { if (r < t0) return false; if (r < t1) t1 = r; }
            }
            t0 *= len; t1 *= len;
            return t1 > t0;
        }

        /// <summary>True when the wall line goes through the inside of the square (touching an edge is fine).</summary>
        static bool WallCutsBuilding(Vec2 a, Vec2 b, in Building bd)
            => ClipSegment(a, b, new Vec2(bd.Pos.x - bd.Half + 0.05f, bd.Pos.y - bd.Half + 0.05f), new Vec2(bd.Pos.x + bd.Half - 0.05f, bd.Pos.y + bd.Half - 0.05f), out _, out _);

        readonly List<(float a, float b, int id)> wallSkips = new List<(float, float, int)>();
        readonly List<(float a, float b)> wallGates = new List<(float, float)>();

        /// <summary>
        /// The pieces a wall drawn from "from" to "to" becomes, or the reason it cannot. gateKind is the gate to lay over belts (-1: none
        /// at this ring, a crossing belt is then blocked). A fixed size kind (a gate drawn on its own) is one piece, as before.
        /// </summary>
        public string PlanWall(int kind, Vec2 from, Vec2 to, int gateKind, List<WallPiece> into)
        {
            into.Clear();
            var k = Tables.Walls[kind];
            if (k.FixedLength > 0)
            {
                string one = CheckWall(kind, from, to);
                WallShape(kind, from, to, out var ga, out var gb);
                into.Add(new WallPiece { From = ga, To = gb, Kind = kind, Gate = k.BeltsCross, Status = one == null ? WallPieceStatus.Ok : WallPieceStatus.Blocked, Reason = one });
                return one;
            }
            float len = Vec2.Dist(from, to);
            if (len < 0.5f) { into.Add(new WallPiece { From = from, To = to, Kind = kind, Status = WallPieceStatus.Blocked, Reason = "bad_shape" }); return "bad_shape"; }
            var dir = (to - from) * (1f / len);
            wallSkips.Clear(); wallGates.Clear();

            // Buildings: skip their footprint.
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building bd = ref Buildings.items[s];
                if (ClipSegment(from, to, bd.Min, bd.Max, out float t0, out float t1) && t1 - t0 > 0.05f) wallSkips.Add((t0, t1, bd.Id));
            }

            // Belts: a gate where one crosses (not where it ends inside a skipped building), refused when it runs along the line.
            float gateLen = gateKind >= 0 ? Math.Max(0.5f, Tables.Walls[gateKind].FixedLength) : 3f;
            for (int s = 0; s < BeltPieces.High; s++)
            {
                if (!BeltPieces.IsAlive(s)) continue;
                ref readonly BeltPiece q = ref BeltPieces.items[s];
                if (!Crossing(from, to, q.From, q.To, out float t, out bool along)) continue;
                if (along)
                {
                    // A belt lying on the line: the whole line is refused, shown as one blocked stretch.
                    into.Add(new WallPiece { From = from, To = to, Kind = kind, Status = WallPieceStatus.Blocked, Reason = "blocked" });
                    return "blocked";
                }
                bool inSkip = false;
                foreach (var sk in wallSkips) if (t >= sk.a - 0.05f && t <= sk.b + 0.05f) inSkip = true;
                if (inSkip) continue;
                bool covered = false;
                foreach (var g in wallGates) if (t >= g.a && t <= g.b) covered = true;
                if (covered) continue;
                float g0 = t - gateLen * 0.5f, g1 = t + gateLen * 0.5f;
                // Keep the gate off the buildings and the other gates, still over the belt.
                foreach (var sk in wallSkips)
                {
                    if (g0 < sk.b && g1 > sk.a) { if (t >= sk.b) { g0 = sk.b; g1 = g0 + gateLen; } else { g1 = sk.a; g0 = g1 - gateLen; } }
                }
                foreach (var g in wallGates)
                {
                    if (g0 < g.b && g1 > g.a) { if (t >= g.b) { g0 = g.b; g1 = g0 + gateLen; } else { g1 = g.a; g0 = g1 - gateLen; } }
                }
                if (t < g0 - 0.01f || t > g1 + 0.01f) { g0 = t - gateLen * 0.5f; g1 = t + gateLen * 0.5f; } // no room: shown blocked below
                wallGates.Add((g0, g1));
            }

            // Everything else is plain wall, in order along the line; scraps under half a metre are left out.
            var cuts = new List<(float a, float b, bool gate, int id)>();
            foreach (var sk in wallSkips) cuts.Add((sk.a, sk.b, false, sk.id));
            foreach (var g in wallGates) cuts.Add((g.a, g.b, true, 0));
            cuts.Sort((x, y) => x.a.CompareTo(y.a));
            float at = 0;
            foreach (var c in cuts)
            {
                if (c.a - at >= 0.5f) into.Add(new WallPiece { From = from + dir * at, To = from + dir * c.a, Kind = kind });
                if (c.gate && gateKind < 0)
                    into.Add(new WallPiece { From = from + dir * c.a, To = from + dir * c.b, Kind = kind, Status = WallPieceStatus.Blocked, Reason = "needs_gate" });
                else if (c.gate) into.Add(new WallPiece { From = from + dir * c.a, To = from + dir * c.b, Kind = gateKind, Gate = true });
                else into.Add(new WallPiece { From = from + dir * Math.Max(at, c.a), To = from + dir * c.b, Kind = -1, Status = WallPieceStatus.SkippedBuilding, BuildingId = c.id });
                at = Math.Max(at, c.b);
            }
            if (len - at >= 0.5f) into.Add(new WallPiece { From = from + dir * at, To = to, Kind = kind });

            // Every piece is checked on its own, so the ghost can paint just the bad one red; the first reason refuses the line.
            string first = null;
            int laid = 0;
            for (int i = 0; i < into.Count; i++)
            {
                var piece = into[i];
                if (piece.Status == WallPieceStatus.SkippedBuilding) continue;
                if (piece.Status == WallPieceStatus.Blocked) { first = first ?? piece.Reason; continue; }
                laid++;
                string why = CheckWall(piece.Kind, piece.From, piece.To);
                if (why == null) continue;
                piece.Status = WallPieceStatus.Blocked;
                piece.Reason = why;
                into[i] = piece;
                first = first ?? why;
            }
            if (laid == 0) return first ?? "bad_shape";
            return first;
        }

        /// <summary>Where the wall line a to b crosses the belt c to d, as a distance from a. along: they lie on one line and overlap.</summary>
        static bool Crossing(Vec2 a, Vec2 b, Vec2 c, Vec2 d, out float t, out bool along)
        {
            t = 0; along = false;
            float rx = b.x - a.x, ry = b.y - a.y, sx = d.x - c.x, sy = d.y - c.y;
            float den = rx * sy - ry * sx;
            float len = (float)Math.Sqrt(rx * rx + ry * ry);
            if (Math.Abs(den) < 1e-6f)
            {
                // Parallel: a problem only when the belt lies on the wall line.
                if (DistPointSegment(c, a, b) < 0.4f || DistPointSegment(d, a, b) < 0.4f || DistPointSegment(a, c, d) < 0.4f) { along = true; return true; }
                return false;
            }
            float u = ((c.x - a.x) * sy - (c.y - a.y) * sx) / den;  // along the wall, 0 to 1
            float v = ((c.x - a.x) * ry - (c.y - a.y) * rx) / den;  // along the belt, 0 to 1
            const float slack = 0.15f;
            if (u < -slack / len || u > 1 + slack / len) return false;
            float blen = (float)Math.Sqrt(sx * sx + sy * sy);
            if (v < -0.4f / blen || v > 1 + 0.4f / blen) return false;
            t = Math.Max(0, Math.Min(len, u * len));
            return true;
        }

        /// <summary>What the pieces cost together, into totals indexed by item.</summary>
        public void PlanCost(List<WallPiece> pieces, int[] totals)
        {
            Array.Clear(totals, 0, totals.Length);
            foreach (var p in pieces)
            {
                if (p.Status == WallPieceStatus.SkippedBuilding) continue;
                var c = WallCost(p.Kind, p.From, p.To, out float scale);
                for (int i = 0; i < c.Items.Length; i++) totals[c.Items[i]] += Need(c.Counts[i], scale);
            }
        }
    }
}
