#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Small geometry helpers: rectangles and segments.
    public sealed partial class World
    {
        // ----- small geometry helpers -----

        static bool RectsOverlap(Vec2 aMin, Vec2 aMax, Vec2 bMin, Vec2 bMax)
            => aMin.x < bMax.x && aMax.x > bMin.x && aMin.y < bMax.y && aMax.y > bMin.y;

        public static float DistPointSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSq;
            if (l2 < 1e-8f) return Vec2.Dist(p, a);
            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2;
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return Vec2.Dist(p, new Vec2(a.x + ab.x * t, a.y + ab.y * t));
        }
    }
}
