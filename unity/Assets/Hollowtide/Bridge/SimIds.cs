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
        public static int Slot(int id) => Ids.Slot(id);
    }
}
