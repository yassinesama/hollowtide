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
        // The alert words the bridge raises (21 Nov, check B1h: typed once here, the bridge and the screens compare with these).
        public const string AttackAlert = "attack", MarchAlert = "march", AirAlert = "air";

        public static string Words(string alert, string detail)
        {
            switch (alert)
            {
                case AttackAlert: return UnderAttack(detail);
                case MarchAlert: return Spotted(detail);
                case AirAlert: return Air(detail);
                case "boss_coming": case "boss_here": return Boss(null, detail);
                default:
                    if (string.IsNullOrEmpty(alert)) return "Alert";
                    var w = alert.Replace('_', ' ');
                    return char.ToUpperInvariant(w[0]) + w.Substring(1);
            }
        }

        // Flyers coming at us, bats or kites (19 Nov, Yassine: "Aerial attack spotted", no need to say where): content's
        // line, this one when content has none.
        public static string Air(string line) => string.IsNullOrEmpty(line) ? "Aerial attack spotted" : line;

        // A boss coming or here (19 Nov): content's line with the boss's name for {boss}; "A boss" when the name is unknown.
        public static string Boss(string line, string bossName)
        {
            if (string.IsNullOrEmpty(line)) line = "{boss} is coming. Get ready";
            return line.Replace("{boss}", string.IsNullOrEmpty(bossName) ? "A boss" : bossName);
        }

        public static bool IsBoss(string alert) => alert == "boss_coming" || alert == "boss_here";

        // Red for an attack, amber for the rest (a boss has its own strong look).
        public static bool IsRed(string alert) => alert == AttackAlert;

        // "Runners spotted" from the kind's plural name, "Enemy spotted" without one.
        public static string Spotted(string pluralName)
        {
            if (string.IsNullOrEmpty(pluralName)) return "Enemy spotted";
            if (pluralName.StartsWith("the ")) pluralName = pluralName.Substring(4);
            return char.ToUpperInvariant(pluralName[0]) + pluralName.Substring(1) + " spotted";
        }
    }
}
