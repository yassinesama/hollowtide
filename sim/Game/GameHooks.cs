using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// This game's own tricks, plugged into the world at its hook points (Core/WorldHooks.cs). One file per trick (GameHooks.Junk.cs, ...),
    /// each with its own state; the state is saved with the world. Every method is handed the world: no reference to it is kept here.
    /// </summary>
    public sealed partial class GameHooks : WorldHooks
    {
        public override void EnemyActs(World w, int slot, EnemyKind kind, Vec2 pos, EventBuffer events)
        {
            if (!(kind is GameEnemyKind k)) return;
            if (k.JunkItem >= 0 && w.Rules >= GameRules.RulesJunk) ThrowJunk(w, slot, k, pos, events);   // rules 86: the Bone Clogger
        }
    }
}
