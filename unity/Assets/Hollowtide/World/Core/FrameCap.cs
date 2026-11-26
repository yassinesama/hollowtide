using UnityEngine;

namespace Hollowtide.World
{
    // How fast the game draws (docs/PERFORMANCE.md). Without a cap the Mac app drew as fast as the
    // graphics card allowed and kept it at full load. The rule:
    // - Mac: vsync on (one frame per screen refresh) and a 60 frames a second target, only while in front (12 Nov);
    // - web: the browser paces the frames itself, the target is 60;
    // - 15 frames a second while the window is not in front or the game is paused;
    // - Cap (60 or 30) from the admin panel's "Frame cap" row, for playing on battery;
    // - Calm (26 Nov): 30 while no monster lives and his hands are still, and a smaller 3D picture on a Retina display (below).
    public sealed class FrameCap : MonoBehaviour
    {
        // The frames a second while playing: 60 by default, 30 to save battery.
        public static int Cap => Hollowtide.Bridge.SimRunner.FrameCapFps;
        // Set by the game: true while the clock is stopped (speed 0).
        public static System.Func<bool> Paused;
        // 19 Nov (design: the menu is a still picture and must cost near nothing): while the start menu is up, 10 frames a second, no
        // vsync, in every run (a test's timing does not matter behind a still picture).
        public static System.Func<bool> Menu;
        public const int MenuFps = 10, MenuActiveFps = 60;   // design: idle 10, but 60 while the mouse moves or a key is down, back after 1 s still
        static float menuStirredAt = -9f; static Vector3 menuMouse;
        public static void Stir() => menuStirredAt = Time.unscaledTime;   // a scripted hand on the menu (tests)
        public static int MenuFpsNow => Time.unscaledTime - menuStirredAt < 1f ? MenuActiveFps : MenuFps;
        public const int Idle = 15, Behind = 30;
        // 26 Nov (his words: why does the GPU pump so much; his perf log: 60 fps at the full 3456 x 2168, GPU 7.5 ms, nothing else big):
        // - Calm: a daytime stretch with no monster alive and his hands off the mouse and keys draws 30 a second; the moment a monster
        //   lives or he touches anything, 60 again (the cap he chose still wins when it is 30).
        // - RetinaScale: on a display 2500 or more pixels wide the 3D picture is drawn at this share of the screen's size and scaled up
        //   (the screens and their text stay sharp: they are drawn on top at full size). Off for a scripted run, whose pictures are proof.
        public static System.Func<bool> Calm;
        public const int CalmFps = 30, RetinaWidth = 2500;
        public const float RetinaScale = 0.75f;
        public const int HeldInterval = 600;   // paused and untouched: one picture a minute at 10 loops a second (a resize still redraws)
        public static bool HeldPicture;        // checks: the picture is being held
        public static bool PlayerPacing;
        static bool froze;       // a scene measuring the player's pacing (pausequiet) asks for it in a scripted run

        bool focused;
        int applied = -1, appliedSync = -1;
        // A scripted run (look checks, pictures, replays) is never paced by the screen: a window macOS does not show, behind
        // others or with the display asleep, never gets a refresh, and a vsync'd frame then waits forever (the start
        // freezes of 11 and 12 Nov; feel's hang sample: main thread and graphics worker both on Unity's frame semaphore).
        static readonly bool Scripted = IsScripted();
        // -switch uncapped=1 (12 Nov, measuring): a scripted run with no frame target at all, so perflog shows the real cost and
        // how far it is under 16.7 ms, not the 60 cap.
        static readonly bool Uncapped = HasArg("uncapped=1");
        // A tool run that is not scripted (mac_smoke's play run: -map with -logFile; the player's own launch never passes -logFile):
        // the screen guard leaves its asked window alone too (first release build, 13 Nov: the guard's boot fix tried to make it fullscreen).
        static readonly bool ToolRun = HasArg("-logFile");

        static bool IsScripted()
        {
            foreach (var a in System.Environment.GetCommandLineArgs())
                if (a == "-switch" || a == "-worldshot" || a == "-spawn" || a == "-replay" || a == "-clips" || a == "-uishots" || a == "-parade" || a == "-botrun" || a == "-statecheck" || a == "-savecheck" || a == "-resumecheck") return true;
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
            ApplyRenderScale();
            Apply();
            Guard("boot");
            if (Scripted) KeepPlayerKeys();
            // A tool run (scripted, or any launch with -logFile: the tools all pass one, the player's own never does) wakes the screen
            // and holds it on from inside the app (KeepAwake, 13 Nov): no caffeinate beside the game any more.
            if (Scripted || HasArg("-logFile")) KeepAwake.Hold(Scripted ? "scripted run" : "tool run");
            Debug.Log($"frame cap: {(Scripted ? (Uncapped ? "scripted run, never vsync, uncapped" : "scripted run, never vsync") : "vsync only while in front")}, focused {focused}");
        }

