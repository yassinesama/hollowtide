namespace Hollowtide.UI
{
    // What the game says while a save loads (13 Nov, Yassine: Continue on an old save replayed 7 nights with no way out).
    // World fills it; the start menu shows it with a bar and a Cancel. No Unity here, so make ui-check counts it.
    public class UiLoadState
    {
        public bool replaying;      // the save is from an older version: the game plays it again from the start
        public int tick, ticks;     // the tick reached and the tick to reach; ticks 0: not known
        public int night, nights;   // while replaying: the night reached and the save's night; 0: not known
        public bool canCancel = true;
        public string why;          // the game's reason for the replay, in its own words (LoadWhyReplay)

        // From the bridge's numbers (LoadTickReached, LoadTickTarget, LoadWay, LoadWhyReplay).
        public static UiLoadState From(int reached, int target, string way, string why) =>
            new UiLoadState { tick = reached, ticks = target, replaying = way == "replay", why = why };
    }

    public static class LoadPlan
    {
        public const string Title = "Loading your game";

        // The line under the title: what it is doing, in plain words.
        public static string Doing(UiLoadState s)
        {
            if (s == null) return "Reading the save";
            if (!s.replaying) return "Reading the save";
            string at = s.night > 0 && s.nights > 0 ? ", night " + s.night + " of " + s.nights
                : s.ticks > 0 ? ", " + (int)System.Math.Round(Fill(s) * 100) + "%" : "";
            return Why(s.why) + ": replaying the game" + at;
        }

        // Why a save replays, in player words: the game's reason may be a code or a programmer's sentence.
        public static string Why(string why)
        {
            if (string.IsNullOrEmpty(why)) return "This save is from an older version";
            string w = why.ToLowerInvariant();
            if (w.Contains("version") || w.Contains("build") || w.Contains("hash") || w.Contains("format") || w.Contains("schema")) return "This save is from an older version";
            if (w.Contains("map") || w.Contains("content")) return "The map or the rules changed since this save";
            return "This save cannot be opened as it is";
        }

        // The bar, 0 to 1; -1 when the game gives no numbers (the bar then breathes instead).
        public static float Fill(UiLoadState s)
        {
            if (s == null || s.ticks <= 0) return -1f;
            return System.Math.Max(0f, System.Math.Min(1f, s.tick / (float)s.ticks));
        }

        public const string CancelWords = "Cancel (Esc)";
    }
}
