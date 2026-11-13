using UnityEngine;

namespace Hollowtide.World
{
    // How fast the game draws (docs/PERFORMANCE.md). Without a cap the Mac app drew as fast as the
    // graphics card allowed and kept it at full load. The rule:
    // - Mac: vsync on (one frame per screen refresh) and a 60 frames a second target, only while in front (12 Nov);
    // - web: the browser paces the frames itself, the target is 60;
    // - 15 frames a second while the window is not in front or the game is paused;
    // - Cap (60 or 30) from the admin panel's "Frame cap" row, for playing on battery.
    public sealed class FrameCap : MonoBehaviour
    {
        // The frames a second while playing: 60 by default, 30 to save battery.
        public static int Cap => Hollowtide.Bridge.SimRunner.FrameCapFps;
        // Set by the game: true while the clock is stopped (speed 0).
        public static System.Func<bool> Paused;
        public const int Idle = 15, Behind = 30;

        bool focused;
        int applied = -1, appliedSync = -1;
        // A scripted run (look checks, pictures, replays) is never paced by the screen: a window macOS does not show, behind
        // others or with the display asleep, never gets a refresh, and a vsync'd frame then waits forever (the start
        // freezes of 11 and 12 Nov; feel's hang sample: main thread and graphics worker both on Unity's frame semaphore).
        static readonly bool Scripted = IsScripted();
        // -switch uncapped=1 (12 Nov, measuring): a scripted run with no frame target at all, so perflog shows the real cost and
        // how far it is under 16.7 ms, not the 60 cap.
        static readonly bool Uncapped = HasArg("uncapped=1");

        static bool IsScripted()
        {
            foreach (var a in System.Environment.GetCommandLineArgs())
                if (a == "-switch" || a == "-worldshot" || a == "-spawn" || a == "-replay" || a == "-clips" || a == "-uishots" || a == "-parade" || a == "-botrun" || a == "-statecheck") return true;
            return false;
        }

        static bool HasArg(string s)
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == s) return true;
            return false;
        }

        void Awake()
        {
            // Started from what macOS says now: a window opened behind others was never focused, so it never got
            // OnApplicationFocus(false) and kept vsync on for a window nobody could see (12 Nov).
            focused = Application.isFocused;
            Apply();
            NativeSize("boot");
            if (Scripted) KeepPlayerKeys();
            Debug.Log($"frame cap: {(Scripted ? (Uncapped ? "scripted run, never vsync, uncapped" : "scripted run, never vsync") : "vsync only while in front")}, focused {focused}");
        }

        void OnApplicationFocus(bool on) { focused = on; Apply(); }

        void Update()
        {
            Apply();
            // Fullscreen entered (the green button, the menu's Full) at a smaller render size: back to the display's own size.
            if (!Scripted && Screen.fullScreen != wasFull) { wasFull = Screen.fullScreen; if (wasFull) NativeSize("fullscreen"); }
        }

        bool wasFull;

        // A scripted run never leaves its small window in the player's preferences: the keys Unity keeps the window in are read at
        // start and written back on quit (the native size at boot covers it anyway, if Unity writes its own after this).
        static readonly string[] WindowKeys = { "Screenmanager Resolution Width", "Screenmanager Resolution Height", "Screenmanager Fullscreen mode", "Screenmanager Resolution Use Native" };
        readonly int[] kept = new int[4];
        readonly bool[] had = new bool[4];
        void KeepPlayerKeys() { for (int i = 0; i < WindowKeys.Length; i++) { had[i] = PlayerPrefs.HasKey(WindowKeys[i]); kept[i] = PlayerPrefs.GetInt(WindowKeys[i], 0); } }
        void OnApplicationQuit()
        {
            if (!Scripted) return;
            for (int i = 0; i < WindowKeys.Length; i++) { if (had[i]) PlayerPrefs.SetInt(WindowKeys[i], kept[i]); else PlayerPrefs.DeleteKey(WindowKeys[i]); }
            PlayerPrefs.Save();
        }

        // The player's own launch renders at the display's real pixel size (12 Nov, Yassine: "all the screen is pixelised like it kept
        // the render from small"): our scripted runs open small windows, Unity keeps the last size in the app's preferences
        // (com.hollowtide.game, "Screenmanager Resolution Width"), and his next launch started at 640 x 360 stretched to his screen.
        // A normal launch now always starts fullscreen at the display's native size, and entering fullscreen again does the same;
        // a scripted run keeps the size it asked for. The log line is what the parade reads.
        void NativeSize(string why)
        {
            if (Scripted || Application.platform == RuntimePlatform.WebGLPlayer) return;
            int w = Display.main.systemWidth, h = Display.main.systemHeight;
            if (w <= 0 || h <= 0) { var r = Screen.currentResolution; w = r.width; h = r.height; }
            if (Screen.width != w || Screen.height != h || !Screen.fullScreen) Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            wasFull = true;
            Debug.Log($"screen: {why}, native {w} x {h} (was {Screen.width} x {Screen.height})");
        }

        void Apply()
        {
            // Paused: 15. Behind other windows: 30 (design, 12 Nov). A scripted run always 60, focused or not, so its pictures
            // and clips keep their timing.
            bool paused = Paused != null && Paused();
            bool idle = !Scripted && (paused || !focused);
            int want = Scripted ? (Uncapped ? -1 : 60) : paused ? Idle : !focused ? Behind : Mathf.Clamp(Cap, 15, 120);
            // Vsync only while he plays in front at 60 or more (no tearing in his fullscreen play). Behind, paused, at the
            // 30 battery cap or in a scripted run the frame rate target paces it instead (PERFORMANCE.md section 10).
            int sync = Application.platform == RuntimePlatform.WebGLPlayer ? -1 : (!Scripted && focused && !idle && want >= 60 ? 1 : 0);
            if (want == applied && sync == appliedSync) return;
            applied = want; appliedSync = sync;
            if (sync >= 0) QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = want;
        }
    }
}
