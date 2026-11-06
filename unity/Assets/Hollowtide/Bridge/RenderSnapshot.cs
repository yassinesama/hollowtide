using System.Collections.Generic;
using System;

namespace Hollowtide.Bridge
{
    // Everything the screen needs from one tick of the sim, as plain arrays, made once at start and
    // refilled after every tick. The World scripts read only this, never the sim itself, so the sim can
    // run on its own thread (desktop) and the renderers never see a half finished tick.
    //
    // Positions are sim metres: x east, y north. The World maps x to Unity X and y to Unity Z.
    // Moving things (enemies, units) are stored by sim slot, so slot 17 is always pooled model 17.
    public sealed class RenderSnapshot
    {
        // Clock
        public int Tick;
        public int Day;
        public byte Phase;          // 0 day, 1 dusk, 2 night
        public float SecondsLeftInPhase;
        public byte Season;         // 0 summer, 1 winter
        public bool LakesFrozen;
        public int Speed = 1;
        public byte Outcome;        // 0 running, 1 won, 2 lost

        // The global pile, indexed by item number (names in ISimSource.ItemNames).
        public readonly int[] Pile = new int[64];

        // Hearthfire
        public int HearthId;
        public float HearthX, HearthY;
        public int HearthLevel, HearthUnitCap, HearthWoodToNext;
        // How often keep-spawning monsters come out as a batch (the admin panel's row).
        public float SpawnBatchSeconds = 10f;
        // The tutorial, while one runs (State.Tutorial). The strings and the list are the sim's own, read only.
        public bool TutActive, TutDone, TutStalled, TutFinished, TutWantsRealGame, TutHasSpot, TutIsLine;
        public int TutStep, TutSteps;
        // The enemies' roads, one list of tile centres per seen rift. A new list each time they change,
        // never changed after, so the same object can sit in every snapshot.
        public IReadOnlyList<IReadOnlyList<UnityEngine.Vector2>> Roads;
        // What the coming night sends: one row per kind of enemy. NightCount 0 means none coming.
        public const int MaxNightGroups = 8;
        public int NightCount;
        public readonly string[] NightKind = new string[MaxNightGroups];
        public readonly int[] NightTotal = new int[MaxNightGroups], NightGroups = new int[MaxNightGroups];
        public readonly float[] NightSecondsApart = new float[MaxNightGroups];
        public string TutText, TutTouchText, TutSay, TutHelperText, TutTouchHelperText, TutBarKind;
        public string[] TutBar;
        public float TutSpotX, TutSpotY, TutFromX, TutFromY, TutToX, TutToY;
        // The core's bill for its next level: item index, how many it asks, how many came. Empty at the top level.
        public const int MaxBill = 8;
        public int BillCount;
        public readonly int[] BillItem = new int[MaxBill], BillAsked = new int[MaxBill], BillDelivered = new int[MaxBill];
        public float HearthHp = 1f, HearthMaxHp = 1f;
        // Rifts, in the order of MapView.Rifts: open, seen (an outpost or the map shows it), tonight's wave.
        public int RiftCount;
        public readonly bool[] RiftOpen = new bool[32], RiftVisible = new bool[32];
        public readonly List<(int enemy, int count)>[] RiftWave = NewWaves();
        static List<(int, int)>[] NewWaves() { var a = new List<(int, int)>[32]; for (int i = 0; i < a.Length; i++) a[i] = new List<(int, int)>(); return a; }
        public float OutpostSees = 14f;
        public float HearthReveal;
        public bool HearthLit = true;

        // Hero
        public float HeroX, HeroY, HeroFacing, HeroHp01;
        public bool HeroHasMoveTo;            // walking toward HeroMoveTo: where the walk order really stops him
        public float HeroMoveToX, HeroMoveToY;
        public byte HeroWeapon;     // 0 bow, 1 sword
        public int HeroStackItem = -1, HeroStackCount, HeroStackMax = 10;
        // The two columns on his back, in their fixed places (left, right): item and count each.
        public int HeroStackItemA = -1, HeroStackCountA, HeroStackItemB = -1, HeroStackCountB;
        public float EndlessPerMinute;
        public readonly float[] SpawnRates = new float[64];
        public float WaveMultiplier = 1f;   // the admin wave size (State.WaveMultiplier)
        public bool HeroShooting;   // he shoots this moment, also while walking (State.Hero.Shooting)
        public byte HeroState;      // 0 idle, 1 walking, 2 gathering, 3 loading, 4 unloading, 5 shooting, 6 dead
        public const byte HeroDead = (byte)Hollowtide.Game.HeroState.Dead, HeroWalking = (byte)Hollowtide.Game.HeroState.Walking;
        public float AuraRadius = 6f;
        public float HeroRespawnIn;
        public bool HeroLeading;

