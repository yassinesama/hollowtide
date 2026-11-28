using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "lake" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_lake = Scene("lake", "maps/test-frozen-lake", "-", "-", "-", p => p.Lake());

        IEnumerator Lake()
        {
            Send(new DebugSetSeason { season = "Winter" }, "winter");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank" }) Send(new DebugGive { item = item, count = 400 }, "give");
            // The fence across the lake along y = 0, a gap from x 11 to 13.
            Send(new PlaceWall { kind = "palisade", from = new Vector2(4f, 0f), to = new Vector2(11f, 0f) }, "fence west");
            Send(new PlaceWall { kind = "palisade", from = new Vector2(13f, 0f), to = new Vector2(20f, 0f) }, "fence east");
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(1f);
            Spawn("runner", 12f, 18f, 12, 1f);
            var lastY = new Dictionary<int, float>(); var crossings = new List<float>();
            float end = Time.time + 25f;
            while (Time.time < end)
            {
                yield return null;
                var e = Cur.Enemies;
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.Alive[s]) continue;
                    int key = s * 100000 + e.Generation[s];
                    if (lastY.TryGetValue(key, out var y0) && y0 >= 0f && e.Y[s] < 0f) crossings.Add(e.X[s]);
                    lastY[key] = e.Y[s];
                }
            }
            int onIce = crossings.FindAll(x => x >= 4f && x <= 20f).Count;
            int throughGap = crossings.FindAll(x => x >= 10.5f && x <= 13.5f).Count;
            int throughFence = crossings.FindAll(x => (x >= 4f && x < 10.5f) || (x > 13.5f && x <= 20f)).Count;
            Check("lake crossing", onIce > 0, $"{crossings.Count} crossings of y 0, {onIce} over the lake");
            Check("lake fence", throughFence == 0 && throughGap == onIce, $"{throughGap} through the gap, {throughFence} through the fence");
        }
    }
}
