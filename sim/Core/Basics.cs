using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>A point or a direction on the map, in metres. y points north.</summary>
    public readonly struct Vec2 : IEquatable<Vec2>
    {
        public readonly float x;
        public readonly float y;

        public Vec2(float x, float y) { this.x = x; this.y = y; }

        public static readonly Vec2 Zero = new Vec2(0f, 0f);

        // Rounded to float at each step on every runtime (F32, 13 Nov: Unity's Mono kept these at double precision).
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(F32.Add(a.x, b.x), F32.Add(a.y, b.y));
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(F32.Sub(a.x, b.x), F32.Sub(a.y, b.y));
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(F32.Mul(a.x, k), F32.Mul(a.y, k));
        public static Vec2 operator /(Vec2 a, float k) => new Vec2(F32.Div(a.x, k), F32.Div(a.y, k));

        public float LengthSq => F32.SumSquares(x, y);                          // rounded at each step on every runtime (F32, 13 Nov)
        public float Length => F32.Sqrt(F32.SumSquares(x, y));

        public Vec2 Normalized
        {
            get
            {
                float l = Length;
                return l > 1e-6f ? new Vec2(F32.Div(x, l), F32.Div(y, l)) : Zero;
            }
        }

        public static float DistSq(Vec2 a, Vec2 b) => F32.SumSquares(F32.Sub(a.x, b.x), F32.Sub(a.y, b.y));
        public static float Dist(Vec2 a, Vec2 b) => F32.Sqrt(DistSq(a, b));

        /// <summary>Angle in degrees, 0 is east, counter clockwise.</summary>
        /// <summary>For the screen only (facing): never feed it back into a rule, Math.Atan2 may differ between machines.</summary>
        public float AngleDegrees => (float)(Math.Atan2(y, x) * 180.0 / Math.PI);

        public bool Equals(Vec2 o) => x == o.x && y == o.y;
        public override bool Equals(object obj) => obj is Vec2 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() * 31 + y.GetHashCode();
        public override string ToString() => "(" + x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ", " + y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>Fixed time step. Every Tick() moves the world forward by Dt seconds.</summary>
    public static class SimTime
    {
        public const int TicksPerSecond = 20;
        public const float Dt = 1f / TicksPerSecond;
    }

    /// <summary>
    /// Seeded random numbers (xorshift with a 64 bit state). Same seed, same numbers, on every machine.
    /// Never use System.Random in the sim: its numbers changed between .NET versions.
    /// </summary>
    public sealed class Rng
    {
        ulong state;

        public Rng(ulong seed)
        {
            // Mix the seed so seeds 1, 2, 3 do not start with similar numbers.
            state = seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
            if (state == 0) state = 1;
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public ulong State => state;

        public uint NextUInt()
        {
            ulong s = state;
            s ^= s << 13;
            s ^= s >> 7;
            s ^= s << 17;
            state = s;
            return (uint)((s * 0x2545F4914F6CDD1DUL) >> 32);
        }

        /// <summary>A number from 0 (included) to 1 (excluded).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>A number from min to max.</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>A whole number from 0 to max minus one.</summary>
        public int NextInt(int max) => max <= 0 ? 0 : (int)(NextUInt() % (uint)max);
    }

    /// <summary>
    /// Ids are one int that packs three things: which slot in its store, what kind of thing it is, and how many times that slot was reused.
    /// So looking a thing up from its id is two bit operations, and an old id of a dead thing never matches the new thing in the same slot.
    /// Layout: bits 0 to 15 slot, bits 16 to 19 kind, bits 20 to 30 generation (1 to 2047). Id 0 means "nothing".
    /// </summary>
    public static class Ids
    {
        public const int KindStatic = 0;     // map things that never move: resource nodes and markers
        public const int KindEnemy = 1;
        public const int KindProjectile = 2;
        public const int KindUnit = 3;
        public const int KindBuilding = 4;
        public const int KindBelt = 5;
        public const int KindSplitter = 6;
        public const int KindWall = 7;
        /// <summary>17 Nov, the stake trap: the fourth kind bit (19) was free, so kinds go to 15.</summary>
        public const int KindTrap = 8;

        public const int MaxGeneration = 2047;

        public static int Make(int generation, int kind, int slot) => (generation << 20) | (kind << 16) | slot;
        public static int Slot(int id) => id & 0xFFFF;
        public static int Kind(int id) => (id >> 16) & 15;
        public static int Generation(int id) => (id >> 20) & 0x7FF;
    }

    /// <summary>
    /// Hands out slots in a fixed size store and remembers which are alive.
    /// Freed slots go to the back of a queue, so reuse is spread over every slot and a generation counter takes a long time to run out.
    /// A slot whose generation reaches the maximum is retired and never handed out again, which keeps ids unique for the whole run.
    /// </summary>
    public sealed class SlotAllocator
    {
        readonly int kind;
        readonly ushort[] generation;
        readonly bool[] alive;
        readonly int[] freeQueue;
        int freeHead;
        int freeCount;

        /// <summary>One past the highest slot ever used. Loops go from 0 to High and skip dead slots.</summary>
        public int High { get; private set; }
        /// <summary>How many slots are alive now.</summary>
        public int Count { get; private set; }
        public int Capacity { get; }
        public int Kind => kind;

        public SlotAllocator(int kind, int capacity)
        {
            if (capacity < 1 || capacity > 65535) throw new ArgumentOutOfRangeException(nameof(capacity));
            this.kind = kind;
            Capacity = capacity;
            generation = new ushort[capacity];
            alive = new bool[capacity];
            freeQueue = new int[capacity];
            for (int i = 0; i < capacity; i++) freeQueue[i] = i;
            freeCount = capacity;
        }

        public bool IsFull => freeCount == 0;

        public bool TryAlloc(out int slot, out int id)
        {
            if (freeCount == 0) { slot = -1; id = 0; return false; }
            slot = freeQueue[freeHead];
            freeHead++;
            if (freeHead == Capacity) freeHead = 0;
            freeCount--;
            generation[slot]++;
            alive[slot] = true;
            Count++;
            if (slot + 1 > High) High = slot + 1;
            id = Ids.Make(generation[slot], kind, slot);
            return true;
        }

        public void Free(int slot)
        {
            if (!alive[slot]) return;
            alive[slot] = false;
            Count--;
            if (generation[slot] >= Ids.MaxGeneration) return; // retired for good
            int tail = freeHead + freeCount;
            if (tail >= Capacity) tail -= Capacity;
            freeQueue[tail] = slot;
            freeCount++;
        }

        public bool IsAlive(int slot) => alive[slot];

        public int IdOf(int slot) => Ids.Make(generation[slot], kind, slot);

        /// <summary>Turns an id back into a slot, and says no when the thing is dead or the id is of another kind.</summary>
        public bool Resolve(int id, out int slot)
        {
            slot = id & 0xFFFF;
            if (id == 0 || Ids.Kind(id) != kind || slot >= Capacity) return false;
            return alive[slot] && generation[slot] == Ids.Generation(id);
        }
    }

    /// <summary>A list of names with a small int for each, so the hot loops use ints and the screen can turn them back into names.</summary>
    public sealed class NameTable
    {
        readonly List<string> names = new List<string>();
        readonly Dictionary<string, int> index = new Dictionary<string, int>();

        public int Count => names.Count;

        public int Add(string name)
        {
            if (index.TryGetValue(name, out int i)) return i;
            i = names.Count;
            names.Add(name);
            index[name] = i;
            return i;
        }

        /// <summary>The int for a name, or -1 when the name is unknown.</summary>
        public int Find(string name) => name != null && index.TryGetValue(name, out int i) ? i : -1;

        public string this[int i] => i >= 0 && i < names.Count ? names[i] : null;

        public IReadOnlyList<string> Names => names;
    }

    /// <summary>One thing that happened during a tick, for sound and effects only. All ints, no strings, so the tick allocates nothing.</summary>
    public struct SimEvent
    {
        /// <summary>What happened. Core uses CoreEvents numbers, the game layer adds its own above 100.</summary>
        public int Type;
        /// <summary>The thing it happened to (a building, an enemy, a projectile) or 0.</summary>
        public int Id;
        /// <summary>A kind index (building kind, enemy kind, projectile kind or item, depending on Type) or -1.</summary>
        public int Kind;
        /// <summary>A second id or a count (the target of a hit, the number of enemies in a wave).</summary>
        public int Other;
        public float Amount;
        public Vec2 Pos;
    }

    public static class CoreEvents
    {
        public const int BuildingPlaced = 1;     // Id building, Kind building kind
        public const int BuildingDestroyed = 2;  // Id building, Kind building kind, Other 1 when it burnt down, Pos
        public const int ShotFired = 3;          // Id shooter, Kind projectile kind, Other the aimed enemy, Amount the aim in degrees (0 east, 90 north), Pos
        public const int Hit = 4;                // Id target, Kind damage kind, Other the attacker (an enemy hit: the building or unit that shot, 11 Nov), Amount, Pos
        public const int Died = 5;               // Id the dead thing, Kind its enemy or unit kind, Other is 1 for an enemy and 2 for a unit, Pos
        public const int ItemArrived = 6;        // Id building, Kind item
        public const int ItemProduced = 7;       // Id building, Kind item: made into its out stock (it leaves later: ItemOut)
        public const int UnitMade = 8;           // Id unit, Kind unit kind, Other the building that made it
        public const int WallDestroyed = 9;      // Id wall, Kind wall kind, Other 1 when it burnt down, Pos
        public const int BeltIgnited = 10;       // Id belt piece, Other the enemy that lit it, Pos
        public const int BuildingDamaged = 12;   // Id building, Amount damage taken since the last such event (at most one per second per building)
        public const int BeltDestroyed = 13;     // Id belt piece or splitter, Kind 0 for a belt piece and 1 for a splitter, Pos
        public const int TowerFrozen = 14;       // Id tower, Other the enemy, Amount seconds
        public const int LightBurnStarted = 11;  // Id enemy, Kind enemy kind, Pos: daylight will kill it within LightKillSeconds
        public const int PileAdded = 15;         // Id where from (building, belt piece, splitter, wall, unit, or 0), Kind item, Other count, Pos there
        public const int PileSpent = 16;         // Id where to (or 0), Kind item, Other count, Pos there
        public const int NodeEmptied = 17;       // Id node, Kind item, Pos: nothing left to dig or gather
        public const int ProjectileLanded = 19;  // Id the shooter, Kind projectile kind, Other effect milliseconds (0 none), Amount splash radius, Pos where it came down (hit or miss)
        public const int EnemySpawned = 20;      // Id the new enemy, Kind its kind, Other the enemy that dropped it, Amount 1 when raised from a corpse, Pos
        public const int AttackWindup = 23;      // Id enemy, Kind its kind, Other wind-up length in ticks, Pos its target: a swing starts, the hit lands when it ends
        public const int NodeRegrown = 22;       // Id node, Kind item, Pos node: a bare node has something to give again (a tree grown back)
        public const int NodeRemoved = 24;       // Id node, Kind item, Pos node: a tree is gone from the map (a covered stump, or taken down)
        public const int NodeSprouted = 25;      // Id the new node, Kind item, Pos node: a grove grew a new tree
        public const int BuildStarted = 26;      // Id the thing, Kind its building or wall kind (-1 belt or fork), Amount seconds, Pos: a frame stands, the price is paid
        public const int BuildDone = 27;         // Id, Kind, Pos: the frame became the real thing
        public const int TakeDownStarted = 28;   // Id, Kind, Amount seconds, Pos: it keeps working until TakeDownDone
        public const int TakeDownDone = 29;      // Id, Kind, Pos: it is gone and its refund is in the pile
        public const int TakeDownCancelled = 30; // Id, Kind, Pos: a second Take down: it stays
        public const int WallRepaired = 21;      // Id wall, Other who mended it (a building, a unit, or 0), Amount hit points
        public const int Bounced = 18;           // Id target, Kind projectile kind, Other the shooter, Pos: a hit that did no damage (immune or armoured)
        public const int EnemyLeapt = 31;        // Id enemy, Kind its kind, Other the wall it leaps, Amount seconds in the air, Pos where it lands
        public const int FireBreath = 32;        // Id the one breathing, Kind facing in whole degrees (0 east, counter-clockwise), Other half angle in whole degrees, Amount cone length in metres, Pos the mouth
        // 33 was Smashed (the old colossus smash): unused.
        public const int CaughtFire = 34;        // Id the wall piece, building, belt tile or unit, Kind 0 wall piece, 1 building, 2 belt tile, 3 unit, Other the enemy that lit it, Amount burn seconds, Pos its centre
        public const int ChargeStarted = 35;     // Id the ox, Kind its enemy kind, Other the wall piece it runs at, Amount seconds the run takes, Pos the point it aims for
        public const int ChargeHit = 36;         // Id the ox, Kind 1 the piece broke outright, 0 it still stands, Other the wall piece, Amount the damage, Pos where it hit
        public const int TreeTrampled = 38;      // Id the tree (node), Kind its item, Other the enemy that trod it down, Pos the tree (NodeRemoved fires too; no wood)
        public const int Surfaced = 42;          // Id the swimmer, Kind its enemy kind, Pos where: it comes up out of the water onto land (the drowned, the mire eel)
        public const int ItemLost = 41;          // Id where it was taken from (a belt piece or a building), Kind the item, Other the enemy that took it, Pos there (the carrion kite's dive)
        public const int EnemyShot = 40;         // Id the enemy, Kind its kind, Other the building it shot, Amount the damage, Pos where it stands (a ranged enemy, the bone archer: its arrow flies over walls)
        public const int UnitThrown = 39;        // Id the unit, Kind its unit kind, Other the ox, Amount metres it flew, Pos where it lands (the charge's line hit)
        public const int FireArrow = 43;         // Id the archer, Kind its kind, Other the building, Amount the damage, Pos the building: a fire arrow flies (the damage lands with it)
        public const int ShieldBurnt = 44;       // Id the enemy, Kind its kind, Other the shooter whose fire did it, Pos the enemy: its shield is gone for good
        public const int BossSpecial = 46;       // Id the boss, Kind its kind, Other how many it raised, Amount the radius in metres, Pos the boss: the necromancer's call (each raised one: EnemySpawned, Other the boss, Amount 1)
        public const int TowerDry = 47;          // Id the tower, Kind its building kind, Other the enemy in range it could not shoot, Pos the tower: empty with a target in range (at most one per 3 s per tower)
        public const int FireArrowDraw = 50;     // Id the archer, Kind its kind, Other the building it aims at, Amount the seconds of the draw, Pos the building: the bow drawn with a burning arrow, FireArrow follows at release (none if it dies first)
        public const int Pierced = 55;           // 17 Nov (world, the ballista bolt): Id the enemy, Kind its place in the chain (0 the first target), Other the shooter, Amount the damage, Pos where it stood
        public const int BoltRest = 56;          // 17 Nov: Id the shooter, Kind 1 in the air (a flyer was last), 0 on the ground, Pos where a piercing bolt comes to rest (the last hit plus a short overshoot)
        public const int TrapSprung = 58;        // 17 Nov, the stake trap: Id the trap, Kind the charges it has left, Other the enemy impaled, Amount the damage, Pos the enemy
        public const int TrapGone = 59;          // Id the trap, Kind why (0 its charges spent, 1 burnt, 2 broke on what a shield pushed it into, 3 taken down), Pos its middle
        public const int TrapBurning = 60;       // Id the trap, Other the archer, Amount the seconds it burns, Pos its middle: a fire arrow set it alight (FireArrow is raised too, Other the trap)
        public const int TrapPushed = 61;        // Id the trap, Other the enemy pushing it (a shield husk), Pos its middle: it moves ahead of that enemy until it hits something of ours
        public const int TrapHit = 62;           // Id the trap, Other what it broke on (a building, wall or unit), Amount the damage, Pos there: the pushed trap hurts it once and is gone
        public const int DomeUp = 68;            // 19 Nov, rules 49: Id the enemy holding the dome, Kind its kind, Other how many it can shelter, Amount the radius in metres, Pos where it stands
        public const int DomeDown = 69;          // Id the enemy that held it (gone or its shield burnt), Kind its kind, Pos where it stood: everyone in it is in the open again
        public const int Sheltered = 70;         // Id the enemy now sheltering, Kind its kind, Other the dome's holder, Pos where it stands: it walks in the dome from now on
        public const int Unsheltered = 71;       // Id the enemy, Kind its kind, Other the dome's holder, Pos where it stands: out of that dome (the dome went down, or it died)
        public const int ClimbStarted = 75;      // 19 Nov night, rules 61: Id the climber, Kind its kind, Other the wall piece, Amount the row it starts from, Pos where it stands
        public const int ClimbedOn = 76;         // Id the climber, Kind its kind, Other the one it stepped on (0: an empty spot), Amount that one's row, Pos the head it stands on (the clonk)
        public const int ClimbTop = 77;          // Id the climber, Kind its kind, Other the wall piece, Pos the wall top it reached
        public const int ClimbLanded = 78;       // Id the climber, Kind its kind, Other the wall piece, Pos where it lands on the far side: it goes on from there
        public const int Loaded = 80;            // 19 Nov night, rules 68: Id the thrower, Kind its kind, Other the one it loads (a live enemy of its throwsKind, standing beside it), Amount the flight in seconds, Pos where it will come down: it goes into the sling and flies at once
        public const int JunkThrown = 83;        // 19 Nov night, rules 86: Id the thrower, Kind the item, Other the belt piece it landed on (its id), Amount the flight in seconds (0: at once), Pos where it landed
        public const int DomeCracked = 85;       // 19 Nov night, rules 90: Id the holder, Kind its kind, Other the shooter, Amount the seconds it stays down, Pos where it stands: every tower hurts it and those under it till DomeRestored
        public const int DomeRestored = 86;      // 19 Nov night, rules 90: Id the holder, Kind its kind, Pos where it stands: the crack has closed, the dome stops tower shots again
        public const int JunkDropped = 84;       // 19 Nov night, rules 86: Id the belt piece, Kind the item, Pos where it fell: junk at a belt's open end falls off and is gone
        public const int EnemyLeft = 82;         // 19 Nov night (the Range): Id the enemy, Kind its kind, Other its lane (0 the first), Amount 0 at the lane's end, 1 held a spawn period at a wall (rules 88), Pos where it left: gone, no death and no body
        public const int ThrownLanded = 81;      // Id the thrown one, Kind its kind, Other its life left (rounded), Amount the damage its landing dealt, Pos where it landed: from here it walks and fights as usual
        /// <summary>ShotFired's Kind for a thrown live enemy (rules 68): Other is the thrown one's id, Amount the flight in seconds.</summary>
        public const int ThrownBody = -2;
        public const int ClimbBlocked = 79;      // Id the climber, Kind its kind, Other the wall piece (a kind that blocks climbers), Pos the top: it bumps and slides back to the rear
        public const int FuseLit = 73;           // 19 Nov, rules 54: Id the enemy with a fuse, Kind its kind, Amount the fuse in seconds, Pos where it stands: it reached its target (its laugh)
        public const int Exploded = 74;          // Id the enemy, Kind its kind, Amount the blast radius in metres, Pos the blast: it blew up and is gone this tick (no body)
        public const int PileFormed = 72;        // 19 Nov, rules 51: Id the wall piece, Kind its wall kind, Other the first to climb, Amount how many press on it, Pos the spot on the piece: the pile is high enough, the next ones climb over (each raises EnemyLeapt)
        public const int RuinCleared = 67;     // 18 Nov, rules 40: Id the ruin (the fallen piece's id), Kind its wall kind, Pos its middle: taken down
        public const int RuinRestored = 66;      // 18 Nov, rules 40: Id the new piece, Kind its wall kind, Other the ruin's id, Pos its middle: built up again
        public const int TrapSprungBig = 65;     // 18 Nov: the same fields as the TrapSprung of the same tick, raised only when the one impaled is big (a kind marked big, or as wide as the trap's bigRadius)
        public const int SignalChanged = 64;     // 17 Nov: Id the signal block (a watcher), Kind 1 now on, 0 now off, Pos the block
        public const int EnemyStruck = 63;       // Id the enemy, Kind its kind, Other the building or wall it struck, Amount the damage, Pos where: every blow (17 Nov, for its strike to be drawn; a building's Hit stays once a second)
        public const int ShotLanding = 57;       // 17 Nov: Id the shooter, Kind the projectile, Other the flight in ms, Amount the splash radius, Pos where it lands (a splash shot, after the lead)
        public const int Resisted = 54;          // Id the enemy, Kind the damage kind, Other the shooter, Amount the share taken off (0 to 1, 0.75 a quarter got through), Pos: a hit cut by a resistance or armour, right after its Hit (14 Nov; all of it stopped: Bounced)
        public const int Staggered = 53;         // Id the enemy, Kind its kind, Other who hit it (the player's own), Amount seconds it cannot strike, Pos: a sword hit stopped its blow (13 Nov)
        public const int ShotAimed = 52;         // Id the shooter, Other the aimed enemy, Pos where that enemy stood when the shot left (12 Nov: the shot is drawn there even when it died this tick); right after ShotFired
        public const int MeleeSwing = 51;        // Id the swinger, Kind the arc in degrees, Other the aim in whole degrees (0 east, 90 north), Amount the reach in metres, Pos the swinger: a swing that hits every enemy on its floor inside that arc
        public const int Summoned = 49;          // Id the caller, Kind the kind called, Other the called one's id, Amount its place in the caller's list (1 the first), Pos where it stands: a caller's summons (the called one also raises EnemySpawned, Other the caller, Amount 2: summoned, not raised from a body)
        public const int ItemOut = 48;          // Id the building, Kind the item, Other where it went (a belt piece, a fork or a building), Pos there: an item really left a maker's or extractor's out stock (ItemProduced is when it was made)
        public const int GroundCrushed = 37;     // Id the one that crushed, Kind how many units it killed, Amount the full reach in metres, Pos its centre (each dead unit raises Died this tick)
    }

    /// <summary>A fixed size list of events. When it is full, extra events are dropped: they are only for sound and effects.</summary>
    public sealed class EventBuffer
    {
        readonly SimEvent[] items;
        public int Count { get; private set; }
        public int Dropped { get; private set; }

        public EventBuffer(int capacity) { items = new SimEvent[Math.Max(16, capacity)]; }

        public void Clear() { Count = 0; Dropped = 0; }

        /// <summary>Removes the first n events and keeps the rest in order (events added after the last read). Allocates nothing.</summary>
        public void DropFirst(int n)
        {
            if (n >= Count) { Clear(); return; }
            if (n <= 0) return;
            Array.Copy(items, n, items, 0, Count - n);
            Count -= n;
            Dropped = 0;
        }

        public void Add(int type, int id, int kind, int other, float amount, Vec2 pos)
        {
            if (Count == items.Length) { Dropped++; return; }
            ref SimEvent e = ref items[Count++];
            e.Type = type; e.Id = id; e.Kind = kind; e.Other = other; e.Amount = amount; e.Pos = pos;
        }

        public ReadOnlySpan<SimEvent> Span => new ReadOnlySpan<SimEvent>(items, 0, Count);
        public SimEvent this[int i] => items[i];
    }

    /// <summary>A small, fast, deterministic hash (FNV 1a, 64 bit) for proving two runs are identical.</summary>
    /// <summary>
    /// Sine and cosine in plain float arithmetic: every machine gets the same bits, which Math.Sin does not promise (a replay made on a Mac
    /// must match on a phone). Good to about five decimal places, plenty for a spawn offset or a cone.
    /// </summary>
    public static class DetMath
    {
        const float Pi = 3.14159265f, Tau = 6.2831853f, HalfPi = 1.57079633f;

        public static float Sin(float x)
        {
            x -= Tau * (float)Math.Floor((x + Pi) / Tau);
            if (x > HalfPi) x = Pi - x;
            else if (x < -HalfPi) x = -Pi - x;
            float x2 = x * x;
            return x * (1f + x2 * (-0.16666667f + x2 * (0.008333331f + x2 * (-0.00019840874f + x2 * 2.7525562e-6f))));
        }

        public static float Cos(float x) => Sin(x + HalfPi);
    }

    public struct StateHash
    {
        ulong h;
        public static StateHash Start() { StateHash s; s.h = 14695981039346656037UL; return s; }
        public void Add(int v) { unchecked { for (int i = 0; i < 4; i++) { h ^= (byte)(v >> (8 * i)); h *= 1099511628211UL; } } }
        public void Add(float v) { Add(BitConverter.SingleToInt32Bits(v)); }
        public void Add(bool v) { Add(v ? 1 : 0); }
        public void Add(ulong v) { Add((int)v); Add((int)(v >> 32)); }
        public ulong Value => h;
    }
}
