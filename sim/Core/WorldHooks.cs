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
        /// <summary>Each tick, once: after the units' turn, before the enemies'.</summary>
        public virtual void BeforeEnemies(World w, EventBuffer events) { }

        /// <summary>A tower looking for a target leaves this enemy out (its shot would do nothing to it).</summary>
        public virtual bool TowerSkips(World w, int slot, int towerSlot) => false;

        /// <summary>A tower with ammo and no focus set by the player: the enemy slot it takes before its usual pick, or -1.</summary>
        public virtual int FirstTarget(World w, in Building b, BuildingKind k, float range, int towerSlot) => -1;

        /// <summary>A shot lands here (before the world deals its damage).</summary>
        public virtual void ShotLands(World w, ShotKind shot, Vec2 at, int sourceId, EventBuffer events) { }

        /// <summary>A hit from this source on this enemy does nothing (it counts as shrugged off).</summary>
        public virtual bool StopsHit(World w, int slot, int sourceId) => false;

        /// <summary>
        /// An enemy on its road about to take its step along dir: the hook may turn it (dir). True: it holds this tick instead of stepping.
        /// </summary>
        public virtual bool HoldsStep(World w, int slot, EnemyKind k, Vec2 pos, ref Vec2 dir, float step, EventBuffer events) => false;

        /// <summary>A lane walker that keeps near another enemy (nearSlot), no further than keep metres ahead of it along the lane.</summary>
        public virtual bool KeepsNear(World w, int slot, out int nearSlot, out float keep) { nearSlot = -1; keep = 0f; return false; }

        /// <summary>A live enemy was picked up by a thrower: it is in the sling now, off the ground.</summary>
        public virtual void PickedUp(World w, int enemyId, int kind, Vec2 from, EventBuffer events) { }

        /// <summary>A "focus first" code the core does not know: whether it names this kind of enemy.</summary>
        public virtual bool FocusMatches(World w, int focus, EnemyKind k) => false;

        /// <summary>An enemy that raises the fallen has just raised some (count, within radius of pos).</summary>
        public virtual void Raised(World w, int slot, int count, float radius, Vec2 pos, EventBuffer events) { }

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
