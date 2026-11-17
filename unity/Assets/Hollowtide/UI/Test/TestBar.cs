using System.Collections.Generic;

namespace Hollowtide.UI.Test
{
    // The UI test scene's bar: a fixture in content's shape (the game itself reads content/buildings.json and content/bar.json
    // through the bridge, 17 Nov). Levels, rings and costs are close to content; the real ones never come from here.
    public static class TestBar
    {
        public static List<BarGroup> Groups() => new List<BarGroup>
        {
            new BarGroup { id = "belts", label = "Belts" }, new BarGroup { id = "gather", label = "Gather" }, new BarGroup { id = "refine", label = "Refine" },
            new BarGroup { id = "store", label = "Store" }, new BarGroup { id = "towers", label = "Towers" }, new BarGroup { id = "walls", label = "Walls" },
            new BarGroup { id = "tools", label = "Tools" },
        };

        static BarEntry E(string name, string label, string group, string kind, int level, int ring, float cost, string shape = null, bool wall = false, bool gate = false)
            => new BarEntry { name = name, label = label, group = group, contentKind = kind, level = level, ring = ring, costSum = cost, shape = shape, wall = wall, gate = gate };

        public static List<BarEntry> Entries() => new List<BarEntry>
        {
            E("belt", "Belt", "belts", null, 1, 0, 1, "belt"), E("belt_junction", "Junction", "belts", null, 1, 0, 1, "junction"),
            E("belt_overflow", "Overflow junction", "belts", "merge", 1, 0, 1, "junction"), E("belt_water", "Water belt", "belts", null, 3, 1, 4, "belt"),
            E("lumber_camp", "Lumber camp", "gather", "extractor", 1, 0, 15), E("mine", "Mine", "gather", "extractor", 2, 0, 15),
            E("sawmill", "Sawmill", "refine", "refiner", 1, 0, 30), E("mason", "Mason", "refine", "refiner", 2, 0, 20), E("combiner", "Combiner", "refine", "refiner", 2, 0, 15),
            E("forge", "Iron forge", "refine", "refiner", 3, 1, 15),
            E("storehouse", "Storehouse", "store", "storehouse", 1, 0, 20), E("unloader", "Unloader", "store", "unloader", 1, 0, 12),
            E("arrow_tower", "Arrow tower", "towers", "tower", 1, 0, 10), E("ballista_mast", "Ballista", "towers", "tower", 1, 1, 40),
            E("catapult", "Catapult", "towers", "tower", 2, 2, 35), E("flame_tower", "Flame tower", "towers", "tower", 3, 1, 20),
            E("frost_tower", "Frost tower", "towers", "tower", 4, 1, 20), E("tesla_tower", "Lightning tower", "towers", "tower", 4, 2, 30),
            E("holy_tower", "Light tower", "towers", "tower", 5, 3, 35), E("barracks", "Barracks", "towers", "barracks", 3, 2, 50),
            E("palisade", "Wooden wall", "walls", null, 1, 0, 2, null, true), E("gate", "Gate", "walls", null, 1, 0, 10, null, true, true),
            E("stone", "Stone wall", "walls", null, 2, 0, 3, null, true), E("gate_stone", "Stone gate", "hidden", null, 2, 0, 5, null, true, true),
        };
    }
}
