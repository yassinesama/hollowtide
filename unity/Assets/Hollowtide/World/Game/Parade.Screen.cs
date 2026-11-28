using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "screen" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_screen = Scene("screen", "maps/test-flat-arena", "small", "front", "-", p => p.ScreenScene());

        // The screen guard (13 Nov, Yassine: "at each resize it should check the resolution and fix it"). parade.sh opens this scene
        // with graphics, in a 960 x 540 window behind the others (never fullscreen: it would cover his screen). Checks: the first
        // frame drew at the size asked; then, guard on and told the display is only 800 x 450 (FrameCap.TestDisplay; macOS is
        // never asked for a size the display does not have), the 960 x 540 window is fixed to fit within 3 s with a fix logged;
        // then a window that fits is left alone.
        IEnumerator ScreenScene()
        {
            int askW = ArgInt("-screen-width"), askH = ArgInt("-screen-height");
            Check("first frame size", FrameCap.FirstW == askW && FrameCap.FirstH == askH && !FrameCap.FirstFull,
                $"first frame {FrameCap.FirstW} x {FrameCap.FirstH} fullscreen {FrameCap.FirstFull}, asked {askW} x {askH} window");
            const int tw = 800, th = 450;
            FrameCap.TestDisplay = new Vector2Int(tw, th);
            FrameCap.GuardInScripted = true;
            int fixesBefore = FrameCap.Fixes;
            yield return WaitFor(() => FrameCap.Fixes > fixesBefore && Screen.width <= tw && Screen.height <= th, 3f);
            Check("too big window fixed", Screen.width <= tw && Screen.height <= th && !Screen.fullScreen && FrameCap.Fixes > fixesBefore,
                $"window {askW} x {askH} on a stand-in display {tw} x {th}: now {Screen.width} x {Screen.height} fullscreen {Screen.fullScreen}, {FrameCap.Fixes - fixesBefore} fixes");
            int fixesAfter = FrameCap.Fixes;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null;
            Check("right size left alone", FrameCap.Fixes == fixesAfter, $"{FrameCap.Fixes - fixesAfter} more fixes on a window that fits");
            FrameCap.TestDisplay = null;
            // His way out of fullscreen (13 Nov night, "I usually can't get out of the full screen"): fullscreen, then a window that
            // must stay a window at its own size, then back. It covers the whole screen for a few seconds, so only with -fulltest
            // (parade.sh passes it when FULLTEST=1, when nobody is at the Mac). His remembered choice is put back after.
            if (System.Array.IndexOf(TestRun.Args, "-fulltest") >= 0)
            {
                bool hadPref = PlayerPrefs.HasKey(FrameCap.PrefWindowed); int pref = PlayerPrefs.GetInt(FrameCap.PrefWindowed, 0);
                int dispW = Screen.mainWindowDisplayInfo.width;
                Screen.fullScreen = true;
                for (float t = 0f; t < 4f; t += Time.unscaledDeltaTime) yield return null;
                Check("to fullscreen", Screen.fullScreen && Screen.width == dispW, $"now {Screen.width} x {Screen.height} fullscreen {Screen.fullScreen}, display width {dispW}");
                Screen.fullScreen = false;   // the Window button's own call
                for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) yield return null;
                bool stillWindow = !Screen.fullScreen;
                for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) yield return null;
                Check("window stays a window", stillWindow && !Screen.fullScreen && Screen.width <= FrameCap.WindowW && Screen.height <= FrameCap.WindowH && PlayerPrefs.GetInt(FrameCap.PrefWindowed, 0) == 1,
                    $"6 s after leaving: {Screen.width} x {Screen.height} fullscreen {Screen.fullScreen}, remembered as a window {PlayerPrefs.GetInt(FrameCap.PrefWindowed, 0) == 1}");
                Screen.fullScreen = true;
                for (float t = 0f; t < 4f; t += Time.unscaledDeltaTime) yield return null;
                Check("back to fullscreen", Screen.fullScreen && Screen.width == dispW, $"now {Screen.width} x {Screen.height} fullscreen {Screen.fullScreen}");
                Screen.fullScreen = false;   // leave as it came: a small window
                for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime) yield return null;
                if (hadPref) PlayerPrefs.SetInt(FrameCap.PrefWindowed, pref); else PlayerPrefs.DeleteKey(FrameCap.PrefWindowed);
                PlayerPrefs.Save();
            }
            FrameCap.GuardInScripted = false;
        }

        static int ArgInt(string name)
        {
            var args = TestRun.Args;
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name && int.TryParse(args[i + 1], out var v)) return v;
            return -1;
        }
    }
}
