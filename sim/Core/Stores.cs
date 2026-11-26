using System;

namespace Hollowtide.Core
{
    // The moving things live in "struct of arrays" stores: one array per field, one slot per thing.
    // Loops go from slot 0 to High and skip dead slots. The public side is read-only spans for the screen;
    // the sim writes the internal arrays directly.

    public enum EnemyState : byte { Walking = 0, Attacking = 1, Dying = 2, Idle = 3 }
    public enum UnitState : byte { Idle = 0, Walking = 1, Attacking = 2 }

    /// <summary>
    /// 20 Nov: what every store of slotted things shares (the five stores repeated it): its slots, and the questions asked of them.
    /// </summary>
    public abstract class SlotStore
    {
        internal readonly SlotAllocator slots;
        protected SlotStore(int kind, int capacity) { slots = new SlotAllocator(kind, capacity); }

        public int High => slots.High;
        public int Count => slots.Count;
        public int Capacity => slots.Capacity;
        public bool IsAlive(int slot) => slots.IsAlive(slot);
        public int IdOf(int slot) => slots.IdOf(slot);
        public bool TryResolve(int id, out int slot) => slots.Resolve(id, out slot);
    }

    public sealed class EnemyStore : SlotStore
    {
        internal readonly int[] kind;
        internal readonly float[] x, y, hp, maxHp, facing;
        /// <summary>What its hits are multiplied by: the strength of the night it came out on (nightly strength, 8 Nov night); 1 by default.</summary>
        internal readonly float[] strength;
        internal readonly float[] attackCooldown, spawnCooldown;
        internal readonly float[] burnLeft, burnDps, slowLeft, slowFactor, freezeLeft, stunLeft;
        internal readonly float[] goalDistance;
        internal readonly byte[] state, effects;
        internal readonly int[] targetId;
        /// <summary>A free number per enemy the game layer may use (a marker for guards and the like).</summary>
        internal readonly int[] tag;
        /// <summary>What it is heading for when it does not go for the goal (a building or unit id), and when to look again.</summary>
        /// <summary>Seconds left before light kills it, and whether that has started.</summary>
        internal readonly float[] doomLeft;
        /// <summary>Seconds spent hitting a unit it cannot hurt, and the unit it then gave up on (it walks past that one).</summary>
        internal readonly float[] futile;
        internal readonly int[] ignoreUnit;
        /// <summary>Seconds left of a swing being wound up (0: none).</summary>
        internal readonly float[] windup;
        /// <summary>Seconds to its next fire arrow (the bone archer, 10 Nov); and a shield burnt away by fire (the shield husk), for the rest of its life.</summary>
        internal readonly float[] fireArrowIn;
        /// <summary>11 Nov evening: seconds left of a fire arrow's draw (0: not drawing) and the building it aims at.</summary>
        internal readonly float[] drawLeft;
        internal readonly int[] drawTarget;
        internal readonly bool[] shieldGone;
        /// <summary>The necromancer's seconds to its next raise; and an enemy raised from a corpse (it leaves no corpse again).</summary>
        internal readonly float[] raiseIn;
        internal readonly bool[] raised;
        /// <summary>Seconds to the next summons, and how many of its Summons list it has called so far.</summary>
        internal readonly float[] summonIn;
        internal readonly int[] summonNext;
        internal readonly int[] nextSummon;
        /// <summary>26 Nov, rules 132: its walking pace times this (a summoner's "speed" coefficient); 0, as in a save from before, means 1. Read through World.WalkSpeed.</summary>
        [SaveAdded(35)] internal readonly float[] pace; [SaveAdded(39)] internal readonly float[] idleSummonIn;   // rules 139: seconds to its next idle call (World.SummonAtLife.cs)
        /// <summary>A day roamer (10 Nov): it wanders within homeR of home and goes for what comes close; homeR 0 for every other enemy. wanderX/Y and wanderIn: where it strolls to next, and when it picks again.</summary>
        internal readonly float[] homeX, homeY, homeR, wanderX, wanderY, wanderIn;
        /// <summary>Part of a wave gathering by day (10 Nov): leashed till World.Releasing, then it leaves after releaseIn seconds.</summary>
        internal readonly bool[] gatherer;
        internal readonly float[] releaseIn;
        /// <summary>How far to the side of the road it walks, kept from the portal so a wave stays a front. 0, 0: on the road.</summary>
        internal readonly float[] laneX, laneY;
        /// <summary>15 Nov, level 12: its place across the floor as a share of the half width, -1 one side to 1 the other, kept from its rank at the portal.</summary>
        [SaveAdded(2)] internal readonly float[] laneFrac;
        /// <summary>Level 12: the point across the floor it steers for, found every few ticks (CorridorStep); NaN until the first look.</summary>
        [SaveAdded(2)] internal readonly float[] laneTX, laneTY;
        /// <summary>Damage already on its way in single target projectiles (added at launch, removed on arrival): shooters skip an enemy it covers.</summary>
        internal readonly float[] pending;
        internal readonly bool[] doomed;
        internal readonly int[] chaseId;
        /// <summary>A big boss's stall guard: where it last stood and how long it has not moved from there (World.GuardStall).</summary>
        internal readonly float[] stillFor, stillX, stillY;
        /// <summary>"No enemy is ever stuck" (8 Nov night): a walker still for 3 s walks straight to unstickX/Y through whatever boxes it in, for unstickLeft seconds at most.</summary>
        internal readonly float[] unstickX, unstickY, unstickLeft;
        /// <summary>22 Nov, the stuck watch (World.WatchStuck): where it stood when it last made progress, and for how long it has not since.</summary>
        [SaveAdded(28)] internal readonly float[] stuckX, stuckY, stuckFor;
        /// <summary>A swim only kind that has come ashore at its landing tile (World.LandingCell): from then on it walks the land to bite.</summary>
        internal readonly bool[] landed;
        /// <summary>Feel (8 Nov): the item a carrion kite carries off (-1 none; gone with it when it dies), a swimmer in the water now, a dive winding up.</summary>
        internal readonly int[] carry;
        internal readonly bool[] inWater;
        internal readonly float[] diveIn;
        /// <summary>For a breaker: the wall or building it is going to smash, or 0.</summary>
        internal readonly int[] smashId;
        /// <summary>The towers this enemy already froze, FrozenMemory slots per enemy, used by freeze-once kinds.</summary>
        internal readonly int[] frozenTowers;
        internal const int FrozenMemory = 4;
        internal readonly float[] retargetIn;
        /// <summary>Seconds to its next breath or smash.</summary>
        internal readonly float[] abilityIn;
        /// <summary>A leap over a wall: seconds left in the air, and where it took off from and lands.</summary>
        internal readonly float[] leapLeft, leapFromX, leapFromY, leapToX, leapToY;
        /// <summary>A charge (the ox): seconds of run left (0 not charging) and the wall piece it runs at; leapTo holds the point it aims for.</summary>
        internal readonly float[] chargeLeft;
        /// <summary>The way it heads, as a unit vector: what the rules use (facing in degrees is for the screen).</summary>
        internal readonly float[] headX, headY;
        internal readonly int[] chargeWall;
        /// <summary>17 Nov, rules 22: the tick until which a charge's trample does not hurt it again (one hit per charge that runs it over).</summary>
        [SaveAdded(9)] internal readonly int[] trampledUntil;
        /// <summary>17 Nov: the last stake trap that impaled it (one crossing, one hit).</summary>
        [SaveAdded(10)] internal readonly int[] trapHit;
        /// <summary>Seconds left to back off before a charge's run (0: not backing off).</summary>
        internal readonly float[] backLeft;

