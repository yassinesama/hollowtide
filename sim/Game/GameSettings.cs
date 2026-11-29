using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // The game layer's own settings, read from content: seasons, calendar, waves, roamers, the hero, the hearth's levels, tech.
    // ----- the game layer's own settings, read from content -----

    public sealed class SeasonConfig
    {
        public string Name;
        public float DayScale = 1, NightScale = 1, UnitSpeedScale = 1, WoodsRegrowPerMinute, BeltSpeedScale = 1;
        public bool WoodsRegrow, LakesFrozen;
        /// <summary>Scale on every node's regrowth this season (0: nothing grows back).</summary>
        public float RegrowMultiplier = 1;
    }

    public sealed class CalendarConfig
    {
        public float DaySeconds, DuskSeconds, NightSeconds;   // seasons.json, every one written
        public int NightsPerSeason = 3;
        /// <summary>
        /// 23 Nov, rules 108 (seasons.json "daySecondsByNight", "daySecondsAfterList"): the day before night n lasts DaySecondsByNight[n - 1]
        /// seconds; past the list's end it starts again (DaySecondsRepeat) or keeps its last length. Empty: DaySeconds times the season's dayScale.
        /// </summary>
        public readonly List<float> DaySecondsByNight = new List<float>();
        public bool DaySecondsRepeat;

        /// <summary>Rules 108: the length of the day before this night from the list (null with no list).</summary>
        public float? DaySecondsBefore(int night)
        {
            if (DaySecondsByNight.Count == 0) return null;
            int i = Math.Max(1, night) - 1;
            return DaySecondsByNight[DaySecondsRepeat ? i % DaySecondsByNight.Count : Math.Min(i, DaySecondsByNight.Count - 1)];
        }
        public readonly List<SeasonConfig> Seasons = new List<SeasonConfig>();
        public int TotalNights => NightsPerSeason * Math.Max(1, Seasons.Count);
    }

    /// <summary>One kind in a night's wave: how many, in how many groups, how far apart. Each group comes out whole, as a swarm.</summary>
    public sealed class WaveEntry
    {
        public int Enemy; public int Count; public int Groups = 1; public float SecondsApart;
        /// <summary>19 Nov, rules 52 (a wave is a composed attack): seconds after the wave starts before this row's first group comes out ("delaySeconds").</summary>
        [SaveAdded(23)] public float DelaySeconds;
        /// <summary>19 Nov, rules 52: the dome holder kind this row keeps under ("follows": "shield_husk"), -1 none.</summary>
        [SaveAdded(23)] public int Follows = -1;
        /// <summary>19 Nov night, rules 82 (content: "one runner every N seconds for the whole day"): a day row's trickle, a group of Count every this many seconds from its delay to the day's end; 0 none.</summary>
        [SaveAdded(25)] public float EverySeconds;
        /// <summary>
        /// 22 Nov, rules 96 (board hollowtide/runner-escort): when this row sets off, by its "leaves" word. "start" (or none): at once, at its own
        /// speed. "with": it keeps pace with one of the kind it follows until it is BreakOffTiles from the base ("breakOffTiles", 10 by default),
        /// it or that one attacks, or that one dies. "after": it waits where it came out until one of the kind it follows attacks or dies.
        /// </summary>
        [SaveAdded(28)] public float BreakOffTiles;
        [SaveAdded(28)] public bool LeavesAfter;
        /// <summary>The words of "leaves".</summary>
        public const string LeavesStart = "start", LeavesWith = "with", LeavesAfterWord = "after";
        /// <summary>The break-off distance when "with" writes none, in tiles.</summary>
        public const float DefaultBreakOffTiles = 10f;
    }

    /// <summary>
    /// 16 Nov ("afterLastNight", content e312358): with L the last listed night, night L+i repeats night L's byRift rows, counts times
    /// CountGrowth^i (rounded), enemy strength times StrengthGrowth^i on top of night L's. When i is a multiple of BossEvery the k-th boss comes
    /// (k from 0): BossPool[k mod size] on its rift, its hit points times its last hand made hpScale (1 if none) times BossHpGrowth to the
    /// number of times it has come since L (its first time counts 1).
    /// </summary>
    public sealed class AfterLastNight
    {
        public float CountGrowth, StrengthGrowth, BossHpGrowth;   // the map's afterLastNight block, every one written
        public int BossEvery;
        public readonly List<(int enemy, string rift)> BossPool = new List<(int, string)>();
    }

    public sealed class NightWaves
    {
        public int Night;
        public readonly List<WaveEntry> PerRift = new List<WaveEntry>();
        /// <summary>"total" instead of "perRift" (Yassine, 8 Nov evening): the counts are for the whole night, split over the open rifts as evenly as they go, the remainder to the first ones.</summary>
        public bool Total;
        public int Boss = -1;
        public int BossRift;
        /// <summary>16 Nov, the abbey: this night lasts at most this many seconds ("maxSeconds"); 0: the calendar's night.</summary>
        [SaveAdded(4)] public float MaxSeconds;
        /// <summary>16 Nov ("endsWhenClear"): the night ends once no enemy is alive and none is left to come. Every night already does (CalendarAfterStep); kept as read.</summary>
        [SaveAdded(4)] public bool EndsWhenClear;
        /// <summary>16 Nov, the abbey's wave design ("byRift": {"rift_a": [rows], ...}): each rift's own rows, counts for that rift's whole night. Null: the night uses perRift or total.</summary>
        [SaveAdded(4)] public List<(string rift, WaveEntry row)> ByRift;
        /// <summary>16 Nov ("bosses": [{"enemy", "rift", "hpScale"}]): more than one boss a night, each out of its rift, its hit points times hpScale. Null: none past "boss".</summary>
        [SaveAdded(4)] public List<(int enemy, string rift, float hpScale)> Bosses;
        /// <summary>16 Nov (Yassine: "waves of monsters don't stop coming from the rift, during the day and the night"): the day before this night, each rift's rows ("day": {"byRift": ...}), whole day counts, groups spread over the day. Null: none.</summary>
        [SaveAdded(8)] public List<(string rift, WaveEntry row)> Day;
        /// <summary>29 Nov (his year 2 hard mode): this night's own strength ("strength"), times the nightlyStrength product: a monster's life and hits. 0: none.</summary>
        [SaveAdded(54)] public float Strength;
    }

    public sealed class WavesConfig
    {
        public float NightlyGrowth = 1.2f;
        /// <summary>Every enemy spawned on night n has hp and hits times this to the power n minus 1, bosses too (8 Nov night). 1: no change.</summary>
        public float NightlyStrength = 1f;
        /// <summary>10 Nov, the valley: on a map with two rifts or more, one rift sends each night (picked at dusk, never the same three nights running); a boss night opens them all.</summary>
        public bool OneRiftPerNight;
        /// <summary>10 Nov: a few enemies kept near each rift by day ("roamers": [{enemy, count, rift, radiusTiles}]).</summary>
        public readonly List<RoamerGroup> Roamers = new List<RoamerGroup>();
        public readonly List<NightWaves> Nights = new List<NightWaves>();
        /// <summary>16 Nov, the abbey without end ("afterLastNight"): how the nights past the last listed one grow. Null: the old nightlyGrowth on per rift rows.</summary>
        [SaveAdded(6)] public AfterLastNight AfterLast;
        /// <summary>A map's few enemies by day. Null: none.</summary>
        public DayTrickle Day;
    }

    /// <summary>Count enemies of kind Enemy kept by day within Radius metres of rift Rift (its index in the map's list).</summary>
    public sealed class RoamerGroup { public int Enemy, Count, Rift; public float Radius; }

    /// <summary>From day FromNight on, every EverySeconds of daylight Count enemies walk out of an open rift, spared by the light.</summary>
    public sealed class DayTrickle
    {
        public int Enemy, Count = 1, FromNight = 1;
        public float EverySeconds = 60;
    }

    public sealed class HeroConfig
    {
        public float Speed = 6, Hp = 150, AuraRadius = 6, AuraSpeedBonus = 0.5f;
        public int StackMax = 10; [SaveAdded(29)] public float RecallSeconds, WorkReach, WallReach, LootReach;   // 25 Nov, hero.json: "recallSeconds", "workReachTiles", "wallReachTiles", "lootReachTiles"
        public float BowDamage = 10, BowRange = 9, BowShotsPerSecond = 1;
        public DamageKind BowDamageKind = DamageKind.Pierce;
        public float SwordDamage = 25, SwordRange = 1.8f, SwordHitsPerSecond = 1.2f;
        /// <summary>11 Nov night: the sword swings through an arc this wide in front of him and hits every enemy on his floor inside it (0: one enemy, as before).</summary>
        public float SwordArcDegrees = 120;
        /// <summary>13 Nov: seconds an enemy hit by the sword cannot strike (its wind-up is dropped); 0 turns the stagger off.</summary>
        public float SwordStaggerSeconds = 0.5f;
        public DamageKind SwordDamageKind = DamageKind.Physical;
        public float GatherSecondsPerItem = 1, LoadSecondsPerItem = 0.2f, RevealRadius = 10, RespawnSeconds = 20;
        /// <summary>How far from the hero things are built and taken down; 0 anywhere.</summary>
        public float BuildRadius;
        /// <summary>14 Nov (Yassine: "the zone of building of the hero during the night should be very small, like his range of bow"): the build
        /// circle round the hero at night (hero.json nightBuildRadius, the bow's range when absent; 0: the day's circle at night too).</summary>
        [Hollowtide.Core.SaveAdded] public float NightBuildRadius;
        /// <summary>14 Nov (Yassine): in winter the circle by day too (hero.json winterBuildRadius, the night's when absent; 0: the day's circle in winter).</summary>
        [Hollowtide.Core.SaveAdded] public float WinterBuildRadius;
        /// <summary>17 Nov, rules 25: from the first of this season on (hero.json nightShrinkFrom, "winter"), the night's build range shrinks from the day's to nightBuildRadius.</summary>
        [Hollowtide.Core.SaveAdded(9)] public string NightShrinkFrom = "winter";
        /// <summary>Over these first seconds of the night (hero.json nightShrinkSeconds); 0: the whole night (its cap).</summary>
        [Hollowtide.Core.SaveAdded(9)] public float NightShrinkSeconds;
    }

    public sealed class HearthfireLevel { public int Level; public int WoodToReach; public List<(int item, int count)> ToNext = new List<(int, int)>(); public int UnitCap; public float RevealRadius; public float HealPerSecondByDay; }

    /// <summary>Everything Sim.Create needs, built from a ContentSet: Core tables plus this game's settings.</summary>
    /// <summary>
    /// One technology of the ember tree (tech.json): bought with one ember, in its column a tier at a time (tier 2 needs every tier 1 of its column).
    /// Effect is one of TechEffects; Amount its number (a percent, metres, a total or a multiplier, as the effect says).
    /// </summary>
    public sealed class TechKind
    {
        public string Id, Column, Name, Line, Icon, Effect; public int Tier; public float Amount;
        /// <summary>18 Nov, the tree (docs/tech-tree.md): its branch (hero, towers, economy, fortress; null: an old column row, bought tier by tier),
        /// embers it costs, rows to buy first, a fork whose side picked must be bought whole first, its own fork and side (buying one side
        /// locks the others), the tower family an effect is for (null: every tower) and the wall material (null: both).</summary>
        [SaveAdded(15)] public string Branch, RequiresSideOf, Fork, Side, Family, Material;
        [SaveAdded(15)] public int Cost = 1;
        [SaveAdded(15)] public string[] Requires;
    }

    public static class TechEffects
    {
        public const string ArrowDamagePct = "arrowDamagePct", TowerRangeAdd = "towerRangeAdd", TowerReloadPct = "towerReloadPct", BallistaBoltsPerShot = "ballistaBoltsPerShot",
            HeroCarry = "heroCarry", HeroSpeedPct = "heroSpeedPct", HeroBowDamageMul = "heroBowDamageMul", HeroRespawnMul = "heroRespawnMul",
            RefinerSpeedPct = "refinerSpeedPct", MineSpeedPct = "mineSpeedPct", TreeRegrowMul = "treeRegrowMul", BeltSpeedPct = "beltSpeedPct", CatapultLeadShot = "catapultLeadShot",
            // 18 Nov, the tree (docs/tech-tree.md)
            TowerDamagePct = "towerDamagePct", NightBuildRadius = "nightBuildRadius", HeroBowRange = "heroBowRange", HeroBowArrows = "heroBowArrows", HeroAxeReach = "heroAxeReach",
            HeroAxeArcDegrees = "heroAxeArcDegrees", HeroAxeStunSeconds = "heroAxeStunSeconds", MarkAndCleave = "markAndCleave", VolleyRadius = "volleyRadius", ArrowsIgnite = "arrowsIgnite",
            BlastRadius = "blastRadius", RockSplits = "rockSplits", ChainJumps = "chainJumps", BoltStunSeconds = "boltStunSeconds", FlyersFirst = "flyersFirst",
            BuildCostPct = "buildCostPct", AmmoDayMul = "ammoDayMul", AmmoNightMul = "ammoNightMul", Boneworks = "boneworks", RepairPct = "repairPct", WallHpPct = "wallHpPct",
            GateHpPct = "gateHpPct", WallAttackers = "wallAttackers", TrapCharges = "trapCharges", TrapStopSeconds = "trapStopSeconds", TrapPushDamage = "trapPushDamage", BlueprintDawn = "blueprintDawn";
        /// <summary>18 Nov (ui): the effects the sim applies today; the rest of All are read and do nothing yet ("coming soon" on the tree).</summary>
        public static readonly string[] Live = { ArrowDamagePct, TowerRangeAdd, TowerReloadPct, BallistaBoltsPerShot, HeroCarry, HeroSpeedPct, HeroBowDamageMul, HeroRespawnMul, RefinerSpeedPct, MineSpeedPct,
            TreeRegrowMul, BeltSpeedPct, CatapultLeadShot, TowerDamagePct, NightBuildRadius, HeroBowRange, HeroAxeReach };
        public static readonly string[] All = { ArrowDamagePct, TowerRangeAdd, TowerReloadPct, BallistaBoltsPerShot, HeroCarry, HeroSpeedPct, HeroBowDamageMul, HeroRespawnMul, RefinerSpeedPct, MineSpeedPct, TreeRegrowMul, BeltSpeedPct, CatapultLeadShot,
            TowerDamagePct, NightBuildRadius, HeroBowRange, HeroBowArrows, HeroAxeReach, HeroAxeArcDegrees, HeroAxeStunSeconds, MarkAndCleave, VolleyRadius, ArrowsIgnite, BlastRadius, RockSplits,
            ChainJumps, BoltStunSeconds, FlyersFirst, BuildCostPct, AmmoDayMul, AmmoNightMul, Boneworks, RepairPct, WallHpPct, GateHpPct, WallAttackers, TrapCharges, TrapStopSeconds, TrapPushDamage, BlueprintDawn };
    }
}
