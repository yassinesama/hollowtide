using System.Collections.Generic;
using UnityEngine;

// What the UI reads and what it sends. The UI never talks to the sim directly: the bridge
// (unity/Assets/Hollowtide/Bridge/, owned by shift-world) fills one UiState in place every frame
// from sim.State, and turns the UI commands below into the sim's own Command records.
// Positions are sim metres: x east, y north. The UI shows them on the Unity ground as (x, 0, y).
namespace Hollowtide.UI
{
    public enum UiPhase { Day, Dusk, Night }
    // What a tower aims at. Mapped by name to sim's rule: Strongest is HighestHp, ClosestToHearthfire
    // is First, Weakest is LowestHp; FlyersFirst and Nearest are new (8 Nov).
    public enum UiTargetRule { Strongest, ClosestToHearthfire, Weakest, FlyersFirst, Nearest }
    public enum UiRunResult { Playing, Won, Lost }
    public enum UiWeapon { Bow, Sword }

    public class UiClock
    {
        public int day = 1;
        public UiPhase phase;
        public float secondsLeftInPhase;
        public bool dayHeld;          // sim Clock.DayHeld (19 Nov): day 1 waits for the first day's steps; no day clock then
        public string seasonName;     // from content: "summer", "autumn", "winter", "spring" (8 Nov)
        public int seasonCount;       // how many seasons content lists
        public int nightCount;        // nights in the run (12), 0 while unknown
        public int speed = 1;   // 0 pause, 1, 2, 3
    }

    public class UiHopper
    {
        public string item;     // what is inside, null when empty
        public int count;
        public int max = 10;
    }

    public struct UiAmmoLine { public string item; public int shots, maxShots; }

    // A building, a tower, a barracks, a storehouse, a junction: anything placed with a size.
    public class UiBuilding
    {
        public int id;
        // The sim's own reach in metres (17 Nov, sim 1fe0c79 BuildingReach): a tower's range with its bonus, a camp's or
        // mine's work radius, a repairer's reach, an outpost's sight; 0 none or unknown.
        public float reach;
        // A frame rising (buildProgress 0 to 1, 1 once it stands) or a thing coming down (takeDownProgress 0 to 1, 0 otherwise).
        public bool rising; public float buildProgress = 1f, takeDownProgress;
        public string kind;
        public Vector2 pos;
        public int rotation;
        public float hp, maxHp;
        public UiHopper hopper = new UiHopper();
        public bool hasHopper;
        public float progress;
        public UiTargetRule targetRule = UiTargetRule.ClosestToHearthfire;
        public string focus;   // towers: focus first (sim FocusOf, 11 Nov), null for none
        public string idle;    // why it does nothing (sim Building.Idle, an IdleReason name), null or "None" when working
        public bool hasRally;
        public Vector2 rally;
        // A garrison barracks (FTT-311; the bridge fills these from the snapshot, never worked out on the screen): one line per kind of its list
        // (wanted, most, alive here, fire level it opens at), the fish counted in the last minute and how many soldiers that feeds, and what is
        // still to come per item to reach the wanted numbers. garrison false: an old barracks, none of these is read.
        public bool garrison;
        public List<UiGarrisonLine> garrisonLines = new List<UiGarrisonLine>();
        public int fishLastMinute, fishFeeds, garrisonAlive;   // the fed count of the last minute (the item its row says it is fed: garrisonFedItem)
        public string garrisonFedItem;
        public Dictionary<string, int> garrisonToCome = new Dictionary<string, int>();
        // How well a tower is fed, 0 to 100: shots the belt delivers against shots it could fire.
        // Negative when the sim does not say.
        public float fedPercent = -1f;
        // A tower's ammo in shots (the sim's TowerAmmo): only what it holds, in feed order. Empty means
        // it has nothing to fire. showsAmmo is true for every tower.
        public bool showsAmmo;
        public List<UiAmmoLine> ammo = new List<UiAmmoLine>();
        // Why a fed tower holds fire by design (sim Building.HoldFire, 11 Nov): "OnlyImmune" (every target in
        // range shrugs this ammo off) or "TooClose" (an enemy inside its least range). Null or "None": it is not.
        public string holdFire;
        public int arrows = -1, tips = -1, arrowsMax = 100, tipsMax = 100;   // old: unread, go when the bridge stops filling them
        // A tower's tiers (19 Nov, sim 0996268c BuildingTier and its next numbers): tier now (0 its own), the top tier (0: it has none,
        // no Upgrade shows), and what the next tier multiplies: shots, damage a shot, and the next full health (0 unchanged).
        public int tier, tierMax;
        public float nextRateScale = 1f, nextDamageScale = 1f, nextHp;
        public string chosenAmmo;   // on an endless ammo map: the item it is kept full of (sim BuildingChosenAmmo), null elsewhere
        // Upgraded to stone: double health. What the next step costs is on its bar row's ladder (BarRow.NextStep).
        public bool stone;
        public bool endBeside;   // an open belt end beside it holds what it takes but runs along it, feeding nothing (sim 07c32a9d)
        public bool heroBoosted;   // inside the hero's ring: fires faster (sim, 18 Nov)
        public int level = 1;   // 1 wood, 2 stone, 3 iron (sim 2a5a84f5, RenderSnapshot.BuildingLevel)
        // The belt blocks (sim 627ca758): a gate's gateOpen, a filter's filterItem (null none) and filterSide (the yellow arrow,
        // 0 north to 3 west, -1 not a filter), a watcher's signalOn (on while the belt in front is empty).
        public bool gateOpen, signalOn;
        public string filterItem;
        public int filterSide = -1;
        // 18 Nov, for the card's hints: outLinked false when a gate's or filter's front leads nowhere, watchesBelt false when no
        // belt is on the tile a watcher faces. True until the bridge says (no wrong hint).
        public bool outLinked = true, watchesBelt = true;
        // Destroyed: it stays on the map as a ruin (hp 0) until the player rebuilds or clears it.
        public bool wrecked;
        // A ruin: what Rebuild costs and what Clear gives back (half the cost each). The bridge
        // fills them from the sim; when empty the UI shows half the catalog cost.
        public Dictionary<string, int> rebuildCost = new Dictionary<string, int>();
        public Dictionary<string, int> clearRefund = new Dictionary<string, int>();
        // Buildings with two inputs (pot maker, barracks) have one
        // hopper per input: hopper is the first, the others are here.
        public List<UiHopper> moreHoppers = new List<UiHopper>();
        // Why it is quiet, from the sim: node_empty, waiting_for_input, output_full, frozen, no_recipe,
        // nothing_picked, pile_empty. Null when working.
        public string stall;
        // The lantern on its roof and why it is amber or red (LightWords has the words).
        public UiLight light;
        public string lightReason;
        // An unloader: the item it takes from the pile. Null when nothing is picked, and for any other building.
        public string pickedItem;
        // A tower with several ammos fires, per shot, the one that hurts its target most. This is
        // the item of its last shot (null before the first): the counter lights that hopper up.
        public string lastAmmo;
        // Items this building takes in (a tower's feeds). Filled by the bridge from content.
        public List<string> accepts = new List<string>();
        // Storehouses: the items that arrived by belt in the last few seconds (from ItemArrived events).
        public List<string> arriving = new List<string>();
        // A tower with nothing to fire (sim TowerDry, 10 Nov): it pulses on the minimap.
        public bool dry;
        // Stopped by the player (SetPaused, 11 Nov): the card's button says Resume, the stall word is "paused".
        public bool paused;
    }

