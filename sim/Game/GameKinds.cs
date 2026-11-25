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
        [SaveAdded(25)] public float SiegeHoldSeconds, SiegeStep; [SaveAdded(29)] public float SiegeCloseShare;   // 25 Nov: a rolling engine comes on until the fire is within this share of its reach ("siegeCloseShare")

        /// <summary>
        /// 19 Nov, rules 49 (the shield husk's dome): while its shield stands it holds a dome this many metres round it ("domeRadiusTiles"); 0 none.
        /// Up to DomeCapacity others gather in it ("domeCapacity"), coming from DomeGather metres ("domeGatherTiles", 3 radii by default); while
        /// inside, a tower's shot does nothing to them unless that tower pierces domes.
        /// </summary>
        [SaveAdded(23)] public float DomeRadius, DomeGather;
        /// <summary>19 Nov night, rules 90: how long a crack keeps this kind's dome down (content "domeCrackSeconds", 3).</summary>
        [SaveAdded(26)] public float DomeCrackSeconds = 3f; [SaveAdded(29)] public int DomeBesideTiles; [SaveAdded(29)] public float DomeKeepIn;   // 25 Nov: tiles behind on its road a dome still counts as beside one ("domeBesideTiles"); the share of the radius a sheltering one keeps inside ("domeKeepIn")
        [SaveAdded(23)] public int DomeCapacity;

        /// <summary>The ring this row opens at (content "ring", 1 when not written). Kept for the catalog: the loader itself only drops rows above the run's ring.</summary>
        public int Ring = 1;
        /// <summary>A boss (content "boss"): the core's "great" enemy; the game announces it, counts it, and gives "focus first: boss".</summary>
        public bool Boss;

        public override bool Lobs(int rules) => SiegeWalls && rules >= GameRules.RulesSiege;
        public override bool Great => Boss;
        public override bool Blasts(int rules) => BlastRadius > 0 && rules >= GameRules.RulesExploder;   // rules 54: the exploder
    }

    /// <summary>A way of shooting of this game.</summary>
    public sealed class GameShotKind : ShotKind
    {
        /// <summary>19 Nov night, rules 90 (him: "it cracks it for like 3 seconds"): where this shot's splash touches a dome (its holder or its circle), the dome is down for the holder's DomeCrackSeconds (content "cracksDome").</summary>
        [SaveAdded(26)] public bool CracksDome;
        /// <summary>A tower feed: whether the row writes "shotsPerItem" and "damage" (the loader fills 1 when it does not; a card shows the number only when written).</summary>
        public bool WritesShotsPerItem, WritesDamage;
    }

    /// <summary>A wall row of this game.</summary>
    public sealed class GameWallKind : WallKind
    {
        /// <summary>18 Nov: the share of a boss's hurt this kind takes (content "bossTakes", 1 by default): an ox's charge, a boss's own blow and its wide hit.</summary>
        [SaveAdded(20)] public float BossTakes = 1f;
        /// <summary>The ring this row opens at (content "ring", 1 when not written).</summary>
        public int Ring = 1;

        public override float GreatTakes => BossTakes;
    }

    /// <summary>A building row of this game.</summary>
    public sealed class GameBuildingKind : BuildingKind
    {
        /// <summary>19 Nov, rules 49: its shots go through a dome and hurt those sheltering in it ("piercesDome"; the ballista mast).</summary>
        [SaveAdded(23)] public bool PiercesDome;
        /// <summary>The ring this row opens at (content "ring", 1 when not written).</summary>
        public int Ring = 1;
        /// <summary>The row's kind word as the loader took it (content "kind": tower, refiner, barracks, extractor, unloader, merge, storehouse, outpost, hearthfire; null: a plain building). Its Role is what the rules use.</summary>
        public string ContentKind;
        /// <summary>21 Nov: the tower's own "vs" (rules 58), a multiplier per monster class (Tables.EnemyClasses index), the fallback of each feed that writes none. Null: the row writes none.</summary>
        [NotSaved] public float[] Vs;   // rebuilt from content at every start, as ShotKind.Vs
    }

    /// <summary>What a belt row of buildings.json says of itself beside its prices (those are in Tables.Belt): belt, belt_water, belt_bridge have no kind of their own.</summary>
    public sealed class GameBeltRow
    {
        public int Ring = 1, Level = 1;
        public bool Retired;
    }

    /// <summary>The kind tables of this game.</summary>
    public sealed class GameTables : Tables
    {
        /// <summary>19 Nov night, rules 86: per item, junk (content "junk": true): no building takes it; at a belt's open end it falls off. Null: none.</summary>
        [SaveAdded(26)] public bool[] ItemJunk;

        /// <summary>Per item, the ring it opens at (content "ring", 1 when not written).</summary>
        public int[] ItemRing = new int[0];
        /// <summary>Per unit kind (Units index), the ring it opens at; the hero's is 1.</summary>
        public readonly System.Collections.Generic.List<int> UnitRing = new System.Collections.Generic.List<int>();
        /// <summary>The belt rows of buildings.json (null: the content has none): the belt, the belt over water, the belt bridge.</summary>
        public GameBeltRow BeltRow, BeltWaterRow, BeltBridgeRow;

        /// <summary>This game's row of an enemy kind.</summary>
        public GameEnemyKind Enemy(int kind) => (GameEnemyKind)Enemies[kind];

        /// <summary>This game's row of a building kind.</summary>
        public GameBuildingKind Building(int kind) => (GameBuildingKind)Buildings[kind];
    }
}
