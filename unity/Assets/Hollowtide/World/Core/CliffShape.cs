using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The drawn rim of a plateau (design, 11 Nov "The valley as a canyon"): content's straight edges cut into short
    // pieces and pushed in and out by a smooth noise, so the rim wanders in bays and noses within Wander metres of the
    // sim's edge instead of following a ruler. Ramp edges stay straight (the units walk them where the sim says), and
    // the wander fades to nothing near a ramp. Ground (the height grid) and the cliff drawing both read this one shape,
    // so what stands on the top and what is drawn agree. The sim's walkable edge is untouched.
    public static class CliffShape
    {
        public const float Step = 1.2f, Wander = 1.5f, RampFade = 4f;

        public sealed class Rim
        {
            public int Plateau;                                              // its index in map.Plateaus
            public readonly List<Vector2> Points = new List<Vector2>();     // the wandering rim, in order round the plateau
            public readonly List<Vector2> Base = new List<Vector2>();       // the same points on content's straight edge
            public readonly List<Vector2> Outward = new List<Vector2>();    // away from the top, per point
            public readonly List<bool> RampAfter = new List<bool>();        // the piece from this point to the next is a ramp
            public readonly List<float> Along = new List<float>();          // metres round the rim, for the noise and the uv
            public readonly List<int> Corner = new List<int>();             // the index of each of content's corners in Points
        }

        public static Rim Of(List<(float x, float y)> poly, List<(float ax, float ay, float bx, float by)> ramps)
        {
            var rim = new Rim();
            int n = poly.Count;
            if (n < 3) return rim;
            float area = 0f;
            for (int i = 0; i < n; i++) { var a = poly[i]; var b = poly[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
            bool ccw = area > 0f;
            var normals = new Vector2[n];
            var isRamp = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var a = V(poly[i]); var b = V(poly[(i + 1) % n]);
                var d = (b - a).normalized;
                normals[i] = ccw ? new Vector2(d.y, -d.x) : new Vector2(-d.y, d.x);
                isRamp[i] = OnRamp(ramps, poly[i], poly[(i + 1) % n]);
            }
            float along = 0f;
            for (int i = 0; i < n; i++)
            {
                var a = V(poly[i]); var b = V(poly[(i + 1) % n]);
                float len = Vector2.Distance(a, b);
                int pieces = isRamp[i] ? 1 : Mathf.Max(1, Mathf.CeilToInt(len / Step));
                rim.Corner.Add(rim.Points.Count);
                for (int k = 0; k < pieces; k++)
                {
                    float t = k / (float)pieces;
                    var p = Vector2.Lerp(a, b, t);
                    var nrm = k == 0 ? (normals[i] + normals[(i + n - 1) % n]).normalized : normals[i];
                    // No wander at a corner touching a ramp, and fading in over RampFade metres from it.
                    float fade = 1f;
                    if (isRamp[i] || (k == 0 && isRamp[(i + n - 1) % n])) fade = 0f;
                    else
                    {
                        float fromStart = t * len, toEnd = (1f - t) * len;
                        if (isRamp[(i + n - 1) % n]) fade = Mathf.Min(fade, fromStart / RampFade);
                        if (isRamp[(i + 1) % n]) fade = Mathf.Min(fade, toEnd / RampFade);
                        fade = Mathf.Clamp01(fade);
                    }
                    float w = Wander * fade * Wobble(p.x, p.y);
                    rim.Points.Add(p + nrm * w);
                    rim.Base.Add(p);
                    rim.Outward.Add(nrm);
                    rim.RampAfter.Add(isRamp[i]);
                    rim.Along.Add(along + t * len);
                }
                along += len;
            }
            return rim;
        }

        // The rule (design, 11 Nov night "height, one rule set"): the drawn edge is the sim's own, the borders of the 2 m cells
        // of floor `id` (a cell is on the plateau when its centre is inside content's polygon). Bumps are decoration only,
        // at most Bump metres, and fade out at every corner, so no spot a body stands on changes floor. One Rim per closed
        // border, its points in order with the plateau on the left; a border piece between two of the sim's ramp cells is a
        // ramp (no wall). Plateau is filled in by the caller.
        public const float Bump = 0.3f;

        public static List<Rim> FromCells(byte[] level, bool[] ramp, int w, int h, float ox, float oy, float cell, byte id)
        {
            var rims = new List<Rim>();
            bool On(int cx, int cy) => cx >= 0 && cy >= 0 && cx < w && cy < h && level[cy * w + cx] == id;
            bool Ramp(int cx, int cy) => cx >= 0 && cy >= 0 && cx < w && cy < h && ramp != null && ramp.Length == level.Length && ramp[cy * w + cx];
            // Every border edge, as corner points (integer grid corners), directed so the plateau is on its left.
            var next = new Dictionary<long, List<(int x, int y, bool ramp)>>();
            void Edge(int ax, int ay, int bx, int by, bool r)
            {
                long k = ((long)ax << 32) | (uint)ay;
                if (!next.TryGetValue(k, out var l)) next[k] = l = new List<(int, int, bool)>();
                l.Add((bx, by, r));
            }
            for (int cy = 0; cy < h; cy++)
                for (int cx = 0; cx < w; cx++)
                {
                    if (!On(cx, cy)) continue;
                    if (!On(cx, cy - 1)) Edge(cx, cy, cx + 1, cy, Ramp(cx, cy) && Ramp(cx, cy - 1));               // below: west to east
                    if (!On(cx + 1, cy)) Edge(cx + 1, cy, cx + 1, cy + 1, Ramp(cx, cy) && Ramp(cx + 1, cy));       // right: south to north
                    if (!On(cx, cy + 1)) Edge(cx + 1, cy + 1, cx, cy + 1, Ramp(cx, cy) && Ramp(cx, cy + 1));       // above: east to west
                    if (!On(cx - 1, cy)) Edge(cx, cy + 1, cx, cy, Ramp(cx, cy) && Ramp(cx - 1, cy));               // left: north to south
                }
            while (next.Count > 0)
            {
                // One closed border: walk edge to edge from any start.
                long startKey = 0; foreach (var k in next.Keys) { startKey = k; break; }
                var corners = new List<(int x, int y, bool ramp)>();
                int sx = (int)(startKey >> 32), sy = (int)(uint)startKey, x = sx, y = sy;
                int guard = w * h * 4 + 8;
                while (guard-- > 0)
                {
                    long k = ((long)x << 32) | (uint)y;
                    if (!next.TryGetValue(k, out var outs) || outs.Count == 0) break;
                    var e = outs[outs.Count - 1];
                    outs.RemoveAt(outs.Count - 1);
                    if (outs.Count == 0) next.Remove(k);
                    corners.Add((x, y, e.ramp));
                    x = e.x; y = e.y;
                    if (x == sx && y == sy) break;
                }
                if (corners.Count >= 4) rims.Add(Pieces(corners, ox, oy, cell));
            }
            return rims;
        }

        // A closed border of grid corners to a rim: straight runs (a turn or a change between wall and ramp ends a run), each
        // cut into pieces about Step long, pushed out and in by up to Bump, nothing at the run's ends.
        static Rim Pieces(List<(int x, int y, bool ramp)> corners, float ox, float oy, float cell)
        {
            var rim = new Rim();
            int n = corners.Count;
            Vector2 P(int i) { var c = corners[(i % n + n) % n]; return new Vector2(ox + c.x * cell, oy + c.y * cell); }
            bool R(int i) => corners[(i % n + n) % n].ramp;
            // Start at a run's first corner, so every run is whole.
            int first = 0;
            for (int i = 0; i < n; i++)
            {
                var din = P(i) - P(i - 1); var dout = P(i + 1) - P(i);
                if (Vector2.Dot(din.normalized, dout.normalized) < 0.99f || R(i) != R(i - 1)) { first = i; break; }
            }
            float along = 0f;
            int at = first;
            for (int done = 0; done < n;)
            {
                // The run from corner `at` while the direction and the ramp flag stay the same.
                int end = at + 1, steps = 1;
                var d = (P(at + 1) - P(at)).normalized;
                while (steps < n && Vector2.Dot((P(end + 1) - P(end)).normalized, d) > 0.99f && R(end) == R(at)) { end++; steps++; }
                var a = P(at); var b = P(end);
                float len = Vector2.Distance(a, b);
                var outward = new Vector2(d.y, -d.x);   // plateau on the left: right is outward
                bool isRamp = R(at);
                int pieces = isRamp ? 1 : Mathf.Max(1, Mathf.CeilToInt(len / Step));
                rim.Corner.Add(rim.Points.Count);
                var dPrev = (P(at) - P(at - 1)).normalized;
                var outPrev = new Vector2(dPrev.y, -dPrev.x);
                for (int k = 0; k < pieces; k++)
                {
                    float t = k / (float)pieces;
                    var p = Vector2.Lerp(a, b, t);
                    var nrm = k == 0 ? (outward + outPrev).normalized : outward;
                    float fade = isRamp ? 0f : Mathf.Clamp01(Mathf.Min(t * len, (1f - t) * len) / 1f);
                    // 19 Nov (Yassine: "grass ... hovers over the cliff"; content's rims are straight on the 2 m grid): no wobble on a cell
                    // rim, the cliff face stands exactly on the cells' edge, under the top's edge.
                    rim.Points.Add(p);
                    rim.Base.Add(p);
                    rim.Outward.Add(nrm);
                    rim.RampAfter.Add(isRamp);
                    rim.Along.Add(along + t * len);
                }
                along += len;
                done += steps;
                at = end;
            }
            return rim;
        }

        // -1 to 1: wide bays and noses (about 14 m) with smaller bites (about 4 m) on them.
        public static float Wobble(float x, float y)
        {
            float v = 0.72f * (Noise(x * 0.07f + 3.1f, y * 0.07f - 7.7f) * 2f - 1f) + 0.28f * (Noise(x * 0.25f - 11f, y * 0.25f + 5f) * 2f - 1f);
            return Mathf.Clamp(v * 1.4f, -1f, 1f);
        }

        // Smooth value noise, 0 to 1.
        public static float Noise(float x, float y) => Noise(x, y, false);

        // The same noise for the ground paint too (GroundPaint, fullBits): the one difference between the two is how the
        // hash is turned into 0 to 1, its low 24 bits here, all 32 there.
        public static float Noise(float x, float y, bool fullBits)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy, fullBits), b = Hash(ix + 1, iy, fullBits), c = Hash(ix, iy + 1, fullBits), d = Hash(ix + 1, iy + 1, fullBits);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float Hash(int x, int y, bool fullBits)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return fullBits ? h / (float)uint.MaxValue : (h & 0xffffff) / 16777215f;
            }
        }

        // An edge is a ramp's when the ramp's middle lies on it.
        public static bool OnRamp(List<(float ax, float ay, float bx, float by)> ramps, (float x, float y) a, (float x, float y) b)
        {
            foreach (var (ax, ay, bx, by) in ramps)
            {
                var m = new Vector2((ax + bx) / 2f, (ay + by) / 2f);
                var p = V(a); var q = V(b);
                var d = q - p;
                float t = Mathf.Clamp01(Vector2.Dot(m - p, d) / Mathf.Max(0.0001f, d.sqrMagnitude));
                if (Vector2.Distance(p + d * t, m) < 0.5f) return true;
            }
            return false;
        }

        // Point in polygon for the rim's points.
        public static bool Inside(List<Vector2> poly, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                var a = poly[i]; var b = poly[j];
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static Vector2 V((float x, float y) p) => new Vector2(p.x, p.y);
    }
}