        // Moving things, indexed by sim slot
        public readonly Movers Enemies;
        public readonly Movers Units;

        // Projectiles and belt items: a packed list, no slot meaning
        public int ProjectileCount;
        public readonly float[] ProjX, ProjY, ProjDirX, ProjDirY;
        // Where each shot left from and where it is headed, for drawing it on an arc.
        public readonly float[] ProjStartX, ProjStartY, ProjTargetX, ProjTargetY;
        public readonly float[] ProjSpeed;   // metres a second, from the sim's velocity
        public readonly int[] ProjKind;

        public int BeltItemCount;
        public readonly float[] ItemX, ItemY, ItemDirX, ItemDirY;
        public readonly float[] ItemSpeed;   // metres a second along ItemDir: 0 when the belt is stopped (full output, on fire)
        public readonly int[] ItemKind;

        // Things that change rarely. Each list has a version that goes up when it changes, so a
        // renderer rebuilds only then.
        public int BeltVersion;
        // One tile in world units, for the world and the UI, which do not reference the sim.
        public const float TileSize = Hollowtide.Game.GameContent.TileSize;
        public int BeltCount;
        // One entry per tile: its centre, the sides items come in and leave by (0 north, 1 east, 2 south,
        // 3 west), and the middles of those two sides (on a tile that turns, not a straight line).
        public readonly float[] BeltPosX, BeltPosY, BeltFromX, BeltFromY, BeltToX, BeltToY;
        public readonly byte[] BeltIn, BeltOut;
        // DeadEnd: nothing takes what leaves this tile.
        public readonly bool[] BeltDeadEnd;
        public readonly bool[] BeltStopped;   // per tile, every tick: backed up or burning, nothing moves on it
        public readonly int[] BeltId;   // the sim's belt piece id (what Remove takes), not the list position
        // The season's belt speed (1 normal, 0.8 in winter).
        public float BeltSpeedScale = 1f;

        public int WallVersion;
        public int WallCount;
        public readonly int[] WallId = new int[4096];
        public readonly float[] WallMaxHp = new float[4096];
        public readonly float[] WallFromX = new float[4096], WallFromY = new float[4096], WallToX = new float[4096], WallToY = new float[4096], WallHp01 = new float[4096];
        public readonly int[] WallKind = new int[4096];

        // Stretches of belt the enemies destroyed, waiting to be laid again.
        // The run's totals from the sim (enemiesKilled, itemsProduced, towersLost, ...).
        public readonly System.Collections.Generic.Dictionary<string, int> Stats = new System.Collections.Generic.Dictionary<string, int>();
        // Each resource node's share left, 0 to 1, in the order of MapView.Nodes.
        public int NodeCount;
        public readonly float[] NodeLeft = new float[8192];   // the sim's node cap (wooded maps carry about 3100 trees)
        // Splitters: where each one stands and its turn; Version changes when one is added or removed.
        public int SplitterCount, SplitterVersion;
        public readonly int[] SplitterId = new int[1024], SplitterRotation = new int[1024];
        public readonly float[] SplitterX = new float[1024], SplitterY = new float[1024];
        public int GapCount;
        public readonly float[] GapFromX = new float[512], GapFromY = new float[512], GapToX = new float[512], GapToY = new float[512];