        public EnemyStore(int capacity) : base(Ids.KindEnemy, capacity)
        {
            kind = new int[capacity];
            x = new float[capacity]; y = new float[capacity]; hp = new float[capacity]; maxHp = new float[capacity]; facing = new float[capacity]; strength = new float[capacity];
            attackCooldown = new float[capacity]; spawnCooldown = new float[capacity];
            burnLeft = new float[capacity]; burnDps = new float[capacity]; slowLeft = new float[capacity]; slowFactor = new float[capacity]; freezeLeft = new float[capacity]; stunLeft = new float[capacity];
            goalDistance = new float[capacity];
            state = new byte[capacity]; effects = new byte[capacity];
            targetId = new int[capacity];
            tag = new int[capacity];
            chaseId = new int[capacity];
            stillFor = new float[capacity]; stillX = new float[capacity]; stillY = new float[capacity];
            unstickX = new float[capacity]; unstickY = new float[capacity]; unstickLeft = new float[capacity];
            stuckX = new float[capacity]; stuckY = new float[capacity]; stuckFor = new float[capacity];
            landed = new bool[capacity];
            carry = new int[capacity]; inWater = new bool[capacity]; diveIn = new float[capacity];
            smashId = new int[capacity];
            frozenTowers = new int[capacity * FrozenMemory];
            doomLeft = new float[capacity];
            futile = new float[capacity];
            ignoreUnit = new int[capacity];
            pending = new float[capacity];
            windup = new float[capacity];
            fireArrowIn = new float[capacity]; drawLeft = new float[capacity]; drawTarget = new int[capacity]; shieldGone = new bool[capacity]; raiseIn = new float[capacity]; raised = new bool[capacity]; summonIn = new float[capacity]; summonNext = new int[capacity]; nextSummon = new int[capacity]; pace = new float[capacity]; idleSummonIn = new float[capacity];
            homeX = new float[capacity]; homeY = new float[capacity]; homeR = new float[capacity]; wanderX = new float[capacity]; wanderY = new float[capacity]; wanderIn = new float[capacity];
            gatherer = new bool[capacity]; releaseIn = new float[capacity];
            laneX = new float[capacity];
            laneY = new float[capacity];
            laneFrac = new float[capacity]; laneTX = new float[capacity]; laneTY = new float[capacity];
            doomed = new bool[capacity];
            retargetIn = new float[capacity];
            abilityIn = new float[capacity];
            leapLeft = new float[capacity]; leapFromX = new float[capacity]; leapFromY = new float[capacity]; leapToX = new float[capacity]; leapToY = new float[capacity];
            chargeLeft = new float[capacity]; chargeWall = new int[capacity]; trampledUntil = new int[capacity]; trapHit = new int[capacity]; backLeft = new float[capacity]; headX = new float[capacity]; headY = new float[capacity];
        }


