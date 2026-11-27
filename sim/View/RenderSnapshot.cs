// Moved from unity/Assets/Hollowtide/Bridge on 13 Nov (shift-world, with shift-sim): what the screen reads each tick, now in
// plain C# with no Unity so the headless tournament can fill and record exactly the same thing (the film). The namespace
// stays Hollowtide.Bridge, so the World and UI files that read it do not change. No static mutable state anywhere here:
// several games fill and record at once on several threads.
using System.Collections.Generic;
using System;
using Hollowtide.Core;

namespace Hollowtide.Bridge
{
    // Everything the screen needs from one tick of the sim, as plain arrays, made once at start and
    // refilled after every tick. The World scripts read only this, never the sim itself, so the sim can
    // run on its own thread (desktop) and the renderers never see a half finished tick.
    //
    // Positions are sim metres: x east, y north. The World maps x to Unity X and y to Unity Z.
    // Moving things (enemies, units) are stored by sim slot, so slot 17 is always pooled model 17.
    public sealed partial class RenderSnapshot
    {
        // Clock
        public int Tick;
        public int Day;
        // The ember tree (sim 0ecaf39): embers to spend, and the technologies bought this run in the order bought,
        // copied on the sim's thread so the screen never reads the sim's own list. ResearchedCount changes with it.
        public int Embers, ResearchedCount = -1;
        public readonly System.Collections.Generic.List<string> Researched = new System.Collections.Generic.List<string>();
        public byte Phase;          // 0 day, 1 dusk, 2 night
        public float SecondsLeftInPhase;
        public byte Moon;           // 19 Nov: the moon of the night under way, else of the coming night (from dusk): 1 plain night, 2 full moon, 3 blood moon (Forms)
        /// <summary>19 Nov night, rules 75 (the boss alert): the boss's enemy kind coming tonight, from the dusk before (or the moment one appears) till dawn, -1 none; BossComingName its content name ("" none). BossArrived (150) marks the moment it appears, with where.</summary>
        public int BossComing = -1;
        public string BossComingName = "";
        public byte Season;         // the season's place in content's list (seasons.json), any number of them
        public string SeasonName = "summer";
        /// <summary>18 Nov: how far into its season the game is, 0 at its first dawn, 1 at its end (trees turning).</summary>
        public float SeasonProgress;   // its name in content, as written there ("summer", "autumn", "winter"...)
        public int SeasonCount = 1, NightsInRun;   // seasons in content's list; nights in the run (0: endless or unknown)
        public bool Winter => string.Equals(SeasonName, "winter", System.StringComparison.OrdinalIgnoreCase);
        public bool LakesFrozen;
        public bool EndlessPile;    // admin EndlessPile on: the pile never runs out (recordings)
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
        public List<List<Vec2>> Roads;   // a concrete type: the film walk refuses interface field types
        // What the coming night sends: one row per kind of enemy. NightCount 0 means none coming.
        public const int MaxNightGroups = 8;
        public int NightCount;
        public readonly string[] NightKind = new string[MaxNightGroups];
        public readonly int[] NightTotal = new int[MaxNightGroups], NightGroups = new int[MaxNightGroups];
        public readonly float[] NightSecondsApart = new float[MaxNightGroups];
        public string TutText, TutTouchText, TutSay, TutHelperText, TutTouchHelperText, TutBarKind;
        /// <summary>16 Nov: the helper's kind ("keycap", "arrowToUi"...), its key ("Tab") and the control it points at ("focus"); null none.</summary>
        public string TutHelperKind, TutHelperKey, TutHelperUi;
        public string[] TutBar;
        public float TutSpotX, TutSpotY, TutFromX, TutFromY, TutToX, TutToY;
        // The guided start (sim 425fc3f, TutorialView): allowed kinds, the building pointed at (0 none), game n of games, the next game
        // (-1 none) and its map and id, the step's button ("" none), and the size in tiles of the building it wants placed (0 none).
        public string[] TutAllow;
        public int TutLookAt, TutGame, TutGames, TutNextGame = -1, TutTiles;
        public string TutNextMap, TutGameId, TutNextGameId, TutButton = "";
        /// <summary>19 Nov night: why the guided step is not met yet (TutorialView.Why): "too_far_from_road" on a towerCovers step, "" none.</summary>
        public string TutWhy = "";
        /// <summary>19 Nov night (the opening): up to 3 proposed spots for the step's kind (TutSpotsKind), best first; TutOpening: the steps are a plain game's opening; DayHeld: day 1 held, no clock.</summary>
        public readonly List<Hollowtide.Core.Vec2> TutSpots = new List<Hollowtide.Core.Vec2>(3);
        public string TutSpotsKind = "";
        public bool TutOpening, DayHeld;
        /// <summary>19 Nov night (ui's demonstration): the step's demo ("belt", "" none) and the line the belt drag would lay, camp to base.</summary>
        public string TutDemoKind = "";
        public readonly List<Hollowtide.Core.Vec2> TutDemoLine = new List<Hollowtide.Core.Vec2>();
        /// <summary>19 Nov night: the plain game's day checklist (State.DayChecklist): rows "camps", "towers", "link", "tonight" by the first day, "level_up" after night 1 (its price is BillItem/BillAsked). ChecklistCount 0: none shown.</summary>
        public const int MaxChecklist = 6;
        public int ChecklistCount;
        public readonly string[] ChecklistId = new string[MaxChecklist], ChecklistWhy = new string[MaxChecklist];
        public readonly bool[] ChecklistDone = new bool[MaxChecklist];
        // The quest log (sim d4ac6a2): the mission number (-1 none), its words, its count of a total, and whether it is done.
        public int TutMission = -1, TutMissionCount, TutMissionTotal;
        public string TutMissionText;
        public bool TutMissionDone;
        // A guided belt step's line (sim TutorialView.BeltLine): tile centres from giver to taker, empty off a belt step. The world's
        // gold strip and ui's belt ghost both draw these same points.
        public readonly System.Collections.Generic.List<Vec2> TutBeltLine = new System.Collections.Generic.List<Vec2>();
        // The core's bill for its next level: item index, how many it asks, how many came. Empty at the top level.
        public const int MaxBill = 8;
        public int BillCount;
        public readonly int[] BillItem = new int[MaxBill], BillAsked = new int[MaxBill], BillDelivered = new int[MaxBill];
        public float HearthHp = 1f, HearthMaxHp = 1f;
        // Rifts, in the order of MapView.Rifts: open, seen (an outpost or the map shows it), tonight's wave.
        // The bodies on the ground (sim 23c2ac9, World.Corpses): a plain enemy's body where it fell, CorpseLeft more
        // seconds out of CorpseLifetime (a necromancer may stand it up). Bosses, flyers and the raised leave none.
        public const int MaxCorpses = 256;
        public float CorpseLifetime;   // 25 Nov: the content's limits "corpseSeconds" (Tables.CorpseSeconds), set with the corpses
        public int CorpseCount;
        public readonly int[] CorpseKind = new int[MaxCorpses];
        public readonly float[] CorpseX = new float[MaxCorpses], CorpseY = new float[MaxCorpses], CorpseLeft = new float[MaxCorpses];
        // Is there a sim body of this kind within reach metres of (x, y)? The world keeps its drawn bodies to these.
        public bool HasCorpseNear(int kind, float x, float y, float reach = 0.75f)
        {
            float r2 = reach * reach;
            for (int i = 0; i < CorpseCount; i++)
            {
                if (CorpseKind[i] != kind) continue;
                float dx = CorpseX[i] - x, dy = CorpseY[i] - y;
                if (dx * dx + dy * dy <= r2) return true;
            }
            return false;
        }
        public int RiftCount;
        // The rift that attacks tonight, by its index in MapView.Rifts, from dusk (design, 10 Nov); -1 when the sim
        // does not say (until sim's RiftChosen lands) or when every open rift attacks (a boss night).
        public int RiftChosen = -1;   // sim's State.Clock.ActiveRift (0fee40f)
        // The hero's id for unit orders (MoveUnits, AttackTarget, AttackMove): he is a unit to the sim (63c6783).
        public int HeroId;
        // The enemy he was told to attack (AttackTarget), its enemy id; 0 when none or once it died (11 Nov).
        public int HeroTarget;
        // The enemy he aims at (sim Units.AimId for his slot, 0 none) and his move this tick as a unit vector (0, 0 standing).
        public int HeroAimId;
        // Why he stopped the gathering he was sent to (sim bd47290, Hollowtide.Game.HeroIdle): 0 none, 1 nothing left, 2 cannot reach,
        // 3 stack full, 4 taken. HeroIdleName gives the words key.
        public byte HeroIdle;
        // The node he is sent to gather, from the order on, before the first item (sim a08df40, State.Hero.TaskNode); 0 when not gathering.
        public int HeroTaskNode;
        static readonly string[] HeroIdleNames = { "", "nothing_left", "cannot_reach", "stack_full", "taken" };
        public static string HeroIdleName(byte idle) => idle < HeroIdleNames.Length ? HeroIdleNames[idle] : "";
        public float HeroMoveX, HeroMoveY;
        // Seconds until a recalled hero stands at the fire (sim bd7170c, Hero.RecallIn), 0 when not recalling.
        public float HeroRecallIn;
        public bool HeroHealing;
        public string HeroFocus;   // his "Focus first" rule word, null none (sim 6baec9d)   // healed this tick near the Hearthfire (sim 496ea8e)
        // The night is past its time and a necromancer still lives, so dawn waits (sim b789bea, State.Clock.NightHeld).
        public bool NightHeld;
        // The living enemy whose kind holds the night (content "holdsNight"), the one nearest the hearth; -1 when none.
        public int HolderSlot = -1;
        // His next summons (sim f7ec370): seconds until the next boss stands up and its kind; -1 and -1 once his list is done.
        public float HolderSummonIn = -1f;
        public int HolderSummonKind = -1;
        public readonly bool[] RiftOpen = new bool[32], RiftVisible = new bool[32];
        /// <summary>18 Nov: a rift asleep until its first night (the map's opensNight): sends nothing, drawn dormant; it wakes with RiftWoke.</summary>
        public readonly bool[] RiftDormant = new bool[32];
        /// <summary>18 Nov: the side of the base its monsters come in by, 0 north, 1 east, 2 south, 3 west (the map's side word, else where its road reaches the base): name this side, not where the rift lies.</summary>
        public readonly int[] RiftSide = new int[32];
        public readonly List<(int enemy, int count)>[] RiftWave = NewWaves();
        static List<(int, int)>[] NewWaves() { var a = new List<(int, int)>[32]; for (int i = 0; i < a.Length; i++) a[i] = new List<(int, int)>(); return a; }
        public float OutpostSees = 14f;
        public float OutpostReveal = 14f;     // how far an outpost sees: its build circle, world units
        public float BuildRadius;             // the build circle round the hero, in tiles; 0 is off (State.BuildRadius); at night the small one (14 Nov)
        public float BuildCentreX, BuildCentreY;   // its centre: the hero, or the Hearthfire while he is dead (State.BuildCentre)
        public float HearthReveal;
        public bool HearthLit = true;
        // The core's lantern, as for a building: Hollowtide.Core.BuildingLight and LightReason as bytes.
        public byte HearthLight, HearthLightReason;