        public int BuildingVersion;
        public int BuildingCount;
        public readonly int[] BuildingId, BuildingKind, BuildingRotation, BuildingHopper, BuildingHopperMax, BuildingHopperItem;
        public readonly float[] BuildingX, BuildingY, BuildingHp01, BuildingProgress, BuildingFed;
        public readonly bool[] BuildingWrecked;
        public readonly byte[] BuildingStall;
        public readonly int[] BuildingLastShot;
        public readonly int[] BuildingWorkNode;
        public readonly bool[] BuildingStone;
        // A tower's ammo: up to MaxAmmo lines per building, at index building * MaxAmmo + line.
        public const int MaxAmmo = 4;
        public readonly bool[] BuildingShowsAmmo;   // a tower: it shoots what it is fed
        public readonly byte[] BuildingAmmoCount;
        public readonly int[] BuildingAmmoItem, BuildingAmmoShots, BuildingAmmoMaxShots;
        // upgraded to stone (level 2); false: the level 1 wooden look   // a lumber camp or mine: the node id it is working now (0 none)
        public readonly float[] BuildingMaxHp, BuildingRallyX, BuildingRallyY;
        public readonly byte[] BuildingRule;   // a tower's last shot's item, -1 before the first
        // Up to MaxHoppers hoppers per building: building i uses slots i*MaxHoppers onward, HopperN[i] of them.
        public const int MaxHoppers = 4;
        public readonly int[] HopperItem, HopperCount, HopperN;   // 0 none, 1 node empty, 2 no input, 3 output full, 4 frozen

        // Fog: one byte per cell, 0 dark and 1 revealed.
        public int FogVersion;
        public int FogWidth, FogHeight;
        public float FogCell, FogOriginX, FogOriginY;
        public byte[] Fog = Array.Empty<byte>();

        public RenderSnapshot(Caps caps)
        {
            Enemies = new Movers(caps.Enemies);
            Units = new Movers(caps.Units);
            ProjX = new float[caps.Projectiles]; ProjY = new float[caps.Projectiles];
            ProjDirX = new float[caps.Projectiles]; ProjDirY = new float[caps.Projectiles];
            ProjStartX = new float[caps.Projectiles]; ProjStartY = new float[caps.Projectiles];
            ProjTargetX = new float[caps.Projectiles]; ProjTargetY = new float[caps.Projectiles]; ProjSpeed = new float[caps.Projectiles];
            ProjKind = new int[caps.Projectiles];
            ItemX = new float[caps.BeltItems]; ItemY = new float[caps.BeltItems];
            ItemDirX = new float[caps.BeltItems]; ItemDirY = new float[caps.BeltItems]; ItemSpeed = new float[caps.BeltItems];
            ItemKind = new int[caps.BeltItems];
            BeltFromX = new float[caps.BeltPieces]; BeltFromY = new float[caps.BeltPieces];
            BeltPosX = new float[caps.BeltPieces]; BeltPosY = new float[caps.BeltPieces]; BeltIn = new byte[caps.BeltPieces]; BeltOut = new byte[caps.BeltPieces];
            BeltDeadEnd = new bool[caps.BeltPieces]; BeltId = new int[caps.BeltPieces]; BeltStopped = new bool[caps.BeltPieces];
            HopperItem = new int[caps.Buildings * MaxHoppers]; HopperCount = new int[caps.Buildings * MaxHoppers]; HopperN = new int[caps.Buildings];
            BeltToX = new float[caps.BeltPieces]; BeltToY = new float[caps.BeltPieces];
            BuildingId = new int[caps.Buildings]; BuildingKind = new int[caps.Buildings];
            BuildingRotation = new int[caps.Buildings]; BuildingHopper = new int[caps.Buildings];
            BuildingHopperMax = new int[caps.Buildings]; BuildingHopperItem = new int[caps.Buildings];
            BuildingFed = new float[caps.Buildings]; BuildingWrecked = new bool[caps.Buildings]; BuildingStall = new byte[caps.Buildings]; BuildingLastShot = new int[caps.Buildings]; BuildingWorkNode = new int[caps.Buildings]; BuildingStone = new bool[caps.Buildings];
            BuildingAmmoCount = new byte[caps.Buildings]; BuildingShowsAmmo = new bool[caps.Buildings];
            BuildingAmmoItem = new int[caps.Buildings * MaxAmmo]; BuildingAmmoShots = new int[caps.Buildings * MaxAmmo]; BuildingAmmoMaxShots = new int[caps.Buildings * MaxAmmo];
            BuildingMaxHp = new float[caps.Buildings]; BuildingRallyX = new float[caps.Buildings]; BuildingRallyY = new float[caps.Buildings]; BuildingRule = new byte[caps.Buildings];
            BuildingX = new float[caps.Buildings]; BuildingY = new float[caps.Buildings];
            BuildingHp01 = new float[caps.Buildings]; BuildingProgress = new float[caps.Buildings];
        }

