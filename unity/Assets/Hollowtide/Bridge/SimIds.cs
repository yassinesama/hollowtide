using Hollowtide.Core;

namespace Hollowtide.Bridge
{
    // What an id in an event means, for the World, which does not reference the sim: the sim's own
    // layout (Hollowtide.Core.Ids), never a copy of its bit sums.
    public static class SimIds
    {
        public static bool IsEnemy(int id) => Ids.Kind(id) == Ids.KindEnemy;
        public static bool IsUnit(int id) => Ids.Kind(id) == Ids.KindUnit;
        public static bool IsWall(int id) => Ids.Kind(id) == Ids.KindWall;
        public static bool IsBuilding(int id) => Ids.Kind(id) == Ids.KindBuilding;
        public static int Slot(int id) => Ids.Slot(id);
        // An enemy's id from its snapshot slot and generation, the same as the sim's events carry.
        public static int Enemy(int slot, int generation) => Ids.Make(generation, Ids.KindEnemy, slot);
        public static int Unit(int slot, int generation) => Ids.Make(generation, Ids.KindUnit, slot);
    }
}
