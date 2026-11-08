using System;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // One rule for sound: a run that is not Yassine's own play is silent from before the first clip.
    // Muted when the app was started with -mute, or by any flag only a check uses (a hidden launch, a
    // scripted shot, a look check), or with UI_SHOTS_DIR set (the UI test app's shots), or a web
    // address carrying mute=1 or playtest=. A plain launch, make play, and map choices keep sound.
    public static class TestRun
    {
        static readonly string[] Flags = { "-mute", "-batchmode", "-nographics", "-uishot", "-worldshot", "-opening", "-spawn", "-swarmshots", "-feelshots", "-feelboss", "-feelkind", "-feelrise", "-switch" };

        public static bool Muted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            Muted = Decide();
            if (Muted) { AudioListener.volume = 0f; Debug.Log("test run: muted"); }
        }

        static bool Decide()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (Array.IndexOf(Flags, a) >= 0) return true;
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("UI_SHOTS_DIR"))) return true;
            string url = Application.absoluteURL ?? "";
            return url.Contains("mute=1") || url.Contains("playtest=");
        }
    }
}
