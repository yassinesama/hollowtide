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
        public static int Active(IList<IDictionary<string, int>> outputs, string cooking)
        {
            if (cooking != null) for (int i = 0; i < outputs.Count; i++) if (outputs[i] != null && outputs[i].ContainsKey(cooking)) return i;
            return 0;
        }

        public static string Rate(float perMinute) =>
            perMinute < 0f ? "" : (perMinute >= 10f || Math.Abs(perMinute - Math.Round(perMinute)) < 0.05f ? Math.Round(perMinute).ToString(CultureInfo.InvariantCulture) : perMinute.ToString("0.#", CultureInfo.InvariantCulture)) + "/min";

        // A recipe's full length from how far it is and the seconds left; -1 when the game does not say.
        public static float TotalSeconds(float progress, float secondsLeft) => progress >= 0f && progress < 0.98f && secondsLeft > 0f ? secondsLeft / (1f - progress) : -1f;

        public static string Seconds(float s) => s < 0f ? "" : (s < 10f ? Math.Round(s, 1).ToString("0.#", CultureInfo.InvariantCulture) : Math.Round(s).ToString(CultureInfo.InvariantCulture)) + " s";
        public static string Percent(float p) => (int)Math.Round(Math.Max(0f, Math.Min(1f, p)) * 100f) + "%";
        public static string Amount(int n, string name) => n + " " + name;
    }
}