    public class UiBelt
    {
        public int id; public Vector2 from, to;
        public bool rising; public float buildProgress = 1f, takeDownProgress;
        public bool deadEnd;   // the "to" end touches nothing: items will pile up there
        public bool endRefused;   // the "to" end touches a building that does not take what comes (17 Nov, asked of sim): jammed there
        public bool bridge;    // rides over another belt on this tile: the tile below has its own row at the same place
        public int tier;       // steps taken up the belt's ladder (rules 131): 0 plain, then the belt row's tiers in order; a bridge or water tile never steps
        // FTT-385 (rules 147): one of an elevator's two tiles. The world card fills these from RenderSnapshot.Elevator* and the belt row; the card shows them as given.
        public bool elevator;
        public bool elevatorUp;        // items climb from this elevator's foot to its top
        public float hp, maxHp;        // its life now and in full (RenderSnapshot.ElevatorHp, ElevatorMaxHp)
        public float itemsPerSecond;   // what it carries: the belt's rate at its step
    }
    // One item a building eats or makes, over the last minute (sim's ItemRate).
    public class UiItemRate { public string item; public float madePerMinute, neededPerMinute; public float plainMadePerMinute = -1f;
        // At full speed for its state now (kind, level, node, season, techs), steady from the first second (16 Nov, Yassine: "the
        // theoretical one when it is at full speed"); -1 until the game says. The card shows these first, the live ones in the tip.
        public float ratedMadePerMinute = -1f, ratedNeededPerMinute = -1f, nextRatedMadePerMinute = -1f; }   // next: at its next ladder step (FTT-488, the rules' NextRated), 0 at the top   // plain: without tech boosts, -1 unknown (11 Nov)
    // The building card's numbers (IUiGame.TryBuildingStats). The tower lines only when isTower.
    public class UiBuildingStats
    {
        public List<UiItemRate> rates = new List<UiItemRate>();
        public bool isTower;
        public float shotsPerMinute, maxShotsPerMinute, range, damagePerShot;
        // Tech boosts on this building (11 Nov): the bought tech ids that boost it now, and the tower's
        // numbers without them (-1 unknown). The card shows a badge per tech and the boosted numbers.
        public List<string> boosts = new List<string>();
        public float plainRange = -1f, plainShotsPerMinute = -1f;
        // What is cooking (DESIGN.md "Every building shows what is cooking", 8 Nov): the item being
        // made, or the unit for a barracks; how far along, 0 to 1; the seconds left. When idle both
        // are null, and missing names what it still waits for (item to how many short).
        public string cookingItem, cookingUnit;
        public float progress, secondsLeft;
        public Dictionary<string, int> missing = new Dictionary<string, int>();
        // Makers that make sense (10 Nov): one entry per recipe, the stocks in and out with their caps,
        // and for a barracks the units waiting to come out (oldest first, up to queueMax). Empty while
        // the game does not say: the card then falls back to cookingItem, progress and the hoppers.
        public List<UiMakeSlot> making = new List<UiMakeSlot>();
        public List<UiStock> stocksIn = new List<UiStock>(), stocksOut = new List<UiStock>();
        public List<string> queue = new List<string>();
        public int queueMax;
    }

    // One thing a maker makes: an item, or a unit for a barracks. stall is a snake_case word
    // (output_full, no_input, unit_cap...), null while running; missing names what it is short of.
    public class UiMakeSlot
    {
        public string item, unit;
        public float progress;
        public bool running;
        public string stall;
        public Dictionary<string, int> missing = new Dictionary<string, int>();
        public int queued;   // a unit recipe: how many more the stock on hand makes, at most 5 (sim MakeLine.Queued)
    }

    public struct UiStock { public string item; public int count, cap; }

    public class UiWall
    {
        public int id; public Vector2 from, to; public string kind; public float hp, maxHp;
        public int level, maxLevel;   // its step on its chain (wooden, plank, stone, ironbound: 1 to 4, sim rules 41), 0 unknown
        public bool rising; public float buildProgress = 1f, takeDownProgress;
        // Walls only mend by hand: the hero unloads this item into the piece (HeroUnload with the wall id).
        public string repairItem;   // the bridge fills it from the wall row (FillRepair)
        public float hpPerItem = 10f;
    }
    public class UiNode { public int id; public string kind; public Vector2 pos; public float radius; public int remaining; public bool rising; public float buildProgress = 1f, takeDownProgress;
        public int openLevel;   // the core level its ore opens at (11 Nov, sim locked_<level>); 0 or below the core's level: open
        // The resource card (13 Nov, Yassine): the most it holds (0: not sent yet), a deposit that never runs out, and
        // the mines digging it of the most allowed (mineCap 0: not sent yet). Sim names them, world maps them.
        public int maxRemaining; public bool unlimited; public int mines, mineCap;
    }
    // One thing on the clock, any kind: a frame rising, or coming down when down is true.
    public struct UiSite { public int id; public bool down; public float progress; }
    // A circle things can be built in. radius is in world units, like a tower's range.
    public struct UiBuildCircle { public Vector2 pos; public float radius; }
    public class UiQueuedBuild { public string kind; public Vector2 pos, from, to, spot; public int rotation; public bool wall; public int repairId;
        public List<Vector2> belt; }   // a queued belt's drawn points still to lay (sim 4851e1b), null when it is not a belt
    // A thing that finished coming down, and what it gave back (empty: nothing, so no toast).
    public class UiTakenDown { public int id; public Vector2 pos; public Dictionary<string, int> refund; }
    public struct UiWaveEntry { public string enemyKind; public int count; }
    // side (sim RiftSide, 18 Nov): the side of the base it attacks, 0 north, 1 east, 2 south, 3 west, -1 unknown (then its place says).
    public class UiRift { public int id; public Vector2 pos; public int side = -1; public bool open = true; public bool visible; public List<UiWaveEntry> nextWave = new List<UiWaveEntry>();
        public int opensNight; }   // sim Rift.OpensNight: the first night it sends (17 Nov: a new side is flagged the day before)
    public class UiOutpost { public int id; public Vector2 pos; public float radius; }
    // A laid trap row (sim World.Traps, 18 Nov): its tiles from first to last, the way its stakes point (sim side, -1 unknown),
    // its charges left, and whether the game lets it be turned after laying.
    // What a broken or burnt wall or gate piece leaves on its edge (sim rules 40, 18 Nov): blocks nothing; R restores it
    // (RestoreWall), X takes it away (Remove with its id).
    public class UiWallRuin { public int id; public string kind; public Vector2 from, to; }
    public class UiTrap { public int id; public string kind; public Vector2 from, to; public int facing = -1, charges, maxCharges; public bool canTurn; }
    // The Hearthfire is also the base storehouse: what the hero unloads into it joins the pile.
    // Growing it is an explicit button (GrowHearthfire) that costs wood from the pile.
    public struct UiBillLine { public string item; public int count, delivered; }

    // First Night, from the sim's State.Tutorial. active is false outside it.
    // How a run without a last night went (sim State.Score, 16 Nov): nights held, how long the last night lasted, the fire's
    // health at the last dawn, and whether it was won.
    // UiRunScore, the run's result from the rules, lives with the leaderboard in RunBoard.cs (21 Nov).

    public class UiTutorial
    {
        public bool active, done, stalled, finished, wantsRealGame, hasSpot, isLine;
        public int step, steps;
        public string text, say, helperText, barKind;
        public string touchText, helperTouchText;   // the phone's words, null when the same as above
        // The step's helper (16 Nov, content's hero tutorial): its kind ("arrowToBar", "arrowToBuilding", "keycap", "arrowToUi"...),
        // the key a "keycap" helper shows ("Tab", "Shift+H", "C", "V"), the part of the screen an "arrowToUi" points at ("focus").
        public string helperKind, helperKey, helperUi;
        public string helperUnit;   // an "arrowToUnit" helper's unit kind (a unit id): the arrow goes over the first one
        public List<string> bar = new List<string>();   // the kinds the bar shows on this step
        public Vector2 spot, from, to;
        // An "arrowToUnit" helper's "place" (where to send the unit, the gate side), asked of sim: the arrow goes there once it is selected.
        public bool hasPlace;
        public Vector2 place;
        // The guided start (12 Nov, docs/DESIGN.md "the guided start"): the only controls this step shows and
        // accepts (sim's tokens: bar:<kind>, place:<kind>, belt, select:<kind or id>, card:<button>, core:grow,
        // hero:<order>, none), the thing the world lights (a building id, 0 none), the building's size in tiles
        // for the ground mark, the "Got it" label on a button step ("" none), and which guided game this is.
        public List<string> allow = new List<string>();
        public int lookAt, tiles;
        public string button = "";
        // Why the step is not passing yet (sim TutorialView.Why, 19 Nov: "too_far_from_road" on a towerCovers step), "" none.
        public string why = "";
        public int game, games, nextGame = -1;
        public string gameId, nextGameId, nextMap;
        // The mission the quest log shows (12 Nov, Yassine): its number (a new one means a new mission), its title,
        // its count and total (0: no count), and done for about a second after its last step passes.
        public int mission = -1, missionCount, missionTotal;
        public string missionText;
        public string missionItem;   // FTT-475: the item the mission counts ("wood", sim TutorialView.MissionItem), null none: its icon beside the bar
        public bool missionDone;
        // The least time the mission stays on screen, in seconds, from the sim per step (0: the UI's own 3 s).
        public float missionMinShow;
        // A guided belt step's one line (sim BeltLine, tile centres giver to taker); empty on other steps.
        public List<Vector2> beltLine = new List<Vector2>();   // unused since free steps (12 Nov); kept for the bridge
        // Places the step suggests (19 Nov, the first day: "3 spots where a lumber camp could go"), drawn as gold squares on the
        // ground sized to barKind's building; empty none.
        public List<Vector2> spots = new List<Vector2>();
        public string spotsKind;      // sim TutorialView.SpotsKind: the building the spots are sized for (a building id), null: barKind
        public bool opening;          // sim TutorialView.Opening: the plain game's first day steps (nothing gated)
        // The step's demonstration (19 Nov, content's step option "demo"): its kind ("belt"; later "place", "wall") and the line the
        // tool itself would lay (sim TutorialView.DemoLine, tile centres from start to end); ui plays it in gold, never placing.
        public string demoKind;
        public List<Vector2> demoLine = new List<Vector2>();
        // True when the step lists what it allows: the spotlight hides the rest. Old First Night steps list nothing.
        public bool Guided => active && allow.Count > 0;
        public bool Allows(string token) => !Guided || allow.Contains(token);
    }

