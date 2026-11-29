using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Card FTT-485 (his ask 28 Nov): the Keys entry of the pause menu lists every shortcut the game has, in sections. Each letter is read
    // from the one key table (BarKeyMap, BarGroups, CardKeyPlan, content's bar letters through BarKeyMap.AllKeys), never typed here; the
    // keys with no letter constant (mouse, Space, F1 to F3, Escape, F12, Cmd Z) are named once in this list. No Unity in here, so
    // make ui-check proves every key of the table is listed.
    public static class KeyList
    {
        public struct Row
        {
            public string section, key, what;
            public Row(string section, string key, string what) { this.section = section; this.key = key; this.what = what; }
        }

        public const string Camera = "Camera", Hero = "Hero", Build = "Build", Selected = "A selected thing", Game = "Game";
        public static readonly string[] Sections = { Camera, Hero, Build, Selected, Game };

        // Every row, sections in order. label: a building kind's name on the bar ("Lumber camp"), from the catalog.
        public static List<Row> Rows(Func<string, string> label)
        {
            var l = new List<Row>();
            void Add(string section, string key, string what) { if (!string.IsNullOrEmpty(key)) l.Add(new Row(section, key, what)); }

            Add(Camera, string.Join(" ", BarKeyMap.CameraPan), "Move the camera (or push the pointer to a screen edge in full screen)");
            Add(Camera, string.Join(" ", BarKeyMap.CameraTurn), "Turn the camera");
            Add(Camera, "Wheel", "Zoom in and out");
            Add(Camera, "Middle drag", "Slide the map");
            Add(Camera, BarKeyMap.FindHeroKey, "Find the hero");
            Add(Camera, "Home", "Jump to the newest alert");

            Add(Hero, "Right click", "The hero walks there, gathers, loads or unloads");
            Add(Hero, CardKeyPlan.Weapon, "Swap bow and axe");
            Add(Hero, CardKeyPlan.Call, "Call the units near him");
            Add(Hero, CardKeyPlan.LetGo, "Let his units go");
            Add(Hero, "Enter", "Open the load menu");

            for (int i = 0; i < BarGroups.Order.Count; i++) Add(Build, (i + 1).ToString(), "Open the " + BarGroups.Order[i] + " group (again: the next in it)");
            var letters = new List<KeyValuePair<string, string>>(BarKeyMap.AllKeys);
            letters.Sort((a, b) => string.CompareOrdinal(a.Value, b.Value));
            foreach (var kv in letters) Add(Build, kv.Value, kv.Value == BarKeyMap.TakeDownKey ? "Take down (Backspace too)" : label?.Invoke(kv.Key) ?? kv.Key.Replace('_', ' '));
            Add(Build, BarKeyMap.RotateKey, "Turn the building in hand");
            Add(Build, "Left drag", "Draw a belt or a wall");
            Add(Build, "Escape", "Put the tool down");
            Add(Build, "Cmd Z", "Undo the last placement (Ctrl Z off the Mac)");
            Add(Build, "Cmd C", "Copy tool (Ctrl C off the Mac)");

            Add(Selected, CardKeyPlan.Edit, "Move it");
            Add(Selected, CardKeyPlan.Restore, "Restore: repair it, or rebuild a ruin");
            Add(Selected, CardKeyPlan.Upgrade, "Upgrade it one step");
            Add(Selected, CardKeyPlan.Keep, "Keep it: call off its take down");
            Add(Selected, CardKeyPlan.Pause, "Pause or start its work");
            Add(Selected, CardKeyPlan.Find, "Find it on the map");
            Add(Selected, CardKeyPlan.Pick, "Pick the item it gives or turns aside");
            Add(Selected, CardKeyPlan.Gate, "Open or close a belt gate, make a gate in a wall");
            Add(Selected, CardKeyPlan.Attack, "Attack-move: then click where to go");
            Add(Selected, "Double click", "Select every one of that kind on screen");
            Add(Selected, "Cmd 1 to 9", "Save the selected units as a group (Ctrl off the Mac)");
            Add(Selected, "1 to 9", "Select a saved group (outside build mode)");

            Add(Game, "Space", "Pause, or play again");
            Add(Game, "F1 F2 F3", "Game speed");
            Add(Game, "Escape", "This menu");
            Add(Game, "F12", "Save a picture of the screen");
            return l;
        }

        // Every single key a row names ("W A S D" names four), for the check that nothing in the key table is left out.
        // section: only that section's rows (a letter can mean two things, L the lumber camp on the bar and the gate on a card), null all.
        public static HashSet<string> KeysNamed(IEnumerable<Row> rows, string section = null)
        {
            var keys = new HashSet<string>();
            foreach (var r in rows) if (section == null || r.section == section) foreach (var k in r.key.Split(' ')) keys.Add(k);
            return keys;
        }
    }
}
