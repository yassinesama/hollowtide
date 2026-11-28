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
        public static event Action<int, string, Vector3> BeltItemPassed;   // FTT-372, rules 154: a refiner let a thing it cannot take ride straight through to its exit (ItemArrived with Other 1): not an arrival, never a hop into a store
        // 17 Nov: an item leaving a belt tile into a building beside it (item kind index, the tile, the building's middle).
        public static event Action<int, Vector3, Vector3> ItemHop;
        // 17 Nov, sim 73303ef (Yassine's ballista bolt): each enemy a piercing bolt goes through, in order (enemy id, its place in the
        // chain, 0 the first target, the shooter's id, the point it was hit: its drawn body's middle when still alive), then where the
        // bolt comes to rest (the shooter's id, the point on the ground, whether a flyer was the last one hit). Feel: the jolt, shove,
        // splinters and drop per body. World: the bolt going on through them and sticking in the ground (ProjectileRenderer).
        public static event Action<int, int, int, Vector3> Pierced;
        public static event Action<int, Vector3, bool> BoltRest;

        // 17 Nov (feel, the ballista's pierce): push one crowd enemy's drawn body along dir by metres and back, over seconds: out in the
        // first 30 percent, back in the rest, so it always ends where the sim has it. Only the drawing moves. A new shove replaces one under
        // way on the same body.
        struct Shove { public int gen; public Vector2 dir; public float metres, start, seconds; }
        static readonly Dictionary<int, Shove> shoves = new Dictionary<int, Shove>();
        public static void CrowdShove(int enemyId, Vector3 dir, float metres, float seconds)
        {
            if (!SimIds.IsEnemy(enemyId) || seconds <= 0f) return;
            var d = new Vector2(dir.x, dir.z); if (d.sqrMagnitude < 1e-6f) return;
            shoves[SimIds.Slot(enemyId)] = new Shove { gen = enemyId >> 20, dir = d.normalized, metres = metres, start = Time.time, seconds = seconds };
        }
        // The crowd's offset for a body this frame (map metres), zero when none.
        public static Vector2 ShoveOffset(int slot, int generation)
        {
            if (shoves.Count == 0 || !shoves.TryGetValue(slot, out var sh)) return Vector2.zero;
            float k = (Time.time - sh.start) / sh.seconds;
            if (k >= 1f || sh.gen != generation) { shoves.Remove(slot); return Vector2.zero; }
            float a = k < 0.3f ? 1f - (1f - k / 0.3f) * (1f - k / 0.3f) : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.7f);
            return sh.dir * sh.metres * a;
        }
        // A building made an item (a drill, a refiner, a fletcher). (building id, item, building position)
        public static event Action<int, string, Vector3> BuildingProduced;
        // An item really left a maker's or extractor's out stock onto a belt, fork or building (sim's ItemOut, 10 Nov):
        // (building id, item, where it went). BuildingProduced is when it was made into the out stock; the hop out of
        // the front plays on this one, so a jammed maker shows nothing leaving.
        public static event Action<int, string, Vector3> BuildingItemOut;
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
        // 17 Nov: the same, with where the items came from (the sim's Id: a building, a belt piece, the hero, 0 none), for checks that
        // count what one building put into the pile (a belt into the main base).
        public static event Action<int, string, int> PileAddedFrom;
        public static event Action<string, int, Vector3, Vector3> PileSpent;
        // A node ran out. (node id, item, node position, who emptied it: a drill's id or the hero's)
        public static event Action<int, string, Vector3, int> NodeDry;
        // FTT-367 (rules 146, event NodePulled): a gatherer with no tree left pulled the closest full one onto its spot. (node id, gatherer id, where the tree stood, its new spot in the world); both handlers get the old place from here, since the drawing moves the tree's own place in the same event.
        public static event Action<int, int, Vector3, Vector3> NodePulled;
        // A hit that did no damage (immune or armoured): the tink, the husk's block. (target id,
        // projectile kind, where)
        public static event Action<int, string, Vector3> Bounced;
        // A shot came down, hit or miss. (shooter id, projectile kind, where, splash radius, effect seconds)
        public static event Action<int, string, Vector3, float, float> ProjectileLanded;
        // 17 Nov, the volley tower (feel's wood-set): the volley leaves (tower id, landing spot on the ground, splash radius, flight in
        // real seconds), raised by WorldGame.Volley the frame the sim's ShotLanding arrives; and it comes down (tower id, spot).
        // Feel eases the swivel, the release bar, the winch and the strings on these; the swivel's aim is TowerTargetAt.
        public static event Action<int, Vector3, float, float> VolleyLoosed;
        public static event Action<int, Vector3> VolleyLanded;
        public static void RaiseVolleyLoosed(int tower, Vector3 at, float radius, float seconds) => VolleyLoosed?.Invoke(tower, at, radius, seconds);
        public static void RaiseVolleyLanded(int tower, Vector3 at) => VolleyLanded?.Invoke(tower, at);
        // 17 Nov, the stake trap (sim 0afa27d, RenderSnapshot TrapBurn01): it catches fire (trap id, the row's middle on the ground),
        // and its fire ends (trap id: burnt out, put out, or the trap gone). Feel draws the fire between the two.
        public static event Action<int, Vector3> StakeBurnStart;
        public static event Action<int> StakeBurnEnd;
        public static void RaiseStakeBurnStart(int trap, Vector3 at) => StakeBurnStart?.Invoke(trap, at);
        // The same start with the row's two end tiles' centres on the ground (feel: the fire along a 4 wide row), raised right after it.
        public static event Action<int, Vector3, Vector3> StakeBurnRow;
        public static void RaiseStakeBurnRow(int trap, Vector3 from, Vector3 to) => StakeBurnRow?.Invoke(trap, from, to);
        public static void RaiseStakeBurnEnd(int trap) => StakeBurnEnd?.Invoke(trap);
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
        // Design, 10 Nov (towers starving, buildings that work, seasons you see).
        // A tower ran out of shots (none left in any of its ammo lines; a wreck or a frame never counts): (tower id,
        // kind, its centre on the ground). TowerRefilled is the way back, the first shot loaded again.
        public static event Action<int, string, Vector3> TowerDry, TowerRefilled;
        // An empty tower tried to shoot (sim's TowerDry event, at most one per 3 s per tower): the dry click and the
        // minimap pulse. (tower id, kind, the tower on the ground, the enemy in range it could not shoot.)
        public static event Action<int, string, Vector3, int> TowerDryShot;
        // How full a tower's rack is, 0 to 1 (the sim's AmmoFraction: shots loaded and in its hopper over its largest
        // store). -1 for something that is not a tower.
        public static float TowerAmmo(int tower) => AmmoFraction(tower);
        // Every tower and every building seen in the last snapshot, by id (feel, 10 Nov).
        public static IEnumerable<int> TowerIds => ammoFraction.Keys;
        public static IEnumerable<int> BuildingIds => buildingAt.Keys;
        public static float AmmoFraction(int tower) => ammoFraction.TryGetValue(tower, out var f) ? f : -1f;
        public static bool IsDry(int tower) => towerDry.TryGetValue(tower, out var d) && d;
        // Is this building working right now (not stalled, not a wreck, not still rising)? BuildingStallChanged says
        // why it stopped. False when it is not on the map.
        public static bool Working(int building) => working.TryGetValue(building, out var w) && w;
        // The season by its content name ("summer", "autumn", "winter"...), and when it turns: (was, now).
        public static string Season { get; private set; }
        public static event Action<string, string> SeasonChanged;
        static readonly Dictionary<int, float> ammoFraction = new Dictionary<int, float>();
        static readonly Dictionary<int, bool> towerDry = new Dictionary<int, bool>(), working = new Dictionary<int, bool>();

        // An enemy took damage, for a knockback: (enemy id, where the blow came from: the nearest tower that shoots,
        // or the hero when he is nearer, on the ground; the damage). Raised once per sim Hit on an enemy.
        public static event Action<int, Vector3, float> EnemyHit;

        // Design, 10 Nov (enemy archers, shield husk, necromancer). Declared now so feel can write against them; the
        // bridge raises them from sim e06fbbb and 23c2ac9.
        // The enemy archer's fire arrow, its building skill every few seconds: (enemy id, the building's id, from: the
        // archer at bow height, to: the building). Raised besides EnemyShot for the same shot.
        public static event Action<int, int, Vector3, Vector3> FireArrow;
        // The bone archer starts its draw (sim 6a60943): archer id, building id, draw seconds, the building. FireArrow follows at release.
        public static event Action<int, int, float, Vector3> FireArrowDraw;
        // The crowd bake (12 Nov): kind ("bone_archer"), pose ("aim", "reload", "shoot", "fire_draw" or a clip name), t01 through it,
        // and the node holding the Animation, raised between the clip's sample and the mesh bake so feel's bone push is baked in.
        public static event Action<string, string, float, Transform> BakePose;
        public static void RaiseBakePose(string kind, string pose, float t01, Transform model) => BakePose?.Invoke(kind, pose, t01, model);
        // Weapon faces the target (12 Nov): every frame, for each body with a target (the hero and our units; sim Units.AimId),
        // its id and the point it aims at (the middle of the enemy's drawn body). Feel turns the torso and crossbow to it.
        public static event Action<int, Vector3> UnitAim;

        // The point to aim at on a living enemy: its drawn body's middle, else a metre above its ground spot. False when gone.
        public static bool EnemyPoint(RenderSnapshot s, int enemyId, out Vector3 point)
        {
            point = default;
            if (enemyId == 0 || !SimIds.IsEnemy(enemyId)) return false;
            int slot = SimIds.Slot(enemyId);
            var e = s.Enemies;
            if (slot < 0 || slot >= e.High || !e.Alive[slot]) return false;
            var box = BodyPicks.EnemyBox(slot);
            point = box.HasValue ? box.Value.center : WorldKit.ToWorld(e.X[slot], e.Y[slot], 1f);
            return true;
        }

        static void RaiseAims(RenderSnapshot s)
        {
            if (UnitAim == null) return;
            if (s.HeroId != 0 && EnemyPoint(s, s.HeroAimId, out var heroAt)) UnitAim(s.HeroId, heroAt);
            var u = s.Units;
            for (int i = 0; i < u.High; i++)
                if (u.Alive[i] && u.AimId[i] != 0 && EnemyPoint(s, u.AimId[i], out var at)) UnitAim(SimIds.Unit(i, u.Generation[i]), at);
        }
        // Our units as real models (UnitLook, 11 Nov): made (unit id, kind name, model, its legacy Animation), gone (id; the body sank),
        // and a shot (unit id, from at 1.2 m, flat unit direction) on its ShotFired, so the bolt on its crossbow hides that frame.
        public static event Action<int, string, Transform, Animation> UnitMade;
        public static event Action<int> UnitGone;
        public static event Action<int, Vector3, Vector3> UnitShot;
        internal static void RaiseUnitMade(int id, string kind, Transform model, Animation anim) => UnitMade?.Invoke(id, kind, model, anim);
        internal static void RaiseUnitGone(int id) => UnitGone?.Invoke(id);
        internal static Func<int, Transform> unitModel;
        public static Transform UnitModel(int id) => unitModel?.Invoke(id);
        // A shield husk's shield burnt away by fire (it blocks no more): (enemy id, where).
        public static event Action<int, Vector3> ShieldBurnt;
        // A boss's own move that is not one of the above: (enemy id, the move's name, e.g. "raise" for the
        // necromancer raising the dead, its centre, its reach in metres).
        public static event Action<int, string, Vector3, float> BossSpecial;
        // An enemy that came up from a corpse rather than out of a rift: (the new enemy's id, its kind, where, the
        // id of the one who raised it). From sim's EnemySpawned with Amount 1, right after its EnemySpawned hook.
        public static event Action<int, string, Vector3, int> EnemyRaised;
        // The necromancer called a boss to its side (sim b789bea Summoned): (the necromancer id, the new boss id, its
        // kind, where it stands, its place in his list, 1 the first). The boss also gets its EnemySpawned hook, not EnemyRaised.
        public static event Action<int, int, string, Vector3, int> Summoned;
        // The bodies the sim keeps on the ground (the necromancer raises them), from the snapshot each frame (sim
        // 23c2ac9). Facing is 0: the sim does not keep it. Age is seconds since it fell, Lifetime the sim's 60 s.
        public struct CorpseRow { public Vector3 At; public float Facing, Age, Lifetime; public string Kind; }
        public static readonly List<CorpseRow> Corpses = new List<CorpseRow>();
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
        // 18 Nov (sim 7783134f, rules 40; feel's dust and stones): a wall ruin built up again: the new piece's id, its wall kind name,
        // its middle on the ground.
        public static event Action<int, string, Vector3> RuinRestored;
        // The bone hound leaps a wall: (enemy id, kind, from, where it lands, seconds in the air).
        public static event Action<int, string, Vector3, Vector3, float> EnemyLeapt;
        // Shake the camera (0 to 0.6, the most it takes).
        public static void Shake(float amount) => shake?.Invoke(amount);
        // A tower's shot leaving its muzzle, in the frame the drawn shot leaves (the firing loop releases on
        // the sim's shot): (tower kind, the muzzle in the world, the way it flies, a unit vector).
        public static event Action<string, Vector3, Vector3> TowerShot;
        internal static void Shot(string kind, Vector3 muzzle, Vector3 direction) => TowerShot?.Invoke(kind, muzzle, direction);
        internal static Action<float> shake;
        // A shake that lasts (strength 0 to 0.6, fading to nothing over seconds), for a boss's blow.
        public static void Shake(float strength, float seconds) => shakeFor?.Invoke(strength, seconds);
        internal static Action<float, float> shakeFor;

        // Lookups. Null when the thing is not on the map.
        public static Transform Hero => hero?.Invoke();
        // The hero's skinned model under Hero (11 Nov, feel's SharedBow attaches to its bones). HeroMade fires each time
        // a hero model is made, after it is built; HeroModel is the current one, for a hook that subscribes late.
        public static Transform HeroModel => heroModel?.Invoke();
        public static event Action<Transform> HeroMade;
        internal static void RaiseHeroMade(Transform model) => HeroMade?.Invoke(model);
        internal static Func<Transform> heroModel;
        // The hero's weapon this frame (the sim's HeroWeapon: 1 the sword, else the bow). The bow shows whenever it is the bow.
        public static int HeroWeapon { get; private set; }
        // The hero's arrow leaves (his ShotFired): from where the sim fires it, the unit direction it flies. Feel hides the
        // arrow on its bow this frame.
        public static event Action<Vector3, Vector3> HeroShot;
        // A sword swing (sim 2777f21, event 51, for feel's SwingArc): the swinger's id, where he stands, the aim in degrees (0 east,
        // 90 north), the arc in degrees and the reach in metres. The zone it hits, on his floor only.
        public static event Action<int, Vector3, float, float, float> MeleeSwing;
        public static Transform Building(int id) => building?.Invoke(id);
        // Half a building's width in metres, its footprint is its centre plus and minus this (a 4 by 4
        // storehouse is 2, a 3 by 3 refiner 1.5, a tower 1). 0 when it is not on the map.
        public static float BuildingHalf(int id) => buildingHalf.TryGetValue(id, out var h) ? h : 0f;   // the larger half (a square: its half)
        // Half its tiles along world x and world y (FTT-301: a 2 by 1 sawmill or fletcher is not a square); zero when it is not on the map.
        public static Vector2 BuildingFoot(int id) => buildingFoot.TryGetValue(id, out var h) ? h : Vector2.zero;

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
        // FTT-367: which of the three sizes a node is drawn in now: 0 full (above 75 %), 1 middle, 2 small (under 25 %).
        public static int NodeSize(int simNodeId) => nodeSize != null ? nodeSize(simNodeId) : 0;
        public static float NodeLeft(int simNodeId) => nodeLeft != null ? nodeLeft(simNodeId) : 0f;
        public static string NodeKind(int simNodeId) => nodeKind?.Invoke(simNodeId);

        // The marks layer (chips, dust and the like), for effects that land on the ground.
        public static GroundMarks Marks { get; internal set; }
        // FTT-387: there is no fog, so every spot is in sight. Kept only for MakerPass.cs (lines 219, 564, 725), which screens holds for FTT-368; delete with them.
        public static bool InSight(float x, float z) => true;

        // One line per extractor and refiner, rebuilt every frame before the events: read it from Update.
        public struct Worksite
        {
            public int BuildingId;
            public string Kind;      // the building kind, as content names it
            public int Node;         // the sim id of the node it works now, 0 for none (refiners)
            public float Progress;   // 0 to 1 toward its next item
            public string Stall;     // "" working, or node_empty, waiting_for_input, output_full, frozen
            public bool Wrecked;
            public bool Rising;      // a frame still going up: no work yet. A thing coming down keeps working, so this stays false for it
            public float HandShare, HandSeconds;   // FTT-405: how far the oldest thing the rules hold back is through its wait (0 to 1, -1 none) and the row's wait
            public Vector2 HandTile;                     // where that thing goes onto the belt (rules ground x, y), NaN when none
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
        internal static Func<int, int> nodeSize;
        internal static Func<int, Vector3> nodePos;   // where the drawing keeps a node now (a pulled tree moves)
        internal static Func<int, string> nodeKind;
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
        static readonly Dictionary<int, Vector2> buildingFoot = new Dictionary<int, Vector2>();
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

        // Where a blow on an enemy at (x, y) came from: the nearest tower that shoots, or the hero when nearer.
        static Vector3 HitFrom(RenderSnapshot s, float x, float y)
        {
            float bx = s.HeroX, by = s.HeroY, bd = (s.HeroX - x) * (s.HeroX - x) + (s.HeroY - y) * (s.HeroY - y);
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (!s.BuildingShowsAmmo[i]) continue;
                float dx = s.BuildingX[i] - x, dy = s.BuildingY[i] - y, d = dx * dx + dy * dy;
                if (d < bd) { bd = d; bx = s.BuildingX[i]; by = s.BuildingY[i]; }
            }
            return WorldKit.ToWorld(bx, by);
        }

        internal static void Reset() { enemiesKnown = false; Array.Clear(enemyAt, 0, enemyAt.Length); stallBefore.Clear(); buildingAt.Clear(); buildingHalf.Clear(); buildingFoot.Clear(); buildingTurn.Clear(); sidesCache.Clear(); towerAmmo.Clear(); ammoFraction.Clear(); towerDry.Clear(); working.Clear(); Season = null; worksites.Clear(); stores.Clear(); burning.Clear(); pileByName.Clear(); PileTotal = 0; NodesDrawnByFeel.Clear(); }

        // Called by WorldGame once per frame.
        internal static void Raise(RenderSnapshot s, IReadOnlyList<WorldEvent> events, ISimSource sim)
        {
            RaiseAims(s);
            NewEnemies(s, sim);
            lastSnap = s;
            NoteWorld(s, sim);
            for (int i = 0; i < s.BuildingCount; i++) NoteBuilding(s, sim, i);
            NoteShotsAndBurns(s, sim);
            var heroAt = WorldKit.ToWorld(s.HeroX, s.HeroY, 1.4f);
            var fire = WorldKit.ToWorld(s.HearthX, s.HearthY, 1f);
            // Where each shooter's target stood when the shot left (sim a08df40, ShotAimed right after ShotFired): the aim when the
            // target died in the same tick, instead of the nearest live enemy (the sweep of 12 Nov).
            aimedAt.Clear();
            foreach (var e in events) if (e.Type == EventTypes.ShotAimed) aimedAt[e.Id] = WorldKit.ToWorld(e.X, e.Y, 1f);

            foreach (var e in events)
            {
                var at = WorldKit.ToWorld(e.X, e.Y);
                CarryEvent(e, at, s, sim, events, heroAt, fire);
                ShotEvent(e, at, s, sim, events, heroAt, fire);
                EnemyEvent(e, at, s, sim, events, heroAt, fire);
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

        // What the feel code reads between events: the pile, the bodies on the ground, the season, the game's speed.
        static void NoteWorld(RenderSnapshot s, ISimSource sim)
        {
            towerReload.Clear(); towerTarget.Clear();
            buildingAt.Clear(); ammoFraction.Clear(); working.Clear();   // only what stands now (TowerIds, BuildingIds)
            buildingHalf.Clear(); buildingFoot.Clear();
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
            Corpses.Clear();
            for (int i = 0; i < s.CorpseCount; i++)
                Corpses.Add(new CorpseRow { At = WorldKit.ToWorld(s.CorpseX[i], s.CorpseY[i]), Facing = 0f, Age = s.CorpseLifetime - s.CorpseLeft[i], Lifetime = s.CorpseLifetime, Kind = Name(sim.EnemyNames, s.CorpseKind[i]) });
            if (!string.Equals(Season, s.SeasonName, StringComparison.OrdinalIgnoreCase))
            {
                string was = Season; Season = s.SeasonName ?? "";
                if (was != null) SeasonChanged?.Invoke(was, Season);
            }
            GameSpeed = s.Speed;
            HeroWeapon = s.HeroWeapon;
        }

        // One standing building this frame: where it is, whether it works, what it stores, its ammo, and a tower running dry or filled again.
        static void NoteBuilding(RenderSnapshot s, ISimSource sim, int i)
        {
            buildingAt[s.BuildingId[i]] = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
            var foot = WorldKit.FootHalf(s, i);
            buildingHalf[s.BuildingId[i]] = Mathf.Max(foot.x, foot.y); buildingFoot[s.BuildingId[i]] = foot;
            string kind = Name(sim.BuildingNames, s.BuildingKind[i]);
            if (kind != null) buildingTurn[s.BuildingId[i]] = (kind, s.BuildingRotation[i]);
            if (kind != null && worksiteKinds != null && worksiteKinds.Contains(kind))
                worksites.Add(new Worksite { BuildingId = s.BuildingId[i], Kind = kind, Node = s.BuildingWorkNode[i], Progress = Mathf.Clamp01(s.BuildingProgress[i]), Stall = StallName(s.BuildingStall[i]), Wrecked = s.BuildingWrecked[i], Rising = s.BuildingRising[i], HandShare = i < s.BuildingHandoverShare.Length ? s.BuildingHandoverShare[i] : -1f, HandSeconds = i < s.BuildingHandoverSeconds.Length ? s.BuildingHandoverSeconds[i] : 0f, HandTile = i < s.BuildingHandoverTileX.Length ? new Vector2(s.BuildingHandoverTileX[i], s.BuildingHandoverTileY[i]) : new Vector2(float.NaN, float.NaN) });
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
            // The ammo rack (design, 10 Nov): the shots a tower holds over the most it can hold; dry when it hits 0.
            if (s.BuildingShowsAmmo[i])
            {
                float frac = Mathf.Clamp01(s.BuildingAmmoFraction[i]);   // the sim's (639358a): loaded shots and the hopper's items
                bool dryNow = frac <= 0f && !s.BuildingWrecked[i] && !s.BuildingRising[i];
                if (towerDry.TryGetValue(s.BuildingId[i], out var dryBefore) && dryBefore != dryNow)
                {
                    if (dryNow) TowerDry?.Invoke(s.BuildingId[i], kind, buildingAt[s.BuildingId[i]]);
                    else TowerRefilled?.Invoke(s.BuildingId[i], kind, buildingAt[s.BuildingId[i]]);
                }
                towerDry[s.BuildingId[i]] = dryNow;
                ammoFraction[s.BuildingId[i]] = frac;
            }
            working[s.BuildingId[i]] = s.BuildingStall[i] == 0 && !s.BuildingWrecked[i] && !s.BuildingRising[i];
            towerTarget[s.BuildingId[i]] = s.BuildingTarget[i];
        }

        // The shots in the air and what burns.
        static void NoteShotsAndBurns(RenderSnapshot s, ISimSource sim)
        {
            shots.Clear();
            for (int i = 0; i < s.ProjectileCount; i++)
                shots.Add(new LiveShot { SourceId = s.ProjSource[i], Kind = Name(sim.ProjectileNames, s.ProjKind[i]), Pos = WorldKit.ToWorld(s.ProjX[i], s.ProjY[i]), Target = WorldKit.ToWorld(s.ProjTargetX[i], s.ProjTargetY[i]) });
            burning.Clear();
            for (int i = 0; i < s.BurnCount; i++)
                burning.Add(new Burn { Id = s.BurnId[i], Thing = s.BurnThing[i], Pos = WorldKit.ToWorld(s.BurnX[i], s.BurnY[i]), HalfWidth = s.BurnHalf[i], SecondsLeft = s.BurnLeft[i] });
        }

        // Events of building, carrying and the pile: a building placed, items in and out, the hero's loads, the pile filling and paying.
        static void CarryEvent(WorldEvent e, Vector3 at, RenderSnapshot s, ISimSource sim, IReadOnlyList<WorldEvent> events, Vector3 heroAt, Vector3 fire)
        {
            Vector3 lastPlacedAt;
            switch (e.Type)
            {
            case EventTypes.BuildingPlaced:
                lastPlacedAt = buildingAt.TryGetValue(e.Id, out var bp) ? bp : at;
                BuildingPlaced?.Invoke(e.Id, Name(sim.BuildingNames, e.Kind), lastPlacedAt);
                break;
            case EventTypes.ItemArrived:
                if (e.Other == 1) { BeltItemPassed?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), buildingAt.TryGetValue(e.Id, out var pa) ? pa : at); break; }
                BeltItemArrived?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), buildingAt.TryGetValue(e.Id, out var ba) ? ba : at);
                // Sim 017ee9e: a tower's store feed (a belt end or a belt running past its side) gives the belt tile the item left as
                // Pos; when that is off the building's middle, the item is drawn hopping in from there (BeltRenderer.Hop).
                if (buildingAt.TryGetValue(e.Id, out var into) && new Vector2(into.x - at.x, into.z - at.z).sqrMagnitude > 0.36f)
                    ItemHop?.Invoke(e.Kind, at, into);
                break;
            case EventTypes.ItemOut:
                BuildingItemOut?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), at);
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
            case Hollowtide.Core.World.EventNodePulled:
                NodePulled?.Invoke(e.Id, e.Other, nodePos != null ? nodePos(e.Id) : at, at);
                break;
            case EventTypes.NodeDry:
                NodeDry?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), at, e.Other);
                break;
            case EventTypes.PileAdded:
            {
                // From where they came (the hero, a building, a ruin...) to the fire.
                var from = e.Id == 0 ? fire + Vector3.up * 3f : WorldKit.ToWorld(e.X, e.Y, 1f);
                PileAdded?.Invoke(Name(sim.ItemNames, e.Kind), e.Other, from, fire);
                PileAddedFrom?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), e.Other);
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
            }
        }

        // Events of shots: ours leaving, piercing, resting, bouncing and landing; the enemy's arrows and fire arrows; a tower firing dry.
        static void ShotEvent(WorldEvent e, Vector3 at, RenderSnapshot s, ISimSource sim, IReadOnlyList<WorldEvent> events, Vector3 heroAt, Vector3 fire)
        {
            switch (e.Type)
            {
            case Hollowtide.Core.CoreEvents.Pierced:
            {
                var hitAt = EnemyPoint(s, e.Id, out var body) ? body : at + Vector3.up * 1.2f;
                Pierced?.Invoke(e.Id, e.Kind, e.Other, hitAt);
                break;
            }
            case Hollowtide.Core.CoreEvents.BoltRest:
                BoltRest?.Invoke(e.Id, at, e.Kind == 1);
                break;
            case EventTypes.Bounced:
                Bounced?.Invoke(e.Id, Name(sim.ProjectileNames, e.Kind), WorldKit.ToWorld(e.X, e.Y, 1f));
                break;
            case EventTypes.ProjectileLanded:
                ProjectileLanded?.Invoke(e.Id, Name(sim.ProjectileNames, e.Kind), at, e.Amount, e.Other / 1000f);
                break;
            case EventTypes.EnemyShot:
            {
                // Its target: a building (1.5 m up) or, since sim e06fbbb, a unit (chest height).
                Vector3 shotTo = at;
                if (buildingAt.TryGetValue(e.Other, out var shotAt)) shotTo = shotAt + Vector3.up * 1.5f;
                else if (SimIds.IsUnit(e.Other) && UnitAt(e.Other, out var unitAt, out _)) shotTo = unitAt + Vector3.up * 1f;
                else
                {
                    // Sim fe1a79f (rules 21): bone archers shoot walls and gates; Other is the wall piece's id. The arrow goes to the
                    // piece's nearest point to the archer, 1 m up.
                    for (int w = 0; w < s.WallCount; w++)
                    {
                        if (s.WallId[w] != e.Other) continue;
                        var a = new Vector2(s.WallFromX[w], s.WallFromY[w]); var d = new Vector2(s.WallToX[w], s.WallToY[w]) - a;
                        float t = d.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(new Vector2(e.X, e.Y) - a, d) / d.sqrMagnitude);
                        var q = a + d * t;
                        shotTo = WorldKit.ToWorld(q.x, q.y, 1f);
                        break;
                    }
                }
                EnemyShot?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), e.Other, WorldKit.ToWorld(e.X, e.Y, 1.2f), shotTo, e.Amount);
                break;
            }
            case EventTypes.FireArrowDraw:
                FireArrowDraw?.Invoke(e.Id, e.Other, e.Amount, buildingAt.TryGetValue(e.Other, out var drawAt) ? drawAt : at);
                break;
            case EventTypes.FireArrow:
            {
                // From the archer at bow height (its slot in this snapshot) to the building it burns.
                int fs = SimIds.Slot(e.Id);
                var en = s.Enemies;
                var from = fs < en.High && en.Alive[fs] ? WorldKit.ToWorld(en.X[fs], en.Y[fs], 1.2f) : at + Vector3.up * 1.2f;
                var to = buildingAt.TryGetValue(e.Other, out var burnAt) ? burnAt + Vector3.up * 1.5f : at + Vector3.up * 1.5f;
                FireArrow?.Invoke(e.Id, e.Other, from, to);
                break;
            }
            case EventTypes.ShieldBurnt:
                ShieldBurnt?.Invoke(e.Id, WorldKit.ToWorld(e.X, e.Y, 1f));
                break;
            case EventTypes.TowerDry:
                TowerDryShot?.Invoke(e.Id, Name(sim.BuildingNames, e.Kind), at, e.Other);
                break;
            case EventTypes.ShotFired:
                if (e.Id == s.HeroId && s.HeroId != 0)
                {
                    var from = WorldKit.ToWorld(e.X, e.Y, 1.2f);
                    var aim = ShotAimAt(s, Name(sim.ProjectileNames, e.Kind), e, at);
                    var dir = aim - from; dir.y = 0f;
                    HeroShot?.Invoke(from, dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward);
                }
                else if (SimIds.IsUnit(e.Id))
                {
                    var from = WorldKit.ToWorld(e.X, e.Y, 1.2f);
                    var dir = ShotAimAt(s, Name(sim.ProjectileNames, e.Kind), e, at) - from; dir.y = 0f;
                    UnitShot?.Invoke(e.Id, from, dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward);
                }
                TowerFired?.Invoke(e.Id, Name(sim.ProjectileNames, e.Kind), towerAmmo.TryGetValue(e.Id, out var left) ? left : 0, e.Other, ShotAimAt(s, Name(sim.ProjectileNames, e.Kind), e, at));
                break;
            }
        }

        // Events of the enemy and what it breaks: spawning, breath, hits, charges, leaps, wind ups, bosses' moves, things destroyed.
        static void EnemyEvent(WorldEvent e, Vector3 at, RenderSnapshot s, ISimSource sim, IReadOnlyList<WorldEvent> events, Vector3 heroAt, Vector3 fire)
        {
            switch (e.Type)
            {
            case EventTypes.EnemySpawned:
                EnemySpawned?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), at, e.Other);
                // Amount 1: it stood up from a body (the necromancer's raise, sim 23c2ac9), Other the necromancer.
                if (e.Amount > 0.5f && e.Amount < 1.5f) EnemyRaised?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), at, e.Other);
                break;
            case EventTypes.FireBreath:
                FireBreath?.Invoke(e.Id, WorldKit.ToWorld(e.X, e.Y, 1.5f), e.Kind, e.Other, e.Amount);
                break;
            case EventTypes.Hit:
                if (SimIds.IsEnemy(e.Id) && EnemyHit != null) EnemyHit(e.Id, HitFrom(s, e.X, e.Y), e.Amount);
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
            case Hollowtide.Core.CoreEvents.RuinRestored:
                RuinRestored?.Invoke(e.Id, Name(sim.WallNames, e.Kind), at);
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
            case EventTypes.BossSpecial:
            {
                // The move by the boss's name, or the word its look row gives it ("effects": "special"): the necromancer's is "raise" (Other how many stood up).
                string boss = Name(sim.EnemyNames, e.Kind);
                BossSpecial?.Invoke(e.Id, LookTable.Effect(boss, "special") ?? boss, at, e.Amount);
                break;
            }
            case EventTypes.Summoned:
                Summoned?.Invoke(e.Id, e.Other, Name(sim.EnemyNames, e.Kind), at, Mathf.RoundToInt(e.Amount));
                break;
            case EventTypes.ItemLost:
                ItemLost?.Invoke(e.Other, Name(sim.ItemNames, e.Kind), e.Id, WorldKit.ToWorld(e.X, e.Y, 0.3f));
                break;
            case EventTypes.Surfaced:
                Surfaced?.Invoke(e.Id, Name(sim.EnemyNames, e.Kind), at);
                break;
            case EventTypes.MeleeSwing:
                MeleeSwing?.Invoke(e.Id, WorldKit.ToWorld(e.X, e.Y), e.Other, e.Kind, e.Amount);
                break;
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

        // Where a target stands: an enemy's slot from its id; dead already, where it stood when the shot left (ShotAimed); else the event's spot.
        // Where a shot is going, for the jets and cones. A flame is a cone that hits at once and often kills its target in
        // the same tick, so it carries its aim in Amount, in degrees (0 east, 90 north, sim 0274759): it goes FlameReach
        // metres from where it was fired along that angle, no enemy looked up. Any other shot goes to the enemy it names.
        const float FlameReach = 4.5f;
        /// <summary>A shot that is a cone hitting at once, its aim carried in degrees ("cone" on its shots row).</summary>
        public static bool ConeShot(string kind) => LookTable.ShotIs(kind, "cone");
        static readonly System.Collections.Generic.Dictionary<int, Vector3> aimedAt = new System.Collections.Generic.Dictionary<int, Vector3>();
        static Vector3 ShotAimAt(RenderSnapshot s, string kind, in WorldEvent e, Vector3 fallback)
        {
            if (ConeShot(kind))
            {
                float rad = e.Amount * Mathf.Deg2Rad;
                return WorldKit.ToWorld(e.X + Mathf.Cos(rad) * FlameReach, e.Y + Mathf.Sin(rad) * FlameReach, 1f);
            }
            // The named enemy where it is now; dead already, where it stood when aimed (ShotAimed). No nearest-enemy guess.
            return TargetAt(s, e.Other, aimedAt.TryGetValue(e.Id, out var stood) ? stood : fallback);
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
