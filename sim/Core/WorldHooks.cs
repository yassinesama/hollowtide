namespace Hollowtide.Core
{
    /// <summary>
    /// What a game adds to the world's tick: its own tricks, each called at a fixed point of the step. The core names none of them. A world
    /// with no game layer runs these plain hooks, which do nothing, so the core alone is a whole game of grid, belts, towers and walkers.
    ///
    /// A game makes one class of its own from this one, keeps the state of its tricks in it, and sets it on the world (World.Hooks) right
    /// after making it. The world's save takes that object along. A hook is handed the world at every call and keeps no reference to it.
    /// A hook must stay deterministic and allocate nothing in the steady state, as the step itself.
    /// </summary>
    public class WorldHooks
    {
        /// <summary>Each tick, for each live enemy that acts: after its own abilities, before it looks for something to fight.</summary>
        public virtual void EnemyActs(World w, int slot, EnemyKind k, Vec2 pos, EventBuffer events) { }

        /// <summary>
        /// Each tick, for each live enemy about to look for something to fight. True: it presses on along its road this tick and fights nothing
        /// on the way. acted: the hook did this enemy's whole turn itself (the world goes to the next one).
        /// </summary>
        public virtual bool PressesOn(World w, int slot, EnemyKind k, Vec2 pos, float reach, EventBuffer events, out bool acted) { acted = false; return false; }

        /// <summary>A thrower has just thrown one of its escorts.</summary>
        public virtual void AfterThrow(World w, int slot, EnemyKind k) { }

        /// <summary>No building takes this item: it rides its belt until something turns it aside, and at a belt's open end it falls off.</summary>
        public virtual bool NothingTakes(World w, int item) => false;

        /// <summary>An item nothing takes reached a belt's open end and fell off (the world removes it right after this call).</summary>
        public virtual void FellOffBelt(World w, int beltPieceId, int item, Vec2 pos, EventBuffer events) { }
    }
}
