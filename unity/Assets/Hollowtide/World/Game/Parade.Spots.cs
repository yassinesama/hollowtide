using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "spots" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_spots = Scene("spots", "maps/abbey", "-", "-", "-", p => p.SpotsScene());  // PARADE_MAP picks another map

        // ---------- places of a map pictured from four sides (22 Nov, map's cards grey-floor and level1-slope) ----------
        // -spots "name@x,y,distance;name@x,y,distance" (parade.sh passes PARADE_SPOTS; the map is maps/abbey unless PARADE_MAP says
        // another): by day, no waves, the fog lifted and no monster left, each place is taken with PhotoAround into Logs/spots, files
        // <name>-north.png and so on. A map change gets its pictures without a new scene.
        IEnumerator SpotsScene()
        {
            var args = TestRun.Args;
            int ai = System.Array.IndexOf(args, "-spots");
            string spec = ai >= 0 && ai + 1 < args.Length ? args[ai + 1] : "";
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null && !UiGameBridge.WorldLoading, 60f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugKillAllEnemies(), "clear");
            yield return new WaitForSecondsRealtime(2f);
            string dir = ShotDir("spots");
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            int asked = 0;
            var names = new List<string>();
            foreach (var one in spec.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = one.Split('@'); if (parts.Length != 2) { Check("spot " + one, false, "not name@x,y,distance"); continue; }
                var n = parts[1].Split(',');
                if (n.Length < 2 || !float.TryParse(n[0], System.Globalization.NumberStyles.Float, inv, out float x) || !float.TryParse(n[1], System.Globalization.NumberStyles.Float, inv, out float y))
                { Check("spot " + parts[0], false, "not name@x,y,distance"); continue; }
                float dist = n.Length > 2 && float.TryParse(n[2], System.Globalization.NumberStyles.Float, inv, out float dd) ? dd : 14f;
                asked++; names.Add(parts[0]);
                Debug.Log($"parade spots {parts[0]}: ({x:0.0}, {y:0.0}), ground {Ground.At(x, y):0.00} m, camera {dist:0} m away");
                yield return PhotoAround(dir, parts[0], WorldKit.ToWorld(x, y, 0.5f), dist);
            }
            Check("spots asked", asked > 0, $"{asked} places from \"{spec}\"");
            yield return WaitFor(() => System.IO.Directory.GetFiles(dir, "*.png").Length >= asked * 4, 5f);
            int got = System.IO.Directory.GetFiles(dir, "*.png").Length;
            Check("pictures", got >= asked * 4, $"{got} pictures for {asked} places in {dir}");
        }
    }
}
