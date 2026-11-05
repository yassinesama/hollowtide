using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Dots spaced evenly along the enemy road, from the rift to the core, corners included. No Unity
    // in here so a plain dotnet test can check it (make ui-check).
    public static class RoadDots
    {
        public static List<(float x, float y)> Along(IList<(float x, float y)> road, float step)
        {
            var dots = new List<(float x, float y)>();
            if (road == null || road.Count == 0 || step <= 0f) return dots;
            dots.Add(road[0]);
            float toNext = step;
            for (int i = 1; i < road.Count; i++)
            {
                float ax = road[i - 1].x, ay = road[i - 1].y, dx = road[i].x - ax, dy = road[i].y - ay;
                float len = (float)Math.Sqrt(dx * dx + dy * dy), at = toNext;
                for (; at <= len; at += step) dots.Add((ax + dx * at / len, ay + dy * at / len));
                toNext = at - len;
            }
            return dots;
        }
    }
}
