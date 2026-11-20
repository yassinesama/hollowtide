namespace Hollowtide.Game
{
    /// <summary>
    /// The rules levels that gate this game's own tricks. World.Rules counts every level, the core's and these; the core's own are the
    /// World.Rules* numbers. A number is never reused and never renumbered: a game begun under a level keeps it.
    /// </summary>
    public static class GameRules
    {
        /// <summary>19 Nov: the siege engines, shooters that lobs at walls (GameEnemyKind.SiegeWalls, the core's Lobs trait).</summary>
        public const int RulesSiege = 55;
        /// <summary>19 Nov night: a siege engine pushes the fight forward (GameHooks.SiegePush.cs).</summary>
        public const int RulesSiegePush = 79;
        /// <summary>19 Nov night: an enemy throws junk onto the belts (GameHooks.Junk.cs).</summary>
        public const int RulesJunk = 86;
    }
}