        public ReadOnlySpan<int> Kind => kind;
        public ReadOnlySpan<float> X => x;
        public ReadOnlySpan<float> Y => y;
        public ReadOnlySpan<float> Hp => hp;
        /// <summary>Waiting on the dead soil for its turn to march (a wave gathering by day).</summary>
        public ReadOnlySpan<bool> Gathering => gatherer;
        /// <summary>A day roamer's leash, in metres round its home point; 0 for a plain enemy.</summary>
        public ReadOnlySpan<float> HomeRadius => homeR;
        /// <summary>The shield husk's shield burnt away by fire (10 Nov): draw it without its shield.</summary>
        public ReadOnlySpan<bool> ShieldGone => shieldGone;
        /// <summary>A summoner's seconds to its next summons (the necromancer's next boss), and the kind it will call; -1 and 0 once its list is done or for any other enemy.</summary>
        public ReadOnlySpan<float> SummonIn => summonIn;
        public ReadOnlySpan<int> NextSummonKind => nextSummon;
        public ReadOnlySpan<float> MaxHp => maxHp;
        /// <summary>Degrees, 0 is east, counter clockwise.</summary>
        public ReadOnlySpan<float> Facing => facing;
        public ReadOnlySpan<byte> State => state;
        /// <summary>Bits of the Effects enum.</summary>
        public ReadOnlySpan<byte> EffectBits => effects;
        /// <summary>What it is attacking now (a wall, a building, a unit) or 0.</summary>
        public ReadOnlySpan<int> TargetId => targetId;
        /// <summary>19 Nov night (ui's bat alert): the building or unit it has picked to go for (a flyer's least guarded building), from the tick it picks; 0 on the road.</summary>
        public ReadOnlySpan<int> ChaseId => chaseId;
        /// <summary>12 Nov, for the screen: the way it is walking (a unit vector), which can differ from Facing while it turns to strike.</summary>
        public ReadOnlySpan<float> HeadX => headX;
        public ReadOnlySpan<float> HeadY => headY;
        /// <summary>The item it carries (a carrion kite after a dive), -1 for none.</summary>
        public ReadOnlySpan<int> CarryItem => carry;
        /// <summary>A swimmer in lake or river water now (the drowned, the mire eel).</summary>
        public ReadOnlySpan<bool> InWater => inWater;
    }

    public sealed class ProjectileStore : SlotStore
    {
        internal readonly int[] kind;      // projectile kind (for drawing)
        internal readonly int[] shot;      // index into World.shots, how it hits
        internal readonly float[] x, y, vx, vy;
        internal readonly float[] targetX, targetY;
        internal readonly int[] targetId;
        internal readonly int[] sourceId;
        internal readonly float[] damage;
        internal readonly bool[] hitsAir;
        internal readonly float[] startX, startY, age;
        /// <summary>What this projectile counts on its target's pending damage (0 for splash shots).</summary>
        internal readonly float[] pending;

        public ProjectileStore(int capacity) : base(Ids.KindProjectile, capacity)
        {
            kind = new int[capacity]; shot = new int[capacity];
            x = new float[capacity]; y = new float[capacity]; vx = new float[capacity]; vy = new float[capacity];
            targetX = new float[capacity]; targetY = new float[capacity];
            targetId = new int[capacity]; sourceId = new int[capacity];
            damage = new float[capacity];
            hitsAir = new bool[capacity];
            startX = new float[capacity]; startY = new float[capacity]; age = new float[capacity];
            pending = new float[capacity];
        }


        /// <summary>Where it was fired from, and seconds since (for drawing an arc).</summary>
        public ReadOnlySpan<float> StartX => startX;
        public ReadOnlySpan<float> StartY => startY;
        public ReadOnlySpan<float> Age => age;
        /// <summary>Where it is headed now (the target's position, updated while the target lives).</summary>
        public ReadOnlySpan<float> TargetX => targetX;
        public ReadOnlySpan<float> TargetY => targetY;
        /// <summary>Who fired it (a building or unit id).</summary>
        public ReadOnlySpan<int> SourceId => sourceId;
        public ReadOnlySpan<int> Kind => kind;
        public ReadOnlySpan<float> X => x;
        public ReadOnlySpan<float> Y => y;
        /// <summary>Metres per second.</summary>
        public ReadOnlySpan<float> VX => vx;
        public ReadOnlySpan<float> VY => vy;
        public ReadOnlySpan<int> TargetId => targetId;
    }

    /// <summary>10 Nov: a dead enemy's body where it fell, for SecondsLeft more (a necromancer may stand it up again). Kind is its enemy kind.</summary>
    public struct Corpse
    {
        public int Kind;
        public Vec2 Pos;
        public float SecondsLeft;
    }

