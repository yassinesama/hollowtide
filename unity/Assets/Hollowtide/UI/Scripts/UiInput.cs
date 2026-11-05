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
        public bool edit;            // E: pick the selected building up to move it
        public bool weapon, call, release, load;   // the hero keys, see HeroControls
        public bool pause;           // Space: pause, or back to the speed before
        public int speedKey;         // 1, 2 or 3 pressed this frame, 0 when none
        public bool admin;           // the backquote key: open or close the admin panel
        public bool undo;            // Cmd Z on the Mac, Ctrl Z elsewhere
        public bool copy;            // Cmd C on the Mac, Ctrl C elsewhere: the Copy tool
        public bool overUi;          // the mouse is on a button or panel, the world must ignore clicks

        // Cmd or Ctrl held: the letters belong to the shortcut then, not to the bar.
        public static bool CommandHeld => Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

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
                edit = Input.GetKeyDown(KeyCode.E),
                weapon = Input.GetKeyDown(HeroControls.WeaponKey),
                call = !CommandHeld && Input.GetKeyDown(HeroControls.CallKey),
                release = Input.GetKeyDown(HeroControls.ReleaseKey),
                load = Input.GetKeyDown(HeroControls.LoadKey),
                pause = Input.GetKeyDown(KeyCode.Space),
                admin = Input.GetKeyDown(AdminPanel.ToggleKey),
                undo = CommandHeld && Input.GetKeyDown(KeyCode.Z),
                copy = CommandHeld && Input.GetKeyDown(KeyCode.C),
                speedKey = Input.GetKeyDown(KeyCode.Alpha1) ? 1 : Input.GetKeyDown(KeyCode.Alpha2) ? 2 : Input.GetKeyDown(KeyCode.Alpha3) ? 3 : 0,
                overUi = es != null && es.IsPointerOverGameObject(),
            };
        }
    }
}
