using System.Collections.Generic;

namespace Hollowtide.UI
{
    // What the start menu offers and in which order (12 Nov, Yassine): a new player gets the guided start as the
    // big entry, a player who finished both guided games gets the campaign. Unity free, so make ui-check counts it.
    public static class MenuPlan
    {
        // The pause menu's buttons, top to bottom (Exit game asks once before it saves and quits).
        public static readonly string[] Pause = { "Resume", "Restart", "Back to menu", "Exit game" };

        public const string GuidedStart = "guided:", Campaign = "campaign", Endless = "endless", Exit = "exit", Replays = "replays";
        public const string GuidedWood = "guided-wood", GuidedStone = "guided-stone";

        public struct Entry
        {
            public string label, mode;
            public bool big;
            public Entry(string label, string mode, bool big) { this.label = label; this.mode = mode; this.big = big; }
        }

        // The entries top to bottom (Continue and the test maps are added by the menu itself).
        public static List<Entry> Entries(bool bothGuidedDone)
        {
            var list = new List<Entry>();
            if (bothGuidedDone)
            {
                list.Add(new Entry("Normal game: Campaign", Campaign, true));
                list.Add(new Entry("Guided start", GuidedStart, false));
            }
            else
            {
                list.Add(new Entry("Guided start", GuidedStart, true));
                list.Add(new Entry("Campaign", Campaign, false));
            }
            list.Add(new Entry("Endless", Endless, false));
            list.Add(new Entry("Guided 1: wood and belts", GuidedStart + GuidedWood, false));
            list.Add(new Entry("Guided 2: stone arrows", GuidedStart + GuidedStone, false));
            list.Add(new Entry("Replays", Replays, false));   // 13 Nov, Yassine: watch the bots' games
            list.Add(new Entry("Exit game", Exit, false));   // 12 Nov, Yassine: "there should be an exit button"
            return list;
        }

        public static string BigMode(bool bothGuidedDone) => Entries(bothGuidedDone).Find(e => e.big).mode;
    }
}
