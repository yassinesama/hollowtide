using System;

namespace Hollowtide.UI
{
    // The season on the top strip, from the names content gives (8 Nov: four seasons, twelve nights).
    // No Unity in here, so the plain checks can run it.
    public static class SeasonWords
    {
        // "Autumn" from "autumn"; empty when the game has not named one.
        public static string Name(string seasonName)
        {
            if (string.IsNullOrEmpty(seasonName)) return "";
            return char.ToUpperInvariant(seasonName[0]) + seasonName.Substring(1).ToLowerInvariant();
        }

        // A night by its name: "The first night" for night 0 (16 Nov: a map that opens at night has a night 0, and a newcomer
        // should never read "Night 0"), then "Night 1", "Night 2"...
        public static string NightName(int night) => night <= 0 ? "The first night" : "Night " + night;

        // "Night 3 of 12", or "Night 3" while the game does not say how many; night 0 is "The first night" with no count.
        public static string Nights(int night, int nightCount) =>
            night <= 0 ? NightName(night) : nightCount > 0 ? "Night " + night + " of " + nightCount : "Night " + night;

        // The strip's top left word (19 Nov, Yassine: "it's written night 1 on day 1"): the day by day and at dusk ("Day 1 of 12"),
        // the night only once it has begun; the coming night is the wave panel's "Tonight". Day 0 (a map that opens at night) reads
        // "Day 1" by day.
        public static string StripLabel(bool night, int day, int nightCount)
        {
            if (night) return Nights(day, nightCount);
            int d = day < 1 ? 1 : day;
            return nightCount > 0 ? "Day " + d + " of " + nightCount : "Day " + d;
        }

        public static bool IsWinter(string seasonName) => string.Equals(seasonName, "winter", StringComparison.OrdinalIgnoreCase);

        // The icon's tint per season; winter keeps its frost blue, an unknown name gets gold.
        public static (float r, float g, float b) Tint(string seasonName)
        {
            switch ((seasonName ?? "").ToLowerInvariant())
            {
                case "summer": return (1f, 0.85f, 0.25f);
                case "autumn": return (0.95f, 0.5f, 0.15f);
                case "winter": return (0.65f, 0.85f, 1f);
                case "spring": return (0.5f, 0.9f, 0.4f);
                default: return (0.9f, 0.75f, 0.35f);
            }
        }
    }
}
