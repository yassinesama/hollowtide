using Hollowtide.Core;

namespace Hollowtide.Game
{
    // The rows of this game: each core kind with the numbers of this game's own tricks added. The content loader makes these, the hooks
    // (GameHooks*.cs) read them, and the core never does: it sees the general kind only.

    /// <summary>An enemy row of this game.</summary>
    public sealed class GameEnemyKind : EnemyKind
    {
        /// <summary>
        /// 19 Nov night, rules 86 (his pick, the Bone Clogger: "it throws skulls onto the belts as junk that blocks the cargo; a filter turns them
        /// aside"): content "throwsJunk": {"item", "everySeconds", "rangeTiles", "count"}. -1: throws none.
        /// </summary>
        [SaveAdded(26)] public int JunkItem = -1;
        [SaveAdded(26)] public float JunkEverySeconds, JunkRange;
        [SaveAdded(26)] public int JunkCount;
        /// <summary>19 Nov, rules 55 (the skeleton siege engine): a shooter that lobs at any wall or gate in reach, stone too, at full damage ("siegeWalls").</summary>
        [SaveAdded(23)] public bool SiegeWalls;
        /// <summary>19 Nov night, rules 79 (a siege engine pushes the fight forward): seconds it lobs from one spot before rolling on ("siegeHoldSeconds"), and how far each roll takes it, in metres ("siegeStepTiles").</summary>
        [SaveAdded(25)] public float SiegeHoldSeconds = 25f, SiegeStep = 6f;

        public override bool Lobs(int rules) => SiegeWalls && rules >= GameRules.RulesSiege;
    }

    /// <summary>The kind tables of this game.</summary>
    public sealed class GameTables : Tables
    {
        /// <summary>19 Nov night, rules 86: per item, junk (content "junk": true): no building takes it; at a belt's open end it falls off. Null: none.</summary>
        [SaveAdded(26)] public bool[] ItemJunk;

        /// <summary>This game's row of an enemy kind.</summary>
        public GameEnemyKind Enemy(int kind) => (GameEnemyKind)Enemies[kind];
    }
}
