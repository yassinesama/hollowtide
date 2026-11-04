using UnityEngine;

namespace Hollowtide.World
{
    // How fast the game draws (docs/PERFORMANCE.md). Without a cap the Mac app drew as fast as the
    // graphics card allowed and kept it at full load. The rule:
    // - Mac: vsync on (one frame per screen refresh) and a 60 frames a second target;
    // - web: the browser paces the frames itself, the target is 60;
    // - 15 frames a second while the window is not in front or the game is paused;
    // - Cap (60 or 30) from the admin panel's "Frame cap" row, for playing on battery.
    public sealed class FrameCap : MonoBehaviour
    {
        // The frames a second while playing: 60 by default, 30 to save battery.
        public static int Cap => Hollowtide.Bridge.UiGameBridge.FrameCapFps;
        // Set by the game: true while the clock is stopped (speed 0).
        public static System.Func<bool> Paused;
        public const int Idle = 15;

        bool focused = true;
        int applied = -1;

        void Awake()
        {
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            // On the web vsync is the browser's; elsewhere one frame per refresh.
            if (!web) QualitySettings.vSyncCount = 1;
            Apply();
        }

        void OnApplicationFocus(bool on) { focused = on; Apply(); }

        void Update() => Apply();

        void Apply()
        {
            bool idle = !focused || (Paused != null && Paused());
            int want = idle ? Idle : Mathf.Clamp(Cap, 15, 120);
            if (want == applied) return;
            applied = want;
            // A target under the refresh rate only holds with vsync off (vsync would round it up).
            if (Application.platform != RuntimePlatform.WebGLPlayer) QualitySettings.vSyncCount = want >= 60 ? 1 : 0;
            Application.targetFrameRate = want;
        }
    }
}