        // Copies one snapshot into another without making anything new (the double buffer swap).
        public void CopyFrom(RenderSnapshot o)
        {
            Tick = o.Tick; Day = o.Day; Phase = o.Phase; SecondsLeftInPhase = o.SecondsLeftInPhase;
            Season = o.Season; LakesFrozen = o.LakesFrozen; Speed = o.Speed; Outcome = o.Outcome;
            Array.Copy(o.Pile, Pile, Pile.Length);
            HearthUnitCap = o.HearthUnitCap; HearthWoodToNext = o.HearthWoodToNext; HearthReveal = o.HearthReveal;
            HearthId = o.HearthId; HeroRespawnIn = o.HeroRespawnIn; HeroLeading = o.HeroLeading;
            HearthHp = o.HearthHp; HearthMaxHp = o.HearthMaxHp; OutpostSees = o.OutpostSees;
            RiftCount = o.RiftCount;
            for (int r = 0; r < o.RiftCount; r++) { RiftOpen[r] = o.RiftOpen[r]; RiftVisible[r] = o.RiftVisible[r]; RiftWave[r].Clear(); RiftWave[r].AddRange(o.RiftWave[r]); }
            HearthX = o.HearthX; HearthY = o.HearthY; HearthLevel = o.HearthLevel; HearthLit = o.HearthLit;
            SpawnBatchSeconds = o.SpawnBatchSeconds;
            TutActive = o.TutActive; TutDone = o.TutDone; TutStalled = o.TutStalled; TutFinished = o.TutFinished; TutWantsRealGame = o.TutWantsRealGame; TutHasSpot = o.TutHasSpot; TutIsLine = o.TutIsLine;
            Roads = o.Roads; NightCount = o.NightCount;
            Array.Copy(o.NightKind, NightKind, MaxNightGroups); Array.Copy(o.NightTotal, NightTotal, MaxNightGroups); Array.Copy(o.NightGroups, NightGroups, MaxNightGroups); Array.Copy(o.NightSecondsApart, NightSecondsApart, MaxNightGroups);
            TutStep = o.TutStep; TutSteps = o.TutSteps; TutText = o.TutText; TutSay = o.TutSay; TutHelperText = o.TutHelperText; TutTouchText = o.TutTouchText; TutTouchHelperText = o.TutTouchHelperText; TutBarKind = o.TutBarKind; TutBar = o.TutBar;
            TutSpotX = o.TutSpotX; TutSpotY = o.TutSpotY; TutFromX = o.TutFromX; TutFromY = o.TutFromY; TutToX = o.TutToX; TutToY = o.TutToY;
            BillCount = o.BillCount;
            Array.Copy(o.BillItem, BillItem, o.BillCount); Array.Copy(o.BillAsked, BillAsked, o.BillCount); Array.Copy(o.BillDelivered, BillDelivered, o.BillCount);
            HeroX = o.HeroX; HeroY = o.HeroY; HeroFacing = o.HeroFacing; HeroHp01 = o.HeroHp01;
            WaveMultiplier = o.WaveMultiplier; HeroShooting = o.HeroShooting; HeroHasMoveTo = o.HeroHasMoveTo; HeroMoveToX = o.HeroMoveToX; HeroMoveToY = o.HeroMoveToY;
            HeroWeapon = o.HeroWeapon; HeroStackItem = o.HeroStackItem; HeroStackCount = o.HeroStackCount;
            HeroStackMax = o.HeroStackMax;
            HeroStackItemA = o.HeroStackItemA; HeroStackCountA = o.HeroStackCountA; HeroStackItemB = o.HeroStackItemB; HeroStackCountB = o.HeroStackCountB;
            EndlessPerMinute = o.EndlessPerMinute; Array.Copy(o.SpawnRates, SpawnRates, SpawnRates.Length); HeroState = o.HeroState; AuraRadius = o.AuraRadius;
            Enemies.CopyFrom(o.Enemies);
            Units.CopyFrom(o.Units);
            ProjectileCount = o.ProjectileCount;
            Array.Copy(o.ProjX, ProjX, o.ProjectileCount); Array.Copy(o.ProjY, ProjY, o.ProjectileCount);
            Array.Copy(o.ProjStartX, ProjStartX, o.ProjectileCount); Array.Copy(o.ProjStartY, ProjStartY, o.ProjectileCount);
            Array.Copy(o.ProjTargetX, ProjTargetX, o.ProjectileCount); Array.Copy(o.ProjTargetY, ProjTargetY, o.ProjectileCount);
            Array.Copy(o.ProjSpeed, ProjSpeed, o.ProjectileCount);
            Array.Copy(o.ProjDirX, ProjDirX, o.ProjectileCount); Array.Copy(o.ProjDirY, ProjDirY, o.ProjectileCount);
            Array.Copy(o.ProjKind, ProjKind, o.ProjectileCount);
            BeltItemCount = o.BeltItemCount;
            Array.Copy(o.ItemX, ItemX, o.BeltItemCount); Array.Copy(o.ItemY, ItemY, o.BeltItemCount);
            Array.Copy(o.ItemDirX, ItemDirX, o.BeltItemCount); Array.Copy(o.ItemDirY, ItemDirY, o.BeltItemCount); Array.Copy(o.ItemSpeed, ItemSpeed, o.BeltItemCount);
            Array.Copy(o.ItemKind, ItemKind, o.BeltItemCount);
            if (BeltVersion != o.BeltVersion)
            {
                BeltVersion = o.BeltVersion; BeltCount = o.BeltCount;
                Array.Copy(o.BeltPosX, BeltPosX, o.BeltCount); Array.Copy(o.BeltPosY, BeltPosY, o.BeltCount);
                Array.Copy(o.BeltIn, BeltIn, o.BeltCount); Array.Copy(o.BeltOut, BeltOut, o.BeltCount);
                Array.Copy(o.BeltFromX, BeltFromX, o.BeltCount); Array.Copy(o.BeltFromY, BeltFromY, o.BeltCount);
                Array.Copy(o.BeltDeadEnd, BeltDeadEnd, o.BeltCount);
                Array.Copy(o.BeltId, BeltId, o.BeltCount);
                Array.Copy(o.BeltToX, BeltToX, o.BeltCount); Array.Copy(o.BeltToY, BeltToY, o.BeltCount);
            }
            Array.Copy(o.BeltStopped, BeltStopped, o.BeltCount);
            Stats.Clear(); foreach (var kv in o.Stats) Stats[kv.Key] = kv.Value;
            NodeCount = o.NodeCount; Array.Copy(o.NodeLeft, NodeLeft, o.NodeCount);
            SplitterCount = o.SplitterCount; SplitterVersion = o.SplitterVersion;
            Array.Copy(o.SplitterId, SplitterId, o.SplitterCount); Array.Copy(o.SplitterRotation, SplitterRotation, o.SplitterCount);
            Array.Copy(o.SplitterX, SplitterX, o.SplitterCount); Array.Copy(o.SplitterY, SplitterY, o.SplitterCount);
            GapCount = o.GapCount;
            Array.Copy(o.GapFromX, GapFromX, o.GapCount); Array.Copy(o.GapFromY, GapFromY, o.GapCount);
            Array.Copy(o.GapToX, GapToX, o.GapCount); Array.Copy(o.GapToY, GapToY, o.GapCount);
            WallVersion = o.WallVersion; WallCount = o.WallCount;
            Array.Copy(o.WallFromX, WallFromX, o.WallCount); Array.Copy(o.WallFromY, WallFromY, o.WallCount);
            Array.Copy(o.WallToX, WallToX, o.WallCount); Array.Copy(o.WallToY, WallToY, o.WallCount);
            Array.Copy(o.WallHp01, WallHp01, o.WallCount); Array.Copy(o.WallId, WallId, o.WallCount);
            Array.Copy(o.WallMaxHp, WallMaxHp, o.WallCount); Array.Copy(o.WallKind, WallKind, o.WallCount);
            BuildingVersion = o.BuildingVersion; BuildingCount = o.BuildingCount;
            int n = o.BuildingCount;
            Array.Copy(o.BuildingId, BuildingId, n); Array.Copy(o.BuildingKind, BuildingKind, n);
            Array.Copy(o.BuildingRotation, BuildingRotation, n); Array.Copy(o.BuildingHopper, BuildingHopper, n);
            Array.Copy(o.BuildingHopperMax, BuildingHopperMax, n);
            Array.Copy(o.BuildingX, BuildingX, n); Array.Copy(o.BuildingY, BuildingY, n);
            Array.Copy(o.BuildingHp01, BuildingHp01, n); Array.Copy(o.BuildingProgress, BuildingProgress, n);
            Array.Copy(o.BuildingHopperItem, BuildingHopperItem, n); Array.Copy(o.BuildingFed, BuildingFed, n);
            Array.Copy(o.BuildingWrecked, BuildingWrecked, n); Array.Copy(o.BuildingStall, BuildingStall, n); Array.Copy(o.BuildingLastShot, BuildingLastShot, n); Array.Copy(o.BuildingWorkNode, BuildingWorkNode, n); Array.Copy(o.BuildingStone, BuildingStone, n);
            Array.Copy(o.BuildingAmmoCount, BuildingAmmoCount, n); Array.Copy(o.BuildingShowsAmmo, BuildingShowsAmmo, n);
            Array.Copy(o.BuildingAmmoItem, BuildingAmmoItem, n * MaxAmmo); Array.Copy(o.BuildingAmmoShots, BuildingAmmoShots, n * MaxAmmo); Array.Copy(o.BuildingAmmoMaxShots, BuildingAmmoMaxShots, n * MaxAmmo);
            Array.Copy(o.BuildingMaxHp, BuildingMaxHp, n); Array.Copy(o.BuildingRallyX, BuildingRallyX, n); Array.Copy(o.BuildingRallyY, BuildingRallyY, n); Array.Copy(o.BuildingRule, BuildingRule, n);
            Array.Copy(o.HopperN, HopperN, n); Array.Copy(o.HopperItem, HopperItem, n * MaxHoppers); Array.Copy(o.HopperCount, HopperCount, n * MaxHoppers);
            BeltSpeedScale = o.BeltSpeedScale;
            if (FogVersion != o.FogVersion || Fog.Length != o.Fog.Length)
            {
                FogVersion = o.FogVersion; FogWidth = o.FogWidth; FogHeight = o.FogHeight;
                FogCell = o.FogCell; FogOriginX = o.FogOriginX; FogOriginY = o.FogOriginY;
                if (Fog.Length != o.Fog.Length) Fog = new byte[o.Fog.Length];
                Array.Copy(o.Fog, Fog, o.Fog.Length);
            }
        }
    }

