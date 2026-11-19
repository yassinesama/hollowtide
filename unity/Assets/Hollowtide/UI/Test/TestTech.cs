using System.Collections.Generic;

namespace Hollowtide.UI.Test
{
    // Twelve stand-in technologies for the shot run and the checks only (19 Nov, one source rule: the game's techs come from
    // content/tech.json through the bridge, never from the UI).
    public static class TestTech
    {
        public static List<TechRow> Rows() => new List<TechRow>
        {
            new TechRow("sharp_arrows", "Towers", 1, "Sharp arrows", "Arrows and bolts hit 25 percent harder."),
            new TechRow("long_sight", "Towers", 2, "Long sight", "Every tower sees 2 m further."),
            new TechRow("fast_cranks", "Towers", 3, "Fast cranks", "Every tower reloads 20 percent faster."),
            new TechRow("twin_bolts", "Towers", 4, "Twin bolts", "The ballista mast fires two bolts a shot."),
            new TechRow("big_pack", "Hero", 1, "Big pack", "The hero carries 15 instead of 10."),
            new TechRow("quick_boots", "Hero", 2, "Quick boots", "The hero walks 25 percent faster."),
            new TechRow("hunters_bow", "Hero", 3, "Hunter's bow", "The hero's bow hits twice as hard."),
            new TechRow("second_wind", "Hero", 4, "Second wind", "The hero comes back from death twice as fast."),
            new TechRow("sharp_saws", "Works", 1, "Sharp saws", "Refiners work 20 percent faster."),
            new TechRow("deep_picks", "Works", 2, "Deep picks", "Mines dig 25 percent faster."),
            new TechRow("green_shoots", "Works", 3, "Green shoots", "Trees grow back twice as fast."),
            new TechRow("quick_belts", "Works", 4, "Quick belts", "Belts run 25 percent faster."),
        };
    }
}
