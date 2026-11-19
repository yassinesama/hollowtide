namespace Hollowtide.UI
{
    // The first minute hints, when each shows and fades, with no Unity in it, so the newcomer run and the
    // screen read the same lines at the same moments. Hints.cs draws what this says.
    // 1 at the start, 2 when the hero first carries something, 3 when he first empties his back (or 25 s
    // after hint 2), 4 the first time a wall piece is hurt. One at a time, each 7 s then a 1 s fade, once each.
    public sealed class HintPlan
    {
        public static readonly string[] Lines =
        {
            "Right click a tree to gather {wood}",
            "Bring it to the Hearthfire, it joins your pile",
            "Build a {lumber_camp} on the woods, then a belt",
            "Walls do not mend by themselves: bring a damaged piece its own {wood}, {stone} or {block}",
        };
        public static readonly string[] TouchLines =
        {
            "Walk to a tree with the stick, then press Act",
            "Bring it to the Hearthfire and press Act: it joins your pile",
            "Tap Build, pick the Lumber camp, slide the map onto the woods, tap Place",
            "Walls do not mend by themselves: bring its own {wood}, {stone} or {block} and press Act",
        };
        public const float Show = 7f, Fade = 1f;

        public readonly bool[] Shown = new bool[4];
        public int Current { get; private set; } = -1;
        float startedAt, firstFrame = -1f, hint2At = -1f;
        bool carried, emptied;
        int lastStack;

        void Start(int i, float now)
        {
            if (Shown[i] || Current >= 0) return;
            Shown[i] = true; Current = i; startedAt = now;
            if (i == 1) hint2At = now;
        }

        // Once a frame (or a tick). Returns the hint showing now, or -1; alpha is its fade.
        public int Update(float now, bool started, bool tutorial, bool playing, bool carrying, int stackTotal, bool wallHurt, out float alpha)
        {
            alpha = 0f;
            if (!started || tutorial) return -1;
            if (firstFrame < 0) firstFrame = now;
            if (carrying) carried = true;
            if (lastStack > 0 && stackTotal == 0) emptied = true;
            lastStack = stackTotal;

            if (now - firstFrame > 1.5f) Start(0, now);
            if (carried && Shown[0]) Start(1, now);
            if (Shown[1] && (emptied || (hint2At > 0 && now - hint2At > 25f))) Start(2, now);
            if (!Shown[3] && Shown[0] && wallHurt) Start(3, now);

            if (Current < 0 || !playing) return -1;
            float age = now - startedAt;
            if (age > Show + Fade) { Current = -1; return -1; }
            alpha = age > Show ? 1f - (age - Show) / Fade : System.Math.Min(1f, System.Math.Max(0f, age / 0.3f));
            return Current;
        }
    }
}
