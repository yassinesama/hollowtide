using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "dusk" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_dusk = Scene("dusk", "maps/valley", "small", "front", "-", p => p.DuskScene());

        // The dusk hitch (13 Nov night, Yassine: "the dusk announce almost made my laptop crash"). On the valley with a built base
        // (towers, camps, sawmills, a crowd of units), at 3x: 4 s of day, then the phase set to dusk, then 6 s. The worst frame and
        // the average of each part are logged with the instances drawn; a dusk frame over 100 ms fails. Graphics on (parade.sh).
        IEnumerator DuskScene()
        {
            Send(new DebugBuildRadius { tiles = 120f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block", "arrow" }) Send(new DebugGive { item = item, count = 2000 }, "give");
            var hearth = new Vector2(Cur.HearthX, Cur.HearthY);
            for (int i = 0; i < 12; i++)
            {
                float ang = i * Mathf.PI * 2f / 12f;
                Send(new PlaceBuilding { kind = "arrow_tower", pos = hearth + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 14f }, "tower");
                Send(new PlaceBuilding { kind = i % 2 == 0 ? "sawmill" : "lumber_camp", pos = hearth + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 8f }, "maker");
            }
            foreach (var u in new[] { "archer", "knight", "pyromancer" }) Send(new DebugSpawnUnit { kind = u, pos = hearth + new Vector2(0f, -4f), count = 15 }, u);
            Send(new SetSpeed { speed = 3 }, "speed");
            yield return new WaitForSeconds(8f);   // built
            var day = new List<float>(); var dusk = new List<float>();
            float until = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < until) { yield return null; day.Add(Time.unscaledDeltaTime * 1000f); }
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            until = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < until) { yield return null; dusk.Add(Time.unscaledDeltaTime * 1000f); }
            string Sum(List<float> f) => f.Count == 0 ? "no frames" : $"{f.Count} frames, average {f.Average():0.0} ms, worst {f.Max():0.0} ms";
            Debug.Log($"parade {scene} frames: day {Sum(day)}; dusk {Sum(dusk)}; enemy slots {Cur.Enemies.High}, units {Cur.Units.High}");
            Check("dusk hitch", dusk.Count > 0 && dusk.Max() < 100f, $"worst dusk frame {(dusk.Count > 0 ? dusk.Max() : 0):0.0} ms (day worst {(day.Count > 0 ? day.Max() : 0):0.0} ms)");
        }
    }
}
