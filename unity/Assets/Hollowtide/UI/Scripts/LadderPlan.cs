using System.Collections.Generic;

namespace Hollowtide.UI
{
    // One step of a building's upgrade ladder, as the game's catalog has it (the bridge fills them, in ladder order): its name,
    // the material it turns the building into (the rules' word, "stone" or "iron"; null for a step that keeps the material, a
    // tower's tier), the core level it needs, and its price.
    public class UiStep
    {
        public string name, material;
        public int unlockLevel;
        public Dictionary<string, int> price = new Dictionary<string, int>();
    }

    // The upgrade ladder as the screens ask about it (20 Nov). The rules have ONE order for every step (UpgradeBuilding takes
    // the next one); the card has two buttons, Reinforce for a step that changes the material and Upgrade for a tier, so each
    // asks whether the next step is its own. No Unity in here (make ui-check).
    public static class LadderPlan
    {
        // The next step for a building made of this now (level 1 wood, 2 stone, 3 iron) that took this many tiers: the first step
        // it has not taken, walking the ladder in order. Null at the top, or when the kind has no ladder. A start set may hand out
        // stone before a tier was taken; the tier is then still the next step.
        public static UiStep Next(IList<UiStep> steps, int level, int tier)
        {
            if (steps == null) return null;
            int material = level - 1, plain = tier;
            foreach (var step in steps)
            {
                if (step.material != null && material > 0) material--;
                else if (step.material == null && plain > 0) plain--;
                else return step;
            }
            return null;
        }

        // Whether the next step changes the material (Reinforce's) or keeps it (a tier, Upgrade's); null at the top.
        public static bool? NextChangesMaterial(IList<UiStep> steps, int level, int tier)
        {
            var s = Next(steps, level, tier);
            return s == null ? (bool?)null : s.material != null;
        }

        // The first step that turns it into this material, null when the ladder has none.
        public static UiStep To(IList<UiStep> steps, string material)
        {
            if (steps != null) foreach (var s in steps) if (s.material == material) return s;
            return null;
        }
    }
}