        // Hero
        public float HeroX, HeroY, HeroFacing, HeroHp01;
        /// <summary>17 Nov (ui's range rings): how far the hero strikes with the weapon in hand (the sword's reach or the bow's range), metres.</summary>
        public float HeroRange;
        /// <summary>18 Nov: the hero's aura reach and his bow's reach now (the rings drawn are these); per building, the rate bonus his aura gives it (0: none; 0.5 = half again).</summary>
        public float HeroAuraRadius, HeroBowRange;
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
        // A unit's state numbers are the sim's (Hollowtide.Core.UnitState: 0 idle, 1 walking, 2 attacking); the world reads these, never a number of its own.
        public const byte UnitIdle = (byte)Hollowtide.Core.UnitState.Idle, UnitWalking = (byte)Hollowtide.Core.UnitState.Walking, UnitAttacking = (byte)Hollowtide.Core.UnitState.Attacking;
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
        public readonly int[] ProjSource;   // the id of what shot it (a tower, an enemy), 0 when unknown

        public int BeltItemCount;
        public readonly float[] ItemX, ItemY, ItemDirX, ItemDirY;
        public readonly float[] ItemPrevX, ItemPrevY;   // where it was one tick ago: the world draws it between the two, so it is one tick late, like the hero
        public readonly int[] ItemKind;
        public readonly bool[] ItemBridge;   // on a bridge tile: it rides up over the belt below

