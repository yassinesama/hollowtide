namespace Hollowtide.UI
{
    // The lever and the belt switch (17 Nov, sim bd0b9a4): the words on their cards and which junctions show a gold front.
    // A lever's Pull sends the hero to pull it; a click on a pulled lever puts it back. A rope ties one lever to a switch.
    // No Unity in here (make ui-check).
    public static class LeverPlan
    {
        public const string LinkHint = "Click a belt switch to tie it to this lever. Click the ground to stop.";
        public const string Link = "Tie to a switch", Cut = "Cut the rope";

        // Junctions with a side everything goes out of first: the overflow (set with R) and the switch (R turns its resting side).
        public static bool HasFront(string kind) => kind == "belt_overflow" || kind == "belt_switch";

        public static string PullLabel(bool pulled, bool heroGoing) => heroGoing ? "Hero on the way" : pulled ? "Push back" : "Pull";

        public static string LeverLine(bool pulled, int switches) =>
            (pulled ? "The lever is down" : "The lever is up") + ", " + (switches == 0 ? "tied to no switch" : switches == 1 ? "tied to 1 switch" : "tied to " + switches + " switches");

        public static string SwitchLine(int leverId) => leverId != 0 ? "Tied to a lever: pulling it turns this switch" : "No lever: tie one from a lever's card";
    }
}
