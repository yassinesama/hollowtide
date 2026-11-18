using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // The one place the bar, the card keys and the number keys read a key press (17 Nov evening). A test scene presses a key
    // for one frame with Press, so a muted run goes through the same path as a real key without taking the window's focus.
    public static class UiKeys
    {
        static readonly Dictionary<KeyCode, int> pressed = new Dictionary<KeyCode, int>();

        // The key counts as pressed this frame only (Time.frameCount), so nothing needs clearing.
        public static void Press(KeyCode c) => pressed[c] = Time.frameCount;

        public static bool Down(KeyCode c) => Input.GetKeyDown(c) || (pressed.TryGetValue(c, out int f) && f == Time.frameCount);
    }
}
