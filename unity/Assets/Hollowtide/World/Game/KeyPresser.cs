using UnityEngine;

namespace Hollowtide.World
{
    // 17 Nov (ui b88dfb9c, the number keys stolen by the hero card): a test run's key press through ui's own key read (UiKeys.Down).
    // UiKeys.Press counts only for the frame it is made in, and must come before HollowtideUI's Update; a parade coroutine runs after
    // every Update, so it asks here and this presses at the very start of the next frame.
    [DefaultExecutionOrder(-10000)]
    public sealed class KeyPresser : MonoBehaviour
    {
        static KeyPresser one;
        KeyCode next = KeyCode.None;
        public static int PressedFrame { get; private set; } = -1;

        public static void PressNextFrame(KeyCode c)
        {
            if (one == null) one = new GameObject("key presser").AddComponent<KeyPresser>();
            one.next = c;
        }

        void Update()
        {
            if (next == KeyCode.None) return;
            Hollowtide.UI.UiKeys.Press(next);
            PressedFrame = Time.frameCount;
            next = KeyCode.None;
        }
    }
}
