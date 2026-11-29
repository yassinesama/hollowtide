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
            { "NoInput", "No belt brings it anything" },   // 12 Nov: "nothing coming in" read as "carry it by hand"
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
            { "GoalLow", "Hearthfire half broken" },
            { "GoalGoingOut", "Hearthfire almost broken" },
            { "Frozen", "Frozen" },
            { "Paused", "Paused" },   // the player paused it (11 Nov)
            { "FeedSlow", "Feed too slow" },   // ran dry twice in the last minute (11 Nov night)
        };

        // Why a building or unit is doing nothing (sim IdleReason, 11 Nov night: every idle thing names its
        // reason). Keyed by the enum's names; a test walks the enum so a new code cannot arrive without words.
        static readonly Dictionary<string, string> IdleWordsByName = new Dictionary<string, string>
        {
            { "NoAmmo", "Idle: no ammo" },
            { "WrongAmmo", "Holding fire: targets immune to this ammo" },
            { "HoldingFire", "Holding fire: enemy too close" },
            { "NoTarget", "Idle: no enemy in range" },
            { "NoInput", "Idle: no belt brings it anything" },
            { "OutputFull", "Idle: no way out" },
            { "Frozen", "Idle: frozen" },
            { "Paused", "Idle: paused" },
            { "NodeEmpty", "Idle: nothing left to gather" },
            { "NoRecipe", "Idle: wrong mix" },
            { "NothingPicked", "Idle: nothing picked" },
            { "PileEmpty", "Idle: pile empty" },
            { "UnitCap", "Idle: unit cap reached" },
            { "NoPath", "Idle: no way to get there" },
            { "NoWayOut", "Idle: no belt out" },   // a storehouse holding its own stock with no belt drawn out of it (sim, 26 Nov, FTT-131)
            { "NoTaker", "Stuck: nothing it feeds can take this item" },   // a router holding an item no exit takes (sim, 14 Nov evening)
        };

        // Why the hero stopped (sim HeroIdle, 12 Nov), keyed by the bridge's snake case names, each with what to do.
        static readonly Dictionary<string, string> HeroIdleWords = new Dictionary<string, string>
        {
            { "nothing_left", "Nothing left here: click other trees" },
            { "cannot_reach", "Cannot get there: click where he can walk" },
            { "stack_full", "His back is full: bring it to the Hearthfire" },
            { "taken", "A camp works this one: click another" },
        };

        // The hero's "why he stopped" line, null when he works or the code is unknown.
        public static string HeroIdle(string reason) =>
            !string.IsNullOrEmpty(reason) && HeroIdleWords.TryGetValue(reason, out var w) ? w : null;

        // A building's one "why idle" line: the idle reason once the game sends it, else the older hold fire code.
        public static string IdleLine(string idle, string holdFire) => Idle(idle) ?? HoldFire(holdFire);

        // A router stuck with an item no exit takes (sim NoTaker, 14 Nov evening, his iron arrows at a router whose every exit
        // led to a flame tower): the item, where its exits go and what those take, and what to do.
        // exits: each building an exit feeds, its name and the items it takes.
        public static string RouterStuck(string item, IList<(string name, IList<string> takes)> exits)
        {
            if (string.IsNullOrEmpty(item)) return "Stuck: nothing this router leads to takes what it holds. Lay a belt from it to a building that does.";
            if (exits == null || exits.Count == 0) return "Stuck: this router leads nowhere that takes " + item + ". Lay a belt from it to a building that does.";
            var groups = new List<(string name, int count, IList<string> takes)>();
            foreach (var e in exits)
            {
                int at = groups.FindIndex(g => g.name == e.name);
                if (at >= 0) groups[at] = (groups[at].name, groups[at].count + 1, groups[at].takes);
                else groups.Add((e.name, 1, e.takes));
            }
            var parts = new List<string>();
            foreach (var g in groups)
            {
                string name = g.count > 1 ? g.name.ToLowerInvariant() + "s" : "a " + g.name.ToLowerInvariant();
                string takes = g.takes == null || g.takes.Count == 0 ? "nothing" : And(g.takes);
                parts.Add(name + " (" + (g.count > 1 ? "they take " : "it takes ") + takes + ")");
            }
            return "Stuck: nothing this router leads to takes " + item + ". Its exits go to " + And(parts) + ". Lay a belt to a building that takes " + item + ".";
        }

        static string And(IList<string> words)
        {
            if (words.Count == 1) return words[0];
            return string.Join(", ", System.Linq.Enumerable.Take(words, words.Count - 1)) + " and " + words[words.Count - 1];
        }

        // The idle reason in words, null for None, empty or an unknown code.
        public static string Idle(string reason) =>
            !string.IsNullOrEmpty(reason) && IdleWordsByName.TryGetValue(reason, out var w) ? w : null;

        // A building content calls a barracks ("kind": "barracks"): it backs up on the unit cap, not on a belt. Set from content at
        // start (19 Nov, one source rule: no building named here).
        public static System.Func<string, bool> IsBarracks = _ => false;

        // Amber and red say why; green and no lantern add nothing.
        public static string Text(UiLight light, string reason, string kind = null)
        {
            if ((light != UiLight.Amber && light != UiLight.Red) || string.IsNullOrEmpty(reason)) return null;
            if (reason == "BackingUp" && kind != null && IsBarracks(kind)) return "Unit cap reached";
            return Words.TryGetValue(reason, out var words) ? words : null;
        }

        // FTT-483 (his orange lumber camps, 28 Nov): the words over a stopped or struggling building, in the world, with no hover or click.
        // A tower has its own ammo bar and EMPTY alarm, so it gets none; every other building with an amber or red lantern says why.
        public static string StoppedTag(UiLight light, string reason, string kind, bool isTower) => isTower ? null : Text(light, reason, kind);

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
