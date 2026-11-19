using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The pace of the step card (19 Nov, Yassine: "I've just created the lumberjack and boom going to next step accomplished"):
    // the card trails the game. Each step shows at least MinShow seconds before it may read Done, Done stays DoneHold seconds,
    // then the next step comes in. A step the game passes within SkipBelow of showing it (already true when it came up) is
    // skipped without a flash. Pure, tested in Check~.
    public sealed class StepPacePlan
    {
        public const float MinShow = 4f, DoneHold = 1.5f, SkipBelow = 0.5f, EnterTime = 0.45f;

        public sealed class Entry
        {
            public string key, text, why;
            public int step, steps;
            public float seenAt, leftAt = -1f, shownAt = -1f;
            internal bool doneSaid;
        }

        public enum Look { None, Wait, Showing, Done }

        readonly List<Entry> queue = new List<Entry>();
        public Entry Head => queue.Count > 0 ? queue[0] : null;
        public Entry Previous { get; private set; }
        public Look Now { get; private set; }
        // Seconds since the head came on the card (its entrance), large when none.
        public float EnterAge { get; private set; } = 99f;
        // "step_new" or "step_done" on the frame it happens, null otherwise (a sound row).
        public string Event { get; private set; }

        public void Update(float now, bool active, string key, string text, string why, int step, int steps, bool gameDone)
        {
            Event = null;
            var latest = queue.Count > 0 ? queue[queue.Count - 1] : null;
            if (active && key != null)
            {
                if (latest == null || latest.key != key)
                {
                    if (latest != null && latest.leftAt < 0f) latest.leftAt = now;
                    queue.Add(new Entry { key = key, text = text, why = why, step = step, steps = steps, seenAt = now });
                }
                else
                {
                    latest.text = text; latest.why = why;
                    if (gameDone && latest.leftAt < 0f) latest.leftAt = now;
                }
            }
            else if (latest != null && latest.leftAt < 0f) latest.leftAt = now;

            // Already true when it came up: gone before it was ever shown.
            queue.RemoveAll(e => e.shownAt < 0f && e.leftAt >= 0f && e.leftAt - e.seenAt < SkipBelow);

            Now = Look.None;
            while (queue.Count > 0)
            {
                var h = queue[0];
                if (h.shownAt < 0f)
                {
                    bool settled = h.leftAt >= 0f || now - h.seenAt >= SkipBelow;
                    if (!settled) { Now = Look.Wait; return; }
                    h.shownAt = now; Event = "step_new";
                }
                EnterAge = now - h.shownAt;
                float doneAt = h.leftAt < 0f ? float.MaxValue : System.Math.Max(h.leftAt, h.shownAt + MinShow);
                if (now < doneAt) { Now = Look.Showing; return; }
                if (now < doneAt + DoneHold)
                {
                    Now = Look.Done;
                    if (!h.doneSaid) { h.doneSaid = true; Event = "step_done"; }
                    return;
                }
                Previous = h;
                queue.RemoveAt(0);
            }
            EnterAge = 99f;
        }
    }
}
