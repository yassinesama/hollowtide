using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "menuquiet" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_menuquiet = Scene("menuquiet", "maps/test-flat-arena", "proof", "-", "-", p => p.MenuQuietScene());

        // menuquiet (19 Nov, Yassine: "The menu shouldn't load shit, it should just be an image"; the 12:04 freeze): a running game left by
        // Back to menu. While the menu is up the world must skip every draw step, its camera off, and the frames cost almost nothing.
        IEnumerator MenuQuietScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Spawn("runner", Cur.HearthX, Cur.HearthY - 20f, 30, 1f);
            yield return new WaitForSeconds(3f);
            // 12:29 run: test runs are capped at 30 fps, so frame time read 33 ms everywhere; the process's own CPU time over a span is the cost.
            var proc = System.Diagnostics.Process.GetCurrentProcess();
            double Cpu() { proc.Refresh(); return proc.TotalProcessorTime.TotalMilliseconds; }
            float playMs = 0f; double c0 = Cpu(); float w0 = Time.realtimeSinceStartup;
            for (int f = 0; f < 60; f++) { yield return null; playMs = Mathf.Max(playMs, Time.unscaledDeltaTime * 1000f); }
            float playCpu = (float)((Cpu() - c0) / ((Time.realtimeSinceStartup - w0) * 1000.0));
            bool left = false;
            ui.SaveAndLeave(() => left = true);
            yield return WaitFor(() => left, 5f);
            yield return null; yield return null;
            int m0 = WorldGame.MenuFrames; float worst = 0f, sum = 0f; int n = 0; int sleeps0 = SimRunner.SleepsPaused;
            double c1 = Cpu(); float w1 = Time.realtimeSinceStartup;
            for (int f = 0; f < 120; f++) { yield return null; float ms = Time.unscaledDeltaTime * 1000f; worst = Mathf.Max(worst, ms); sum += ms; n++; }
            float menuCpu = (float)((Cpu() - c1) / ((Time.realtimeSinceStartup - w1) * 1000.0));
            int sleeps = SimRunner.SleepsPaused - sleeps0;
            // The same menu while his mouse moves (60 frames a second for a second after each move): the hand on the buttons.
            double c2 = Cpu(); float w2 = Time.realtimeSinceStartup; var hudM = Object.FindFirstObjectByType<HollowtideUI>(); int mf = 0;
            while (Time.realtimeSinceStartup - w2 < 4f) { if (hudM != null) hudM.ScriptedInput = new UiInput { mouse = new Vector2(200f + 40f * Mathf.Sin(mf * 0.2f), 200f) }; FrameCap.Stir(); mf++; yield return null; }
            if (hudM != null) hudM.ScriptedInput = null;
            float movingCpu = (float)((Cpu() - c2) / ((Time.realtimeSinceStartup - w2) * 1000.0));
            Debug.Log($"parade {scene}: menu CPU idle {menuCpu * 100f:0}% of a core at {FrameCap.MenuFps} fps, with the mouse moving {movingCpu * 100f:0}% ({mf} frames in 4 s), playing {playCpu * 100f:0}%");
            var cam = Camera.main;
            bool camOff = Object.FindObjectsByType<CameraRig>(FindObjectsSortMode.None).All(r => r.Cam == null || !r.Cam.enabled);
            Debug.Log($"parade {scene}: playing worst {playMs:0.0} ms; menu {n} frames, average {sum / n:0.0} ms, worst {worst:0.0} ms, world skipped {WorldGame.MenuFrames - m0} of them, world camera off {camOff}");
            // 19 Nov (his pick, sound a9ffb18c): behind the menu only music.menu (Willow and the Light), no world loop.
            var heard = new List<string>(SoundPlayer.Audible);
            Check("behind the menu only the menu music plays", heard.Contains("music.menu") && heard.Count == 1, "loops heard: " + (heard.Count == 0 ? "none" : string.Join(", ", heard)));
            Check("behind the menu the world draws nothing and its camera is off", left && WorldGame.MenuFrames - m0 >= n - 2 && camOff, $"left {left}, skipped {WorldGame.MenuFrames - m0} of {n} frames, camera off {camOff}");
            Check("the menu frames cost almost nothing", n > 0 && menuCpu < playCpu * 0.5f, $"process CPU {menuCpu * 100f:0}% of one core behind the menu against {playCpu * 100f:0}% playing; frames {sum / n:0.0} ms average (capped at 30 fps), worst {worst:0.0}; the sim thread slept paused {sleeps} times");
            bool started = false;
            ui.StartGame("map:test-flat-arena", () => started = true);
            yield return WaitFor(() => started && WorldGame.Current != null && Cur != null && Cur.Tick > 5, 15f);
            int m1 = WorldGame.MenuFrames; for (int f = 0; f < 30; f++) yield return null;
            Check("a game picked from the menu draws its world again", started && WorldGame.MenuFrames == m1, $"started {started}, menu frames since {WorldGame.MenuFrames - m1}");
        }
    }
}
