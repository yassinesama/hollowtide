#nullable enable

namespace Hollowtide.Core
{
    // 28 Nov, rules 153, FTT-422 (screens' guided wood game, seed 7: a lumber camp with two lines drawn out of it put every wood on one and none
    // on the line to the sawmill, so the sawmill starved and the chapter stopped a plank short). A building's ways out take turns: each tick it
    // tries them one after the other, and each try moves the turn on. From rules 149 a thing it made waits for its hand-over, and while it waits
    // every way is tried and refused, so the turn moved on by the number of ways each tick and always came back to the same way the moment the
    // thing could leave. Now a try with nothing that may leave yet ends the tick and leaves the turn where it is: the next thing goes down the
    // next way, as it did before hand-overs.
    public sealed partial class World
    {
        public const int RulesHeldTurn = 153;

        /// <summary>From rules 153: nothing this building holds may leave by way of its first lane yet (and its second lane holds nothing), so its turn stays put.</summary>
        bool TurnWaits(in Building b, int item, bool two) => Rules >= RulesHeldTurn && item < 0 && !two && !LaneTwoHolds(b);
    }
}