    public sealed class UnitStore : SlotStore
    {
        internal readonly int[] kind;
        internal readonly float[] x, y, hp, maxHp, facing;
        internal readonly float[] orderX, orderY, cooldown;
        /// <summary>The tick of its last shot (walking or standing), -1000 before any: lets the screen play a shot over a walk.</summary>
        internal readonly int[] lastShotTick;
        /// <summary>Hands busy (gathering, loading, unloading, mending): it does not shoot, walking or standing, until this is cleared.</summary>
        internal readonly bool[] holdFire;
        internal readonly float[] speed, range;
        internal readonly int[] shot;          // index into World.shots
        internal readonly bool[] hitsAir;
        internal readonly byte[] rule, state;
        internal readonly bool[] following;
        /// <summary>Healed this tick (11 Nov, near the core): the screen shows a green plus while it is true.</summary>
        internal readonly bool[] healing;
        /// <summary>Hidden from the plain unit list (the game layer shows it its own way).</summary>
        internal readonly bool[] special;
        internal readonly int[] targetId;
        internal readonly int[] madeBy;
        /// <summary>Takes no damage (an admin switch).</summary>
        internal readonly bool[] invulnerable;
        /// <summary>Seconds of fire left on it (a dragon's breath) and what it takes a second while it burns.</summary>
        internal readonly float[] burnLeft, burnDps;
        /// <summary>10 Nov orders: the enemy it was told to attack (0 none), and an attack-move's end point it walks on to between fights.</summary>
        internal readonly int[] focus;
        internal readonly bool[] attackMove;
        internal readonly float[] destX, destY;
        /// <summary>11 Nov "Focus first" (SetFocus): which enemies it shoots before the others, a World.Focus* code; 0 none set (its own rule).</summary>
        internal readonly int[] focusFirst;
        /// <summary>11 Nov night: why this unit is doing nothing (IdleReason: None while it walks or fights, NoTarget standing with no enemy in reach, NoPath stopped short of where it was sent by a wall, a cliff or water).</summary>
        internal readonly IdleReason[] idle;
        /// <summary>12 Nov, for the screen only: the enemy it is aiming at, kept between shots while it walks, cleared when that one dies or leaves its range (0 none).</summary>
        internal readonly int[] aimId;
        /// <summary>12 Nov, for the screen only: which way it moved this tick (a unit vector; 0, 0 standing).</summary>
        internal readonly float[] moveX, moveY;
        internal readonly float[] stepFromX, stepFromY;

        public UnitStore(int capacity) : base(Ids.KindUnit, capacity)
        {
            kind = new int[capacity];
            x = new float[capacity]; y = new float[capacity]; hp = new float[capacity]; maxHp = new float[capacity]; facing = new float[capacity];
            orderX = new float[capacity]; orderY = new float[capacity]; cooldown = new float[capacity];
            lastShotTick = new int[capacity];
            holdFire = new bool[capacity];
            speed = new float[capacity]; range = new float[capacity];
            shot = new int[capacity];
            hitsAir = new bool[capacity];
            rule = new byte[capacity]; state = new byte[capacity];
            following = new bool[capacity];
            healing = new bool[capacity];
            special = new bool[capacity];
            targetId = new int[capacity];
            madeBy = new int[capacity];
            invulnerable = new bool[capacity];
            burnLeft = new float[capacity]; burnDps = new float[capacity];
            focus = new int[capacity]; attackMove = new bool[capacity]; destX = new float[capacity]; destY = new float[capacity];
            focusFirst = new int[capacity];
            idle = new IdleReason[capacity];
            aimId = new int[capacity]; moveX = new float[capacity]; moveY = new float[capacity]; stepFromX = new float[capacity]; stepFromY = new float[capacity];
        }


        /// <summary>The enemy each unit was ordered to attack (AttackTarget, or the one an attack-move engaged), 0 none.</summary>
        public ReadOnlySpan<int> Focus => focus;
        /// <summary>On an attack-move (AttackMove): it fights what it meets and walks on to its end point.</summary>
        public ReadOnlySpan<bool> AttackMoving => attackMove;
        public ReadOnlySpan<bool> Healing => healing;
        /// <summary>Each unit's "Focus first" choice as a World.Focus* code (0: none set). Sim.FocusOf(id) gives it as its rule word.</summary>
        public ReadOnlySpan<int> FocusFirst => focusFirst;
        public ReadOnlySpan<IdleReason> Idle => idle;
        public ReadOnlySpan<int> AimId => aimId;
        public ReadOnlySpan<float> MoveX => moveX;
        public ReadOnlySpan<float> MoveY => moveY;
        public ReadOnlySpan<int> Kind => kind;
        public ReadOnlySpan<float> X => x;
        public ReadOnlySpan<float> Y => y;
        public ReadOnlySpan<float> Hp => hp;
        public ReadOnlySpan<float> MaxHp => maxHp;
        /// <summary>The building that made each unit (its id), 0 for one not made by a building.</summary>
        public ReadOnlySpan<int> MadeBy => madeBy;
        public ReadOnlySpan<float> Facing => facing;
        public ReadOnlySpan<byte> State => state;
        public ReadOnlySpan<byte> Rule => rule;
        public ReadOnlySpan<bool> Following => following;
        /// <summary>True for a unit the game layer draws itself (the player's own character). Skip these in a plain unit list.</summary>
        public ReadOnlySpan<bool> Special => special;
        public ReadOnlySpan<int> TargetId => targetId;
        /// <summary>Seconds of fire left on it, 0 when it does not burn.</summary>
        public ReadOnlySpan<float> BurnLeft => burnLeft;
    }

    /// <summary>
    /// Every item riding on any belt. Each belt piece keeps a queue of its items through a linked "next" int:
    /// the head is the item closest to the end of the piece, next points at the item behind it.
    /// </summary>
    public sealed class BeltItemStore : SlotStore
    {
        internal readonly int[] item;
        internal readonly int[] piece;   // slot of the belt piece it rides on
        internal readonly float[] dist;  // metres from the start of the piece
        internal readonly int[] next;    // the item behind it on the same piece, or -1

