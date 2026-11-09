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

        // "Night 3 of 12", or "Night 3" while the game does not say how many.
        public static string Nights(int night, int nightCount) =>
            nightCount > 0 ? "Night " + night + " of " + nightCount : "Night " + night;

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
