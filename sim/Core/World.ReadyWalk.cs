#nullable enable
namespace Hollowtide.Core
{
    // 20 Nov: the walk over the buildings that are Ready, for the production and tower steps, allocation free.
    public sealed partial class World
    {
        /// <summary>20 Nov: the slots of the buildings Ready now, in slot order (the production and tower steps walk them). A struct: no allocation per tick.</summary>
        ReadyWalk ReadySlots() => new ReadyWalk(this);

        /// <summary>The walk ReadySlots gives to foreach: each slot is tested as it is reached, as the plain loop did.</summary>
        struct ReadyWalk
        {
            readonly World world;
            int slot;
            public ReadyWalk(World world) { this.world = world; slot = -1; }
            public ReadyWalk GetEnumerator() => this;
            public int Current => slot;
            public bool MoveNext()
            {
                while (++slot < world.Buildings.High) if (world.Ready(slot)) return true;
                return false;
            }
        }
    }
}
