namespace Hollowtide.UI
{
    // The storehouse halves' two rules (FTT-169, Codex's review), a nested part of HeroControls and not a class of their own.
    // This file has no Unity in it, so make ui-check compiles it alone.
    public partial class HeroControls
    {
        public static class StoreHalves
        {
            // What the take-out half loads: what THAT storehouse holds (its one item), else null (the picker asks). Never the global
            // pile: a store holding stone must ask stone even when the wood sits in another store.
            public static string OutItem(string held, int count) => count > 0 ? held : null;

            // A ruin or a frame still rising shows no half and offers no load or unload: the rules refuse both.
            public static bool ShowsHalves(bool wrecked, bool rising) => !wrecked && !rising;

            // Why a right click on a storehouse sends nothing: "wrecked" or "busy" (still rising), else null (it may go on).
            public static string Refusal(bool wrecked, bool rising) => wrecked ? "wrecked" : rising ? "busy" : null;
        }
    }
}
