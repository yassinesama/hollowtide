using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "perfswitches" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_perfswitches = Scene("perfswitches", "maps/valley", "proof", "front", "300", p => p.PerfSwitchesScene());

        // perfswitches -savefile <his save .txt> [-window 8] (15 Nov, Yassine: "I can't accept tests that take 30 min"; design: every render switch
        // in one launch, under 3 minutes): his save loaded, the game stopped (speed 0, so every window draws the same scene), the camera
        // fixed on the base at his distance, each switch on its own for one window: baseline, ssao off, msaa off, render scale 0.75, the
        // opaque and depth copies off; then night with a crowd, the camera on its thickest part, the same five and enemy shadows off.
        // One tagged sample per window in the perf file ("day msaa off"), and a line each here.
        IEnumerator PerfSwitchesScene()
        {
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("camera", false, "no camera rig"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            float window = Arg("-window", 8), settle = 3f;   // a flip can hitch for half a second (a new render target, a shader first seen)
            var lines = new List<string>();
            var settings = new List<(string name, string[] set)>
            {
                ("baseline", new string[0]), ("ssao off", new[] { "ssao=0" }), ("msaa off", new[] { "msaa=1" }),
                ("renderscale 0.75", new[] { "renderscale=0.75" }), ("opaque and depth off", new[] { "opaque=0", "depth=0" }),
            };
            IEnumerator Round(string view, bool shadows)
            {
                var all = new List<(string name, string[] set)>(settings);
                if (shadows) all.Add(("enemy shadows off", new[] { "enemyshadows=0" }));
                foreach (var (name, set) in all)
                {
                    RenderSwitches.Reset();
                    foreach (var kv in set) { int eq = kv.IndexOf('='); RenderSwitches.Set(kv.Substring(0, eq), kv.Substring(eq + 1)); }
                    yield return Measure(view + " " + name, settle, window, lines, still: true);
                }
                RenderSwitches.Reset();
            }
            // Uncapped (15 Nov, design: under the 16.7 ms cap the gpu number measured the wait, not the work): no vsync, no frame rate
            // target, so the frame time itself is the cost of a setting. Put back at the end.
            int vsync = QualitySettings.vSyncCount, fps = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            // Day for real: a command lands on the next tick, so the game runs until the phase is day (his save is at night), then stops.
            if (Cur.Phase != 0)
            {
                ui.Send(new DebugSetPhase { phase = "Day" }, r => Debug.Log("day: " + (r.ok ? "ok" : r.reason)));
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                yield return WaitFor(() => Cur.Phase == 0, 10f);
            }
            Pause();
            Check("day to measure", Cur.Phase == 0, $"phase {Cur.Phase}");
            var hearth = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            rig.Jump(hearth, 46f);
            yield return new WaitForSecondsRealtime(3f);   // the camera there and everything in view drawn once
            yield return Round("day", false);
            yield return NightCrowd(60, 45f);
            var best = ThickestCrowd(hearth, out int alive, out int most);
            Check("a night crowd to measure", alive > 0, $"{alive} enemies alive, {most + 1} in the thickest spot");
            rig.Jump(best, 46f);
            yield return new WaitForSecondsRealtime(3f);
            yield return Round("night", true);
            QualitySettings.vSyncCount = vsync; Application.targetFrameRate = fps;
            Debug.Log($"parade {scene}: the table\n" + string.Join("\n", lines));
            Check("windows measured", lines.Count == 11 && lines.TrueForAll(x => !x.EndsWith("no sample")), $"{lines.Count} windows of {window} s");
        }
    }
}
