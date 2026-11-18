namespace Hollowtide.UI
{
    // The difficulty picked when a real game starts (18 Nov, Yassine): Easy, one rift open; Normal, both rifts open. The start menu
    // sends it to world after the mode, as "campaign@easy"; the sim keeps it and the state says it back (UiState.difficulty).
    // No Unity in here (make ui-check).
    public static class DifficultyPlan
    {
        public const string Easy = "easy", Normal = "normal";
        public static readonly string[] All = { Easy, Normal };

        public static string Title(string d) => d == Easy ? "Easy" : d == Normal ? "Normal" : "";
        public static string Line(string d) => d == Easy ? "One rift is open. A gentler game to learn in." : "Both rifts are open. The game as it is meant.";
        public static int OpenRifts(string d) => d == Easy ? 1 : 2;

        // The modes that ask first: the real games (the abbey and the campaign), not the guided ones, tests or replays.
        public static bool Asks(string mode, string abbey, string campaign) => (mode == abbey || mode == campaign) && !mode.Contains("@");
        public static string Mode(string mode, string d) => mode + "@" + d;
        public static string Base(string mode) { int at = mode.IndexOf('@'); return at < 0 ? mode : mode.Substring(0, at); }
    }
}