        // The render scale for a Retina display, once at start. A -switch renderscale=... given later still wins (RenderSwitches).
        void ApplyRenderScale()
        {
            if (Scripted || ToolRun || Application.platform == RuntimePlatform.WebGLPlayer) return;
            if (DisplayW < RetinaWidth) return;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = RetinaScale;
                Debug.Log($"frame cap: render scale {RetinaScale} on a {DisplayW} wide display");
            }
        }

        void OnApplicationFocus(bool on) { focused = on; Apply(); }

        void Update()
        {
            Apply();
            Guard("frame");
            // The size each frame really draws at, logged on the first frame and on every change (13 Nov, the screen check reads it:
            // unity/tools/screen_check.py). Unity's own "Metal RecreateSurface ... surface size" line is the window's pixels; the two
            // must match, or the frame is stretched into the window and goes soft.
            if (Screen.width != loggedW || Screen.height != loggedH || Screen.fullScreen != loggedFull)
            {
                if (loggedW < 0) { FirstW = Screen.width; FirstH = Screen.height; FirstFull = Screen.fullScreen; }
                Debug.Log($"screen: {(loggedW < 0 ? "first frame" : "now")} {Screen.width} x {Screen.height}, fullscreen {Screen.fullScreen}, display {DisplayW} x {DisplayH}, frame {Time.frameCount}");
                loggedW = Screen.width; loggedH = Screen.height; loggedFull = Screen.fullScreen;
                Hollowtide.Bridge.BuildStamp.Title(!Screen.fullScreen);   // the build in the title while windowed (13 Nov night)
            }
        }

        int loggedW = -1, loggedH = -1;
        bool loggedFull;
        // The first frame's size, for the parade's screen scene.
        public static int FirstW = -1, FirstH = -1;
        public static bool FirstFull;

        // A scripted run never leaves its small window in the player's preferences: the keys Unity keeps the window in are read at
        // start and written back on quit (the native size at boot covers it anyway, if Unity writes its own after this).
        static readonly string[] WindowKeys = { "Screenmanager Resolution Width", "Screenmanager Resolution Height", "Screenmanager Fullscreen mode", "Screenmanager Resolution Use Native", PrefWindowed };
        readonly int[] kept = new int[5];
        readonly bool[] had = new bool[5];
        void KeepPlayerKeys() { for (int i = 0; i < WindowKeys.Length; i++) { had[i] = PlayerPrefs.HasKey(WindowKeys[i]); kept[i] = PlayerPrefs.GetInt(WindowKeys[i], 0); } }
        void OnApplicationQuit()
        {
            if (!Scripted) return;
            for (int i = 0; i < WindowKeys.Length; i++) { if (had[i]) PlayerPrefs.SetInt(WindowKeys[i], kept[i]); else PlayerPrefs.DeleteKey(WindowKeys[i]); }
            PlayerPrefs.Save();
        }

        // The screen guard (13 Nov, Yassine: "something that makes sense and works all the time; at each resize it should check the
        // resolution and fix it"). Every frame the size the game draws at is compared with what macOS gives, and fixed on any
        // difference: a resize, a move to another display, coming back from another app, a size left in the preferences.
        // - Fullscreen: the display's width, and macOS's own fullscreen height. On a Mac with a camera notch a fullscreen window sits
        //   below the notch strip (Yassine's 16:54 log: display 3456 x 2234, fullscreen window 3456 x 2168, 66 pixels = the 33 point
        //   menu bar at 2x). Asking for the display's 2234 drew a 2234 high frame into the 2168 high window. So the height asked is
        //   the one macOS settled on last time at this width (learned after each fix), the display's only before it is known.
        // - A window: never bigger than the display's usable area (bigger is shrunk to fit, keeping its shape). Unity sizes the
        //   frame to the window itself when the player drags it, so a window is never stretched.
        // - A normal launch starts fullscreen whatever the preferences say (the "boot" fix); after that a window is the player's
        //   own choice (the menu's Window button) and is kept.
        // A scripted run keeps the size its command line asked for, unless the parade's screen scene turns the guard on.
        // Each fix is one log line ("screen: fix"); the parade and unity/tools/screen_check.py read them.
        public static bool GuardInScripted;
        public static int Fixes;
        // The parade's stand-in for a smaller display (width, usable height): the guard is tested by shrinking what it thinks it
        // has, never by asking macOS for a window bigger than the display (13 Nov, the WindowServer hangs: no odd sizes at all).
        public static Vector2Int? TestDisplay;
        // Quitting (13 Nov: WindowServer hung right after a quit while fullscreen at a forced size): from Application.quitting on
        // the guard asks for nothing, and nothing in the game touches the size or the mode on the way out.
        static bool quitting;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WatchQuit() { Application.quitting += () => quitting = true; }
        int settle, learnedW = -1, learnedH = -1;

#if UNITY_WEBGL && !UNITY_EDITOR
        // The web has no mainWindowDisplayInfo (it throws NotSupportedException every frame, 21 Nov web deploy): the page's display only.
        static int DisplayW => Display.main.systemWidth;
        static int DisplayH => Display.main.systemHeight;
        static int UsableH => DisplayH;
#else
        static int DisplayW { get { var d = Screen.mainWindowDisplayInfo; return d.width > 0 ? d.width : Display.main.systemWidth; } }
        static int DisplayH { get { var d = Screen.mainWindowDisplayInfo; return d.height > 0 ? d.height : Display.main.systemHeight; } }
        static int UsableH { get { var d = Screen.mainWindowDisplayInfo; return d.workArea.height > 0 ? d.workArea.height : DisplayH; } }
#endif