    public class UiHearthfire
    {
        public int id; public Vector2 pos; public int level = 1; public bool lit = true; public float hp = 1, maxHp = 1;
        public int unitCap;              // units it can hold now
        public float lightRadius;        // metres of light around it now
        public List<UiBillLine> bill = new List<UiBillLine>();   // what the next level costs from the pile, empty at the top
        public int growWood;             // old: unread, goes when the bridge stops filling it
        public int nextUnitCap;          // unit cap after growing
        public float nextLightRadius;    // light after growing
        public UiLight light;            // its lantern, as a building's
        public string lightReason;
    }

    // The hero: where he is, his health, his weapon and the stack on his back.
    public class UiHero
    {
        public string idle = "";   // why he stopped: nothing_left, cannot_reach, stack_full, taken; "" while he works (sim bd47290)
        public int id;   // the sim's id for orders (MoveUnits, AttackTarget, AttackMove); 0 until the bridge says it (10 Nov)
        public Vector2 pos;
        public float hp = 1, maxHp = 1;
        public UiWeapon weapon;
        public float range;   // how far he hits with the weapon in hand (17 Nov, asked of sim), 0 unknown
        // Where a walk order will really stop him: the closest reachable point to the click
        // (a click on rock still walks him there). hasMoveTo is false when he stands.
        public bool hasMoveTo;
        public Vector2 moveTo;
        // Two columns on his back, each one kind of item, up to stackMax each.
        public string stackItem;     // first column, null when empty
        public int stackCount;
        public string stackItem2;    // second column, null when empty
        public int stackCount2;
        public int stackMax = 10;

        public string ItemAt(int column) => column == 0 ? stackItem : stackItem2;
        public int CountAt(int column) => column == 0 ? stackCount : stackCount2;
        public bool Carrying => (stackItem != null && stackCount > 0) || (stackItem2 != null && stackCount2 > 0);
        public int Total => (stackItem != null ? stackCount : 0) + (stackItem2 != null ? stackCount2 : 0);
        public int Count(string item) => (item != null && item == stackItem ? stackCount : 0) + (item != null && item == stackItem2 ? stackCount2 : 0);
        public bool dead;
        public float respawnIn;      // seconds until he is back at the Hearthfire
        public bool leadingUnits;    // units are following him
        // Recall to the fire (11 Nov): seconds until he is back at the core, 0 when not recalling.
        public float recallIn;
        // The game cannot show where he is (inside something, off the map): H then says to recall him.
        public bool lost;
        // Healing near the Hearthfire (11 Nov): a small green plus beside his health bar.
        public bool healing;
        // Focus first (sim FocusOf, 11 Nov): a FocusPlan word or an enemy kind, null for none. Kept through death.
        public string focus;
    }

    // Units and enemies can be thousands, so they are plain structs in a reused array:
    // the bridge writes count entries and nothing is allocated per frame.
    public struct UiActor
    {
        public int id;
        public string kind;
        public Vector2 pos;
        public float hp, maxHp;
        public UiTargetRule targetRule;
        public int homeId;   // the barracks that made it, 0 when the game does not say (9 Nov)
        public string focus;  // focus first (sim FocusOf, 11 Nov): a FocusPlan word or an enemy kind, null for none
        public string idle;   // units: why it does nothing (sim Units.Idle, an IdleReason name), null or "None" when busy
        public float range;   // how far it hits (17 Nov, asked of sim), 0 unknown: its ring when selected
    }

    // The map for the minimap: its bounds in sim metres and a grid of its ground.
    // terrain: 0 ground, 1 water, 2 frozen water, 3 rock, 4 forest, 5 plateau, 6 ramp.
    // terrainVersion goes up when the terrain changes (a new map, the lake freezing).
    public class UiMap
    {
        public Rect bounds = new Rect(-60, -60, 120, 120);
        public float cellSize = 1f;
        public int width, height;
        public byte[] terrain;
        public int terrainVersion;
    }

    // How many of a kind stand (rising ones and ruins count) and the most allowed now; next is the most allowed one fire level up
    // (equal to cap when growing the fire changes nothing, or when the game does not say).
    public struct UiBuildCap
    {
        public int have, cap, next;
        public bool Full => cap >= 0 && have >= cap;
    }

