namespace Hollowtide.UI
{
    // The guided start's mission display (12 Nov, Yassine, docs/DESIGN.md "Guided start, changes by Yassine"), with no
    // Unity in it so the checks and the newcomer run read the same timing. A new mission shows BIG in the middle,
    // readable for BigSeconds, then glides and shrinks to the quest log under the top strip and stays there with
    // its count ("Build 3 towers 1/3"). Done: a tick, a short pause, then the next one comes the same way.
    // One thing at a time: a new mission waits while another popup shows, and holds the others while it is big.
    public sealed class MissionPlan
    {
        // A success stays readable (12 Nov, Yassine: "it lasts 1 or 2 s and I barely have the time to see"): the
        // tick shows TickSeconds, and a mission never leaves less than MinTotalSeconds after it came up big, or
        // the step's own minimum from the sim (MinShowSeconds) when that is longer.
        public const float BigSeconds = 1.5f, GlideSeconds = 0.6f, TickSeconds = 2.5f, MinTotalSeconds = 3f;
        public float MinShowSeconds;
        public enum Phase { None, Waiting, Big, Glide, Docked, Ticked }

        public Phase Now { get; private set; } = Phase.None;
        public string Text { get; private set; } = "";
        public int Count { get; private set; }
        public int Total { get; private set; }
        // 0 in the middle, 1 docked: how far the glide has gone.
        public float Glide { get; private set; }
        // Seconds the big text was on screen for the mission now shown (for the number check).
        public float BigShown { get; private set; }

        int mission = -1, pending = -1;
        string pendingText;
        float phaseAt, bigAt;
        bool doneSeen;

        // What holds a new mission back: a toast, or the banner only in its first seconds. The dusk banner stays
        // up all of dusk, and a mission arriving then ("Hold until dawn") must not wait for the night.
        public const float BannerHoldSeconds = 3.5f;
        public static bool PopupHolds(bool toastUp, bool bannerOn, float bannerAge) => toastUp || (bannerOn && bannerAge < BannerHoldSeconds);

        // The instruction line's gold flash when it changes inside a mission: two pulses, then plain (0 none, 1 full gold).
        public const float FlashSeconds = 1.2f;
        public static float Flash(float age)
        {
            if (age < 0f || age >= FlashSeconds) return 0f;
            float pulse = (float)System.Math.Abs(System.Math.Sin(age / FlashSeconds * System.Math.PI * 2));
            return pulse * (1f - age / FlashSeconds * 0.5f);
        }

        // While the big text shows, other popups (toasts, the banner) wait.
        public bool HoldsOthers => Now == Phase.Big || Now == Phase.Glide;

        // The line in the log: "Build 3 towers 1/3", or the text alone with no count.
        public static string Line(string text, int count, int total) => total > 0 ? text + " " + System.Math.Min(count, total) + "/" + total : text;
        public string LogLine => Line(Text, Count, Total);
        // FTT-475 (his rule 28 Nov): the card's title is the mission alone; its count goes in the bar under the text, with the item's icon.
        public string Title => Text;
        // The words beside the bar: "0 / 5 stone", "1 / 3" with no item; "" when the mission counts nothing.
        public static string BarWords(int count, int total, string itemName) =>
            total <= 0 ? "" : System.Math.Min(count, total) + " / " + total + (string.IsNullOrEmpty(itemName) ? "" : " " + itemName);

        public void Update(float now, bool active, int missionId, string text, int count, int total, bool done, bool otherPopup)
        {
            if (!active) { Now = Phase.None; mission = pending = -1; return; }
            if (missionId != mission && missionId != pending) { pending = missionId; pendingText = text; }
            if (pending == missionId) pendingText = text;

            // The current mission's count and words follow the sim while it stays.
            if (missionId == mission) { Count = count; Total = total; if (!string.IsNullOrEmpty(text)) Text = text; }
            // Done while still big or gliding (a quick player) still gets its tick once docked.
            if (done && missionId == mission) doneSeen = true;

            switch (Now)
            {
                case Phase.None:
                    if (pending >= 0) { Now = Phase.Waiting; phaseAt = now; }
                    break;
                case Phase.Docked:
                    // Done, or the next mission came (missions only move on when one succeeds): the tick first.
                    if (doneSeen || pending >= 0) { doneSeen = false; Now = Phase.Ticked; phaseAt = now; Count = Total; }
                    break;
                case Phase.Ticked:
                    if (now - phaseAt >= TickSeconds && now - bigAt >= System.Math.Max(MinTotalSeconds, MinShowSeconds))
                    { Now = pending >= 0 ? Phase.Waiting : Phase.Docked; phaseAt = now; }
                    break;
            }
            if (Now == Phase.Waiting && !otherPopup)
            {
                mission = pending; pending = -1; Text = pendingText ?? ""; Count = count; Total = total; doneSeen = false;
                Now = Phase.Big; phaseAt = bigAt = now; Glide = 0f; BigShown = 0f;
            }
            if (Now == Phase.Big)
            {
                BigShown = now - phaseAt;
                if (BigShown >= BigSeconds) { Now = Phase.Glide; phaseAt = now; }
            }
            if (Now == Phase.Glide)
            {
                Glide = System.Math.Min(1f, (now - phaseAt) / GlideSeconds);
                if (Glide >= 1f) Now = Phase.Docked;
            }
            if (Now == Phase.Docked) Glide = 1f;
        }
    }
}