        // The player's own choice of mode (13 Nov night, Yassine: "I usually can't get out of the full screen"). Two faults, both from
        // today's guard: every launch was forced fullscreen ("boot"), so a window was never remembered; and while macOS animates out
        // of fullscreen (the Window button, Cmd+Ctrl+F, the green button) Unity still reports fullscreen for a few frames while the
        // size changes, and the guard "fixed" that size back to fullscreen. Now the guard follows his mode and only fixes the SIZE:
        // - a mode change it did not ask for is his choice: kept (PrefWindowed, so the next launch opens the same way); leaving
        //   fullscreen gives a 1600 x 1000 window (fitted to the display) centred, movable and resizable;
        // - nothing is fixed until the size and mode have held still for StableFrames frames (the animations, Mission Control,
        //   Cmd+Tab are left to finish);
        // - fullscreen: the display's width and macOS's fullscreen height; a window: never bigger than the usable area.
        public const string PrefWindowed = "hollowtide.windowed";
        public const int StableFrames = 30, WindowW = 1600, WindowH = 1000;
        static bool WantsWindow { get => PlayerPrefs.GetInt(PrefWindowed, 0) == 1; set { PlayerPrefs.SetInt(PrefWindowed, value ? 1 : 0); PlayerPrefs.Save(); } }
        int stable, lastW = -1, lastH = -1;
        bool lastFull, ourMode;   // ourMode: the last mode change was asked by the guard itself

        void Guard(string why)
        {
            if (quitting || ((Scripted || ToolRun) && !GuardInScripted) || Application.platform == RuntimePlatform.WebGLPlayer) return;
            int dw = DisplayW, dh = DisplayH;
            if (TestDisplay.HasValue) dw = TestDisplay.Value.x;
            if (dw <= 0 || dh <= 0) return;
            int w = Screen.width, h = Screen.height;
            bool full = Screen.fullScreen;
            int uh = TestDisplay.HasValue ? TestDisplay.Value.y : UsableH;
            if (why == "boot")
            {
                lastW = w; lastH = h; lastFull = full;
                // A normal launch opens the way he left it: fullscreen unless he chose a window.
                if (!Scripted && WantsWindow && full) { WindowFor(why, dw, uh, w, h, full); return; }
                if (!Scripted && !WantsWindow && !full) { Fix(why, dw, learnedH > 0 ? learnedH : dh, FullScreenMode.FullScreenWindow, w, h, full); ourMode = true; return; }
                return;
            }
            if (w != lastW || h != lastH || full != lastFull)
            {
                // His mode change (not the guard's): remember it; leaving fullscreen asks for a sensible window once it has settled.
                if (full != lastFull && settle == 0 && !ourMode)
                {
                    WantsWindow = !full;
                    Debug.Log($"screen: player chose {(full ? "fullscreen" : "a window")} ({lastW} x {lastH} -> {w} x {h})");
                    leftFull = !full;
                }
                if (full != lastFull) ourMode = false;
                lastW = w; lastH = h; lastFull = full; stable = 0;
                return;
            }
            if (settle > 0)
            {
                if (--settle == 0 && full && w == dw) { learnedW = dw; learnedH = h; }
                return;
            }
            if (++stable < StableFrames) return;   // a transition still running: wait
            if (learnedW != dw) learnedH = -1;   // another display (or its resolution changed): learn again
            if (full)
            {
                int wantH = learnedH > 0 ? learnedH : dh;
                if (w != dw || h > dh || (learnedH > 0 && h != learnedH)) Fix(why, dw, wantH, FullScreenMode.FullScreenWindow, w, h, full);
                else if (learnedH < 0) { learnedW = dw; learnedH = h; }   // fullscreen at the display's width, macOS's height: right
                return;
            }
            // A window: just out of fullscreen (his choice), a sensible size centred; else only shrunk when bigger than the display.
            if (leftFull) { leftFull = false; WindowFor(why, dw, uh, w, h, full); return; }
            if (w > dw || h > uh)
            {
                float k = Mathf.Min((float)dw / w, (float)uh / h);
                Fix(why, Mathf.Max(320, (int)(w * k)), Mathf.Max(180, (int)(h * k)), FullScreenMode.Windowed, w, h, full);
            }
        }
        bool leftFull;