    public class UiState
    {
        public UiPerf perf = new UiPerf();   // the performance numbers' sample from world (14 Nov)
        public UiMap map = new UiMap();
        public UiClock clock = new UiClock();
        public Dictionary<string, int> pile = new Dictionary<string, int>();
        public UiHearthfire hearthfire = new UiHearthfire();
        // sim State.BuildCap (rules 109, 697478e2): only the building kinds with a cap now (lumber camps: 4 at fire level 1).
        public Dictionary<string, UiBuildCap> buildCaps = new Dictionary<string, UiBuildCap>();
        public UiHero hero = new UiHero();
        // The ember tree: embers not spent yet, and the technologies bought this run (ids as in content/tech.json).
        public int embers;
        public List<string> researched = new List<string>();
        public List<UiNode> nodes = new List<UiNode>();
        public List<UiBuilding> buildings = new List<UiBuilding>();
        public List<UiBelt> belts = new List<UiBelt>();
        // Holes where one belt piece was destroyed: repair with PlaceBelt(from, to).
        public List<UiBelt> beltGaps = new List<UiBelt>();
        // 26 Nov (FTT-292): the holes in the wall lines monsters walk through, from the rules (the minimap's red dots); sim metres.
        public List<Vector2> wallGaps = new List<Vector2>();
        public List<UiWall> walls = new List<UiWall>();
        public List<UiRift> rifts = new List<UiRift>();
        public List<UiOutpost> outposts = new List<UiOutpost>();
        public List<UiTrap> traps = new List<UiTrap>();
        public List<UiWallRuin> wallRuins = new List<UiWallRuin>();
        public UiActor[] units = new UiActor[256];
        public int unitCount;
        public UiActor[] enemies = new UiActor[4096];
        public int enemyCount;
        public Dictionary<string, int> stats = new Dictionary<string, int>();
        public UiRunResult result;
        public bool allRiftsClosed;   // set with result Won when the win came from closing every rift
        public bool resumedOld;       // this run came back from a save an older version wrote (SaveSlot.ResumeDiffers)
        public string mapName;        // shown small next to the day, e.g. "First light"
        public string mapId;          // the id the catalog's maps list uses, e.g. "first" or "gen-1234"
        public UiTutorial tutorial = new UiTutorial();
        public List<UiNightGroup> nextNight = new List<UiNightGroup>();   // from State.NextNight, empty when not known
        // The night replay (16 Nov): how the last night went, set at dawn or on defeat and kept until the next dusk (null
        // otherwise), and which try of the current night this is (1 the first).
        public UiNightResult nightResult;
        // The abbey without end (sim a6de28c): nights held so far (night 0 counts), and the score once the run ends (null before).
        public int nightsSurvived;
        // A night ends when its wave is cleared, with a 5 minute cap (16 Nov): enemies alive plus still to come (-1 by day or
        // unknown), the kinds not spawned yet, and the seconds before the cap ends it (-1 by day or unknown).
        public int nightEnemiesLeft = -1;
        // The last error the game hit (17 Nov, the bridge copies SimRunner.Last), null when none: the fault banner.
        public UiFault fault;
        public UiAdvice advice;
        // The Range (19 Nov, sim 80d85382): the map's flags (TowerCounters: the readout shows; DayOnly: no day clock), its lanes
        // (one monster kind each, "from" the west end), and the counters: per tower and enemy kind, per lane.
        public bool rangeMap, dayOnly;
        public bool endlessAmmo;   // sim MapView.EndlessAmmo (33b4812a): towers kept full of the ammo picked on their card
        public List<UiLane> lanes = new List<UiLane>();
        public List<UiTowerCount> towerCounts = new List<UiTowerCount>();
        public List<UiLaneCount> laneCounts = new List<UiLaneCount>();
        // The base's doors (sim 842ef9e6 Door*): the middle of each door tile's outer edge and its side, 0 north to 3 west.
        public List<UiDoor> doors = new List<UiDoor>();
        public float playSeconds = -1f;   // real time played in this game, paused time left out, kept in the save (world, 18 Nov); -1 unknown   // the advice fired last (18 Nov, content/advice.json), null none
        // sim State.ToCome (f0ec112): every spawn job still to come, by day or night. dayAttackLeft: a day wave's enemies out
        // plus to come (-1 none or unknown, asked of sim). daySize, nightSize: how big an enemy is drawn by day and at night.
        public List<UiComing> toCome = new List<UiComing>();
        public int dayAttackLeft = -1;
        public float daySize = 1f, nightSize = 1f;
        public float nightCapSecondsLeft = -1f;
        public UiRunScore score;
        public int attempt = 1;          // sim NightAttempt
        public bool nightTrialsOn;       // sim NightTrialsOn: dusk kept, a result at dawn and on defeat
        public bool canRetryNight;       // sim CanRetryNight
        public bool waitingRetry;        // sim WaitingRetry: a night lost in trials, time stands until RetryNight
        // On an endless map there is no wave list: monsters keep coming at about this many a minute.
        // 0 on a map with waves.
        public float endlessPerMinute;
        // Admin: how many of each monster kind keep spawning a minute right now (0 = none).
        public Dictionary<string, float> spawnRates = new Dictionary<string, float>();
        public float waveMultiplier = 1f;   // every night's wave size times this (admin slider, DebugWaveMultiplier)
        public int spawnBatchSeconds = 10;  // keep-spawning monsters come out as a batch this often (DebugSetSpawnBatch)
        // The rifts that wake tonight (sim RiftChosen, 10 Nov): only that side attacks; a boss night
        // has two. Empty while the game has not chosen (or does not say).
        public List<int> wakingRifts = new List<int>();
        // Alerts from the world (10 Nov): something of ours under attack (kept 8 s), enemies newly in
        // sight (kept about 5 s). age in seconds since it rang, newest has the smallest age.
        public List<UiPing> attackPings = new List<UiPing>();
        public List<UiPing> spottedPings = new List<UiPing>();
        // A necromancer lives (sim NightHeld, 10 Nov): the night does not end and he calls a boss every
        // minute. holder is the one nearest the core, null when none.
        public bool nightHeld;
        public UiNightHolder holder;
        public bool endlessPile;            // sim EndlessPile on: the strip tags the pile "endless" so a recording is never taken for a real game
        public float buildRadiusTiles;      // the build circle round the hero in tiles, 0 is off (admin slider, DebugBuildRadius)
        // Where things can be built now: the hero first (the Hearthfire while he is dead), then each
        // risen outpost. Empty when the circle is off.
        public List<UiBuildCircle> buildCircles = new List<UiBuildCircle>();
        // What the hero will walk to and build (17 Nov, sim 338ab6d State.BuildQueue, in walk order): a building, a wall line
        // or a repair, and the spot he must reach; walkingToBuild while he walks to the first, else they wait as ghosts.
        public List<UiQueuedBuild> buildQueue = new List<UiQueuedBuild>();
        public bool walkingToBuild;
        public List<UiSite> sites = new List<UiSite>();           // everything on the clock this frame
        public List<UiTakenDown> takenDown = new List<UiTakenDown>();   // finished coming down since the last frame; replaced every frame

        public int Pile(string item) => item != null && pile.TryGetValue(item, out var n) ? n : 0;
    }

    // ----- commands, one per thing the player can do from the UI (contract section 4) -----

    public abstract class UiCommand { }
    // byPlayer (sim ByPlayer, 13 Nov): a placement the player made, so a loose belt end beside it joins a junction; scripts leave it false.
    public sealed class PlaceBuilding : UiCommand { public string kind; public Vector2 pos; public int rotation; public bool byPlayer; }
    // kind null is a plain belt; "belt_water" lays only over water (8 Nov).
    // pressedOn, releasedOn (sim PressedOn, ReleasedOn, 13 Nov): the building a drag was pressed or released on, 0 for open
    // ground or a belt (that end then never joins a building beside it); null keeps the old rule (routes, stamps, old saves).
    public sealed class PlaceBelt : UiCommand { public List<Vector2> points = new List<Vector2>(); public string kind; public int? pressedOn, releasedOn; }
    // A wall line: points is the whole line with its corners (two or more points, straight
    // north, south, east or west), planned, paid and laid as one; from and to are a gate's ends.
    public sealed class PlaceWall : UiCommand { public Vector2 from, to; public string kind; public List<Vector2> points = new List<Vector2>(); }
    public sealed class Remove : UiCommand { public int id; }   // dismantle, refunds the full cost
    public sealed class RemoveBeltRun : UiCommand { public int id; }   // every belt piece joined end to end with this one
    public sealed class CancelTakeDown : UiCommand { public int id; }   // calls off a take down still under way (sim e1dbc97)
    public sealed class TutorialButton : UiCommand { public string label; }
    public sealed class SelectBuilding : UiCommand { public int id; }   // a card opened in a tutorial: passes a "click the building" step (sim, never refused)   // a guided step's button ("Got it"), sim TutorialButton(Label)
    public sealed class SetTargetRule : UiCommand { public int id; public UiTargetRule rule; }
    public sealed class SetRally : UiCommand { public int barracksId; public Vector2 pos; }
    public sealed class SetUnloaderItem : UiCommand { public int id; public string item; }   // item null clears the pick
    // A trap row (sim PlaceTrap, 17 Nov): from and to are the first and last tile of a straight row of up to 4 tiles.
    // facing (18 Nov, Yassine): the way the stakes point, a sim side (0 north, 1 east, 2 south, 3 west), R turns it.
    public sealed class PlaceTrap : UiCommand { public string kind; public Vector2 from, to; public int facing; }
    // Turns a laid trap's stakes (only offered when the trap says canTurn).
    public sealed class TurnTrap : UiCommand { public int id; public int facing; }
    // A wall ruin built back as the wall it was (sim RestoreWall, rules 40).
    public sealed class RestoreWall : UiCommand { public int ruinId; }
    // A hurt building mended whole at once (sim RepairBuilding, 0edd38ca): half its build price times the share of health it lacks.
    public sealed class RepairBuilding : UiCommand { public int id; }
    // A gate is made out of a wall, not placed (19 Nov, Yassine: "we click on a wall and say we transform that part into a gate ...
    // like in Age of Mythology"): the wall piece clicked, the gate starting from it. The answer's plan holds the pieces that would
    // become the gate, its cost the price. GateToWall turns a gate back into its wall. Names until sim sends its own.
    public sealed class MakeGate : UiCommand { public int wallId; }
    public sealed class GateToWall : UiCommand { public int gateId; }
    // An error in the game (17 Nov): what broke in plain words ("laying a belt failed"), whether the game goes on, whether it was
    // reported, and the tick and Time.time it happened, so a closed banner comes back only for a new one.
    public class UiFault { public string what; public bool goesOn, reported; public int tick; public float at; }
    // "Back to the last dusk" after an error the game cannot go on from: the bridge's RestoreLastDusk, answered like goto_night.
    public sealed class RestoreLastDusk : UiCommand { }
    // An advice the sim fired (18 Nov): content's id, line (with {side}) and icon; the attack's side; the tick it fired; where
    // Find sends the camera when there is a place.
    public class UiDoor { public Vector2 pos; public int side; public int building; }
    // One row of the first day's checklist: its id (content's words), whether it ticks (false: a note), done, the game's reason it
    // is not done yet ("too_far_from_road"), and what it still needs (the level up's price), null none.
    public class UiCheck { public string id; public bool ticks = true, done; public string why; public Dictionary<string, int> need; }
    public class UiAdvice { public string id, line, icon, side; public int tick; public bool hasAt, warning; public Vector2 at; }   // warning: a red plate (a rift woke)
    // The belt blocks (sim 627ca758): FlipGate opens or closes a gate from anywhere, SetFilter picks the item it turns aside (null none).
    public sealed class FlipGate : UiCommand { public int id; }
    public sealed class SetFilter : UiCommand { public int id; public string item; }
    public sealed class RepairWall : UiCommand { public int id; }   // mends it whole from the pile: the answer's cost is the price, missing what lacks
    public sealed class SetSpeed : UiCommand { public int speed; }
    public sealed class HeroMove : UiCommand { public Vector2 pos; }
    public sealed class HeroGather : UiCommand { public int nodeId; }
    public sealed class HeroLoad : UiCommand { public int storehouseId; public string item; }
    public sealed class HeroUnload : UiCommand { public int targetId; }   // a tower, the Hearthfire, a barracks, a storehouse
    public sealed class HeroToggleWeapon : UiCommand { }
    public sealed class HeroCallUnits : UiCommand { public float radius; }
    public sealed class HeroReleaseUnits : UiCommand { }
    // A box selection of units: these follow the hero (CallUnits), or walk to pos and stand there
    // (MoveUnits). New for the sim (8 Nov); until it knows them the answer is unknown_command.
    // Buy one technology of the ember tree with an ember; refusals no_ember, locked, already (sim, 8 Nov).
    public sealed class Research : UiCommand { public string id; }
    public sealed class CallUnits : UiCommand { public List<int> ids = new List<int>(); }
    public sealed class MoveUnits : UiCommand { public List<int> ids = new List<int>(); public Vector2 pos; }   // ids may hold the hero (UiHero.id, 10 Nov)
    // The hero back to the fire after a short countdown (sim RecallHero, 11 Nov; Shift+H or the hero panel).
    public sealed class RecallHero : UiCommand { }
    // Send units away for good (sim DismissUnit(Ids), 11 Nov): a second click confirms, no dialog.
    public sealed class DismissUnit : UiCommand { public List<int> ids = new List<int>(); }
    // Stop or restart a producing building by hand (sim SetPaused(BuildingId, Paused), 11 Nov).
    public sealed class SetPaused : UiCommand { public int id; public bool paused; }
    // Focus first (11 Nov): units (the hero's id included) and towers shoot this kind of enemy before the
    // others. rule is a FocusPlan word or an enemy kind; null clears. sim SetFocus(Ids, Rule), perId answers.
    public sealed class SetFocus : UiCommand { public List<int> ids = new List<int>(); public string rule; }
    // Units, the hero and towers (building ids) attack one enemy (10 Nov).
    public sealed class AttackTarget : UiCommand { public List<int> ids = new List<int>(); public int enemyId; }   // sim AttackTarget(Ids, EnemyId)
    // Walk to pos and fight anything met on the way (A then a click, 10 Nov).
    public sealed class AttackMove : UiCommand { public List<int> ids = new List<int>(); public Vector2 pos; }
    public sealed class GrowHearthfire : UiCommand { }
    public sealed class SkipTutorial : UiCommand { }
    public sealed class StartRealGame : UiCommand { }
    public sealed class RebuildAll : UiCommand { public List<int> ids = new List<int>(); }   // every ruin of a box selection at once (sim, 9 Nov); perId answers
    public sealed class SetGarrisonWanted : UiCommand { public int id; public string unit; public int count; }   // FTT-311: how many of one garrison kind a barracks keeps (sim SetGarrisonWanted)
    public sealed class Rebuild : UiCommand { public int id; }   // a ruin back to a working building, normal cost   // spend wood from the pile, the fire goes up one level