        public BeltItemStore(int capacity) : base(Ids.KindStatic, capacity)
        {
            item = new int[capacity]; piece = new int[capacity]; dist = new float[capacity]; next = new int[capacity];
        }

        public ReadOnlySpan<int> Item => item;
        /// <summary>The slot of the belt piece in World.BeltPieces.</summary>
        public ReadOnlySpan<int> Piece => piece;
        public ReadOnlySpan<float> Distance => dist;
    }

    // The few things that rarely change: plain structs with public fields. The screen reads them through
    // ReadOnlySpan, the sim changes them through ref.

    /// <summary>Why a building is not working. NoRecipe: its hoppers hold items that no recipe takes together (a combiner given a pair it has no recipe for).
    /// NoWayOut: a storehouse holding its own stock with no belt drawn out of it (FTT-080 review; it keeps its stock, nothing is full).</summary>
    public enum StallReason : byte { None = 0, NodeEmpty = 1, NoInput = 2, OutputFull = 3, Frozen = 4, NoRecipe = 5, NothingPicked = 6, PileEmpty = 7, UnitCap = 8, Paused = 9, NoTaker = 10, NoWayOut = 11 }

    /// <summary>
    /// Why a tower that holds ammo holds its fire (11 Nov evening). OnlyImmune: every enemy in its range is one none of its ammo hurts (a ghost under rocks).
    /// TooClose: the only ones it could hurt stand inside its minimum range. Both at once say TooClose: there is one it could hurt, only too near.
    /// </summary>
    public enum HoldFire : byte { None = 0, OnlyImmune = 1, TooClose = 2 }

    /// <summary>
    /// 11 Nov night (DESIGN.md "audit": every idle thing names its reason): why a building is doing nothing right now, one code for every kind, for the
    /// card and the light. None: it is working. NoAmmo: a tower with nothing to fire. WrongAmmo: its ammo hurts none of the enemies in its range.
    /// HoldingFire: the one it could hurt is inside its minimum range. NoTarget: a tower with ammo and no enemy in range. The rest are the maker's stall.
    /// </summary>
    public enum IdleReason : byte
    {
        None = 0, NoAmmo = 1, WrongAmmo = 2, HoldingFire = 3, NoTarget = 4, NoInput = 5, OutputFull = 6, Frozen = 7, Paused = 8,
        NodeEmpty = 9, NoRecipe = 10, NothingPicked = 11, PileEmpty = 12, UnitCap = 13, NoPath = 14,
        /// <summary>14 Nov evening (his iron arrows packed at a router whose every exit led to a flame tower): a router with an item waiting and nothing it gives into takes that item.</summary>
        NoTaker = 15,
        /// <summary>26 Nov (FTT-080 review): a storehouse holding its own stock with no belt drawn out of it. It keeps what it holds; a belt out gives it out.</summary>
        NoWayOut = 16,
    }

    /// <summary>The light on a standing building. None: no light at all; its reason says NotLit or Grace.</summary>
    public enum BuildingLight : byte { None = 0, Green = 1, Amber = 2, Red = 3 }

    /// <summary>
    /// Why a light shows what it shows. None: green. NotLit: a kind that has no light, a frame or a ruin (World.LightOfId answers it for belts and walls too). Grace: the first 3 seconds of standing.
    /// NoTrees and RockEmpty: StallReason.NodeEmpty, for an extractor with a FewNodes limit and one without. WrongMix: StallReason.NoRecipe. FewTrees: fewer than the kind's FewNodes left in reach.
    /// Slow and BackingUp: under half of the last 10 seconds at work, the second because the way out was full. GoalLow and GoalGoingOut: the goal's hit points.
    /// </summary>
    public enum LightReason : byte
    {
        None = 0, NoTrees = 1, NoInput = 2, OutputFull = 3, Frozen = 4, WrongMix = 5, NothingPicked = 6, PileEmpty = 7,
        FewTrees = 8, BackingUp = 9, Slow = 10, LowShots = 11, EmptyShots = 12, QuietStore = 13, NoBelt = 14, PileLow = 15, GoalLow = 16, GoalGoingOut = 17,
        RockEmpty = 18, NotLit = 19, Grace = 20, Paused = 21, FeedSlow = 22,
    }

    /// <summary>
    /// A field added after saves were made (13 Nov evening): a save from before it loads, the field left at its default. Read by the game's
    /// Snapshot; any other change of a saved type's shape still refuses the save. Only on a field of a class: a struct held in an array (Building,
    /// BeltPiece...) is written without its shape, so a field added to one cannot be told apart in an old save.
    /// 15 Nov (his day 5 save refused by the next build): each one says from which save generation on it is saved, so a save made between two
    /// generations loads too, with exactly the fields it had. Generation 1 is every field added up to the build he plays on 15 Nov (c24b967);
    /// a field added later takes the next number (Snapshot.TopGeneration is the highest in use). A save made before any is generation 0.
    /// </summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class SaveAddedAttribute : System.Attribute
    {
        public readonly int Since;
        public SaveAddedAttribute(int since = 1) { Since = since; }
    }