        // His window: 1600 x 1000 (shrunk to fit a smaller display, its shape kept), centred on the display.
        void WindowFor(string why, int dw, int uh, int w, int h, bool full)
        {
            float k = Mathf.Min(1f, Mathf.Min(dw * 0.9f / WindowW, uh * 0.9f / WindowH));
            int ww = Mathf.Max(320, (int)(WindowW * k)), wh = Mathf.Max(180, (int)(WindowH * k));
            Fix(why, ww, wh, FullScreenMode.Windowed, w, h, full);
            ourMode = full;
            try { Screen.MoveMainWindowTo(Screen.mainWindowDisplayInfo, new Vector2Int((dw - ww) / 2, (uh - wh) / 2)); } catch (System.Exception) { }
        }

        void Fix(string why, int w, int h, FullScreenMode mode, int wasW, int wasH, bool wasFull)
        {
            Screen.SetResolution(w, h, mode);
            settle = 10;
            Fixes++;
            Debug.Log($"screen: fix ({why}) {wasW} x {wasH} fullscreen {wasFull} -> {w} x {h} {mode}, display {DisplayW} x {DisplayH}, usable height {UsableH}");
        }

        void Apply()
        {
            // Paused: 15. Behind other windows: 30 (design, 12 Nov). A scripted run always 60, focused or not, so its pictures
            // and clips keep their timing.
            bool paused = Paused != null && Paused();
            if (Menu != null && Menu())
            {
                var mp = Input.mousePosition;
                if ((mp - menuMouse).sqrMagnitude > 0.5f || Input.anyKey || Input.mouseScrollDelta.sqrMagnitude > 0f) menuStirredAt = Time.unscaledTime;
                menuMouse = mp;
                if (UnityEngine.Rendering.OnDemandRendering.renderFrameInterval != 1) UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 1;   // the menu draws as before
                int menuWant = MenuFpsNow;
                if (applied == menuWant && appliedSync == 0) return;
                applied = menuWant; appliedSync = 0;
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = menuWant;
                return;
            }
            // 19 Nov (Yassine: "When I pause the game, why is it still pumping GPU and all?"): paused, the menu's rule: 10 a second
            // while the mouse and keys are still, full rate while he moves, hovers, places or drags, 10 again one second after; and
            // time stands still for the world's own motion (grass, water, particles, bobbing) so a still frame is cheap. Behind other
            // windows (he talks to design): 10, sound as it is. A scripted run keeps its own pace and its clock.
            bool live = !Scripted || PlayerPacing;
            if (live)
            {
                var mp = Input.mousePosition;
                if (focused && ((mp - menuMouse).sqrMagnitude > 0.5f || Input.anyKey || Input.mouseScrollDelta.sqrMagnitude > 0f)) menuStirredAt = Time.unscaledTime;
                menuMouse = mp;
                float scale = paused ? 0f : 1f;
                if (Time.timeScale != scale && (Time.timeScale == 0f || Time.timeScale == 1f)) { Time.timeScale = scale; froze = scale == 0f; }
            }
            else if (froze) { Time.timeScale = 1f; froze = false; }   // 16:58 pausequiet: the clock stayed stopped once the scene let go
            bool idle = live && (paused || !focused);
            bool stirred = Time.unscaledTime - menuStirredAt < 1f;
            // design, sharper: "just stop moving where we were, like a debug mode": paused and untouched, NO new picture at all; the
            // last one stays on screen (Unity's on demand rendering: the frame loop runs 10 a second to read the mouse and keys, the
            // picture is drawn again only when he does something, and for one second after).
            int interval = live && paused && !stirred ? HeldInterval : 1;
            if (UnityEngine.Rendering.OnDemandRendering.renderFrameInterval != interval) UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = interval;
            HeldPicture = interval > 1;
            int play = Mathf.Clamp(Cap, 15, 120);
            if (play > CalmFps && live && focused && !paused && !stirred && Calm != null && Calm()) play = CalmFps;
            int want = !live ? (Uncapped ? -1 : 60) : !focused ? MenuFps : paused ? (stirred ? Mathf.Clamp(Cap, 15, 120) : MenuFps) : play;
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
