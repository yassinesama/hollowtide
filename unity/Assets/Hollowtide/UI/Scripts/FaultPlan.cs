namespace Hollowtide.UI
{
    // The words of the fault banner (17 Nov, Yassine's game froze silently on a sim error): what broke, whether the game goes
    // on, whether it was reported. No Unity in here (make ui-check).
    public static class FaultPlan
    {
        public const string Restore = "Back to the last dusk";

        // "Laying a belt failed. The game goes on. It was reported."
        public static string Words(string what, bool goesOn, bool reported)
        {
            string w = string.IsNullOrEmpty(what) ? "Something in the game failed" : char.ToUpperInvariant(what[0]) + what.Substring(1);
            w = w.TrimEnd('.');
            return w + (goesOn ? ". The game goes on." : ". The game cannot go on.") + (reported ? " It was reported." : "");
        }

        // A fault is new when its tick or time differs from the one the player closed.
        public static bool IsNew(int tick, float at, int closedTick, float closedAt) => tick != closedTick || at != closedAt;
    }
}
