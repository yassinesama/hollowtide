using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A too far action walks the hero there first (9 Nov). Where to: the selected thing nearest the
    // hero, and the point on the way to it that puts it well inside his build circle. No Unity in
    // here, so the plain checks run it.
    public static class WalkPlan
    {
        public const float Inside = 0.8f;   // stop at 80 percent of the circle, so the edge never decides

        // The stop for a hero at (hx, hy) with build circle reach, for these targets. far is false
        // when the nearest target is already inside; metres is the walk.
        public static (float x, float y, float metres, bool far) Stop(float hx, float hy, IList<(float x, float y)> targets, float reach)
        {
            if (targets == null || targets.Count == 0 || reach <= 0f) return (hx, hy, 0f, false);
            var best = targets[0]; float bestD = float.MaxValue;
            foreach (var t in targets)
            {
                float d = Dist(hx, hy, t.x, t.y);
                if (d < bestD) { bestD = d; best = t; }
            }
            float want = reach * Inside;
            if (bestD <= want) return (hx, hy, 0f, false);
            float k = (bestD - want) / bestD;
            float sx = hx + (best.x - hx) * k, sy = hy + (best.y - hy) * k;
            return (sx, sy, bestD - want, true);
        }

        // "walk 60 m": rounded to 5 m, never 0.
        public static string Words(float metres) => "walk " + Math.Max(5, (int)Math.Round(metres / 5f) * 5) + " m";

        static float Dist(float ax, float ay, float bx, float by) { float dx = bx - ax, dy = by - ay; return (float)Math.Sqrt(dx * dx + dy * dy); }
    }
}
