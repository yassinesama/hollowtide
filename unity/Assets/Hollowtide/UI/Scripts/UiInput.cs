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
        public bool rotate;          // BarKeyMap.RotateKey (R)
        public bool edit;            // E: pick the selected building up to move it
        public bool weapon, call, release, load;   // the hero keys, see HeroControls
        public bool pause;           // Space: pause, or back to the speed before
        public int speedKey;         // F1, F2 or F3 pressed this frame (speed 1, 2, 3), 0 when none
        public bool admin;           // the backquote key: open or close the admin panel
        public bool undo;            // Cmd Z on the Mac, Ctrl Z elsewhere
        public bool copy;            // Cmd C on the Mac, Ctrl C elsewhere: the Copy tool
        public bool overUi;          // the mouse is on a button or panel, the world must ignore clicks
        public bool shift;           // Shift held: a click adds to the selection or takes out (10 Nov)
        public bool attackKey;       // the attack-move key (BarKeyMap.AttackMoveKey, M) pressed: the next left click is an attack-move
        public int numberKey;        // 1 to 9 pressed this frame (saved groups), 0 when none
        public bool groupSave;       // Ctrl or Cmd held with the number: save the selection under it
        public bool groupRecall;     // Alt held with the number: take that saved group back (16 Nov: a plain number is the bar's)
        public bool home;            // Home: the camera jumps to the last alert (10 Nov)
        public bool findHero;        // H: the camera finds the hero (the camera reads H itself; the UI only speaks when he is lost)

        // Cmd or Ctrl held: the letters belong to the shortcut then, not to the bar.
        public static bool CommandHeld => Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

        // The key table's rotate letter as a key (BarKeyMap.RotateKey), read once.
        static readonly KeyCode RotateCode = (KeyCode)System.Enum.Parse(typeof(KeyCode), BarKeyMap.RotateKey);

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
                rotate = Input.GetKeyDown(RotateCode),
                edit = Input.GetKeyDown(KeyCode.E),
                weapon = Input.GetKeyDown(HeroControls.WeaponKey),
                call = !CommandHeld && Input.GetKeyDown(HeroControls.CallKey),
                release = Input.GetKeyDown(HeroControls.ReleaseKey),
                load = Input.GetKeyDown(HeroControls.LoadKey),
                pause = Input.GetKeyDown(KeyCode.Space),
                admin = AdminPanel.Offered && Input.GetKeyDown(AdminPanel.ToggleKey),
                undo = CommandHeld && Input.GetKeyDown(KeyCode.Z),
                copy = CommandHeld && Input.GetKeyDown(KeyCode.C),
                speedKey = Input.GetKeyDown(KeyCode.F1) ? 1 : Input.GetKeyDown(KeyCode.F2) ? 2 : Input.GetKeyDown(KeyCode.F3) ? 3 : 0,
                overUi = es != null && es.IsPointerOverGameObject(),
                shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                attackKey = !CommandHeld && Input.GetKeyDown(KeyCode.A + (BarKeyMap.AttackMoveKey[0] - 'A')),
                numberKey = NumberDown(),
                groupSave = CommandHeld,
                groupRecall = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt),
                home = Input.GetKeyDown(KeyCode.Home),
                findHero = Input.GetKeyDown(KeyCode.H) && !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)),
            };
        }

        static int NumberDown()
        {
            for (int i = 1; i <= 9; i++)
                if (UiKeys.Down(KeyCode.Alpha0 + i) || UiKeys.Down(KeyCode.Keypad0 + i)) return i;
            return 0;
        }
    }
}