    // Enemies or units by slot. Generation changes when a slot is given to a new thing, so a pooled
    // model knows to reset itself.
    public sealed class Movers
    {
        public int High;                 // one past the highest slot in use
        public readonly bool[] Alive;
        public readonly int[] Generation, Kind;
        public readonly float[] X, Y, Facing, Hp01, MaxHp;
        public readonly byte[] State, Effects, Rule;

        public Movers(int cap)
        {
            Alive = new bool[cap]; Generation = new int[cap]; Kind = new int[cap];
            X = new float[cap]; Y = new float[cap]; Facing = new float[cap]; Hp01 = new float[cap]; MaxHp = new float[cap];
            State = new byte[cap]; Effects = new byte[cap]; Rule = new byte[cap];
        }

        public int Capacity => Alive.Length;

        public void CopyFrom(Movers o)
        {
            int n = o.High;
            High = n;
            Array.Copy(o.Alive, Alive, n); Array.Copy(o.Generation, Generation, n); Array.Copy(o.Kind, Kind, n);
            Array.Copy(o.X, X, n); Array.Copy(o.Y, Y, n); Array.Copy(o.Facing, Facing, n); Array.Copy(o.Hp01, Hp01, n);
            Array.Copy(o.State, State, n); Array.Copy(o.Effects, Effects, n);
            Array.Copy(o.MaxHp, MaxHp, n); Array.Copy(o.Rule, Rule, n);
            if (n < Alive.Length) Array.Clear(Alive, n, Alive.Length - n);
        }
    }

