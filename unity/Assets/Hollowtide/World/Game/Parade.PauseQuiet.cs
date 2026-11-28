using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "pausequiet" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_pausequiet = Scene("pausequiet", "maps/test-flat-arena", "-", "-", "-", p => p.PauseQuietScene());

        // pausequiet (19 Nov, Yassine: "When I pause the game, why is it still pumping GPU and all?"; "just stop moving where we were,
        // like a debug mode"): the player's pacing in this scripted run (FrameCap.PlayerPacing). 10 s each: playing; paused with his mouse
        // moving; paused and untouched. Per phase the process CPU, the pictures drawn and the wall clock (the machine recorder's gpu busy
        // lines every 5 s are matched to these times). Paused and untouched must draw no new picture and the world clock must stand.
        IEnumerator PauseQuietScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Spawn("runner", Cur.HearthX, Cur.HearthY - 20f, 30, 1f);
            yield return new WaitForSeconds(3f);
            FrameCap.PlayerPacing = true;
            // 16:58 run: the pipeline's end-of-rendering event never fired here (0 pictures in every phase); Unity's own count instead.
            int Drawn() => Time.renderedFrameCount;
            var proc = System.Diagnostics.Process.GetCurrentProcess();
            double Cpu() { proc.Refresh(); return proc.TotalProcessorTime.TotalMilliseconds; }
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var res = new List<string>(); float stillCpu = 0f; int stillDrawn = 0; float timeMoved = 0f;
            for (int phase = 0; phase < 3; phase++)
            {
                if (phase == 1) { runner.SetSpeed(0); yield return new WaitForSecondsRealtime(1.5f); }
                int d0 = Drawn(); double c0 = Cpu(); float w0 = Time.realtimeSinceStartup; int mf = 0; float t0 = Time.time;
                string at = System.DateTime.Now.ToString("HH:mm:ss");
                while (Time.realtimeSinceStartup - w0 < 10f)
                {
                    if (phase == 1) { if (hud != null) hud.ScriptedInput = new UiInput { mouse = new Vector2(300f + 60f * Mathf.Sin(mf * 0.2f), 300f) }; FrameCap.Stir(); mf++; }
                    yield return null;
                }
                if (hud != null) hud.ScriptedInput = null;
                float secs = Time.realtimeSinceStartup - w0;
                float cpu = (float)((Cpu() - c0) / (secs * 1000.0));
                int pics = Drawn() - d0;
                string name = phase == 0 ? "playing" : phase == 1 ? "paused, mouse moving" : "paused, untouched";
                res.Add($"{name}: CPU {cpu * 100f:0}% of a core, {pics / secs:0.0} pictures a second (from {at}, 10 s)");
                if (phase == 1) yield return new WaitForSecondsRealtime(1.5f);   // the second after his last move, then still
                if (phase == 2) { stillCpu = cpu; stillDrawn = pics; timeMoved = Time.time - t0; }
            }
            bool held = FrameCap.HeldPicture; float scale = Time.timeScale;
            Debug.Log($"parade {scene}: world frames skipped while held {WorldGame.HeldFrames}");
            runner.SetSpeed(1); FrameCap.PlayerPacing = false;
            yield return null;
            Debug.Log($"parade {scene}: " + string.Join("; ", res));
            // 20 Nov (his word through design: "fine if the GPU is near 0"): no new picture is what he asked for; the CPU share is
            // logged, not judged (it sat near 19% of a core reading the mouse 10 times a second, which he accepts).
            Check("paused and untouched: no new picture, the world clock stands",
                  stillDrawn <= 2 && timeMoved == 0f && held && scale == 0f,
                  $"{stillDrawn} pictures in 10 s, world clock moved {timeMoved:0.00} s, picture held {held}, time scale {scale}, CPU {stillCpu * 100f:0}%; " + string.Join("; ", res));
            Check("unpaused, the world clock runs again", Time.timeScale == 1f, $"time scale {Time.timeScale}");
        }
    }
}
