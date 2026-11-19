using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // The one place the bar, the card keys and the number keys read a key press (17 Nov evening). A test scene presses a key
    // for one frame with Press, so a muted run goes through the same path as a real key without taking the window's focus.
    public static class UiKeys
    {
        // A press holds until the first frame that reads it, then counts for that whole frame only (18 Nov evening: a test's
        // coroutine runs after the UI's Update, so a press kept to its own frame was never seen and R on a box sent nothing).
        static readonly Dictionary<KeyCode, (int at, int readAt)> pressed = new Dictionary<KeyCode, (int, int)>();

        public static void Press(KeyCode c) => pressed[c] = (Time.frameCount, -1);

        public static bool Down(KeyCode c)
        {
            if (Input.GetKeyDown(c)) return true;
            if (!pressed.TryGetValue(c, out var p)) return false;
            int now = Time.frameCount;
            if (p.readAt < 0 && now <= p.at + 2) { pressed[c] = (p.at, now); return true; }   // the first frame that asks
            if (p.readAt == now) return true;                                               // every reader of that frame
            if (now > p.at + 2) pressed.Remove(c);
            return false;
        }
    }
}
