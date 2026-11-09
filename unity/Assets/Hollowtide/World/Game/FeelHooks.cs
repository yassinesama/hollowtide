using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Hooks for the "feel" layer (shift-feel, World/Feel/): one C# event per thing that happens in
    // the world, with ids and world positions, plus lookups for the transform of the hero, a building
    // or a node and for the look of any item. Subscribe from your own MonoBehaviour; nothing here
    // needs changing to add a new effect. Raised once per frame on the main thread by WorldGame,
    // after the snapshot for the frame is taken. Positions are world space (Unity metres, y up).
    // The full list with examples: World/Game/FeelHooks.md.
    public static class FeelHooks
    {
        // A new world is ready: the first run and every later one (Play again, a map switch), after the
        // old world is gone and the lookups below answer for the new one. Node and building ids may repeat.
        public static event Action RunStarted;
        internal static void RaiseRunStarted() => RunStarted?.Invoke();

        // A building went down. (id, kind, where)
        public static event Action<int, string, Vector3> BuildingPlaced;
        // An item came in by belt to a building. (building id, item, building position)
        public static event Action<int, string, Vector3> BeltItemArrived;
        // A building made an item (a drill, a refiner, a fletcher). (building id, item, building position)
        public static event Action<int, string, Vector3> BuildingProduced;
        // One item went onto the hero's back. (item, source id: node or building, from, to = the hero)
        public static event Action<string, int, Vector3, Vector3> HeroLoaded;
        // One item gathered by hand from a node, a swing's worth. (node id, item, node position)
        public static event Action<int, string, Vector3> HeroGatherTick;
        // One item left the hero's back. (item, target id, from = the hero, to = the target)
        public static event Action<string, int, Vector3, Vector3> HeroUnloaded;
        // A column on his back just reached its limit. (item)
        public static event Action<string> HeroStackFull;
        // The Hearthfire pile grew or shrank. (item, count, from, to): added flies from the hero or
        // the building that brought it to the fire; spent flies from the fire to what was built.
        public static event Action<string, int, Vector3, Vector3> PileAdded;
        public static event Action<string, int, Vector3, Vector3> PileSpent;
        // A node ran out. (node id, item, node position, who emptied it: a drill's id or the hero's)
        public static event Action<int, string, Vector3, int> NodeDry;
        // A hit that did no damage (immune or armoured): the tink, the husk's block. (target id,
        // projectile kind, where)
        public static event Action<int, string, Vector3> Bounced;
        // A shot came down, hit or miss. (shooter id, projectile kind, where, splash radius, effect seconds)
        public static event Action<int, string, Vector3, float, float> ProjectileLanded;
        // An enemy appeared out of another (the rift mother's runners). (new id, kind, where, parent id)
        public static event Action<int, string, Vector3, int> EnemySpawned;
        // A new enemy stands at a rift's portal, so it is about to walk out of it. Comes from the
        // snapshot, within a frame of the sim making it. (slot in the snapshot's enemies, kind, where, the
        // portal)
        public static event Action<int, string, Vector3, PortalPlane> EnemyAtPortal;
        // A tower shot. (tower id, projectile kind, items left in its hoppers, target id, target position)
        public static event Action<int, string, int, int, Vector3> TowerFired;
        // A building's reason to be idle changed. (building id, before, after): "", node_empty,
        // waiting_for_input, output_full, frozen ("" means working).
        public static event Action<int, string, string> BuildingStallChanged;

        // The bosses (8 Nov rules: each boss breaks a basic base its own way).
        // The bone dragon breathes fire: (enemy id, the mouth, facing in the sim's degrees: 0 east,
        // counter-clockwise seen from above, the cone's half angle in degrees, its length in metres).
        public static event Action<int, Vector3, float, float, float> FireBreath;
        // The rift ox starts a charge: (enemy id, from, to, seconds the run takes).
        public static event Action<int, Vector3, Vector3, float> ChargeStarted;
        // The charge lands: (enemy id, where, true when the wall piece broke outright).
        public static event Action<int, Vector3, bool> ChargeHit;
        // The skull colossus crushes the ground: (enemy id, its centre, reach in metres, where each unit it killed stood).
        public static event Action<int, Vector3, float, Vector3[]> GroundCrushed;
        // A boss of size 4 or more trod a tree down: (the tree's node id, where it stood, on the ground).
        // Raised in the sim's order, so before that tree's NodeRemoved; its look may already be gone.
        public static event Action<int, Vector3> TreeTrampled;
        // The second wave (sim f482eba). A swing or dive winds up: (enemy id, kind, its target's position, seconds
        // until the hit lands). The kite's dive, the eel's bite, the drowned's grab, the husk's mace.
        public static event Action<int, string, Vector3, float> AttackWindup;
        // A ranged enemy shot a building over the walls: (enemy id, kind, the building's id, from: the enemy at
        // bow height, to: the building, damage). The bone archer's loose.
        public static event Action<int, string, int, Vector3, Vector3, float> EnemyShot;
        // An enemy took an item: (enemy id, item, the belt piece or building it came from, where). The kite's grab.
        public static event Action<int, string, int, Vector3> ItemLost;
        // A swimmer came up out of the water onto land: (enemy id, kind, where).
        public static event Action<int, string, Vector3> Surfaced;
        // A sound row played (SoundPlayer: an event, a UI sound, a step): (its row name in sounds.json, where in the
        // world, null for one heard everywhere). Raised in muted hidden runs too, before the sound switch is read.
        public static event Action<string, Vector3?> SoundPlayed;
        internal static void Sounded(string row, Vector3? at) => SoundPlayed?.Invoke(row, at);
        // A building or wall piece died: (id, kind, where, true when it burnt down).
        public static event Action<int, string, Vector3, bool> Destroyed;
        // The bone hound leaps a wall: (enemy id, kind, from, where it lands, seconds in the air).
        public static event Action<int, string, Vector3, Vector3, float> EnemyLeapt;
        // Shake the camera (0 to 0.6, the most it takes).
        public static void Shake(float amount) => shake?.Invoke(amount);
        // A tower's shot leaving its muzzle, in the frame the drawn shot leaves (the firing loop releases on
        // the sim's shot): (tower kind, the muzzle in the world, the way it flies, a unit vector).
        public static event Action<string, Vector3, Vector3> TowerShot;
        internal static void Shot(string kind, Vector3 muzzle, Vector3 direction) => TowerShot?.Invoke(kind, muzzle, direction);
        internal static Action<float> shake;

        // Lookups. Null when the thing is not on the map.
        public static Transform Hero => hero?.Invoke();
        public static Transform Building(int id) => building?.Invoke(id);
        // Half a building's width in metres, its footprint is its centre plus and minus this (a 4 by 4
        // storehouse is 2, a 3 by 3 refiner 1.5, a tower 1). 0 when it is not on the map.
        public static float BuildingHalf(int id) => buildingHalf.TryGetValue(id, out var h) ? h : 0f;

        // A maker's way through: flat unit vectors from its centre toward the middle of its in side and of its
        // out side, from Content.Sockets with the building's rotation (side 0 north +z, 1 east +x, 2 south -z,
        // 3 west -x). False when the kind has not exactly one in side and one out side, or the building is unknown.
        public static bool MakerAxis(int building, out Vector3 inSide, out Vector3 outSide)
        {
            inSide = outSide = Vector3.zero;
            if (!buildingTurn.TryGetValue(building, out var turn) || makerSides == null) return false;
            if (!sidesCache.TryGetValue(turn, out var sides)) sidesCache[turn] = sides = makerSides(turn.kind, turn.rotation);
            if (!sides.HasValue) return false;
            inSide = SideWay(sides.Value.inSide); outSide = SideWay(sides.Value.outSide);
            return true;
        }
        static Vector3 SideWay(int side) => side == 0 ? Vector3.forward : side == 1 ? Vector3.right : side == 2 ? Vector3.back : Vector3.left;

        // The snapshot's belt speed scale (1 normal; lower on a frozen or slowed belt day).
        public static float BeltSpeedScale { get; private set; } = 1f;
        public static Transform Node(int simNodeId) => node?.Invoke(simNodeId);
        // The item's look on belts and on the hero: mesh, material, scale, lift above the belt.
        public static BeltRenderer.ItemLook? Item(string name)
        {
            if (itemNames == null || itemLooks == null) return null;
            for (int i = 0; i < itemNames.Count && i < itemLooks.Count; i++) if (itemNames[i] == name) return itemLooks[i];
            return null;
        }

        // How much of a node is left, 0 to 1, and its kind ("woods", "stone", an ore). 0 and null when
        // the node is not on the map.
        public static float NodeLeft(int simNodeId) => nodeLeft != null ? nodeLeft(simNodeId) : 0f;
        public static string NodeKind(int simNodeId) => nodeKind?.Invoke(simNodeId);

        // The marks layer (chips, dust and the like), for effects that land on the ground.
        public static GroundMarks Marks { get; internal set; }
        // Is this world spot (x, z) in sight now? The same test the world draws enemies by.
        public static bool InSight(float x, float z) => inSight != null && inSight(x, z);

        // One line per extractor and refiner, rebuilt every frame before the events: read it from Update.
        public struct Worksite
        {
            public int BuildingId;
            public string Kind;      // the building kind, "lumber_camp", "forge"...
            public int Node;         // the sim id of the node it works now, 0 for none (refiners)
            public float Progress;   // 0 to 1 toward its next item
            public string Stall;     // "" working, or node_empty, waiting_for_input, output_full, frozen
            public bool Wrecked;
            public bool Rising;      // a frame still going up: no work yet. A thing coming down keeps working, so this stays false for it
        }
        public static IReadOnlyList<Worksite> Worksites => worksites;

        // One line per thing on fire (wall piece, building, belt tile), rebuilt every frame before the
        // events: read it from Update. Thing: 0 wall piece, 1 building, 2 belt tile.
        public struct Burn
        {
            public int Id;
            public int Thing;
            public Vector3 Pos;
            public float HalfWidth, SecondsLeft;
        }
        public static IReadOnlyList<Burn> Burning => burning;
        static readonly List<Burn> burning = new List<Burn>();

        // One line per tower and storehouse, rebuilt every frame before the events: read it from Update
        // and do not keep the lines, they are reused. Ammo is filled for towers and empty for storehouses.
        public struct AmmoLine { public string Item; public int Shots, MaxShots; }
        public sealed class Store
        {
            public int BuildingId;
            public string Kind;
            public bool Wrecked;
            public readonly List<AmmoLine> Ammo = new List<AmmoLine>();
        }
        public static IReadOnlyList<Store> Stores => stores;
        // A tower's roof, in metres above its root. 0 for anything else.
        public static float TowerRoof(int buildingId) => towerRoof != null ? towerRoof(buildingId) : 0f;
        // Everything in the Hearthfire pile, added up.
        public static int PileTotal { get; private set; }
        // How many of one item the pile holds ("arrow", "stone_arrow"...), 0 for an unknown name.
        public static int PileOf(string item) => item != null && pileByName.TryGetValue(item, out var n) ? n : 0;
        static readonly Dictionary<string, int> pileByName = new Dictionary<string, int>();
        // The game's speed now: 0 paused, else 1, 2 or 3.
        public static int GameSpeed { get; private set; } = 1;

        // Node ids the feel layer draws itself: the world skips its own tree or boulder for these.
        // Emptied when a new run starts, since ids change.
        public static readonly HashSet<int> NodesDrawnByFeel = new HashSet<int>();
        // Building kind to a function that makes its look, tried before the world's own. Bar icons do
        // not read this. Lasts across runs: fill it once.
        public static readonly Dictionary<string, Func<Transform, GameObject>> BuildingLooks = BuildingRenderer.LooksFirst;

        // Filled by WorldGame.
        internal static Func<int, float> nodeLeft;
        internal static Func<int, string> nodeKind;
        internal static Func<float, float, bool> inSight;
        internal static HashSet<string> worksiteKinds, storeKinds;
        internal static Func<int, float> towerRoof;
        internal static Func<Transform> hero;
        internal static Func<int, Transform> building;
        internal static Func<int, Transform> node;
        internal static IReadOnlyList<string> itemNames;
        internal static IReadOnlyList<BeltRenderer.ItemLook> itemLooks;

        static readonly Dictionary<int, byte> stallBefore = new Dictionary<int, byte>();
        static readonly Dictionary<int, Vector3> buildingAt = new Dictionary<int, Vector3>();
        static readonly Dictionary<int, float> buildingHalf = new Dictionary<int, float>();
        static readonly Dictionary<int, (string kind, int rotation)> buildingTurn = new Dictionary<int, (string, int)>();
        static readonly Dictionary<(string kind, int rotation), (int inSide, int outSide)?> sidesCache = new Dictionary<(string, int), (int, int)?>();
        internal static Func<string, int, (int inSide, int outSide)?> makerSides;

        // The second wave's creatures (CreatureLook), live and dying, for this frame. Each row: Id (the enemy
        // id the sim's events carry), Name (kind), Anchor (on the ground or the water's surface, turned to its
        // facing: move only the parts inside it), State (the snapshot's byte, CreatureLook.Dying for 2 s after
        // death, then the row and anchor go), Effects (frozen, stunned bits), InWater. Filled before LateUpdate.
        internal static CreatureLook creatures;
        static readonly List<CreatureLook.Creature> noCreatures = new List<CreatureLook.Creature>();
        public static IReadOnlyList<CreatureLook.Creature> Creatures => creatures != null ? creatures.All : noCreatures;
        // One creature's anchor by enemy id, or null.
        public static Transform Creature(int id) => creatures != null ? creatures.Anchor(id) : null;
        // Seconds between shots of a tower kind fed with this item (an index in item names; -1 for its first
        // feed), from content's shotsPerSecond, so a draw runs in step with the sim's shots. 0 when unknown.
        internal static Func<string, int, float> secondsPerShot;
        public static float SecondsPerShot(string towerKind, int item = -1) => secondsPerShot != null ? secondsPerShot(towerKind, item) : 0f;
        static readonly Dictionary<int, int> towerAmmo = new Dictionary<int, int>();
        static readonly Dictionary<int, float> towerReload = new Dictionary<int, float>();
        static readonly Dictionary<int, int> towerTarget = new Dictionary<int, int>();
        // A tower's reload this frame, 0 just shot to 1 ready (1 for anything else or unknown).
        public static float Reload(int buildingId) => towerReload.TryGetValue(buildingId, out var r) ? r : 1f;
        // What a tower aims at now (an enemy id; 0 none), and where that is (false when nothing or not found).
        public static int TowerTarget(int buildingId) => towerTarget.TryGetValue(buildingId, out var t) ? t : 0;
        // A live unit's position on the ground and its facing, from the last snapshot; false when it is gone.
        public static bool UnitAt(int unitId, out Vector3 at, out float facing)
        {
            at = default; facing = 0f;
            if (lastSnap == null || !SimIds.IsUnit(unitId)) return false;
            var u = lastSnap.Units; int slot = SimIds.Slot(unitId);
            if (slot >= u.High || !u.Alive[slot]) return false;
            at = WorldKit.ToWorld(u.X[slot], u.Y[slot], 0f); facing = u.Facing[slot];
            return true;
        }

        public static bool TowerTargetAt(int buildingId, out Vector3 at)
        {
            at = default;
            int t = TowerTarget(buildingId);
            if (t == 0 || lastSnap == null) return false;
            at = TargetAt(lastSnap, t, default);
            return at != default;
        }
        // Every live shot this tick: who shot it (a tower's or an enemy's id, 0 unknown), its kind, where it is and
        // where it is headed, in the sim's tick (not drawn between ticks). The harpoon's line ends on its own harpoon.
        public struct LiveShot { public int SourceId; public string Kind; public Vector3 Pos, Target; }
        static readonly List<LiveShot> shots = new List<LiveShot>();
        public static IReadOnlyList<LiveShot> Shots => shots;
        static RenderSnapshot lastSnap;
        static string StallName(byte stall) => RenderSnapshot.StallName(stall) ?? "";
        static readonly List<Worksite> worksites = new List<Worksite>();
        static readonly List<Store> stores = new List<Store>();
        static readonly List<Store> storePool = new List<Store>();

        static readonly List<PortalPlane> portals = new List<PortalPlane>();
        static readonly int[] enemyAt = new int[8192];
        static bool enemiesKnown;
        public static IReadOnlyList<PortalPlane> Portals => portals;
        internal static void SetPortals(IEnumerable<PortalPlane> planes) { portals.Clear(); portals.AddRange(planes); }

        // Every enemy new since the last frame, near a portal. Nothing to do when nobody listens.
        static void NewEnemies(RenderSnapshot s, ISimSource sim)
        {
            if (EnemyAtPortal == null) return;
            var en = s.Enemies;
            int high = Math.Min(en.High, enemyAt.Length);
            for (int i = 0; i < enemyAt.Length; i++)
            {
                int now = i < high && en.Alive[i] ? en.Generation[i] + 1 : 0;
                if (now == enemyAt[i]) continue;
                enemyAt[i] = now;
                if (now == 0 || !enemiesKnown) continue;
                var at = WorldKit.ToWorld(en.X[i], en.Y[i]);
                foreach (var portal in portals)
                    if ((portal.Centre - at).sqrMagnitude <= portal.Width * portal.Width) { EnemyAtPortal(i, Name(sim.EnemyNames, en.Kind[i]), at, portal); break; }
            }
            enemiesKnown = true;
        }

        internal static void Reset() { enemiesKnown = false; Array.Clear(enemyAt, 0, enemyAt.Length); stallBefore.Clear(); buildingAt.Clear(); buildingHalf.Clear(); buildingTurn.Clear(); sidesCache.Clear(); towerAmmo.Clear(); worksites.Clear(); stores.Clear(); burning.Clear(); pileByName.Clear(); PileTotal = 0; NodesDrawnByFeel.Clear(); }

        // Called by WorldGame once per frame.
        internal static void Raise(RenderSnapshot s, IReadOnlyList<WorldEvent> events, ISimSource sim)
        {
            NewEnemies(s, sim);
            lastSnap = s;
            towerReload.Clear(); towerTarget.Clear();
            buildingAt.Clear();
            buildingHalf.Clear();
            buildingTurn.Clear();
            BeltSpeedScale = s.BeltSpeedScale;
            worksites.Clear();
            stores.Clear();
            int pile = 0;
            pileByName.Clear();
            for (int k = 0; k < s.Pile.Length; k++)
            {
                pile += s.Pile[k];
                string name = Name(sim.ItemNames, k);
                if (name != null) pileByName[name] = s.Pile[k];
            }
            PileTotal = pile;
            GameSpeed = s.Speed;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                buildingAt[s.BuildingId[i]] = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                buildingHalf[s.BuildingId[i]] = s.BuildingHalf[i];
                string kind = Name(sim.BuildingNames, s.BuildingKind[i]);
                if (kind != null) buildingTurn[s.BuildingId[i]] = (kind, s.BuildingRotation[i]);
                if (kind != null && worksiteKinds != null && worksiteKinds.Contains(kind))
                    worksites.Add(new Worksite { BuildingId = s.BuildingId[i], Kind = kind, Node = s.BuildingWorkNode[i], Progress = Mathf.Clamp01(s.BuildingProgress[i]), Stall = StallName(s.BuildingStall[i]), Wrecked = s.BuildingWrecked[i], Rising = s.BuildingRising[i] });
                if (kind != null && storeKinds != null && storeKinds.Contains(kind))
                {
                    if (stores.Count == storePool.Count) storePool.Add(new Store());
                    var store = storePool[stores.Count];
                    store.BuildingId = s.BuildingId[i]; store.Kind = kind; store.Wrecked = s.BuildingWrecked[i];
                    store.Ammo.Clear();
                    for (int k = 0; k < s.BuildingAmmoCount[i]; k++)
                    {
                        int line = i * RenderSnapshot.MaxAmmo + k;
                        store.Ammo.Add(new AmmoLine { Item = Name(sim.ItemNames, s.BuildingAmmoItem[line]), Shots = s.BuildingAmmoShots[line], MaxShots = s.BuildingAmmoMaxShots[line] });
                    }
                    stores.Add(store);
                }
                int hn = s.HopperN[i], left = 0;
                for (int h = 0; h < hn; h++) left += s.HopperCount[i * RenderSnapshot.MaxHoppers + h];
                towerAmmo[s.BuildingId[i]] = left;
                towerReload[s.BuildingId[i]] = s.BuildingReload[i];
                towerTarget[s.BuildingId[i]] = s.BuildingTarget[i];
            }
            shots.Clear();
            for (int i = 0; i < s.ProjectileCount; i++)
                shots.Add(new LiveShot { SourceId = s.ProjSource[i], Kind = Name(sim.ProjectileNames, s.ProjKind[i]), Pos = WorldKit.ToWorld(s.ProjX[i], s.ProjY[i]), Target = WorldKit.ToWorld(s.ProjTargetX[i], s.ProjTargetY[i]) });
            burning.Clear();
            for (int i = 0; i < s.BurnCount; i++)
                burning.Add(new Burn { Id = s.BurnId[i], Thing = s.BurnThing[i], Pos = WorldKit.ToWorld(s.BurnX[i], s.BurnY[i]), HalfWidth = s.BurnHalf[i], SecondsLeft = s.BurnLeft[i] });
            var heroAt = WorldKit.ToWorld(s.HeroX, s.HeroY, 1.4f);
            var fire = WorldKit.ToWorld(s.HearthX, s.HearthY, 1f);
            Vector3 lastPlacedAt = heroAt;

            foreach (var e in events)
            {
                var at = WorldKit.ToWorld(e.X, e.Y);
                switch (e.Type)
                {
                    case EventTypes.BuildingPlaced:
                        lastPlacedAt = buildingAt.TryGetValue(e.Id, out var bp) ? bp : at;
                        BuildingPlaced?.Invoke(e.Id, Name(sim.BuildingNames, e.Kind), lastPlacedAt);
                        break;
                    case EventTypes.ItemArrived:
                        BeltItemArrived?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), buildingAt.TryGetValue(e.Id, out var ba) ? ba : at);
                        break;
                    case EventTypes.ItemProduced:
                        BuildingProduced?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), buildingAt.TryGetValue(e.Id, out var bpr) ? bpr : at);
                        break;
                    case EventTypes.HeroLoaded:
                    {
                        string item = Name(sim.ItemNames, e.Kind);
                        Vector3 from = buildingAt.TryGetValue(e.Other, out var src) ? src : NodeAt(sim, e.Other, at);
                        HeroLoaded?.Invoke(item, e.Other, from, heroAt);
                        break;
                    }
                    case EventTypes.HeroGathered:
                        HeroGatherTick?.Invoke(e.Other, Name(sim.ItemNames, e.Kind), at);
                        break;
                    case EventTypes.HeroStackFull:
                        HeroStackFull?.Invoke(Name(sim.ItemNames, e.Kind));
                        break;
                    case EventTypes.NodeDry:
                        NodeDry?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), at, e.Other);
                        break;
                    case EventTypes.Bounced:
                        Bounced?.Invoke(e.Id, Name(sim.ProjectileNames, e.Kind), WorldKit.ToWorld(e.X, e.Y, 1f));
                        break;
                    case EventTypes.PileAdded:
                    {
                        // From where they came (the hero, a building, a ruin...) to the fire.
                        var from = e.Id == 0 ? fire + Vector3.up * 3f : WorldKit.ToWorld(e.X, e.Y, 1f);
                        PileAdded?.Invoke(Name(sim.ItemNames, e.Kind), e.Other, from, fire);
                        break;
                    }
                    case EventTypes.PileSpent:
                    {
                        // From the fire to where they went (the new building, belt or wall).
                        var to = e.Id == 0 ? heroAt : WorldKit.ToWorld(e.X, e.Y, 1f);
                        PileSpent?.Invoke(Name(sim.ItemNames, e.Kind), e.Other, fire, to);
                        break;
                    }
                    case EventTypes.HeroUnloaded:
                    {
                        string item = Name(sim.ItemNames, e.Kind);
                        Vector3 to = e.Other == s.HearthId ? fire : buildingAt.TryGetValue(e.Other, out var dst) ? dst : at;
                        HeroUnloaded?.Invoke(item, e.Other, heroAt, to);
                        break;
                    }
                    case EventTypes.ProjectileLanded:
                        ProjectileLanded?.Invoke(e.Id, Name(sim.ProjectileNames, e.Kind), at, e.Amount, e.Other / 1000f);
                        break;
                    case EventTypes.EnemySpawned:
                        EnemySpawned?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), at, e.Other);
                        break;
                    case EventTypes.FireBreath:
                        FireBreath?.Invoke(e.Id, WorldKit.ToWorld(e.X, e.Y, 1.5f), e.Kind, e.Other, e.Amount);
                        break;
                    case EventTypes.ChargeStarted:
                    {
                        int slot = SimIds.Slot(e.Id);
                        var from = slot < s.Enemies.High && s.Enemies.Alive[slot] ? WorldKit.ToWorld(s.Enemies.X[slot], s.Enemies.Y[slot]) : at;
                        ChargeStarted?.Invoke(e.Id, from, at, e.Amount);
                        break;
                    }
                    case EventTypes.ChargeHit:
                        ChargeHit?.Invoke(e.Id, at, e.Kind == 1);
                        break;
                    case EventTypes.TreeTrampled:
                        TreeTrampled?.Invoke(e.Id, at);
                        break;
                    case EventTypes.GroundCrushed:
                        if (GroundCrushed != null) GroundCrushed(e.Id, at, e.Amount, KilledWith(events, e));
                        break;
                    case EventTypes.BuildingDestroyed:
                        Destroyed?.Invoke(e.Id, Name(sim.BuildingNames, e.Kind), at, e.Other == 1);
                        break;
                    case EventTypes.WallDestroyed:
                        Destroyed?.Invoke(e.Id, Name(sim.WallNames, e.Kind), at, e.Other == 1);
                        break;
                    case EventTypes.EnemyLeapt:
                    {
                        int slot = SimIds.Slot(e.Id);
                        var from = slot < s.Enemies.High && s.Enemies.Alive[slot] ? WorldKit.ToWorld(s.Enemies.X[slot], s.Enemies.Y[slot]) : at;
                        EnemyLeapt?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), from, at, e.Amount);
                        break;
                    }
                    case EventTypes.AttackWindup:
                        AttackWindup?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), WorldKit.ToWorld(e.X, e.Y, 1f), e.Amount);
                        break;
                    case EventTypes.EnemyShot:
                        EnemyShot?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), e.Other, WorldKit.ToWorld(e.X, e.Y, 1.2f), buildingAt.TryGetValue(e.Other, out var shotAt) ? shotAt + Vector3.up * 1.5f : at, e.Amount);
                        break;
                    case EventTypes.ItemLost:
                        ItemLost?.Invoke(e.Other, Name(sim.ItemNames, e.Kind), e.Id, WorldKit.ToWorld(e.X, e.Y, 0.3f));
                        break;
                    case EventTypes.Surfaced:
                        Surfaced?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), at);
                        break;
                    case EventTypes.ShotFired:
                        TowerFired?.Invoke(e.Id, Name(sim.ProjectileNames, e.Kind), towerAmmo.TryGetValue(e.Id, out var left) ? left : 0, e.Other, ShotAimAt(s, Name(sim.ProjectileNames, e.Kind), e, at));
                        break;
                }
            }

            // Stall changes.
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int id = s.BuildingId[i];
                byte now = s.BuildingStall[i];
                if (stallBefore.TryGetValue(id, out var was) && was != now)
                    BuildingStallChanged?.Invoke(id, StallName(was), StallName(now));
                stallBefore[id] = now;
            }

        }

        // The units one crush killed: the Died events for units (Other 2) and the hero (Other 3) in the
        // same frame's batch, within the crush's reach (events carry no tick; the sim raises them together).
        static readonly List<Vector3> killed = new List<Vector3>();
        static Vector3[] KilledWith(IReadOnlyList<WorldEvent> events, WorldEvent crush)
        {
            killed.Clear();
            float reach = crush.Amount + 1f;
            foreach (var d in events)
            {
                if (d.Type != EventTypes.Died || (d.Other != 2 && d.Other != 3)) continue;
                float dx = d.X - crush.X, dy = d.Y - crush.Y;
                if (dx * dx + dy * dy <= reach * reach) killed.Add(WorldKit.ToWorld(d.X, d.Y));
            }
            return killed.ToArray();
        }

        // Where a target stands: an enemy's slot from its id, else the event's spot.
        // A shot that names no enemy (a cone: the flame) goes toward the live enemy nearest where it was fired, within
        // reach metres; the fallback when none is that near (9 Nov: the flame jet aimed into its own tower).
        static Vector3 NearestEnemy(RenderSnapshot s, float x, float y, float reach, Vector3 fallback)
        {
            var en = s.Enemies; int best = -1; float bestD = reach * reach;
            for (int i = 0; i < en.High; i++)
            {
                if (!en.Alive[i]) continue;
                float dx = en.X[i] - x, dy = en.Y[i] - y, d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best >= 0 ? WorldKit.ToWorld(en.X[best], en.Y[best], 1f) : fallback;
        }

        // Where a shot is going, for the jets and cones. A flame is a cone that hits at once and often kills its target in
        // the same tick, so it carries its aim in Amount, in degrees (0 east, 90 north, sim 0274759): it goes FlameReach
        // metres from where it was fired along that angle, no enemy looked up. Any other shot goes to the enemy it names.
        const float FlameReach = 4.5f;
        static Vector3 ShotAimAt(RenderSnapshot s, string kind, in WorldEvent e, Vector3 fallback)
        {
            if (kind == "flame")
            {
                float rad = e.Amount * Mathf.Deg2Rad;
                return WorldKit.ToWorld(e.X + Mathf.Cos(rad) * FlameReach, e.Y + Mathf.Sin(rad) * FlameReach, 1f);
            }
            return TargetAt(s, e.Other, NearestEnemy(s, e.X, e.Y, 9f, fallback));
        }

        static Vector3 TargetAt(RenderSnapshot s, int id, Vector3 fallback)
        {
            int slot = SimIds.Slot(id);
            if (SimIds.IsEnemy(id) && slot < s.Enemies.High && s.Enemies.Alive[slot]) return WorldKit.ToWorld(s.Enemies.X[slot], s.Enemies.Y[slot], 1f);
            return fallback;
        }

        static Vector3 NodeAt(ISimSource sim, int simNodeId, Vector3 fallback)
        {
            var root = Node(simNodeId);
            if (root != null) return root.position;
            foreach (var n in sim.Map.Nodes) if (n.SimId == simNodeId) return WorldKit.ToWorld(n.X, n.Y);   // gone since the map loaded
            return fallback;
        }

        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;
    }
}