        // Things that change rarely. Each list has a version that goes up when it changes, so a
        // renderer rebuilds only then.
        public int BeltVersion;
        // One tile in world units, for the world and the UI, which do not reference the sim.
        public const float TileSize = Hollowtide.Game.GameContent.TileSize;
        public const float TickSeconds = Hollowtide.Core.SimTime.Dt;   // one sim tick, for the world (it cannot see the sim's types)
        public int BeltCount;
        // One entry per tile: its centre, the sides items come in and leave by (0 north, 1 east, 2 south,
        // 3 west), and the middles of those two sides (on a tile that turns, not a straight line).
        public readonly float[] BeltPosX, BeltPosY, BeltFromX, BeltFromY, BeltToX, BeltToY;
        public readonly byte[] BeltIn, BeltOut;
        /// <summary>13 Nov evening: per belt tile, the sides besides BeltIn that feed it (a maker joined on its flank, a belt end arriving), bits 1 << side (0 north, 1 east, 2 south, 3 west).</summary>
        public readonly byte[] BeltSideIn;
        // DeadEnd: nothing takes what leaves this tile.
        public readonly bool[] BeltDeadEnd;
        /// <summary>17 Nov (ui, the jammed belt at the base): a dead end whose out side faces a building that does not take from it (its end post in red).</summary>
        public readonly bool[] BeltEndRefused;
        // Something feeds this tile on its in side (sim a08df40, World.BeltFedAt); false: the belt starts here and gets its cap.
        public readonly bool[] BeltFed;
        public readonly bool[] BeltBridge;   // rides over another belt: that tile has a second row at the same place
        public readonly bool[] BeltWater;    // a water belt on piles over a lake or river (the sim's belt_water)
        public readonly bool[] BeltStopped;   // per tile, every tick: backed up or burning, nothing moves on it
        // Everything on fire this tick (walls, buildings, belt tiles), from the sim's State.Burning.
        // Thing: 0 wall piece, 1 building, 2 belt tile. Half: half its width in metres.
        public int BurnCount;
        public const int MaxBurningWalls = 4096;
        public readonly int[] BurnId;
        public readonly byte[] BurnThing;
        public readonly float[] BurnX, BurnY, BurnHalf, BurnLeft;
        public readonly bool[] BeltGrey;      // per tile, every tick: a frame rising or a tile coming down
        public readonly byte[] BeltTier;      // per tile, every tick (26 Nov, rules 131): the steps of the belt ladder it has taken, 0 plain (BeltPiece.Tier)
        public readonly int[] BeltId;   // the sim's belt piece id (what Remove takes), not the list position
        // The season's belt speed (1 normal, 0.8 in winter).
        public float BeltSpeedScale = 1f;

        // 17 Nov (world), the stake traps: a row of TrapTiles tiles from (TrapFromX, TrapFromY) to (TrapToX, TrapToY), the centres of its end
        // tiles (they move while a shield pushes it, TrapPushedBy its id, 0 none); TrapCharges of TrapChargesMax stakes left; TrapBurn01 the
        // share of its burn still to come (0 not burning). TrapKind indexes the sim's Tables.Traps.
        // 18 Nov: TrapFacing, where its stakes point, 0 north (+y), 1 east (+x), 2 south, 3 west; only the look.
        public const int MaxTraps = 1024;
        public int TrapCount;
        public readonly int[] TrapId = new int[MaxTraps], TrapKind = new int[MaxTraps], TrapTiles = new int[MaxTraps], TrapCharges = new int[MaxTraps], TrapChargesMax = new int[MaxTraps], TrapPushedBy = new int[MaxTraps], TrapFacing = new int[MaxTraps];
        public readonly float[] TrapFromX = new float[MaxTraps], TrapFromY = new float[MaxTraps], TrapToX = new float[MaxTraps], TrapToY = new float[MaxTraps], TrapBurn01 = new float[MaxTraps];

        /// <summary>18 Nov: the doors of the buildings that have them (the base): DoorBuilding its id, (DoorX, DoorY) the middle of the door
        /// tile's outer edge, DoorSide the side it opens on (0 north to 3 west).</summary>
        public const int MaxDoors = 64;
        public int DoorCount;
        public readonly int[] DoorBuilding = new int[MaxDoors], DoorSide = new int[MaxDoors];
        public readonly float[] DoorX = new float[MaxDoors], DoorY = new float[MaxDoors];

        public int WallVersion;
        public int WallCount;
        public readonly int[] WallId = new int[4096];
        public readonly float[] WallMaxHp = new float[4096];
        public readonly float[] WallFromX = new float[4096], WallFromY = new float[4096], WallToX = new float[4096], WallToY = new float[4096], WallHp01 = new float[4096];
        public readonly int[] WallKind = new int[4096];
        /// <summary>18 Nov, rules 40: the wall ruins (a fallen piece left on its edge, blocking nothing): RuinCount of them, each its id (RestoreWall and Remove take it), wall kind and ends. WallVersion moves when one comes or goes.</summary>
        public const int MaxRuins = 1024;
        public int RuinCount;
        public readonly int[] RuinId = new int[MaxRuins], RuinKind = new int[MaxRuins];
        public readonly float[] RuinFromX = new float[MaxRuins], RuinFromY = new float[MaxRuins], RuinToX = new float[MaxRuins], RuinToY = new float[MaxRuins];

