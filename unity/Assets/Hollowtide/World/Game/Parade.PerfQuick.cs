using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "perfquick" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_perfquick = Scene("perfquick", "maps/valley", "proof", "front", "300", p => p.PerfQuickScene());

        // perfquick -savefile <his save .txt> [-window 20] (15 Nov, design: perfresume in under 2 minutes): his save at speed 1 as he plays it,
        // three tagged windows: day on the base at his distance, night with the camera on the thickest crowd, morning back on the base.
        IEnumerator PerfQuickScene()
        {
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "no camera rig"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            float window = Arg("-window", 20);
            var lines = new List<string>();
            var hearth = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            void Speed1() { ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1); }
            Speed1();
            if (Cur.Phase != 0)
            {
                ui.Send(new DebugSetPhase { phase = "Day" }, r => Debug.Log("day: " + (r.ok ? "ok" : r.reason)));
                yield return WaitFor(() => Cur.Phase == 0, 10f);
            }
            rig.Jump(hearth, 46f);
            yield return Measure("day", 2f, window, lines);
            yield return NightCrowd(60, 45f);
            var best = ThickestCrowd(hearth, out int alive, out int most);
            Check("a night crowd to measure", alive > 0, $"{alive} enemies alive, {most + 1} in the thickest spot");
            rig.Jump(best, 46f);
            Speed1();
            yield return Measure("night", 2f, window, lines);
            ui.Send(new DebugSetPhase { phase = "Day" }, r => Debug.Log("morning: " + (r.ok ? "ok" : r.reason)));
            yield return WaitFor(() => Cur.Phase == 0, 10f);
            rig.Jump(hearth, 46f);
            yield return Measure("morning", 2f, window, lines);
            Debug.Log($"parade {scene}: the table\n" + string.Join("\n", lines));
            Check("windows measured", lines.Count == 3 && lines.TrueForAll(x => !x.EndsWith("no sample")), $"{lines.Count} windows of {window} s");
        }
    }
}
