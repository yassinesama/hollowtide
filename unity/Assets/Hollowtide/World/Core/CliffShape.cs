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

        // -1 to 1: wide bays and noses (about 14 m) with smaller bites (about 4 m) on them.
        public static float Wobble(float x, float y)
        {
            float v = 0.72f * (Noise(x * 0.07f + 3.1f, y * 0.07f - 7.7f) * 2f - 1f) + 0.28f * (Noise(x * 0.25f - 11f, y * 0.25f + 5f) * 2f - 1f);
            return Mathf.Clamp(v * 1.4f, -1f, 1f);
        }

        // Smooth value noise, 0 to 1.
        public static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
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
