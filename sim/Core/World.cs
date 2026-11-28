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
    }
}
