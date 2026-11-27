using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Data tables handed to the World when it is created. Core never reads files: the game layer
    // turns its JSON into these tables. Every list is indexed by a small int (its kind index).

    public enum DamageKind { Physical = 0, Pierce = 1, Fire = 2, Frost = 3, Lightning = 4, Holy = 5, Rock = 6 }

    public static class DamageKinds
    {
        public const int Count = 7;
        static readonly string[] names = { "physical", "pierce", "fire", "frost", "lightning", "holy", "rock" };
        public static string Name(DamageKind k) => names[(int)k];
        public static bool TryParse(string s, out DamageKind k)
        {
            for (int i = 0; i < names.Length; i++) if (names[i] == s) { k = (DamageKind)i; return true; }
            k = DamageKind.Physical; return false;
        }
    }

    /// <summary>Status effects as bits, so an enemy can burn and be slowed at once.</summary>
    [Flags]
    public enum Effects : byte { None = 0, Burning = 1, Slowed = 2, Frozen = 4, Stunned = 8, Shocked = 16 }   // Shocked (rules 136): a stun of lightning damage, beside Stunned; World.ShockItem says the ammo

    /// <summary>What a hit adds on top of its damage.</summary>
    public enum OnHit : byte { None, Burn, Slow, Freeze, Stun }

    /// <summary>What an enemy goes for.</summary>
    public enum EnemyTarget : byte
    {
        Goal = 0,         // the building every enemy walks to
        Extractors = 1,   // the nearest extractor
        Units = 2,        // the nearest unit (the player's own character included)
        AnyBuilding = 3,  // the nearest building of any kind
        Nothing = 4,      // attacks nothing (a guard that only has to be killed)
        TowerOrRefiner = 5, // the nearest tower or maker (the bone archer, the second wave)
        Refiners = 6,       // the nearest maker (the carrion kite goes for one to dive on)
        LeastGuarded = 7,   // 19 Nov, rules 53 (the saboteur bat): the building, not a tower, with the fewest towers that shoot the sky in reach of it; the nearest of those
        Walls = 8, Stocks = 9,   // 23 Nov, rules 107 (the blue cape archer, "only the wall"): wall and gate pieces only, on its road to the goal; the goal at the end. Stocks (26 Nov, rules 133, the hoard rat): a storehouse holding stock, else a maker, else a gatherer, nearest first (World.StocksFirst)
    }

    /// <summary>How a tower or a unit picks between enemies in range.</summary>
    public enum TargetRule : byte { ClosestToGoal = 0, Strongest = 1, Weakest = 2, FlyersFirst = 3, Nearest = 4 }

    /// <summary>
    /// A price: parallel lists of item index and amount. Amounts may have decimals for prices per metre (0.5 wood a metre);
    /// what is charged is always a whole number, rounded up: a 7 m belt at 0.5 a metre costs 4.
    /// </summary>
    public sealed class Cost
    {
        public static readonly Cost Free = new Cost(new int[0], new float[0]);
        public readonly int[] Items;
        public readonly float[] Counts;
        public Cost(int[] items, float[] counts) { Items = items; Counts = counts; }
        public Cost(int[] items, int[] counts) { Items = items; Counts = new float[counts.Length]; for (int i = 0; i < counts.Length; i++) Counts[i] = counts[i]; }
        public bool IsFree => Items.Length == 0;

        /// <summary>How many of this item the price asks, rounded the way it is paid. 0 when it asks none.</summary>
        public int Count(int item)
        {
            int i = Array.IndexOf(Items, item);
            return i < 0 ? 0 : Charge(Counts[i], 1f);
        }

        /// <summary>Two prices added item by item (a building plus its stone upgrade).</summary>
        public static Cost Sum(Cost a, Cost b)
        {
            var items = new List<int>(a.Items); var counts = new List<float>(a.Counts);
            for (int i = 0; i < b.Items.Length; i++)
            {
                int at = items.IndexOf(b.Items[i]);
                if (at >= 0) counts[at] += b.Counts[i]; else { items.Add(b.Items[i]); counts.Add(b.Counts[i]); }
            }
            return new Cost(items.ToArray(), counts.ToArray());
        }

        /// <summary>The whole number charged for one item of this price at this scale (a length in metres, or 1).</summary>
        public static int Charge(float count, float scale) => (int)Math.Ceiling(count * scale - 1e-4);
    }

    /// <summary>An enemy kind's general numbers. A game with tricks of its own extends this class with their numbers; the core reads none of those.</summary>
    public partial class EnemyKind   // 26 Nov: the new monsters' fields are in EnemyKind.NewMonsters.cs
    {
        public string Name;
        public float Hp = 10, Speed = 3, Damage = 1, AttacksPerSecond = 1, Armor = 0;
        public float Radius = 0.4f, AttackRange = 1.0f;
        /// <summary>Weighs walls on its road and goes for the side that breaks soonest. Without it the walker takes the shortest way and breaks what stands on it.</summary>
        public bool SeeksWeakSpot;
        /// <summary>Seconds a melee swing is wound up before it lands (0: at once). An AttackWindup event marks the start.</summary>
        public float WindupSeconds;
        /// <summary>10 Nov, the bone archer: its only hit on buildings, FireArrowDamage every FireArrowEverySeconds (FireArrow event); between them it shoots units. 0: a plain shooter.</summary>
        public float FireArrowEverySeconds, FireArrowDamage;
        /// <summary>11 Nov evening: the archer stands still this long with the burning arrow drawn before it flies (FireArrowDraw event at the start). 0: it flies at once.</summary>
        public float FireArrowDrawSeconds;
        /// <summary>10 Nov, the shield husk: a fire hit burns its shield away for good (ShieldBurnt event).</summary>
        public bool ShieldBurns;
        /// <summary>10 Nov, the necromancer: every RaiseEverySeconds it raises every corpse within RaiseRadius as its enemy, full health. 0: never.</summary>
        public float RaiseEverySeconds, RaiseRadius;
        /// <summary>10 Nov, the necromancer bigger: every SummonEverySeconds it calls the next kind of Summons beside it (once each, in order, then no more). Empty: never.</summary>
        public int[] Summons = new int[0];
        public float SummonEverySeconds;
        /// <summary>26 Nov, rules 132: what the summons at the same place in Summons is given on top of its own row: its life, its hits and its walking
        /// pace times these (content: an entry's "life", "damage", "speed", 1 when left out). Read through SummonScale; null or short (a save before them): 1.</summary>
        [SaveAdded(35)] public float[] SummonLife, SummonDamage, SummonSpeed;
        /// <summary>The coefficient of the n-th summons in one of the three lists above; 1 when the list does not say.</summary>
        public static float SummonScale(float[] list, int n) => list != null && n >= 0 && n < list.Length ? list[n] : 1f;
        /// <summary>While one of these lives the clock does not move past the end of its phase (10 Nov, the necromancer holds the night).</summary>
        public bool HoldsPhase;
        /// <summary>25 Nov: with IgnitesOnTouch, a wall it sets alight burns at least this many seconds (content "touchBurnSeconds").</summary>
        [SaveAdded(29)] public float TouchBurnSeconds;
        public bool Flies, Ethereal;
        /// <summary>Crosses cliff edges anywhere (not rock, woods or water).</summary>
        public bool Climbs;
        /// <summary>For FreezesTowerSeconds: how close (metres) a tower's footprint must be for the cold to freeze it.</summary>
        public float FreezeAuraRadius = 3f;
        /// <summary>Stands still and never walks to the goal (a guard). Still fights what comes in range.</summary>
        public bool Stationary;
        /// <summary>Damage multiplier per damage kind (weakness times what the resistance lets through). 0 means immune.</summary>
        public readonly float[] DamageMultiplier = { 1, 1, 1, 1, 1, 1, 1 };
        /// <summary>This enemy keeps spawning another kind while it walks (a broodmother). -1 for none.</summary>
        public int SpawnsKind = -1;
        public float SpawnEverySeconds = 0;
        public int SpawnsCount = 1;
        /// <summary>What it goes for. When nothing of that sort is left, it goes for the goal.</summary>
        public EnemyTarget Targets = EnemyTarget.Goal;
        public bool AttacksNothing => Targets == EnemyTarget.Nothing;
        /// <summary>
        /// A breaker walks to the nearest wall or building it sees on its way and smashes it, then goes on.
        /// A walker (false) goes round, and only breaks something when there is no route at all.
        /// </summary>
        public bool Breaker;
        /// <summary>Walls that burn take fire damage over time while this enemy hits them.</summary>
        public bool IgnitesOnTouch;
        /// <summary>Damage per second a wall that burns takes once this enemy has set it alight.</summary>
        public float BurnPerSecondOnBuildings;
        /// <summary>A tower this enemy hits stops shooting for this many seconds.</summary>
        public float FreezesTowerSeconds;
        /// <summary>One enemy freezes a given tower only once (it remembers the last few towers it froze).</summary>
        public bool FreezeOncePerTower;
        /// <summary>
        /// A general trait: one of a game's few great enemies. It turns to what it hits, never staggers, outranks the crowd, is not stopped
        /// by a wall between it and a unit, leaves no body, counts as big for a trap, and its blows land on a wall by that wall kind's
        /// own share (WallKind.GreatTakes). False for a plain kind; a game's row says which of its kinds are.
        /// </summary>
        public virtual bool Great => false;
        /// <summary>A general trait: under this rules level, this kind blows up at its target (its Blast numbers). A game's row may gate it by a level.</summary>
        public virtual bool Blasts(int rules) => BlastRadius > 0;
        /// <summary>13 Nov: a sword hit does not stop its blow (heavy kinds: content sets it; bosses never stagger either).</summary>
        public bool NoStagger;
        /// <summary>25 Nov, rules 118: it ends its blow on a wall or building before it turns to one of our units, and turns only to one nearer (content "finishesBlow"; World.FinishBlow.cs).</summary>
        [SaveAdded(30)] public bool FinishesBlow;
        /// <summary>Leaps any wall piece whose kind is at or below this level instead of breaking it (0: never), taking LeapSeconds in the air.</summary>
        public int LeapsWallLevel;
        public float LeapSeconds = 1f;
        /// <summary>Killed (not by daylight), it leaves this many of that kind on its spot. -1: none.</summary>
        public int OnDeathKind = -1;
        public int OnDeathCount;
        /// <summary>
        /// The fire breath (DESIGN.md, 8 Nov): every BreathEverySeconds, once something stands in its cone, a cone BreathLength metres long and
        /// BreathHalfAngle degrees either side of its facing sets what burns alight for BreathBurnSeconds at BreathBurnPerSecond; what does not burn
        /// takes BreathStoneScale of that at once. 0 length: no breath.
        /// </summary>
        public float BreathEverySeconds, BreathLength, BreathHalfAngle, BreathBurnSeconds, BreathBurnPerSecond, BreathStoneScale;
        /// <summary>Units caught in the cone burn too (Yassine, 8 Nov): BreathUnitBurnPerSecond for BreathUnitBurnSeconds. 0 a second: fire does nothing to units.</summary>
        public float BreathUnitBurnSeconds, BreathUnitBurnPerSecond;
        /// <summary>The charge's line hit (Yassine, 8 Nov): every unit its body runs over is thrown ChargeThrow metres clear of its line, sideways. 0: the run goes through them.</summary>
        public float ChargeThrow;
        /// <summary>A shield (the shield husk, 8 Nov): a hit of a kind in ShieldBlocks (bits by DamageKind) from within ShieldArcDegrees of where it faces does nothing. 0: no shield.</summary>
        public float ShieldArcDegrees;
        public int ShieldBlocks;
        /// <summary>17 Nov (Yassine: "no enemy is fully immune"): the share of a blocked kind's hit the shield lets through from the front (content's shield "frontTakes"); 0 stops it all.</summary>
        [SaveAdded(10)] public float ShieldFrontTakes;
        /// <summary>17 Nov, right of way (rules 28): in a crowd a lower rank steps aside for a higher one. -1: 2 a boss, 1 a shield, 0 the rest (content's "rank").</summary>
        [SaveAdded(10)] public int Rank = -1;
        /// <summary>17 Nov: what a hit of any kind from behind the shield (outside its arc) takes, while the shield stands (content's shield "backTakes"); 1 as any hit.</summary>
        [SaveAdded(10)] public float ShieldBackTakes = 1f;
        /// <summary>
        /// Water (8 Nov): 0 land only; 1 also (the drowned: water and land alike); 2 only (the mire eel: it keeps to the water, crossing land only to
        /// reach it, to the shore tile nearest the core, then comes ashore and bites the first building it meets).
        /// </summary>
        public byte Swims;
        /// <summary>What one hit does to a building or wall when it differs from Damage (the bone archer, "damageToBuildings"); -1: Damage.</summary>
        public float DamageToBuildings = -1;
        /// <summary>17 Nov (content, archers on walls): what share of its hit a wall or gate takes ("wallDamageScale"; the bone archer's 0.25); 1: all.</summary>
        [SaveAdded(9)] public float WallDamageScale = 1f;
        /// <summary>17 Nov, rules 30: a hit below this many hit points is no hurt; such a target is not chosen (content "hurtFloor").</summary>
        [SaveAdded(12)] public float HurtFloor;
        /// <summary>18 Nov, rules 48 (the ram carrier): its blows on each wall kind (by Tables.Walls index) times this ("wallKindScale"); null: 1 for all.</summary>
        [SaveAdded(23)] public float[] WallKindScale;
        /// <summary>
        /// 19 Nov, rules 51 (the runner pile): it piles against a wall with its own kind, and once at least the wall kind's PileToClimb of them
        /// press on the same piece, the next to come climbs over it ("pileClimbs"), taking ClimbSeconds ("climbSeconds").
        /// </summary>
        [SaveAdded(23)] public bool PileClimbs;
        [SaveAdded(23)] public float ClimbSeconds = 1f;
        /// <summary>19 Nov, rules 52: building kinds (Tables.Buildings indexes) a shooter takes first when one is in reach ("prefers": ["ballista_mast"]); null none.</summary>
        [SaveAdded(23)] public int[] Prefers;
        /// <summary>
        /// 19 Nov, rules 54 (the exploder): at its target it lights a fuse of FuseSeconds ("fuseSeconds") instead of striking, then blows up:
        /// BlastDamage ("blastDamage") to buildings, belts and units and BlastWallDamage ("blastWallDamage") to walls within BlastRadius metres
        /// ("blastRadiusTiles"). 0 radius: no blast.
        /// </summary>
        [SaveAdded(23)] public float BlastRadius, BlastDamage, BlastWallDamage, FuseSeconds = 1f;
        /// <summary>
        /// A general trait: under this rules level, this kind is a shooter that lobs: at any wall or gate in reach, stone too, at full damage,
        /// over rock and cliffs, from wherever it stands. False for a plain kind; a game's row says which of its kinds do, and from which level.
        /// </summary>
        public virtual bool Lobs(int rules) => false;
        /// <summary>19 Nov night, rules 64: its blows on a construction times this, by the construction's material ("vsMaterial": {"wood", "stone", "iron"}); null 1.</summary>
        [SaveAdded(24)] public float[] VsMaterial;
        /// <summary>19 Nov night, rules 64: its flame sweeps this many degrees more across, side to side ("breathSweepDegrees"); 0 none.</summary>
        [SaveAdded(24)] public float BreathSweepDegrees; [SaveAdded(32)] public float BreathReachUpMetres;   // 26 Nov, rules 124: its flame reaches this many metres higher ground ("breathReachUpMetres", a tall breather); 0 its own floor only
        /// <summary>19 Nov night, rules 68 (Yassine via design: a siege engine throws a live small one): a live enemy of this kind within LoadReachTiles
        /// goes into its sling instead of its own shot ("throws": {"enemy", "loadReachTiles", "landDamage", "landRadiusTiles", "lifeLoss", "scatterTiles",
        /// "flightSeconds"}); -1 none. Landing costs the thrown one lifeLoss of its full life and deals landDamage around it.</summary>
        [SaveAdded(25)] public int ThrowsKind = -1;
        /// <summary>19 Nov night, rules 70 (the shield giant's bone club): its blow on a wall or building lands from this many metres off it ("clubReachTiles"
        /// in tiles); it stays a fighter on foot, not a shooter. 0: its body's reach only.</summary>
        [SaveAdded(25)] public float ClubReach;
        /// <summary>27 Nov, rules 144 (FTT-325, the shield giant: "they must not walk right next to each other but spread to cover the most ground"):
        /// on its way in it keeps this many metres from the others of its kind ("keepApartTiles" in tiles): one behind another of its kind closer
        /// than this waits (World.Pace.cs KeepsApart). 0: it does not.</summary>
        [SaveAdded(45)] public float KeepApart;
        [SaveAdded(25)] public float LoadReachTiles = 3f, ThrowLandDamage, ThrowLandRadiusTiles = 1.5f, ThrowLifeLoss = 0.5f, ThrowScatterTiles = 1.5f, ThrowFlightSeconds = 1.5f;
        /// <summary>19 Nov, rules 58: its class (content "class": swarm, flyer, archer, siege, armoured, shielded, giant), an index into Tables.EnemyClasses; -1 none.</summary>
        [SaveAdded(23)] public int Class = -1;
        /// <summary>
        /// The dive (the carrion kite, 8 Nov): every DiveEverySeconds, a belt (DiveBelts) or maker (DiveRefiners) within DiveReach loses up to DiveTakes
        /// items (ItemLost each). 0 seconds: no dive. A diver with no target of its own flies to the nearest maker.
        /// </summary>
        public float DiveEverySeconds;
        public int DiveTakes = 1;
        public bool DiveBelts, DiveRefiners;
        [SaveAdded(29)] public float DiveReach, DiveSight, EscortWaitSeconds;
        /// <summary>25 Nov, from the row: DiveReach and DiveSight, how far a diver takes and how far it looks for a belt or maker holding items (its "dives" "reachTiles", "sightTiles"); EscortWaitSeconds, how long a thrown one waits for its thrower (its thrower's "throws" "escortWaitSeconds"); Tramples, a walker that treads trees down ("tramples").</summary>
        [SaveAdded(29)] public bool Tramples;
        /// <summary>A ranged enemy's own projectile at buildings (the bone archer's boneArrow): it flies and the damage lands on arrival. Null: the hit lands at once.</summary>
        public ShotKind Shot;
        /// <summary>The crush: every SmashEverySeconds, once something is within SmashRadius metres of its centre, every unit there dies (SmashKillsUnits) and every wall piece and building there takes SmashDamage. 0: none.</summary>
        public float SmashEverySeconds, SmashRadius, SmashDamage;
        public bool SmashKillsUnits;
        /// <summary>The charge (the ox): a wall piece straight ahead within ChargeWithin metres sends it at ChargeSpeedScale times its pace; the hit deals ChargeDamage, then ChargeRecoverySeconds before the next. 0: none.</summary>
        public float ChargeWithin, ChargeSpeedScale = 2f, ChargeDamage, ChargeRecoverySeconds;
        /// <summary>17 Nov, rules 22 (Yassine: the ox "should charge his own ally, not caring about them"): what each enemy its charge runs over takes, once per charge ("chargeTrampleDamage"); 0: they are only thrown aside.</summary>
        [SaveAdded(9)] public float ChargeTrampleDamage;
        /// <summary>The run up: closer than this (metres) to the wall it charges, it first backs off this far, then runs (0: a run of at least a metre).</summary>
        public float ChargeBackOff;
        /// <summary>Never stops for a tower: it goes for units and the goal and walks round towers.</summary>
        public bool IgnoresTowers;
        /// <summary>
        /// 22 Nov, rules 98 (board hollowtide/necro-meteor: the player's own character should deal a boss most of its hurt): the share of a hit
        /// it takes by who dealt it (content "takes": {"towers", "units", "other", or a unit kind's name}; 1 by default): a tower; a unit (its
        /// kind's own share in TakesFromUnitKind when the row names it, else TakesFromUnits); anything else (a trap, a splash with no shooter).
        /// "onlyTowersHurt": units and other 0.
        /// </summary>
        [SaveAdded(28)] public float TakesFromTowers = 1f, TakesFromUnits = 1f, TakesFromOther = 1f;
        /// <summary>Per unit kind (Units index), its own share; NaN: TakesFromUnits. Null: none named.</summary>
        [SaveAdded(28)] public float[] TakesFromUnitKind;
        /// <summary>Only towers hurt it: shots from any unit (the player's own character too) do nothing (every unit's share and the other share 0).</summary>
        public bool OnlyTowersHurt => TakesFromUnits <= 0f && TakesFromOther <= 0f && (TakesFromUnitKind == null || Array.TrueForAll(TakesFromUnitKind, v => float.IsNaN(v) || v <= 0f));
    }

    /// <summary>One way of shooting: what flies, how hard it hits, how often.</summary>
    /// <summary>
    /// 17 Nov (design), the stake trap: a strip of 1 to MaxTiles tiles in a row on the ground or a road, paid per tile. Each enemy on foot that
    /// crosses it is impaled once (Damage, stopped StopSeconds) and uses a charge, a big one (a boss, or Radius at least BigRadius) BigCharges;
    /// spent, it is gone. A fire arrow burns it away over BurnSeconds. A shield pushes it ahead until it breaks on something of ours (PushDamage, once).
    /// Flyers and ghosts pass over it. Enemies do not stop for it or attack it.
    /// </summary>
    /// <summary>19 Nov night, rules 64: what a construction is made of (content "material"): wood burns, stone and iron do not.</summary>
    public static class Materials { public const byte Wood = 0, Stone = 1, Iron = 2; public static readonly string[] Names = { "wood", "stone", "iron" }; }

    public sealed class TrapKind
    {
        public string Name;
        /// <summary>19 Nov night, rules 64: its material ("material", wood when not written).</summary>
        [SaveAdded(24)] public byte Material;
        /// <summary>The cost of one tile.</summary>
        public Cost Cost;
        public int MaxTiles = 4, Charges = 8, BigCharges = 3, Level = 1;   // MaxTiles 0: no limit
        public float Damage = 20, StopSeconds = 0.6f, BurnSeconds = 4, PushDamage = 30, BigRadius = 0.8f;
        public DamageKind DamageKind = DamageKind.Pierce;
        /// <summary>The hit it deals, registered with the World's shots (DamageEnemy needs one).</summary>
        public ShotKind Shot;
    }

    public partial class ShotKind
    {
        /// <summary>Its place in the World's shot list, set when the World registers it.</summary>
        public int Index = -1;
        public int Projectile = -1;          // index in Tables.Projectiles; -1 means an instant melee hit
        public float Damage = 1;
        public float ShotsPerSecond = 1;
        /// <summary>Shots one item of this ammo gives (a log of wood is ten arrows). The opened item's shots wait in Building.Shots.</summary>
        public int ShotsPerItem = 1;

        /// <summary>A copy to vary (a tipped shot made from a plain one); not registered in any World yet.</summary>
        public ShotKind Copy() { var c = (ShotKind)MemberwiseClone(); c.Index = -1; return c; }
        /// <summary>
        /// Above 0: this feed is a store, not a hopper. Each item adds ShotsPerItem shots to Building.Shots (up to StoreMax); an item
        /// is refused when its shots would not fit. Nothing waits in the hopper.
        /// </summary>
        public int StoreMax;
        public DamageKind DamageKind = DamageKind.Physical;
        public OnHit Effect = OnHit.None;
        public float EffectSeconds = 2;
        /// <summary>Burn: damage per second (0 means half the hit's damage). Slow: the speed factor while slowed (0 means 0.5).</summary>
        public float EffectAmount;
        /// <summary>Ignores armour.</summary>
        public bool ArmorPierce;
        /// <summary>Radius of the splash around the impact, 0 for single target.</summary>
        public float Splash;
        /// <summary>22 Nov, rules 103: an enemy's splash sets the wooden things in it on fire (content "splashBurns").</summary>
        [SaveAdded(28)] public bool SplashBurns;
        /// <summary>How many more enemies the hit jumps to (a lightning arc).</summary>
        public int Chain;
        public float ChainRange; [SaveAdded(29)] public float PierceReach, PierceWidth, FullUpToFloor;   // 25 Nov, from the feed: "chainRangeTiles" (a chain), "pierceReachTiles" and "pierceWidthTiles" (a bolt that goes through), "fullUpToFloor" (with fullUpToHp)
        /// <summary>A bolt that goes on through (the ballista's iron bolt, 8 Nov): it hits this many in a line, the target and the nearest ones just behind it. 1: only the target.</summary>
        public int PierceCount = 1;
        /// <summary>19 Nov night, rules 73 (Yassine via design, the ballista): when above 0, a shot at a flyer goes through up to this many along its
        /// line, and a shot at one on the ground hits that one only ("pierceAir"); 0: PierceCount for both.</summary>
        [SaveAdded(25)] public int PierceAir;
        /// <summary>
        /// 19 Nov, rules 58 (his counter matrix, content the one source): this shot's damage times this, by the target's class (Tables.EnemyClasses
        /// index; "vs": {class: multiplier} on the tower, its feed, the trap or the unit; a class not listed 1). Null: 1 for all.
        /// From rules 58 it replaces the enemy's resist and weakTo.
        /// </summary>
        [NotSaved] public float[] Vs;   // rebuilt from content at every start (a state keeps no copy: old saves load)
        /// <summary>A skimming barrel (the harpoon pier, 8 Nov): its splash takes only what is in the water.</summary>
        public bool Skims;
        /// <summary>A rock ("fullUpToHp", 8 Nov evening): full damage to a target of up to this max health, above it damage times this over its max health, never under 4. 0: flat.</summary>
        public float FullUpToHp;
        /// <summary>When above 0, the shot is a cone: everything in range inside this angle is hit at once, no projectile flies.</summary>
        public float ConeDegrees;
        /// <summary>11 Nov night: a swing (a blade): its cone reaches only those on its own floor, and it says so with MeleeSwing.</summary>
        public bool Swing;
        /// <summary>Metres per second. 0 means the hit lands at once (a lightning arc, a pulse).</summary>
        public float ProjectileSpeed = 18f;
    }

    public sealed class UnitKind
    {
        public string Name;
        public float Hp = 50, Speed = 3, Range = 6, Radius = 0.4f;
        public bool HitsAir = true;
        /// <summary>What it takes of each damage kind (10 Nov: heavy armour takes a small share of arrows), by DamageKind; from content "resist" and "weakTo".</summary>
        public readonly float[] DamageMultiplier = { 1, 1, 1, 1, 1, 1, 1 };
        /// <summary>Enemies that walk into it stop and fight it (a soldier holding a gap).</summary>
        public bool Blocks;
        public ShotKind Shot = new ShotKind();
        /// <summary>How far it sees: the circle round it that is in sight while it lives.</summary>
        public float RevealRadius = 6;
    }

    /// <summary>Inputs to outputs over time. A unit recipe makes a unit instead of items.</summary>
    public sealed partial class Recipe
    {
        public int[] In = new int[0];
        public int[] InCount = new int[0];
        public int[] Out = new int[0];
        public int[] OutCount = new int[0];
        public int UnitKind = -1;
        public float Seconds = 1;

        public bool Uses(int item)
        {
            for (int i = 0; i < In.Length; i++) if (In[i] == item) return true;
            return false;
        }
    }

    public enum BuildingRole : byte
    {
        Plain = 0,       // nothing on the belt side
        Tower = 1,       // eats one hopper item per shot, the feed table says what it shoots
        Refiner = 2,     // recipes from inputs to outputs
        Extractor = 3,   // sits on a node and pulls its item out
        Storehouse = 4,  // every item that arrives joins the global pile
        Barracks = 5,    // unit recipes
        Sink = 6,        // takes listed items and keeps a count for the game layer to read (a fire you feed)
        Merge = 7,       // no hopper: takes the waiting item at the end of its input belts in turn and puts it on its output belt
        Unloader = 8,    // touches a store: takes its picked item from the global pile and puts it on its output belt
    }

    /// <summary>
    /// One step up a building's upgrade ladder, its row's "tiers" list in content (19 Nov night for the tower's plank tier; 20 Nov: the one
    /// ladder of every building, the stone and iron steps are entries of it). A step has a name, a price, and what the building is from
    /// then on: what a tower's rate, damage and reach are multiplied by (of its row's own numbers, not of the step before), its full
    /// health (Hp: that many; else HpScale: times what it had; both 0 keep it), what it is made of (Material: 0 keeps it), the model it
    /// is drawn with, and the level the game must have reached to take it (UnlockLevel: 0 none).
    /// </summary>
    public sealed partial class TowerTier
    {
        public string Name, Model;
        public Cost Cost;
        public float RateScale = 1f, DamageScale = 1f, Hp;
        public float RangeScale = 1f, HpScale; [SaveAdded(30)] public float StockScale; [SaveAdded(31)] public int StoreMax;   // 25 Nov, rules 119: the store times this, against the plain tower (0: plain); 26 Nov, rules 123: a store's StoreMax from this step on (0: the step before's)
        /// <summary>What the building is made of from this step on (Materials.Stone, Materials.Iron); 0: as before the step.</summary>
        public byte Material;
        public int UnlockLevel;
    }

    public partial class BuildingKind
    {
        /// <summary>The steps of this kind's upgrade ladder above the building as built, in order (null none); World.TierCount says how many a building has taken.</summary>
        [SaveAdded(26)] public TowerTier[] Tiers;
        public string Name;
        public BuildingRole Role;
        public Cost Cost = Cost.Free;
        public float Hp = 100, Size = 2; [SaveAdded(40)] public float Depth;   // 26 Nov: Size its width ("tiles"), Depth its length front to back ("depth", 0 for Size); World.Footprint.cs reads both
        /// <summary>Seconds a frame of it takes to rise (0: it stands at once). Taking it down takes half.</summary>
        public float BuildSeconds;
        /// <summary>The unlock level this kind needs (see World.UnlockLevel).</summary>
        public int Level = 1;
        /// <summary>At most this many on the map, frames and ruins counted (the barracks, 8 Nov: one). 0: no limit.</summary>
        public int MaxPerMap;
        /// <summary>23 Nov, rules 109 ("maxByLevel", the wood lever): at most this many at each fire level, index 0 being level 1, past its end the last; null: no cap.</summary>
        [SaveAdded(28)] public int[] MaxByLevel; [SaveAdded(30)] public int[] MaxByLevelOn;   // 25 Nov, rules 121 ("maxByLevelOn"): maxByLevel counts only those working these node kinds; null: all
        /// <summary>15 Nov (wood and plank one item): kept so old saves still know it, never built again (content "retired"; from rules level 14 refused, and a standing one passes what it takes straight through).</summary>
        [SaveAdded(3)] public bool Retired;
        /// <summary>The overflow junction (8 Nov night): every item goes out of its front (the side a maker gives from at its rotation); the other ways get items only when the front has no room.</summary>
        public bool Overflow;
        /// <summary>
        /// 17 Nov (Yassine: "come and click the lever"), the belt switch (content "switch": true, kind merge): everything goes out
        /// of its resting exit (its front, turned with R) while its lever stands, out of the other ways while the lever is pulled. Never overflows.
        /// </summary>
        [SaveAdded(11)] public bool Switch;
        /// <summary>17 Nov (Yassine: small belt blocks composed into circuits), the gate (content "beltGate"): out of its front only; open it passes everything, closed it takes nothing.</summary>
        [SaveAdded(13)] public bool BeltGate;
        /// <summary>18 Nov: a tower's family for the ember tree's boosts (content "family": arrows, siege, lightning), or null.</summary>
        [SaveAdded(15)] public string Family;
        /// <summary>18 Nov (Yassine: "I can't repair buildings"): the share of its build price a repair from no health at all costs (content "repairShare"); less hurt, less. Rules below 93 only: from 93 a repair costs the missing share of all it cost (World.Worth).</summary>
        [SaveAdded(21)] public float RepairShare;
        /// <summary>18 Nov (Yassine: the base has doors): the tiles of each side a belt links on, counted from 0 clockwise along the side
        /// (north side west to east, east side north to south, south side east to west, west side south to north); null: every tile.</summary>
        [SaveAdded(16)] public int[] DoorTiles;
        /// <summary>17 Nov, the filter (content "beltFilter"): in a line, everything goes straight through; the item chosen for it (SetFilter) turns out of its front (the yellow arrow, turned with R), or straight on when that way is missing or full.</summary>
        [SaveAdded(13)] public bool BeltFilter;
        /// <summary>17 Nov, the watcher (content "watcher"): a signal block. It watches the belt tile in front of it and is on once nothing has stood on
        /// or passed that tile for EmptySeconds (content "emptySeconds"), off as soon as an item is there. Signals go by touch (World.SignalOn).</summary>
        [SaveAdded(13)] public bool Watcher;
        [SaveAdded(13)] public float EmptySeconds;
        /// <summary>17 Nov, the lever (content "lever": true): a post the player pulls (PullLever); its rope drives every switch linked to it.</summary>
        [SaveAdded(11)] public bool Lever;
        /// <summary>Seconds a pull takes, once beside it (content "pullSeconds").</summary>
        [SaveAdded(11)] public float PullSeconds;
        /// <summary>The overflow junction's front at rotation 0, as a Sides bit (content's "front", south when absent); turned clockwise with the building.</summary>
        public int FrontSide = Sides.South;
        /// <summary>How far it sees: the circle round it that is in sight while it stands (a wreck sees nothing).</summary>
        public float RevealRadius = 6;
        // Tower
        public int HopperMax = 10; [SaveAdded(31)] public int StoreMax;   // 26 Nov, rules 123: a store holds its own stock of one thing, this many (0: the pile, as before)
        public float Range = 8;
        public float MinRange = 0;
        /// <summary>
        /// 17 Nov (the volley tower, "aim": "densest"): it aims at the enemy with the most others within its shot's splash, so its volley lands
        /// on the thickest group. An order (focus on one) still comes first.
        /// </summary>
        [SaveAdded(10)] public bool AimDensest;
        /// <summary>17 Nov: arrows drawn in one volley (the look only; the hit is the shot's splash, once per enemy). 0: not a volley tower.</summary>
        [SaveAdded(10)] public int VolleyArrows;
        public bool HitsAir = true;
        /// <summary>False for a tower that only shoots at flyers (the ballista mast, 8 Nov).</summary>
        public bool HitsGround = true;
        /// <summary>The harpoon pier (8 Nov): placed only across a shore, some tiles on land and some on lake or river water ("placement": "shore").</summary>
        public bool ShorePlacement;
        /// <summary>Aims only at swimmers while they are in the water (the harpoon pier, "hitsWaterOnly").</summary>
        public bool HitsWaterOnly;
        /// <summary>Walls within range get this many hit points back per second.</summary>
        public float WallRepairPerSecond;
        /// <summary>Indexed by item: what this tower shoots when fed that item, or null.</summary>
        public ShotKind[] FeedByItem;
        /// <summary>Items in the order the tower prefers to shoot them: it always fires the first one it holds. Empty means item order.</summary>
        public int[] FeedPriority = new int[0];
        // Refiner and barracks
        public Recipe[] Recipes = new Recipe[0];
        public int InputCap = 10;
        public int OutputCap = 10;
        /// <summary>
        /// 10 Nov, the barracks: it stocks enough of each item for QueueMax more units of the recipe that needs most of it, then refuses that item.
        /// ItemCaps[item] is that cap (null: InputCap for every item). QueueMax 0: not a barracks.
        /// </summary>
        public int[] ItemCaps;
        public int QueueMax;
        public int CapOf(int item) => ItemCaps != null && item >= 0 && item < ItemCaps.Length ? ItemCaps[item] : InputCap;
        // Extractor
        public float SecondsPerItem = 1;
        /// <summary>Above 0: the extractor works every node of its kind within this many metres of its centre, the nearest first, moving on by itself when one is bare.</summary>
        public float WorkRadius;
        /// <summary>The node kinds this extractor works (a lumber camp: woods; a mine: rock and ores). Null: any kind.</summary>
        public int[] NodeKinds;
        public bool Works(int nodeKind) => NodeKinds == null || Array.IndexOf(NodeKinds, nodeKind) >= 0;
        /// <summary>Above 0: with fewer nodes than this left in its circle, its light goes amber.</summary>
        public int FewNodes;
        /// <summary>Shows no light, whatever its role.</summary>
        public bool NoLight;
        // Sink
        public int[] Accepts = new int[0];
        public bool Removable = true;
        /// <summary>
        /// Sides where a belt may bring items in (InSides) or take them out (OutSides), as Sides bits at rotation 0.
        /// -1 means "not given": World picks the default for the role (see World.DefaultSides).
        /// </summary>
        public int InSides = -1, OutSides = -1;
    }

    /// <summary>The four sides of a building, as bits. North is +y. A rotation of 90 degrees turns north to east (clockwise seen from above).</summary>
    public static class Sides
    {
        public const int North = 1, East = 2, South = 4, West = 8, All = 15;
        public static readonly string[] Names = { "north", "east", "south", "west" };

        /// <summary>The bits turned by a rotation in degrees (0, 90, 180, 270).</summary>
        public static int Rotate(int bits, int rotation)
        {
            int steps = ((rotation / 90) % 4 + 4) % 4;
            for (int i = 0; i < steps; i++) bits = ((bits << 1) | (bits >> 3)) & All;
            return bits;
        }

        /// <summary>The side number (0 north, 1 east, 2 south, 3 west) of the lowest bit set, or -1.</summary>
        public static int FirstSide(int bits)
        {
            for (int i = 0; i < 4; i++) if ((bits & (1 << i)) != 0) return i;
            return -1;
        }

        /// <summary>The bit of one side name, or 0.</summary>
        public static int Parse(string name)
        {
            for (int i = 0; i < 4; i++) if (Names[i] == name) return 1 << i;
            return 0;
        }
    }

    /// <summary>One side of a building that takes (In) or gives (not In). Pos is the side's middle. Free when a tile beside it is still empty.</summary>
    public struct Socket
    {
        public Vec2 Pos;
        /// <summary>0 north, 1 east, 2 south, 3 west (after rotation). Name: Sides.Names[Side].</summary>
        public int Side;
        public bool In;
        public bool Free;
    }

    public class WallKind
    {
        public string Name;
        /// <summary>The unlock level this kind needs (see World.UnlockLevel).</summary>
        public int Level = 1;
        public Cost CostPerTile = Cost.Free;
        public Cost FixedCost = Cost.Free;
        public float BuildSeconds;
        public float Hp = 100;
        /// <summary>How many enemies may hit one edge of this kind at once; the rest wait. 0 means no limit.</summary>
        public int MaxAttackersPerEdge = 0;
        /// <summary>Belts may cross it (a gate).</summary>
        public bool BeltsCross;
        public bool Burns;
        /// <summary>The item that mends this wall by hand (its building material), or -1, and hit points per item.</summary>
        public int RepairItem = -1;
        public float RepairPerItem = 10f;
        /// <summary>Above 0 for a piece drawn on its own (a gate): one tile edge whatever the drag. 0 means a line of edges from point to point.</summary>
        public float FixedLength;
        /// <summary>A wall line of this kind: the gate kind laid in it over a belt, of its material (Tables.Walls index), or -1 for the plain gate.</summary>
        public int GateKind = -1;
        /// <summary>A gate: the gate kind Reinforce makes of it (the row's "upgradeTo"), or -1 at the top (8 Nov night).</summary>
        public int UpgradeTo = -1;
        /// <summary>15 Nov: kept so old saves still know it, never laid again (content "retired"; from rules level 14 its pieces become RetiredAs).</summary>
        [SaveAdded(3)] public bool Retired;
        /// <summary>A retired kind: the wall kind its standing pieces become from rules level 14 (the plank wall: the wooden wall, which took its numbers), or -1.</summary>
        [SaveAdded(3)] public int RetiredAs = -1;
        /// <summary>17 Nov, rules 30: the share of a shooter's hit this kind takes (content "arrowTakes"; stone takes less, so arrows wear it slowly).</summary>
        [SaveAdded(12)] public float ArrowTakes = 1f;
        /// <summary>18 Nov (the plank wall): how fast it burns, a share of the burn's hurt per second (content "burnRate", 1 by default).</summary>
        [SaveAdded(20)] public float BurnRate = 1f;
        /// <summary>18 Nov, rules 40: what restoring its ruin costs (content "ruinCostPerTile", a gate's "ruinCost"); null: its build price.</summary>
        [SaveAdded(20)] public Cost RuinCost;
        /// <summary>A general trait: the share this wall kind takes of a great enemy's hurt (EnemyKind.Great) and of a charge; 1 for a plain kind. A game's row gives its own.</summary>
        public virtual float GreatTakes => 1f;
        /// <summary>19 Nov, rules 51: how many pressing on a piece of this kind let the next one of a piling kind climb over ("pileToClimb"); 0 never.</summary>
        [SaveAdded(23)] public int PileToClimb;
        /// <summary>
        /// 19 Nov night, rules 61 (the pile redesign): how many rows deep a spot on a piece of this kind must be before those behind climb
        /// over ("climbRows", 3 when not written); BlocksClimbers ("blocksClimbers", the Ironbound wall): they climb the pile but cannot get over.
        /// </summary>
        [SaveAdded(23)] public int ClimbRows = 3; [SaveAdded(29)] public int PileMaxRows; [SaveAdded(29)] public float ClimbRetrySeconds;   // 25 Nov: rows a pile at a piece grows to ("pileMaxRows"); with BlocksClimbers, seconds before a stopped climber tries again ("climbRetrySeconds")
        /// <summary>19 Nov night, rules 64: its material ("material"; when not written, wood for one that burns, else stone).</summary>
        [SaveAdded(24)] public byte Material;
        [SaveAdded(23)] public bool BlocksClimbers;
        /// <summary>18 Nov: what the upgrade command pays to make a piece of the kind below into this kind (content "upgradeCostPerTile", a gate's "upgradeCost"); null: this kind's build price.</summary>
        [SaveAdded(20)] public Cost UpgradeCost;
    }

    public sealed partial class BeltSpec
    {
        public Cost CostPerTile = Cost.Free;
        public float Speed = 2f;
        public float Spacing = 0.6f;
        public float PieceHp = 30f;
        /// <summary>Seconds a frame takes to rise: a belt tile, a fork.</summary>
        public float BuildSeconds, SplitterBuildSeconds;
        public float SplitterHp = 60f;
        public Cost SplitterCost = Cost.Free;
        /// <summary>The tile that rides over another belt. Off, a line across a belt is refused.</summary>
        public bool BridgeAllowed;
        public Cost BridgeCost = Cost.Free;
        /// <summary>The water belt (8 Nov evening, "belts that go above water but more expensive"): laid only on lake or river water, plus the shore tile at each end; its own price per tile; walkers never cross on it.</summary>
        public bool WaterAllowed;
        public Cost WaterCost = Cost.Free;
        public int WaterLevel = 1;
        public float BridgeHp = 60f, BridgeBuildSeconds;
    }

    /// <summary>How many of each moving thing may exist at once. Fixed when the World is made.</summary>
    public sealed class Limits
    {
        public int MaxEnemies = 2000;
        public int MaxProjectiles = 3000;
        public int MaxBeltItems = 5000;
        public int MaxUnits = 200;
        public int MaxEvents = 4096;
        public int MaxBuildings = 2048;
        public int MaxBeltPieces = 8192;
        public int MaxSplitters = 1024;
        public int MaxWalls = 4096;
        [SaveAdded(10)] public int MaxTraps = 1024;
        /// <summary>Nodes and map markers. Wooded maps carry about 3100 trees (up to 5000 with more trees), so 8192.</summary>
        public int MaxStatics = 8192;
    }

    /// <summary>16 Nov: an enemy's form (Tables.FormValue). Moon numbers are the whole form on that night, not on top of the night's.</summary>
    public static class Forms { public const byte Day = 0, Night = 1, FullMoon = 2, BloodMoon = 3; }

    /// <summary>Every kind table of a game. A game with tables of its own extends this class; the core reads none of those.</summary>
    public partial class Tables
    {
        public readonly NameTable Items = new NameTable();
        public readonly NameTable Projectiles = new NameTable();
        public readonly NameTable NodeKinds = new NameTable();
        /// <summary>Node kinds that stand in the way (trees): the path cell under one is solid for every walker, unit and climber while it has anything left.</summary>
        public int[] BlockingNodeKinds = new int[0];
        /// <summary>14 Nov (Yassine): at most this many mines on one deposit (a node that is no tree); 0 no cap. limits.json minesPerDeposit, 4.</summary>
        [SaveAdded] public int MinesPerDeposit = 4;
        /// <summary>
        /// 16 Nov (Yassine: monsters no longer burn at dawn), from rules level 17: an enemy's form, by index Forms.Day, Night, FullMoon, BloodMoon
        /// (limits.json "enemyForms"): its speed, damage (to everything) and hit points at its coming out multiply its own; size is drawn only.
        /// Numbers, not arrays, so a save from before still matches the content.
        /// </summary>
        [SaveAdded(7)] public float DaySpeed = 1, DayDamage = 1, DayHp = 1, DaySize = 1, NightSpeed = 1, NightDamage = 1, NightHp = 1, NightSize = 1;
        [SaveAdded(7)] public float FullMoonSpeed = 1, FullMoonDamage = 1, FullMoonHp = 1, FullMoonSize = 1, BloodMoonSpeed = 1, BloodMoonDamage = 1, BloodMoonHp = 1, BloodMoonSize = 1;

        /// <summary>One form's number: what 0 speed, 1 damage, 2 hp, 3 size.</summary>
        public float FormValue(byte form, int what)
        {
            switch (form)
            {
                case Forms.Day: return what == 0 ? DaySpeed : what == 1 ? DayDamage : what == 2 ? DayHp : DaySize;
                case Forms.FullMoon: return what == 0 ? FullMoonSpeed : what == 1 ? FullMoonDamage : what == 2 ? FullMoonHp : FullMoonSize;
                case Forms.BloodMoon: return what == 0 ? BloodMoonSpeed : what == 1 ? BloodMoonDamage : what == 2 ? BloodMoonHp : BloodMoonSize;
                default: return what == 0 ? NightSpeed : what == 1 ? NightDamage : what == 2 ? NightHp : NightSize;
            }
        }
        /// <summary>14 Nov (Yassine): a deposit never runs out, the quarry too (limits.json depositsUnlimited, true for the game; a bare World keeps them finite); trees unchanged.</summary>
        [SaveAdded] public bool DepositsUnlimited;
        /// <summary>20 Nov (limits.json "trackStepPct"): a walker's step onto a map track tile, in percent of a step elsewhere (Grid.TrackStepPct); 100 none.</summary>
        [SaveAdded(27)] public int TrackStepPct = 100;
        /// <summary>20 Nov, rules 95 (limits.json "highGroundReachPct"): a tower's reach grows this many percent per step of ground it stands above its target (World.ReachTo).</summary>
        [SaveAdded(27)] public float HighGroundReachPct;
        public readonly List<EnemyKind> Enemies = new List<EnemyKind>();
        /// <summary>19 Nov night, rules 64: a wooden thing caught by fire burns down in this many seconds, whatever its size (limits "burnSecondsWood").</summary>
        [SaveAdded(24)] public float BurnSecondsWood;
        /// <summary>
        /// 20 Nov, rules 92 (his pick B, stone only; limits.json "rampSurchargeItem", "rampSurchargePct", "rampSurchargeMin"): a building over a
        /// ramp tile pays an extra in this one item (-1: no extra), RampSurchargePct percent of its whole price's count, rounded up, at least
        /// RampSurchargeMin (World.SlopeExtra).
        /// </summary>
        [SaveAdded(27)] public int RampSurchargeItem = -1;
        [SaveAdded(27)] public float RampSurchargePct = 20f;
        [SaveAdded(27)] public int RampSurchargeMin = 2;
        /// <summary>22 Nov, rules 101 (limits.json "nightWorkSlow"): how many times slower a repair, a rebuild and mending go at night (World.WorkSlow); 1 changes nothing.</summary>
        [SaveAdded(28)] public float NightWorkSlow = 1f;
        /// <summary>22 Nov, rules 102 (limits.json "rampSideStepMetres"): the highest step off a slope's side a walker or a belt takes, in metres; 0 keeps the sides shut.</summary>
        [SaveAdded(28)] public float RampSideStepMetres;
        [SaveAdded(28)] public float ShotFromMetres, ShotAimMetres, ShotArcPerMetre, ShotArcMaxMetres;   // 23 Nov, rules 112 (limits.json "enemyShotFromMetres", "enemyShotAimMetres", "enemyShotArcPerMetre", "enemyShotArcMaxMetres"): an enemy's arrow flies from this high above its shooter's ground to this high above its mark's, on World.ShotHeight's arc, and is shot only when that flight clears the ground all the way. The drawing flies it on the same arc.
        /// <summary>19 Nov, rules 58: the monster classes content names (enemies.json "class"), in order of first use.</summary>
        [NotSaved] public readonly List<string> EnemyClasses = new List<string>();   // from content at every start
        public readonly List<UnitKind> Units = new List<UnitKind>();
        public readonly List<BuildingKind> Buildings = new List<BuildingKind>();
        public readonly List<WallKind> Walls = new List<WallKind>();
        /// <summary>17 Nov: the stake traps (content's buildings with "kind": "trap").</summary>
        /// <remarks>Null until content has one: a save counts the content's objects, and an empty list would be one more than its saves hold.</remarks>
        [SaveAdded(10)] List<TrapKind> traps;
        static readonly List<TrapKind> NoTraps = new List<TrapKind>();
        public IReadOnlyList<TrapKind> Traps => traps ?? NoTraps;
        public void AddTrapKind(TrapKind k) => (traps ??= new List<TrapKind>()).Add(k);
        public int FindTrap(string name) { for (int i = 0; i < Traps.Count; i++) if (Traps[i].Name == name) return i; return -1; }
        public BeltSpec Belt = new BeltSpec();
        public Limits Limits = new Limits();

        /// <summary>
        /// Path cost per hit point of a wall or building in the way. Below 0 (the default) it is worked out per enemy kind as the time to break it:
        /// hit points over the kind's damage per second, weighed against the time it takes that kind to walk one cell.
        /// A fixed value (tests, tools) gives every walker the same cost.
        /// </summary>
        public float BlockerCostPerHp = -1f;

        public int FindEnemy(string name) { for (int i = 0; i < Enemies.Count; i++) if (Enemies[i].Name == name) return i; return -1; }
        public int FindUnit(string name) { for (int i = 0; i < Units.Count; i++) if (Units[i].Name == name) return i; return -1; }
        public int FindBuilding(string name) { for (int i = 0; i < Buildings.Count; i++) if (Buildings[i].Name == name) return i; return -1; }
        /// <summary>Per item, the unlock level it needs. Empty: every item is open.</summary>
        public int[] ItemLevel = new int[0];
        /// <summary>Per item: dug or cut, not made.</summary>
        public bool[] ItemRaw = new bool[0];
        /// <summary>15 Nov: the one item kept only for old saves (the plank, content "retired"), or -1: from rules level 14 every one of it turns into wood. A number, not an array, so a save from before still matches the content.</summary>
        [SaveAdded(3)] public int RetiredItem = -1;

        public int FindWall(string name) { for (int i = 0; i < Walls.Count; i++) if (Walls[i].Name == name) return i; return -1; }

        /// <summary>Makes every tower's feed table as long as the item list. Call once after all items are added.</summary>
        public void Seal()
        {
            foreach (var b in Buildings)
            {
                if (b.FeedByItem == null) b.FeedByItem = new ShotKind[Items.Count];
                else if (b.FeedByItem.Length < Items.Count) { var f = new ShotKind[Items.Count]; Array.Copy(b.FeedByItem, f, b.FeedByItem.Length); b.FeedByItem = f; }
            }
        }
    }
}
