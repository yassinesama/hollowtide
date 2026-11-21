using System.Collections.Generic;

namespace Hollowtide.UI
{
    // What the start menu offers and in which order. 16 Nov, Yassine ("I don't know where to click to have the abbey"): the
    // abbey is the jam game, always the first and biggest choice; the guided start is smaller (the campaign and endless entries were removed on 19 Nov, his word)
    // choices below it. Unity free, so make ui-check counts it.
    public static class MenuPlan
    {
        // The pause menu's buttons, top to bottom (Exit game asks once before it saves and quits).
        public static readonly string[] Pause = { "Resume", "Restart", "Back to menu", "Exit game" };

        public const string GuidedStart = "guided:", Exit = "exit", Replays = "replays", Board = "board";
        public const string Abbey = "map:abbey";   // the jam map (content maps/abbey.json)
        public const string Range = "map:range";   // 19 Nov, his test map: lanes of one monster kind each (content maps/range.json)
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
            // 19 Nov, Yassine: the tutorial is separate from the game, two clear entries; content keeps one tutorial flow.
            list.Add(new Entry("Play", Abbey, true));
            list.Add(new Entry("Tutorial", GuidedStart, false));
            list.Add(new Entry("Range", Range, false));
            list.Add(new Entry("Leaderboard", Board, false));   // 21 Nov, card leaderboard: the top 20 runs
            list.Add(new Entry("Replays", Replays, false));   // 13 Nov, Yassine: watch the bots' games
            list.Add(new Entry("Exit game", Exit, false));   // 12 Nov, Yassine: "there should be an exit button"
            return list;
        }

        public static string BigMode(bool bothGuidedDone) => Entries(bothGuidedDone).Find(e => e.big).mode;

        // 21 Nov (web check on an iPhone, 852 x 393): the start menu's choices stand about 567 units tall, the title's top (+297)
        // to the bottom row's foot (-270), so ChoicesTall keeps a small margin. A shorter screen shrinks them to fit; never grows them.
        public const float ChoicesTall = 600f;
        public static float FitScale(float screenTall) => screenTall <= 0f ? 1f : System.Math.Min(1f, screenTall / ChoicesTall);
    }
}