    /// <summary>
    /// 14 Nov: a field no longer saved, kept only so a save made while it was can still be read (read from such a save, never written). The
    /// type converts it after loading. Same rule as SaveAdded: a field of a class only. Since: the first save generation without it.
    /// </summary>
    /// <summary>16 Nov: a field the game state never holds (whole earlier states the game layer keeps, which saved inside a save would nest). Not written, not read, not in the shape; a restore leaves it as it was.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    /// <remarks>25 Nov: a restore builds objects without running field initializers; each [NotSaved] field then takes the value of the object it replaces (Snapshot.Reader.ReadFields), so an initializer is safe again.</remarks>
    public sealed class NotSavedAttribute : System.Attribute { }

    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class SaveRemovedAttribute : System.Attribute
    {
        public readonly int Since;
        public SaveRemovedAttribute(int since = 1) { Since = since; }
    }

    public struct Building
    {
        public int Id;
        /// <summary>Paused by the player (11 Nov): takes no input and starts no new batch; one under way finishes. StallReason.Paused.</summary>
        public bool Paused;
        public int Kind;
        public Vec2 Pos;
        public int Rotation;
        public float Hp, MaxHp;
        public float Half;              // half the size, the footprint is Pos plus and minus Half
        /// <summary>Items waiting inside (a tower's hopper, a refiner's inputs, a fire's count), indexed by item.</summary>
        public int[] Stock;
        public int StockTotal;
        /// <summary>A tower's shots left from an item already opened (wood gives ten arrows a log), indexed by item. Not counted in Stock.</summary>
        public int[] Shots;
        /// <summary>0 wood (as built), 1 stone, 2 iron: set by the steps of its ladder that change what it is made of. The world swaps the look on it.</summary>
        public byte Material;
        /// <summary>A dragon's fire on it: seconds left and damage per second (wood only; stone takes its share at once).</summary>
        public float BurnLeft, BurnDps;
        /// <summary>Items made and waiting to leave on a belt, indexed by item.</summary>
        public int[] Out;
        public int OutTotal;
        /// <summary>For a tower: the item it shoots now (the last one that arrived), or -1.</summary>
        public int Ammo;
        public float Cooldown;
        /// <summary>A tower: the full wait after its last shot (Reload reads Cooldown against it).</summary>
        public float ReloadSeconds;
        /// <summary>A tower's reload, 0 just shot, 1 ready.</summary>
        public readonly float Reload => ReloadSeconds > 0 ? Math.Max(0f, Math.Min(1f, 1f - Cooldown / ReloadSeconds)) : 1f;
        /// <summary>0 to 1 for a refiner or barracks making something.</summary>
        public float Progress;
        public int Recipe;
        /// <summary>A barracks (9 Nov): per recipe, the turn it last started on (0 never), so it takes turns, least recent first. RecipeTurn counts the starts.</summary>
        public int[] RecipeStartedAt;
        public int RecipeTurn;
        public TargetRule Rule;
        public Vec2 Rally;
        /// <summary>Fire rate multiplier (1 normal, 1.5 when something speeds it up).</summary>
        public float RateScale;
        /// <summary>Seconds left frozen (does not shoot).</summary>
        public float FrozenLeft;
        /// <summary>Where its giving sides lead, taken in turn: belts, forks, buildings touching them.</summary>
        public OutWay[] OutWays;
        public int OutWayCount;
        /// <summary>An extractor working a circle: the node kind it works (or -1), its NodeSlot being the node it works now.</summary>
        public int NodeKind;
        /// <summary>A merge's input belts: the tiles giving into its taking sides, and whose turn is next.</summary>
        public int[] InPieces;
        public int InPieceCount, InRoundRobin;
        /// <summary>A merge's other feeders: buildings whose giving side touches one of its taking sides (slots).</summary>
        public int[] InFrom;
        public int InFromCount;
        /// <summary>A merge's feeding forks: forks touching its taking sides (slots).</summary>
        public int[] InForks;
        public int InForkCount;
        /// <summary>A junction: the side (0 north, 1 east, 2 south, 3 west) it last gave an item out on, 255 before the first. Only for the screen, out of the hash.</summary>
        public byte LastOutSide;
        public int OutRoundRobin;
        /// <summary>A merge's items crossing its tile, the first in the lead, one spacing apart like on a belt.</summary>
        public ForkItem[] Crossing;
        public int CrossCount;
        public int NodeSlot;             // an extractor's node, or -1
        public float ExtractCarry;
        /// <summary>Cannot be destroyed by damage (the goal: its hit points stop at 0 and the game layer decides).</summary>
        public bool Protected;
        public int TargetId;
        /// <summary>A tower told to attack one enemy (AttackTarget, 10 Nov): it shoots that one whenever it is in range, its own rule otherwise; 0 none.</summary>
        public int Focus;
        /// <summary>11 Nov "Focus first" (SetFocus): which enemies a tower shoots before the others, a World.Focus* code; 0 none set (its own rule).</summary>
        public int FocusFirst;
        /// <summary>The tick from which an empty tower may raise TowerDry again (at most one per 3 s).</summary>
        public int DryNextTick;
        /// <summary>11 Nov evening: why a tower with ammo is not shooting while enemies are in its range (the card says it); None when it shoots, is empty or sees no one. Looked at twice a second.</summary>
        public HoldFire HoldFire;
        /// <summary>Why it is doing nothing right now (IdleReason), every tick, for every standing building; None while it works. Screen only, out of the hash.</summary>
        public IdleReason Idle;
        /// <summary>The ticks a tower last ran dry, and the time before that (0: never), for the "feed too slow" light.</summary>
        internal int DryLastTick, DryPrevTick;
        /// <summary>The tick from which HoldFire is looked at again.</summary>
        public int HoldNextTick;
        /// <summary>For a tower: 0 to 100, items delivered against shots it could fire, over the last 10 seconds.</summary>
        public float FedPercent;
        internal float[] FedDelivered;
        internal float[] FedPossible;
        internal int ArrivedThisTick;
        /// <summary>Destroyed by enemies: a ruin on the spot. It does nothing until rebuilt (Rebuild) or dismantled for the full refund (Remove).</summary>
        public bool Wrecked;
        /// <summary>A frame: it blocks and can be hit, and does nothing else until it has risen (World.Sites).</summary>
        public bool Rising;
        /// <summary>Why it is idle: none, node_empty, no_input, output_full, frozen, no_recipe, nothing_picked, pile_empty.</summary>
        public StallReason Stall;
        /// <summary>The light on its roof and why, redone every tick (World.Lights.cs).</summary>
        public BuildingLight Light;
        public LightReason LightReason;
        /// <summary>The tick it last began to stand, and the tick something last arrived in it.</summary>
        internal int StoodTick, ArrivedTick;
        /// <summary>The light its judgement asks for now, and since when (World.Lights: it shows only once that has held LightHoldTicks).</summary>
        /// <summary>
        /// The building card (8 Nov evening): items made and used, and shots, per 10 s bucket over the last minute (6 buckets, items x 6 for the first
        /// two). Made on first count (World.CountRate); RateBucket is the 10 s bucket they were last moved to.
        /// </summary>
        internal int[] MadeBuckets, UsedBuckets, ShotBuckets;
        internal int RateBucket;
        internal BuildingLight PendingLight;
        internal LightReason PendingReason;
        internal int PendingSince;
        /// <summary>One bit per tick of the light's window: did it work. WorkCount counts the bits set, IdleTicks the ticks in a row at nothing.</summary>
        internal ulong[] WorkBits;
        internal int WorkCount, IdleTicks;
        /// <summary>The last reason it waited, for the amber light; belts and buildings giving into it; nodes left in its reach, counted once a second.</summary>
        internal StallReason LastStall;
        internal int BeltsIn, NodesInReach;
        /// <summary>An unloader: the item it takes from the pile, -1 for nothing picked.</summary>
        public int UnloaderItem;
        /// <summary>The tick an enemy last hit it (0 never). Dismantling is refused for 3 seconds after.</summary>
        public int LastHitTick;
        internal float PendingDamage;
        internal int LastDamageEventTick;

