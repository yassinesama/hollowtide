namespace Hollowtide.UI
{
    // Building levels (17 Nov, sim 2a5a84f5): 1 wood, 2 stone, 3 iron. The same UpgradeBuilding goes 1 to 2 to 3, the answer's
    // cost is the next level's price, and "top_level" says it cannot go higher. No Unity in here (make ui-check).
    public static class TowerLevelPlan
    {
        // The level the card trusts: the sim's, or 2 when only the old stone flag says so.
        public static int Level(int level, bool stone) => stone && level < 2 ? 2 : level < 1 ? 1 : level > 3 ? 3 : level;

        public static string Line(int level, bool stone)
        {
            int l = Level(level, stone);
            return l == 3 ? "Iron, level 3. " : l == 2 ? "Stone, level 2. " : "";
        }

        public static string UpLabel(int level) => level >= 2 ? "Reinforce to iron" : "Reinforce to stone";
    }
}
