using System;

namespace Hollowtide.UI
{
    // The hero's ring (18 Nov, Yassine): towers within it fire faster, and his bow reaches the same ring. The numbers are content's
    // (world copies them into the catalog); a tower knows it is inside from the sim (UiBuilding.heroBoosted). No Unity in here.
    public static class HeroBoostPlan
    {
        public static string TowerLine(float pct) => pct > 0f ? "Boosted by the hero: fires " + Math.Round(pct) + " percent faster" : "Boosted by the hero: fires faster";
        public const string NotNear = "Outside the hero's ring";

        // The tower's shots a minute, without the hero then with him, when the sim's number includes the boost.
        public static string Rate(float now, float pct) =>
            pct > 0f ? Math.Round(now / (1f + pct / 100f)) + " then " + Math.Round(now) + "/min" : Math.Round(now) + "/min";

        public static string HeroLine(float radius, float pct) =>
            radius > 0f && pct > 0f ? "Towers within " + Math.Round(radius) + " m fire " + Math.Round(pct) + " percent faster; his bow reaches the same ring" : "Towers near the hero fire faster; his bow reaches the same ring";

        public static string RingWord(float radius) => radius > 0f ? "Ring " + Math.Round(radius) + " m" : "Hero ring";
    }
}
