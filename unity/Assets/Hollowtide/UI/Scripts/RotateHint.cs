namespace Hollowtide.UI
{
    // Card rotate-hint (his ask 28 Nov: nobody guesses R): while a building is being placed, a small line over its ghost says the key
    // that turns it, only when turning it changes something: it has a front (a filter, a gate, an overflow, a watcher) or belts meet it
    // on fixed sides (a maker's in and out). A tower open on every side looks the same turned, so it gets no line. The key is the key
    // table's (BarKeyMap.RotateKey), never typed here. No Unity in here, so make ui-check runs it.
    public static class RotateHint
    {
        // A one click building (a point or a junction) that turning changes; inSides and outSides are the rules' side bits at
        // rotation 0 (north 1, east 2, south 4, west 8; 0 none, 15 all).
        public static bool Turns(bool oneClick, bool front, int inSides, int outSides) => oneClick && (front || Fixed(inSides) || Fixed(outSides));

        static bool Fixed(int sides) => sides > 0 && sides < 15;

        // The line over the ghost: the R keycap and "rotate" (FTT-529, 1 Dec, drawn by RotateBadge), or null when the building does not turn.
        public static string For(bool oneClick, bool front, int inSides, int outSides) => Turns(oneClick, front, inSides, outSides) ? "{" + StepLinePlan.KeyPrefix + BarKeyMap.RotateKey + "} rotate" : null;
    }
}
