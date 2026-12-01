#nullable enable
namespace Hollowtide.Game
{
    /// <summary>
    /// The rules levels that gate this game's own tricks. World.Rules counts every level, the core's and these; the core's own are the
    /// World.Rules* numbers. A number is never reused and never renumbered: a game begun under a level keeps it.
    /// </summary>
    public static class GameRules
    {
        /// <summary>Rules 165 (1 Dec, his words on the tutorial: "the runner in the tutorial are burning ... in the game, they come during the day and
        /// don't burn"): a monster a tutorial step sends by day walks by day as in the real game. Only a tutorial night still ends on a dawn that
        /// burns what is left (World.DawnBurns, on again at the step's "night").</summary>
        public const int RulesDayWaveWalks = 165;
        /// <summary>19 Nov: an enemy holds a dome over those near it (GameHooks.Domes.cs).</summary>
        public const int RulesDomes = 49;
        /// <summary>19 Nov night: a dome never pulls one back on its road.</summary>
        public const int RulesDomeAhead = 66;
        /// <summary>19 Nov night: domes shelter lane walkers too (the Range).</summary>
        public const int RulesLaneDomes = 89;
        /// <summary>19 Nov night: the holder is under its own dome; towers do not aim into a dome; a rock cracks it.</summary>
        public const int RulesDomeHolder = 90;
        /// <summary>19 Nov: the exploder lights a fuse at its target and blows up (the core's Blasts trait).</summary>
        public const int RulesExploder = 54;
        /// <summary>19 Nov night: "a boss is coming" from the dusk before its night (Sim.BossAlert.cs).</summary>
        public const int RulesBossAlert = 75;
        /// <summary>19 Nov: the siege engines, shooters that lobs at walls (GameEnemyKind.SiegeWalls, the core's Lobs trait).</summary>
        public const int RulesSiege = 55;
        /// <summary>19 Nov night: a siege engine pushes the fight forward (GameHooks.SiegePush.cs).</summary>
        public const int RulesSiegePush = 79;
        /// <summary>19 Nov night: an enemy throws junk onto the belts (GameHooks.Junk.cs).</summary>
        public const int RulesJunk = 86;
        /// <summary>24 Nov: walls by day only, no wall mended or put back at night (Sim.NightWalls.cs).</summary>
        public const int RulesNightWalls = 116;
    }
}