    // Admin commands (CONTRACT.md section 4): real sim commands, sent from the admin panel.
    public sealed class DebugSpawnEnemy : UiCommand { public string kind; public int riftIndex = -1; public int count = 1; }   // riftIndex -1: every open rift
    public sealed class DebugSpawnUnit : UiCommand { public string kind; public Vector2 pos; public int count = 1; }
    public sealed class DebugGive : UiCommand { public string item; public int count; }
    public sealed class DebugSetPhase : UiCommand { public string phase; }     // Day, Dusk, Night
    public sealed class DebugSetSeason : UiCommand { public string season; }   // Summer, Winter
    public sealed class DebugSkipNight : UiCommand { }
    public sealed class DebugFireImmortal : UiCommand { public bool on; }
    public sealed class DebugRevealAll : UiCommand { public bool on; }
    public sealed class DebugKillAllEnemies : UiCommand { }
    public sealed class DebugHeroGodMode : UiCommand { public bool on; }
    public sealed class DebugEndlessPile : UiCommand { public bool on; }   // sim EndlessPile (9 Nov): the pile never runs out, for recordings
    public sealed class DebugFillHoppers : UiCommand { }
    public sealed class DebugSetCoreLevel : UiCommand { public int level; }
    public sealed class DebugSetSpawnRate : UiCommand { public string kind; public float perMinute; }
    public sealed class DebugWaveMultiplier : UiCommand { public float multiplier; }
    public sealed class DebugBuildRadius : UiCommand { public float tiles; }   // 0 (off) to 200
    public sealed class DebugSetSpawnBatch : UiCommand { public int seconds; }   // 1 to 60
    public sealed class RetryNight : UiCommand { public string wave; }   // sim RetryNight(Wave): back to this night's dusk, the try count up one; wave null keeps the same wave, else one night row as a map's waves.nights holds it
    public sealed class NightTrials : UiCommand { public bool on; }   // sim NightTrials(On): dusk kept, a result at dawn and on defeat, a defeat waits for a retry
    public sealed class DebugSetNextNight : UiCommand { public string enemy; public int count; }   // the coming night only: that kind's count for the whole night over every open rift, 0 takes it out (16 Nov, same meaning as content's nights file; needs sim and the bridge)
    // One belt tile: 1 m from pos toward toSide (0 north, 1 east, 2 south, 3 west); joins an open
    // end at pos, and its far end links like any belt end (the sim's PlaceBeltPiece).
    // Upgrade a placed building to stone (double health); refusals no_stone, already_stone.
    public sealed class UpgradeBuilding : UiCommand { public int id; }
    // 26 Nov, rules 131: one belt tile's whole run (the tiles that hand on to each other) one step up the belt's ladder, paid per tile; id is any tile of the run.
    public sealed class UpgradeBeltRun : UiCommand { public int id; }
    public sealed class ResetTowerCounters : UiCommand { public int id; }
    public sealed class SetTowerAmmo : UiCommand { public int id; public string item; }   // the Range: the ammo a tower fires (it never runs dry there)   // one tower; 0 every tower and every lane (sim 80d85382)
    public class UiLane { public string id, kind; public Vector2 from, to; public float width; }
    // A tower's counts against one enemy kind (null kind: a shot whose target was gone): since built or reset, and the last 20 s.
    public class UiTowerCount { public int tower; public string kind; public float damage, damage20; public int kills, kills20, shots, shots20; }
    // left: the lane's monsters that got away (reached the end, or held at a wall a spawn period) since the start or a reset (sim 79f79c3a).
    public class UiLaneCount { public int lane; public string id; public float damage, damage20; public int kills, kills20, left; }   // 19 Nov, sim 0996268c: a tower one tier up, paid from the pile
    public sealed class PlaceBeltPiece : UiCommand { public Vector2 pos; public int toSide; public string kind; }   // kind as PlaceBelt
    // Edit mode: pick a placed building up and drop it elsewhere, turned (the sim's Move).
    public sealed class MoveBuilding : UiCommand { public int id; public Vector2 pos; public int rotation; }

    // A box of buildings and belts picked up together and dropped elsewhere (E on a group, agreed with sim 14 Nov). First
    // turns quarter turns clockwise inside the group's box (the Blueprint.Turned rule: tile (x, y) of a box w wide goes to
    // (y, w - 1 - x)), then the box's lower left tile moves by dx, dy tiles. All or nothing: the sim refuses the whole move
    // with its reason. Walls stay where they are.
    public sealed class MoveGroup : UiCommand
    {
        public readonly List<int> buildingIds = new List<int>(), beltIds = new List<int>();
        public int dx, dy, turns;
        public int boxX, boxY, boxW, boxH;   // the group's box in tiles before the move: lower left tile, width, height
    }