        // Stretches of belt the enemies destroyed, waiting to be laid again.
        // The run's totals from the sim (enemiesKilled, itemsProduced, towersLost, ...).
        public readonly System.Collections.Generic.Dictionary<string, int> Stats = new System.Collections.Generic.Dictionary<string, int>();
        // One row per live resource node. Rows shift when a node dies or sprouts, so a row is never a
        // lasting address: NodeId is. NodeSig changes whenever the set of nodes does (0: not filled).
        public int NodeCount, NodeSig;
        public readonly int[] NodeId = new int[8192], NodeAmount = new int[8192];
        public readonly string[] NodeKind = new string[8192];
        public readonly float[] NodeX = new float[8192], NodeY = new float[8192], NodeRadius = new float[8192], NodePurity = new float[8192];
        // Each row's share left, 0 to 1.
        public readonly float[] NodeLeft = new float[8192];   // the sim's node cap (wooded maps carry about 3100 trees)
        // 14 Nov, a click on a resource (State.NodeInfo): its full amount, never running out (a deposit), the mines on it, and the cap for all.
        public readonly float[] NodeMaxAmount = new float[8192];
        public readonly bool[] NodeUnlimited = new bool[8192];
        public readonly int[] NodeMines = new int[8192];
        public int NodeMineCap;
        // Splitters: where each one stands and its turn; Version changes when one is added or removed.
        public int SplitterCount, SplitterVersion;
        public readonly int[] SplitterId = new int[1024], SplitterRotation = new int[1024];
        public readonly float[] SplitterX = new float[1024], SplitterY = new float[1024];
        public int GapCount;
        public readonly float[] GapFromX = new float[512], GapFromY = new float[512], GapToX = new float[512], GapToY = new float[512];

        public int BuildingVersion;
        public readonly bool[] BuildingRising;   // a frame: it is in the version, its progress is not
        // One row per thing on the clock, every tick, in no version: a frame rising, or a thing coming
        // down (a tree too). Progress goes 0 to 1 either way; SiteTree marks a tree; SiteMend (rules 101) a
        // repair mending at night: the thing stands whole-looking and its health fills back as progress goes.
        public int SiteCount;
        public readonly int[] SiteId;
        public readonly float[] SiteProgress, SiteX, SiteY;
        public readonly bool[] SiteDown, SiteTree, SiteMend;
        public int BuildingCount;
        public readonly int[] BuildingId, BuildingKind, BuildingRotation, BuildingHopper, BuildingHopperMax, BuildingHopperItem;
        public readonly float[] BuildingX, BuildingY, BuildingHp01, BuildingProgress, BuildingFed;
        public readonly float[] BuildingHalf;
        /// <summary>17 Nov (ui's range rings): a building's reach in metres from its centre, 0 none: a tower's range, a camp's or mine's work radius, a repairer's reach, an outpost's sight of a rift.</summary>
        public readonly float[] BuildingReach;   // half its width in world units: the footprint is its centre plus and minus this (a 3 by 3 on 1 m tiles is 1.5)
        public readonly bool[] BuildingWrecked;
        public readonly byte[] BuildingStall;
        // Why a tower with ammo holds fire (sim 253cd7f, Building.HoldFire): 0 none, 1 only immune enemies in range, 2 too close.
        public readonly byte[] BuildingHoldFire;
        // Why a building does nothing (sim 2777f21, Building.Idle): a Hollowtide.Core.IdleReason value, 0 when working.
        public readonly byte[] BuildingIdle;
        // Stopped by the player (sim bd7170c, Building.Paused); its stall then reads "paused" (9).
        public readonly bool[] BuildingPaused;
        public readonly string[] BuildingFocus;   // a tower's "Focus first" rule word, null none (sim 6baec9d)
        // The lantern on the roof: Hollowtide.Core.BuildingLight (None, Green, Amber, Red) and LightReason, as bytes.
        public readonly byte[] BuildingLight, BuildingLightReason;
        // The same as bytes for the world, which does not reference the sim.
        public const byte LightNone = (byte)Hollowtide.Core.BuildingLight.None, LightGreen = (byte)Hollowtide.Core.BuildingLight.Green, LightAmber = (byte)Hollowtide.Core.BuildingLight.Amber, LightRed = (byte)Hollowtide.Core.BuildingLight.Red;
        public const byte LightGrace = (byte)Hollowtide.Core.LightReason.Grace;
        // A junction's sides as bits (1 << side, 0 north, 1 east, 2 south, 3 west): a belt brings items in, a belt takes them away. 0 for every other building.
        public readonly byte[] BuildingInSides, BuildingOutSides;
        // The side a junction last gave an item on (0 north to 3 west), 255 before the first: its paddle points there.
        public readonly byte[] BuildingLastOut;
        // The words for a building's stall number; null when it works.
        static readonly string[] StallNames = { null, "node_empty", "waiting_for_input", "output_full", "frozen", "no_recipe", "nothing_picked", "pile_empty", "unit_cap", "paused" };   // 9 paused: stopped by the player (sim bd7170c)   // 8 unit_cap: a barracks at the unit cap (sim 0fee40f)
        public readonly int[] BuildingUnloaderItem;   // the item an unloader takes, -1 for none and for every other building
        // 17 Nov, the lever switch: a switch's lever id (its rope, 0 none) and the side its items leave by now (0 north to 3 west, -1 not a switch);
        // a lever's state (pulled: down). HeroPullingLever: the lever the hero is walking to or pulling (0 none).
        public readonly int[] BuildingLeverId, BuildingLiveSide;
        public readonly bool[] BuildingPulled;
        public int HeroPullingLever;
        public static string StallName(byte stall) => StallNames[Math.Min((int)stall, StallNames.Length - 1)];
        public readonly int[] BuildingLastShot;
        public readonly int[] BuildingWorkNode;
        public readonly bool[] BuildingStone;
        /// <summary>17 Nov: the building's level, 1 wood, 2 stone, 3 iron.</summary>
        public readonly int[] BuildingLevel;
        /// <summary>
        /// 19 Nov night (UpgradeTower): a tower's tier now (0 its own) and its top tier (0 none), the model of the tier it stands at ("" its own),
        /// and the next tier's rate and damage multipliers and full health (1, 1, 0 at the top): the card's "now, then next".
        /// </summary>
        public readonly int[] BuildingTier, BuildingTierMax;
        public readonly string[] BuildingTierModel;
        public readonly float[] BuildingNextRateScale, BuildingNextDamageScale, BuildingNextHp;
        /// <summary>19 Nov night (the Range, endlessAmmo): the item a tower is kept full of (SetTowerAmmo), -1 elsewhere.</summary>
        public readonly int[] BuildingChosenAmmo;
        /// <summary>19 Nov night (the Range): each tower's counts by enemy kind (Tower the building id, EnemyKind the kind index, -1 a shot whose target was gone); empty unless the map has "towerCounters". Read only; the list is reused.</summary>
        /// <summary>19 Nov night (world: "Collection was modified"): the snapshot's own list, values copied in at fill time; never the sim's.</summary>
        public readonly List<Hollowtide.Game.TowerCount> TowerCounts = new List<Hollowtide.Game.TowerCount>();
        /// <summary>19 Nov night (the Range): what all towers did to each lane (Id the map's lane id), for A, B and C side by side.</summary>
        public readonly List<Hollowtide.Game.LaneCount> LaneCounts = new List<Hollowtide.Game.LaneCount>();
        // 23 Nov (card replay-click, "click things in a replay just like in the game"): every standing building's card and every live monster's,
        // worked out by State.FillBuildingCard and FillEnemyCard (the live cards' own), refreshed once a second (CardsTick: the tick they were filled).
        public int CardsTick = -1;
        public readonly List<Hollowtide.Game.BuildingCard> BuildingCards = new List<Hollowtide.Game.BuildingCard>();
        public readonly List<Hollowtide.Game.EnemyCardView> EnemyCards = new List<Hollowtide.Game.EnemyCardView>();
        /// <summary>17 Nov: a belt gate open (true for any other building); the item a belt filter turns aside (-1: none, or not a filter).</summary>
        public readonly bool[] BuildingGateOpen;
        public readonly int[] BuildingFilterItem;
        /// <summary>17 Nov: a belt filter's yellow arrow side, where its item turns out (0 north to 3 west); -1 for any other building.</summary>
        public readonly int[] BuildingFilterSide;
        /// <summary>17 Nov: a signal block (the watcher) is on.</summary>
        public readonly bool[] BuildingSignalOn;
        /// <summary>18 Nov: a gate's or filter's front gives into something; a watcher's front tile has a belt. True for every other kind.</summary>
        public readonly bool[] BuildingOutLinked, BuildingWatchesBelt;
        /// <summary>18 Nov: an open belt end lies beside this building with an item it would take, but runs along it instead of into it, so it feeds nothing ("Draw the belt's end into me to feed me").</summary>
        public readonly bool[] BuildingEndBeside;
        public readonly float[] BuildingHeroBoost;
        public readonly bool[] BuildingHeroBoosted;
        // A tower: its reload, 0 just shot to 1 ready (1 for every other building), and what it aims at now (0 none).
        public readonly float[] BuildingReload;
        // How full a tower is, 0 to 1 (sim 639358a, State.AmmoFraction: loaded shots plus the hopper's items); 0 for other buildings.
        public readonly float[] BuildingAmmoFraction;
        public readonly int[] BuildingTarget;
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

