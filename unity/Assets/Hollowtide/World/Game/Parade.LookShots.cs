using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "lookshots" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_lookshots = Scene("lookshots", "maps/valley", "proof", "front", "300", p => p.LookShotsScene());

        // lookshots -savefile <his save .txt> [-shotdir dir] (15 Nov, design: pictures of the look panel before he gets it): his save, the camera
        // on the base at 30 m (inside the shadow reach), the F4 panel open, then pictures with three switches off and with five views alone,
        // each with its frame time and draw calls; then everything back and checked back, and his F4 choice put back as it was.
        IEnumerator LookShotsScene()
        {
            var args = TestRun.Args;
            int sd = System.Array.IndexOf(args, "-shotdir");
            string dir = sd >= 0 && sd + 1 < args.Length ? args[sd + 1] : System.IO.Path.Combine(Application.dataPath, "../../Logs/lookshots");
            System.IO.Directory.CreateDirectory(dir);
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            Check("look panel hooked", LookHooks.Switches != null && LookHooks.Views != null, LookHooks.Switches == null ? "the hooks are empty" : $"{LookHooks.Switches().Count} switches, {LookHooks.Views().Count} views");
            if (rig == null || hud == null || LookHooks.Switches == null) yield break;
            CameraRig.NoInput = true; rig.Locked = false;
            Pause();
            rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 30f);
            bool panelWas = hud.Perf.On;
            hud.Perf.Set(true);
            int taken = 0;
            IEnumerator Shot(string name)
            {
                for (int f = 0; f < 60; f++) yield return null;   // the change drawn, the panel and the last second's frame time caught up
                string path = System.IO.Path.Combine(dir, name + ".png");
                Photo(path);
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                taken++;
                Debug.Log($"parade {scene}: picture {path}, {LookHooks.FrameMs():0.0} ms a picture, {LookHooks.DrawCalls()} draw calls, showing {LookHooks.Showing()}");
            }
            yield return Shot("1-game-panel-open");
            LookHooks.Set("frame_cap", false);
            yield return Shot("2-no-frame-cap");
            foreach (var id in new[] { "outlines", "shadows", "full_size" }) LookHooks.Set(id, false);
            yield return Shot("3-outlines-shadows-full-size-off");
            foreach (var id in new[] { "outlines", "shadows", "full_size" }) LookHooks.Set(id, true);
            LookHooks.Choose("shadow_reach", "70");
            yield return Shot("4-shadow-reach-70");
            LookHooks.Choose("shadow_reach", "30");
            foreach (var v in new[] { "depth", "outline", "sun_view", "shadows_fall", "colour", "corner_shading" })
            {
                LookHooks.Show(v);
                yield return Shot("view-" + v);
            }
            LookHooks.Show("normal");
            LookHooks.Set("frame_cap", true);
            yield return Shot("9-game-again");
            var off = LookHooks.Switches().FindAll(x => !x.on).ConvertAll(x => x.id);
            Check("everything back on", off.Count == 0 && LookHooks.Showing() == "normal" && LookHooks.Choices()[0].current == "30", off.Count == 0 ? $"showing {LookHooks.Showing()}, reach {LookHooks.Choices()[0].current}" : "still off: " + string.Join(", ", off));
            hud.Perf.Set(panelWas);
            Check("pictures taken", taken == 11, $"{taken} in {dir}");
        }
    }
}
