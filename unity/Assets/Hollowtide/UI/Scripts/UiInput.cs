using UnityEngine;
using UnityEngine.EventSystems;

namespace Hollowtide.UI
{
    // One frame of mouse and keys, as the world tools see it. Read from the real mouse, or
    // written by a script (the screenshot run) so the tools can be driven without hands.
    public struct UiInput
    {
        public Vector2 mouse;        // screen pixels, origin bottom left
        public bool leftDown, leftHeld, leftUp;
        public bool rightDown;
        public bool cancel;          // Escape
        public bool rotate;          // R
        public bool overUi;          // the mouse is on a button or panel, the world must ignore clicks

        public static UiInput FromMouse()
        {
            var es = EventSystem.current;
            return new UiInput
            {
                mouse = Input.mousePosition,
                leftDown = Input.GetMouseButtonDown(0),
                leftHeld = Input.GetMouseButton(0),
                leftUp = Input.GetMouseButtonUp(0),
                rightDown = Input.GetMouseButtonDown(1),
                cancel = Input.GetKeyDown(KeyCode.Escape),
                rotate = Input.GetKeyDown(KeyCode.R),
                overUi = es != null && es.IsPointerOverGameObject(),
            };
        }
    }
}