        // Fog: one byte per cell, the sim's Fog.States: 0 never seen, 1 seen before, 2 in sight now.
        public int FogVersion;
        public int FogWidth, FogHeight;
        public float FogCell, FogOriginX, FogOriginY;
        public byte[] Fog = Array.Empty<byte>();

        // Is this sim point revealed by the fog? One test for the world and the UI layer.
        // Visible: in sight now (enemies, shots, anything moving). Known: seen at least once (the
        // ground, nodes, ruins, rifts, buildings).
        public bool Visible(float x, float y) => FogStateAt(x, y) == 2;
        public bool Known(float x, float y) => FogStateAt(x, y) != 0;
        byte FogStateAt(float x, float y)
        {
            if (FogWidth == 0) return 2;
            int cx = (int)(float)Math.Floor((x - FogOriginX) / FogCell), cy = (int)(float)Math.Floor((y - FogOriginY) / FogCell);
            if (cx < 0 || cy < 0 || cx >= FogWidth || cy >= FogHeight) return 0;
            return Fog[cy * FogWidth + cx];
        }

        public RenderSnapshot(Caps caps)
        {
            Enemies = new Movers(caps.Enemies);
            Units = new Movers(caps.Units);
            ProjX = new float[caps.Projectiles]; ProjY = new float[caps.Projectiles];
            ProjDirX = new float[caps.Projectiles]; ProjDirY = new float[caps.Projectiles];
            ProjStartX = new float[caps.Projectiles]; ProjStartY = new float[caps.Projectiles];
            ProjTargetX = new float[caps.Projectiles]; ProjTargetY = new float[caps.Projectiles]; ProjSpeed = new float[caps.Projectiles];
            ProjKind = new int[caps.Projectiles]; ProjSource = new int[caps.Projectiles];
            ItemX = new float[caps.BeltItems]; ItemY = new float[caps.BeltItems];
            ItemDirX = new float[caps.BeltItems]; ItemDirY = new float[caps.BeltItems];
            ItemPrevX = new float[caps.BeltItems]; ItemPrevY = new float[caps.BeltItems];
            ItemKind = new int[caps.BeltItems]; ItemBridge = new bool[caps.BeltItems];
            BeltFromX = new float[caps.BeltPieces]; BeltFromY = new float[caps.BeltPieces];
            BeltPosX = new float[caps.BeltPieces]; BeltPosY = new float[caps.BeltPieces]; BeltIn = new byte[caps.BeltPieces]; BeltOut = new byte[caps.BeltPieces]; BeltSideIn = new byte[caps.BeltPieces];
            BeltDeadEnd = new bool[caps.BeltPieces]; BeltEndRefused = new bool[caps.BeltPieces]; BeltFed = new bool[caps.BeltPieces]; BeltBridge = new bool[caps.BeltPieces]; BeltWater = new bool[caps.BeltPieces]; BeltId = new int[caps.BeltPieces]; BeltStopped = new bool[caps.BeltPieces]; BeltGrey = new bool[caps.BeltPieces]; BeltTier = new byte[caps.BeltPieces];
            int burns = caps.BeltPieces + caps.Buildings + MaxBurningWalls;
            BurnId = new int[burns]; BurnThing = new byte[burns]; BurnX = new float[burns]; BurnY = new float[burns]; BurnHalf = new float[burns]; BurnLeft = new float[burns];
            HopperItem = new int[caps.Buildings * MaxHoppers]; HopperCount = new int[caps.Buildings * MaxHoppers]; HopperN = new int[caps.Buildings];
            BeltToX = new float[caps.BeltPieces]; BeltToY = new float[caps.BeltPieces];
            BuildingId = new int[caps.Buildings]; BuildingKind = new int[caps.Buildings];
            BuildingRotation = new int[caps.Buildings]; BuildingHopper = new int[caps.Buildings];
            BuildingHopperMax = new int[caps.Buildings]; BuildingHopperItem = new int[caps.Buildings];
            BuildingFed = new float[caps.Buildings]; BuildingWrecked = new bool[caps.Buildings]; BuildingStall = new byte[caps.Buildings]; BuildingPaused = new bool[caps.Buildings]; BuildingFocus = new string[caps.Buildings]; BuildingUnloaderItem = new int[caps.Buildings]; BuildingLeverId = new int[caps.Buildings]; BuildingLiveSide = new int[caps.Buildings]; BuildingPulled = new bool[caps.Buildings]; BuildingLastShot = new int[caps.Buildings]; BuildingWorkNode = new int[caps.Buildings]; BuildingStone = new bool[caps.Buildings]; BuildingLevel = new int[caps.Buildings]; BuildingTier = new int[caps.Buildings]; BuildingTierMax = new int[caps.Buildings]; BuildingTierModel = new string[caps.Buildings]; BuildingNextRateScale = new float[caps.Buildings]; BuildingNextDamageScale = new float[caps.Buildings]; BuildingNextHp = new float[caps.Buildings]; BuildingChosenAmmo = new int[caps.Buildings]; BuildingGateOpen = new bool[caps.Buildings]; BuildingFilterItem = new int[caps.Buildings]; BuildingFilterSide = new int[caps.Buildings]; BuildingSignalOn = new bool[caps.Buildings]; BuildingOutLinked = new bool[caps.Buildings]; BuildingWatchesBelt = new bool[caps.Buildings]; BuildingEndBeside = new bool[caps.Buildings]; BuildingHeroBoost = new float[caps.Buildings]; BuildingHeroBoosted = new bool[caps.Buildings]; BuildingReload = new float[caps.Buildings]; BuildingAmmoFraction = new float[caps.Buildings]; BuildingTarget = new int[caps.Buildings]; BuildingHoldFire = new byte[caps.Buildings]; BuildingIdle = new byte[caps.Buildings];
            BuildingRising = new bool[caps.Buildings];
            BuildingLight = new byte[caps.Buildings]; BuildingLightReason = new byte[caps.Buildings];
            BuildingInSides = new byte[caps.Buildings]; BuildingOutSides = new byte[caps.Buildings]; BuildingLastOut = new byte[caps.Buildings];
            int sites = caps.Buildings + caps.BeltPieces;
            SiteId = new int[sites]; SiteProgress = new float[sites]; SiteX = new float[sites]; SiteY = new float[sites]; SiteDown = new bool[sites]; SiteTree = new bool[sites]; SiteMend = new bool[sites];
            BuildingAmmoCount = new byte[caps.Buildings]; BuildingShowsAmmo = new bool[caps.Buildings];
            BuildingAmmoItem = new int[caps.Buildings * MaxAmmo]; BuildingAmmoShots = new int[caps.Buildings * MaxAmmo]; BuildingAmmoMaxShots = new int[caps.Buildings * MaxAmmo];
            BuildingMaxHp = new float[caps.Buildings]; BuildingRallyX = new float[caps.Buildings]; BuildingRallyY = new float[caps.Buildings]; BuildingRule = new byte[caps.Buildings];
            BuildingX = new float[caps.Buildings]; BuildingY = new float[caps.Buildings]; BuildingHalf = new float[caps.Buildings]; BuildingReach = new float[caps.Buildings];
            BuildingHp01 = new float[caps.Buildings]; BuildingProgress = new float[caps.Buildings]; MakeGarrison(caps);   // FTT-331, RenderSnapshot.Garrison.cs
        }
    }

