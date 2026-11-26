#nullable enable
namespace Hollowtide.Core
{
    /// <summary>
    /// Rules 140 (FTT-286, his two gates game, 26 Nov: a junction right in front of a storehouse jammed the belt). Since rules 123 a storehouse
    /// takes and gives on every side, so a junction touching it read it as a feeder and never gave into it: every item stopped at the door.
    /// Between a junction and a building that takes on that side and gives with no fixed side, the items go in: the junction gives into the
    /// building, and the building gives out only onto belts drawn out of it, never into the touching junction.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>The building in this slot takes on this side and gives with no fixed side (a storehouse that holds a stock).</summary>
        bool TakesAndGivesFreely(int slot, int side) => GivesFreely(slot) && !IsJunction(slot) && TakesOn(slot, side);

        /// <summary>From rules 140: the junction in slot junction gives into this building on its side takerSide, though it gives there too.</summary>
        bool JunctionFeedsDoor(int junction, int taker, int takerSide) => Rules >= RulesStoreDoor && IsJunction(junction) && TakesAndGivesFreely(taker, takerSide);

        /// <summary>From rules 140: the building in slot giver does not give into the junction it touches on its side side (the junction feeds it).</summary>
        bool DoorKeepsFromJunction(int giver, int into, int side) => Rules >= RulesStoreDoor && IsJunction(into) && TakesAndGivesFreely(giver, side);
    }
}
