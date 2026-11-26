namespace Hollowtide.UI
{
    // The two rules of a storehouse's halves (FTT-169, Codex's review). No Unity in here (make ui-check).
    public static class StoreHalfPlan
    {
        // What the take-out half loads: what THAT storehouse holds (its one item), else null (the picker asks). Never the global pile:
        // a store holding stone must ask stone even when the wood sits in another store.
        public static string OutItem(string held, int count) => count > 0 ? held : null;

        // A ruin or a frame still rising shows no half and offers no load or unload: the rules refuse both.
        public static bool ShowsHalves(bool wrecked, bool rising) => !wrecked && !rising;
    }
}