    // Enemies or units by slot. Generation changes when a slot is given to a new thing, so a pooled
    // model knows to reset itself.
    public sealed class Movers
    {
        public int High;                 // one past the highest slot in use
        public readonly bool[] Alive;
        public readonly int[] Generation, Kind, ShockItem;   // ShockItem (rules 136, enemies): the ammo item of the lightning stun on it now (Tables.Items), -1 none; the Shocked bit of Effects says the same
        public readonly float[] X, Y, Facing, Hp01, MaxHp;
        public readonly byte[] State, Effects, Rule;
        // Enemies (8 Nov, second wave): what it attacks now (0 none), the item it carries off (-1 none: the
        // carrion kite), in lake or river water now (a swimmer). Units leave them at 0, -1, false.
        public readonly int[] Target, Carry;
        public readonly bool[] InWater;
        // Enemies: the shield husk's shield burnt away (sim e06fbbb, Enemies.ShieldGone); draw it without. Units false.
        public readonly bool[] ShieldGone;
        // Enemies: 19 Nov, rules 49: the id of the enemy whose dome it shelters in (the shield husk), 0 for none; a tower shot without piercesDome bounces off it while inside. Units 0.
        public readonly int[] ShelterOf;
        // Enemies: 19 Nov night, rules 61: its row at a wall (0 touches the wall), -1 none; Climbing while it climbs its pile. Units -1, false.
        public readonly int[] PileRow;
        public readonly bool[] Climbing;
        // Enemies: a day roamer wanders within this many metres of its rift (sim 639358a, Enemies.HomeRadius); 0 for a night attacker.
        public readonly float[] HomeRadius;
        // Enemies: part of a wave still gathering on the dead soil by day (sim Enemies.Gathering); false once released to march. Units false.
        public readonly bool[] Gathering;
        // Units: healed this tick near the Hearthfire (sim 496ea8e, Units.Healing). Enemies false.
        public readonly bool[] Healing;
        // Why a unit does nothing (sim 2777f21, Units.Idle): an IdleReason value, 0 when busy; always 0 for enemies.
        public readonly byte[] Idle;
        // Enemies: standing still by the sim's own state (EnemyState.Idle; State then reads 0 so the walk pose is kept), for a still
        // frame instead of walking on the spot (the sweep of 12 Nov). Units false.
        public readonly bool[] Standing;
        /// <summary>16 Nov: each enemy's form (Hollowtide.Core.Forms: 0 day, 1 night, 2 full moon, 3 blood moon) and the size it is drawn at (1 its own).</summary>
        public readonly byte[] Form;
        public readonly float[] Size;
        /// <summary>17 Nov (ui's range rings): how far it strikes, in metres from its centre: an enemy's reach (its AttackRange plus its body), a unit's Range.</summary>
        public readonly float[] Range;
        /// <summary>22 Nov (sim rules 98, World.Charge01): enemies: how far its wind-up has got, 0 none to 1 it lands now (the necromancer's meteor grows with it). Units 0.</summary>
        public readonly float[] Charge01;
        /// <summary>26 Nov (board hollowtide/windup-radius, World.BlastRadius): enemies: how far round where its shot lands it hurts, in metres, 0 none; with Charge01 and the AttackWindup spot, the meteor circle. Units 0.</summary>
        public readonly float[] Blast;
        // Weapon faces the target (sim 703b335): units: the enemy id aimed at (0 none) and this tick's move as a unit vector (0, 0
        // standing); enemies: the walk heading as a unit vector, which can differ from Facing while turning to strike.
        public readonly int[] AimId;
        /// <summary>19 Nov night (ui's bat alert): enemies: the building or unit id it has picked to go for, set the tick it picks (a saboteur bat: its least guarded building) and kept till it changes its mind (rechecked each second); 0 while it walks the road. Units 0.</summary>
        public readonly int[] Chase;
        public readonly float[] MoveX, MoveY, HeadX, HeadY;
        // Units: the "Focus first" rule word (sim 6baec9d, FocusOf), null none. Enemies null.
        public readonly string[] Focus;
        // Units: the building that made it (the sim's MadeBy, c4f5e2f), 0 when none. Enemies leave it at 0.
        public readonly int[] Home;