    // One place where a belt can join a building: its spot, which side (0 east, 90 north, 180
    // west, 270 south), whether items go in or out there, and whether a belt already uses it.
    public struct UiSocket { public Vector2 pos; public int angle; public bool input; public bool free; }

    // One piece of a planned wall (the sim's Check and Apply of PlaceWall): a stretch of wall or
    // a gate that will be laid ("ok"), a stretch that stops the whole line ("blocked", with the
    // reason), or a gap where the wall goes round a building ("skipped").
    public struct UiWallPiece { public Vector2 from, to; public bool gate; public string status; public string reason; public int buildingId; public int leg; }

    // One 1 m tile of belt, centred on pos (the sim's BeltTile). Sides: 0 north, 1 east, 2 south,
    // 3 west. Items come in at fromSide and leave at toSide; when those are not opposite it is a curve.
    public struct UiTile
    {
        public Vector2 pos;
        public int fromSide, toSide;
        public bool sideJoin;   // straight, with another belt joining from a side
        public bool openEnd;    // leads nowhere: a half tile with an end cap
        public bool isNew;      // in a Check answer: a tile this piece adds (the others change their look)
        public bool IsCorner => (fromSide + 2) % 4 != toSide;
    }

    // One link a fork or merge will make (the sim's PieceLink): what is at the other end ("belt",
    // "fork" or a building kind), whether this piece feeds it (outFlow) and on which side of this
    // piece (0 north, 1 east, 2 south, 3 west).
    public struct UiPieceLink { public int otherId; public string otherKind; public bool outFlow; public int side;
        // otherKind for a fork (21 Nov, check B1h): the bridge turns the rules' PieceLink.ForkKind into this word.
        public const string Fork = "fork"; }

    // The enemy holding the night: where he is, his health, seconds to his next boss and its kind (may be null).
    public class UiNightHolder { public int enemyId; public string kind; public Vector2 pos; public float hp, maxHp; public float nextSummonIn; public string nextSummonKind; }

    // A map the start menu's Tests row offers: its id (StartGame("map:" + id)), its name, one line about it.
    public class UiMenuMap { public string id, name, line; }

    // The enemy card (sim EnemyCard, 11 Nov). hp and damage are scaled for tonight. special is breath,
    // crush, charge, dive, fire_arrow, raise, summon, spawn, freeze, leap, shield or null; specialIn is
    // the live wait in seconds (0 ready, -1 on a kind card or nothing left to call). resists and weakTo
    // map a damage kind to its scale (0.5 takes half, 1.5 takes half again).
    public class UiEnemyCard
    {
        public int id;
        public string kind, name;
        public float hp, maxHp, damage, attacksPerSecond, speed, armor, attackRange;
        public bool flies, boss, onlyTowersHurt;
        public string special;
        public float specialEverySeconds, specialIn = -1f;
        public Dictionary<string, float> resists = new Dictionary<string, float>();
        public Dictionary<string, float> weakTo = new Dictionary<string, float>();
    }

    public struct UiPing { public Vector2 pos; public float age; public string kind;
        // What an attack ping says was hit, besides the belt word (21 Nov, check B1h: typed once here, the bridge sets them).
        public const string Unit = "unit", Wall = "wall", Building = "building"; }   // kind: an enemy kind for "Runners spotted", may be null

    public struct UiIdAnswer { public int id; public string reason; }   // reason null: done

    // One tile of a belt line as the game answers it: status "new" (laid fresh), "replace" (over a belt already there,
    // which it takes the place of), or a refusal code (forest, rock, cliff...) for a tile that blocks the line.
    public struct UiLineTile
    {
        public Vector2 pos; public string status;
        // "bridge" (over water) and "join" (the end tile, onto a belt or a building) lay fine too (sim, 13 Nov evening).
        public bool Blocked => BeltCheck.Refused(status);   // one rule with the gesture's: an "elevator" tile (rules 147) lays fine too
    }

    // The replay viewer (13 Nov, Yassine; agreed with world): one bot game in sim's index, and the state of the
    // one playing.
    public class UiReplayEntry
    {
        public string id, personality, map, reached, why;
        public bool playable = true;
        public string notPlayable;   // why it cannot replay exactly (made on another sim build): the list greys it out
    }

    public struct UiReplayMark { public int tick; public string kind, label; }   // kind: night, dusk, lowest_hearthfire, first_big_loss, end

    public class UiReplay
    {
        public int tick, ticks, speed = 1, night;
        public float tps = 20f, hearthHp, hearthMax;
        // followHero is read back every frame (dragging the camera turns it off); seeking: a jump is loading.
        public bool playing, followHero, seeking;
        public List<UiReplayMark> marks = new List<UiReplayMark>();
        public Dictionary<string, int> killsBy = new Dictionary<string, int>();   // empty until sim keeps it per source
    }

    public sealed class UiReplayCommand { public bool? play, followHero; public int? speed, seekTick; public float? jumpSeconds; }

    public struct UiResult
    {
        public bool ok;
        public string reason;   // short stable string from the sim, e.g. not_enough_wood, blocked
        public Dictionary<string, int> refund;   // for Remove: what went back to the pile, may be null
        public List<UiWallPiece> plan;            // for PlaceWall: the pieces along the line, may be null
        public Dictionary<string, int> cost;      // for PlaceWall: what the ok pieces cost, may be null
        // What the pile really gives (sim's Result.Pays, 8 Nov): the stone taken and the blocks standing in. Null until the game says.
        public Dictionary<string, int> pays;
        // For PlaceBuilding, MoveBuilding and Rebuild (rules c67de2c5): the footprint stands on a ramp, and the extra a ramp adds to
        // the price (World.SlopeExtra, stone only), item to count; the bridge fills both. pays and missing already include it.
        public bool onSlope;
        public Dictionary<string, int> slopeExtra;
        public List<UiTile> tiles;                // for PlaceBeltPiece: the tiles it adds and the old ones whose look changes, may be null
        public List<UiPieceLink> links;           // for a fork or merge: the links the placement will make, may be null
        public int? inReach;                      // for a lumber camp or mine: trees or rocks of its kind inside its circle (the sim's count)
        public int? inReachNeeded; public Vector2? worksAt; public string worksItem;   // how many it needs so they grow back (sim, 12 Nov); FTT-509: the node it will work and its item (Result.WorksAt, WorksItem); null: not sent
        public List<Vector2> points;              // for PlaceBelt and PlaceBeltPiece: the belt as it will be laid, first to last the way items flow; kept on a refusal since sim d264560
        public bool reversed;                     // the same: true when the drag was turned round to follow the flow
        public bool endsBesideBelt;               // for PlaceBelt: it ends against a belt's side, items wait there for a merge
        public bool cutAtCircle;                  // for PlaceBelt: it ran past the build circle, points is only the stretch inside
        public List<Vector2> bridges;             // for PlaceBelt and PlaceBeltPiece: the tile centres that become bridges, in line order, may be null
        public string warning;                    // a yes with a caution (sim, 9 Nov), e.g. belt_item_not_taken_stone: shown amber, still allowed
        public List<UiIdAnswer> perId;            // for RebuildAll, CallUnits, MoveUnits: one answer per id (sim's Result.PerUnit, reason null when it went), may be null
        public Dictionary<string, int> bridgeCost; // the same: what those bridge tiles cost, item to count, may be null
        // FTT-385 (rules 147), the sim's Result.Elevators and ElevatorCost: the elevators the dragged belt lays, and what they cost all together.
        public int elevators;
        public bool elevatorUp;                    // the (first) elevator climbs: the drag starts at the foot
        public Dictionary<string, int> elevatorCost;
        public int elevatorLevel, elevatorMaxRise; // the row's level and maxRiseTiles, for the refusal's words (0: not sent)
        public Vector2? crossAt;                  // refused "no_cross": the tile that cannot be crossed, for a red mark
        public Dictionary<string, int> missing;   // for GrowHearthfire, RepairWall and PlaceBuilding (sim d264560): item to how many short, may be null
        public Vector2? refusedAt;                // a refusal's tile (sim d264560): the tree, cliff or building a belt or building met, for a red mark
        public string lockedItem;                 // refused locked_<level> (sim d264560): the ore's item, e.g. "coal"
        public bool spliced;                      // for PlaceBuilding (sim d264560): it goes onto a belt (a junction, or a building replacing belt tiles)
        public int? rotation;                     // for a merge: the rotation it will take on a belt, null or -1 off a belt
        public bool turned;                       // for a merge: the rotation asked for could not fit
        public int upgraded;                      // for a wall line: weaker wall pieces it turns into this wall in place
        public int replaced;                    // for PlaceBuilding: belt pieces under the footprint it takes the place of (refund: what they give back)
        // For PlaceBelt (13 Nov, Yassine's all red drag): the game's answer per tile, in line order, so only truly blocked tiles
        // show red. Null until sim and world send it; the ghost then colours the whole line by ok as before. A stake trap row too (sim rules 37, 18 Nov).
        public List<UiLineTile> lineTiles;
        public static UiResult Ok => new UiResult { ok = true };
        public static UiResult No(string reason) => new UiResult { ok = false, reason = reason };
    }

