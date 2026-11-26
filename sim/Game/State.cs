using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed class Clock
    {
        public int Tick;
        /// <summary>Day number, 1 to the last night. Night n belongs to day n.</summary>
        public int Day;
        public Phase Phase;
        /// <summary>The rift (index in the map's list) that sends tonight on a oneRiftPerNight map, from dusk to dawn; -1 every open rift.</summary>
        public int ActiveRift = -1;
        /// <summary>The night's time is up but a necromancer still lives, so dawn waits until he dies (SecondsLeftInPhase stays 0).</summary>
        public bool NightHeld;
        public float SecondsLeftInPhase;
        public int SeasonIndex;
        public string Season;
        public int Speed;
        public int TotalNights;
        /// <summary>16 Nov: the moon of the night under way, else of the coming night: Forms.Night (none), FullMoon or BloodMoon.</summary>
        [SaveAdded(7)] public byte Moon;
        /// <summary>19 Nov night, rules 75: the boss's enemy kind the night under way or the coming one (from dusk) brings, -1 none; set at dusk or when one appears, cleared at dawn.</summary>
        [SaveAdded(25)] public int BossComing = -1;
        /// <summary>19 Nov night: day 1 is held by the opening's steps (no clock: SecondsLeftInPhase does not run); the screen hides the day's clock.</summary>
        [SaveAdded(26)] public bool DayHeld;
    }

    public sealed class HearthfireView
    {
        public int Id;
        public Vec2 Pos;
        public int Level;
        public int MaxLevel;
        public int UnitCap;
        public bool Lit;
        /// <summary>Hit points of the ring around it. At 0 it goes out and the run is lost.</summary>
        public float Hp, MaxHp;
        /// <summary>What the next level costs, one line per item (empty at the top level), paid from the pile by GrowHearthfire. Reused: copy to keep.</summary>
        public readonly List<CoreBillLine> Bill = new List<CoreBillLine>();
        /// <summary>Wood in the pile toward the next level (capped at what it asks), and how much GrowHearthfire spends for it (0 at the top).</summary>
        public int WoodFed, WoodToNext;
        public float RevealRadius;
    }

    /// <summary>One thing on fire this tick (a dragon's breath, a burning walker's touch). Thing: 0 wall piece, 1 building, 2 belt tile, 3 unit.</summary>
    public struct BurningView
    {
        public int Id;
        public byte Thing;
        public Vec2 Pos;
        /// <summary>Half its width in metres: half a tile for a wall piece or belt tile, the footprint's half for a building.</summary>
        public float HalfWidth;
        public float SecondsLeft, DamagePerSecond;
    }

    /// <summary>Where the swarm will walk from one rift. Known false: the rift was never seen, so a screen that hides it hides this too.</summary>
    public sealed class EnemyRoadView
    {
        public int RiftId;
        public bool Open, Known;
        /// <summary>Tile centres from the rift to the core, in walking order. It runs through a wall when breaking it is quicker. Empty when no way leads there.</summary>
        public readonly List<Vec2> Points = new List<Vec2>(512);
    }

    /// <summary>One kind of enemy the coming night sends.</summary>
    public sealed class NightGroup
    {
        public int Enemy;
        public string Kind;
        /// <summary>How many come in all, over every open rift.</summary>
        public int Count;
        /// <summary>The batches each rift splits them into, and the seconds between two batches.</summary>
        public int Groups;
        public float SecondsApart;
        public bool Boss;
    }

    /// <summary>One ammo a tower holds: its item, and how many shots of it, with the most it can hold, both in shots.</summary>
    public struct TowerAmmoLine
    {
        public int Item, Shots, MaxShots;
        /// <summary>19 Nov night (the tutorial: see damage per ammo): one shot's damage with this ammo, and shots a second.</summary>
        public float Damage, ShotsPerSecond;
    }

    /// <summary>One item on the core's bill: how many it asks and how many of those the pile holds now.</summary>
    /// <summary>
    /// One line of the core's bill: the item, how many, how many the pile holds toward it. On the wood line (planks pay for wood, 8 Nov evening)
    /// Delivered counts the spare planks too, each worth two wood (11 Nov); since one wood (16 Nov) there are none.
    /// </summary>
    /// <summary>
    /// What a maker or barracks is doing (the card, 8 Nov night): the recipe it works (index in its kind's recipes, -1 idle), the unit kind that recipe
    /// makes (-1 for items), how far along (0 to 1), and why it waits when idle.
    /// </summary>
    public struct JobView { public int Recipe, UnitKind; public float Progress; public StallReason Stall; }

    /// <summary>
    /// 10 Nov, the maker card: one line per recipe. Item is its first output (-1 for a unit), Unit its unit kind (-1 for items), Progress 0 to 1 while it
    /// cooks (Running), Short how many items it still lacks to start (0: ready or running), ShortItem the first item it lacks (-1 none) and ShortOfItem
    /// how many of that one ("waiting for coal"), Queued (a barracks) how many more of this unit the stock on
    /// hand makes, at most its queue (5).
    /// </summary>
    public struct MakeLine { public int Recipe, Item, Unit; public float Progress; public bool Running; public int Short; public int ShortItem, ShortOfItem; public int Queued;
        /// <summary>11 Nov: what this recipe makes a minute (items, or units for a barracks) with the bought boosts, and without them.</summary>
        public float PerMinute, BasePerMinute; }

    /// <summary>11 Nov: a bought technology that boosts this building now: its id, its effect (tech.json) and its amount.</summary>
    public struct BoostLine { public string TechId, Effect; public float Amount; }

    /// <summary>
    /// 11 Nov, a building's numbers with the bought boosts and without them (Plain). A maker: PerMinute for its running (or first) recipe;
    /// an extractor: items a minute from the node it works; a tower: ShotsPerMinute and Range for the ammo it holds (or its first), and
    /// DamageScale (1 when no boost touches its shots). Zero where it does not apply.
    /// </summary>
    public struct BuildingRates { public float PerMinute, PlainPerMinute, ShotsPerMinute, PlainShotsPerMinute, Range, PlainRange, DamageScale; }

    /// <summary>One stock line on the maker card: an item, how many it holds, the most it holds.</summary>
    public struct StockLine { public int Item, Count, Cap; }

    /// <summary>An item a waiting maker still lacks for its nearest recipe, and how many short.</summary>
    public struct ItemShort { public int Item, Short; }

    /// <summary>One line of a building card: an item, how many it made and how many it used over the last minute.</summary>
    /// <summary>
    /// Per item, made and used per minute: live over the last minute, and (16 Nov, Yassine: "the theoretical one when it is at full speed") rated,
    /// what it makes or eats a minute working without pause in its state now (kind, level, node, techs, its recipe's cycle).
    /// </summary>
    public struct ItemRate { public int Item; public float MadePerMinute, NeededPerMinute, RatedMadePerMinute, RatedNeededPerMinute; }

    /// <summary>A tower's card: shots fired over the last minute, its reach in metres, the most shots a minute its current ammo allows, that ammo's damage a shot.</summary>
    public struct TowerStatsView { public float ShotsPerMinute, Range, MaxShotsPerMinute, DamagePerShot; }

    public struct CoreBillLine
    {
        public int Item, Count, Delivered;
        /// <summary>Always 0 since one wood (16 Nov), and read by nobody. Kept because saves hold bill lines with it: a field taken out of this struct would misread every save.</summary>
        public int FromPlanks;
    }

    public sealed class HeroView
    {
        /// <summary>His unit id in State.Units (changes after each respawn).</summary>
        public int Id;
        public Vec2 Pos;
        public float Facing;
        public float Hp, MaxHp;
        public Weapon Weapon;
        /// <summary>The two columns on his back: item index (or -1) and count, each up to StackMax.</summary>
        public readonly int[] StackItems = { -1, -1 };
        public readonly int[] StackCounts = new int[2];
        /// <summary>The first column in use (kept for screens written for one column): item index or -1, and its count.</summary>
        public int StackItem;
        public int StackCount;
        /// <summary>How many items one column holds.</summary>
        public int StackMax;
        public HeroState State;
        /// <summary>Why he stopped what he was sent to do (HeroIdle), None while he works or was never sent.</summary>
        public HeroIdle Idle;
        /// <summary>12 Nov (world's tool in his hand): the node he is sent to gather, from the order on, before the first item; 0 when he is not gathering.</summary>
        public int TaskNode;
        public float RespawnIn;
        /// <summary>Seconds until a RecallHero puts him at the Hearthfire; 0 when not recalling.</summary>
        public float RecallIn;
        /// <summary>Healed this tick near the Hearthfire (11 Nov): show the green plus. Units: State.Units.Healing.</summary>
        public bool Healing;
        public float AuraRadius;
        public float RevealRadius;
        /// <summary>Where a walk order (HeroMove) will really stop him: the click itself, or the closest point he can reach to it. Valid while Walking toward it (HasMoveTarget).</summary>
        public Vec2 MoveTarget;
        public bool HasMoveTarget;
        /// <summary>He fired in the last half second, walking or not (in bow mode he shoots on the move): play the bow over the walk.</summary>
        public bool Shooting;
        /// <summary>Seconds since his last shot (a large number before the first).</summary>
        public float SinceLastShot;
    }

    /// <summary>
    /// What the screen reads. A read-only view over the sim's live arrays, valid until the next Tick(); it allocates nothing.
    /// Lists of moving things are the Core stores: loop slot 0 to High, skip slots where IsAlive is false.
    /// </summary>
    public sealed partial class State
    {
        readonly Sim sim;
        readonly Tables t;

        public readonly Clock Clock = new Clock();
        public readonly HearthfireView Hearthfire = new HearthfireView();
        public readonly HeroView Hero = new HeroView();
        public readonly TutorialView Tutorial = new TutorialView();
        public Outcome Outcome { get; private set; }
        /// <summary>The ring this run loaded: the map's maxRing when it sets one, otherwise the build's.</summary>
        public int Ring => sim.Content.MaxRing;

        public EnemyStore Enemies => sim.World.Enemies;
        public ProjectileStore Projectiles => sim.World.Projectiles;
        /// <summary>Includes the hero (Special is true for him); skip special units in a plain unit list.</summary>
        public UnitStore Units => sim.World.Units;
        public StructStore<Building> Buildings => sim.World.Buildings;
        /// <summary>
        /// 23 Nov, rules 109: how many of this building kind stand (frames and ruins counted), how many may now (-1 no cap), and how many may at
        /// the next fire level (the same at the top level, or when growing changes nothing): for the build button and its "grow the fire" hint.
        /// </summary>
        public (int have, int cap, int next) BuildCap(string kind)
        {
            int k = sim.Content.Tables.FindBuilding(kind);
            if (k < 0) return (0, -1, -1);
            int level = sim.hearthfireLevel, top = sim.Content.HearthfireLevels.Count;
            return (sim.CountOf(k), sim.CapAt(k, level), sim.CapAt(k, Math.Min(level + 1, Math.Max(level, top))));
        }
        /// <summary>World units in one tile: divide a world length by it to show it in tiles.</summary>
        public float TileSize => sim.World.Grid.CellSize;
        /// <summary>How fast belts run now: the belt's own speed, and the season's scale on it.</summary>
        public float BeltSpeed => t.Belt.Speed;
        public float BeltSpeedScale => sim.World.BeltSpeedScale;
        public StructStore<BeltPiece> Belts => sim.World.BeltPieces;
        /// <summary>Every item on every belt. Position on the map: State.BeltItemPosition(slot).</summary>
        public BeltItemStore BeltItems => sim.World.BeltItems;
        public StructStore<Splitter> Splitters => sim.World.Splitters;
        /// <summary>Where item i crossing a fork is now (0 to CrossCount; Crossing[i].Item is what it is).</summary>
        public Vec2 ForkItemPos(in Splitter f, int i) => Hollowtide.Core.World.CrossPoint(f.Crossing[i], f.Pos);
        /// <summary>Where item i crossing a merge is now.</summary>
        public Vec2 MergeItemPos(in Building m, int i) => Hollowtide.Core.World.CrossPoint(m.Crossing[i], m.Pos);
        public StructStore<Wall> Walls => sim.World.Walls;
        /// <summary>17 Nov: the stake traps (Trap: From and To its end tiles' centres, Tiles, Charges of TrapKind.Charges, BurnLeft over TrapKind.BurnSeconds, PushedBy).</summary>
        public StructStore<Trap> Traps => sim.World.Traps;
        /// <summary>17 Nov: the lever the hero is walking to or pulling (0 none).</summary>
        public int PullingLever => sim.PullingLever;
        public string TrapKindName(int i) => i >= 0 && i < t.Traps.Count ? t.Traps[i].Name : null;
        public TrapKind TrapKindOf(int i) => i >= 0 && i < t.Traps.Count ? t.Traps[i] : null;
        /// <summary>18 Nov: where trap id's stakes point, 0 north, 1 east, 2 south, 3 west (only the look).</summary>
        public int TrapFacing(int id) => sim.World.TrapFacing(id);
        /// <summary>Resource nodes. Slots with Kind -1 are other map markers: skip them.</summary>
        public StructStore<Node> Nodes => sim.World.Nodes;
        public IReadOnlyList<Rift> Rifts => sim.rifts;
        /// <summary>One road per rift, for the kind that leads the coming night. Reused: copy to keep.</summary>
        public IReadOnlyList<EnemyRoadView> EnemyRoad => enemyRoad;
        /// <summary>19 Nov night: the plain game's day checklist rows (id, done, why), empty in a guided game or when there is nothing to show. Reused: copy to keep.</summary>
        public IReadOnlyList<ChecklistRow> DayChecklist => sim.Checklist;
        /// <summary>Every wall piece, building and belt tile on fire now, refreshed each tick. Reused: copy to keep.</summary>
        public IReadOnlyList<BurningView> Burning => burning;
        /// <summary>Counts up when any road was worked out again: redraw only then.</summary>
        public int EnemyRoadVersion { get; private set; }
        /// <summary>The coming night's groups, listed whether or not an outpost sees the rifts. Empty when none is coming. Reused: copy to keep.</summary>
        public IReadOnlyList<NightGroup> NextNight => nextNight;
        /// <summary>16 Nov, night trials: the last night's result (null until a night ends in trials), kept until the next one ends.</summary>
        public NightResult NightResult => sim.nightResult;
        /// <summary>16 Nov, rules 19: the enemies of the night still alive plus those still to come; -1 by day.</summary>
        public int NightEnemiesLeft { get { if (sim.phase != Phase.Night) return -1; int n = sim.World.PendingSpawns; var e = sim.World.Enemies; for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && !sim.Content.Tables.Enemies[e.kind[s]].Stationary && (e.HomeRadius[s] <= 0 || e.Gathering[s])) n++; return n; } }
        /// <summary>16 Nov (ui's day warning): by day, the day wave's enemies still out plus those still to come (guards and nests left out); -1 by night or when none is on.</summary>
        public int DayAttackLeft { get { if (sim.phase != Phase.Day) return -1; int n = sim.World.PendingSpawns; var e = sim.World.Enemies; for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && !sim.Content.Tables.Enemies[e.kind[s]].Stationary && (e.HomeRadius[s] <= 0 || e.Gathering[s])) n++; return n > 0 ? n : -1; } }
        /// <summary>Seconds before the cap ends the night under way; -1 by day.</summary>
        public float NightCapSecondsLeft => sim.phase == Phase.Night ? sim.phaseTicksLeft * SimTime.Dt : -1f;
        /// <summary>What is still to come out (by night or day): each spawn job, its rift index (-1 none), enemy kind, count and seconds before its next one. Reused list.</summary>
        public IReadOnlyList<(int rift, int kind, int count, float seconds)> ToCome
        {
            get
            {
                // 16 Nov (world: a NullReference after RetryNight): a restored State is built without its field initializers, so the scratch lists come lazily.
                var jobsScratch = this.jobsScratch ??= new List<(Vec2, int, int, float, int)>();
                var toCome = this.toCome ??= new List<(int, int, int, float)>();
                sim.World.PendingJobs(jobsScratch);
                toCome.Clear();
                foreach (var j in jobsScratch) toCome.Add((j.tag >= 1 && j.tag <= sim.rifts.Count ? j.tag - 1 : -1, j.kind, j.count, j.seconds));
                return toCome;
            }
        }
        [NotSaved] List<(Vec2 pos, int kind, int count, float seconds, int tag)> jobsScratch;
        [NotSaved] List<(int rift, int kind, int count, float seconds)> toCome;
        /// <summary>The last night that reached its cap: every enemy still out then (null until one does). A finding: see NightCapped.</summary>
        public IReadOnlyList<CapSurvivor> CapSurvivors => sim.capSurvivors;
        /// <summary>16 Nov: the size an enemy is drawn at by day and at night (limits.json enemyForms), for the guided step "night monsters are bigger".</summary>
        public float DaySize => sim.Content.Tables.DaySize;
        public float NightSize => sim.Content.Tables.NightSize;
        /// <summary>16 Nov: the run's score once it has ended (null before): nights survived, seconds held in the night lost, fire at the last dawn.</summary>
        public RunScore Score => sim.runScore;
        /// <summary>Nights survived so far (the score while the run goes on).</summary>
        public int NightsSurvived => sim.nightsSurvived;
        /// <summary>The attempt of the night under way, or of the last one played (1 the first): "Night 3, try 2".</summary>
        public int NightAttempt => sim.nightAttempt;
        /// <summary>RetryNight would work now (trials on and the dusk of RetryTarget kept).</summary>
        public bool CanRetryNight => sim.CanRetryNight;
        /// <summary>17 Nov: the nights whose dusk this game keeps, oldest first: GotoNight goes to any of them (and to tonight's, before it begins).</summary>
        public List<int> KeptDusks => sim.KeptDusks();
        /// <summary>Night trials is on.</summary>
        public bool NightTrialsOn => sim.nightTrials;
        /// <summary>A night lost in trials: time stands until RetryNight.</summary>
        public bool WaitingRetry => sim.waitingRetry;
        /// <summary>That night's number, 0 when none is coming. Tonight until it starts, tomorrow's while one runs.</summary>
        public int NextNightNumber { get; private set; }
        /// <summary>
        /// Ids of the buildings the Hollow destroyed, still standing as ruins in Buildings (Wrecked is true there, kind, place and rotation kept).
        /// Offer Rebuild(id) for the normal cost or Remove(id) for the full refund. Not to be confused with Ruins, the loot spots of the map.
        /// </summary>
        public IReadOnlyList<int> Wrecks => sim.World.Wrecks;
        /// <summary>The live spawn rate of each enemy kind, enemies a minute, indexed like EnemyKindName. Changed by DebugSetSpawnRate.</summary>
        public ReadOnlySpan<float> SpawnRates => sim.spawnRates;
        /// <summary>The live spawn rate of one kind by name (0 when unknown).</summary>
        /// <summary>The keep-spawning rates come out as one batch every this many seconds.</summary>
        public float SpawnBatchSeconds => sim.batchSeconds;
        public float SpawnRate(string kind) { int k = t.FindEnemy(kind); return k < 0 ? 0 : sim.spawnRates[k]; }
        /// <summary>The admin wave size (DebugWaveMultiplier): 1 is the content's waves.</summary>
        public float WaveMultiplier => sim.waveMultiplier;
        /// <summary>The build circle around the hero, in tiles (DebugBuildRadius; 0: off). An outpost's sight circle is one too.</summary>
        public float BuildRadius => sim.HeroBuildRadius / GameContent.TileSize;
        /// <summary>17 Nov, rules 25: the orders out of range, oldest first (the one he walks to first): the command (its kind, spot, rotation, line) and the spot he must come within range of.</summary>
        public List<Sim.QueuedBuild> BuildQueue => sim.QueuedBuilds();
        /// <summary>He is walking to the first of them (false: they wait as ghosts, done when he comes within range).</summary>
        public bool WalkingToBuild => sim.WalkingToBuild;
        /// <summary>14 Nov: the centre of the hero's build circle (the hero, or the Hearthfire while he is dead). At night the circle is the
        /// small one (hero.json nightBuildRadius, the bow's range): BuildRadius is today's radius, day or night.</summary>
        public Vec2 BuildCentre => sim.BuildCentre;
        /// <summary>This spot is inside a build circle (always, when the circle is off): the ghost's "Too far".</summary>
        public bool InBuildCircle(Vec2 p) => sim.InBuildCircle(p);
        /// <summary>One row per thing rising or coming down. Reading it changes nothing and no row counts as a change to the building list.</summary>
        public ReadOnlySpan<Site> Sites => sim.World.Sites;
        /// <summary>0 to 1 for a frame, by id of a building, belt tile, fork or wall; 1 for anything else.</summary>
        public float BuildProgress(int id) => sim.World.BuildProgress(id);
        /// <summary>0 to 1 for a thing coming down, a tree too, by id; 0 for anything else.</summary>
        public float TakeDownProgress(int id) => sim.World.TakeDownProgress(id);
        /// <summary>Stretches of belt the enemies destroyed. Offer PlaceBelt([gap.From, gap.To]) to lay just that piece again.</summary>
        public IReadOnlyList<BeltGap> BeltGaps => sim.World.BeltGaps;
        public IReadOnlyList<Ruin> Ruins => sim.ruins;
        /// <summary>
        /// The fog, one byte per cell (Fog.States): 0 never seen (show nothing at all: no ground, node, ruin, rift or enemy), 1 seen before
        /// (the ground and what was built, no enemies, nothing moving), 2 in sight now. Fog.Version goes up whenever any cell changes.
        /// </summary>
        public Fog Fog => sim.World.Fog;
        /// <summary>0 never seen, 1 seen before, 2 in sight now, for the cell under p.</summary>
        public byte FogAt(Vec2 p) => sim.World.Fog.StateAt(p);
        /// <summary>A node the player may be shown: its cell has been seen. Rifts and ruins carry the same answer in their Known field.</summary>
        public bool NodeKnown(in Node n) => sim.World.Fog.IsRevealed(n.Pos);
        /// <summary>An enemy (or anything moving) the player may be shown: its cell is in sight now.</summary>
        public bool InSight(Vec2 p) => sim.World.Fog.InSight(p);
        /// <summary>Terrain per path cell (0 ground, 1 water, 2 water that freezes), for drawing the lake.</summary>
        public Grid Grid => sim.World.Grid;
        public bool LakesFrozen => sim.World.LakesFrozen;

        /// <summary>The pile as counts per item index (fast). Names: ItemName(i).</summary>
        public ReadOnlySpan<int> PileByItem => sim.World.Pile;

        readonly Dictionary<string, int> pile = new Dictionary<string, int>();
        readonly Dictionary<string, int> stats = new Dictionary<string, int>();

        /// <summary>The pile by item name. The same dictionary all run long, refreshed every tick and on every read (keeping a reference is fine).</summary>
        public Dictionary<string, int> Pile { get { RefreshCounts(); return pile; } }

        /// <summary>
        /// Counters for the end screen, the same dictionary all run long, refreshed every tick and on every read: enemiesKilled, itemsProduced, towersLost,
        /// buildingsLost, wallsLost, unitsLost, shotsFired, nightsSurvived, wreckedRebuilt, spawnsDelayed, projectilesSkipped.
        /// </summary>
        public Dictionary<string, int> Stats { get { RefreshCounts(); return stats; } }

        void RefreshCounts()
        {
            var p = sim.World.Pile;
            for (int i = 0; i < p.Length; i++) pile[t.Items[i]] = p[i];
            var s = sim.World.Stats;
            stats["enemiesKilled"] = s.EnemiesKilled;
            stats["itemsProduced"] = s.ItemsProduced;
            stats["towersLost"] = s.TowersLost;
            stats["buildingsLost"] = s.BuildingsLost;
            stats["wallsLost"] = s.WallsLost;
            stats["unitsLost"] = s.UnitsLost;
            stats["shotsFired"] = s.ShotsFired;
            stats["nightsSurvived"] = sim.nightsSurvived;
            stats["wreckedRebuilt"] = s.WrecksRebuilt;
            stats["spawnsDelayed"] = s.SpawnsDelayed;
            stats["endlessSpawned"] = sim.rateSpawned;   // spawned by the live rates (the endless block and the sliders)
            stats["projectilesSkipped"] = s.ProjectilesSkipped;
        }

        internal State(Sim sim)
        {
            this.sim = sim;
            t = sim.Content.Tables;
        }

        // ----- names for the ints in the stores and events -----

        public string ItemName(int i) => t.Items[i];
        public string ProjectileName(int i) => t.Projectiles[i];
        public string NodeKindName(int i) => t.NodeKinds[i];

        /// <summary>
        /// 14 Nov, a click on a resource: what is left, its full amount, whether it never runs out (a deposit), the mines on it and the cap
        /// (Tables.MinesPerDeposit, 4; a fifth is refused deposit_full). Default (all 0) for an unknown id.
        /// </summary>
        public NodeInfo NodeInfo(int nodeId)
        {
            var w = sim.World;
            if (!w.Nodes.TryResolve(nodeId, out int s)) return default;
            ref readonly var n = ref w.Nodes.items[s];
            return new NodeInfo { Remaining = n.Remaining, MaxAmount = n.MaxAmount > 0 ? n.MaxAmount : n.Initial, Unlimited = w.Unlimited(n.Kind), Mines = w.MinesOn(s), MineCap = w.IsDeposit(n.Kind) ? t.MinesPerDeposit : 0 };
        }
        public string EnemyKindName(int i) => i >= 0 && i < t.Enemies.Count ? t.Enemies[i].Name : null;
        public string UnitKindName(int i) => i >= 0 && i < t.Units.Count ? t.Units[i].Name : null;
        public string BuildingKindName(int i) => i >= 0 && i < t.Buildings.Count ? t.Buildings[i].Name : null;
        public string WallKindName(int i) => i >= 0 && i < t.Walls.Count ? t.Walls[i].Name : null;
        public string SeasonName(int i) => sim.Content.Calendar.Seasons[i].Name;
        public string DamageKindName(int i) => DamageKinds.Name((DamageKind)i);
        public int ItemIndex(string name) => t.Items.Find(name);
        public int BuildingKindIndex(string name) => t.FindBuilding(name);
        public int ItemCount => t.Items.Count;
        /// <summary>Every building kind this run loaded (at its ring), by name: the only kinds PlaceBuilding knows. A build bar should list from it.</summary>
        public IReadOnlyList<string> LoadedBuildings
        {
            get { if (loadedBuildings == null) { loadedBuildings = new List<string>(); foreach (var b in t.Buildings) loadedBuildings.Add(b.Name); } return loadedBuildings; }
        }
        List<string> loadedBuildings;

        /// <summary>
        /// 12 Nov, for the newcomer bot: the building and wall kinds the core's level lets him place now, by name (the Hearthfire left out).
        /// PlaceBuilding and PlaceWall refuse the others with locked_at_N. A new list each call.
        /// </summary>
        /// <summary>
        /// 12 Nov (world guessed it from the name): a wall or gate kind's material, from what mends it: "wood" (palisade, gate), "plank" or
        /// "stone" (mended with blocks). Null for an unknown kind. A building's own is Building.Material (0 as built, 1 reinforced in stone).
        /// </summary>
        public string WallMaterial(string kind)
        {
            int k = t.FindWall(kind);
            if (k < 0 || t.Walls[k].RepairItem < 0) return null;
            string item = t.Items[t.Walls[k].RepairItem];
            return item == "block" || item == "stone" ? "stone" : item;
        }

        public List<string> Unlocked()
        {
            var list = new List<string>();
            for (int k = 0; k < t.Buildings.Count; k++) if (k != sim.Content.HearthfireKind && sim.LevelReached(t.Buildings[k].Level)) list.Add(t.Buildings[k].Name);
            foreach (var w in t.Walls) if (sim.LevelReached(w.Level)) list.Add(w.Name);
            return list;
        }

        /// <summary>How many buildings show red, for the count on the top bar. Each building's own light is on it: Building.Light and Building.LightReason.</summary>
        public int RedLights => sim.World.RedLights;
        /// <summary>The light of anything by id; a belt, a fork, a wall or a gate answers None with NotLit.</summary>
        public BuildingLight LightOfId(int id, out LightReason why) => sim.World.LightOfId(id, out why);

        public bool IsTower(in Building b) => t.Buildings[b.Kind].Role == BuildingRole.Tower;
        /// <summary>An arrow tower's arrows in store (its store feeds' shots), for the arrows bar.</summary>
        public int Arrows(in Building b)
        {
            var k = t.Buildings[b.Kind];
            int n = 0;
            if (k.FeedByItem != null) for (int i = 0; i < b.Shots.Length; i++) if (k.FeedByItem[i] != null && k.FeedByItem[i].StoreMax > 0) n += b.Shots[i];
            return n;
        }
        /// <summary>How full a tower is, 0 to 1 (10 Nov, for the ammo bar): every shot it holds over the largest store of any one of its feeds. 0 for other buildings.</summary>
        public float AmmoFraction(in Building b)
        {
            var k = t.Buildings[b.Kind];
            if (k.FeedByItem == null) return 0f;
            int shots = 0, max = 0;
            for (int item = 0; item < k.FeedByItem.Length; item++)
            {
                var f = k.FeedByItem[item];
                if (f == null) continue;
                shots += b.Shots[item] + b.Stock[item] * f.ShotsPerItem;
                max = Math.Max(max, sim.World.StoreOf(b, k, item));
            }
            return max <= 0 ? 0f : Math.Min(1f, (float)shots / max);
        }

        /// <summary>The ammo a tower holds, one line per item in the order it prefers them; only what it holds, in shots.</summary>
        public void TowerAmmo(in Building b, List<TowerAmmoLine> into)
        {
            into.Clear();
            var k = t.Buildings[b.Kind];
            if (k.FeedByItem == null) return;
            foreach (int item in k.FeedPriority) AddAmmoLine(b, k, item, into);
            for (int item = 0; item < k.FeedByItem.Length; item++)
                if (k.FeedByItem[item] != null && Array.IndexOf(k.FeedPriority, item) < 0) AddAmmoLine(b, k, item, into);
        }

        void AddAmmoLine(in Building b, BuildingKind k, int item, List<TowerAmmoLine> into)
        {
            var f = k.FeedByItem[item];
            int shots = b.Shots[item] + b.Stock[item] * f.ShotsPerItem;
            if (shots > 0) into.Add(new TowerAmmoLine { Item = item, Shots = shots, MaxShots = sim.World.StoreOf(b, k, item), Damage = f.Damage, ShotsPerSecond = f.ShotsPerSecond });
        }

        /// <summary>19 Nov night (the tutorial: damage per ammo): every ammo a tower kind takes, held or not, with a shot's damage and shots a second (Shots 0).</summary>
        public void AmmoOfKind(string kind, List<TowerAmmoLine> into)
        {
            into.Clear();
            int ki = t.FindBuilding(kind);
            if (ki < 0) return;
            var k = t.Buildings[ki];
            if (k.FeedByItem == null) return;
            for (int item = 0; item < k.FeedByItem.Length; item++)
            {
                var f = k.FeedByItem[item];
                if (f != null) into.Add(new TowerAmmoLine { Item = item, MaxShots = f.StoreMax > 0 ? f.StoreMax : k.HopperMax * f.ShotsPerItem, Damage = f.Damage, ShotsPerSecond = f.ShotsPerSecond });
            }
        }
        /// <summary>
        /// The building card (8 Nov evening): per item, what this building made and used over the last minute (six 10 s buckets). Into is cleared
        /// and filled with the items that moved; nothing allocated once the list has grown.
        /// </summary>
        public void BuildingStats(in Building b, List<ItemRate> into)
        {
            into.Clear();
            if (b.ShotBuckets == null) { Rated(b, into); return; }   // nothing counted yet: the rated figures alone
            int n = World.RateBuckets;
            for (int item = 0; item < t.Items.Count; item++)
            {
                int made = LastMinute(b.MadeBuckets, item * n, b.RateBucket), used = LastMinute(b.UsedBuckets, item * n, b.RateBucket);
                if (made > 0 || used > 0) into.Add(new ItemRate { Item = item, MadePerMinute = made, NeededPerMinute = used });
            }
            Rated(b, into);
        }

        /// <summary>16 Nov: every item this building can make or eat, with its rated rate a minute at full speed, into the list (merged by item).</summary>
        void Rated(in Building b, List<ItemRate> into)
        {
            var w = sim.World;
            var k = t.Buildings[b.Kind];
            void Add(int item, float made, float needed)
            {
                if (item < 0) return;
                for (int i = 0; i < into.Count; i++)
                    if (into[i].Item == item) { var r = into[i]; r.RatedMadePerMinute = Math.Max(r.RatedMadePerMinute, made); r.RatedNeededPerMinute = Math.Max(r.RatedNeededPerMinute, needed); into[i] = r; return; }
                into.Add(new ItemRate { Item = item, RatedMadePerMinute = made, RatedNeededPerMinute = needed });
            }
            switch (k.Role)
            {
                case BuildingRole.Extractor:
                    if (b.NodeSlot >= 0 && b.NodeSlot < w.Nodes.High && w.Nodes.IsAlive(b.NodeSlot))
                    {
                        ref readonly Node n = ref w.Nodes.Items[b.NodeSlot];
                        float sec = n.SecondsPerItem > 0 ? n.SecondsPerItem : k.SecondsPerItem;
                        Add(n.Item, 60f * (k.FewNodes > 0 ? 1f : w.ExtractSpeedScale) * n.Purity / Math.Max(0.01f, sec), 0);
                    }
                    break;
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                    foreach (var rec in k.Recipes)
                    {
                        float cycles = 60f * (k.Role == BuildingRole.Refiner ? w.RefinerSpeedScale : 1f) / Math.Max(0.01f, rec.Seconds);
                        for (int i = 0; i < rec.Out.Length; i++) Add(rec.Out[i], rec.OutCount[i] * cycles, 0);
                        for (int i = 0; i < rec.In.Length; i++) Add(rec.In[i], 0, rec.InCount[i] * cycles);
                    }
                    break;
                case BuildingRole.Tower:
                    for (int item = 0; item < k.FeedByItem.Length; item++)
                    {
                        var f = k.FeedByItem[item];
                        if (f == null) continue;
                        float shotsPerMinute = 60f * f.ShotsPerSecond * (b.RateScale > 0 ? b.RateScale : 1f) / Math.Max(0.01f, w.ReloadScale);
                        Add(item, 0, shotsPerMinute / Math.Max(1, f.ShotsPerItem));
                    }
                    break;
                case BuildingRole.Unloader:
                    if (b.UnloaderItem >= 0) Add(b.UnloaderItem, 60f * w.GiveRateScale(b) / Math.Max(0.01f, k.SecondsPerItem), 0);   // FTT-172: the step's pace, as StepGiveOut
                    break;
            }
        }

        /// <summary>
        /// The card's "what is it making": its current job, and when idle the items it waits for (into: for the recipe it is nearest to starting,
        /// the fewest items short, ties to the first listed). Nothing for a building with no recipes.
        /// </summary>
        public JobView BuildingJob(in Building b, List<ItemShort> waitingFor)
        {
            waitingFor.Clear();
            var k = t.Buildings[b.Kind];
            var v = new JobView { Recipe = b.Recipe, UnitKind = -1, Progress = b.Recipe >= 0 ? b.Progress : 0f, Stall = b.Stall };
            if (k.Recipes == null || k.Recipes.Length == 0) { v.Recipe = -1; return v; }
            if (b.Recipe >= 0) { v.UnitKind = k.Recipes[b.Recipe].UnitKind; return v; }
            int best = -1, bestShort = int.MaxValue;
            for (int r = 0; r < k.Recipes.Length; r++)
            {
                var rec = k.Recipes[r];
                int sh = 0;
                for (int i = 0; i < rec.In.Length; i++) sh += Math.Max(0, rec.InCount[i] - b.Stock[rec.In[i]]);
                if (sh < bestShort) { bestShort = sh; best = r; }
            }
            if (best >= 0)
            {
                var rec = k.Recipes[best];
                for (int i = 0; i < rec.In.Length; i++)
                {
                    int sh = rec.InCount[i] - b.Stock[rec.In[i]];
                    if (sh > 0) waitingFor.Add(new ItemShort { Item = rec.In[i], Short = sh });
                }
            }
            return v;
        }

        /// <summary>
        /// 10 Nov, the maker card: a line per recipe (progress, running, items short), its input stock (one line per item any recipe takes, a shared
        /// one once) and its output stock, each with its cap. The building's own Stall says why it waits. Lists are cleared; nothing for a non-maker.
        /// </summary>
        static float RecipePerMinute(Recipe rec, float scale)
        {
            int n = rec.UnitKind >= 0 ? 1 : 0;
            for (int i = 0; i < rec.OutCount.Length; i++) n += rec.OutCount[i];
            return rec.Seconds > 0 ? 60f * n * scale / rec.Seconds : 0f;
        }

        /// <summary>11 Nov: the bought technologies that boost this building now (the list is cleared first). Empty for a building no boost touches.</summary>
        public void Boosts(in Building b, List<BoostLine> into)
        {
            into.Clear();
            var k = t.Buildings[b.Kind];
            foreach (var id in sim.researched)
            {
                var tech = sim.FindTech(id);
                if (tech == null || !Boosts(k, tech.Effect)) continue;
                into.Add(new BoostLine { TechId = tech.Id, Effect = tech.Effect, Amount = tech.Amount });
            }
        }

        bool Boosts(BuildingKind k, string effect)
        {
            switch (effect)
            {
                case TechEffects.RefinerSpeedPct: return k.Role == BuildingRole.Refiner;
                case TechEffects.MineSpeedPct: return k.Role == BuildingRole.Extractor && k.FewNodes == 0; // camps keep their own pace
                case TechEffects.TowerRangeAdd:
                case TechEffects.TowerReloadPct: return k.Role == BuildingRole.Tower;
                case TechEffects.ArrowDamagePct: return k.Role == BuildingRole.Tower && FeedsScaled(k);
                case TechEffects.BallistaBoltsPerShot: return k.Role == BuildingRole.Tower && !k.HitsGround;
                case TechEffects.CatapultLeadShot: return k.Role == BuildingRole.Tower && FeedsSplash(k);
                default: return false;
            }
        }

        bool FeedsScaled(BuildingKind k)
        {
            var sp = sim.World.ScaledProjectiles;
            if (k.FeedByItem != null) foreach (var f in k.FeedByItem) if (f != null && f.Projectile >= 0 && f.Projectile < sp.Length && sp[f.Projectile]) return true;
            return false;
        }

        static bool FeedsSplash(BuildingKind k)
        {
            if (k.FeedByItem != null) foreach (var f in k.FeedByItem) if (f != null && f.Splash > 0) return true;
            return false;
        }

        /// <summary>11 Nov: this building's rates with the bought boosts and without them (see BuildingRates).</summary>
        public BuildingRates Rates(in Building b)
        {
            var r = new BuildingRates { DamageScale = 1f };
            var k = t.Buildings[b.Kind];
            var w = sim.World;
            switch (k.Role)
            {
                case BuildingRole.Refiner:
                case BuildingRole.Barracks:
                    if (k.Recipes != null && k.Recipes.Length > 0)
                    {
                        var rec = k.Recipes[b.Recipe >= 0 ? b.Recipe : 0];
                        r.PlainPerMinute = RecipePerMinute(rec, 1f);
                        r.PerMinute = RecipePerMinute(rec, k.Role == BuildingRole.Refiner ? w.RefinerSpeedScale : 1f);
                    }
                    break;
                case BuildingRole.Extractor:
                    if (b.NodeSlot >= 0 && w.Nodes.IsAlive(b.NodeSlot))
                    {
                        var n = w.Nodes.Items[b.NodeSlot];
                        float sec = Math.Max(0.01f, n.SecondsPerItem > 0 ? n.SecondsPerItem : k.SecondsPerItem);
                        r.PlainPerMinute = 60f * n.Purity / sec;
                        r.PerMinute = r.PlainPerMinute * (k.FewNodes > 0 ? 1f : w.ExtractSpeedScale);
                    }
                    break;
                case BuildingRole.Tower:
                    {
                        ShotKind shot = null;
                        if (b.Ammo >= 0 && b.Ammo < k.FeedByItem.Length) shot = k.FeedByItem[b.Ammo];
                        if (shot == null && k.FeedByItem != null) foreach (var f in k.FeedByItem) if (f != null) { shot = f; break; }
                        r.PlainRange = k.Range;
                        r.Range = w.TowerReach(b);
                        if (shot == null) break;
                        r.PlainShotsPerMinute = 60f * shot.ShotsPerSecond;
                        r.ShotsPerMinute = 60f * shot.ShotsPerSecond / Math.Max(0.05f, w.ReloadScale) * (!k.HitsGround ? Math.Max(1, w.AirShotsPerShot) : 1);
                        var sp = w.ScaledProjectiles;
                        if (shot.Projectile >= 0 && shot.Projectile < sp.Length && sp[shot.Projectile]) r.DamageScale = w.ShotDamageScale;
                        break;
                    }
            }
            return r;
        }

        public void MakerCard(in Building b, List<MakeLine> makes, List<StockLine> ins, List<StockLine> outs)
        {
            makes.Clear(); ins.Clear(); outs.Clear();
            var k = t.Buildings[b.Kind];
            if (k.Recipes == null || k.Recipes.Length == 0) return;
            for (int r = 0; r < k.Recipes.Length; r++)
            {
                var rec = k.Recipes[r];
                int sh = 0, shortItem = -1, shortOf = 0;
                if (b.Recipe != r)
                    for (int i = 0; i < rec.In.Length; i++)
                    {
                        int lack = Math.Max(0, rec.InCount[i] - b.Stock[rec.In[i]]);
                        sh += lack;
                        if (lack > 0 && shortItem < 0) { shortItem = rec.In[i]; shortOf = lack; }
                    }
                int queued = 0;
                if (k.QueueMax > 0 && rec.UnitKind >= 0)
                {
                    queued = k.QueueMax;
                    for (int i = 0; i < rec.In.Length; i++) queued = Math.Min(queued, b.Stock[rec.In[i]] / Math.Max(1, rec.InCount[i]));
                }
                float plain = RecipePerMinute(rec, 1f), boosted = RecipePerMinute(rec, k.Role == BuildingRole.Refiner ? sim.World.RefinerSpeedScale : 1f);
                makes.Add(new MakeLine { Recipe = r, Item = rec.Out.Length > 0 ? rec.Out[0] : -1, Unit = rec.UnitKind, Progress = b.Recipe == r ? b.Progress : 0f, Running = b.Recipe == r, Short = sh, ShortItem = shortItem, ShortOfItem = shortOf, Queued = queued, PerMinute = boosted, BasePerMinute = plain });
                for (int i = 0; i < rec.In.Length; i++)
                {
                    bool seen = false;
                    foreach (var l in ins) if (l.Item == rec.In[i]) seen = true;
                    if (!seen) ins.Add(new StockLine { Item = rec.In[i], Count = b.Stock[rec.In[i]], Cap = k.CapOf(rec.In[i]) });
                }
                for (int i = 0; i < rec.Out.Length; i++)
                {
                    bool seen = false;
                    foreach (var l in outs) if (l.Item == rec.Out[i]) seen = true;
                    if (!seen) outs.Add(new StockLine { Item = rec.Out[i], Count = b.Out[rec.Out[i]], Cap = k.OutputCap });
                }
            }
        }

        /// <summary>The sum of the buckets still inside the last minute (those not counted into since they passed are skipped, without touching them).</summary>
        int LastMinute(int[] buckets, int at, int lastBucket)
        {
            int n = World.RateBuckets, now = sim.World.Tick / World.RateBucketTicks, sum = 0;
            for (int i = 0; i < n; i++)
            {
                int bucket = lastBucket - i; // the buckets it holds, newest first
                if (now - bucket < n) sum += buckets[at + ((bucket % n) + n) % n];
            }
            return sum;
        }

        /// <summary>A tower's card: shots over the last minute, its reach (the ember tree's on top), the most it could fire with its current ammo, and that ammo's damage a shot.</summary>
        public TowerStatsView TowerStats(in Building b)
        {
            var k = t.Buildings[b.Kind];
            var v = new TowerStatsView { Range = sim.World.TowerReach(b) };
            if (b.ShotBuckets != null) v.ShotsPerMinute = LastMinute(b.ShotBuckets, 0, b.RateBucket);
            int ammo = b.Ammo >= 0 ? b.Ammo : b.LastShotItem;
            var feed = k.FeedByItem != null && ammo >= 0 && ammo < k.FeedByItem.Length ? k.FeedByItem[ammo] : null;
            if (feed != null)
            {
                v.MaxShotsPerMinute = feed.ShotsPerSecond * 60f / Math.Max(0.05f, sim.World.ReloadScale);
                bool scaled = feed.Projectile >= 0 && feed.Projectile < sim.World.ScaledProjectiles.Length && sim.World.ScaledProjectiles[feed.Projectile];
                v.DamagePerShot = feed.Damage * (scaled ? sim.World.ShotDamageScale : 1f);
            }
            return v;
        }

        /// <summary>The node an extractor is working now (to show the axe on that tree), or 0.</summary>
        public int WorkingNodeId(in Building b) => b.NodeSlot >= 0 && sim.World.Nodes.IsAlive(b.NodeSlot) ? sim.World.Nodes.IdOf(b.NodeSlot) : 0;
        public BuildingKind BuildingKindOf(in Building b) => t.Buildings[b.Kind];
        /// <summary>The items this building takes from a belt or the hero's hands.</summary>
        public bool AcceptsItem(in Building b, int item) => sim.World.Accepts(b, item);

        public Vec2 BeltItemPosition(int slot) => sim.World.BeltItemPosition(slot);

        /// <summary>The kind of thing an id points at (Ids.KindEnemy, Ids.KindBuilding...).</summary>
        public int KindOfId(int id) => Ids.Kind(id);

        readonly List<EnemyRoadView> enemyRoad = new List<EnemyRoadView>();
        readonly List<BurningView> burning = new List<BurningView>(256);

        void RefreshBurning()
        {
            burning.Clear();
            var w = sim.World;
            for (int i = 0; i < w.Walls.High; i++)
            {
                if (!w.Walls.IsAlive(i)) continue;
                ref readonly Wall x = ref w.Walls.items[i];
                if (x.BurnLeft > 0) burning.Add(new BurningView { Id = x.Id, Thing = 0, Pos = (x.From + x.To) * 0.5f, HalfWidth = w.Grid.CellSize * 0.5f, SecondsLeft = x.BurnLeft, DamagePerSecond = x.BurnDps });
            }
            for (int i = 0; i < w.Buildings.High; i++)
            {
                if (!w.Buildings.IsAlive(i)) continue;
                ref readonly Building x = ref w.Buildings.items[i];
                if (x.BurnLeft > 0 && !x.Wrecked) burning.Add(new BurningView { Id = x.Id, Thing = 1, Pos = x.Pos, HalfWidth = x.Half, SecondsLeft = x.BurnLeft, DamagePerSecond = x.BurnDps });
            }
            for (int i = 0; i < w.BeltPieces.High; i++)
            {
                if (!w.BeltPieces.IsAlive(i)) continue;
                ref readonly BeltPiece x = ref w.BeltPieces.items[i];
                if (x.BurnLeft > 0) burning.Add(new BurningView { Id = x.Id, Thing = 2, Pos = x.Pos, HalfWidth = w.Grid.CellSize * 0.5f, SecondsLeft = x.BurnLeft, DamagePerSecond = x.BurnDps });
            }
            var u = w.Units;
            for (int i = 0; i < u.High; i++)
                if (u.IsAlive(i) && u.burnLeft[i] > 0) burning.Add(new BurningView { Id = u.IdOf(i), Thing = 3, Pos = new Vec2(u.x[i], u.y[i]), HalfWidth = 0.5f, SecondsLeft = u.burnLeft[i], DamagePerSecond = u.burnDps[i] });
        }
        // Made up front: a night with more kinds than the last must not allocate.
        readonly List<NightGroup> nextNight = new List<NightGroup>(NightLines);
        readonly NightGroup[] nightLines = NewNightLines();
        const int NightLines = 16;

        static NightGroup[] NewNightLines()
        {
            var a = new NightGroup[NightLines];
            for (int i = 0; i < a.Length; i++) a[i] = new NightGroup();
            return a;
        }

        int nextNightOpen = -1, roadVersion = -1, roadKind = -1;
        /// <summary>16 Nov: the DebugSetNextNight count it last summed (Sim.nightCountsVersion).</summary>
        [SaveAdded(4)] int nextNightVersion = -1;
        float nextNightScale = -1;

        void RefreshNextNight()
        {
            int night = sim.ComingNight(), open = 0;
            for (int i = 0; i < sim.rifts.Count; i++) if (sim.Live(i, night)) open++;
            if (night == NextNightNumber && open == nextNightOpen && sim.waveMultiplier == nextNightScale && sim.nightCountsVersion == nextNightVersion) return;
            NextNightNumber = night; nextNightOpen = open; nextNightScale = sim.waveMultiplier; nextNightVersion = sim.nightCountsVersion;
            nextNight.Clear();
            if (night == 0) return;
            var rows = sim.ComingWave(night, out int boss);
            foreach (var e in rows) Line(e.Enemy, e.Count, e.Groups, e.SecondsApart, false);
            if (boss >= 0) Line(boss, 1, 1, 0, true);
        }

        void Line(int enemy, int count, int groups, float secondsApart, bool boss)
        {
            var l = nextNight.Count < NightLines ? nightLines[nextNight.Count] : new NightGroup();
            nextNight.Add(l);
            l.Enemy = enemy; l.Kind = t.Enemies[enemy].Name; l.Count = count; l.Groups = groups; l.SecondsApart = secondsApart; l.Boss = boss;
        }

        void RefreshEnemyRoad()
        {
            if (sim.TutorialRoad(out var start, out int runner))
            {
                // The tutorial's enemies come from its spawn place, not from a rift: that one road is theirs.
                if (enemyRoad.Count == 0) enemyRoad.Add(new EnemyRoadView());
                if (enemyRoad.Count > 1) enemyRoad.RemoveRange(1, enemyRoad.Count - 1);
                var only = enemyRoad[0];
                only.RiftId = 0; only.Open = sim.phase == Phase.Night; only.Known = true;
                if (sim.World.FlowVersion == roadVersion && runner == roadKind) return;
                roadVersion = sim.World.FlowVersion; roadKind = runner;
                (runner >= 0 ? sim.World.FieldAt(runner, sim.World.Grid.CellOf(start)) : sim.World.Flow).Trace(start, only.Points);
                EnemyRoadVersion++;
                return;
            }
            var rifts = sim.rifts;
            while (enemyRoad.Count < rifts.Count) enemyRoad.Add(new EnemyRoadView());
            for (int i = 0; i < rifts.Count; i++) { var v = enemyRoad[i]; v.RiftId = rifts[i].Id; v.Open = rifts[i].Open; v.Known = rifts[i].Known; }
            int kind = nextNight.Count > 0 ? nextNight[0].Enemy : -1;
            var world = sim.World;
            if (world.FlowVersion == roadVersion && kind == roadKind) return;
            roadVersion = world.FlowVersion; roadKind = kind;
            for (int i = 0; i < rifts.Count; i++) (kind >= 0 ? world.FieldAt(kind, world.Grid.CellOf(rifts[i].Pos)) : world.Flow).Trace(rifts[i].Pos, enemyRoad[i].Points);
            EnemyRoadVersion++;
        }

        internal void Refresh()
        {
            RefreshCounts();
            RefreshNextNight();
            RefreshEnemyRoad();
            RefreshBurning();
            sim.FillTutorialView(Tutorial);
            sim.FillChecklist();   // 19 Nov night: the plain game's day checklist (Sim.Checklist.cs)
            var c = Clock;
            c.Tick = sim.World.Tick;
            c.Day = sim.day;
            c.Phase = sim.phase;
            c.ActiveRift = sim.activeRift;
            c.NightHeld = sim.nightHeld;
            c.DayHeld = sim.dayHeld;
            c.BossComing = sim.bossTonight;   // rules 75
            c.SecondsLeftInPhase = sim.phaseTicksLeft * SimTime.Dt;
            c.SeasonIndex = sim.seasonIndex;
            c.Season = sim.Season.Name;
            c.Speed = sim.speed;
            c.Moon = sim.phase == Phase.Night ? sim.World.MoonTonight : sim.Map.MoonOf(sim.ComingNight() > 0 ? sim.ComingNight() : sim.day);   // 16 Nov: the dusk banner's moon
            c.TotalNights = sim.Map.NoWin ? 0 : sim.Map.LastNight > 0 ? sim.Map.LastNight : sim.Content.Calendar.TotalNights;   // 16 Nov: the map's lastNight when it has one; 0 nights without end
            Outcome = sim.outcome;

            var h = Hearthfire;
            ref readonly Building hf = ref sim.World.Goal;
            var levels = sim.Content.HearthfireLevels;
            h.Id = hf.Id;
            h.Pos = hf.Pos;
            h.Level = sim.hearthfireLevel;
            h.MaxLevel = levels.Count;
            h.UnitCap = sim.UnitCap;
            h.Lit = sim.lit;
            h.Hp = hf.Hp;
            h.MaxHp = hf.MaxHp;
            int spareForFire = sim.World.PaysStandIn >= 0 ? Math.Max(0, sim.World.PileOf(sim.World.PaysStandIn)) * sim.World.StandInRate : 0; // a plank pays two wood (11 Nov)
            h.WoodFed = sim.Content.Wood >= 0 ? Math.Min(sim.World.PileOf(sim.Content.Wood) + spareForFire, sim.WoodToNextLevel) : 0;
            h.WoodToNext = sim.WoodToNextLevel;
            h.RevealRadius = sim.HearthfireRevealRadius;
            h.Bill.Clear();
            int billPlanks = 0;
            foreach (var (item, count) in sim.CoreBill) if (item >= 0 && item == sim.World.PaysStandIn) billPlanks += count;
            foreach (var (item, count) in sim.CoreBill)
            {
                if (item < 0) continue;
                if (item == sim.Content.Wood && sim.World.PaysStandIn >= 0)
                {
                    int wood = sim.World.PileOf(item), spare = Math.Max(0, sim.World.PileOf(sim.World.PaysStandIn) - billPlanks);
                    int rate = sim.World.StandInRate, fromWood = Math.Min(count, wood), fromPlanks = Math.Min((count - fromWood + rate - 1) / rate, spare);
                    h.Bill.Add(new CoreBillLine { Item = item, Count = count, Delivered = Math.Min(count, fromWood + fromPlanks * rate) });
                }
                else h.Bill.Add(new CoreBillLine { Item = item, Count = count, Delivered = Math.Min(count, sim.World.PileOf(item)) });
            }

            var he = Hero;
            var cfg = sim.Content.Hero;
            he.Id = sim.heroUnitId;
            he.Pos = sim.heroPos;
            he.Facing = sim.heroFacing;
            he.MaxHp = cfg.Hp;
            he.Hp = sim.World.Units.TryResolve(sim.heroUnitId, out int us) ? sim.World.Units.hp[us] : 0;
            he.Weapon = sim.weapon;
            for (int i = 0; i < 2; i++) { he.StackItems[i] = sim.slotItem[i]; he.StackCounts[i] = sim.slotCount[i]; }
            int first = sim.slotCount[0] > 0 ? 0 : (sim.slotCount[1] > 0 ? 1 : 0);
            he.StackItem = sim.slotItem[first];
            he.StackCount = sim.slotCount[first];
            he.StackMax = sim.HeroStackMax;
            he.State = sim.heroState;
            he.Idle = sim.heroIdle;
            he.TaskNode = sim.HeroTaskNode;
            he.RespawnIn = sim.heroRespawnTicks * SimTime.Dt;
            he.RecallIn = sim.heroRecallTicks * SimTime.Dt;
            he.Healing = sim.World.Units.TryResolve(sim.heroUnitId, out int healSlot) && sim.World.Units.Healing[healSlot];
            he.AuraRadius = cfg.AuraRadius;
            he.RevealRadius = cfg.RevealRadius;
            int heroTick = sim.World.Units.TryResolve(sim.heroUnitId, out int hsl) ? sim.World.Units.lastShotTick[hsl] : -100000;
            he.SinceLastShot = (sim.World.Tick - heroTick) * SimTime.Dt;
            // Never during an action (gathering, handing over, mending): the look follows the hands.
            he.Shooting = he.SinceLastShot <= 0.5f && !(sim.World.Units.TryResolve(sim.heroUnitId, out int hbusy) && sim.World.Units.holdFire[hbusy]);
            he.HasMoveTarget = sim.HeroMoving;
            he.MoveTarget = sim.HeroMoveTarget;
        }
    }
    /// <summary>14 Nov: one resource node as a click on it shows it (State.NodeInfo).</summary>
    public struct NodeInfo
    {
        /// <summary>Units left (a deposit never goes down).</summary>
        public float Remaining;
        /// <summary>Its full amount: what a tree grows back to, or the map's amount.</summary>
        public float MaxAmount;
        /// <summary>A deposit (rock, ore): it never runs out.</summary>
        public bool Unlimited;
        /// <summary>Mines working it now, and how many it takes (0 for a tree: no cap).</summary>
        public int Mines, MineCap;
    }
}