        public Movers(int cap)
        {
            Alive = new bool[cap]; Generation = new int[cap]; Kind = new int[cap];
            X = new float[cap]; Y = new float[cap]; Facing = new float[cap]; Hp01 = new float[cap]; MaxHp = new float[cap];
            State = new byte[cap]; Effects = new byte[cap]; Rule = new byte[cap]; ShockItem = new int[cap];
            Target = new int[cap]; Carry = new int[cap]; InWater = new bool[cap]; Home = new int[cap]; ShieldGone = new bool[cap]; ShelterOf = new int[cap]; PileRow = new int[cap]; Climbing = new bool[cap]; HomeRadius = new float[cap]; Gathering = new bool[cap]; Healing = new bool[cap]; Focus = new string[cap]; Idle = new byte[cap]; Standing = new bool[cap]; Form = new byte[cap]; Size = new float[cap]; Range = new float[cap]; Charge01 = new float[cap]; Blast = new float[cap]; AimId = new int[cap]; Chase = new int[cap]; MoveX = new float[cap]; MoveY = new float[cap]; HeadX = new float[cap]; HeadY = new float[cap];
        }

        public int Capacity => Alive.Length;
    }

    // How big each list may get. From content/limits.json: the stores the same on every platform (the rules' sizes, 24 Nov), the pace by profile.
    public struct Caps
    {
        public int Enemies, Units, Projectiles, BeltItems, BeltPieces, Buildings, TicksPerFrame;

        public static Caps Default(bool web) => Of(new Hollowtide.Core.Limits(), web);

        static Caps Of(Hollowtide.Core.Limits lim, bool web) => new Caps
        {
            Enemies = lim.MaxEnemies, Units = lim.MaxUnits, Projectiles = lim.MaxProjectiles,
            BeltItems = lim.MaxBeltItems, BeltPieces = 8192, Buildings = 2048, TicksPerFrame = web ? 2 : 4,
        };

        // The same with the numbers content/limits.json gives: the store sizes from the rules' one reader (GameContent.StoreSizes), the pace by profile.
        public static Caps FromLimits(IReadOnlyDictionary<string, string> content, bool web)
        {
            if (!content.TryGetValue("limits", out var text)) return Default(web);
            var all = Newtonsoft.Json.Linq.JObject.Parse(text);
            var lim = new Hollowtide.Core.Limits();
            Hollowtide.Game.GameContent.StoreSizes(all, lim);
            var caps = Of(lim, web);
            caps.TicksPerFrame = (int?)all[web ? "web" : "desktop"]?["ticksPerFrameCap"] ?? caps.TicksPerFrame;
            return caps;
        }
    }

    // One thing that happened, for sound and effects only. Same fields as the sim's SimEvent.
    public struct WorldEvent
    {
        public int Type, Id, Kind, Other;
        public float Amount, X, Y;
    }

    // Damage kinds, the sim's own, for the World, which does not reference the sim.
    public static class DamageKinds
    {
        public const int Physical = (int)Hollowtide.Core.DamageKind.Physical, Pierce = (int)Hollowtide.Core.DamageKind.Pierce, Fire = (int)Hollowtide.Core.DamageKind.Fire,
            Frost = (int)Hollowtide.Core.DamageKind.Frost, Lightning = (int)Hollowtide.Core.DamageKind.Lightning, Holy = (int)Hollowtide.Core.DamageKind.Holy, Rock = (int)Hollowtide.Core.DamageKind.Rock;
        // In the number order, in lower case: the sound table's words.
        public static readonly string[] Names = Array.ConvertAll(Enum.GetNames(typeof(Hollowtide.Core.DamageKind)), name => name.ToLowerInvariant());
    }

