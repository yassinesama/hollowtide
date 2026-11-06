using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.World
{
    // Hollowtide's side of the Main scene: which model each kind gets, the Hearthfire with its code
    // flame, the hero with his stack, day, dusk, night and winter light, and the camera. Everything
    // here reads the bridge's snapshots; nothing computes gameplay.
    [DefaultExecutionOrder(-50)]
    public sealed class WorldGame : MonoBehaviour
    {
        // Characters are drawn smaller than real so the buildings read as buildings from the high camera.
        public float CrowdScale = 0.55f, HeroScale = 0.62f;

        SimRunner runner;
        TerrainRenderer terrain;
        FogRenderer fog;
        BeltRenderer belts;
        BuildingRenderer buildings;
        WallRenderer walls;
        CrowdRenderer crowd, units;
        BoltRenderer bolts;
        TowerMotion towers;
        readonly List<Vector3> chain = new List<Vector3>();
        ProjectileRenderer shots;
        BarLayer bars;
        public static SoundPlayer Sounds;
        HitEffects hits, planks, burns, tinks, booms, frosts, dusts;
        GroundMarks marks;

        // Two flash lights for landings (the shots in the air hold six more: eight in all, the cap).
        Light[] flashes;
        float[] flashEnd;
        public void Flash(Vector3 at, Color c, float seconds)
        {
            if (flashes == null)
            {
                flashes = new Light[2]; flashEnd = new float[2];
                for (int i = 0; i < 2; i++) { var go = new GameObject("landing flash"); go.transform.SetParent(transform, false); flashes[i] = go.AddComponent<Light>(); flashes[i].type = LightType.Point; flashes[i].range = 7f; flashes[i].intensity = 4f; flashes[i].enabled = false; }
            }
            int k = flashEnd[0] <= flashEnd[1] ? 0 : 1;
            flashes[k].transform.position = at + Vector3.up * 1.2f;
            flashes[k].color = c;
            flashes[k].enabled = true;
            flashEnd[k] = Time.time + seconds;
        }
        void ShowFlashes()
        {
            if (flashes == null) return;
            for (int i = 0; i < 2; i++) if (flashes[i].enabled && Time.time > flashEnd[i]) flashes[i].enabled = false;
        }

        // Arrows that hit stay in the ground at the spot for a second, then go.
        const int StuckMax = 128;
        readonly Vector3[] stuckAt = new Vector3[StuckMax];
        readonly float[] stuckBorn = new float[StuckMax];
        readonly Quaternion[] stuckTurn = new Quaternion[StuckMax];
        int stuckNext;
        InstancedBatch stuckBatch;
        void StickArrow(float x, float y)
        {
            int i = stuckNext++ % StuckMax;
            stuckAt[i] = WorldKit.ToWorld(x + Random.Range(-0.3f, 0.3f), y + Random.Range(-0.3f, 0.3f), 0.25f);
            stuckBorn[i] = Time.time;
            stuckTurn[i] = Quaternion.Euler(Random.Range(55f, 75f), Random.Range(0f, 360f), 0);
        }
        void ShowStuck()
        {
            if (stuckBatch == null)
            {
                var mesh = MeshOf("Props/arrow");
                if (mesh == null) return;
                stuckBatch = new InstancedBatch(mesh, WorldKit.Toon(new Color(0.85f, 0.7f, 0.45f), null, 2f), false);
            }
            stuckBatch.Clear();
            float now = Time.time;
            for (int i = 0; i < StuckMax; i++)
                if (now - stuckBorn[i] < 1.2f && stuckBorn[i] > 0f) stuckBatch.Add(Matrix4x4.TRS(stuckAt[i], stuckTurn[i], Vector3.one * 1.4f));
            stuckBatch.Draw();
        }

        // Where a hit came from, for the flinch: the nearest tower to the spot, or the Hearthfire.
        static Vector2 LastShooterNear(RenderSnapshot s, float x, float y)
        {
            var best = new Vector2(s.HearthX, s.HearthY);
            float bd = float.MaxValue;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (s.BuildingHopperMax[i] <= 0) continue;
                float dx = s.BuildingX[i] - x, dy = s.BuildingY[i] - y, d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = new Vector2(s.BuildingX[i], s.BuildingY[i]); }
            }
            return best;
        }
        CameraRig rig;
        Light sun;
        Material ground;
        HeroLook hero;
        HearthLook hearth;
        TileGrid tileGrid;
        EnemyRoad enemyRoad;
        // Set by MainBoot: the ground under the pointer while a tool is in hand, null otherwise.
        public static System.Func<Vector2?> GridAt;
        // A look check's camera spot (the camera= switch): set once, the camera goes there.
        public static Vector2? LookAt;
        public static float LookDistance = 14f;
        public static float LookYaw;
        // Where each enemy kind's health bar goes: just above its own model, wider on a big body. A kind
        // with no model keeps the plain height. Bosses show theirs from the start.
        BarLayer.KindBar[] EnemyBars(IReadOnlyList<string> names)
        {
            var kinds = new BarLayer.KindBar[names.Count];
            for (int k = 0; k < kinds.Length; k++)
            {
                float tall = DrawnSize(k).y;
                float top = tall > 0f ? tall + crowd.Looks[k].Lift + 0.35f : bars.Height;
                kinds[k] = new BarLayer.KindBar { Top = top, Width = bars.Width * Mathf.Max(1f, tall / 1.3f), Always = names[k] == "rift_mother" || names[k] == "rift_warden" };
            }
            return kinds;
        }

        // A check's number: the biggest size of an enemy kind through its walk, in world units, as drawn.
        public Vector3 DrawnSize(int kind)
        {
            var look = crowd.Looks[kind];
            var most = Vector3.zero;
            for (int f = 0; f < CrowdRenderer.Frames; f++)
                if (look.Meshes[f] != null) most = Vector3.Max(most, look.Meshes[f].bounds.size * look.Scale);
            return most;
        }

        // A look check's core level (MainBoot's -corestage), 0 for the real one.
        public static int CoreStage;
        Texture2D hexTex;
        bool ready;
        int builtRun;
        float dayness = 1f, duskness, winter;

        static readonly Color GrassSummer = new Color(0.3f, 0.5f, 0.2f), GrassWinter = new Color(0.82f, 0.86f, 0.9f);

        void Update()
        {
            if (ready && runner.RunNumber != builtRun)
            {
                // A new run (Play again): throw the old models away and build again.
                foreach (Transform child in transform) Destroy(child.gameObject);
                if (sun != null) Destroy(sun.gameObject);
                ready = false;
            }
            if (!ready)
            {
                runner = SimRunner.Instance;
                if (runner == null || runner.Sim == null) return;
                Build();
                builtRun = runner.RunNumber;
                ready = true;
            }
            var prev = runner.Prev;
            var cur = runner.Cur;
            float a = runner.Alpha;
            var view = WorldKit.GroundRect(rig.Cam);
            var view2 = new Rect(view.x, view.y, view.width, view.height);   // ground x and z are sim x and y

            terrain.Show(cur);
            ShowNodes(cur);
            ShowMountains(cur);
            ShowRiftsAndRuins(cur);
            ShowPiles(cur);
            ShowSplitters(cur);
            // Socket arrows on placed buildings are drawn by the UI now (shift-ui, 2026-11-04): not here too.
            // ShowSockets();
            ShowStuck();
            ShowFlashes();
            fog.Show(cur);
            buildings.Show(cur);
            HideUnknownBuildings(cur);
            // After the buildings took this snapshot (a hook may look up a building placed this frame),
            // before the hero (his carry flyers start from these events).
            FeelHooks.Raise(cur, runner.Events, runner.Sim);
            towers?.Show(cur, buildings, runner.Sim.BuildingNames);
            walls.Show(cur);
            belts.Show(cur, a, view2);
            crowd.Show(prev, cur, a, view2);
            units.Show(prev, cur, a, view2);
            shots.Show(cur, a, view2);
            bars.Show(prev, cur, a, view2, rig.Cam);
            hero.Show(prev, cur, a, belts);
            hearth?.Show(cur);
            tileGrid.Show(GridAt?.Invoke());
            enemyRoad.Show(cur.Roads);
            if (LookAt.HasValue && rig != null)
            {
                rig.Yaw = LookYaw;
                rig.Jump(WorldKit.ToWorld(LookAt.Value.x, LookAt.Value.y), LookDistance);
                rig.Locked = false;
                LookAt = null;
            }
            Lightning(cur);
            WardenSpin(prev, cur);
            foreach (var e in runner.Events)
            {
                // Nothing in the fog makes a spark.
                if (!FogRenderer.Revealed(cur, e.X, e.Y)) continue;
                if (e.Type == EventTypes.Hit || e.Type == EventTypes.Died) hits.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.0f));
                if (e.Type == EventTypes.RuinLooted) LootRuinNear(e.X, e.Y);
                // The death played out where it fell (facing from the last frame it was alive).
                if (e.Type == EventTypes.Died)
                {
                    if (e.Other == 3) continue;   // the hero has his own look and respawn
                    if (e.Other == 1) EnemyDeath(e);
                    var movers = e.Other == 2 ? prev.Units : prev.Enemies;
                    int slot = SimIds.Slot(e.Id);
                    float face = slot < movers.High && movers.Alive[slot] ? movers.Facing[slot] : 0f;
                    (e.Other == 2 ? units : crowd).AddCorpse(e.Kind, e.X, e.Y, face);
                }
                // An enemy hit: flash and flinch (an enemy id has kind 1 in bits 16 to 19, its slot in the low 16).
                if (e.Type == EventTypes.Hit && SimIds.IsEnemy(e.Id)) crowd.Hit(SimIds.Slot(e.Id), LastShooterNear(cur, e.X, e.Y), e.Kind == DamageKinds.Fire || e.Kind == DamageKinds.Holy || e.Kind == DamageKinds.Rock);
                if (e.Type == EventTypes.ItemProduced) CampChips(cur, e);
                // A wind-up before a blow: the enemy holds still; the warden's reach grows as a red
                // ring over the wind-up, so the player sees where the spin will land and has time to step out.
                if (e.Type == EventTypes.AttackWindup && SimIds.IsEnemy(e.Id))
                {
                    float secs = e.Other / 20f;   // ticks to seconds (20 ticks a second)
                    int ws = SimIds.Slot(e.Id);
                    crowd.Hold(ws, secs);
                    if (e.Kind >= 0 && e.Kind < runner.Sim.EnemyNames.Count && runner.Sim.EnemyNames[e.Kind] == "rift_warden" && ws < cur.Enemies.High && cur.Enemies.Alive[ws]
                        && FogRenderer.Revealed(cur, cur.Enemies.X[ws], cur.Enemies.Y[ws]))
                        marks.Spawn(GroundMarks.Kind.WarnRing, WorldKit.ToWorld(cur.Enemies.X[ws], cur.Enemies.Y[ws]), 1f, 8f, secs + 0.1f, secs, 0.1f);
                }
                // A bare tree or rock has grown back: a small puff where it stands.
                if (e.Type == EventTypes.NodeRegrown && FogRenderer.Revealed(cur, e.X, e.Y))
                    marks.Spawn(GroundMarks.Kind.Mist, WorldKit.ToWorld(e.X, e.Y), 0.5f, 1.4f, 0.8f, 0.8f, 0.5f, default, 0.4f);
                if (e.Type == EventTypes.SunburnStarted) crowd.SunburnUntil[SimIds.Slot(e.Id)] = Time.time + 5f;
                // A shot that did no harm (Bounced): a husk lifts its shield, a white spark where the
                // arrow struck and a flinch; a ghost lets it pass, no spark.
                if (e.Type == EventTypes.Bounced && SimIds.IsEnemy(e.Id))
                {
                    int bs = SimIds.Slot(e.Id);
                    var en = cur.Enemies;
                    string bk = bs < en.High && en.Alive[bs] && en.Kind[bs] >= 0 && en.Kind[bs] < runner.Sim.EnemyNames.Count ? runner.Sim.EnemyNames[en.Kind[bs]] : "";
                    if (bk != "ghost")
                    {
                        crowd.Hit(bs, LastShooterNear(cur, e.X, e.Y), true);
                        marks.Spawn(GroundMarks.Kind.Spark, WorldKit.ToWorld(e.X, e.Y, 0.9f), 0.5f, 0.15f, 0.2f, 0.2f, 0.15f);
                    }
                }
                // A knight takes a blow on its shield: a white spark.
                if (e.Type == EventTypes.Hit && SimIds.IsUnit(e.Id))
                {
                    int us = SimIds.Slot(e.Id);
                    var un = cur.Units;
                    if (us < un.High && un.Alive[us] && un.Kind[us] >= 0 && un.Kind[us] < runner.Sim.UnitNames.Count && runner.Sim.UnitNames[un.Kind[us]] == "knight")
                        marks.Spawn(GroundMarks.Kind.Spark, WorldKit.ToWorld(e.X, e.Y, 0.9f), 0.45f, 0.12f, 0.2f, 0.2f, 0.15f);
                }
                // Landings: fire, frost and rock hits burst;
                // a rock on screen shakes the camera a little.
                if (e.Type == EventTypes.Hit)
                {
                    var at = WorldKit.ToWorld(e.X, e.Y, 0.6f);
                    var ground = WorldKit.ToWorld(e.X, e.Y);
                    if (e.Kind == DamageKinds.Fire) booms.Spawn(at);
                    else if (e.Kind == DamageKinds.Frost) frosts.Spawn(at);
                    else if (e.Kind == DamageKinds.Rock) dusts.Spawn(at);
                }
                // Every shot that comes down, hit or miss (the sim's ProjectileLanded): the landing for
                // its kind, sized by its splash radius, the frost mark lasting its effect time.
                if (e.Type == EventTypes.ProjectileLanded)
                {
                    string shot = e.Kind >= 0 && e.Kind < runner.Sim.ProjectileNames.Count ? runner.Sim.ProjectileNames[e.Kind] : "";
                    var ground = WorldKit.ToWorld(e.X, e.Y);
                    float radius = e.Amount, seconds = e.Other / 1000f;
                    if (shot == "arrow" || shot == "ironArrow") StickArrow(e.X, e.Y);   // stays stuck a moment
                    if (shot == "flame") radius = Mathf.Min(radius, 0.8f);   // the cone's reach is not a splash: a small scorch per tongue
                    if (shot == "fireArrow" || shot == "flame" || shot == "firePot") Landing.Fire(marks, ground, this, radius);
                    else if (shot == "frost" || shot == "icePot") Landing.Frost(marks, ground, this, radius, seconds);
                    else if (shot == "rock") { Landing.Rock(marks, ground, this, radius); rig.Shake(0.35f); }
                }
                // The rift mother drops a runner: a purple burst where it climbs out.
                if (e.Type == EventTypes.EnemySpawned) Landing.Spawn(marks, WorldKit.ToWorld(e.X, e.Y), this);
                // The holy pulse: a ring that grows from the tower to its 6 m reach, with rising shafts.
                if (e.Type == EventTypes.ShotFired && e.Kind >= 0 && e.Kind < runner.Sim.ProjectileNames.Count && runner.Sim.ProjectileNames[e.Kind] == "flame")
                    FlameCone(cur, e, SimIds.IsUnit(e.Id) ? 4f : 5f, SimIds.IsUnit(e.Id) ? 4 : 8);
                if (e.Type == EventTypes.ShotFired && e.Kind >= 0 && e.Kind < runner.Sim.ProjectileNames.Count && runner.Sim.ProjectileNames[e.Kind] == "holyPulse")
                    Landing.Holy(marks, WorldKit.ToWorld(e.X, e.Y), this);
                // A hit that did nothing (immune or armoured): a small grey tink, no flash.
                if (e.Type == EventTypes.Bounced) tinks.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.1f));
                else if (e.Type == EventTypes.BuildingDamaged) { buildings.Shake(e.Id); hits.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.6f)); }
                else if (e.Type == EventTypes.BuildingDestroyed) { planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 1.2f)); planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.6f)); }
                else if (e.Type == EventTypes.BeltDestroyed) planks.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.4f));
                else if (e.Type == EventTypes.SunburnStarted) burns.Spawn(WorldKit.ToWorld(e.X, e.Y, 0.9f));
            }
            Light(cur);
            if (Follow) FollowAction(cur);
            if (Time.frameCount % 600 == 0) Debug.Log($"WorldGame: {cur.BeltItemCount} belt items, {cur.ProjectileCount} projectiles, hero stack {cur.HeroStackCount}, instances drawn last frame {InstancedBatch.DrawnLastFrame}");
            InstancedBatch.DrawnLastFrame = 0;
            if (!logged && Time.time > 6f)
            {
                logged = true;
                var c = rig.Cam.transform;
                Debug.Log($"WorldGame camera: at {c.position}, looking {c.forward}, distance {rig.Distance:F1}, fov {rig.Cam.fieldOfView}, ortho {rig.Cam.orthographic}, rect {rig.Cam.rect}, view {view}, enemies drawn {crowd.Drawn}");
            }
        }

        bool logged;

        // Playtest camera: the hero by day. At dusk and night, the group of visible enemies nearest the
        // Hearthfire: the nearest one, then the middle of every visible enemy within 10 m of it. The
        // target is held 3 s so the camera does not jump between sides with every kill.
        public static bool Follow;
        Vector3 nightTarget;
        float nightHold;
        void FollowAction(RenderSnapshot s)
        {
            Vector3 want = WorldKit.ToWorld(s.HeroX, s.HeroY);
            if (s.Phase != 0)
            {
                nightHold -= Time.deltaTime;
                if (nightHold <= 0f)
                {
                    var e = s.Enemies;
                    int near = -1; float best = float.MaxValue;
                    for (int i = 0; i < e.High; i++)
                    {
                        if (!e.Alive[i] || !FogRenderer.Revealed(s, e.X[i], e.Y[i])) continue;
                        float d = (e.X[i] - s.HearthX) * (e.X[i] - s.HearthX) + (e.Y[i] - s.HearthY) * (e.Y[i] - s.HearthY);
                        if (d < best) { best = d; near = i; }
                    }
                    if (near >= 0)
                    {
                        float sx = 0, sy = 0; int n = 0;
                        for (int i = 0; i < e.High; i++)
                        {
                            if (!e.Alive[i] || !FogRenderer.Revealed(s, e.X[i], e.Y[i])) continue;
                            float dx = e.X[i] - e.X[near], dy = e.Y[i] - e.Y[near];
                            if (dx * dx + dy * dy < 100f) { sx += e.X[i]; sy += e.Y[i]; n++; }
                        }
                        nightTarget = WorldKit.ToWorld(sx / n, sy / n);
                        nightHold = 3f;
                    }
                }
                if (nightHold > 0f) want = nightTarget;
            }
            else nightHold = 0f;
            rig.Focus = Vector3.Lerp(rig.Focus, want, 1f - Mathf.Exp(-2f * Time.deltaTime));
        }

        void Build()
        {
            hearth = null;
            nodeLooks.Clear();
            nodeRoots.Clear(); woodsIds.Clear(); nodeIndex.Clear(); nodeRadius.Clear();
            pileBatches.Clear();
            var content = ContentSource.LoadAll();
            var sim = runner.Sim;
            hexTex = ArtTable.Texture("hexagons_medieval");

            // Camera and sun
            var camGo = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.GetComponent<Camera>() ?? camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.farClipPlane = 600f; cam.clearFlags = CameraClearFlags.SolidColor;
            if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
            rig = camGo.GetComponent<CameraRig>() ?? camGo.AddComponent<CameraRig>();
            rig.Bounds = new Rect(-sim.Map.Width / 2, -sim.Map.Height / 2, sim.Map.Width, sim.Map.Height);
            rig.HeroFocus = () => WorldKit.ToWorld(runner.Cur.HeroX, runner.Cur.HeroY);
            rig.HomeFocus = () => WorldKit.ToWorld(runner.Cur.HearthX, runner.Cur.HearthY);
            // The fire is not always the map's centre (Mountain hold).
            var first = runner.Cur;
            rig.Jump(WorldKit.ToWorld(first.HearthX, first.HearthY), 46f);
            // A prebuilt world (the equilibrium map): frame everything that stands at the start.
            if (first.BuildingCount > 8)
            {
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < first.BuildingCount; i++)
                {
                    minX = Mathf.Min(minX, first.BuildingX[i]); maxX = Mathf.Max(maxX, first.BuildingX[i]);
                    minY = Mathf.Min(minY, first.BuildingY[i]); maxY = Mathf.Max(maxY, first.BuildingY[i]);
                }
                for (int i = 0; i < first.BeltCount; i++)
                    foreach (var (x, y) in new[] { (first.BeltFromX[i], first.BeltFromY[i]), (first.BeltToX[i], first.BeltToY[i]) })
                    { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
                // The bar covers the bottom of the screen: frame a little taller and aim a little low.
                minY -= (maxY - minY) * 0.18f;
                float span = Mathf.Max(maxX - minX, (maxY - minY) * 1.6f) + 12f;
                float fit = span / 2f / (Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect);
                fit *= 1.15f;
                rig.MaxDistance = Mathf.Max(rig.MaxDistance, fit * 1.1f);
                rig.Jump(WorldKit.ToWorld((minX + maxX) / 2f, (minY + maxY) / 2f), Mathf.Min(fit, rig.MaxDistance));
                rig.Locked = false;   // the whole world in view; F or "find the hero" goes to him
            }
            ReadAddress(rig);
            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Hard;

            // Terrain and fog
            ground = WorldKit.Toon(GrassSummer, null, 0f);
            terrain = Add<TerrainRenderer>("terrain");
            terrain.Ground = ground;
            terrain.NodeColor = NodeColor;
            terrain.Decorate = DecorateNode;
            Ground.Build(sim.Map);   // plateau heights first: everything placed after stands on them
            terrain.Build(sim.Map);
            BuildMountains(sim.Map);
            BuildForest(sim.Map);
            BuildPlateaus(sim.Map);
            BuildRiftsAndRuins(sim.Map);
            fog = Add<FogRenderer>("fog");

            // Belts and their items
            belts = Add<BeltRenderer>("belts");
            tileGrid = Add<TileGrid>("tile grid");
            enemyRoad = Add<EnemyRoad>("enemy road");
            foreach (var (_, x, y) in sim.Map.Rifts) enemyRoad.Rifts.Add(new Vector2(x, y));
            var b = content.TryGetValue("buildings", out var bt) ? JObject.Parse(bt) : new JObject();
            if (b["belt"]?["speed"] != null) belts.Speed = (float)b["belt"]["speed"];
            var colors = content.TryGetValue("items", out var it) ? JObject.Parse(it) : new JObject();
            foreach (var name in sim.ItemNames) belts.Looks.Add(ItemLook(name, Hex((string)colors[name]?["color"], Color.grey), hexTex));

            // Buildings
            buildings = Add<BuildingRenderer>("buildings");
            buildings.KindNames = sim.BuildingNames;
            float SizeOr(string kind, string old) => b[kind] != null ? Size(kind) : Size(old);
            // Every building fills its tiles exactly (Yassine, 2026-11-04 second batch: ten towers in a
            // row read as a wall, touching, no gap): the model's widest part is the tiles plus 5 percent.
            float Size(string kind) => (b[kind]?["tiles"] != null ? (float)b[kind]["tiles"] : kind == "hearthfire" ? 2f : 1f) * RenderSnapshot.TileSize * 1.05f;
            foreach (var (kind, file, tint) in BuildingModels)
            {
                string k = kind, f = file; var t = tint;
                // Level 1 is wooden (Yassine, 4 Nov afternoon): the stone models get a warm wood tint
                // until the building is upgraded to stone, then their own colours.
                bool stoneModel = StoneModel(k);
                buildings.Makers[k] = root => WorldKit.Model(root, "World/Hex/" + f, hexTex, stoneModel && !buildings.MakingStone ? WoodTint : t, Size(k));
            }
            // The outpost: the tent with a fence round it and a red flag (PICKS.md).
            buildings.Makers["outpost"] = root =>
            {
                var tent = WorldKit.Model(root, "World/Hex/tent", hexTex, Color.white, Size("outpost") * 0.6f);
                for (int i = 0; i < 4; i++)
                {
                    var side = new GameObject("fence").transform;
                    side.SetParent(root, false);
                    float a = i * 90f;
                    side.position = root.position + Quaternion.Euler(0, a, 0) * Vector3.forward * Size("outpost") * 0.45f;
                    side.rotation = Quaternion.Euler(0, a + 90f, 0);
                    WorldKit.Model(side, "World/Hex/fence_wood_straight", hexTex, Color.white, Size("outpost") * 0.8f);
                }
                var flag = new GameObject("flag").transform;
                flag.SetParent(root, false);
                flag.position = root.position + new Vector3(Size("outpost") * 0.35f, 0, Size("outpost") * 0.35f);
                WorldKit.Model(flag, "World/Hex/flag_red", hexTex, Color.white, 1.8f, true);
                return tent;
            };
            // A drill on woods is the lumber camp: the lumber mill. On any other node, the mine.
            buildings.Makers["belt_merge"] = root => MergeLook(root, hexTex, 1f, false);   // its arrows: ShowSplitters
            // The upgrade to stone: a dust burst and a sound where it stands.
            buildings.Upgraded = at =>
            {
                marks.Spawn(GroundMarks.Kind.DustRing, at, 1f, 5f, 0.6f, 0.4f, 0.3f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    marks.Spawn(GroundMarks.Kind.Chip, at + Vector3.up * 1.5f, 0.25f, 0.25f, 0.6f, 0f, 0.3f, new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * 2.5f);
                }
                Sounds?.PlayUi("place", new Vector2(at.x, at.z));
            };
            // The lumber camp and the mine (content splits the old "drill" in two; "drill" still works
            // for a day, picking the look from the node it stands nearest).
            buildings.Makers["lumber_camp"] = root => CampLook(root, hexTex, SizeOr("lumber_camp", "drill"));
            buildings.Makers["mine"] = root => WorldKit.Model(root, "World/Hex/building_mine_blue", hexTex, Color.white, SizeOr("mine", "drill"));
            buildings.Makers["drill"] = root =>
            {
                string near = null; float best = 9f;
                foreach (var n in sim.Map.Nodes)
                {
                    float d = (new Vector2(n.X, n.Y) - new Vector2(root.position.x, root.position.z)).sqrMagnitude;
                    if (d < best) { best = d; near = n.Kind; }
                }
                return buildings.Make(near == "woods" ? "lumber_camp" : "mine", root);
            };
            buildings.Makers["sawmill"] = root => WorkBenches.Sawmill(root, SizeOr("sawmill", "sawmill"));
            buildings.Makers["mason"] = root => WorkBenches.Mason(root, SizeOr("mason", "mason"));
            buildings.Makers["hearthfire"] = root => { hearth = new HearthLook(root, hexTex); return root.gameObject; };
            // A destroyed building becomes the destroyed model (F14), rubble that stays where it fell.
            buildings.Wreck = root => WorldKit.Model(root, "World/Hex/building_destroyed", hexTex, Color.white, 2.4f);
            buildings.Fallback = root => WorldKit.Box(root, root.position + Vector3.up * 0.75f, Quaternion.identity, new Vector3(2, 1.5f, 2), WorldKit.Toon(new Color(0.6f, 0.55f, 0.5f)));

            // Walls: the wood fence for the palisade, the stone wall, the gate piece
            walls = Add<WallRenderer>("walls");
            walls.KindNames = sim.WallNames;
            foreach (var (kind, file, length) in WallModels)
            {
                string f = file; float len = length;
                walls.Looks[kind] = new WallRenderer.Look { Piece = r => WorldKit.Model(r, "World/Hex/" + f, hexTex, Color.white, len), PieceLength = len };
            }

            walls.Looks["plank"] = new WallRenderer.Look { Piece = WorkBenches.PlankPiece, PieceLength = WorkBenches.PlankLength };

            // Any building or wall kind with no model is a bug: say so at start, then show a plain block.
            foreach (var kind in sim.BuildingNames)
                if (!buildings.Makers.ContainsKey(kind)) Debug.LogWarning("WorldGame: no model for building kind " + kind);
            foreach (var kind in sim.WallNames)
                if (!walls.Looks.ContainsKey(kind)) Debug.LogWarning("WorldGame: no model for wall kind " + kind);

            // Enemies: the KayKit skeletons baked into flipbooks (bats are a stand in until the Quaternius bat lands)
            crowd = Add<CrowdRenderer>("enemies");
            crowd.KindNames = sim.EnemyNames;
            var skel = Resources.Load<Texture2D>("Characters/skeleton_texture");
            foreach (var name in sim.EnemyNames) crowd.Looks.Add(EnemyLook(name, skel));
            // Our own units from the barracks: a second crowd, drawn from the snapshot's units.
            units = Add<CrowdRenderer>("units");
            units.UseUnits = true;
            foreach (var name in sim.UnitNames) units.Looks.Add(UnitLook(name));

            // Projectiles
            shots = Add<ProjectileRenderer>("projectiles");
            var arrowMesh = MeshOf("Props/arrow");
            foreach (var name in sim.ProjectileNames) shots.Looks.Add(ShotLook(name, arrowMesh));

            bars = Add<BarLayer>("health bars");
            bars.Kinds = EnemyBars(sim.EnemyNames);
            Sounds = Add<SoundPlayer>("sounds");
            Sounds.Setup(runner, rig, content);
            Sounds.GroundAt = enemyRoad.GroundAt;
            hits = Add<HitEffects>("hits");
            // A hit is a short pale flash on the body, not a wide ring (rings from several hits
            // overlapped into shapes that read as question marks).
            hits.Color = new Color(1f, 0.95f, 0.8f, 0.95f); hits.Size = 0.11f; hits.Reach = 0.55f; hits.Life = 0.18f;
            planks = Add<HitEffects>("plank bits");
            planks.Color = new Color(0.55f, 0.36f, 0.2f, 1f); planks.Size = 0.22f; planks.Reach = 1.6f; planks.Fall = 0.8f; planks.Life = 0.7f;
            marks = Add<GroundMarks>("ground marks");
            if (crowd != null) crowd.Marks = marks;
            if (shots != null) shots.Marks = marks;
            bolts = Add<BoltRenderer>("lightning");
            towers = new TowerMotion(marks, transform);
            booms = Add<HitEffects>("fire bursts");
            booms.Color = new Color(1f, 0.55f, 0.12f, 0.9f); booms.Size = 0.4f; booms.Reach = 1.6f; booms.Life = 0.4f;
            frosts = Add<HitEffects>("frost bursts");
            frosts.Color = new Color(0.65f, 0.9f, 1f, 0.9f); frosts.Size = 0.32f; frosts.Reach = 1.3f; frosts.Life = 0.45f;
            dusts = Add<HitEffects>("rock dust");
            dusts.Color = new Color(0.55f, 0.5f, 0.45f, 0.85f); dusts.Size = 0.5f; dusts.Reach = 2.2f; dusts.Fall = 0.6f; dusts.Life = 0.6f;
            tinks = Add<HitEffects>("tinks");
            tinks.Color = new Color(0.85f, 0.88f, 0.92f, 1f); tinks.Size = 0.08f; tinks.Reach = 0.45f; tinks.Life = 0.15f;
            burns = Add<HitEffects>("sun burns");
            burns.Color = new Color(1f, 0.55f, 0.15f, 0.9f); burns.Size = 0.25f; burns.Reach = 0.8f; burns.Life = 1.2f;
            HeroLook.NodeNear = (x, y) =>
            {
                (string, Vector2)? best = null; float bd = 16f;
                foreach (var n in sim.Map.Nodes) { float d = (n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y); if (d < bd) { bd = d; best = (n.Kind, new Vector2(n.X, n.Y)); } }
                return best;
            };
            hero = new HeroLook(transform, HeroScale);
            // The feel layer's lookups (World/Core/FeelHooks.cs).
            FeelHooks.Reset();
            FeelHooks.SetPortals(portalPlanes);
            FeelHooks.hero = () => hero?.Root;
            FeelHooks.building = id => buildings.Find(id);
            FeelHooks.node = id => nodeRoots.TryGetValue(id, out var t) ? t : null;
            FeelHooks.nodeLeft = id => nodeIndex.TryGetValue(id, out var i) && i < runner.Cur.NodeCount ? runner.Cur.NodeLeft[i] : 0f;
            FeelHooks.nodeKind = id => nodeIndex.TryGetValue(id, out var i) ? nodeLooks[i].Kind : null;
            FeelHooks.worksiteKinds = new HashSet<string>();
            FeelHooks.storeKinds = new HashSet<string>();
            foreach (var name in sim.BuildingNames)
            {
                var role = (string)b[name]?["kind"];
                if (role is "extractor" or "refiner") FeelHooks.worksiteKinds.Add(name);
                if (role is "tower" or "storehouse") FeelHooks.storeKinds.Add(name);
            }
            FeelHooks.towerRoof = id => towers != null ? towers.RoofOf(id) : 0f;
            FeelHooks.itemNames = runner.Sim.ItemNames;
            FeelHooks.itemLooks = belts.Looks;
            FeelHooks.RaiseRunStarted();

            Debug.Log($"WorldGame: {sim.ItemNames.Count} item looks, {crowd.Looks.Count} enemy looks, {shots.Looks.Count} projectile looks");
        }

        T Add<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        // In the browser the page address can set the camera, for hidden screenshots:
        // index.html?at=10_-5&zoom=20 looks at sim point (10, -5) from 20 metres.
        static void ReadAddress(CameraRig rig)
        {
            var url = Application.absoluteURL;
            int q = url.IndexOf('?');
            if (q < 0) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var pair in url.Substring(q + 1).Split('&'))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] == "nofog" && kv[1] == "1") FogRenderer.Off = true;
                if (kv[0] == "zoom" && float.TryParse(kv[1], System.Globalization.NumberStyles.Float, inv, out var z)) rig.Jump(rig.Focus, z);
                if (kv[0] == "at")
                {
                    var xy = kv[1].Split('_');
                    if (xy.Length == 2 && float.TryParse(xy[0], System.Globalization.NumberStyles.Float, inv, out var x) && float.TryParse(xy[1], System.Globalization.NumberStyles.Float, inv, out var y))
                        rig.Jump(new Vector3(x, 0, y), rig.Distance);
                        rig.Locked = false;
                        Follow = false;   // an address camera spot wins over the playtest camera
                }
            }
        }

        public static Color Hex(string h, Color fallback) => h != null && ColorUtility.TryParseHtmlString(h, out var c) ? c : fallback;

        static Color NodeColor(string kind) => kind switch
        {
            "woods" => new Color(0.24f, 0.36f, 0.16f),
            "quarry" => new Color(0.5f, 0.5f, 0.48f),
            "iron" => new Color(0.48f, 0.3f, 0.2f),
            "coal" => new Color(0.18f, 0.18f, 0.2f),
            "copper" => new Color(0.7f, 0.42f, 0.24f),
            "lapis" => new Color(0.18f, 0.32f, 0.7f),
            "silver" => new Color(0.75f, 0.77f, 0.8f),
            _ => new Color(0.4f, 0.32f, 0.22f),
        };

        // A node is a small cluster inside its real radius: three trees or three rocks about 2.5 m
        // across, no disc. It thins as the node is used: 3 pieces above two thirds left, 2 above one
        // third, 1 below, then a stump or gravel when dry. Purity (0.5, 1, 2) makes the cluster a
        // little smaller or bigger.
        ModelStamp[] treeStamps;
        // One boulder stamp per rock kind, made at 1 m and scaled per node: grey for stone, the
        // ore's own colour for the rest.
        readonly Dictionary<string, ModelStamp> boulderStamps = new Dictionary<string, ModelStamp>();
        ModelStamp BoulderStamp(string kind)
        {
            if (boulderStamps.TryGetValue(kind, out var st)) return st;
            var tint = kind == "quarry" ? Color.white : Color.Lerp(NodeColor(kind), Color.white, 0.25f) * 1.4f;
            st = new ModelStamp(kind == "quarry" ? "World/Hex/rock_single_D" : "World/Hex/rock_single_E", hexTex, tint, 1f);
            boulderStamps[kind] = st;
            return st;
        }
        readonly HashSet<int> woodsIds = new HashSet<int>();
        readonly Dictionary<int, float> nodeRadius = new Dictionary<int, float>();
        sealed class NodeLook { public int SimId; public bool Woods, Boulder, Known = true; public string Kind; public Vector3 Pos; public Quaternion Rot; public float Scale = 1f; public GameObject Root; public GameObject[] Pieces; public GameObject Dry; public int Shown = -1; }
        int nodeFog = -1;
        readonly List<NodeLook> nodeLooks = new List<NodeLook>();
        readonly Dictionary<int, Transform> nodeRoots = new Dictionary<int, Transform>();
        // A node's sim id to its place in nodeLooks, which is also its place in the snapshot's NodeLeft.
        readonly Dictionary<int, int> nodeIndex = new Dictionary<int, int>();

        void DecorateNode(NodeView n, Transform root)
        {
            var rng = new System.Random(n.Id.GetHashCode());
            bool woods = n.Kind == "woods";
            float scale = n.Purity <= 0.5f ? 0.85f : n.Purity >= 2f ? 1.2f : 1f;
            float spread = Mathf.Min(0.95f * scale, n.Radius * 0.4f);
            if (woods && n.SimId != 0) woodsIds.Add(n.SimId);
            if (n.SimId != 0) nodeIndex[n.SimId] = nodeLooks.Count;
            if (woods)
            {
                // One big tree per node, drawn instanced in ShowNodes (thousands on the wooded maps):
                // no GameObject per tree.
                nodeLooks.Add(new NodeLook { SimId = n.SimId, Kind = n.Kind, Woods = true, Root = root.gameObject, Pos = root.position, Rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), Scale = scale });
                if (n.SimId != 0) nodeRoots[n.SimId] = root;
                return;
            }
            // A rock node is one big boulder, tree sized (about the node's radius), drawn instanced in
            // ShowNodes through three sizes by the stone left; no heaps of small rocks (Yassine).
            if (n.SimId != 0) { nodeRoots[n.SimId] = root; nodeRadius[n.SimId] = Mathf.Clamp(n.Radius, 0.8f, 1.2f); }
            nodeLooks.Add(new NodeLook { SimId = n.SimId, Woods = false, Boulder = true, Kind = n.Kind, Root = root.gameObject, Pos = root.position, Rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), Scale = Mathf.Clamp(n.Radius, 0.8f, 1.2f) * 2f });   // tree sized: a 2.5 m ore node gets a 2.4 m boulder, not 5 m
            return;
        }

        // Splitters: the small crate (P4) on the belt with a belt stub at each opening, like the bar icon.
        Transform splitterRoot;
        int splitterVersion = int.MinValue;
        // The belt merge (the fork mirrored): a full tile at belt height, the crate on top,
        // arrows pointing in on north, east and west and out on south (at rotation 0; the root is
        // turned with the building). One builder for the world and the bar icon.
        public static GameObject MergeLook(Transform root, Texture hexTex, float scale = 1f, bool arrows = true)
        {
            var go = new GameObject("belt merge");
            go.transform.SetParent(root, false);
            go.transform.localScale = Vector3.one * scale;
            var t = go.transform;
            var frame = WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f));
            var plate = WorldKit.Toon(new Color(0.45f, 0.4f, 0.33f));
            var inArrow = WorldKit.Flat(new Color(0.9f, 0.25f, 0.2f, 0.95f));
            var outArrow = WorldKit.Flat(new Color(0.3f, 0.6f, 1f, 0.95f));
            float top = BeltRenderer.Top;
            void Box(Vector3 local, Quaternion rot, Vector3 size, Material m)
            {
                var b = WorldKit.Box(t, Vector3.zero, Quaternion.identity, size, m).transform;
                b.localPosition = local; b.localRotation = rot; b.localScale = size;
            }
            // Low, so the items sliding across it stay in sight; the crate stands in a corner, out of their way.
            Box(Vector3.up * (top / 2f - 0.02f), Quaternion.identity, new Vector3(2.02f, top - 0.04f, 2.02f), frame);
            Box(Vector3.up * (top - 0.04f), Quaternion.identity, new Vector3(1.84f, 0.02f, 1.84f), plate);
            var crate = new GameObject("crate").transform;
            crate.SetParent(t, false);
            crate.localPosition = new Vector3(0.62f, top - 0.03f, 0.62f);
            WorldKit.Model(crate, "World/Hex/crate_A_small", hexTex, Color.white, 0.46f * scale);
            // Chevrons: on a taking side pointing in (red, like a building's input), on the giving side out (blue).
            if (arrows) foreach (var (dir, inward) in new[] { (Vector3.forward, true), (Vector3.right, true), (Vector3.left, true), (Vector3.back, false) })
            {
                var point = inward ? -dir : dir;
                var rot = Quaternion.LookRotation(point);
                var tip = dir * 0.8f + point * 0.12f + Vector3.up * (top + 0.05f);
                foreach (float sgn in new[] { -1f, 1f })
                    Box(tip - point * 0.16f + rot * Vector3.right * (sgn * 0.16f), rot * Quaternion.Euler(0, sgn * -45f, 0), new Vector3(0.12f, 0.02f, 0.48f), inward ? inArrow : outArrow);
            }
            return go;
        }

        // Forks: a low plate filling its tile (belts stop at its edge, items slide across it), a small
        // crate in one corner.
        // A small faint arrow on each free side of a fork, pointing out (it could split that way), and on
        // each free taking side of a merge, pointing in. A side with a belt, fork or building beside it
        // has no arrow: the belt itself shows the link (Yassine, 5 Nov).
        int splitterBelts = int.MinValue;
        Material forkFrame, forkPlate, forkFree;
        int splitterBuildings = int.MinValue;
        void ShowSplitters(RenderSnapshot s)
        {
            if (s.SplitterVersion == splitterVersion && s.BeltVersion == splitterBelts && s.BuildingVersion == splitterBuildings && splitterRoot != null) return;
            splitterVersion = s.SplitterVersion; splitterBelts = s.BeltVersion; splitterBuildings = s.BuildingVersion;
            if (splitterRoot != null) Destroy(splitterRoot.gameObject);
            splitterRoot = new GameObject("splitters").transform;
            splitterRoot.SetParent(transform, false);
            forkFrame ??= WorldKit.Toon(new Color(0.3f, 0.26f, 0.22f));
            forkPlate ??= WorldKit.Toon(new Color(0.45f, 0.4f, 0.33f));
            forkFree ??= WorldKit.Flat(new Color(1f, 1f, 1f, 0.45f));
            // Every tile with something on it. A centre on even numbers is the 2 by 2 core: its four tiles.
            float tile = RenderSnapshot.TileSize;
            var taken = new HashSet<Vector2Int>();
            void Take(float x, float y)
            {
                int cx = Mathf.RoundToInt(x), cy = Mathf.RoundToInt(y);
                bool wideX = cx % 2 == 0, wideY = cy % 2 == 0;
                for (int dx = wideX ? -1 : 0; dx <= (wideX ? 1 : 0); dx += 2)
                    for (int dy = wideY ? -1 : 0; dy <= (wideY ? 1 : 0); dy += 2)
                        taken.Add(new Vector2Int(cx + dx, cy + dy));
            }
            for (int b = 0; b < s.BeltCount; b++) Take(s.BeltPosX[b], s.BeltPosY[b]);
            for (int b = 0; b < s.BuildingCount; b++) Take(s.BuildingX[b], s.BuildingY[b]);
            for (int b = 0; b < s.SplitterCount; b++) Take(s.SplitterX[b], s.SplitterY[b]);
            Take(s.HearthX, s.HearthY);
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };   // 0 north, 1 east, 2 south, 3 west
            bool Free(float x, float y, int side) => !taken.Contains(new Vector2Int(Mathf.RoundToInt(x + sides[side].x * tile), Mathf.RoundToInt(y + sides[side].z * tile)));
            for (int i = 0; i < s.SplitterCount; i++)
            {
                float sx = s.SplitterX[i], sy = s.SplitterY[i];
                var at = WorldKit.ToWorld(sx, sy);
                float h = BeltRenderer.Top - 0.04f;   // low: items slide across it in plain sight
                WorldKit.Box(splitterRoot, at + Vector3.up * (h / 2f), Quaternion.identity, new Vector3(2f, h, 2f), forkFrame);
                WorldKit.Box(splitterRoot, at + Vector3.up * (h + 0.01f), Quaternion.identity, new Vector3(1.8f, 0.02f, 1.8f), forkPlate);
                var crate = new GameObject("splitter").transform;
                crate.SetParent(splitterRoot, false);
                crate.position = at + new Vector3(0.62f, h + 0.02f, 0.62f);   // in a corner, out of the items' way
                WorldKit.Model(crate, "World/Hex/crate_A_small", hexTex, Color.white, 0.46f);
                for (int k = 0; k < 4; k++)
                    if (Free(sx, sy, k)) Chevron(splitterRoot, at + Vector3.up * (h + 0.03f), sides[k], false, forkFree);
            }
            // A merge at rotation 0 takes on north, east and west; rotation turns it clockwise.
            int merge = -1;
            if (buildings.KindNames != null) for (int k = 0; k < buildings.KindNames.Count; k++) if (buildings.KindNames[k] == "belt_merge") merge = k;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (s.BuildingKind[i] != merge || merge < 0) continue;
                int turn = Mathf.RoundToInt(s.BuildingRotation[i] / 90f);
                var at = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                foreach (int local in new[] { 0, 1, 3 })
                {
                    int side = (local + turn + 4) % 4;
                    if (Free(s.BuildingX[i], s.BuildingY[i], side)) Chevron(splitterRoot, at + Vector3.up * (BeltRenderer.Top + 0.01f), sides[side], true, forkFree);
                }
            }
        }

        // A small chevron lying on top of a fork or merge near one side: pointing out of that side, or in.
        static void Chevron(Transform parent, Vector3 centre, Vector3 side, bool inward, Material m)
        {
            var point = inward ? -side : side;
            var rot = Quaternion.LookRotation(point);
            var tip = centre + side * 0.74f + point * 0.1f;
            foreach (float sgn in new[] { -1f, 1f })
                WorldKit.Box(parent, tip - point * 0.12f + rot * Vector3.right * (sgn * 0.12f), rot * Quaternion.Euler(0, sgn * -45f, 0), new Vector3(0.09f, 0.02f, 0.36f), m);
        }

        // Socket notches on the building the UI is looking at (selected or hovered in build mode):
        // a green notch with an arrow pointing in for each input, an orange one pointing out for each
        // output, dimmer when a belt already uses it. Drawn for 0.4 s after the UI last asked.
        InstancedBatch notchIn, notchOut, notchUsed, arrowIn, arrowOut;
        // Set by MainBoot: true while the belt tool is in hand (every building shows its sockets).
        public static System.Func<bool> AllSockets;
        readonly List<UiSocket> socketScratch = new List<UiSocket>();
        readonly List<int> socketGone = new List<int>();
        void ShowSockets()
        {
            var ui = UiGameBridge.Current;
            if (ui == null) return;
            if (notchIn == null)
            {
                var cube = WorldKit.Primitive(PrimitiveType.Cube);
                notchIn = new InstancedBatch(cube, WorldKit.Flat(new Color(0.35f, 0.85f, 0.35f, 0.95f)), false);
                notchOut = new InstancedBatch(cube, WorldKit.Flat(new Color(1f, 0.6f, 0.15f, 0.95f)), false);
                notchUsed = new InstancedBatch(cube, WorldKit.Flat(new Color(0.5f, 0.5f, 0.5f, 0.7f)), false);
                arrowIn = new InstancedBatch(cube, WorldKit.Flat(new Color(0.75f, 1f, 0.75f, 1f)), false);
                arrowOut = new InstancedBatch(cube, WorldKit.Flat(new Color(1f, 0.85f, 0.6f, 1f)), false);
            }
            notchIn.Clear(); notchOut.Clear(); notchUsed.Clear(); arrowIn.Clear(); arrowOut.Clear();
            socketGone.Clear();
            float now = Time.unscaledTime;
            foreach (var kv in UiGameBridge.Asked)
            {
                if (now - kv.Value > 0.4f) { socketGone.Add(kv.Key); continue; }
                if (!ui.SocketsOf(kv.Key, socketScratch)) continue;
                foreach (var k in socketScratch)
                {
                    // side in degrees, 0 east and 90 north: the outward direction on the ground.
                    float a = k.side * Mathf.Deg2Rad;
                    var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var at = WorldKit.ToWorld(k.pos.x, k.pos.y, 0.35f);
                    var turn = Quaternion.LookRotation(outward);
                    (k.free ? (k.input ? notchIn : notchOut) : notchUsed).Add(Matrix4x4.TRS(at, turn, new Vector3(0.7f, 0.25f, 0.35f)));
                    if (!k.free) continue;
                    // The arrow: two thin bars making a chevron, pointing in or out.
                    var dir = k.input ? -outward : outward;
                    var tip = at + outward * (k.input ? 0.1f : 0.55f) + Vector3.up * 0.15f;
                    var batch = k.input ? arrowIn : arrowOut;
                    foreach (var sgn in new[] { -1f, 1f })
                    {
                        var arm = Quaternion.LookRotation(dir) * Quaternion.Euler(0, sgn * 40f, 0);
                        batch.Add(Matrix4x4.TRS(tip - arm * Vector3.forward * 0.18f, arm, new Vector3(0.07f, 0.07f, 0.36f)));
                    }
                }
            }
            foreach (var id in socketGone) UiGameBridge.Asked.Remove(id);
            // With the belt tool in hand, every building on screen shows its ins and outs; the
            // answers are cached, so asking every frame costs one sim question per building per 0.5 s.
            if (AllSockets != null && AllSockets())
            {
                var s = runner.Cur;
                var view = WorldKit.GroundRect(rig.Cam);
                for (int i = 0; i < s.BuildingCount; i++)
                    if (view.Contains(new Vector2(s.BuildingX[i], s.BuildingY[i])) && !s.BuildingWrecked[i]) ui.TrySockets(s.BuildingId[i], socketScratch);
            }
            notchIn.Draw(); notchOut.Draw(); notchUsed.Draw(); arrowIn.Draw(); arrowOut.Draw();
        }

        // Mountains and forest, drawn from the sim's own blocking grid (MapView.GridTerrain, 2 m cells):
        // one rock per rock cell and one tree group per forest cell, each fitting its cell, nothing
        // beyond the cell's edge. What you see is exactly what blocks. A cell with rock on all four
        // sides gets a tall peak, an edge cell a low rock, so a ridge reads as a ridge from above.
        // The rocks are drawn instanced with no game object each, so a phone does not carry hundreds
        // of objects. Mountains are landmarks: always drawn, dimmed and over the fog sheet until seen,
        // so the valley's shape shows from the first second (Yassine).
        struct Rock { public int Look; public Matrix4x4 Place; public float X, Z; public bool Seen; }
        readonly List<Rock> rocks = new List<Rock>();
        readonly List<InstancedBatch> rockBatches = new List<InstancedBatch>();
        readonly List<Material> mountainMats = new List<Material>();
        int mountainSeason = -1, rockFog = -1;
        Material rockDim;
        const float RockDimming = 0.5f;
        const int AfterFog = 3060;   // WorldFog draws at Transparent+50 (3050)
        static readonly Color RockGrey = new Color(0.72f, 0.7f, 0.68f), Snowy = new Color(0.88f, 0.9f, 0.95f);

        static Mesh RockMesh(string file)
        {
            var prefab = ArtTable.Model(file) ?? Resources.Load<GameObject>("World/Hex/" + file) ?? Resources.Load<GameObject>("HexFull/" + file);
            var mesh = prefab != null ? prefab.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
            if (mesh == null) Debug.LogWarning("missing rock model " + file);
            return mesh;
        }

        void BuildMountains(MapView map)
        {
            mountainMats.Clear(); mountainSeason = -1; rockFog = -1;
            rocks.Clear(); rockBatches.Clear();
            tall.Clear(); tallFog = -1;
            if (map.GridCell <= 0f) return;
            var mat = WorldKit.Toon(RockGrey, hexTex, 3f);
            mountainMats.Add(mat);
            rockDim = WorldKit.Toon(RockGrey * RockDimming, hexTex, 3f);
            rockDim.renderQueue = AfterFog;
            var files = new[] { "mountain_A", "mountain_C", "rock_single_D" };
            foreach (var file in files) rockBatches.Add(new InstancedBatch(RockMesh(file), mat, true));
            foreach (var batch in rockBatches.ToArray()) rockBatches.Add(new InstancedBatch(batch.Mesh, rockDim, false));
            var rng = new System.Random(7);
            int w = map.GridWidth, h = map.GridHeight;
            float c = map.GridCell;
            bool IsRock(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && map.GridTerrain[y * w + x] == 3;
            // How many cells to the nearest open ground, so a ridge climbs toward its spine.
            var depth = new int[w * h];
            for (int i = 0; i < w * h; i++) depth[i] = map.GridTerrain[i] == 3 ? int.MaxValue : 0;
            for (int round = 1; round < 12; round++)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (depth[y * w + x] != int.MaxValue) continue;
                        bool next = false;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx >= 0 && ny >= 0 && nx < w && ny < h && depth[ny * w + nx] != int.MaxValue && depth[ny * w + nx] < round) next = true;
                            }
                        if (next) depth[y * w + x] = round;
                    }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!IsRock(x, y)) continue;
                    bool inner = IsRock(x - 1, y) && IsRock(x + 1, y) && IsRock(x, y - 1) && IsRock(x, y + 1);
                    int deep = Mathf.Min(depth[y * w + x], 8);
                    var turn = Quaternion.Euler(0, rng.Next(4) * 90f, 0);
                    int look = inner ? (rng.NextDouble() < 0.5 ? 0 : 1) : 2;
                    var mesh = rockBatches[look].Mesh;
                    if (mesh == null) continue;
                    // Footprint = the cell (a little over, so neighbours touch with no gap of grass).
                    var b = mesh.bounds;
                    float fit = c * 1.05f / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
                    // The small rocks keep their own shape, a little uneven: stretched, they read as columns.
                    var scale = new Vector3(fit, fit * (1f + (float)rng.NextDouble() * 0.2f), fit);
                    var at = WorldKit.ToWorld(map.GridOriginX + (x + 0.5f) * c, map.GridOriginY + (y + 0.5f) * c);
                    var seat = turn * Vector3.Scale(scale, new Vector3(-b.center.x, -b.min.y, -b.center.z));
                    rocks.Add(new Rock { Look = look, Place = Matrix4x4.TRS(at + seat, turn, scale), X = at.x, Z = at.z });
                    // From just behind the valley's edge, one peak on a staggered grid of three cells,
                    // climbing toward the spine. Its footprint stays inside the ridge: 1.5 cells each way.
                    if (deep < 2 || (x + y / 3) % 3 != 0 || y % 3 != 0) continue;
                    var peak = rockBatches[rng.NextDouble() < 0.5 ? 0 : 1];
                    if (peak.Mesh == null) continue;
                    var pb = peak.Mesh.bounds;
                    float wide = c * 3f / Mathf.Max(0.001f, Mathf.Max(pb.size.x, pb.size.z));
                    var peakScale = new Vector3(wide, wide * (0.9f + deep * 0.15f + (float)rng.NextDouble() * 0.3f), wide);
                    var peakTurn = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    var peakSeat = peakTurn * Vector3.Scale(peakScale, new Vector3(-pb.center.x, -pb.min.y, -pb.center.z));
                    rocks.Add(new Rock { Look = rockBatches.IndexOf(peak), Place = Matrix4x4.TRS(at + peakSeat, peakTurn, peakScale), X = at.x, Z = at.z });
                }
        }

        // Every frame: the rocks near the screen, normal once seen, dimmed over the fog before that.
        void DrawRocks(RenderSnapshot s)
        {
            if (rocks.Count == 0) return;
            if (s.FogVersion != rockFog)
            {
                rockFog = s.FogVersion;
                for (int i = 0; i < rocks.Count; i++)
                {
                    var r = rocks[i];
                    r.Seen = FogRenderer.Off || FogRenderer.Known(s, r.X, r.Z);
                    rocks[i] = r;
                }
            }
            var view = WorldKit.GroundRect(rig != null ? rig.Cam : null, 12f);
            foreach (var b in rockBatches) b.Clear();
            foreach (var r in rocks)
                if (view.Contains(new Vector2(r.X, r.Z))) rockBatches[r.Seen ? r.Look : r.Look + 3].Add(r.Place);
            foreach (var b in rockBatches) b.Draw();
        }

        void BuildForest(MapView map)
        {
            if (map.GridCell <= 0f) return;
            Transform parent = null;
            var rng = new System.Random(11);
            int w = map.GridWidth, h = map.GridHeight;
            float c = map.GridCell;
            string[] models = { "Hex/tree_single_A", "Hex/tree_single_B", "World/Hex/trees_B_large", "World/Hex/trees_A_medium" };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (map.GridTerrain[y * w + x] != 4) continue;
                    if (parent == null) { parent = new GameObject("forest").transform; parent.SetParent(transform, false); }
                    var t = new GameObject("trees").transform;
                    t.SetParent(parent, false);
                    t.position = WorldKit.ToWorld(map.GridOriginX + (x + 0.5f) * c, map.GridOriginY + (y + 0.5f) * c);
                    t.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    int k = rng.Next(models.Length);
                    // Measured across, so the crown never spreads past the cell.
                    WorldKit.Model(t, models[k], hexTex, new Color(0.75f, 0.85f, 0.75f), c * 1.05f);
                    tall.Add(t);
                }
        }

        // Plateaus: the raised top (the polygon at PlateauHeight), a rock cliff down every edge
        // except the ramps, and a sloped ramp from each ramp segment out to the plain.
        void BuildPlateaus(MapView map)
        {
            if (map.Plateaus.Count == 0) return;
            var top = WorldKit.Toon(new Color(0.46f, 0.62f, 0.3f), null, 0f);
            var cliff = WorldKit.Toon(new Color(0.44f, 0.4f, 0.36f), null, 2f);
            var ramp = WorldKit.Toon(new Color(0.58f, 0.48f, 0.33f), null, 0f);
            float H = Ground.PlateauHeight;
            foreach (var (poly, ramps) in map.Plateaus)
            {
                if (poly.Count < 3) continue;
                // The top: the polygon cut into triangles (ear clipping, works for any simple shape).
                var verts = new List<Vector3>();
                foreach (var (x, y) in poly) verts.Add(new Vector3(x, H, y));
                AddMesh("plateau top", verts, Triangulate(poly), top);
                // The cliff: one wall per edge, from the top down to the plain, skipping ramp stretches.
                for (int i = 0; i < poly.Count; i++)
                {
                    var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                    if (OnRamp(ramps, a, b)) continue;
                    var wall = new List<Vector3> { new Vector3(a.x, H, a.y), new Vector3(b.x, H, b.y), new Vector3(b.x, -0.05f, b.y), new Vector3(a.x, -0.05f, a.y) };
                    AddMesh("cliff", wall, new List<int> { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, cliff);
                }
                foreach (var (ax, ay, bx, by) in ramps)
                {
                    var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
                    var along = (b - a).normalized;
                    var outward = new Vector2(-along.y, along.x);
                    var mid = (a + b) / 2f;
                    if (Ground.Inside(poly, mid.x + outward.x * 0.5f, mid.y + outward.y * 0.5f)) outward = -outward;
                    var a2 = a + outward * Ground.RampLength; var b2 = b + outward * Ground.RampLength;
                    var slope = new List<Vector3> { new Vector3(a.x, H + 0.02f, a.y), new Vector3(b.x, H + 0.02f, b.y), new Vector3(b2.x, 0.02f, b2.y), new Vector3(a2.x, 0.02f, a2.y) };
                    AddMesh("ramp", slope, new List<int> { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, ramp);
                }
            }
        }

        static bool OnRamp(List<(float ax, float ay, float bx, float by)> ramps, (float x, float y) a, (float x, float y) b)
        {
            // An edge is a ramp's when the ramp's middle lies on it.
            foreach (var (ax, ay, bx, by) in ramps)
            {
                var m = new Vector2((ax + bx) / 2f, (ay + by) / 2f);
                var p = new Vector2(a.x, a.y); var q = new Vector2(b.x, b.y);
                var d = q - p;
                float t = Mathf.Clamp01(Vector2.Dot(m - p, d) / Mathf.Max(0.0001f, d.sqrMagnitude));
                if (Vector2.Distance(p + d * t, m) < 0.5f) return true;
            }
            return false;
        }

        void AddMesh(string name, List<Vector3> verts, List<int> tris, Material mat)
        {
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // Ear clipping: triangles for a simple polygon, either winding, facing up.
        static List<int> Triangulate(List<(float x, float y)> poly)
        {
            var idx = new List<int>();
            for (int i = 0; i < poly.Count; i++) idx.Add(i);
            float area = 0;
            for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; area += a.x * b.y - b.x * a.y; }
            bool ccw = area > 0;
            var tris = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
                    var a = poly[i0]; var b = poly[i1]; var c = poly[i2];
                    float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (ccw ? cross <= 0 : cross >= 0) continue;
                    bool ear = true;
                    foreach (int j in idx)
                    {
                        if (j == i0 || j == i1 || j == i2) continue;
                        if (InTriangle(poly[j], a, b, c)) { ear = false; break; }
                    }
                    if (!ear) continue;
                    // Facing up in Unity (x, height, y): clockwise seen from above.
                    if (ccw) { tris.Add(i0); tris.Add(i2); tris.Add(i1); } else { tris.Add(i0); tris.Add(i1); tris.Add(i2); }
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) { if (ccw) { tris.Add(idx[0]); tris.Add(idx[2]); tris.Add(idx[1]); } else { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); } }
            return tris;
        }

        static bool InTriangle((float x, float y) p, (float x, float y) a, (float x, float y) b, (float x, float y) c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static bool Inside(List<(float x, float y)> poly, float px, float py)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > py) != (poly[j].y > py) && px < (poly[j].x - poly[i].x) * (py - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }

        // Ridges and forest are taller than the fog sheet: each piece shows only once its spot is seen.
        readonly List<Transform> tall = new List<Transform>();
        int tallFog = -1;
        void ShowTall(RenderSnapshot s)
        {
            if (tall.Count == 0 || s.FogVersion == tallFog) return;
            tallFog = s.FogVersion;
            foreach (var t in tall)
            {
                bool seen = FogRenderer.Off || FogRenderer.Known(s, t.position.x, t.position.z);
                if (t.gameObject.activeSelf != seen) t.gameObject.SetActive(seen);
            }
        }

        void ShowMountains(RenderSnapshot s)
        {
            ShowTall(s);
            DrawRocks(s);
            if (mountainMats.Count == 0 || s.Season == mountainSeason) return;   // (tall pieces handled above)
            mountainSeason = s.Season;
            var c = s.Season == 1 ? Snowy : RockGrey;   // winter: snow over the ridges
            foreach (var m in mountainMats) if (m != null && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (rockDim != null) rockDim.SetColor("_BaseColor", c * RockDimming);
        }

        // Rifts: a wide portal facing the core, a stone arch with a dark tear and a glowing pool at its
        // foot, grey and empty once closed;
        // shown once their spot is seen (or an outpost sees them). Ruins: rubble, dark once looted.
        readonly List<(GameObject root, Material glow, GameObject tear, float x, float y)> riftLooks = new List<(GameObject, Material, GameObject, float, float)>();
        readonly List<PortalPlane> portalPlanes = new List<PortalPlane>();
        readonly List<(GameObject root, float x, float y, bool looted)> ruinLooks = new List<(GameObject, float, float, bool)>();
        void BuildRiftsAndRuins(MapView map)
        {
            riftLooks.Clear(); ruinLooks.Clear(); portalPlanes.Clear();
            var core = new Vector2(runner.Cur.HearthX, runner.Cur.HearthY);
            foreach (var (id, x, y) in map.Rifts)
            {
                var root = new GameObject("rift " + id).transform;
                root.SetParent(transform, false);
                root.position = WorldKit.ToWorld(x, y);
                // It faces the core in a straight line.
                var toCore = (core - new Vector2(x, y)).normalized;
                var way = new Vector3(toCore.x, 0f, toCore.y);
                if (way == Vector3.zero) way = Vector3.back;
                root.rotation = Quaternion.LookRotation(way);
                var tear = PortalLook.Make(root);
                var glow = WorldKit.Toon(new Color(0.45f, 0.15f, 0.6f), null, 0f, new Color(0.6f, 0.2f, 0.9f));
                WorldKit.Box(root, root.TransformPoint(0f, 0.06f, 0.5f), root.rotation, new Vector3(PortalLook.Width - 1f, 0.05f, 3f), glow, PrimitiveType.Cylinder);
                riftLooks.Add((root.gameObject, glow, tear, x, y));
                portalPlanes.Add(new PortalPlane { Centre = root.position, Out = way, Width = PortalLook.Width, Height = PortalLook.Height });
            }
            foreach (var (id, x, y) in map.Ruins)
            {
                var root = new GameObject("ruin " + id).transform;
                root.SetParent(transform, false);
                root.position = WorldKit.ToWorld(x, y);
                WorldKit.Model(root, "World/Hex/rubble_large", null, new Color(0.62f, 0.58f, 0.54f), 3f);   // plain stone grey: the dungeon kit has no texture in the table
                ruinLooks.Add((root.gameObject, x, y, false));
            }
        }

        int riftFog = -1;
        bool portalClosed;
        void ShowRiftsAndRuins(RenderSnapshot s)
        {
            for (int i = 0; i < riftLooks.Count; i++)
            {
                var (root, glow, tear, x, y) = riftLooks[i];
                bool seen = FogRenderer.Off || FogRenderer.Known(s, x, y) || (i < s.RiftCount && s.RiftVisible[i]);
                if (root.activeSelf != seen) root.SetActive(seen);
                bool open = i >= s.RiftCount || s.RiftOpen[i];
                if (tear.activeSelf != open) { tear.SetActive(open); portalClosed = true; }
                // A dark violet pool that breathes, not a flat sticker: low base, a soft glow pulse.
                float pulse = open ? 0.25f + 0.15f * Mathf.Sin(Time.time * 2.5f + i) : 0f;
                glow.SetColor("_EmissionColor", open ? new Color(0.55f, 0.2f, 0.85f) * pulse : Color.black);
                glow.SetColor("_BaseColor", open ? new Color(0.22f, 0.08f, 0.3f) : new Color(0.32f, 0.32f, 0.32f));
            }
            if (portalClosed)
            {
                // Feel's list holds the open portals only.
                portalClosed = false;
                var open = new List<PortalPlane>();
                for (int i = 0; i < riftLooks.Count; i++) if (riftLooks[i].tear.activeSelf) open.Add(portalPlanes[i]);
                FeelHooks.SetPortals(open);
            }
            if (s.FogVersion == riftFog) return;
            riftFog = s.FogVersion;
            foreach (var (root, x, y, _) in ruinLooks)
            {
                bool seen = FogRenderer.Off || FogRenderer.Known(s, x, y);
                if (root.activeSelf != seen) root.SetActive(seen);
            }
        }

        void LootRuinNear(float x, float y)
        {
            for (int i = 0; i < ruinLooks.Count; i++)
            {
                var r = ruinLooks[i];
                if (r.looted || (r.x - x) * (r.x - x) + (r.y - y) * (r.y - y) > 25f) continue;
                foreach (var rend in r.root.GetComponentsInChildren<Renderer>()) rend.material.SetColor("_BaseColor", new Color(0.35f, 0.32f, 0.3f));
                ruinLooks[i] = (r.root, r.x, r.y, true);
                break;
            }
        }

        // The pile at the fire, one heap per item kind beside the wood stack: each heap a little
        // pyramid of that item's belt look, one piece per 5 items, up to 15 pieces, in a ring round
        // the fire so the player sees stone, arrows and iron grow and shrink like the wood.
        readonly List<InstancedBatch> pileBatches = new List<InstancedBatch>();
        void ShowPiles(RenderSnapshot s)
        {
            while (pileBatches.Count < belts.Looks.Count) { var l = belts.Looks[pileBatches.Count]; pileBatches.Add(new InstancedBatch(l.Mesh, l.Material, true)); }
            foreach (var b in pileBatches) b.Clear();
            // Small heaps on the core's lower step, one spot per item, all inside its 2 by 2 tiles: never on
            // a neighbouring tile, where a belt or a building may stand.
            const float Small = 0.45f, Edge = 1.08f, Step = 0.3f;
            int slot = 0;
            var fire = WorldKit.ToWorld(s.HearthX, s.HearthY);
            for (int k = 0; k < belts.Looks.Count && k < s.Pile.Length; k++)
            {
                if (s.Pile[k] <= 0) continue;
                int pieces = Mathf.Clamp(Mathf.CeilToInt(s.Pile[k] / 10f), 1, 5);
                float a = Mathf.PI * (0.5f + 0.143f * slot++);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var centre = fire + dir * (Edge / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)));
                var look = belts.Looks[k];
                // Two by two, then one on top.
                for (int n = 0; n < pieces; n++)
                {
                    float ox = n < 4 ? (n % 2 - 0.5f) * 0.16f : 0f, oz = n < 4 ? (n / 2 - 0.5f) * 0.16f : 0f;
                    var at = centre + new Vector3(ox, Step + (look.Lift + (n < 4 ? 0f : look.Size.y)) * Small, oz);
                    pileBatches[k].Add(Matrix4x4.TRS(at, Quaternion.Euler(0, n * 25f, 0) * look.Turn, look.Scale * Small));
                }
            }
            foreach (var b in pileBatches) b.Draw();
        }

        // A building on ground never seen is not drawn (the map's own starting buildings in the dark):
        // the fog sheet lies at 3.5 m and a tower would stand through the black.
        int buildFog = -1, buildCount = -1;
        void HideUnknownBuildings(RenderSnapshot s)
        {
            if (s.FogVersion == buildFog && s.BuildingCount == buildCount) return;
            buildFog = s.FogVersion; buildCount = s.BuildingCount;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                var root = buildings.Find(s.BuildingId[i]);
                if (root == null) continue;
                bool known = FogRenderer.Off || FogRenderer.Known(s, s.BuildingX[i], s.BuildingY[i]);
                if (root.gameObject.activeSelf != known) root.gameObject.SetActive(known);
            }
        }

        // Chips off the tree a camp is cutting, when the camp makes an item (ItemProduced at the camp).
        void CampChips(RenderSnapshot s, WorldEvent e)
        {
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (s.BuildingId[i] != e.Id) continue;
                int node = s.BuildingWorkNode[i];
                if (node == 0 || !nodeRoots.TryGetValue(node, out var tree)) return;
                if (!FogRenderer.Revealed(s, tree.position.x, tree.position.z)) return;
                bool wood = woodsIds.Contains(node);
                for (int k = 0; k < 3; k++)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    marks.Spawn(wood ? GroundMarks.Kind.Bone : GroundMarks.Kind.Chip, tree.position + Vector3.up * 0.6f, 0.15f, 0.15f, 0.6f, 0f, 0.3f, new Vector3(Mathf.Cos(a), 1f, Mathf.Sin(a)) * 1.6f);
                }
                return;
            }
        }

        void ShowNodes(RenderSnapshot s)
        {
            int n = Mathf.Min(s.NodeCount, nodeLooks.Count);
            // A node is drawn only once its spot has been seen (never seen: nothing at all).
            if (s.FogVersion != nodeFog)
            {
                nodeFog = s.FogVersion;
                foreach (var nl in nodeLooks)
                {
                    var p = nl.Pos;
                    bool known = FogRenderer.Off || FogRenderer.Known(s, p.x, p.z);
                    nl.Known = known;
                    if (!nl.Woods && nl.Root.activeSelf != known) nl.Root.SetActive(known);
                }
            }
            // Trees: drawn instanced, one stamp per look (big tree, smaller, sapling, stump).
            if (treeStamps == null)
                treeStamps = new[]
                {
                    new ModelStamp("Hex/tree_single_A", hexTex, Color.white, 3.6f, true),
                    new ModelStamp("Hex/tree_single_B", hexTex, Color.white, 2.8f, true),
                    new ModelStamp("Hex/tree_single_A", hexTex, Color.white, 2.0f, true),
                    new ModelStamp("World/Hex/trees_A_cut", hexTex, Color.white, 1.6f),
                };
            foreach (var st in treeStamps) st.Clear();
            var view = WorldKit.GroundRect(rig != null ? rig.Cam : null, 8f);
            bool feelDraws = FeelHooks.NodesDrawnByFeel.Count > 0;
            for (int i = 0; i < n; i++)
            {
                float left = s.NodeLeft[i];
                int want = left <= 0f ? 0 : left > 2f / 3f ? 3 : left > 1f / 3f ? 2 : 1;
                var look = nodeLooks[i];
                if (feelDraws && FeelHooks.NodesDrawnByFeel.Contains(look.SimId)) continue;
                if (look.Boulder)
                {
                    if (!look.Known || !view.Contains(new Vector2(look.Pos.x, look.Pos.z))) continue;
                    var stamp = BoulderStamp(look.Kind);
                    // Scaled by the stone left, smoothly (Yassine): full is the whole boulder, it shrinks
                    // and flattens as it is mined, and grows back as it regrows; spent: a small stone.
                    float lf = Mathf.Clamp01(left);
                    var size = lf <= 0f ? new Vector3(0.3f, 0.15f, 0.3f) : new Vector3(0.35f + 0.65f * lf, 0.2f + 0.8f * lf, 0.35f + 0.65f * lf);
                    stamp.Add(Matrix4x4.TRS(look.Pos, look.Rot, size * look.Scale));
                    continue;
                }
                if (look.Woods)
                {
                    if (!look.Known || !view.Contains(new Vector2(look.Pos.x, look.Pos.z))) continue;
                    treeStamps[want == 0 ? 3 : 3 - want].Add(Matrix4x4.TRS(look.Pos, look.Rot, Vector3.one * look.Scale));
                    continue;
                }
                if (look.Shown == want) continue;
                look.Shown = want;
                // Rock: one piece per third left.
                for (int k = 0; k < 3; k++) look.Pieces[k].SetActive(k < want);
                look.Dry.SetActive(want == 0);
            }
            foreach (var st in treeStamps) st.Draw();
            foreach (var st in boulderStamps.Values) { st.Draw(); st.Clear(); }
        }

        // Which model each building and wall kind uses. One table for the game and the bar icons
        // (Hollowtide > Render icons), so a model change shows in both.
        public static readonly (string kind, string file, Color tint)[] BuildingModels =
        {
            // Exactly docs/art/PICKS.md "File names for shift-world" (Yassine's option B).
            ("arrow_tower", "building_tower_base_blue", Color.white),
            ("catapult", "building_tower_catapult_blue", Color.white),
            ("frost_tower", "building_tower_B_blue", Color.white),
            ("flame_tower", "building_tower_B_red", Color.white),
            ("holy_tower", "building_tower_B_yellow", Color.white),
            ("tesla_tower", "building_tower_A_yellow", Color.white),
            ("drill", "building_mine_blue", Color.white),             // on woods the lumber mill instead, see Build
            ("forge", "building_blacksmith_blue", Color.white),
            ("combiner", "building_lumbermill_blue", Color.white),   // no workshop in the kits: the mill, free since lumber camps show a cut trunk
            ("kiln", "building_home_A_blue", Color.white),
            ("pot_maker", "building_tavern_blue", Color.white),
            ("storehouse", "building_market_blue", Color.white),
            ("barracks", "building_barracks_blue", Color.white),
            ("outpost", "tent", Color.white),
        };
        public static readonly (string kind, string file, float length)[] WallModels =
        {
            ("palisade", "fence_wood_straight", 1.2f),
            ("stone", "wall_straight", 1.6f),
            ("gate", "fence_wood_straight_gate", 3f),      // the sim lays a 3 m gate where a wall crosses a belt
        };

        // Small models from the sets we have, the same ones as the item icons; one mesh each, so belts,
        // piles and the hero's back draw them instanced. tex is the hexagon set's texture.
        public static BeltRenderer.ItemLook ItemLook(string name, Color c, Texture tex = null, bool plain = false)
        {
            bool rock = name.EndsWith("_ore") || name == "coal" || name == "lapis" || name == "copper" || name == "silver";
            var model = plain ? null : name == "wood" ? ModelItem("World/Hex/resource_lumber", Color.white, tex, 0.66f)
                : name == "stone" ? ModelItem("World/Hex/resource_stone", Color.white, tex, 0.5f)
                : name.Contains("arrow") ? ModelItem("Props/arrow_bundle", c, null, 0.62f)
                : rock ? ModelItem("World/Hex/rock_single_E", Color.Lerp(c, Color.white, 0.2f) * 1.3f, tex, 0.46f)
                : name == "iron" ? ModelItem("World/Hex/crate_long_A", c, null, 0.56f)
                : name.EndsWith("_pot") ? ModelItem("World/Hex/barrel", c, null, 0.36f)
                : (BeltRenderer.ItemLook?)null;
            if (model.HasValue) return model.Value;
            var look = new BeltRenderer.ItemLook { Material = WorldKit.Toon(c, null, 2.5f), Turn = Quaternion.identity };
            if (name == "plank") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.24f, 0.07f, 0.66f); look.Lift = 0.035f; }
            else if (name == "block") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.34f, 0.24f, 0.34f); look.Lift = 0.12f; }
            else if (name.Contains("arrow")) { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.28f, 0.16f, 0.62f); look.Lift = 0.08f; }
            else if (name == "iron" || name == "silver") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.3f, 0.16f, 0.55f); look.Lift = 0.08f; }
            else if (name == "wood") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cylinder); look.Scale = new Vector3(0.24f, 0.32f, 0.24f); look.Turn = Quaternion.Euler(0, 90, 90); look.Lift = 0.12f; }
            else if (name.Contains("crystal") || name == "lapis") { look.Mesh = WorldKit.Primitive(PrimitiveType.Cube); look.Scale = new Vector3(0.24f, 0.4f, 0.24f); look.Turn = Quaternion.Euler(0, 45, 15); look.Lift = 0.2f; look.Material.SetColor("_EmissionColor", c * 0.25f); }
            else { look.Mesh = WorldKit.Primitive(PrimitiveType.Sphere); look.Scale = new Vector3(0.42f, 0.34f, 0.42f); look.Lift = 0.17f; }
            look.Size = look.Scale;
            return look;
        }

        // One model as an item: its widest side "size" long, its bottom on the belt. Null when the model
        // or its mesh is missing; the caller then falls back to a plain shape.
        static BeltRenderer.ItemLook? ModelItem(string path, Color tint, Texture tex, float size)
        {
            string file = path.Substring(path.LastIndexOf('/') + 1);
            var prefab = ArtTable.Model(file) ?? Resources.Load<GameObject>(path) ?? Resources.Load<GameObject>("HexFull/" + file);
            var mesh = prefab != null ? prefab.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
            if (mesh == null) { Debug.LogWarning("item look: no mesh in " + path); return null; }
            var b = mesh.bounds;
            float scale = size / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
            return new BeltRenderer.ItemLook { Mesh = mesh, Material = WorldKit.Toon(tint, tex, 2.5f), Scale = Vector3.one * scale, Size = b.size * scale, Lift = -b.min.y * scale, Turn = Quaternion.identity };
        }

        // Our units: the archer as the hooded rogue, the knight, the pyromancer as the mage.
        CrowdRenderer.KindLook UnitLook(string name)
        {
            float s = CrowdScale;
            return name switch
            {
                "archer" => CrowdRenderer.Bake("Characters/RogueHooded", Resources.Load<Texture2D>("Characters/rogue_texture"), Color.white, Color.black, Clips.WalkA, Clips.Shoot2H, Clips.DeathA, s),
                "knight" => CrowdRenderer.Bake("Characters/Knight", Resources.Load<Texture2D>("Characters/knight_texture"), Color.white, Color.black, Clips.WalkA, Clips.Chop1H, Clips.DeathA, s),
                "pyromancer" => CrowdRenderer.Bake("Characters/Mage", Resources.Load<Texture2D>("Characters/mage_texture"), Color.white, new Color(0.4f, 0.12f, 0.02f), Clips.WalkA, Clips.Spellcast, Clips.DeathA, s),
                _ => CrowdRenderer.Bake("Characters/Knight", Resources.Load<Texture2D>("Characters/knight_texture"), Color.white, Color.black, Clips.WalkA, Clips.Chop1H, Clips.DeathA, s),
            };
        }

        CrowdRenderer.KindLook EnemyLook(string name, Texture skel)
        {
            const string atk = Clips.Chop1H, die = Clips.DeathA;
            float s = CrowdScale;
            return name switch
            {
                "runner" => CrowdRenderer.Bake("Characters/Skeleton_Minion", skel, Color.white, Color.black, Clips.RunC, atk, die, s),
                "husk" => CrowdRenderer.Bake("Characters/Skeleton_Warrior", skel, Color.white, Color.black, Clips.WalkSkeleton, atk, die, s * 1.1f),
                "fire_elemental" => CrowdRenderer.Bake("Characters/Skeleton_Mage", skel, new Color(1f, 0.45f, 0.3f), new Color(0.6f, 0.15f, 0.02f), Clips.WalkA, Clips.Spellcast, die, s),
                "ice_elemental" => CrowdRenderer.Bake("Characters/Skeleton_Mage", skel, new Color(0.5f, 0.75f, 1f), new Color(0.08f, 0.2f, 0.45f), Clips.WalkA, Clips.Spellcast, die, s),
                "ghost" => CrowdRenderer.Bake("Characters/Skeleton_Rogue", skel, new Color(0.8f, 0.95f, 1f), new Color(0.2f, 0.25f, 0.3f), Clips.IdleB, atk, die, s, 0.3f),
                "bat" => CrowdRenderer.Bake("Characters/Skeleton_Rogue", skel, new Color(0.45f, 0.35f, 0.6f), Color.black, Clips.RunC, atk, die, s * 0.6f, 2.2f),
                "golem" => CrowdRenderer.Bake("Characters/Skeleton_Warrior", skel, new Color(0.6f, 0.58f, 0.55f), Color.black, Clips.WalkSkeleton, atk, die, s * 1.8f),
                "rift_mother" => CrowdRenderer.Bake("Characters/Skeleton_Warrior", skel, new Color(0.75f, 0.35f, 0.75f), new Color(0.2f, 0.02f, 0.2f), Clips.WalkSkeleton, atk, die, s * 2.3f),
                _ => CrowdRenderer.Bake("Characters/Skeleton_Minion", skel, Color.white, Color.black, Clips.WalkA, atk, die, s),
            };
        }

        // Lightning: an arc shot starts a chain at its tower's top; the lightning hits that
        // follow in the same tick's events are its jumps, in order. Each enemy hit throws sparks.
        void Lightning(RenderSnapshot s)
        {
            if (bolts == null) return;
            var names = runner.Sim.ProjectileNames;
            chain.Clear();
            foreach (var e in runner.Events)
            {
                // Lightning has no travel time: the sim sends ShotFired (at the tower) then the Hits.
                if (e.Type == EventTypes.ShotFired && e.Kind >= 0 && e.Kind < names.Count && names[e.Kind] == "arc")
                {
                    if (chain.Count >= 2) bolts.Fire(chain);
                    chain.Clear();
                    var from = TowerTop(s, e.Id, e.X, e.Y);
                    chain.Add(from);
                    Flash(from, new Color(1f, 0.95f, 0.6f), 0.1f);
                }
                else if (e.Type == EventTypes.Hit && e.Kind == DamageKinds.Lightning && chain.Count > 0 && chain.Count < 8)
                {
                    var at = WorldKit.ToWorld(e.X, e.Y, 1.1f);
                    chain.Add(at);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = Random.Range(0f, Mathf.PI * 2f);
                        marks.Spawn(GroundMarks.Kind.Star, at, 0.15f, 0.08f, 0.3f, 0.3f, 0.2f, new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * 2.5f);
                    }
                }
            }
            if (chain.Count >= 2) bolts.Fire(chain);
        }

        static Vector3 TowerTop(RenderSnapshot s, int id, float fx, float fy)
        {
            for (int i = 0; i < s.BuildingCount; i++)
                if (s.BuildingId[i] == id) return WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i], 3.2f);
            return WorldKit.ToWorld(fx, fy, 1.5f);
        }

        // How each enemy dies, on top of its death frames (VFX brief 5b): skeletons fall apart in bones,
        // the fire elemental bursts and scorches, the ice elemental bursts in frost with crystals,
        // the bat drops with a puff, the rift mother goes in a big purple burst with a shake.
        void EnemyDeath(WorldEvent e)
        {
            var names = runner.Sim.EnemyNames;
            string name = e.Kind >= 0 && e.Kind < names.Count ? names[e.Kind] : "";
            var at = WorldKit.ToWorld(e.X, e.Y);
            switch (name)
            {
                case "runner": case "husk":
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + Random.Range(-0.4f, 0.4f);
                        marks.Spawn(GroundMarks.Kind.Bone, at + Vector3.up * 0.6f, 0.25f, 0.25f, 1f, 0f, 0.6f, new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * 2.2f);
                    }
                    break;
                case "fire_elemental": Landing.Fire(marks, at, this, 1.5f); break;
                case "ice_elemental": Landing.Frost(marks, at, this, 1.5f, 2f); break;
                case "bat": marks.Spawn(GroundMarks.Kind.Smoke, at, 0.4f, 1f, 0.8f, 0.8f, 0.5f, default, 0.5f); break;
                case "rift_mother":
                    marks.Spawn(GroundMarks.Kind.SpawnRing, at, 0.5f, 8f, 0.6f, 0.4f, 0.3f);
                    marks.Spawn(GroundMarks.Kind.PurpleGlow, at, 6f, 6f, 1.2f, 0f, 1f);
                    Flash(at + Vector3.up, new Color(0.7f, 0.3f, 1f), 0.3f);
                    rig.Shake(0.5f);
                    break;
            }
        }

        // The rift warden's spin (VFX brief 5b): when it starts an attack, its 4 m reach is drawn on
        // the ground as a ring sweeping out, so the player sees how far it hits.
        int wardenKind = -2;
        void WardenSpin(RenderSnapshot prev, RenderSnapshot cur)
        {
            if (wardenKind == -2) { wardenKind = -1; var names = runner.Sim.EnemyNames; for (int k = 0; k < names.Count; k++) if (names[k] == "rift_warden") wardenKind = k; }
            if (wardenKind < 0) return;
            var c = cur.Enemies; var p = prev.Enemies;
            for (int i = 0; i < c.High; i++)
            {
                if (!c.Alive[i] || c.Kind[i] != wardenKind || c.State[i] != 1) continue;
                if (i < p.High && p.Alive[i] && p.Generation[i] == c.Generation[i] && p.State[i] == 1) continue;
                if (!FogRenderer.Revealed(cur, c.X[i], c.Y[i])) continue;
                var at = WorldKit.ToWorld(c.X[i], c.Y[i]);
                marks.Spawn(GroundMarks.Kind.DustRing, at, 1f, 8f, 0.6f, 0.35f, 0.3f);
                marks.Spawn(GroundMarks.Kind.HolyRing, at, 1f, 8.4f, 0.4f, 0.3f, 0.2f);
            }
        }

        // A building's look under a parent, for the UI's ghost: wooden or, placed reinforced, stone
        // (the same makers the world uses). Null for a kind with no maker.
        public GameObject MakeLook(string kind, bool stone, Transform parent)
        {
            return buildings != null ? buildings.Make(kind, parent, stone) : null;
        }

        static readonly Color WoodTint = new Color(0.82f, 0.6f, 0.4f);
        // The kinds whose model is stone: drawn wooden at level 1.
        static bool StoneModel(string kind) => kind.EndsWith("_tower") || kind == "catapult" || kind == "storehouse" || kind == "barracks" || kind == "forge";

        // A lumber camp: the cut trunk and a small log pile. In the game the feel layer's woodcutter does the cutting.
        public static GameObject CampLook(Transform root, Texture hexTex, float size, bool withAxe = false)
        {
            // One thick stump with a pale cut top, and a small pile of logs beside it (the bar icon
            // shows an axe in the stump).
            var camp = new GameObject("lumber camp");
            camp.transform.SetParent(root, false);
            var bark = WorldKit.Toon(new Color(0.42f, 0.28f, 0.17f), null, 2f);
            var cut = WorldKit.Toon(new Color(0.86f, 0.7f, 0.48f), null, 2f);
            var iron = WorldKit.Toon(new Color(0.62f, 0.64f, 0.68f), null, 2f);
            var p = root.position;
            float r = size * 0.22f, h = size * 0.18f;
            WorldKit.Box(camp.transform, p + Vector3.up * (h / 2f), Quaternion.identity, new Vector3(r * 2f, h / 2f, r * 2f), bark, PrimitiveType.Cylinder);
            WorldKit.Box(camp.transform, p + Vector3.up * (h + 0.01f), Quaternion.identity, new Vector3(r * 1.8f, 0.01f, r * 1.8f), cut, PrimitiveType.Cylinder);
            for (int i = 0; i < 3; i++)
                WorldKit.Box(camp.transform, p + new Vector3(size * 0.32f, 0.12f + 0.2f * (i / 2), -0.25f + 0.25f * i - 0.25f * (i / 2)), Quaternion.Euler(0, 0, 90), new Vector3(0.18f, 0.4f, 0.18f), bark, PrimitiveType.Cylinder);
            if (withAxe)
            {
                var lean = Quaternion.Euler(0, 30f, 30f);
                var top = p + Vector3.up * (h + 0.02f);
                WorldKit.Box(camp.transform, top + lean * Vector3.up * 0.35f, lean, new Vector3(0.07f, 0.8f, 0.07f), bark);
                WorldKit.Box(camp.transform, top + lean * new Vector3(0.12f, 0.02f, 0f), lean, new Vector3(0.3f, 0.2f, 0.05f), iron);
            }
            return camp;
        }

        // The flame cone (VFX brief 2b): flame pictures thrown from the mouth toward the target, each
        // flying the reach in 0.4 s with a spread inside 60 degrees, growing from 0.3 to 1.2 m and fading.
        void FlameCone(RenderSnapshot s, WorldEvent e, float reach, int count)
        {
            int slot = SimIds.Slot(e.Other);
            Vector2 aim = slot < s.Enemies.High && s.Enemies.Alive[slot] ? new Vector2(s.Enemies.X[slot] - e.X, s.Enemies.Y[slot] - e.Y) : Vector2.right;
            if (aim.sqrMagnitude < 0.01f) aim = Vector2.right;
            float baseAngle = Mathf.Atan2(aim.y, aim.x);
            var mouth = WorldKit.ToWorld(e.X, e.Y, 1.6f) + new Vector3(aim.normalized.x, 0, aim.normalized.y) * 0.8f;
            for (int i = 0; i < count; i++)
            {
                float a = baseAngle + Random.Range(-0.5f, 0.5f), len = reach * Random.Range(0.75f, 1.1f);
                var fly = new Vector3(Mathf.Cos(a), -0.25f, Mathf.Sin(a)) * (len / 0.4f);
                marks.Spawn(GroundMarks.Kind.Flame, mouth, 0.3f, 1.2f, 0.4f, 0.4f, 0.25f, fly);
            }
            Flash(mouth, new Color(1f, 0.55f, 0.2f), 0.2f);
        }

        static ProjectileRenderer.Look ShotLook(string name, Mesh arrow)
        {
            Color c = name switch
            {
                "arrow" => new Color(0.85f, 0.7f, 0.45f), "ironArrow" => new Color(0.55f, 0.6f, 0.7f), "stoneArrow" => new Color(0.6f, 0.6f, 0.62f), "fireArrow" => new Color(1f, 0.45f, 0.1f),
                "flame" => new Color(1f, 0.5f, 0.1f), "frost" => new Color(0.6f, 0.9f, 1f), "arc" => new Color(1f, 0.95f, 0.4f),
                "holyPulse" => new Color(1f, 1f, 0.8f), "rock" => new Color(0.55f, 0.53f, 0.5f), "firePot" => new Color(0.8f, 0.2f, 0.1f),
                "icePot" => new Color(0.2f, 0.6f, 0.75f), _ => Color.white,
            };
            // Trails and lights for the hot, cold and heavy shots; plain arrows fly clean.
            bool hot = name == "flame" || name == "fireArrow" || name == "firePot";
            bool cold = name == "frost" || name == "icePot";
            var trail = hot || cold || name == "rock" ? WorldKit.Flat(new Color(c.r, c.g, c.b, 0.55f)) : null;
            var light = hot ? new Color(1f, 0.55f, 0.2f, 1f) : cold ? new Color(0.5f, 0.8f, 1f, 1f) : name == "arc" || name == "holyPulse" ? new Color(1f, 0.95f, 0.6f, 1f) : new Color(0, 0, 0, 0);
            // How high it arcs: arrows a little, pots and rocks a lot, bolts of flame and frost almost flat.
            float arc = name == "rock" ? 5f : name.Contains("Pot") ? 4f : name.Contains("rrow") ? 2.5f : 0.6f;
            if (name.Contains("rrow") && arrow != null)
                return new ProjectileRenderer.Look { Mesh = arrow, Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * 1.4f, Turn = Quaternion.Euler(90, 0, 0), Speed = 18f, Arc = arc, Trail = name == "fireArrow" ? null : trail, Light = light, Fireball = name == "fireArrow" ? 0.35f : 0f };
            float size = name == "rock" || name.Contains("Pot") ? 0.5f : 0.35f;
            // The fire pot is the fireball picture (0.7 m) in place of a ball; the flame shot is drawn as
            // a cone from the tower (FlameCone), so its own ball is hidden.
            if (name == "firePot") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Light = light, Fireball = 0.7f, Hidden = true };
            if (name == "arc") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Hidden = true };   // drawn as a bolt on landing
            if (name == "flame") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Light = light, Hidden = true };
            return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f, c * 0.6f), Scale = Vector3.one * size, Speed = 14f, Arc = arc, Trail = trail, Light = light };
        }

        static Mesh MeshOf(string path)
        {
            var p = Resources.Load<GameObject>(path);
            if (p == null) return null;
            var mf = p.GetComponentInChildren<MeshFilter>();
            if (mf != null) return mf.sharedMesh;
            var sk = p.GetComponentInChildren<SkinnedMeshRenderer>();
            return sk != null ? sk.sharedMesh : null;
        }

        // Day, dusk, night and winter: sun colour and angle, ambient, sky and grass, eased over time.
        void Light(RenderSnapshot s)
        {
            float dt = Time.deltaTime;
            dayness = Mathf.MoveTowards(dayness, s.Phase == 0 ? 1f : s.Phase == 1 ? 0.55f : 0f, dt / 3f);
            duskness = Mathf.MoveTowards(duskness, s.Phase == 1 ? 1f : 0f, dt / 3f);
            winter = Mathf.MoveTowards(winter, s.Season == 1 ? 1f : 0f, dt / 4f);
            var daySun = new Color(1f, 0.95f, 0.85f);
            var duskSun = new Color(1f, 0.6f, 0.35f);
            var nightSun = new Color(0.45f, 0.55f, 1f);
            var sunCol = Color.Lerp(Color.Lerp(nightSun, daySun, dayness), duskSun, duskness * 0.8f);
            sun.color = sunCol;
            sun.intensity = Mathf.Lerp(0.75f, 1.3f, dayness);
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(25f, 55f, dayness), 35f + 70f * (1 - dayness), 0);
            var amb = Color.Lerp(new Color(0.17f, 0.21f, 0.4f), new Color(0.36f, 0.4f, 0.47f), dayness);
            Shader.SetGlobalColor("_HollowtideAmbient", amb);
            rig.Cam.backgroundColor = Color.Lerp(new Color(0.04f, 0.05f, 0.12f), new Color(0.45f, 0.65f, 0.9f), dayness);
            ground.SetColor("_BaseColor", Color.Lerp(GrassSummer, GrassWinter, winter) * Mathf.Lerp(0.75f, 1f, dayness));
        }

        // The core, a dummy 2 by 2 until the real one arrives (DESIGN.md, 5 Nov 13:40). It grows with its
        // level, placeholder art from the sets we have. Always a stone plinth with a tall standing stone
        // and a glowing crystal set in its top (Yassine, 5 Nov: no fire); then 2 a stone ring round it,
        // 3 iron braziers, 4 crystal lights, 5 banners. Each stage adds to the ones before.
        sealed class HearthLook
        {
            readonly Transform root;
            const float GemHeight = 3.5f;
            readonly Transform gem;
            readonly Light light;
            readonly Texture hexTex;

            public HearthLook(Transform root, Texture hexTex)
            {
                this.root = root;
                this.hexTex = hexTex;
                for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI * 2 / 9;
                    var r = new GameObject("rock").transform;
                    r.SetParent(root, false);
                    r.position = root.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.6f;
                    r.rotation = Quaternion.Euler(0, i * 40, 0);
                    WorldKit.Model(r, "World/Hex/rock_single_A", hexTex, Color.white, 0.8f);
                    stages[2].Add(r.gameObject);
                }
                var iron = new Color(0.27f, 0.28f, 0.32f);
                var glow = WorldKit.Flat(new Color(1f, 0.55f, 0.12f, 1f));
                var crystal = WorldKit.Flat(new Color(0.45f, 0.85f, 1f, 0.95f));
                foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    var corner = new Vector3(sx, 0, sz);
                    var brazier = new GameObject("brazier").transform;
                    brazier.SetParent(root, false);
                    brazier.position = root.position + corner * 1.3f;
                    WorldKit.Model(brazier, "World/Hex/barrel", hexTex, iron, 0.5f);
                    stages[3].Add(brazier.gameObject);
                    stages[3].Add(WorldKit.Box(root, brazier.position + Vector3.up * 0.62f, Quaternion.identity, new Vector3(0.3f, 0.18f, 0.3f), glow).gameObject);
                    var side = (sx * sz < 0 ? new Vector3(sx, 0, 0) : new Vector3(0, 0, sz)) * 1.75f;
                    stages[4].Add(WorldKit.Box(root, root.position + side + Vector3.up * 0.45f, Quaternion.Euler(0, 45, 0), new Vector3(0.24f, 0.9f, 0.24f), crystal).gameObject);
                    var banner = new GameObject("banner").transform;
                    banner.SetParent(root, false);
                    banner.position = root.position + corner * 1.8f;
                    WorldKit.Model(banner, "World/Hex/flag_red", hexTex, Color.white, 2.4f, true);
                    stages[5].Add(banner.gameObject);
                }
                var stone = WorldKit.Toon(new Color(0.56f, 0.56f, 0.6f));
                var dark = WorldKit.Toon(new Color(0.42f, 0.42f, 0.47f));
                var c0 = root.position;
                WorldKit.Box(root, c0 + Vector3.up * 0.15f, Quaternion.identity, new Vector3(2.5f, 0.3f, 2.5f), dark);
                WorldKit.Box(root, c0 + Vector3.up * 0.4f, Quaternion.identity, new Vector3(1.8f, 0.2f, 1.8f), stone);
                WorldKit.Box(root, c0 + Vector3.up * 1.2f, Quaternion.identity, new Vector3(0.95f, 1.4f, 0.95f), stone);
                WorldKit.Box(root, c0 + Vector3.up * 2.4f, Quaternion.identity, new Vector3(0.72f, 1.0f, 0.72f), dark);
                gem = WorldKit.Box(root, c0 + Vector3.up * GemHeight, Quaternion.identity, new Vector3(0.5f, 0.8f, 0.5f), WorldKit.Flat(new Color(0.45f, 0.9f, 1f, 1f))).transform;
                var lg = new GameObject("light").transform;
                lg.SetParent(root, false);
                lg.position = c0 + Vector3.up * GemHeight;
                light = lg.gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.55f, 0.82f, 1f);
            }

            // What each level adds; index is the level.
            readonly List<GameObject>[] stages = { null, null, new List<GameObject>(), new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
            int stageShown = -1;

            void ShowStage(int level)
            {
                if (level == stageShown) return;
                stageShown = level;
                for (int k = 2; k < stages.Length; k++) foreach (var g in stages[k]) g.SetActive(level >= k);
            }

            public void Show(RenderSnapshot s)
            {
                ShowStage(CoreStage > 0 ? CoreStage : s.HearthLevel);
                float t = Time.time;
                // The crystal turns and breathes while the core lives; out, it is gone.
                gem.gameObject.SetActive(s.HearthLit);
                gem.position = root.position + Vector3.up * (GemHeight + Mathf.Sin(t * 1.4f) * 0.06f);
                gem.rotation = Quaternion.Euler(0, t * 25f, 0) * Quaternion.Euler(35f, 0, 35f);
                light.intensity = s.HearthLit ? 2f + s.HearthLevel * 0.5f + Mathf.Sin(t * 1.4f) * 0.2f : 0f;
                light.range = 7f + s.HearthLevel * 2f;
            }
        }
    }
}
