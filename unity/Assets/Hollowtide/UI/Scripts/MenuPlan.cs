using System.Collections.Generic;

namespace Hollowtide.UI
{
    // What the start menu offers and in which order. 16 Nov, Yassine ("I don't know where to click to have the abbey"): the
    // abbey is the jam game, always the first and biggest choice; the guided start is smaller (the campaign and endless entries were removed on 19 Nov, his word)
    // choices below it. Unity free, so make ui-check counts it.
    public static class MenuPlan
    {
        // The pause menu's buttons, top to bottom (Exit game asks once before it saves and quits).
        public static readonly string[] Pause = { "Resume", "Restart", "Keys", "Back to menu", "Exit game" };   // Keys: every shortcut (FTT-485)

        // FTT-505 (his call 29 Nov: kill the tutorial, advice in the abbey game only): one switch for the Tutorial button, the first-run ask and key 3. The chapters and their files stay.
        public const bool TutorialOffered = true;   // 30 Nov (FTT-520): the abbey tutorial, the easy mode

        public const string GuidedStart = "guided:", Exit = "exit", Replays = "replays", Board = "board";
        public const string Abbey = "map:abbey";   // the jam map (content maps/abbey.json)
        // 1 Dec (his words: "have all those building there at first in the tutorial ... let the nights go"): the tutorial is the abbey with
        // his base standing and the "tour" steps over it (content maps/abbey-start.json, made by content/abbey_start.py).
        public const string TutorialMap = "map:abbey-start";
        public const string Range = "map:range";   // 19 Nov, his test map: lanes of one monster kind each (content maps/range.json)
        public const string GuidedWood = "guided-wood", GuidedStone = "guided-stone";
        // FTT-515 (his ask 29 Nov): two maps only, the second one the advanced (content maps/two-gates.json); the other maps stay as files.
        public const string TwoRifts = "map:two-gates", About = "about";
        public const string AboutTitle = "What is this game?";
        // The page behind the small link at the bottom (FTT-515): what the game is, a bit of story, how a run goes. Plain words; the credits follow.
        public static readonly string[] AboutLines =
        {
            "Feed the Towers is a factory game and a tower defense in one.",
            "Rifts have torn open around the old abbey. Every night the undead pour out of them in waves, and each night the waves grow.",
            "By day, gather: your hero chops wood and digs stone by hand, your camps and mines bring more, and belts carry it all home to the hearthfire.",
            "Feed the towers: belts bring wood and arrows to your towers, and a tower only shoots what it is fed.",
            "By night, survive: hold the waves until dawn. Keep the hearthfire burning and the abbey stands.",
            "Abbey is the place to start. The two rifts is harder: two roads to hold at once.",
        };

        public struct Entry
        {
            public string label, mode, line;
            public bool big;
            public Entry(string label, string mode, bool big, string line = "") { this.label = label; this.mode = mode; this.big = big; this.line = line; }
        }

        // The entries top to bottom (Continue and the test maps are added by the menu itself).
        public static List<Entry> Entries(bool bothGuidedDone)
        {
            var list = new List<Entry>();
            // 19 Nov, Yassine: the tutorial is separate from the game, two clear entries; content keeps one tutorial flow.
            // FTT-515 (his ask 29 Nov): only the two maps, then the small "What is this game?" link and Exit. Range, Leaderboard and Replays are hidden, their code kept.
            // 30 Nov (FTT-520, his words: "new entry in the menu with Tutorial"): the tutorial first, the easy way in.
            if (TutorialOffered) list.Add(new Entry("Tutorial (easy)", TutorialMap, false, "The abbey with a base built, step by step."));
            list.Add(new Entry("Abbey (normal)", Abbey, true, "Hold the abbey for four nights."));
            list.Add(new Entry("The two rifts (hard)", TwoRifts, false, "Two rifts, two roads to hold at once."));
            list.Add(new Entry(AboutTitle, About, false));
            list.Add(new Entry("Exit game", Exit, false));   // 12 Nov, Yassine: "there should be an exit button"
            return list;
        }

        public static string BigMode(bool bothGuidedDone) => Entries(bothGuidedDone).Find(e => e.big).mode;

        // 1 Dec (his words: "we should have the Abbey tutorial (easy), Abbey (normal), but I don't see the Two rift (hard), should have 3
        // things there"): the games the menu offers, one button each, top to bottom; its key is GameKey(i). Before this, two buttons read
        // their names from Entries by number and kept their old actions, so once the tutorial came first "Tutorial" opened the abbey.
        public static List<Entry> Games(bool bothGuidedDone) => Entries(bothGuidedDone).FindAll(e => e.mode != About && e.mode != Exit);
        public static int GameKey(int i) => i + 2;   // 1 is Continue
        public const float GameTopY = 110f, GameStep = 92f, GameLineBelow = 46f;
        public static float GameY(int i) => GameTopY - i * GameStep;

        // The footer's buttons side by side, centred on the menu's middle, FooterGap apart: each one's x from their widths (1 Dec).
        public const float FooterGap = 20f;
        public static float[] RowXs(IList<float> widths, float gap)
        {
            float total = 0f; foreach (var w in widths) total += w;
            total += gap * System.Math.Max(0, widths.Count - 1);
            var xs = new float[widths.Count]; float left = -total / 2f;
            for (int i = 0; i < widths.Count; i++) { xs[i] = left + widths[i] / 2f; left += widths[i] + gap; }
            return xs;
        }

        // 1 Dec (his words: "Use our new thumbnails at good quality for the background image when on the main menu"): the cover's logo
        // stands where the title words were, from just above the first choice (+176) up to LogoTop. Its picture is UI/Resources/<LogoPath>.png.
        public const string LogoPath = "Menu/title_logo";
        public const float LogoTop = 366f, LogoFoot = 226f;   // above Continue (+160 to +220)
        // 21 Nov (web check on an iPhone, 852 x 393): the start menu's choices are scaled about the middle, so they need twice their
        // highest point, the logo's top (LogoTop), with a small margin; the bottom row's foot (-270) is lower than that. A shorter screen
        // shrinks them to fit; never grows them.
        public const float ChoicesTall = 2f * LogoTop + 10f;
        public static float FitScale(float screenTall) => screenTall <= 0f ? 1f : System.Math.Min(1f, screenTall / ChoicesTall);
    }
}