    // How big each list may get. From content/limits.json, desktop or web profile.
    public struct Caps
    {
        public int Enemies, Units, Projectiles, BeltItems, BeltPieces, Buildings, TicksPerFrame;

        public static Caps Default(bool web) => new Caps
        {
            Enemies = web ? 1200 : 2000, Units = web ? 120 : 200, Projectiles = web ? 2000 : 3000,
            BeltItems = web ? 3000 : 5000, BeltPieces = 8192, Buildings = 2048, TicksPerFrame = web ? 2 : 4,
        };
    }

    // One thing that happened, for sound and effects only. Same fields as the sim's SimEvent.
    public struct WorldEvent
    {
        public int Type, Id, Kind, Other;
        public float Amount, X, Y;
    }

    // Event numbers, the sim's own, for the World, which does not reference the sim.
    public static class EventTypes
    {
        public const int BuildingPlaced = (int)Hollowtide.Game.EventType.BuildingPlaced;
        public const int BuildingDestroyed = (int)Hollowtide.Game.EventType.BuildingDestroyed;
        public const int ShotFired = (int)Hollowtide.Game.EventType.ShotFired;
        public const int Hit = (int)Hollowtide.Game.EventType.Hit;
        public const int Died = (int)Hollowtide.Game.EventType.Died;
        public const int ItemArrived = (int)Hollowtide.Game.EventType.ItemArrived;
        public const int ItemProduced = (int)Hollowtide.Game.EventType.ItemProduced;
        public const int UnitMade = (int)Hollowtide.Game.EventType.UnitMade;
        public const int WallDestroyed = (int)Hollowtide.Game.EventType.WallDestroyed;
        public const int BeltIgnited = (int)Hollowtide.Game.EventType.BeltIgnited;
        public const int SunburnStarted = (int)Hollowtide.Game.EventType.SunburnStarted;
        public const int BuildingDamaged = (int)Hollowtide.Game.EventType.BuildingDamaged;
        public const int BeltDestroyed = (int)Hollowtide.Game.EventType.BeltDestroyed;
        public const int TowerFrozen = (int)Hollowtide.Game.EventType.TowerFrozen;
        public const int PileAdded = (int)Hollowtide.Game.EventType.PileAdded;
        public const int PileSpent = (int)Hollowtide.Game.EventType.PileSpent;
        public const int NodeDry = (int)Hollowtide.Game.EventType.NodeDry;
        public const int Bounced = (int)Hollowtide.Game.EventType.Bounced;
        public const int ProjectileLanded = (int)Hollowtide.Game.EventType.ProjectileLanded;
        public const int EnemySpawned = (int)Hollowtide.Game.EventType.EnemySpawned;
        public const int WallRepaired = (int)Hollowtide.Game.EventType.WallRepaired;
        public const int NodeRegrown = (int)Hollowtide.Game.EventType.NodeRegrown;
        public const int AttackWindup = (int)Hollowtide.Game.EventType.AttackWindup;
        public const int HeroLoaded = (int)Hollowtide.Game.EventType.HeroLoaded;
        public const int HeroUnloaded = (int)Hollowtide.Game.EventType.HeroUnloaded;
        public const int HeroUnloadRefused = (int)Hollowtide.Game.EventType.HeroUnloadRefused;
        public const int TutorialFinished = (int)Hollowtide.Game.EventType.TutorialFinished;
        public const int PhaseChanged = (int)Hollowtide.Game.EventType.PhaseChanged;
        public const int SeasonChanged = (int)Hollowtide.Game.EventType.SeasonChanged;
        public const int WavePreview = (int)Hollowtide.Game.EventType.WavePreview;
        public const int WaveStarted = (int)Hollowtide.Game.EventType.WaveStarted;
        public const int HearthfireLevel = (int)Hollowtide.Game.EventType.HearthfireLevel;
        public const int HearthfireOut = (int)Hollowtide.Game.EventType.HearthfireOut;
        public const int RiftClosed = (int)Hollowtide.Game.EventType.RiftClosed;
        public const int HeroDied = (int)Hollowtide.Game.EventType.HeroDied;
        public const int HeroRespawned = (int)Hollowtide.Game.EventType.HeroRespawned;
        public const int RunWon = (int)Hollowtide.Game.EventType.RunWon;
        public const int RunLost = (int)Hollowtide.Game.EventType.RunLost;
        public const int RuinLooted = (int)Hollowtide.Game.EventType.RuinLooted;
        public const int HeroGathered = (int)Hollowtide.Game.EventType.HeroGathered;
        public const int HeroStackFull = (int)Hollowtide.Game.EventType.HeroStackFull;
        public const int BuildingMoved = (int)Hollowtide.Game.EventType.BuildingMoved;
        public const int BuildingUpgraded = (int)Hollowtide.Game.EventType.BuildingUpgraded;
    }
}
