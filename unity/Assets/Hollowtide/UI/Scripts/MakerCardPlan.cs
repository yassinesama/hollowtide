using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hollowtide.UI
{
    // The maker card's numbers (18 Nov, the polished card): which recipe runs, a rate a minute, the recipe's length and how far
    // it is. Everything from content's recipes and the sim's stats. No Unity in here (make ui-check).
    public static class MakerCardPlan
    {
        // The recipe that runs: the one whose output holds what is cooking; else the first.
        public static int Active(IList<IDictionary<string, int>> outputs, string cooking) => Math.Max(0, Find(outputs, cooking));

        static int Find(IList<IDictionary<string, int>> outputs, string cooking)
        {
            if (cooking != null) for (int i = 0; i < outputs.Count; i++) if (outputs[i] != null && outputs[i].ContainsKey(cooking)) return i;
            return -1;
        }

        // The recipe a maker runs, held through the one tick between two cycles (card codex9-card-recipe, 26 Nov). In that tick the game
        // names nothing cooking, and "the first recipe" would make a maker on its second recipe jump to the first and read Idle for a
        // moment. This keeps the last recipe the game named; a new building starts again (Reset).
        public sealed class ActiveRecipe
        {
            int last;
            public int Pick(IList<IDictionary<string, int>> outputs, string cooking)
            {
                int found = Find(outputs, cooking);
                if (found >= 0) last = found;
                if (last >= outputs.Count) last = 0;
                return last;
            }
            public void Reset() => last = 0;
        }

        // Is the recipe the card shows working? Only the running recipe can be: a combiner that holds the inputs of a recipe it does
        // not run is not working on it.
        public static bool ShownWorking(bool shownIsActive, bool cooking, string idleReason, bool endBeside, bool inputsHeld) =>
            shownIsActive && Working(cooking, idleReason, endBeside, inputsHeld);

        // The one rule for every maker card (26 Nov, FTT-217 and the combiner's: "the card flickers to Idle between cycles"): once a maker
        // has been seen working, it keeps reading working through a gap shorter than Grace, and reads idle only when it stays not
        // working longer. The gap between two cycles is one tick, so no recipe, input rule or building kind needs its own patch. A new
        // building or another recipe shown starts again (not working until seen working).
        public sealed class WorkHold
        {
            public const float Grace = 0.75f;   // seconds of real time
            float since = float.MaxValue; string key;
            public bool Feed(string what, bool working, float dt)
            {
                if (what != key) { key = what; since = float.MaxValue; }
                if (working) { since = 0f; return true; }
                if (since < float.MaxValue) since += dt;
                return since < Grace;
            }
        }

        public static string Rate(float perMinute) =>
            perMinute < 0f ? "" : (perMinute >= 10f || Math.Abs(perMinute - Math.Round(perMinute)) < 0.05f ? Math.Round(perMinute).ToString(CultureInfo.InvariantCulture) : perMinute.ToString("0.#", CultureInfo.InvariantCulture)) + "/min";

        // Is the maker working? It is while the game says it cooks. In the one tick between two cycles the game says nothing is cooked, but a building that
        // holds its recipe's inputs, names no reason to wait (idle empty or None) and is not fed by a runs-along belt end is still working, not idle.
        public static bool Working(bool cooking, string idleReason, bool endBeside, bool inputsHeld) =>
            cooking || (inputsHeld && !endBeside && (string.IsNullOrEmpty(idleReason) || idleReason == "None"));

        // A recipe's full length from how far it is and the seconds left; -1 when the game does not say.
        public static float TotalSeconds(float progress, float secondsLeft) => progress >= 0f && progress < 0.98f && secondsLeft > 0f ? secondsLeft / (1f - progress) : -1f;

        public static string Seconds(float s) => s < 0f ? "" : (s < 10f ? Math.Round(s, 1).ToString("0.#", CultureInfo.InvariantCulture) : Math.Round(s).ToString(CultureInfo.InvariantCulture)) + " s";
        public static string Percent(float p) => (int)Math.Round(Math.Max(0f, Math.Min(1f, p)) * 100f) + "%";
        public static string Amount(int n, string name) => n + " " + name;

        // A rate that holds still (card cosmetic-screens, 25 Nov: the per minute number trembled). The game counts what a building made over
        // the last minute in ten second buckets, so the figure jumps by a whole item as a bucket drops off. This keeps a running average of
        // what the game says and shows that; a new thing being made (or a stop) starts it again.
        public sealed class SteadyRate
        {
            public const float Keep = 0.85f;   // the share of the old figure kept at each update (about once a second)
            float value = -1f; string key;
            public float Feed(string what, float measured)
            {
                if (what != key || measured < 0f || value < 0f) { key = what; value = measured; return value; }
                value = value * Keep + measured * (1f - Keep);
                return value;
            }
            public void Reset() { value = -1f; key = null; }
        }

        // A progress bar that only goes forward (card cosmetic-screens, 25 Nov). The card's figure arrives about once a second, so the bar
        // would step and, between two items, jump. This one moves on by itself between the figures at the speed the item takes, and only
        // jumps back when the figure says a new item has started (it fell by more than half).
        public sealed class ForwardBar
        {
            public const float ResetDrop = 0.5f, HoldBelowEnd = 0.98f;
            float shown; string key;
            public float Step(string what, float figure, float totalSeconds, float dt)
            {
                figure = Math.Max(0f, Math.Min(1f, figure));
                if (what != key) { key = what; shown = figure; return shown; }
                if (figure < shown - ResetDrop) { shown = figure; return shown; }
                float on = totalSeconds > 0f ? shown + dt / totalSeconds : shown;
                shown = Math.Max(Math.Min(on, HoldBelowEnd), figure);
                return shown;
            }
        }
    }
}