    // The one door between the UI and the game. The bridge implements it over the real sim,
    // the fake provider in UI/Test implements it with example data.
    // One performance sample (14 Nov, Yassine's performance numbers; shape from world, filled every 5 s from PerfLog's latest
    // sample in the bridge's Refresh). All 0 or null until the first sample. slowest: "belts 3.1 ms".
    // One input or output of a building (sim's BeltPort): the belt tile just outside it, its side (0 north, 1 east, 2 south,
    // 3 west), and whether a belt already feeds it.
    public struct UiPort { public Vector2 tile; public int side; public bool taken; }

    // Which half of a storehouse a ground point is on (FTT-169): In is the left half (red arrow, put in), Out the right (blue arrow, take out).
    // None when the building paints no halves or the game cannot tell.
    public enum UiStoreHalf { None, In, Out }

    public sealed class UiPerf
    {
        public float frameMs, frameP95Ms, frameWorstMs, fps, simStepMs, simWorstMs, behindTicks, monoHeapMb, rssMb, cpuPercent;
        public int beltItems, enemies, instances;
        public string slowest;
        public bool Sent => simStepMs > 0f || rssMb > 0f || instances > 0;
    }

    public interface IUiGame
    {
        UiState State { get; }
        // Would this command work right now? Answers at once from the last state, changes nothing.
        // A reason of "unchecked" means the sim cannot tell cheaply: the ghost stays neutral.
        // Colours the ghost green or red. Return false when no answer is possible right now:
        // the ghost then stays neutral and the real answer comes with Send.
        bool TryCheck(UiCommand command, out UiResult result);
        // Do it. The sim decides. The answer arrives a little later on the main thread
        // (the sim ticks on its own thread), so the UI never waits for it.
        void Send(UiCommand command, System.Action<UiResult> done);
        // Play again: a new run on the same map with a new seed. done runs on the main thread
        // once the new state is ready; the UI shows "Restarting" until then.
        // The default body only says it is missing, so a game that has not wired it yet still
        // compiles; the button then stays on "Restarting...".
        void Restart(System.Action done) => UnityEngine.Debug.LogWarning("Restart is not wired in this IUiGame yet");
        // Music and everything else, on or off, remembered between runs by the game.
        bool IsMusicOn => true;
        bool IsSoundsOn => true;
        void SetMusicOn(bool on) { }
        void SetSoundsOn(bool on) { }
        // The pause menu's two sliders, 0 (silent) to 1 (full), remembered between runs by the game.
        // Effects is every sound that is not music. The defaults follow the on and off switches.
        float MusicVolume => IsMusicOn ? 1f : 0f;
        float EffectsVolume => IsSoundsOn ? 1f : 0f;
        void SetMusicVolume(float v) { }
        void SetEffectsVolume(float v) { }
        // A box drag with nothing in hand (shift-world's pick): the ids of the buildings (ruins too),
        // wall pieces and units whose middle is inside the screen rectangle, pixels from the bottom
        // left. False when the game cannot tell; the UI then projects the middles through its camera.
        // The building card's numbers for one building (sim's BuildingStats and TowerStats), asked
        // again every half second. False while the game cannot answer: the card hides those lines.
        bool TryBuildingStats(int buildingId, UiBuildingStats into) => false;
        // The enemy card (11 Nov): one live enemy (false once it is gone), or a kind not on the map.
        bool TryEnemyCard(int enemyId, UiEnemyCard into) => false;
        bool TryEnemyKindCard(string kind, UiEnemyCard into) => false;
        // The half of a storehouse a ground point is on (FTT-169, from the world's StoreHalfAt). None until the bridge answers.
        UiStoreHalf StoreHalfAt(int buildingId, Vector2 ground) => UiStoreHalf.None;
        // Picking on the drawn bodies (world, 11 Nov): the seen enemy whose body is under or near the screen point
        // (pixels, origin bottom left), and whether the point is on the hero. False when the game cannot tell: the
        // UI then falls back to the ground spot under the mouse.
        bool TryPickEnemy(Vector2 screen, out int id, float slackPx = 16f) { id = 0; return false; }
        bool IsOverHero(Vector2 screen, float slackPx = 16f) => false;
        // The voice's alert state (world, 11 Nov): on from the moment "under attack" (or "they march") is said
        // until the attack is over. The "Under attack" chip follows it, so it never pops again mid attack.
        bool AttackAlertOn => false;
        bool MarchAlertOn => false;
        // Every alert that is on now, from world's alert states (audit, 12 Nov): its kind ("attack", "march",
        // or any later one) and where it is. Null when the game does not list them: the UI then reads the two
        // flags above.
        IReadOnlyList<(string kind, Vector2 at)> ActiveAlerts => null;
        // The boss coming (19 Nov, Yassine: "an alert of which boss, and tell the player to be ready"): its enemy kind from the dusk
        // before its night until it is dead or the night ends, else null. ActiveAlerts lists "boss_coming" from dusk, then
        // "boss_here" at the boss once it appears (world, from sim).
        string BossComing => null;
        // The monsters' road (19 Nov, the guided opening's tower step): the centre of every cell enemies walk to the fire, for the
        // "coverRoad" helper that lights the cells a tower being placed would reach. Null: not known, nothing lit.
        IReadOnlyList<Vector2> RoadCells => null;
        // The first day's checklist in the plain game (19 Nov, design): from the start until the first dusk the opening's rows
        // ("camps", "towers", "link", the note "tonight"), after night 1 the one row "level_up"; null when none. Words come from
        // content's words.json "checklist" by id; the game ticks each with the guided steps' own checks.
        IReadOnlyList<UiCheck> DayChecklist => null;
        // Why the map asked for could not load (19 Nov, world 08377221: the game stays on the menu, never a quiet other map), null
        // when it loaded; cleared when the next game starts.
        string MapLoadProblem => null;
        // The moon of this night (19 Nov, design: a moon tile in the strip instead of world's moon disc): 0 none, 2 full moon, 3 blood
        // moon, from sim's FullMoonRose at dusk until the day comes.
        int MoonTonight => 0;
        // The camera's pose in words for the F12 log (19 Nov, world: design takes pictures from his exact spots): the rig's focus x
        // and z, yaw, pitch and distance, as the world reads them; null when it cannot say.
        string CameraPose => null;
        // The world being built in slices (19 Nov, world 1ae..): true from its first frame until the built world has drawn once, the
        // stage in plain words ("terrain cells"), and 0 to 1 (below 0 unknown). The loading picture stays up all that time.
        bool WorldLoading => false;
        string WorldLoadingStage => null;
        float WorldLoadingFraction => -1f;
        // The Range: the camera over lane i (world, 19 Nov).
        void FocusLane(int i) { }
        bool TryPickInRect(Rect screen, List<int> buildingIds, List<int> wallIds, List<int> unitIds) { buildingIds.Clear(); wallIds.Clear(); unitIds.Clear(); return false; }
        // A new game from the start menu: mode is Endless, Play (mountain
        // hold), or "map:" plus a test map's id.
        void StartGame(string mode, System.Action done) { UnityEngine.Debug.LogWarning("StartGame is not wired in this IUiGame yet"); done?.Invoke(); }
        // The start menu shown first (11 Nov). MenuFirst is true from boot until a pick has loaded;
        // the UI opens the menu over a dark screen then. One save slot: HasSave, its words ("Night 3,
        // Mountain hold"), ContinueSave resumes it. SaveAndLeave is the in-game "Back to menu".
        // LoadProgress is 0 to 1 while a map or save loads, -1 when idle. TestMaps fill the Tests row.
        // While a lumber camp or mine is held (12 Nov): the world blinks the trees or rocks it would reach, every
        // frame it is called; it goes stale by itself a frame after the calls stop.
        void HoldWorkReach(Vector2 ghostPos, float radius, bool trees) { }
        // The sim's own answers for what the screen used to work out (12 Nov sweep, sim d264560). Bill: can the pile
        // pay one of this kind now (short: null, or not_enough_<item>), what it would take (raw and refined), what it
        // lacks. GhostRange: a tower kind's range with bought research, -1 when the game cannot say.
        bool TryBill(string kind, out string shortReason, Dictionary<string, int> pays, Dictionary<string, int> missing) { shortReason = null; return false; }
        float GhostRange(string kind) => -1f;
        // The replay viewer (13 Nov): the index, start one (paused at tick 0, no commands while on), its state each
        // frame, the transport, and back to the list.
        List<UiReplayEntry> Replays => new List<UiReplayEntry>();
        void StartReplay(string id, System.Action done) { done?.Invoke(); }
        bool ReplayOn => false;
        UiReplay Replay => null;
        void ReplayControl(UiReplayCommand c) { }
        void LeaveReplay(System.Action done) { done?.Invoke(); }

