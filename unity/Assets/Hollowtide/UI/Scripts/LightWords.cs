using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The lantern on a building's roof. None: no lantern (belts, walls, a frame rising, the three
    // seconds of grace after it stands). The sim decides the colour, the world draws it.
    public enum UiLight { None, Green, Amber, Red }

    // The lantern's reason in words, for the hover card and the selected panel, and which stopped
    // building the top bar's red badge goes to next. No Unity in here, so the plain checks can run it.
    public static class LightWords
    {
        // Keyed by the names of the sim's LightReason. None, NotLit and Grace come with no colour, so
        // they need no words. A test walks the enum, so a new reason cannot arrive without its words.
        static readonly Dictionary<string, string> Words = new Dictionary<string, string>
        {
            { "NoInput", "Nothing coming in" },
            { "BackingUp", "Output belt full" },
            { "OutputFull", "No way out" },
            { "Slow", "Working slowly" },
            { "EmptyShots", "Out of shots" },
            { "LowShots", "Low on shots" },
            { "WrongMix", "Wrong mix" },
            { "NoTrees", "No trees left" },
            { "FewTrees", "Few trees left" },
            { "RockEmpty", "Rock empty" },
            { "NothingPicked", "Nothing picked" },
            { "PileLow", "Pile low" },
            { "PileEmpty", "Pile empty" },
            { "NoBelt", "No belt reaches it" },
            { "QuietStore", "Nothing arrived for 10 s" },
            { "GoalLow", "Core half broken" },
            { "GoalGoingOut", "Core almost broken" },
            { "Frozen", "Frozen" },
            { "Paused", "Paused" },   // the player paused it (11 Nov)
        };

        // Amber and red say why; green and no lantern add nothing. Only the arrow tower says arrows:
        // the others shoot flame, frost, sparks or rocks. A barracks backs up on the unit cap, not on a belt.
        public static string Text(UiLight light, string reason, string kind = null)
        {
            if ((light != UiLight.Amber && light != UiLight.Red) || string.IsNullOrEmpty(reason)) return null;
            if (kind == "arrow_tower" && reason == "EmptyShots") return "Out of arrows";
            if (kind == "arrow_tower" && reason == "LowShots") return "Low on arrows";
            if (kind == "barracks" && reason == "BackingUp") return "Unit cap reached";
            return Words.TryGetValue(reason, out var words) ? words : null;
        }

        // A fed tower that holds fire on purpose says why (11 Nov), so it never reads as out of ammo.
        public static string HoldFire(string holdFire)
        {
            switch (holdFire)
            {
                case "OnlyImmune": return "Holding fire: targets immune to this ammo";
                case "TooClose": return "Holding fire: enemy too close";
                default: return null;
            }
        }

        // The stopped building after the last one visited, in id order, back to the first after the
        // end. So a building that stops or starts meanwhile does not upset the round. 0 when none.
        public static int NextRed(List<int> reds, int last)
        {
            int first = 0, next = 0;
            foreach (int id in reds)
            {
                if (first == 0 || id < first) first = id;
                if (id > last && (next == 0 || id < next)) next = id;
            }
            return next != 0 ? next : first;
        }
    }
}
