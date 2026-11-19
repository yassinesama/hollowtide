using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The under attack and enemy spotted alerts (10 Nov). Pure, tested in Check~.
    public static class AlertPlan
    {
        public const float AttackSeconds = 8f, SpottedSeconds = 5f;

        // The newest ping still showing (smallest age under keep), or -1 when none.
        public static int Latest(IList<float> ages, float keep)
        {
            int best = -1;
            for (int i = 0; i < ages.Count; i++)
                if (ages[i] >= 0 && ages[i] < keep && (best < 0 || ages[i] < ages[best])) best = i;
            return best;
        }

        // The ring's radius in minimap pixels: it grows from 3 to 13 once a second, again and again.
        public static float RingPixels(float age)
        {
            float t = age - (float)System.Math.Floor(age);
            return 3f + 10f * t;
        }

        // "Wall under attack" from what was hit (building, wall, belt, unit), "Under attack" without it.
        public static string UnderAttack(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return "Under attack";
            return char.ToUpperInvariant(kind[0]) + kind.Substring(1) + " under attack";
        }

        // One chip per alert the game says is on (audit, 12 Nov: alerts are states, no timers here). attack and
        // march have their own words; any later kind shows its own name, so a new alert is never silent.
        // detail: what was hit for an attack, the plural enemy name for a march.
        public static string Words(string alert, string detail)
        {
            switch (alert)
            {
                case "attack": return UnderAttack(detail);
                case "march": return Spotted(detail);
                case "bats": return Bats(detail, null);
                default:
                    if (string.IsNullOrEmpty(alert)) return "Alert";
                    var w = alert.Replace('_', ' ');
                    return char.ToUpperInvariant(w[0]) + w.Substring(1);
            }
        }

        // Bats flying at a building (19 Nov, Yassine "have an alert when bats approach sneaky"): content's line with the
        // building's name in lower case for {building}; "Bats heading for a building" when the name is unknown.
        public static string Bats(string building, string line)
        {
            if (string.IsNullOrEmpty(line)) line = "Bats heading for your {building}";
            if (string.IsNullOrEmpty(building)) return line.Replace("your {building}", "a building").Replace("{building}", "a building");
            return line.Replace("{building}", building.ToLowerInvariant());
        }

        // Red for an attack, amber for the rest.
        public static bool IsRed(string alert) => alert == "attack";

        // "Runners spotted" from the kind's plural name, "Enemy spotted" without one.
        public static string Spotted(string pluralName)
        {
            if (string.IsNullOrEmpty(pluralName)) return "Enemy spotted";
            if (pluralName.StartsWith("the ")) pluralName = pluralName.Substring(4);
            return char.ToUpperInvariant(pluralName[0]) + pluralName.Substring(1) + " spotted";
        }
    }
}