        // A click the screen blocked before sending anything (13 Nov, the refused side file): the tool tried
        // ("PlaceBuilding", "PlaceBelt", "PlaceWall"), the kind in hand, the spot, the reason code and the exact
        // words shown. One call per click, never per frame. World's UiGameBridge writes it beside the run log.
        void NoteBlocked(string tried, string kind, Vector2? at, string reason, string words = null) { }

        // While a save loads or replays (13 Nov, Yassine: no way out of a 7 night replay; world's bridge names): the tick
        // reached and the tick to reach (target 0: not known), the way ("state" or "replay"), why it replays (the game's
        // own words, shown through LoadPlan.Why), CancelLoad (the save file stays as it was) and LoadCancelled once it
        // has stopped; ResumeMismatch, the sentence when a replay ended differently from the save (null: it matched).
        int LoadTickReached => 0;
        int LoadTickTarget => 0;
        string LoadWay => null;
        string LoadWhyReplay => null;
        void CancelLoad() { }
        bool LoadCancelled => true;
        string ResumeMismatch => null;

        // Which build this is (13 Nov, Yassine played an old build without knowing): the build's local time ("2026-11-13T23:09"),
        // its kind ("quick" or "full") and the sim commit, the same values world stamps in run logs. Null: "Build unknown".
        string BuildTime => null;
        string BuildKind => null;
        string SimCommit => null;
        bool LiveNumbers => false;   // the game runs on the online numbers file (bridge, FTT-355), not the ones built in
        string ContentCommit => null;   // world, 13 Nov: the content commit, shown beside the sim's
        // The leaderboard's store (21 Nov, docs/why/RunBoard.md): the game's file today, a hosted one later. Null: no board.
        IRunBoard RunBoard => null;
        // False for a run that never goes on the board (a test map from the Tests row).
        bool RunCounts => true;
        bool MenuFirst => false;
        bool HasSave => false;
        string SaveSummary => null;
        // A save this build cannot load (19 Nov, design: content or rules changed): the one plain line the menu shows under a greyed
        // Continue ("Saved game, night 10: made by an older version, cannot be continued in this one"); null when it loads.
        // World answers it at menu time, before any press, so pressing never deletes a save.
        string SaveCannotLoad => null;
        void ContinueSave(System.Action done) { UnityEngine.Debug.LogWarning("ContinueSave is not wired in this IUiGame yet"); done?.Invoke(); }
        void SaveAndLeave(System.Action done) { done?.Invoke(); }
        float LoadProgress => -1f;
        List<UiMenuMap> TestMaps => new List<UiMenuMap>();
        // Belt auto-connect: the shortest straight-line belt from a free output of one building to a
        // free input of the other (sim.RouteBelt). False with a reason: no_output, no_input, no_route,
        // or unchecked when the game cannot answer.
        bool TryRouteBelt(int fromId, int toId, List<Vector2> into, out string reason) { into.Clear(); reason = "unchecked"; return false; }
        // After a no_output answer (sim 9bf7d39 BeltRoute.OutputAt): where the maker's taken output belt starts, so the
        // screen can point at the place for a junction. False when the game cannot say.
        bool TryRouteOutputAt(int fromId, int toId, out Vector2 at) { at = default; return false; }
        // The same answer when it names a junction already standing with a free side toward the target (sim 26c9b3c
        // BeltRoute.FromJunction, OutputTo the junction): the player draws from that junction, nothing to place.
        bool TryRouteFromJunction(int fromId, int toId) => false;
        // The sockets of a placed building (sim.Sockets). False when the game cannot answer.
        bool TrySockets(int buildingId, List<UiSocket> into) { into.Clear(); return false; }
        // The belts connected to a placed building (sim.BuildingLinks): outFlow true for a belt taking
        // items away (blue), false for one bringing them in (red). False when the game cannot answer.
        bool TryLinks(int buildingId, List<UiPieceLink> into) { into.Clear(); return false; }
        // Frames a second the game draws at, 30 or 60 (admin row "Frame cap"); a phone runs cooler at 30.
        void SetFrameCap(int fps) { }
        int FrameCap => 60;
        // The game's belt road between two points (sim RouteBeltPoints): fewest bends, ends snapped
        // onto a socket or fork within 1 m. false with "unchecked" while the game is still working.
        bool TryRoutePoints(Vector2 from, Vector2 to, List<Vector2> into, out string reason) { into.Clear(); reason = "unchecked"; return false; }
        // The same road, and whether the game turned it round to run from giver to taker (into is in flow order).
        bool TryRoutePoints(Vector2 from, Vector2 to, List<Vector2> into, out string reason, out bool reversed) { reversed = false; return TryRoutePoints(from, to, into, out reason); }
        // A drag that starts ON a building (13 Nov, Yassine): the best belt out of that building's free output to the tile
        // the drag ends on, joining a belt that stands there (sim's building to tile route; world maps it). into is in flow
        // order, first point on the building. "not_mapped" (this default): the screen falls back to the point to point road.
        bool TryRouteOut(int fromId, Vector2 to, List<Vector2> into, out string reason) { into.Clear(); reason = "not_mapped"; return false; }
        // The far end (13 Nov, Yassine: "true for output"): a drag that ends ON a building, the best belt from the tile it
        // started on (or a belt there) into that building's free input. "not_mapped": the point to point road as before.
        // Both ends on buildings use TryRouteBelt.
        bool TryRouteIn(Vector2 from, int toId, List<Vector2> into, out string reason) { into.Clear(); reason = "not_mapped"; return false; }
        // A building's inputs or outputs (14 Nov, case 5, sim's Inputs and Outputs): the belt tile just outside each, its side,
        // and whether it is already fed. The index in the list is the port number. False: not mapped yet.
        bool TryPorts(int buildingId, bool inputs, List<UiPort> into) { into.Clear(); return false; }
        // The same routes into or out of a named port (-1: any free one, as the calls above).
        bool TryRouteInPort(Vector2 from, int toId, int port, List<Vector2> into, out string reason) => TryRouteIn(from, toId, into, out reason);
        bool TryRouteOutPort(int fromId, Vector2 to, int port, List<Vector2> into, out string reason) => TryRouteOut(fromId, to, into, out reason);
        bool TryRouteBeltPorts(int fromId, int toId, int outPort, int inPort, List<Vector2> into, out string reason) => TryRouteBelt(fromId, toId, into, out reason);

        // A new run on another map (an id from the catalog's maps list). Defaults to a plain restart.
        void RestartOnMap(string mapId, System.Action done) => Restart(done);
        // A new run on a map at a chosen build ring (0 to 3), so every stage of the game can be played.
        void RestartOnMapAtRing(string mapId, int ring, System.Action done) => RestartOnMap(mapId, done);
    }

    // The encyclopedia's moving picture (18 Nov): world sets these at start (WorldGame.Portrait and EndPortrait). Of(kind) gives a
    // turning picture of an enemy or building by its content name, one at a time; End() clears it. Null until world sets them.
    public static class UiPortrait
    {
        public static System.Func<string, Texture> Of;
        public static System.Action End;
    }
}
