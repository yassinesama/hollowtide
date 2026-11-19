namespace Hollowtide.UI
{
    // The one wave panel (18 Nov evening, Yassine: three things at the top told the next wave): which mode it is in, its title, and
    // how far the night's fight has drained. No Unity in here (make ui-check).
    public static class WavePlan
    {
        public enum Mode { Hidden, Tonight, DayAttack, Fight }

        // playing: the run goes on and no endless spawning; night: the clock says night; dayAttack: a day wave is coming or out;
        // tonightKnown: the coming night's kinds are known.
        public static Mode Of(bool playing, bool tutorial, bool night, bool dayAttack, bool tonightKnown)
        {
            if (!playing) return Mode.Hidden;
            if (night) return Mode.Fight;
            if (dayAttack) return Mode.DayAttack;
            return tonightKnown && !tutorial ? Mode.Tonight : Mode.Hidden;
        }

        public static string Title(Mode m, string nightName) =>
            m == Mode.Tonight ? "Tonight" : m == Mode.DayAttack ? "Attack by day" : m == Mode.Fight ? (string.IsNullOrEmpty(nightName) ? "The night" : nightName) : "";

        // A day attack's title (19 Nov, design: the day's runners named as the day's, not as a night): "Day 1 scouts", or content's
        // word for them (words.json "day_wave" displayName).
        public static string DayTitle(int day, string word) => "Day " + (day < 1 ? 1 : day) + " " + (string.IsNullOrEmpty(word) ? "scouts" : word.ToLowerInvariant());

        // The fight's bar: what is left of the most seen this night, 1 full, 0 none.
        public static float Drain(int left, int peak) => peak <= 0 ? 0f : System.Math.Max(0f, System.Math.Min(1f, left / (float)peak));

        // The most seen this night: grows with the night, starts again with a new one.
        public static int Peak(int peak, int left, bool newNight) => newNight ? System.Math.Max(0, left) : System.Math.Max(peak, left);
    }
}
