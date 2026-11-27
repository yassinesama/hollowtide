using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public sealed class WorldOptions
    {
        /// <summary>Lower left corner of the map in metres.</summary>
        public Vec2 Origin;
        public float Width = 100, Height = 100;
        public float PathCellSize = 2f;
        public float BucketCellSize = 4f;
        public ulong Seed = 1;
        /// <summary>FTT-365, the fog retired (his word, 27 Nov: no fog anymore): read by nothing; kept while tools/headless/Bench.cs still sets it.</summary>
        public bool PlaceOnlyInRevealed;
    }

    /// <summary>Counters for the end screen and the benchmark.</summary>
    public sealed class WorldStats
    {
        public int EnemiesKilled;
        public int UnitsLost;
        public int ItemsProduced;
        public int BuildingsLost;
        public int TowersLost;
        public int WrecksRebuilt;
        public int WallsLost;
        public int SpawnsDelayed;
        public int ProjectilesSkipped;
        public int ShotsFired;
        /// <summary>21 Nov (the end screen): buildings the player finished this run, when the frame stands up (or at once for a kind with no build time). Belt junctions, walls and belts are not counted; things standing at load are not either.</summary>
        [SaveAdded(20)] public int BuildingsBuilt;
    }

    /// <summary>
    /// The generic simulation: stores, grid, flow field, belts, buildings, combat and a spawner.
    /// It knows nothing about this game's story; the game layer drives it through its public and internal methods.
    /// One Step() is one tick of 1/20 s. It allocates nothing.
    /// </summary>
    public sealed partial class World
    {
        public readonly Tables Tables;
        public readonly Grid Grid;
        public readonly FlowField Flow;
        /// <summary>
        /// One field per "break class": enemy kinds that need the same time per hit point (relative to their walking speed) share a field.
        /// Flow above is the field of the first class, kept for tools and tests.
        /// </summary>
        readonly List<FlowField> classFields = new List<FlowField>();
        readonly List<float> classCostPerHp = new List<float>();
        readonly List<bool> classSeeksWeakSpot = new List<bool>();
        /// <summary>17 Nov: the class of a kind that charges walls (the ox); from rules 29 its road weighs walls, so it charges only what its road crosses.</summary>
        [SaveAdded(11)] readonly List<bool> classCharger = new List<bool>();
        /// <summary>A kind whose road weighs walls in its own class: a charger (rules 29), and from rules 33 a walker that shoots (it walks round by a hole rather than shoot a line).</summary>
        static bool Charger(EnemyKind k) => (k.ChargeWithin > 0 && k.ChargeDamage > 0) || Shooter(k);
        bool ShooterClass(int i)
        {
            if (kindClass == null) return false;
            for (int k = 0; k < kindClass.Length && k < Tables.Enemies.Count; k++) if (kindClass[k] == i && Shooter(Tables.Enemies[k])) return true;
            return false;
        }
        int[] kindClass;

        /// <summary>19 Nov night, rules 63: how long a way round a piling kind takes rather than break a wall, in tiles.</summary>
        public const int PilerDetourTiles = 30;

        /// <summary>19 Nov night, rules 63: this road class holds a kind that piles at walls (the runner).</summary>
        bool PilerClass(int i)
        {
            if (kindClass == null) return false;
            for (int k = 0; k < kindClass.Length && k < Tables.Enemies.Count; k++) if (kindClass[k] == i && Tables.Enemies[k].PileClimbs) return true;
            return false;
        }

        public readonly Rng Rng;
        public readonly WorldStats Stats = new WorldStats();
        public readonly WorldOptions Options;
        /// <summary>The game layer's own tricks, called at fixed points of the step (WorldHooks.cs). Plain hooks that do nothing until a game sets its own.</summary>
        public WorldHooks Hooks = new WorldHooks();

        public readonly EnemyStore Enemies;
        public readonly ProjectileStore Projectiles;
        public readonly UnitStore Units;
        public readonly BeltItemStore BeltItems;
        public readonly StructStore<Building> Buildings;
        public readonly StructStore<BeltPiece> BeltPieces;
        public readonly StructStore<Splitter> Splitters;
        public readonly StructStore<Wall> Walls;
        [SaveAdded(10)] public readonly StructStore<Trap> Traps;
        public readonly StructStore<Node> Nodes;

        readonly Buckets enemyBuckets;
        readonly Buckets unitBuckets;
        readonly int[] queryBuffer;
        readonly int[] chainHit = new int[16];
        readonly List<ShotKind> shots = new List<ShotKind>();
        internal readonly int[] pile;

        public int Tick { get; private set; }

        /// <summary>A building that is there and not a ruin.</summary>
        internal bool Working(int slot) => Buildings.IsAlive(slot) && !Buildings.items[slot].Wrecked;

        /// <summary>A building that is there, not a ruin and not a frame: it does its work.</summary>
        internal bool Ready(int slot) => Working(slot) && !Buildings.items[slot].Rising;

        /// <summary>
        /// Where a belt piece was destroyed: the screen can offer to lay that one segment again (PlaceBelt with From and To), which is
        /// allowed end to end with the pieces on either side and costs only that segment. A gap goes away once a piece covers it.
        /// </summary>
        public IReadOnlyList<BeltGap> BeltGaps => beltGaps;
        readonly List<BeltGap> beltGaps = new List<BeltGap>(256);

        /// <summary>Ids of the ruined buildings, oldest first.</summary>
        public IReadOnlyList<int> Wrecks => wrecks;
        readonly List<int> wrecks = new List<int>(256);

        // Settings the game layer changes between ticks.
        /// <summary>Lakes are frozen: freezing water is walkable. Setting it refreshes the flow field.</summary>
        public bool LakesFrozen { get => lakesFrozen; set { if (lakesFrozen != value) { lakesFrozen = value; flowDirty = true; structureVersion++; } } }
        bool lakesFrozen;
        /// <summary>
        /// While true, every walking enemy (guards that stand still are spared) starts burning in the light and dies within LightKillSeconds,
        /// whatever its resistances. Enemies born while it is on burn too.
        /// </summary>
        public bool Daylight;
        public float LightKillSeconds = 5f;
        /// <summary>
        /// 22 Nov, rules 101: how many times slower a repair, a rebuild and any mending go now (1 by day). The game sets it with its phase
        /// (Tables.NightWorkSlow at night). World.Mend and RebuildRising put the work on the clock when it is above 1.
        /// </summary>
        [SaveAdded(28)] public float WorkSlow = 1f;
                /// <summary>Multiplies every belt's speed (cold weather).</summary>
        public float BeltSpeedScale = 1f;
        /// <summary>
        /// Upgrades the game layer sets (the ember tree, 8 Nov evening). Identity by default. Tower shots of a projectile marked in ScaledProjectiles
        /// (arrows and bolts) do ShotDamageScale times their damage; towers reach TowerRangeAdd metres further and wait ReloadScale times as long
        /// between shots; an air only tower looses AirShotsPerShot shots each time; refiners work RefinerSpeedScale times as fast, extractors that
        /// work rock (no FewNodes) ExtractSpeedScale times.
        /// </summary>
        public float ShotDamageScale = 1f, TowerRangeAdd = 0f, ReloadScale = 1f, RefinerSpeedScale = 1f, ExtractSpeedScale = 1f;
        /// <summary>26 Nov, FTT-218: how many times as fast as its recipe time a maker of this kind works (refiners: RefinerSpeedScale; others 1). The work loop and every card read this one rule.</summary>
        public float RecipeSpeed(BuildingKind k) => k.Role == BuildingRole.Refiner ? RefinerSpeedScale : 1f;
        /// <summary>18 Nov, the ember tree: per building kind, a tower's damage and reload time multiplied (a tower family's boosts); null: 1.</summary>
        [SaveAdded(15)] public float[] KindDamageScale, KindReloadScale;
        public static float KindScale(float[] a, int kind) => a != null && kind >= 0 && kind < a.Length ? a[kind] : 1f;
        public int AirShotsPerShot = 1;
        public bool[] ScaledProjectiles = new bool[0];

        /// <summary>Items above this level stay shut: towers do not take them as feed, extractors leave their nodes, recipes making them do not start.</summary>
        public int UnlockLevel = int.MaxValue;


        public bool ItemOpen(int item) => item >= Tables.ItemLevel.Length || Tables.ItemLevel[item] <= UnlockLevel;

        internal bool RecipeOpen(Recipe r)
        {
            for (int i = 0; i < r.Out.Length; i++) if (!ItemOpen(r.Out[i])) return false;
            return true;
        }
        /// <summary>Multiplies every unit's walking speed (cold weather).</summary>
        public float UnitSpeedScale = 1f;
        /// <summary>A barracks stops making units at this many (special units do not count).</summary>
        public int UnitCap = 5;

        // The goal every enemy walks to.
        public int GoalId { get; private set; }
        int goalSlot = -1;
        /// <summary>The goal building's slot, -1 before it is set.</summary>
        internal int GoalSlot => goalSlot;
        public Vec2 GoalPos { get; private set; }
        float goalHalf;

        bool flowDirty = true;
        bool linksDirty = true;

        public World(Tables tables, WorldOptions options)
        {
            Tables = tables;
            Options = options;
            tables.Seal();
            var lim = tables.Limits;
            Rng = new Rng(options.Seed);
            Grid = new Grid(options.Origin, options.Width, options.Height, options.PathCellSize);
            Flow = new FlowField(Grid);
            beltAt = new int[Grid.CellCount]; bridgeAt = new int[Grid.CellCount]; forkAt = new int[Grid.CellCount]; buildingAt = new int[Grid.CellCount];
            BuildBreakClasses();
            Enemies = new EnemyStore(lim.MaxEnemies);
            Projectiles = new ProjectileStore(lim.MaxProjectiles);
            Units = new UnitStore(lim.MaxUnits);
            BeltItems = new BeltItemStore(lim.MaxBeltItems);
            Buildings = new StructStore<Building>(Ids.KindBuilding, lim.MaxBuildings);
            BeltPieces = new StructStore<BeltPiece>(Ids.KindBelt, lim.MaxBeltPieces);
            beltGaps.Capacity = lim.MaxBeltPieces; // a gap per tile broken: sized up front so a tick never grows it
            Splitters = new StructStore<Splitter>(Ids.KindSplitter, lim.MaxSplitters);
            Walls = new StructStore<Wall>(Ids.KindWall, lim.MaxWalls);
            Traps = new StructStore<Trap>(Ids.KindTrap, lim.MaxTraps);
            Nodes = new StructStore<Node>(Ids.KindStatic, lim.MaxStatics);
            enemyBuckets = new Buckets(options.Origin, options.Width, options.Height, options.BucketCellSize, lim.MaxEnemies);
            unitBuckets = new Buckets(options.Origin, options.Width, options.Height, options.BucketCellSize, lim.MaxUnits);
            queryBuffer = new int[Math.Max(lim.MaxEnemies, lim.MaxUnits)];
            pile = new int[tables.Items.Count];

            foreach (var b in tables.Buildings)
                if (b.FeedByItem != null)
                    foreach (var f in b.FeedByItem) if (f != null) RegisterShot(f);
            foreach (var u in tables.Units) RegisterShot(u.Shot);
            foreach (var tk in tables.Traps) RegisterShot(tk.Shot);
        }

        /// <summary>Adds a way of shooting to the list projectiles refer to. Safe to call twice with the same shot.</summary>
        public int RegisterShot(ShotKind s)
        {
            if (s.Index >= 0 && s.Index < shots.Count && shots[s.Index] == s) return s.Index;
            s.Index = shots.Count;
            shots.Add(s);
            return s.Index;
        }

        public ShotKind Shot(int index) => shots[index];

        // ----- the pile -----

        public ReadOnlySpan<int> Pile => pile;
        public int PileOf(int item) => pile[item];
        /// <summary>
        /// When set, every change to the pile is written here as a PileAdded or PileSpent event: Id where the items came from or went to
        /// (a building, belt piece, splitter, wall, unit, or 0), Kind the item, Other and Amount the count, Pos that place.
        /// </summary>
        public EventBuffer PileLog;

        void LogPile(int item, int count, int otherId, Vec2 pos)
        {
            if (PileLog == null || count == 0) return;
            PileLog.Add(count > 0 ? CoreEvents.PileAdded : CoreEvents.PileSpent, otherId, item, Math.Abs(count), Math.Abs(count), pos);
        }

        /// <summary>Adds (or with a negative count takes) items; otherId and pos say where they came from or went to.</summary>
        public void AddToPile(int item, int count, int otherId = 0, Vec2 pos = default) { if (count < 0 && !EndlessPile) DrainStores(item, -count); if (count >= 0 || !EndlessPile) pile[item] += count; LogPile(item, count, otherId, pos); }

        /// <summary>Admin (9 Nov, the belt test bed): while on, a spend is logged but the pile never drops, so a layout runs on a full store.</summary>
        public bool EndlessPile;

        /// <summary>
        /// Refined pays double (Yassine, 11 Nov; before, 8 Nov, a plank paid one wood): where a cost asks for a raw item that has a refined form
        /// (a pair set by the game layer: wood and plank, stone and block), the pile pays the raw first and covers what is missing with the
        /// refined at StandInRate raw each, rounded up (3 wood short takes 2 planks, the half left over is spent). Only the refined the cost does
        /// not itself ask for stands in. What the refined paid for a thing is remembered under its id and comes back first on a refund.
        /// WoodItem and StandInItem are the first pair (kept for the callers that name wood).
        /// </summary>
        public int WoodItem = -1, StandInItem = -1;
        /// <summary>17 Nov, rules 24 (content 77b3db4: planks back, their own item in the fire's level 2 bill): a plank no longer pays for wood; before, StandInItem.</summary>
        public int PaysStandIn => Rules >= RulesPlanksOwn ? -1 : StandInItem;
        /// <summary>Every pair after the first: RawItems[i] is paid with RefinedItems[i]. Set by the game layer.</summary>
        public int[] RawItems = new int[0], RefinedItems = new int[0];
        public int StandInRate = 2;
        readonly System.Collections.Generic.Dictionary<long, int> refinedIn = new System.Collections.Generic.Dictionary<long, int>();

        static long PaidKey(int id, int raw) => ((long)id << 20) ^ (uint)raw;

        /// <summary>The refined item that stands in for this raw one, or -1.</summary>
        public int RefinedOf(int raw)
        {
            if (raw < 0) return -1;
            if (raw == WoodItem) return PaysStandIn;
            for (int i = 0; i < RawItems.Length; i++) if (RawItems[i] == raw) return RefinedItems[i];
            return -1;
        }

        /// <summary>Refined items needed to cover this much missing raw.</summary>
        int RefinedToCover(int missingRaw) => missingRaw <= 0 ? 0 : (missingRaw + StandInRate - 1) / StandInRate;

        /// <summary>The planks paid in place of wood for this thing, still to give back on a refund.</summary>
        public int PlanksPaidFor(int id) => RefinedPaidFor(id, WoodItem);

        public int RefinedPaidFor(int id, int raw) => refinedIn.TryGetValue(PaidKey(id, raw), out int n) ? n : 0;

        /// <summary>How many planks would stand in for this cost's wood right now (0 when the pile's wood covers it or there is no stand in).</summary>
        public int StandInFor(Cost c, float scale = 1f) => StandInFor(c, WoodItem, scale);

        /// <summary>How many refined would stand in for this cost's raw item right now.</summary>
        public int StandInFor(Cost c, int raw, float scale = 1f)
        {
            int refined = RefinedOf(raw);
            if (refined < 0) return 0;
            int need = 0, own = 0;
            for (int i = 0; i < c.Items.Length; i++)
            {
                if (c.Items[i] == raw) need += Need(c.Counts[i], scale);
                else if (c.Items[i] == refined) own += Need(c.Counts[i], scale);
            }
            return Math.Max(0, Math.Min(RefinedToCover(need - Math.Min(need, pile[raw])), pile[refined] - own));
        }

        /// <summary>Raw plus what the refined this cost does not itself need can pay of it.</summary>
        int RawAvailable(Cost c, int raw, float scale)
        {
            int refined = RefinedOf(raw);
            if (refined < 0) return pile[raw];
            int own = 0;
            for (int i = 0; i < c.Items.Length; i++) if (c.Items[i] == refined) own += Need(c.Counts[i], scale);
            return pile[raw] + Math.Max(0, pile[refined] - own) * StandInRate;
        }

        public bool CanAfford(Cost c, float scale = 1f) => MissingReason(c, scale) == null;

        /// <summary>12 Nov: what the pile lacks of a cost, item name to count (wood counts the planks that stand in), or null when it has it all.</summary>
        public Dictionary<string, int> MissingOf(Cost c, float scale = 1f)
        {
            Dictionary<string, int> m = null;
            for (int i = 0; i < c.Items.Length; i++)
            {
                int lacks = Need(c.Counts[i], scale) - RawAvailable(c, c.Items[i], scale);
                if (lacks > 0) (m = m ?? new Dictionary<string, int>())[Tables.Items[c.Items[i]]] = lacks;
            }
            return m;
        }

        /// <summary>The short reason when the pile is short, like not_enough_wood (wood and planks together short), or null.</summary>
        public string MissingReason(Cost c, float scale = 1f)
        {
            for (int i = 0; i < c.Items.Length; i++)
                if (RawAvailable(c, c.Items[i], scale) < Need(c.Counts[i], scale)) return "not_enough_" + Tables.Items[c.Items[i]];
            return null;
        }

        /// <summary>
        /// MissingReason for one more cost after what owed already holds (per item, earlier costs of the same group not yet paid): null when the
        /// pile covers them all, and then this cost is added to owed. Refined stands in for raw as in Pay.
        /// </summary>
        public string MissingReasonAfter(Cost c, float scale, int[] owed)
        {
            for (int i = 0; i < c.Items.Length; i++)
            {
                int item = c.Items[i], need = Need(c.Counts[i], scale);
                int have = pile[item] - owed[item];
                int refined = RefinedOf(item);
                if (refined >= 0) have += Math.Max(0, pile[refined] - owed[refined]) * StandInRate;
                if (have < need) return "not_enough_" + Tables.Items[item];
            }
            for (int i = 0; i < c.Items.Length; i++) owed[c.Items[i]] += Need(c.Counts[i], scale);
            return null;
        }

        public void Pay(Cost c, float scale = 1f, int toId = 0, Vec2 toPos = default)
        {
            // Everything without a stand in first, so a cost that also wants planks keeps its own.
            for (int i = 0; i < c.Items.Length; i++) if (RefinedOf(c.Items[i]) < 0) AddToPile(c.Items[i], -Need(c.Counts[i], scale), toId, toPos);
            for (int i = 0; i < c.Items.Length; i++) if (RefinedOf(c.Items[i]) >= 0) PayRaw(c.Items[i], Need(c.Counts[i], scale), toId, toPos);
        }

        /// <summary>Takes this much wood from the pile, planks for what the wood does not cover, and remembers the planks under toId.</summary>
        public void PayWood(int need, int toId, Vec2 toPos) => PayRaw(WoodItem, need, toId, toPos);

        /// <summary>Takes this much of a raw item, its refined form for what the raw does not cover (StandInRate each, rounded up), remembered under toId.</summary>
        public void PayRaw(int raw, int need, int toId, Vec2 toPos)
        {
            int refined = RefinedOf(raw);
            int fromRaw = refined < 0 ? need : Math.Min(need, Math.Max(0, pile[raw]));
            AddToPile(raw, -fromRaw, toId, toPos);
            int cover = RefinedToCover(need - fromRaw);
            if (cover <= 0) return;
            AddToPile(refined, -cover, toId, toPos);
            refinedIn[PaidKey(toId, raw)] = RefinedPaidFor(toId, raw) + cover;
        }

        public void Refund(Cost c, float scale = 1f, int fromId = 0, Vec2 fromPos = default)
        {
            for (int i = 0; i < c.Items.Length; i++)
            {
                if (RefinedOf(c.Items[i]) >= 0) RefundRaw(c.Items[i], Need(c.Counts[i], scale), fromId, fromPos);
                else AddToPile(c.Items[i], Need(c.Counts[i], scale), fromId, fromPos);
            }
        }

        /// <summary>Gives this much wood back: first the planks fromId paid in its place, then wood.</summary>
        public void RefundWood(int amount, int fromId, Vec2 fromPos) => RefundRaw(WoodItem, amount, fromId, fromPos);

        /// <summary>Gives this much of a raw item back: first the refined fromId paid in its place (each worth StandInRate), then raw for the rest.</summary>
        public void RefundRaw(int raw, int amount, int fromId, Vec2 fromPos)
        {
            int refined = RefinedOf(raw), paid = RefinedPaidFor(fromId, raw);
            int back = Math.Min(paid, RefinedToCover(amount));
            if (back > 0)
            {
                AddToPile(refined, back, fromId, fromPos);
                if (paid - back > 0) refinedIn[PaidKey(fromId, raw)] = paid - back; else refinedIn.Remove(PaidKey(fromId, raw));
            }
            int rest = amount - back * StandInRate;
            if (rest > 0) AddToPile(raw, rest, fromId, fromPos);
        }

        /// <summary>A sum of items the pile is short of, per item (amounts by item index): a raw item counts the refined the sum does not itself need.</summary>
        public bool ShortOf(int[] amounts, int item)
        {
            int refined = RefinedOf(item);
            if (refined >= 0) return amounts[item] > pile[item] + Math.Max(0, pile[refined] - amounts[refined]) * StandInRate;
            return amounts[item] > pile[item];
        }

        /// <summary>Wood plus spare planks cover this much wood.</summary>
        public bool WoodCovers(int need) => WoodItem >= 0 && pile[WoodItem] + (PaysStandIn >= 0 ? Math.Max(0, pile[PaysStandIn]) * StandInRate : 0) >= need;

        /// <summary>A thing gone without a refund (destroyed): what refined it paid is forgotten with it.</summary>
        public void ForgetPlanks(int id)
        {
            refinedIn.Remove(PaidKey(id, WoodItem));
            for (int i = 0; i < RawItems.Length; i++) refinedIn.Remove(PaidKey(id, RawItems[i]));
        }

        static int Need(float count, float scale) => Cost.Charge(count, scale);

        // ----- nodes -----

        /// <summary>Puts a resource node on the map and returns its id.</summary>
        public int AddNode(int nodeKind, int item, Vec2 pos, float radius, float amount, float purity)
        {
            if (!Nodes.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many nodes");
            Nodes.items[slot] = new Node { Id = id, Kind = nodeKind, Item = item, Pos = pos, Radius = radius, Remaining = amount, Initial = amount, Purity = purity, OccupiedBy = 0, Grove = -1 };
            return id;
        }

        /// <summary>A fresh id for a map marker the game layer keeps itself (a spawn point, a ruin).</summary>
        public int NewStaticId()
        {
            if (!Nodes.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many statics");
            Nodes.items[slot] = new Node { Id = id, Kind = -1, Item = -1, Pos = Vec2.Zero };
            Nodes.slots.Free(slot);
            return id;
        }

        // ----- the tick -----

        /// <summary>Advances the world by one tick. Events go into the buffer. Allocates nothing.</summary>
        public void Step(EventBuffer events)
        {
            if (stepThis == null) { stepSum = new long[8]; stepWorst = new long[8]; stepThis = new long[8]; }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            // 16 Nov, rules 15: the grid's cliff rule follows the rules level; a change remakes the enemies' roads.
            bool rampBoth = Rules >= RulesRampOnly;
            if (Grid.RampBothEnds != rampBoth) { Grid.RampBothEnds = rampBoth; flowDirty = true; structureVersion++; }
            bool rampAxis = Rules >= RulesFloorWalls;
            if (Grid.RampAxisOnly != rampAxis) { Grid.RampAxisOnly = rampAxis; flowDirty = true; structureVersion++; }
            bool rampStrict = Rules >= RulesRampFootprint;
            if (Grid.RampAxisStrict != rampStrict) { Grid.RampAxisStrict = rampStrict; flowDirty = true; structureVersion++; }
            Grid.JoinByRise = Rules >= RulesMeleeHeight;   // rules 100: who touches whom, not the roads
            bool sides = Rules >= RulesRampSides && Tables.RampSideStepMetres > 0;   // rules 102: off a slope's side by height
            if (Grid.SideByHeight != sides || Grid.SideStep != Tables.RampSideStepMetres) { Grid.SideByHeight = sides; Grid.SideStep = Tables.RampSideStepMetres; flowDirty = true; structureVersion++; }
            if (Tick % SimTime.TicksPerSecond == 0) CheckBlockingUnits();
            if (clearedNodes.Count > 0) SayClearedNodes(events);
            if (siteCount > 0) StepSites(events);
            CheckTreesFelled();
            if (Tick % SimTime.TicksPerSecond == 0) StepRegrow(events);
            if (Rules >= RulesClosedTile) StepUnitsOut(true);   // rules 114: whatever closed a unit's tile (not another unit), it steps out
            if (linksDirty)
            {
                long r0 = System.Diagnostics.Stopwatch.GetTimestamp();
                Relink(); Relinks++;
                long rd = System.Diagnostics.Stopwatch.GetTimestamp() - r0;
                relinkCount++; relinkSum += rd; if (rd > relinkWorst) relinkWorst = rd;
            }
            Lap(7, ref t0);
            if (flowDirty) { RefreshFlow(); FlowRefreshes++; }
            StepRoads();
            Lap(0, ref t0);

            StepSpawner(events);
            int madeFrom = events.Count; StepProduction(events); HoldMade(events, madeFrom);   // rules 149: what was made waits its handover time (World.Handover.cs)
            StepBelts(events);
            Lap(1, ref t0);

            enemyBuckets.Build(Enemies.slots, Enemies.x, Enemies.y);
            unitBuckets.Build(Units.slots, Units.x, Units.y);

            StepTowers(events);
            if (Traps.Count > 0) StepTraps(events);
            Lap(2, ref t0);
            StepGarrison(); StepUnits(events);   // FTT-323: a garrison in, out, strolling or fighting by the phase first
            Lap(3, ref t0);
            Hooks.BeforeEnemies(this, events);
            if (lanes != null && lanes.Count > 0) StepLanes(events);   // 19 Nov night: the Range's lanes
            BuildPileGrid();
            StepEnemies(events);
            Lap(4, ref t0);
            if (CrowdSpacing) SpaceOutEnemies();
            if (Rules >= RulesLeadSeen) TrackVelocities();   // rules 91: what each one is really doing, for the shots that lead
            Lap(5, ref t0);
            StepProjectiles(events);
            StepWalls();
            AgeCorpses(SimTime.Dt);
            SweepDead(events);
            StepLights();
            Lap(6, ref t0);

            Tick++;
            stepCount++;
            for (int i = 0; i < 8; i++) { if (stepThis[i] > stepWorst[i]) stepWorst[i] = stepThis[i]; stepSum[i] += stepThis[i]; stepThis[i] = 0; }
        }

        /// <summary>
        /// 14 Nov evening (Yassine: performance tracked in every build): each part of Step timed always (Stopwatch, a few hundredths of a
        /// microsecond a part), summed and worst over the ticks since the last TakeStepParts, and the belt link rebuilds. Not part of the hash.
        /// </summary>
        [SaveAdded] long[] stepSum = new long[8], stepWorst = new long[8], stepThis = new long[8];   // null in a state saved before them: made again on the next step
        [SaveAdded] int stepCount, relinkCount;
        [SaveAdded] long relinkSum, relinkWorst;

        /// <summary>Per part (PhaseNames order): milliseconds summed and the worst tick, over the ticks since the last call; then starts again.</summary>
        public int TakeStepParts(float[] sumMs, float[] worstMs)
        {
            double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (stepSum == null) { Array.Clear(sumMs, 0, sumMs.Length); Array.Clear(worstMs, 0, worstMs.Length); return 0; }
            for (int i = 0; i < 8; i++) { sumMs[i] = (float)(stepSum[i] * f); worstMs[i] = (float)(stepWorst[i] * f); stepSum[i] = 0; stepWorst[i] = 0; }
            int n = stepCount; stepCount = 0;
            return n;
        }

        /// <summary>The belt link rebuilds since the last call: how many, milliseconds summed and the worst; then starts again.</summary>
        public (int count, float sumMs, float worstMs) TakeRelinks()
        {
            double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            var r = (relinkCount, (float)(relinkSum * f), (float)(relinkWorst * f));
            relinkCount = 0; relinkSum = 0; relinkWorst = 0;
            return r;
        }

        /// <summary>12 Nov, tools only: when set, Step adds the time of each part into PhaseTime (Stopwatch ticks), named by PhaseNames.</summary>
        public bool Profile;
        /// <summary>How many times the belt links and the enemy roads were rebuilt (tools: how often something marks them dirty).</summary>
        public int Relinks, FlowRefreshes;
        public readonly long[] PhaseTime = new long[8];
        public static readonly string[] PhaseNames = { "enemy roads", "production and belts", "towers", "units", "enemies", "crowd spacing", "projectiles, walls, deaths, lights", "belt links" };
        void Lap(int phase, ref long t0)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            stepThis[phase] += now - t0;
            if (Profile) PhaseTime[phase] += now - t0;
            t0 = now;
        }

        /// <summary>Counts up each time the fields are rebuilt, so a road drawn from them is redone only then.</summary>
        public int FlowVersion { get; private set; }

        /// <summary>
        /// 11 Nov night (option B): while the lakes are frozen every walker counts the time to break a wall, so an open way over the ice beats breaking
        /// one; the rest of the year walls are free on the road and only seeksWeakSpot kinds weigh them. The one place to change it (true: always).
        /// </summary>
        bool WalkersWeighWalls => lakesFrozen || WeighWallsAlways;

        /// <summary>12 Nov, tests only for now (game design is confirming with Yassine): every walker goes round walls first all year, breaks one second.</summary>
        internal bool WeighWallsAlways { get => weighWallsAlways; set { if (weighWallsAlways != value) { weighWallsAlways = value; flowDirty = true; } } }
        bool weighWallsAlways;

        void RefreshFlow()
        {
            flowDirty = false;
            if (goalSlot < 0) return;
            FlowVersion++;
            if (LandingCell == -2) FindLandingCell();
            // 12 Nov: a change no longer rebuilds every road at once. Each class is marked stale and StepRoads builds one a tick (the shared road
            // first, then classes with an enemy on the map, in class order); until then enemies keep the road they had. A class never built yet
            // is built when first asked for.
            if (classDirty.Length != classFields.Count) { classDirty = new bool[classFields.Count]; classBuilt = new bool[classFields.Count]; }
            for (int i = 0; i < classDirty.Length; i++) classDirty[i] = true;
        }

        bool[] classBuilt = new bool[0];

        /// <summary>One stale road a tick: the shared one first, then the lowest class with an enemy on the map. Deterministic.</summary>
        void StepRoads()
        {
            if (classDirty.Length == 0) return;
            if (classDirty[0]) { BuildClass(0); return; }
            int best = int.MaxValue;
            for (int s = 0; s < Enemies.High; s++)
                if (Enemies.IsAlive(s)) { int c = kindClass[Enemies.kind[s]]; if (c >= 0 && c < best && classDirty[c]) best = c; }
            if (best != int.MaxValue) BuildClass(best);
        }

        bool[] classDirty = new bool[0];

        /// <summary>18 Nov, rules 46: how much dearer a wall that does not burn is on a shooter's road: dear enough that any way round wins.</summary>
        public const float ShooterFireproofScale = 100f;
        [NotSaved] Func<int, float> shooterWallScale;
        float ShooterWallScale(int wallId) => Walls.TryResolve(wallId, out int ws) && !Tables.Walls[Walls.items[ws].Kind].Burns ? ShooterFireproofScale : 1f;

        /// <summary>Builds this class's road now if it is stale (and the point walkers' road a wide class falls back on).</summary>
        void BuildClass(int i)
        {
            if (i < 0 || i >= classDirty.Length || !classDirty[i]) return;
            classDirty[i] = false;
            classBuilt[i] = true;
            if (goalSlot < 0) return;
            var f = classFields[i];
            if (f.Fallback != null) BuildClass(classFields.IndexOf(f.Fallback));
            ref readonly Building g = ref Buildings.items[goalSlot];
            f.CostPerHp = i == ghostClass ? 0f : Tables.BlockerCostPerHp >= 0 ? Tables.BlockerCostPerHp : classCostPerHp[i];
            bool shooters = ShooterClass(i);   // 18 Nov, rules 33 (his abbey run 00:59): archers' road crossed a wooden line a metre from its open end
            // 19 Nov night, rules 63 (his 02:05 run: runners heaped on a short wall with open ground at both ends): a class with piling kinds
            // weighs walls too, so they take a way round when there is one and pile only where there is none.
            bool pilers = Rules >= RulesPilersGoRound && PilerClass(i);
            f.WallCostPerHp = classSeeksWeakSpot[i] || WalkersWeighWalls || (classCharger[i] && !shooters && Rules >= RulesOxRoute) || (shooters && Rules >= RulesShooterPath) || pilers ? f.CostPerHp : Rules >= RulesOwnWay ? WallFlat : 0f;
            f.WallMinCost = pilers ? PilerDetourTiles * FlowField.StraightCost : 0; f.WallAddCost = Rules >= RulesOwnWay ? OpenWayFirst : 0; f.WideWalls = Rules >= RulesOwnWay;   // rules 117: any open way first
            // 18 Nov, rules 46 (Yassine via design, his abbey run 23:06: archers shooting stone and Ironbound all night): a shooter's road goes
            // round any wall its arrows cannot burn whenever there is a way round; only with none does it cross one (and shoot it, WallOnRoad).
            if (shooterWallScale == null) shooterWallScale = ShooterWallScale;
            f.WallScale = shooters && Rules >= RulesArcherBurnOnly ? shooterWallScale : null;
            long t = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (f.Swim == 2 && LandingCell >= 0)
            {
                var lc = Grid.CellCentre(LandingCell);
                float h = Grid.CellSize * 0.5f;
                f.Build(new Vec2(lc.x - h, lc.y - h), new Vec2(lc.x + h, lc.y + h), 0, lakesFrozen);
            }
            else f.Build(FootMin(g), FootMax(g), g.Id, lakesFrozen);
            if (Profile) { if (ClassTime.Length != classFields.Count) ClassTime = new long[classFields.Count]; ClassTime[i] += System.Diagnostics.Stopwatch.GetTimestamp() - t; ClassBuilds++; }
        }

        /// <summary>Tools: how many class roads were built in all (Profile).</summary>
        public int ClassBuilds;

        /// <summary>Tools: the time spent building each class's road (Profile), and that class's wide radius in cells.</summary>
        public long[] ClassTime = new long[0];
        public float ClassClearRadius(int i) => classFields[i].ClearRadius;
        public int ClassCount => classFields.Count;

        /// <summary>
        /// Where a swim only kind comes ashore (the mire eel, 8 Nov: it lands at the shore nearest the goal): the water tile with land beside it nearest the
        /// core. -1 on a map without water. Worked out once, when the map is laid (water never moves).
        /// </summary>
        public int LandingCell { get; private set; } = -2; // -2: not worked out yet

        void FindLandingCell()
        {
            LandingCell = -1;
            float best = float.MaxValue;
            var goal = GoalPos;
            for (int c = 0; c < Grid.CellCount; c++)
            {
                byte t = Grid.terrain[c];
                if (t != Grid.Water && t != Grid.FreezingWater) continue;
                bool shore = false;
                for (int d = 0; d < 4 && !shore; d++)
                {
                    int n = Neighbour(c, d);
                    if (n >= 0 && Grid.terrain[n] == Grid.Ground && !Grid.Solid(n, false)) shore = true;
                }
                if (!shore) continue;
                float d2 = Vec2.DistSq(Grid.CellCentre(c), goal);
                if (d2 < best) { best = d2; LandingCell = c; }
            }
        }

        /// <summary>The cost per hit point of a blocker for this kind: the seconds to break one hit point, in cells of walking.</summary>
        float CostPerHpFor(EnemyKind k)
        {
            if (Tables.BlockerCostPerHp >= 0) return Tables.BlockerCostPerHp;
            float dps = Math.Max(0.01f, k.Damage * k.AttacksPerSecond);
            float secondsPerCell = Grid.CellSize / Math.Max(0.1f, k.Speed);
            return FlowField.StraightCost / secondsPerCell / dps;
        }

        /// <summary>The field of the ghosts (walls cost nothing), or -1 when no ghost kind is loaded.</summary>
        int ghostClass = -1;

        void BuildBreakClasses()
        {
            kindClass = new int[Tables.Enemies.Count];
            classFields.Add(Flow);
            classCostPerHp.Add(Tables.BlockerCostPerHp >= 0 ? Tables.BlockerCostPerHp : 2f);
            classSeeksWeakSpot.Add(false); classCharger.Add(false);
            bool first = true;
            for (int i = 0; i < Tables.Enemies.Count; i++)
            {
                var k = Tables.Enemies[i];
                if (k.Flies || k.Stationary) { kindClass[i] = 0; continue; }
                if (k.Ethereal) { kindClass[i] = -1; continue; } // given its own field below
                float c = CostPerHpFor(k);
                if (k.Swims != 0)
                {
                    // Swimmers: a field of their own per way of swimming, water open to them (an eel's toward its landing tile, RefreshFlow).
                    int sw = -1;
                    for (int j = 1; j < classFields.Count; j++) if (classFields[j].Swim == k.Swims && classFields[j].Climbs == k.Climbs) { sw = j; break; }
                    if (sw < 0) { sw = classFields.Count; classFields.Add(new FlowField(Grid) { Swim = k.Swims, Climbs = k.Climbs }); classCostPerHp.Add(c); classSeeksWeakSpot.Add(k.SeeksWeakSpot); classCharger.Add(Charger(k)); }
                    kindClass[i] = sw;
                    continue;
                }
                int found = -1;
                // Same class (12 Nov): the same answer on climbing cliffs and on weighing walls. The cost per hit point of what stands in the way
                // no longer splits classes (it made 20 roads on the valley, each rebuilt at every change); the class takes its first kind's.
                for (int j = 0; j < classCostPerHp.Count; j++)
                    if (classFields[j].Climbs == k.Climbs && classSeeksWeakSpot[j] == k.SeeksWeakSpot && classCharger[j] == Charger(k) && classFields[j].Swim == 0 && classFields[j].ClearRadius == 0 && j != ghostClass) { found = j; break; }
                if (found < 0 && first) { classCostPerHp[0] = c; classFields[0].Climbs = k.Climbs; classSeeksWeakSpot[0] = k.SeeksWeakSpot; classCharger[0] = Charger(k); found = 0; }
                else if (found < 0) { found = classFields.Count; classFields.Add(new FlowField(Grid) { Climbs = k.Climbs }); classCostPerHp.Add(c); classSeeksWeakSpot.Add(k.SeeksWeakSpot); classCharger.Add(Charger(k)); }
                first = false;
                kindClass[i] = found;
            }
            // A walker wider than a tile keeps its whole body on ground: its own field, with the point walkers' field of its class to fall back on.
            for (int i = 0; i < kindClass.Length; i++)
            {
                if (kindClass[i] < 0) continue;
                var k = Tables.Enemies[i];
                if (k.Flies || k.Stationary || k.Swims != 0) continue;
                float r = k.Radius / Grid.CellSize;
                if (r < 1f) continue;
                if (Tramples(k)) r = 0f; // a trampler always has a way (Yassine, 8 Nov): it paths as a one tile walker, treading trees down, and breaks what it meets
                int point = kindClass[i], found = -1;
                for (int j = 0; j < classFields.Count; j++)
                    if (classFields[j].Fallback == classFields[point] && classFields[j].ClearRadius == r && classFields[j].IgnoreTrees == Tramples(k)) { found = j; break; }
                if (found < 0)
                {
                    found = classFields.Count;
                    classFields.Add(new FlowField(Grid) { Climbs = classFields[point].Climbs, ClearRadius = r, Fallback = classFields[point], IgnoreTrees = Tramples(k) });
                    classCostPerHp.Add(classCostPerHp[point]); classSeeksWeakSpot.Add(classSeeksWeakSpot[point]); classCharger.Add(classCharger[point]);
                }
                kindClass[i] = found;
            }
            // Ghosts pass through walls and buildings (they cost nothing to cross) but go round water and mountains like walkers.
            ghostClass = -1;
            for (int i = 0; i < kindClass.Length; i++)
            {
                if (kindClass[i] != -1) continue;
                if (ghostClass < 0) { ghostClass = classFields.Count; classFields.Add(new FlowField(Grid)); classCostPerHp.Add(0f); classSeeksWeakSpot.Add(false); classCharger.Add(false); }
                kindClass[i] = ghostClass;
            }
        }

        /// <summary>
        /// 19 Nov (content's bench: a state resumed into content with a new enemy kind crashed at its first spawn): the road classes worked out
        /// again for today's kinds, every road rebuilt. Only when the kinds outnumber the saved classes.
        /// </summary>
        public void KindsGained()
        {
            if (kindClass != null && kindClass.Length >= Tables.Enemies.Count) return;
            classFields.Clear(); classCostPerHp.Clear(); classSeeksWeakSpot.Clear(); classCharger.Clear();
            ghostClass = -1;
            BuildBreakClasses();
            classDirty = new bool[0]; classBuilt = new bool[0];
            MarkFlowDirty();
        }

        /// <summary>The field this enemy kind walks by.</summary>
        public FlowField FieldFor(int enemyKind) { EnsureBuilt(kindClass[enemyKind]); return classFields[kindClass[enemyKind]]; }

        /// <summary>A class never built yet is built now; a stale one keeps its old road until StepRoads reaches it.</summary>
        void EnsureBuilt(int i) { if (i >= 0 && i < classBuilt.Length && !classBuilt[i]) BuildClass(i); }

        /// <summary>The field an enemy of this kind standing in this cell walks by: a wide body's own, or the point walkers' where its own has no road.</summary>
        public FlowField FieldAt(int enemyKind, int cell)
        {
            EnsureBuilt(kindClass[enemyKind]);
            var f = classFields[kindClass[enemyKind]];
            return f.Fallback != null && f.dist[cell] == FlowField.Unreachable ? f.Fallback : f;
        }
        public int BreakClassCount => classFields.Count;

        /// <summary>Marks the flow field for a refresh at the start of the next tick.</summary>
        public void MarkFlowDirty() { flowDirty = true; }

        public void SetGoal(int buildingId)
        {
            if (!Buildings.TryResolve(buildingId, out int slot)) throw new ArgumentException("goal must be a building");
            GoalId = buildingId;
            goalSlot = slot;
            GoalPos = Buildings.items[slot].Pos;
            goalHalf = Buildings.items[slot].Half;
            Buildings.items[slot].Protected = true;
            flowDirty = true;
        }

        public ref readonly Building Goal => ref Buildings.items[goalSlot];
        internal ref Building GoalRef => ref Buildings.items[goalSlot];

        /// <summary>A hash of everything that matters for the outcome. Same seed and same commands give the same hash.</summary>
        public void AddToHash(ref StateHash h)
        {
            for (int part = 0; part < HashPartNames.Length; part++) AddHashPart(part, ref h);
        }

        /// <summary>The parts of the hash in order, for a report that shows which part two runs differ in (Sim.HashReport).</summary>
        public static readonly string[] HashPartNames = { "tick+rng", "pile", "enemies", "projectiles", "units", "buildings", "belt items", "walls", "forks", "belt tiles", "nodes", "sites" };

        public void AddHashPart(int part, ref StateHash h)
        {
            switch (part)
            {
                case 0: h.Add(Tick); h.Add(Rng.State); break;
                case 1: for (int i = 0; i < pile.Length; i++) h.Add(pile[i]); break;
                case 2:
                    for (int s = 0; s < Enemies.High; s++)
                        if (Enemies.IsAlive(s)) { h.Add(Enemies.IdOf(s)); h.Add(Enemies.x[s]); h.Add(Enemies.y[s]); h.Add(Enemies.hp[s]); }
                    foreach (var c in corpses) { h.Add(c.Kind); h.Add(c.Pos.x); h.Add(c.Pos.y); h.Add(c.SecondsLeft); }
                    break;
                case 3:
                    for (int s = 0; s < Projectiles.High; s++)
                        if (Projectiles.IsAlive(s)) { h.Add(Projectiles.IdOf(s)); h.Add(Projectiles.x[s]); h.Add(Projectiles.y[s]); }
                    break;
                case 4:
                    for (int s = 0; s < Units.High; s++)
                        if (Units.IsAlive(s)) { h.Add(Units.IdOf(s)); h.Add(Units.x[s]); h.Add(Units.y[s]); h.Add(Units.hp[s]); }
                    break;
                case 5:
                    for (int s = 0; s < Buildings.High; s++)
                    {
                        if (!Buildings.IsAlive(s)) continue;
                        ref readonly Building b = ref Buildings.items[s];
                        h.Add(b.Id); h.Add(b.Hp); h.Add(b.StockTotal); h.Add(b.OutTotal); h.Add(b.Progress); h.Add(b.Wrecked); h.Add(b.Paused);
                        for (int i = 0; i < b.CrossCount; i++) { h.Add(b.Crossing[i].Item); h.Add(b.Crossing[i].Dist); }
                    }
                    break;
                case 6:
                    for (int s = 0; s < BeltItems.High; s++)
                        if (BeltItems.IsAlive(s)) { h.Add(BeltItems.item[s]); h.Add(BeltItems.piece[s]); h.Add(BeltItems.dist[s]); }
                    break;
                case 7:
                    for (int s = 0; s < Walls.High; s++)
                        if (Walls.IsAlive(s)) { h.Add(Walls.items[s].Id); h.Add(Walls.items[s].Hp); }
                    break;
                case 8:
                    for (int s = 0; s < Splitters.High; s++)
                    {
                        if (!Splitters.IsAlive(s)) continue;
                        ref readonly Splitter f = ref Splitters.items[s];
                        for (int i = 0; i < f.CrossCount; i++) { h.Add(f.Crossing[i].Item); h.Add(f.Crossing[i].Dist); }
                    }
                    break;
                case 9:
                    for (int s = 0; s < BeltPieces.High; s++)
                        if (BeltPieces.IsAlive(s)) { h.Add(BeltPieces.items[s].Id); h.Add(BeltPieces.items[s].Hp); if (BeltPieces.items[s].Bridge) h.Add(1); if (BeltPieces.items[s].BurnLeft > 0) h.Add(BeltPieces.items[s].BurnLeft); }
                    break;
                case 10:
                    for (int s = 0; s < Nodes.High; s++)
                        if (Nodes.IsAlive(s)) h.Add(Nodes.items[s].Remaining);
                    break;
                case 11:
                    for (int i = 0; i < siteCount; i++) { h.Add(sites[i].Id); h.Add(sites[i].TicksLeft); h.Add(sites[i].Down); }
                    break;
            }
        }

        // ----- the spawner -----

        const int MaxSpawnJobs = 64;
        readonly float[] jobX = new float[MaxSpawnJobs], jobY = new float[MaxSpawnJobs], jobInterval = new float[MaxSpawnJobs], jobTimer = new float[MaxSpawnJobs];
        readonly int[] jobKind = new int[MaxSpawnJobs], jobLeft = new int[MaxSpawnJobs], jobTag = new int[MaxSpawnJobs], jobDone = new int[MaxSpawnJobs];
        readonly float[] jobFaceX = new float[MaxSpawnJobs], jobFaceY = new float[MaxSpawnJobs];
        /// <summary>16 Nov: each job's hit point scale (0 or 1: none). Made on the first job that has one.</summary>
        [SaveAdded(4)] float[] jobHp;
        /// <summary>19 Nov, rules 52: each job's dome holder kind plus one its enemies keep under ("follows"), 0 none; null until a row asks.</summary>
        [SaveAdded(23)] int[] jobFollows;
        /// <summary>22 Nov, rules 96: each job's break-off distance in metres or WaitsForIt (World.Paces), 0 none; null until a row asks.</summary>
        [SaveAdded(28)] float[] jobPace;
        /// <summary>10 Nov, a wave gathering by day: each one out of the job waits within jobGather metres of the spot, and leaves releaseBase + n times releaseStep seconds after Releasing turns on.</summary>
        readonly float[] jobGather = new float[MaxSpawnJobs], jobRelBase = new float[MaxSpawnJobs], jobRelStep = new float[MaxSpawnJobs];
        /// <summary>The gathered enemies count down to their release while this is on (the game turns it on when their wave is let go).</summary>
        public bool Releasing;
        int jobCount;

        /// <summary>How wide a portal is, in world units.</summary>
        public float PortalWidth = 10f;

        /// <summary>15 Nov: a portal's own width (set from the map by the game at its start), by its centre; PortalWidth for one without.</summary>
        [SaveAdded(2)] readonly List<float> portalAtX = new List<float>(), portalAtY = new List<float>(), portalAtW = new List<float>();

        public void SetPortalWidth(Vec2 centre, float width) { portalAtX.Add(centre.x); portalAtY.Add(centre.y); portalAtW.Add(width); }

        public float PortalWidthAt(Vec2 centre)
        {
            for (int i = 0; i < portalAtX.Count; i++) if (Math.Abs(portalAtX[i] - centre.x) < 0.5f && Math.Abs(portalAtY[i] - centre.y) < 0.5f) return portalAtW[i];
            return PortalWidth;
        }

        /// <summary>The gap between two walkers side by side in a rank, and between ranks: a body and a little more.</summary>
        float RankSpacing(int kind) => Tables.Enemies[kind].Radius * 2f * 1.15f * Math.Max(0.5f, CrowdSpacingScale);

        /// <summary>
        /// Level 12 (15 Nov, Yassine: "organized huge groups", "they appear as they come out of the portal"): the rank a portal lays out across its
        /// width, clamped to the walkable floor at the portal (one near rock gets its full width shifted the open way): how far it reaches to each
        /// side of the centre and how many walk abreast.
        /// </summary>
        public void RankAcross(Vec2 centre, Vec2 facing, int kind, out float left, out float right, out int perRow, out float spacing)
        {
            var k = Tables.Enemies[kind];
            var across = new Vec2(-facing.y, facing.x);
            float want = PortalWidthAt(centre), margin = k.Radius + GroupClearance;
            var mouth = centre - facing * PortalNear;
            float l = k.Flies ? want : Math.Max(0f, FreeAlong(k, mouth, across * -1f, want) - margin);
            float r = k.Flies ? want : Math.Max(0f, FreeAlong(k, mouth, across, want) - margin);
            // As wide as wanted, centred where the floor allows: what one side lacks goes to the other.
            float half = want * 0.5f;
            left = Math.Min(l, half + Math.Max(0f, half - r));
            right = Math.Min(r, half + Math.Max(0f, half - l));
            spacing = RankSpacing(kind);
            perRow = Math.Max(1, (int)((left + right) / spacing) + 1);
        }

        /// <summary>Where the index-th of a group stands as it comes out: row by row from the portal's mouth, each row the rank's width. lane: its place across, -1 to 1.</summary>
        public Vec2 RankSpot(Vec2 centre, Vec2 facing, int index, int kind, out float lane)
        {
            RankAcross(centre, facing, kind, out float left, out float right, out int perRow, out float spacing);
            var across = new Vec2(-facing.y, facing.x);
            int col = index % perRow;
            float used = (perRow - 1) * spacing, start = -left + ((left + right) - used) * 0.5f;
            float off = start + col * spacing;
            float half = Math.Max(0.01f, (left + right) * 0.5f), mid = (right - left) * 0.5f;
            lane = Math.Max(-1f, Math.Min(1f, (off - mid) / half));
            return centre + across * off - facing * PortalNear;
        }

        /// <summary>Seconds for a group of this many to walk out of the portal row by row at its pace (level 12).</summary>
        public float RankSeconds(Vec2 centre, Vec2 facing, int kind, int count)
        {
            RankAcross(centre, facing, kind, out _, out _, out int perRow, out float spacing);
            int rows = (count + perRow - 1) / perRow;
            return rows * spacing / Math.Max(0.5f, Tables.Enemies[kind].Speed);
        }
        const float PortalNear = 1f, PortalFar = 4f;

        static float Frac(float v) => v - (float)Math.Floor(v);

        /// <summary>
        /// Where the index-th enemy of a portal starts: behind the plane through centre (facing points out of it), between PortalNear and PortalFar back,
        /// spread over the width by a fixed sequence, no dice. A spot it could not walk out of moves in toward the centre, and at worst is the centre.
        /// </summary>
        public Vec2 PortalSpot(Vec2 centre, Vec2 facing, int index, int kind)
        {
            if (Rules >= RulesGroups) { var rank = RankSpot(centre, facing, index, kind, out _); if (CanStartAt(kind, rank)) return rank; }
            int i = index % 1000;
            var across = new Vec2(-facing.y, facing.x);
            float off = (Frac(i * 0.618034f) - 0.5f) * PortalWidth, back = PortalNear + Frac(i * 0.754878f) * (PortalFar - PortalNear);
            for (int tries = 0; tries < 4; tries++)
            {
                var p = centre + across * off - facing * back;
                if (CanStartAt(kind, p)) return p;
                if (tries == 0) back = PortalNear; else off *= 0.5f;
            }
            return StartSpotNear(kind, centre);
        }

        /// <summary>
        /// The nearest place to p where this kind can start (open ground with a road, water for a swimmer), searching rings of tiles out to 16:
        /// a walker never starts in a river beside its spawn point (8 Nov, a ranged walker seen standing in one). p itself when nothing nearer is found.
        /// </summary>
        Vec2 StartSpotNear(int kind, Vec2 p)
        {
            if (CanStartAt(kind, p)) return p;
            int c0 = Grid.CellOf(p), cx = c0 % Grid.Width, cy = c0 / Grid.Width;
            for (int r = 1; r <= 16; r++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int x = cx + dx, y = cy + dy;
                        if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height) continue;
                        var at = Grid.CellCentre(y * Grid.Width + x);
                        if (!CanStartAt(kind, at)) continue;
                        if (!Tables.Enemies[kind].Flies && !Grid.Joined(c0, y * Grid.Width + x)) continue; // 11 Nov night: a start spot on the floor asked for
                        float d = Vec2.DistSq(at, p);
                        if (d < bestD) { bestD = d; best = y * Grid.Width + x; }
                    }
                if (best >= 0) return Grid.CellCentre(best);
            }
            return p;
        }

        /// <summary>One enemy out of a portal now, at PortalSpot, keeping its place across the width as its lane. Returns its id, or 0 when the store is full.</summary>
        public int SpawnAtPortal(int kind, Vec2 centre, Vec2 facing, int index, int tag)
        {
            var p = PortalSpot(centre, facing, index, kind);
            int id = SpawnEnemy(kind, p, tag);
            if (id == 0) return 0;
            Enemies.TryResolve(id, out int s);
            var across = new Vec2(-facing.y, facing.x);
            float off = (p.x - centre.x) * across.x + (p.y - centre.y) * across.y;
            Enemies.laneX[s] = across.x * off; Enemies.laneY[s] = across.y * off;
            if (Rules >= RulesGroups)
            {
                RankSpot(centre, facing, index, kind, out float lane);
                Enemies.laneFrac[s] = lane;
                if (Enemies.laneX[s] == 0 && Enemies.laneY[s] == 0) Enemies.laneX[s] = 1e-4f;   // the middle of the rank walks a lane too
            }
            return id;
        }

        bool CanStartAt(int kind, Vec2 p)
        {
            if (Tables.Enemies[kind].Flies) return true;
            if (!Grid.InMap(p)) return false;
            int c = Grid.CellOf(p);
            bool ground = !Grid.Solid(c, lakesFrozen) || (Tables.Enemies[kind].Swims != 0 && Grid.Swimmable(c));
            return ground && FieldAt(kind, c).Distance[c] != FlowField.Unreachable;
        }

        /// <summary>Spawns count enemies of a kind at a point, spread evenly over the given seconds. With a facing the point is a portal's centre: see PortalSpot.</summary>
        public void AddSpawnJob(Vec2 pos, int enemyKind, int count, float overSeconds, int tag, Vec2 facing = default, float gatherRadius = 0f, float releaseBase = 0f, float releaseStep = 0f, float hpScale = 1f, int follows = -1, float paceBreakOff = 0f)
        {
            if (count <= 0) return;
            if (jobCount == MaxSpawnJobs) throw new InvalidOperationException("too many spawn jobs at once");
            int j = jobCount++;
            if (hpScale != 1f && jobHp == null) jobHp = new float[MaxSpawnJobs];
            if (jobHp != null) jobHp[j] = hpScale;
            if (follows >= 0 && jobFollows == null) jobFollows = new int[MaxSpawnJobs];
            if (jobFollows != null) jobFollows[j] = follows + 1;
            if (paceBreakOff != 0f && jobPace == null) jobPace = new float[MaxSpawnJobs];
            if (jobPace != null) jobPace[j] = paceBreakOff;
            jobX[j] = pos.x; jobY[j] = pos.y; jobKind[j] = enemyKind; jobLeft[j] = count; jobTag[j] = tag;
            jobFaceX[j] = facing.x; jobFaceY[j] = facing.y; jobDone[j] = 0;
            jobGather[j] = gatherRadius; jobRelBase[j] = releaseBase; jobRelStep[j] = releaseStep;
            jobInterval[j] = count > 1 ? Math.Max(0f, overSeconds) / count : 0f;
            jobTimer[j] = 0f;
        }

        /// <summary>19 Nov night (content's trickle): count enemies one by one, evenly over overSeconds, the first startDelay from now; one spawn job.</summary>
        public void AddTrickle(Vec2 pos, int enemyKind, int count, float overSeconds, float startDelay, int tag, Vec2 facing)
        {
            int before = jobCount;
            AddSpawnJob(pos, enemyKind, count, overSeconds, tag, facing);
            if (jobCount > before) jobTimer[jobCount - 1] = startDelay;
        }

        /// <summary>
        /// A swarm: count enemies in this many groups, secondsApart between them, the first now. A group comes out whole in one tick, on one
        /// spot, so it walks as one, or with a facing out of a portal over overSeconds. What does not divide evenly goes with the first groups.
        /// </summary>
        /// <remarks>
        /// With gatherRadius (10 Nov, a wave gathering by day) every group comes out now, spread over overSeconds, and waits within gatherRadius of pos;
        /// once Releasing is on, group g leaves g times secondsApart later, its members releaseOver apart in all: the night's own schedule.
        /// </remarks>
        public void AddSpawnGroups(Vec2 pos, int enemyKind, int count, int groups, float secondsApart, int tag, int markGroup = -1, int markTag = 0, Vec2 facing = default, float overSeconds = 0f, float gatherRadius = 0f, float releaseOver = 0f, float startDelay = 0f, int follows = -1, float paceBreakOff = 0f)
        {
            groups = Math.Max(1, Math.Min(groups, Math.Max(1, count)));
            for (int g = 0; g < groups; g++)
            {
                int before = jobCount, n = count / groups + (g < count % groups ? 1 : 0);
                AddSpawnJob(pos, enemyKind, n, overSeconds, g == markGroup ? markTag : tag, facing, gatherRadius, startDelay + g * secondsApart, n > 1 ? releaseOver / n : 0f, follows: follows, paceBreakOff: paceBreakOff);
                if (jobCount > before && gatherRadius <= 0f) jobTimer[jobCount - 1] = startDelay + g * secondsApart;
            }
        }

        /// <summary>Enemies with this tag leave their road and walk to MarchPoint. 0: none.</summary>
        public int MarchTag;
        public Vec2 MarchPoint;

        /// <summary>Forgets every enemy still waiting to come out.</summary>
        public void ClearSpawnJobs() { jobCount = 0; }

        /// <summary>Everything still waiting to come out does so within overSeconds from now (a wave that was gathering, when it is let go).</summary>
        public void HurrySpawnJobs(float overSeconds)
        {
            for (int j = 0; j < jobCount; j++)
            {
                jobInterval[j] = jobLeft[j] > 1 ? Math.Max(0f, overSeconds) / jobLeft[j] : 0f;
                jobTimer[j] = Math.Min(jobTimer[j], jobInterval[j]);
            }
        }

        /// <summary>Forgets the enemies still waiting to come out with this tag (a closed spawn point's wave).</summary>
        public void ClearSpawnJobs(int tag)
        {
            int keep = 0;
            for (int j = 0; j < jobCount; j++)
            {
                if (jobTag[j] == tag) continue;
                jobX[keep] = jobX[j]; jobY[keep] = jobY[j]; jobKind[keep] = jobKind[j]; jobLeft[keep] = jobLeft[j]; jobTag[keep] = jobTag[j];
                jobInterval[keep] = jobInterval[j]; jobTimer[keep] = jobTimer[j];
                jobGather[keep] = jobGather[j]; jobRelBase[keep] = jobRelBase[j]; jobRelStep[keep] = jobRelStep[j];
                jobFaceX[keep] = jobFaceX[j]; jobFaceY[keep] = jobFaceY[j]; jobDone[keep] = jobDone[j];
                if (jobHp != null) jobHp[keep] = jobHp[j];
                if (jobFollows != null) jobFollows[keep] = jobFollows[j];
                if (jobPace != null) jobPace[keep] = jobPace[j];
                keep++;
            }
            jobCount = keep;
        }

        /// <summary>16 Nov (ui: what is still to come): every spawn job waiting, its point, kind, count left, seconds before its next one comes out and tag.</summary>
        public void PendingJobs(System.Collections.Generic.List<(Vec2 pos, int kind, int count, float seconds, int tag)> into)
        {
            into.Clear();
            for (int j = 0; j < jobCount; j++) if (jobLeft[j] > 0) into.Add((new Vec2(jobX[j], jobY[j]), jobKind[j], jobLeft[j], Math.Max(0f, jobTimer[j]), jobTag[j]));
        }

                /// <summary>Enemies still waiting to come out.</summary>
        public int PendingSpawns
        {
            get { int n = 0; for (int j = 0; j < jobCount; j++) n += jobLeft[j]; return n; }
        }

        void StepSpawner(EventBuffer events)
        {
            for (int j = 0; j < jobCount; j++)
            {
                jobTimer[j] -= SimTime.Dt;
                while (jobLeft[j] > 0 && jobTimer[j] <= 0f)
                {
                    int made;
                    if (jobFaceX[j] != 0 || jobFaceY[j] != 0) made = SpawnAtPortal(jobKind[j], new Vec2(jobX[j], jobY[j]), new Vec2(jobFaceX[j], jobFaceY[j]), jobDone[j], jobTag[j]);
                    else
                    {
                        float a = Rng.Range(0f, 6.2831853f), r = Rng.Range(0f, 0.5f);
                        made = SpawnEnemy(jobKind[j], StartSpotNear(jobKind[j], new Vec2(jobX[j] + DetMath.Cos(a) * r, jobY[j] + DetMath.Sin(a) * r)), jobTag[j]);
                    }
                    if (made == 0) { Stats.SpawnsDelayed++; break; }
                    OnEnemySpawned?.Invoke(made, jobTag[j]);   // 16 Nov: the game layer counts what each spawn point sent
                    if (jobHp != null && jobHp[j] > 0f && jobHp[j] != 1f && Enemies.TryResolve(made, out int hs)) { Enemies.hp[hs] *= jobHp[j]; Enemies.maxHp[hs] *= jobHp[j]; }   // 16 Nov: the job's hit point scale
                    if (jobGather[j] > 0 && Enemies.TryResolve(made, out int gs))
                    {
                        Enemies.homeX[gs] = jobX[j]; Enemies.homeY[gs] = jobY[j]; Enemies.homeR[gs] = jobGather[j]; Enemies.wanderIn[gs] = 0;
                        Enemies.gatherer[gs] = true;
                        Enemies.releaseIn[gs] = jobRelBase[j] + jobDone[j] * jobRelStep[j];
                    }
                    if (jobFollows != null && jobFollows[j] > 0) Follows(made, jobFollows[j] - 1);   // rules 52: this row follows that kind
                    if (jobPace != null && jobPace[j] != 0f) Paces(made, jobPace[j]);   // rules 96: and keeps pace with it
                    jobLeft[j]--;
                    jobDone[j]++;
                    jobTimer[j] += jobInterval[j];
                }
            }
            // Drop finished jobs, keeping the order of the rest.
            int w = 0;
            for (int j = 0; j < jobCount; j++)
            {
                if (jobLeft[j] <= 0) continue;
                if (w != j)
                {
                    jobX[w] = jobX[j]; jobY[w] = jobY[j]; jobKind[w] = jobKind[j]; jobLeft[w] = jobLeft[j];
                    jobTag[w] = jobTag[j]; jobInterval[w] = jobInterval[j]; jobTimer[w] = jobTimer[j];
                    jobGather[w] = jobGather[j]; jobRelBase[w] = jobRelBase[j]; jobRelStep[w] = jobRelStep[j];
                    jobFaceX[w] = jobFaceX[j]; jobFaceY[w] = jobFaceY[j]; jobDone[w] = jobDone[j];
                    if (jobHp != null) jobHp[w] = jobHp[j];
                    if (jobFollows != null) jobFollows[w] = jobFollows[j];
                    if (jobPace != null) jobPace[w] = jobPace[j];
                }
                w++;
            }
            jobCount = w;
        }

        /// <summary>Puts one enemy on the map now. Returns its id, or 0 when the store is full.</summary>
        /// <summary>Every enemy spawned from now on has its hp and its hits times this (the game sets it each night: nightly strength, 8 Nov night).</summary>
        public float SpawnStrength = 1f;
        /// <summary>Told each enemy a spawn job puts out: its id and the job's tag (the game layer's own numbering). Not saved: the game wires it.</summary>
        public Action<int, int> OnEnemySpawned;

        public int SpawnEnemy(int kind, Vec2 pos, int tag = 0)
        {
            var e = Enemies;
            if (!e.slots.TryAlloc(out int s, out int id)) return 0;
            var k = Tables.Enemies[kind];
            e.kind[s] = kind;
            e.x[s] = pos.x; e.y[s] = pos.y;
            float hpScale = EnemyHpScale > 0 ? EnemyHpScale : 1f;   // 18 Nov: a tuning knob from content, 0 (unset) is 1
            e.hp[s] = k.Hp * SpawnStrength * hpScale; e.maxHp[s] = k.Hp * SpawnStrength * hpScale; e.strength[s] = SpawnStrength;
            if (Rules >= RulesMoons) { float f = FormMul(s, 2); e.hp[s] *= f; e.maxHp[s] *= f; }   // 16 Nov: hit points of its form as it comes out (a moon's)
            e.facing[s] = 0; e.headX[s] = 1; e.headY[s] = 0;
            e.attackCooldown[s] = 0; e.spawnCooldown[s] = k.SpawnEverySeconds;
            e.burnLeft[s] = 0; e.burnDps[s] = 0; e.slowLeft[s] = 0; e.slowFactor[s] = 1f; e.freezeLeft[s] = 0; e.stunLeft[s] = 0;
            e.goalDistance[s] = float.MaxValue;
            e.state[s] = k.Stationary ? (byte)EnemyState.Idle : (byte)EnemyState.Walking;
            e.effects[s] = 0;
            e.targetId[s] = 0;
            e.tag[s] = tag;
            e.chaseId[s] = 0;
            e.stillFor[s] = 0; e.stillX[s] = pos.x; e.stillY[s] = pos.y;
            e.stuckFor[s] = 0; e.stuckX[s] = pos.x; e.stuckY[s] = pos.y;
            e.unstickLeft[s] = 0;
            e.landed[s] = false;
            e.carry[s] = -1; e.inWater[s] = false; e.diveIn[s] = 0;
            e.smashId[s] = 0;
            for (int f = 0; f < EnemyStore.FrozenMemory; f++) e.frozenTowers[s * EnemyStore.FrozenMemory + f] = 0;
            e.doomLeft[s] = 0;
            e.futile[s] = 0;
            e.pending[s] = 0;
            e.windup[s] = 0;
            e.fireArrowIn[s] = 0; e.drawLeft[s] = 0; e.drawTarget[s] = 0; e.shieldGone[s] = false; e.raiseIn[s] = k.RaiseEverySeconds; e.raised[s] = false; e.summonNext[s] = 0; e.nextSummon[s] = k.SummonEverySeconds > 0 && k.Summons.Length > 0 ? k.Summons[0] : -1; e.summonIn[s] = e.nextSummon[s] >= 0 ? k.SummonEverySeconds : 0; e.homeR[s] = 0; e.wanderIn[s] = 0; e.gatherer[s] = false; e.releaseIn[s] = 0;
            e.ignoreUnit[s] = 0; e.pace[s] = 1f; e.idleSummonIn[s] = k.IdleSummonEverySeconds;
            // 17 Nov, rules 21 (content: thirty archers loosed their first fire arrows in one volley): the first one waits a share of the cycle, spread by slot.
            if (Rules >= RulesArcherWalls && k.FireArrowEverySeconds > 0) e.fireArrowIn[s] = k.FireArrowEverySeconds * ((s * 37) % 100) / 100f;
            e.doomed[s] = tag < 0; // a negative tag spares it from daylight (admin spawns)
            e.laneX[s] = 0; e.laneY[s] = 0; e.laneFrac[s] = 0; e.laneTX[s] = float.NaN; e.laneTY[s] = float.NaN;
            e.retargetIn[s] = (s % SimTime.TicksPerSecond) * SimTime.Dt; // 12 Nov: a wave spawns in one tick; spread its hunters' once a second target search over the second
            e.abilityIn[s] = 0; // a breath, a charge or a crush as soon as something is in reach
            e.leapLeft[s] = 0;
            e.chargeLeft[s] = 0; e.chargeWall[s] = 0; e.backLeft[s] = 0; e.trampledUntil[s] = 0; e.trapHit[s] = 0;
            return id;
        }

        /// <summary>Puts one unit on the map now. Returns its id, or 0 when the store is full.</summary>
        public int SpawnUnit(int kind, Vec2 pos, Vec2 order, bool special = false)
        {
            var u = Units;
            if (!u.slots.TryAlloc(out int s, out int id)) return 0;
            var k = Tables.Units[kind];
            u.kind[s] = kind;
            u.x[s] = pos.x; u.y[s] = pos.y;
            u.hp[s] = k.Hp; u.maxHp[s] = k.Hp;
            u.facing[s] = 0;
            u.orderX[s] = order.x; u.orderY[s] = order.y;
            u.cooldown[s] = 0;
            u.lastShotTick[s] = -100000;
            u.holdFire[s] = false;
            u.speed[s] = k.Speed;
            u.range[s] = k.Range;
            u.shot[s] = RegisterShot(k.Shot);
            u.hitsAir[s] = k.HitsAir;
            u.rule[s] = (byte)TargetRule.ClosestToGoal;
            u.state[s] = (byte)UnitState.Idle;
            u.following[s] = false;
            u.special[s] = special;
            u.targetId[s] = 0;
            u.madeBy[s] = 0;
            u.invulnerable[s] = false;
            u.burnLeft[s] = 0; u.burnDps[s] = 0;
            u.focus[s] = 0; u.attackMove[s] = false; u.destX[s] = order.x; u.destY[s] = order.y;
            u.focusFirst[s] = FocusNone;
            u.aimId[s] = 0; u.moveX[s] = 0; u.moveY[s] = 0; u.stepFromX[s] = pos.x; u.stepFromY[s] = pos.y; u.idle[s] = IdleReason.None;
            return id;
        }

        /// <summary>Units that count against UnitCap (special ones do not).</summary>
        public int OrdinaryUnitCount
        {
            get
            {
                int n = 0;
                for (int s = 0; s < Units.High; s++) if (Units.IsAlive(s) && !Units.special[s] && !IsSoldier(Units.IdOf(s))) n++;
                return n;
            }
        }
    }
}
