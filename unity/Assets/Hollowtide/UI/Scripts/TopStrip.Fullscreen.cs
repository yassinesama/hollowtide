using UnityEngine;

namespace Hollowtide.UI
{
    // The Full button (1 Dec, his report on itch: "once in the game, I can't" full screen). On the web the page goes full screen
    // through the same call as the page's own button (TopStripFullscreen.jslib); Unity's Screen.fullScreen did nothing in itch's
    // frame. Everywhere else (the Mac game, the editor) Screen.fullScreen stays.
    public partial class TopStrip
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        static void ToggleFull() => HollowtidePageFullscreen();
        static bool IsFull => HollowtidePageIsFull() != 0;
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void HollowtidePageFullscreen();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int HollowtidePageIsFull();
#else
        static void ToggleFull() => Screen.fullScreen = !Screen.fullScreen;
        static bool IsFull => Screen.fullScreen;
#endif
    }
}