        public Vec2 Min => new Vec2(Pos.x - Half, Pos.y - Half);
        public Vec2 Max => new Vec2(Pos.x + Half, Pos.y + Half);
        public int HopperItem => Ammo;
        /// <summary>For a tower: the item its last shot used (-1 before the first). The UI shows it on the tower's counter.</summary>
        public int LastShotItem;
    }

    /// <summary>A stretch of belt the enemies destroyed, waiting to be laid again.</summary>
    public struct BeltGap
    {
        public Vec2 From, To;
        /// <summary>The tile, and the side it gave by: PlaceBeltPiece(Pos, Out) lays it again.</summary>
        public Vec2 Pos;
        public int Out;
    }

    public enum BeltNext : byte { None = 0, Piece = 1, Splitter = 2, Building = 3 }

    public enum OutWayKind : byte { BeltStart = 0, Fork = 2, Building = 3 }

    /// <summary>One way out of a building's giving side. Slot is the belt tile, fork or building.</summary>
    public struct OutWay
    {
        public OutWayKind Kind;
        public int Slot;
    }

    /// <summary>One belt tile. It gives by Out; In follows from who feeds it, and a tile whose In is not behind it turns inside itself.</summary>
    public struct BeltPiece
    {
        public int Id;
        /// <summary>The piece (slot plus one) that last handed an item onto this one, 0 none: two feeders (behind and a side join) take turns.</summary>
        public int LastFromPlus1;
        /// <summary>A bridge tile: it runs straight, over the belt below it or over nothing when that belt has gone, and never touches what crosses it.</summary>
        public bool Bridge;
        /// <summary>A water belt tile (it may stand on water; it pays and refunds the water belt's price).</summary>
        public bool Water;
        /// <summary>Its tile, as a cell and as that tile's centre.</summary>
        public int Cell;
        public Vec2 Pos;
        /// <summary>The sides items come in and leave by: 0 north, 1 east, 2 south, 3 west.</summary>
        public byte In, Out;
        /// <summary>
        /// 12 Nov, the belt rule: the side it was drawn from plus one (it takes from there and never turns by itself); 0 for a tile laid under the
        /// old rule (a save from before 12 Nov), whose In follows its neighbours as it did.
        /// </summary>
        public byte DrawnInPlus1;
        /// <summary>The middles of those two sides: where its items start and end.</summary>
        public Vec2 From, To;
        /// <summary>Its length along the items' way: one tile.</summary>
        public float Length;
        public float Speed;
        public int Head, Tail, ItemCount;
        public BeltNext NextType;
        public int NextSlot;
        /// <summary>True when the front item is waiting because nothing takes it.</summary>
        public bool Stopped;
        /// <summary>Seconds left on fire. A burning piece stops moving its items until the fire is out.</summary>
        public float BurnLeft;
        /// <summary>Fire damage per second while it burns (a dragon's breath); 0 for a fire that only stops its items.</summary>
        public float BurnDps;
        public float Hp, MaxHp;
        /// <summary>A frame: nothing comes onto it until it has risen.</summary>
        public bool Rising; public byte Tier;   // Tier: 26 Nov, rules 131, how many steps of the belt's ladder it has taken (0 plain; World.BeltTiers.cs); a struct in an array takes no SaveAdded, older saves are refused
    }