    // Event numbers, the sim's own, for the World, which does not reference the sim.
    public static class EventTypes
    {
        public const int BuildingPlaced = (int)Hollowtide.Game.EventType.BuildingPlaced;
        public const int BuildingDestroyed = (int)Hollowtide.Game.EventType.BuildingDestroyed;
        public const int ShotFired = (int)Hollowtide.Game.EventType.ShotFired;
        // Right after a ShotFired at an enemy: Id the shooter, Other the target, Pos where it stood when the shot left (sim a08df40).
        public const int ShotAimed = (int)Hollowtide.Game.EventType.ShotAimed;
        public const int Hit = (int)Hollowtide.Game.EventType.Hit;
        public const int Died = (int)Hollowtide.Game.EventType.Died;
        // The bosses: Id enemy, Kind its kind, Other the wall, Amount seconds in the air, Pos where it lands.
        public const int EnemyLeapt = (int)Hollowtide.Game.EventType.EnemyLeapt;
        // Id the dragon, Kind facing in degrees (0 east, counter-clockwise), Other half angle in degrees, Amount cone length in metres, Pos the mouth.
        public const int FireBreath = (int)Hollowtide.Game.EventType.FireBreath;
        // Id the thing, Kind 0 wall piece, 1 building, 2 belt tile, Other the enemy, Amount burn seconds, Pos its centre.
        public const int CaughtFire = (int)Hollowtide.Game.EventType.CaughtFire;
        // Id the ox, Kind its kind, Other the wall piece, Amount seconds the run takes, Pos the target point.
        public const int ChargeStarted = (int)Hollowtide.Game.EventType.ChargeStarted;
        // Id the ox, Kind 1 the piece broke outright, 0 it stands, Other the piece, Amount damage, Pos where it hit.
        public const int ChargeHit = (int)Hollowtide.Game.EventType.ChargeHit;
        // Id the colossus, Kind units killed (each also raises Died), Amount reach in metres, Pos its centre.
        public const int GroundCrushed = (int)Hollowtide.Game.EventType.GroundCrushed;
        // Id the tree (node), Kind its item, Other the boss, Pos the tree. NodeRemoved fires for it the same tick.
        public const int TreeTrampled = (int)Hollowtide.Game.EventType.TreeTrampled;
        public const int ItemArrived = (int)Hollowtide.Game.EventType.ItemArrived;
        public const int ItemProduced = (int)Hollowtide.Game.EventType.ItemProduced;
        public const int UnitMade = (int)Hollowtide.Game.EventType.UnitMade;
        public const int WallDestroyed = (int)Hollowtide.Game.EventType.WallDestroyed;
        public const int BeltIgnited = (int)Hollowtide.Game.EventType.BeltIgnited;
        public const int SunburnStarted = (int)Hollowtide.Game.EventType.SunburnStarted;
        public const int BuildingDamaged = (int)Hollowtide.Game.EventType.BuildingDamaged;
        // The second wave (8 Nov; AttackWindup is further down). Id enemy, Kind its kind, Other the building shot, Amount damage, Pos where it stands: the bone archer's arrow.
        public const int EnemyShot = (int)Hollowtide.Game.EventType.EnemyShot;
        // Id the belt piece or building it was taken from, Kind the item, Other the enemy, Pos there: the kite's dive.
        public const int ItemLost = (int)Hollowtide.Game.EventType.ItemLost;
        // Id the swimmer, Kind its kind, Pos where it comes up onto land.
        public const int Surfaced = (int)Hollowtide.Game.EventType.Surfaced;
        public const int BeltDestroyed = (int)Hollowtide.Game.EventType.BeltDestroyed;
        public const int TowerFrozen = (int)Hollowtide.Game.EventType.TowerFrozen;
        public const int PileAdded = (int)Hollowtide.Game.EventType.PileAdded;
        public const int PileSpent = (int)Hollowtide.Game.EventType.PileSpent;
        public const int NodeDry = (int)Hollowtide.Game.EventType.NodeDry;
        public const int Bounced = (int)Hollowtide.Game.EventType.Bounced;
        public const int Resisted = (int)Hollowtide.Game.EventType.Resisted;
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
        // At dusk on a oneRiftPerNight map: Id the rift's index that sends tonight (-1 every rift), Other the night, Pos that rift or the core (sim 0fee40f).
        public const int RiftChosen = (int)Hollowtide.Game.EventType.RiftChosen;
        // Sim e06fbbb. Id the archer, Kind its kind, Other the building, Amount the damage, Pos the building (damage lands when the arrow arrives).
        public const int FireArrow = (int)Hollowtide.Game.EventType.FireArrow;
        // Sim 6a60943. Id the archer, Kind its kind, Other the building aimed at, Amount the draw seconds (3), Pos the building: the draw starts; FireArrow follows at release, none if it dies.
        public const int FireArrowDraw = Hollowtide.Core.CoreEvents.FireArrowDraw;
        // A sword swing (sim 2777f21): Id the swinger, Kind the arc in degrees, Other the aim in whole degrees (0 east, 90 north), Amount the reach.
        public const int MeleeSwing = Hollowtide.Core.CoreEvents.MeleeSwing;
        // Id the enemy, Kind its kind, Other whose fire did it, Pos the enemy: the husk's shield is gone for good.
        public const int ShieldBurnt = (int)Hollowtide.Game.EventType.ShieldBurnt;
        // Sim 23c2ac9. Id the boss, Kind its kind, Other how many it raised, Amount the radius in metres, Pos the boss:
        // the necromancer's call. Each raised one also raises EnemySpawned with Other the boss and Amount 1.
        public const int BossSpecial = (int)Hollowtide.Game.EventType.BossSpecial;
        // Sim ebdcc6b. Id the building, Kind the item, Other where it went (belt piece, fork or building), Pos the belt start: an item really left the out stock.
        public const int ItemOut = (int)Hollowtide.Game.EventType.ItemOut;
        // Sim bd7170c. Id the hero, Pos the fire's spot he now stands on: a recall (after 3 s, or at once when he was dead).
        public const int HeroRecalled = (int)Hollowtide.Game.EventType.HeroRecalled;
        // Sim bd7170c. Id the unit, Kind its unit kind, Pos where it stood: sent away for good (no Died event).
        public const int UnitDismissed = (int)Hollowtide.Game.EventType.UnitDismissed;
        // Sim b789bea. Id the necromancer, Kind the boss kind called, Other the new boss id, Amount its place in his list (1 the first), Pos where it stands.
        public const int Summoned = (int)Hollowtide.Game.EventType.Summoned;
        // Sim 639358a. Id the tower, Kind its building kind, Other the enemy in range, Pos the tower: it would shoot but holds no ammo (at most one per 3 s per tower).
        public const int TowerDry = (int)Hollowtide.Game.EventType.TowerDry;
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
        public const int BuildStarted = (int)Hollowtide.Game.EventType.BuildStarted;
        public const int BuildDone = (int)Hollowtide.Game.EventType.BuildDone;
        public const int TakeDownStarted = (int)Hollowtide.Game.EventType.TakeDownStarted;
        public const int TakeDownDone = (int)Hollowtide.Game.EventType.TakeDownDone;
        public const int TakeDownCancelled = (int)Hollowtide.Game.EventType.TakeDownCancelled;
    }
}