    /// <summary>
    /// One item sliding through a fork or a merge: from where it came in to the tile's centre, then on to the side it leaves by. Way is
    /// -1 until the centre chooses. Dist runs along those two legs, at belt speed.
    /// </summary>
    public struct ForkItem
    {
        public int Item;
        public float Dist, Leg1, Leg2;
        public Vec2 From, To;
        public int Way;
        /// <summary>Its way filled and another can take it: it is sliding back to the centre to choose again.</summary>
        public bool Back;
    }

    public struct Splitter
    {
        public int Id;
        /// <summary>Its tile, as a cell and as that tile's centre.</summary>
        public int Cell;
        public Vec2 Pos;
        public int Rotation;
        /// <summary>The items crossing the tile, the first in the lead, one spacing apart like on a belt.</summary>
        public ForkItem[] Crossing;
        public int CrossCount;
        /// <summary>The leading item inside, or -1.</summary>
        public readonly int Held => CrossCount > 0 ? Crossing[0].Item : -1;
        public int[] Outs;
        public int OutCount;
        public int RoundRobin;
        public float Hp, MaxHp;
        /// <summary>Buildings it touches on a taking side (slots): it gives into each like into one more belt.</summary>
        public int[] Into;
        public int IntoCount;
        /// <summary>Forks touching it that it passes items on to, and the one that feeds it (or -1).</summary>
        public int[] Next;
        public int NextCount, Up;
        /// <summary>How many final ways out lie behind this fork (its belts, its buildings, the forks after it): its fair share upstream.</summary>
        public int Weight;
        /// <summary>Turn-taking credit per way (smooth weighted turns: belts, then the buildings, then the next forks).</summary>
        public int[] Credit;
        /// <summary>A frame: nothing comes into it until it has risen.</summary>
        public bool Rising;
    }

    /// <summary>One wall piece: one tile edge, From and To its two corners.</summary>
    public struct Wall
    {
        public int Id;
        public int Kind;
        public Vec2 From, To;
        /// <summary>The cell south or west of its edge, and whether it is that cell's north edge (otherwise its east edge).</summary>
        public int Cell;
        public bool North;
        public float Hp, MaxHp;
        public float BurnLeft;
        public float BurnDps;
        /// <summary>How many enemies have hit it on tick AttackersTick. Only ever read in that tick, so it is no part of the game's state.</summary>
        public int Attackers, AttackersTick;
        /// <summary>The wall kind it was upgraded from (UndoWallUpgrade brings that one back), -1 when it was built as it is.</summary>
        public int UpgradedFrom;
        /// <summary>A frame: it stands with a tenth of its hit points until it has risen.</summary>
        public bool Rising;
    }

    /// <summary>17 Nov, one stake trap: a strip of Tiles tiles from the centre of its first tile (From) to that of its last (To).</summary>
    public struct Trap
    {
        public int Id;
        public int Kind;
        public Vec2 From, To;
        public int Tiles;
        /// <summary>Charges left (the stakes still standing, out of the kind's Charges).</summary>
        public int Charges;
        /// <summary>Seconds left to burn (0: not alight).</summary>
        public float BurnLeft;
        /// <summary>The enemy pushing it ahead (a shield), 0 when none: it then impales nobody and moves with that enemy.</summary>
        public int PushedBy;
        public Vec2 Mid => (From + To) * 0.5f;
    }

    /// <summary>A resource node on the map (a wood, a quarry, a seam).</summary>
    public struct Node
    {
        public int Id;
        public int Kind;        // index in Tables.NodeKinds
        public int Item;        // what it gives
        public Vec2 Pos;
        public float Radius;
        public float Remaining;
        public float Initial;
        public float Purity;    // 0.5, 1 or 2: how fast an extractor pulls from it
        public int OccupiedBy;  // building id or 0
        /// <summary>The grove it belongs to (World.AddGrove), or -1.</summary>
        public int Grove;
        /// <summary>What it grows back per second (0: never), up to MaxAmount, times World.RegrowMultiplier.</summary>
        public float RegrowPerSecond, MaxAmount;
        /// <summary>Seconds an extractor takes per item from this node (its kind's rate), or 0 to use the extractor's own.</summary>
        public float SecondsPerItem;
    }

    /// <summary>A small fixed store for the few structs above.</summary>
    public sealed class StructStore<T> : SlotStore where T : struct
    {
        internal readonly T[] items;

        public StructStore(int kind, int capacity) : base(kind, capacity)
        {
            items = new T[capacity];
        }

        public ReadOnlySpan<T> Items => items;
        public ref readonly T Get(int slot) => ref items[slot];
    }
}
