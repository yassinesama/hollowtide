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
    public sealed partial class WorldGame : MonoBehaviour
    {
        // Characters are drawn smaller than real so the buildings read as buildings from the high camera.
        public float CrowdScale = 0.55f, HeroScale = 0.62f;

        SimRunner runner;
        TerrainRenderer terrain;
        FogRenderer fog;
        BeltRenderer belts;
        BuildingRenderer buildings;
        WallRenderer walls;
        CrowdRenderer crowd;
        UnitLook units;   // our own units as real models (11 Nov evening); the bake stays for the enemy crowd
        BoltRenderer bolts;
        TowerMotion towers;
        OakMotion oakMotion;
        MakerPass makerPass;
        BossLook bossLook;
        CreatureLook creatures;
        BuildingLights lights;
        NightMood night;
        readonly PropLayer props = new PropLayer();
        public static bool Bare;   // a functional map (the Range): nothing drawn but ground, strips, lanes
        // Placeholder until sim names the map's own flag (asked 19 Nov): false, so every map is drawn as before.
        static bool BareOf(MapView map) => map.Bare;   // sim 80d85382: content's "range": {"bare": true}
        readonly List<Vector3> chain = new List<Vector3>();
        ProjectileRenderer shots;
        BarLayer bars;
        public static SoundPlayer Sounds;
        // ui's mark for a hit that did nothing (HollowtideUI.HitShrugged), wired by MainBoot.
        public static System.Action<int, Vector2, bool> Shrugged;
        HitEffects hits, planks, burns, tinks, booms, frosts, dusts;
        GroundMarks marks;
        GuideMarks guide;
        SiteBars siteBars;

        // Two flash lights for landings (the shots in the air hold six more: eight in all, the cap).
        Light[] flashes;
        float[] flashEnd;
        public void Flash(Vector3 at, Color c, float seconds)
        {
            // 13 Nov night: a new run (the start menu's game, Play again) destroys every child of the world, the two lights with
            // it, while this array kept pointing at them: every frame after, ShowFlashes threw on a destroyed light (152400 times
            // in his night 6, one exception with its stack a frame, and no landing flash ever lit). Made again when gone.
            if (flashes == null || flashes[0] == null || flashes[1] == null)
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
            for (int i = 0; i < 2; i++) if (flashes[i] != null && flashes[i].enabled && Time.time > flashEnd[i]) flashes[i].enabled = false;
        }

        // 19 Nov (Yassine: "When towers shoot arrows and we see them on the floor, or any dead bodies, leave them ... so that it becomes a
        // battlefield"): every arrow that comes down stays stuck where it landed (ground or wall foot) the whole night, at most StuckMax
        // (the oldest goes first), and the field is cleared at dawn: each one sinks out over DawnFade seconds. Static, instanced, no shadow.
        public const int StuckMax = 600;
        public const float DawnFade = 1.5f;
        float dawnAt = -1f;
        public static int StuckShown;   // checks: arrows drawn last frame
        readonly Vector3[] stuckAt = new Vector3[StuckMax];
        readonly float[] stuckBorn = new float[StuckMax];
        readonly Quaternion[] stuckTurn = new Quaternion[StuckMax];
        readonly Vector3[] stuckDir = new Vector3[StuckMax];
        ProjectileRenderer.Look stuckLook; float stuckLength;
        int stuckNext;
        InstancedBatch stuckBatch;
        // Dawn: the night's arrows and bodies go (a short sink), so the morning shows a clean field.
        // -switch litter=0 (perf runs): the old short-lived arrows and bodies, to measure what the battlefield costs.
        static bool? litterOn;
        public static void SetLitter(bool on) { litterOn = on; CrowdRenderer.Battlefield = on; }   // the litter night scene compares both
        static bool LitterOn { get { if (litterOn == null) { litterOn = true; foreach (var (k, v) in LookChecks.Address()) if (k == "litter") litterOn = v != "0"; CrowdRenderer.Battlefield = litterOn.Value; } return litterOn.Value; } }
        void DawnClear()
        {
            dawnAt = Time.time;
            crowd?.ClearBodiesAtDawn();
            EnemyPresence.Dawn();
        }
        void StickArrow(float x, float y)
        {
            int i = stuckNext++ % StuckMax;
            stuckAt[i] = WorldKit.ToWorld(x + Random.Range(-0.3f, 0.3f), y + Random.Range(-0.3f, 0.3f), 0.25f);
            stuckBorn[i] = Time.time;
            // Tip into the ground at a slant, fletching up: the flight's own direction turned down 35 to 55 degrees, any way round.
            float yaw = Random.Range(0f, 360f) * Mathf.Deg2Rad, dip = Random.Range(35f, 55f) * Mathf.Deg2Rad;
            stuckDir[i] = new Vector3(Mathf.Cos(yaw) * Mathf.Cos(dip), -Mathf.Sin(dip), Mathf.Sin(yaw) * Mathf.Cos(dip));
            stuckAt[i] = WorldKit.ToWorld(x + Random.Range(-0.3f, 0.3f), y + Random.Range(-0.3f, 0.3f));
        }
        void ShowStuck()
        {
            if (stuckBatch == null)
            {
                // 19 Nov (design: the stuck arrows read as scattered logs): the arrow in flight's own model, material, scale and turn.
                var names = runner.Sim.ProjectileNames;
                for (int k = 0; k < names.Count && k < shots.Looks.Count; k++) if (names[k] == "arrow") stuckLook = shots.Looks[k];
                if (stuckLook == null || stuckLook.Mesh == null) return;
                var b = stuckLook.Mesh.bounds.size;
                stuckLength = Mathf.Max(b.x * stuckLook.Scale.x, b.y * stuckLook.Scale.y, b.z * stuckLook.Scale.z);
                stuckBatch = new InstancedBatch(stuckLook.Mesh, stuckLook.Material, false);
            }
            stuckBatch.Clear();
            float now = Time.time;
            StuckShown = 0;
            for (int i = 0; i < StuckMax; i++)
            {
                if (stuckBorn[i] <= 0f) continue;
                float sink = 0f;
                if (!LitterOn && now - stuckBorn[i] > 1.2f) { stuckBorn[i] = 0f; continue; }
                if (dawnAt >= 0f && stuckBorn[i] <= dawnAt)
                {
                    float f = (now - dawnAt) / DawnFade;
                    if (f >= 1f) { stuckBorn[i] = 0f; continue; }
                    sink = 0.6f * f;
                }
                // The model's tip is its origin (feel's missiles): a third of its length goes in along its slant.
                var at = stuckAt[i] + stuckDir[i] * (stuckLength / 3f) + Vector3.down * sink;
                stuckBatch.Add(Matrix4x4.TRS(at, Quaternion.LookRotation(stuckDir[i]) * stuckLook.Turn, stuckLook.Scale));
                StuckShown++;
            }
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
        // For the headless parade check (12 Nov): the live world and its looks, read only.
        public static WorldGame Current { get; private set; }
        public HeroLook Hero => hero;
        public CrowdRenderer Crowd => crowd;
        public CreatureLook Creatures => creatures;
        public BossLook Bosses => bossLook;
        LeafyStamp leafy;
        public LeafyStamp Leafy => leafy;
        public int BaseDoorsOpen => hearth != null ? hearth.DoorsOpen : -1;   // feel's main base: doors rolled up (baselevels scene)
        // 17 Nov, the stand-in gate (the hollowtide-add-to-game skill): things this run draws with a stand-in instead of their own model.
        public static readonly HashSet<string> StandIns = new HashSet<string>();
        public BarLayer Bars => bars;
        public UnitLook Units => units;
        public BuildingRenderer Buildings => buildings;
        public CameraRig Rig => rig;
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
        float dayness = 1f, duskness, winter, autumn, treeAutumnShown = -1f;
        bool groundPainted;
        // Seasons you see (design, 10 Nov), World's half: the forest's and the nodes' trees turn orange in autumn
        // (feel does the falling leaves, snow caps and frozen sheen). The forest's own materials, with their colour.
        readonly HashSet<Material> treeTints = new HashSet<Material>();
        readonly Dictionary<Material, Color> treeBase = new Dictionary<Material, Color>();
        static readonly Color AutumnTint = new Color(1.35f, 0.72f, 0.32f);
        int leavesTinted = -1;

        byte sunPhase = 255; float sunPhaseLen = 1f;
        // 18 Nov (see through base): where the selected thing stands, in map metres, for the tall base to turn see through when it
        // hides it. Filled by ui (or a parade scene); null when nothing is selected.
        public static System.Func<Vector2?> SelectedAt;
        public IReadOnlyList<(Transform bar, Vector3 at, Quaternion rest)> GateBarsForChecks => walls != null ? walls.GateBars : new List<(Transform, Vector3, Quaternion)>();   // the south gate scene
        public int WallsHurtShown => walls != null ? walls.WallsHurtShown : 0;   // feel's wall states (the oxcharge scene)
        public int WallRuinsShown => walls != null ? walls.RuinsShown : 0;
        public bool BaseSeenThrough => hearth != null && hearth.SeenThrough;
        public float SunHeight { get; private set; }   // the looks scene's sun pictures read where it stands
        public float SunAround { get; private set; }
        static readonly Color GrassSummer = new Color(0.3f, 0.54f, 0.26f);   // 18 Nov: a truer, calmer mid green so buildings sit on it (was 0.3, 0.5, 0.2; 0.36, 0.6, 0.24 read lime)
        // The land past the map's edges (13 Nov, Yassine's shot 20:48: zoomed at the valley's north end the camera saw past the
        // edge onto the black clear colour). A wide flat skirt under the map in a hazy land colour by season, and the clear
        // colour the same, so past the edge the land just fades on: never a void. Darker at night with the rest of the light.
        static readonly Color EdgeSummer = new Color(0.26f, 0.40f, 0.22f), EdgeAutumn = new Color(0.42f, 0.36f, 0.20f), EdgeWinter = new Color(0.78f, 0.82f, 0.86f);
        const float SkirtSize = 1400f;
        // Winter snow patches on buildings, walls and bodies (WorldToon _SnowPatch): about a third of the up faces covered, a face
        // counts as up past normal y 0.75, patches about 0.45 m across.
        public static float PatchCover = 0.33f, PatchUp = 0.75f, PatchSize = 0.45f;   // past the far clip (600 m) from any spot the camera can stand
        Material skirt;
        public static Color EdgeNow { get; private set; }

        // 19 Nov (design: no kind but the exploder may still wear the old hooded stand-in): which body each enemy kind's crowd look was baked
        // from; a kind drawn by its own model elsewhere (posed, creature, boss) skips the crowd and does not count.
        public static readonly Dictionary<string, string> CrowdBodyOf = new Dictionary<string, string>();
        public const string HoodedStandIn = "Characters/Skeleton_Rogue";
        public List<string> KindsOnHoodedStandIn()
        {
            var list = new List<string>();
            var names = runner.Sim.EnemyNames;
            for (int k = 0; k < names.Count; k++)
            {
                string n = names[k];
                if (crowd != null && crowd.SkipKinds != null && crowd.SkipKinds.Contains(k)) continue;
                if (System.Array.IndexOf(CreatureLook.Names, n) >= 0 || (bossLook != null && bossLook.Owns(k))) continue;
                if (CrowdBodyOf.TryGetValue(n, out var body) && body == HoodedStandIn) list.Add(n);
            }
            return list;
        }
        public static int MenuFrames;
        public static int HeldFrames;
        public static int LeftSeen;   // checks: Range monsters gone at a lane's end or a held wall   // checks: frames the world skipped while pause held the picture
        public static bool CleanShot;   // the menu picture: no guide arrow or guided marks   // checks: frames the world skipped behind the menu
        Camera menuCam;
        bool MenuQuiet()
        {
            bool quiet = UiGameBridge.MenuUp;
            if (rig != null && rig.Cam != null && rig.Cam.enabled == quiet) rig.Cam.enabled = !quiet;
            if (quiet && menuCam == null)
            {
                var go = new GameObject("menu plate camera");
                go.transform.SetParent(transform.parent, false);
                menuCam = go.AddComponent<Camera>();
                menuCam.clearFlags = CameraClearFlags.SolidColor; menuCam.backgroundColor = new Color(0.04f, 0.04f, 0.06f); menuCam.cullingMask = 0; menuCam.depth = -100;
            }
            if (menuCam != null && menuCam.enabled != quiet) menuCam.enabled = quiet;
            return quiet;
        }

        void Update()
        {
            // The game's own clock for what it draws: 0 while paused (Space, the pause menu), faster at x2 and x3.
            int playSpeed = runner != null ? runner.Speed : 0;
            if (runner != null && runner.Cur != null && runner.Cur.Speed <= 0) playSpeed = 0;
            WorldKit.GameDt = Time.deltaTime * playSpeed; WorldKit.GameTime += WorldKit.GameDt;
            if (ready && runner.RunNumber != builtRun)
            {
                // A new run (Play again): throw the old models away and build again.
                foreach (Transform child in transform) Destroy(child.gameObject);
                if (sun != null) Destroy(sun.gameObject);
                flashes = null;   // its lights were children: made again on the next landing
                landingCircles.Clear();
                volleyTowers.Clear(); volleyFlying.Clear(); volleyPool.Clear(); volleyKind = volleyProjectile = stoneVolleyProjectile = -2; StandIns.Clear(); enemyArrows.Clear(); enemyLoosed.Clear(); enemyArrowBatch = null; traps.Clear(); burntTraps.Clear(); trapBox = null; foreach (var bl in blockLooks.Values) if (bl.Root != null) Destroy(bl.Root.gameObject); blockLooks.Clear(); gateKind = filterKind = watcherKind = -2; ammoParts.Clear(); lastShotProj.Clear(); gridMesh = null; gridAt = new Vector2Int(int.MinValue, 0); seasonTrees.Clear(); leaves.Clear(); leafy = null; leafBox = null; leafMat = null; leafStage = -1; leafShown = new Color(-1, 0, 0); volleyBox = null; stage = null; subject = null; stageCam = null; stageKind = null;
                // 19 Nov (Yassine in the Range: "for the archer, I see the giant as well and the archer under it"): the posed drawers kept
                // the kind numbers of the map before; on the next map the same numbers can name other monsters, so archers got the giant.
                // Every kind cache and every drawn body by slot starts again with the new run.
                giantKind = catKind = clogKind = exploderKind = ramKind = wardenKind = -2; flyerKinds = null;
                giants.Clear(); cats.Clear(); clogs.Clear(); bombs.Clear(); rams.Clear(); junk.Clear();
                EnemyPresence.Clear();
                ready = false;
            }
            if (!ready)
            {
                // 19 Nov (Yassine: starting "kind of going non responding mode"; "while it's catching up should have an image ... A
                // loading one"): the world is built in slices, one stage a frame, after one frame that only shows the loading picture;
                // Loading stays on until it is built and has drawn once, for ui's loading screen.
                if (building) return;
                runner = SimRunner.Instance;
                if (runner == null || runner.Sim == null) return;
                building = true; Loading = true; LoadingStage = "starting"; LoadingFraction = 0f;
                StartCoroutine(BuildThen());
                return;
            }
            // 19 Nov (Yassine: the menu "should just be an image ... It shouldn't have a big map underneath"): while the start menu is up the
            // world draws nothing and its camera is off; a camera that only clears to a dark plate stands in under ui's picture.
            if (MenuQuiet())
            {
                MenuFrames++;
                if (!menuTimed) { menuTimed = true; Debug.Log($"start: launch to the menu {Time.realtimeSinceStartup:0.00} s"); }
                return;
            }
            // The first world frame he can act in after picking a map (or after launch, for a direct start).
            if (!playTimed || (UiGameBridge.StartAskedAt >= 0f && UiGameBridge.StartAskedAt > playTimedAt))
            {
                float from = UiGameBridge.StartAskedAt >= 0f ? UiGameBridge.StartAskedAt : 0f;
                Debug.Log($"start: {(UiGameBridge.StartAskedAt >= 0f ? "picked " + UiGameBridge.StartAskedFor : "launch")} to the first playable frame {Time.realtimeSinceStartup - from:0.00} s (world build {LastBuildMs} ms, frame {Time.frameCount})");
                LastStartSeconds = Time.realtimeSinceStartup - from; playTimed = true; playTimedAt = Time.realtimeSinceStartup;
            }
            // 19 Nov (pausequiet 21% of a core paused and untouched): a frame that will not be drawn (pause holds the last picture) does
            // none of the world's draw work either.
            if (!UnityEngine.Rendering.OnDemandRendering.willCurrentFrameRender) { HeldFrames++; return; }
            var prev = runner.Prev;
            var cur = runner.Cur;
            float a = runner.Alpha;
            var view = WorldKit.GroundRect(rig.Cam);
            var view2 = new Rect(view.x, view.y, view.width, view.height);   // ground x and z are sim x and y

            // 12 Nov (the crossbow material threw inside the crowd draw and blanked the crowd, the hero and the units for the whole
            // run): each step runs on its own, a step that throws is reported once with its stack and every other step still draws.
            for (int step = 0; step < Steps; step++)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                try { DrawStep(step, prev, cur, a, view2); }
                catch (System.Exception e) { StepFailed(step, e); }
                PerfLog.Add(StepPart[step], System.Diagnostics.Stopwatch.GetTimestamp() - t0);
            }
            // A hit that did nothing (sim Bounced: immune or armoured) gets ui's shrug mark (14 Nov, the golems that resist arrows;
            // ui keeps one mark per enemy every 0.8 s). The sim's "resisted" Hit flag will call it with immune false when it lands.
            if (Shrugged != null)
                foreach (var e in runner.Events)
                    if (e.Type == EventTypes.Bounced && Time.unscaledTime - lastShrugWord >= 1f) { lastShrugWord = Time.unscaledTime; try { Shrugged(e.Id, new Vector2(e.X, e.Y), true); } catch (System.Exception ex) { StepFailed(Steps - 1, ex); } }
            PerfLog.InstancesDrawn = InstancedBatch.DrawnLastFrame;
            if (Time.frameCount % 600 == 0) Debug.Log($"WorldGame: {cur.BeltItemCount} belt items, {cur.ProjectileCount} projectiles, hero stack {cur.HeroStackCount}, instances drawn last frame {InstancedBatch.DrawnLastFrame}");
            InstancedBatch.DrawnLastFrame = 0;
            if (!logged && Time.time > 6f)
            {
                logged = true;
                var c = rig.Cam.transform;
                Debug.Log($"WorldGame camera: at {c.position}, looking {c.forward}, distance {rig.Distance:F1}, fov {rig.Cam.fieldOfView}, ortho {rig.Cam.orthographic}, rect {rig.Cam.rect}, view {view}, enemies drawn {crowd.Drawn}");
            }
        }

        const int Steps = 39;
        // Each draw step's group for PerfLog's frame parts (14 Nov, "figure out the root cause of bottlenecks").
        static readonly PerfLog.Part[] StepPart = MakeStepParts();
        static PerfLog.Part[] MakeStepParts()
        {
            var p = new PerfLog.Part[Steps];
            for (int i = 0; i < Steps; i++) p[i] = PerfLog.Part.Other;
            foreach (int i in new[] { 0, 1, 2, 3, 8 }) p[i] = PerfLog.Part.Terrain;                                            // terrain, nodes, mountains, rifts, fog
            foreach (int i in new[] { 4, 5, 9, 10, 11, 12, 13, 15, 17, 19, 20, 21, 22, 23, 32, 38 }) p[i] = PerfLog.Part.Buildings;   // piles, junctions, buildings, towers, lights, walls, gates, Hearthfire, batches
            foreach (int i in new[] { 6, 18, 24 }) p[i] = PerfLog.Part.Belts;                                                   // stuck marks, makers, belts
            foreach (int i in new[] { 25, 26, 27 }) p[i] = PerfLog.Part.Enemies;                                                // crowd, boss, creatures
            foreach (int i in new[] { 28, 31 }) p[i] = PerfLog.Part.Units;                                                      // units, hero
            foreach (int i in new[] { 7, 14, 16, 29, 30 }) p[i] = PerfLog.Part.Effects;                                         // flashes, feel, marks, shots, bars
            return p;
        }
        readonly int[] stepFails = new int[Steps];

        // The first throw of a step with its stack, then a count every 600 more, so a broken part is seen in the log but never
        // floods it or stops the frame.
        void StepFailed(int step, System.Exception e)
        {
            int n = ++stepFails[step];
            if (n == 1) Debug.LogError($"WorldGame step {step} threw, the other steps still draw: {e}");
            else if (n % 600 == 0) Debug.LogError($"WorldGame step {step} has thrown {n} times: {e.GetType().Name}: {e.Message}");
        }

        // One part of the frame, in the order they always ran.
        void DrawStep(int step, RenderSnapshot prev, RenderSnapshot cur, float a, Rect view2)
        {
            switch (step)
            {
                case 0: terrain.Show(cur); break;
                case 1: ShowNodes(cur); break;
                case 2: ShowMountains(cur); break;
                case 3: ShowRiftsAndRuins(cur); break;
                case 4: ShowPiles(cur); break;
                case 5: ShowSplitters(cur); break;
                // Socket arrows on placed buildings are drawn by the UI now (shift-ui, 2026-11-04): not here too.
                case 6: ShowStuck(); break;
                case 7: ShowFlashes(); break;
                case 8: fog.Show(cur); break;
                case 9: buildings.Show(cur); break;
                case 10: ShowJunctions(cur); break;
                case 11: siteBars.Show(cur, buildings); break;
                case 12: ShowUnloaderSigns(cur); break;
                case 13: HideUnknownBuildings(cur); break;
                // After the buildings took this snapshot (a hook may look up a building placed this frame),
                // before the hero (his carry flyers start from these events).
                case 14: FeelHooks.Raise(cur, runner.Events, runner.Sim); break;
                case 15: towers?.Show(cur, buildings, runner.Sim.BuildingNames); break;
                case 16: FrameMarks(cur); break;
                case 17: oakMotion?.Show(cur, buildings, runner.Sim.BuildingNames); break;
                case 18: makerPass?.Show(); break;
                case 19: lights?.Show(cur, buildings, rig.Cam); break;
                case 20: night?.Show(cur, buildings, rig.Cam); break;
                case 21: props.Show(cur, rig.Cam); break;
                case 22: walls.Show(cur); break;
                case 23: LiftGates(cur, a); ShowDomes(prev, cur, a); KeepPiles(cur); break;
                case 24: belts.Show(cur, a, view2); break;
                case 25: crowd.Show(prev, cur, a, view2); break;
                case 26: if (bossLook != null) { bossLook.WallsFrom = cur; bossLook.WallNames = runner.Sim.WallNames; }   // the flame crash on stone (rules 35)
                    bossLook?.Show(prev, cur, a); break;
                case 27: creatures?.Show(prev, cur, a); ShowRams(prev, cur, a); ShowExploders(prev, cur, a); ShowCatapults(prev, cur, a); ShowGiants(prev, cur, a); ShowDrakelings(prev, cur, a); ShowCloggers(prev, cur, a); break;
                case 28: units.Show(prev, cur, a); break;
                case 29: shots.Show(cur, a, view2); break;
                case 30: bars.Show(prev, cur, a, view2, rig.Cam); break;
                case 31: hero.Show(prev, cur, a, belts); break;
                case 32: hearth?.Show(cur); break;
                case 33: tileGrid.Show(GridAt?.Invoke()); break;
                case 34: enemyRoad.Show(cur.Roads); break;
                case 35:
                    if (LookAt.HasValue && rig != null)
                    {
                        rig.Yaw = LookYaw;
                        rig.Jump(WorldKit.ToWorld(LookAt.Value.x, LookAt.Value.y), LookDistance);
                        rig.Locked = false;
                        LookAt = null;
                    }
                    break;
                case 37: if (!CleanShot) guide?.Show(cur, marks, buildings); break;
                // Last (14 Nov, batching): walls and buildings drawn in batches from where every layer above left their parts this frame.
                case 38: walls.DrawBatched(); buildings.DrawBatched(); creatures?.DrawBatched(); UiGameBridge.WorldFrames++; break;
                case 36:
                    Lightning(cur);
                    WardenSpin(prev, cur);
                    PlayEvents(prev, cur);
                    LandingCircles(cur);
                    Volleys(cur);
                    EnemyArrows(cur);
                    Traps(cur);
                    BeltBlocks(cur);
                    ShowAmmoParts(cur);
                    PortraitStep();
                    BuildGrid();
                    SeasonForest(cur);
                    Light(cur);
                    PropLayer.Pulse();   // the bone turrets' glow breathes
                    if (Follow) FollowAction(cur);
                    break;
            }
        }

        // Where a body's shot leaves its weapon (12 Nov, design: a shot leaves from the weapon tip, not from a fixed height over the
        // feet): the crossbow's nose end on the hero, a unit or a live archer, the baked hand on a crowd archer. False for anything else
        // (towers have their own muzzle).
        bool ShooterMuzzle(int source, out Vector3 at)
        {
            at = default;
            var cur = runner?.Cur;
            if (cur == null) return false;
            if (source == cur.HeroId) return hero != null && Tip(hero.Model, out at);
            if (SimIds.IsUnit(source)) { var u = units?.At(SimIds.Slot(source)); return u != null && (Tip(u.Model, out at) || Hand(u.Hand, out at)); }
            if (SimIds.IsEnemy(source))
            {
                int slot = SimIds.Slot(source);
                var live = creatures?.Anchor(source);
                if (live != null && live.gameObject.activeInHierarchy && Tip(live, out at)) return true;
                return crowd != null && crowd.HandOf(slot, out at);
            }
            return false;
        }

        static bool Hand(Transform hand, out Vector3 at) { at = hand != null ? hand.position : default; return hand != null; }

        // The crossbow's nose end in the world: found once per body, its tip in the crossbow's own space from its meshes (feel's Shape).
        readonly Dictionary<Transform, (Transform cb, Vector3 tip)> tips = new Dictionary<Transform, (Transform, Vector3)>();
        bool Tip(Transform body, out Vector3 at)
        {
            at = default;
            if (body == null) return false;
            if (!tips.TryGetValue(body, out var t) || t.cb == null)
            {
                Transform cb = null;
                foreach (var tr in body.GetComponentsInChildren<Transform>(true)) if (tr.name == "2H_Crossbow") { cb = tr; break; }
                Vector3 tip = Vector3.zero;
                if (cb != null && CrossbowShot.Shape(cb, out var local, out var nose, out _))
                    tip = local.center + Vector3.Scale(nose, local.extents);
                tips[body] = t = (cb, tip);
            }
            if (t.cb == null || !t.cb.gameObject.activeInHierarchy) return false;
            at = t.cb.TransformPoint(t.tip);
            return true;
        }

        // The pause signs, the heal pluses and the hero's target mark.
        void FrameMarks(RenderSnapshot cur)
        {
            // A building the player paused (sim bd7170c): the pause sign over its roof; its motion and smoke already stop as for any stall.
            for (int i = 0; i < cur.BuildingCount; i++)
                if (cur.BuildingPaused[i] && !cur.BuildingWrecked[i] && FogRenderer.Revealed(cur, cur.BuildingX[i], cur.BuildingY[i]) && buildings.Roof(cur.BuildingId[i], out var pmid, out float ptop, out _))
                    marks.Now(GroundMarks.Kind.Paused, new Vector3(pmid.x, ptop + 1.1f + 0.08f * Mathf.Sin(Time.time * 2.5f + i), pmid.z), 0.8f, 1f);
            // A unit healing near the Hearthfire (sim 496ea8e): a small green plus over its head, blinking like the hero panel's.
            if (Mathf.Repeat(Time.time, 1f) < 0.7f)
                for (int i = 0; i < cur.Units.High; i++)
                    if (cur.Units.Alive[i] && cur.Units.Healing[i] && FogRenderer.Revealed(cur, cur.Units.X[i], cur.Units.Y[i]))
                        marks.Now(GroundMarks.Kind.Heal, WorldKit.ToWorld(cur.Units.X[i], cur.Units.Y[i], 2.1f + 0.06f * Mathf.Sin(Time.time * 3f + i)), 0.35f, 1f);
            // The enemy the hero was told to attack (Yassine, 11 Nov): a red arrow bobbing over its drawn body and a red ring
            // at its feet, gone when it dies or the order changes (the sim clears his focus then).
            if (cur.HeroTarget != 0 && SimIds.IsEnemy(cur.HeroTarget))
            {
                int ts = SimIds.Slot(cur.HeroTarget);
                var box = BodyPicks.EnemyBox(ts);
                if (box.HasValue)
                {
                    var b = box.Value;
                    float bob = 0.12f * Mathf.Sin(Time.time * 4f);
                    marks.Now(GroundMarks.Kind.TargetArrow, new Vector3(b.center.x, b.max.y + 0.35f + bob, b.center.z), 0.6f, 1f);
                    float feet = Mathf.Max(b.extents.x, b.extents.z) * 2.2f + 0.4f;
                    var ground = ts < cur.Enemies.High && cur.Enemies.Alive[ts] ? WorldKit.ToWorld(cur.Enemies.X[ts], cur.Enemies.Y[ts], 0f) : new Vector3(b.center.x, b.min.y, b.center.z);
                    marks.Now(GroundMarks.Kind.WarnRing, ground, feet, 0.8f);
                }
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

        System.Collections.IEnumerator BuildSlices()
        {
            // 19 Nov (Yassine: "Why the fuck is starting the game taking so much time and kind of going non responding mode?"): every stage
            // of building the world timed, one line in the log each start ("world build: ...").
            var buildClock = System.Diagnostics.Stopwatch.StartNew(); var buildStages = new System.Text.StringBuilder(); long buildLast = 0;
            void Mark(string stage) { long now = buildClock.ElapsedMilliseconds; buildStages.Append(stage).Append(' ').Append(now - buildLast).Append(" ms, "); buildLast = now; }
            hearth = null;
            nodeLooks.Clear();
            nodeRoots.Clear(); nodeIndex.Clear(); nodeSig = 0;
            pileBatches.Clear();
            var content = ContentSource.LoadAll();
            var sim = runner.Sim;
            hexTex = ArtTable.Texture("hexagons_medieval");

            // Camera and sun
            var camGo = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.GetComponent<Camera>() ?? camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.farClipPlane = 600f; cam.clearFlags = CameraClearFlags.SolidColor;
            LookGrade.Make(cam);   // 18 Nov: the finishing pass (grading, bloom on fire), -switch look=0 off
            if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
            if (camGo.GetComponent<MasterLimiter>() == null) camGo.AddComponent<MasterLimiter>();   // 19 Nov (sound): booms never crackle
            rig = camGo.GetComponent<CameraRig>() ?? camGo.AddComponent<CameraRig>();
            // The replay viewer's "follow the hero" (13 Nov): the rig's own lock, read back every frame (a pan lets go of it).
            UiGameBridge.CameraFollows = () => rig != null && rig.Locked;
            UiGameBridge.SetCameraFollow = on => { if (rig == null) return; if (on) rig.Relock(); else rig.Locked = false; };
            rig.Bounds = new Rect(-sim.Map.Width / 2, -sim.Map.Height / 2, sim.Map.Width, sim.Map.Height);
            rig.HeroFocus = () => WorldKit.ToWorld(runner.Cur.HeroX, runner.Cur.HeroY);
            rig.HomeFocus = () => WorldKit.ToWorld(runner.Cur.HearthX, runner.Cur.HearthY);
            // The fire is not always the map's centre (Mountain hold).
            var first = runner.Cur;
            rig.Jump(WorldKit.ToWorld(first.HearthX, first.HearthY), 46f);
            // The Range (design: the camera starts on row 1, column A): over the first lane and the strip beside it.
            if (sim.Map.Lanes.Count > 0) { var l0 = sim.Map.Lanes[0]; rig.Jump(WorldKit.ToWorld((l0.fromX + l0.toX) / 2f, (l0.fromY + l0.toY) / 2f + 6f), 46f); }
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
            sun.shadows = LightShadows.Soft;   // soft edges: hard ones showed the shadow map as a jagged staircase on the lake at night (10 Nov)

            // Terrain and fog
            ground = WorldKit.Terrain(WorldKit.Toon(GrassSummer, null, 0f));   // terrain: what it hides gets a silhouette
            terrain = Add<TerrainRenderer>("terrain");
            terrain.Ground = ground;
            // The painted ground by zone (design, 10 Nov), when the map has ground zones; else the old flat green.
            // 18:46 range run: painting the Range's 348 x 1140 cells took 3 s in one frame; a bare map is one flat colour.
            var paint = sim.Map.Bare ? null : GroundPaint.Paint(sim.Map, new Vector2(runner.Cur.HearthX, runner.Cur.HearthY));
            groundPainted = paint != null;
            if (groundPainted) { ground.SetTexture("_BaseMap", paint); ground.SetColor("_BaseColor", Color.white); }
            terrain.Painted = groundPainted;
            terrain.NodeColor = NodeColor;
            // 19 Nov (Yassine on the Range: "no need for any decorations, it's a functional map"): a bare map draws flat ground,
            // raised strips and lanes only: no node dressing, mountains, forest, props (tufts, flowers), rifts or fog.
            Bare = BareOf(sim.Map);
            terrain.Decorate = Bare ? null : DecorateNode;
            BuildSkirt(); Mark("skirt"); LoadingStage = "skirt"; LoadingFraction = 1f / BuildSlicesCount; yield return null;
            Ground.PlateauRuns = (sim as RealSim)?.PlateauRuns;
            Ground.PlateauHeights = (sim as RealSim)?.PlateauHeights;   // each plateau as high as its map says (content 2914a4a)   // each ramp as long as its plateau's "slope" (sim 1e69c97)
            Ground.Build(sim.Map);   // plateau heights first: everything placed after stands on them Mark("ground heights"); LoadingStage = "ground heights"; LoadingFraction = 2f / BuildSlicesCount; yield return null;
            terrain.Build(sim.Map); Mark("terrain cells"); LoadingStage = "terrain cells"; LoadingFraction = 3f / BuildSlicesCount; yield return null;
            if (!Bare) { BuildMountains(sim.Map); BuildForest(sim.Map); } Mark("mountains and forest"); LoadingStage = "mountains and forest"; LoadingFraction = 4f / BuildSlicesCount; yield return null;
            BuildPlateaus(sim.Map); Mark("raised ground and ramps"); LoadingStage = "raised ground and ramps"; LoadingFraction = 5f / BuildSlicesCount; yield return null;
            if (!Bare) { props.Build(sim.Map); BuildRiftsAndRuins(sim.Map); }
            // His 17:26 Range run (step 3 threw): a bare map built no rifts, so the last map's rift looks (destroyed with it) were drawn.
            else { rocks.Clear(); rockTop = null; riftLooks.Clear(); ruinLooks.Clear(); portalPlanes.Clear(); riftMotes.Clear(); riftLamps.Clear(); riftStones.Clear(); }   // content's detail props, drawn instanced (PropLayer)
            fog = Add<FogRenderer>("fog"); Mark("props, rifts, fog"); LoadingStage = "props, rifts, fog"; LoadingFraction = 6f / BuildSlicesCount; yield return null;

            // Belts and their items
            belts = Add<BeltRenderer>("belts");
            tileGrid = Add<TileGrid>("tile grid");
            enemyRoad = Add<EnemyRoad>("enemy road");
            EnemyRoad.PaintedTracks = sim.Map.Tracks.Count == 0 ? null : System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(sim.Map.Tracks, tr => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(tr.points, q => new Vector2(q.x, q.y)))));
            {
                var m = sim.Map;
                EnemyRoad.Open = (p, from) =>
                {
                    int cx = Mathf.FloorToInt((p.x - m.GridOriginX) / m.GridCell), cy = Mathf.FloorToInt((p.y - m.GridOriginY) / m.GridCell);
                    if (cx < 0 || cy < 0 || cx >= m.GridWidth || cy >= m.GridHeight) return false;
                    int i = cy * m.GridWidth + cx;
                    if (m.GridTerrain.Length == m.GridLevel.Length && (m.GridTerrain[i] == 3 || m.GridTerrain[i] == 1 || m.GridTerrain[i] == 2)) return false;   // rock or water: the corridor runs between the rock walls (his words), a wood inside it is part of it
                    return Mathf.Abs(Ground.At(p.x, p.y) - Ground.At(from.x, from.y)) < 0.5f;   // its own floor: a plateau's edge bounds it too
                };
            }
            foreach (var (_, x, y) in sim.Map.Rifts) enemyRoad.Rifts.Add(new Vector2(x, y));
            var b = content.TryGetValue("buildings", out var bt) ? JObject.Parse(bt) : new JObject();
            if (b["belt"]?["speed"] != null) belts.Speed = (float)b["belt"]["speed"];
            var colors = content.TryGetValue("items", out var it) ? JObject.Parse(it) : new JObject();
            foreach (var name in sim.ItemNames)
            {
                var c = Hex((string)colors[name]?["color"], Color.grey);
                belts.Looks.Add(OakItem(name, c) ?? ItemLook(name, c, hexTex));
            }

            // Buildings
            buildings = Add<BuildingRenderer>("buildings"); Mark("belts and road"); LoadingStage = "belts and road"; LoadingFraction = 7f / BuildSlicesCount; yield return null;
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
                buildings.Makers[k] = root => WorldKit.Model(root, "World/Hex/" + f, hexTex, stoneModel && !buildings.MakingStone ? WoodTint : t, Size(k), shared: true);
            }
            // The outpost: the tent with a fence round it and a red flag (PICKS.md).
            buildings.Makers["outpost"] = root =>
            {
                var tent = WorldKit.Model(root, "World/Hex/tent", hexTex, Color.white, Size("outpost") * 0.6f, shared: true);
                for (int i = 0; i < 4; i++)
                {
                    var side = new GameObject("fence").transform;
                    side.SetParent(root, false);
                    float a = i * 90f;
                    side.position = root.position + Quaternion.Euler(0, a, 0) * Vector3.forward * Size("outpost") * 0.45f;
                    side.rotation = Quaternion.Euler(0, a + 90f, 0);
                    WorldKit.Model(side, "World/Hex/fence_wood_straight", hexTex, Color.white, Size("outpost") * 0.8f, shared: true);
                }
                var flag = new GameObject("flag").transform;
                flag.SetParent(root, false);
                flag.position = root.position + new Vector3(Size("outpost") * 0.35f, 0, Size("outpost") * 0.35f);
                WorldKit.Model(flag, "World/Hex/flag_red", hexTex, Color.white, 1.8f, true, shared: true);
                return tent;
            };
            // A drill on woods is the lumber camp: the lumber mill. On any other node, the mine.
            buildings.Makers["belt_merge"] = root => MergeLook(root, hexTex, 1f, false);   // its arrows: ShowSplitters
            // The upgrade to stone: a dust burst where it stands (the sound is the sim's BuildingUpgraded, SoundPlayer).
            buildings.Upgraded = at =>
            {
                marks.Spawn(GroundMarks.Kind.DustRing, at, 1f, 5f, 0.6f, 0.4f, 0.3f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    marks.Spawn(GroundMarks.Kind.Chip, at + Vector3.up * 1.5f, 0.25f, 0.25f, 0.6f, 0f, 0.3f, new Vector3(Mathf.Cos(a), 0.8f, Mathf.Sin(a)) * 2.5f);
                }
            };
            buildings.Makers["lumber_camp"] = root => CampLook(root, hexTex, Size("lumber_camp"));
            buildings.Makers["mine"] = root => WorldKit.Model(root, "World/Hex/building_mine_blue", hexTex, Color.white, Size("mine"), shared: true);
            buildings.Makers["sawmill"] = root => WorkBenches.Sawmill(root, SizeOr("sawmill", "sawmill"));
            buildings.Makers["mason"] = root => WorkBenches.Mason(root, SizeOr("mason", "mason"));
            buildings.Makers["unloader"] = root => WorkBenches.Unloader(root, SizeOr("unloader", "unloader"));
            buildings.Makers["hearthfire"] = root => { hearth = new HearthLook(root, hexTex); return root.gameObject; };
            // The golden oak models win where content has made one (Art/Models/oak). The stone look is
            // picked below, over every maker.
            foreach (var (kind, file) in OakBuildings)
            {
                if (!Oak.Has(file)) continue;
                string f = file;
                if (kind == "unloader") buildings.Makers[kind] = OakUnloader;
                else buildings.Makers[kind] = root => Oak.Make(root, f);
            }
            if (Oak.Has("belt_merge")) buildings.Makers["belt_merge"] = root => FitAcross(OakHub(root, "belt_merge"), RenderSnapshot.TileSize);   // its arms: ShowSplitters
            // The junction: content's oak model, its arms shown side by side by ShowJunctions.
            if (Oak.Has("belt_junction")) buildings.Makers["belt_junction"] = root => SideArrows(FitAcross(Oak.Make(root, "belt_junction", belts.TreadMaterial), RenderSnapshot.TileSize));
            else buildings.Makers["belt_junction"] = root => MergeLook(root, hexTex, 1f, false);
            // The overflow junction (content's belt_overflow.glb): the junction's parts under belt_overflow_ names plus
            // its gold arrow plate on the front, turned to the sim's rotation like any building; arms by ShowJunctions.
            if (Oak.Has("belt_overflow")) buildings.Makers["belt_overflow"] = root => SideArrows(FitAcross(Oak.Make(root, "belt_overflow", belts.TreadMaterial), RenderSnapshot.TileSize), "belt_overflow_arrow_s_out");   // its front (content "front": south, turned with it) is served first: that arm's arrow yellow; the gold plate stays
            // Stone (Yassine's stone picks, 8 Nov): a building placed or reinforced in stone takes content's
            // <kind>_stone model (or <oak file>_stone) when it exists, same node names as the oak one; else
            // the wooden look above (the tinted hex model or the oak one). Looked up at make time, so the
            // files work the moment content lands them. The renderer remakes a building when its stone flag
            // changes, so a reinforce swaps the model.
            // 17 Nov (Yassine: the volley tower drawn as a box; it was only missing from OakBuildings above): every content building with
            // a model file of its own name in the art table (Art/Models or Art/Feel) and no look yet is drawn from that file. A new row
            // and its file need no line here.
            foreach (var k in sim.BuildingNames)
                if (!string.IsNullOrEmpty(k) && !buildings.HasModel(k) && Oak.Has(k)) { string f = k; bool belt = k.StartsWith("belt_"); buildings.Makers[k] = root => belt ? Oak.Make(root, f, Oak.Tread()) : Oak.Make(root, f); }   // a belt block's _tread takes the belts' tread (feel, 18 Nov: with none it drew the palette)
            foreach (var kind in new List<string>(buildings.Makers.Keys))
            {
                if (kind == "unloader" || kind.StartsWith("belt_") || kind == "hearthfire") continue;
                string k = kind; var wood = buildings.Makers[kind];
                // 18 Nov: level 3 draws <kind>_iron (feel cf2dc17c), falling back to the stone look, then wood.
                // 19 Nov (sim 0996268c): a tier's own model key from content's tiers list comes first, else the levels' files, else wood.
                buildings.Makers[kind] = root => !string.IsNullOrEmpty(buildings.MakingTierModel) && Oak.Has(buildings.MakingTierModel) ? Oak.Make(root, buildings.MakingTierModel)
                    : buildings.MakingLevel >= 3 && LevelFile(k, "_iron") is string iron ? Oak.Make(root, iron)
                    : (buildings.MakingStone || buildings.MakingLevel >= 2) && StoneFile(k) is string sf ? Oak.Make(root, sf) : wood(root);
            }
            // A destroyed building becomes the destroyed model (F14), rubble that stays where it fell.
            // Rubble a little wider than the footprint (2.4 m on the old 2 m tile), the plain block the footprint.
            buildings.Wreck = root => WorldKit.Model(root, "World/Hex/building_destroyed", hexTex, Color.white, buildings.MakingWidth * 1.2f, shared: true);
            buildings.Fallback = root => WorldKit.Box(root, root.position + Vector3.up * 0.75f, Quaternion.identity, new Vector3(buildings.MakingWidth, 1.5f, buildings.MakingWidth), WorldKit.Toon(new Color(0.6f, 0.55f, 0.5f)));

            // Walls: the wood fence for the palisade, the stone wall, the gate piece
            walls = Add<WallRenderer>("walls"); Mark("building looks"); LoadingStage = "building looks"; LoadingFraction = 8f / BuildSlicesCount; yield return null;
            walls.KindNames = sim.WallNames;
            foreach (var (kind, file, length) in WallModels)
            {
                string f = file; float len = length;
                walls.Looks[kind] = new WallRenderer.Look { Piece = r => WorldKit.Model(r, "World/Hex/" + f, hexTex, Color.white, len, shared: true), PieceLength = len };
            }

            walls.Looks["plank"] = new WallRenderer.Look { Piece = WorkBenches.PlankPiece, PieceLength = WorkBenches.PlankLength };
            // Oak: one palisade piece per tile, its model (PalisadeMade long) stretched along the line to the
            // tile. The gate is one model per gate, made GateMade long, stretched to the sim's gate.
            float tile = RenderSnapshot.TileSize;
            if (Oak.Has("palisade")) walls.Looks["palisade"] = new WallRenderer.Look { Piece = r => { var g = Oak.Make(r, "palisade"); g.transform.localScale = new Vector3(1f, 1f, tile / PalisadeMade); return g; }, PieceLength = tile, Exact = true, File = "palisade" };
            if (Oak.Has("gate")) walls.Looks["gate"] = new WallRenderer.Look { Piece = r => { var g = Oak.Make(r, "gate"); g.transform.localScale = new Vector3(1f, 1f, GateLength / GateMade); return g; }, PieceLength = GateLength, Exact = true };
            // Each wall kind by the sim's kind (stone picks, 8 Nov): content's wall_plank and wall_stone (made a tile
            // long, like the palisade) and gate_plank and gate_stone (made GateMade long, like the oak gate). Until a
            // file exists: the plank fence and the hex stone wall above, and the oak gate for every gate.
            if (Oak.Has("wall_plank")) walls.Looks["plank"] = OakWall("wall_plank", PalisadeMade, tile);
            if (Oak.Has("wall_stone")) walls.Looks["stone"] = OakWall("wall_stone", PalisadeMade, tile);
            // feel ca479056: the reinforced wall (base level 3, stone with iron), for the sim kind "reinforced" when it is named.
            if (Oak.Has("wall_reinforced")) walls.Looks["reinforced"] = OakWall("wall_reinforced", PalisadeMade, tile);
            foreach (var g in new[] { "gate_plank", "gate_stone", "gate_reinforced" })
                if (Oak.Has(g)) walls.Looks[g] = OakWall(g, GateMade, GateLength);
                else if (walls.Looks.TryGetValue("gate", out var oakGate)) walls.Looks[g] = oakGate;

            // Any building or wall kind with no model is a bug: say so at start, then show a plain block.
            foreach (var kind in sim.BuildingNames)
                if (!buildings.Makers.ContainsKey(kind)) Debug.LogWarning("WorldGame: no model for building kind " + kind);
            foreach (var kind in sim.WallNames)
                if (!walls.Looks.ContainsKey(kind)) Debug.LogWarning("WorldGame: no model for wall kind " + kind);

            // Enemies: the KayKit skeletons baked into flipbooks (bats are a stand in until the Quaternius bat lands)
            crowd = Add<CrowdRenderer>("enemies"); Mark("walls"); LoadingStage = "walls"; LoadingFraction = 9f / BuildSlicesCount; yield return null;
            crowd.KindNames = sim.EnemyNames;
            var skel = Resources.Load<Texture2D>("Characters/skeleton_texture");
            CrowdBodyOf.Clear();
            // 18:49 range run: the enemy looks (each bakes its walk) were 980 ms in one frame; a frame is given back every 60 ms.
            var lookClock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var name in sim.EnemyNames)
            {
                CrowdRenderer.LastBakePath = null; crowd.Looks.Add(EnemyLook(name, skel)); CrowdBodyOf[name] = CrowdRenderer.LastBakePath ?? "its own model";
                if (lookClock.ElapsedMilliseconds > 60) { LoadingStage = "monsters: " + name; yield return null; lookClock.Restart(); }
            }
            // Our own units from the barracks: real animated models like the hero (UnitLook).
            units = Add<UnitLook>("units");
            units.KindNames = sim.UnitNames;
            units.Scale = CrowdScale;
            FeelHooks.unitModel = id => { foreach (var u in units.All) if (u.Id == id) return u.Model; return null; };

            // Projectiles
            shots = Add<ProjectileRenderer>("projectiles");
            shots.Muzzle = TowerMotion.MuzzleAt;
            shots.ShooterMuzzle = ShooterMuzzle;
            var arrowMesh = MeshOf("Props/arrow");
            foreach (var name in sim.ProjectileNames) shots.Looks.Add(ShotLook(name, arrowMesh));
            shots.BoltLook = -1; for (int i = 0; i < sim.ProjectileNames.Count; i++) if (sim.ProjectileNames[i] == "bolt") shots.BoltLook = i;

            bars = Add<BarLayer>("health bars");
            bars.Kinds = EnemyBars(sim.EnemyNames);
            Mark("crowd, units, shots"); LoadingStage = "crowd, units, shots"; yield return null;
            Sounds = Add<SoundPlayer>("sounds");
            Sounds.Setup(runner, rig, content); Mark("sounds"); LoadingStage = "sounds"; LoadingFraction = 10f / BuildSlicesCount; yield return null;
            Sounds.GroundAt = enemyRoad.GroundAt;
            hits = Add<HitEffects>("hits");
            // A hit is a short pale flash on the body, not a wide ring (rings from several hits
            // overlapped into shapes that read as question marks).
            hits.Color = new Color(1f, 0.95f, 0.8f, 0.95f); hits.Size = 0.11f; hits.Reach = 0.55f; hits.Life = 0.18f;
            planks = Add<HitEffects>("plank bits");
            planks.Color = new Color(0.55f, 0.36f, 0.2f, 1f); planks.Size = 0.22f; planks.Reach = 1.6f; planks.Fall = 0.8f; planks.Life = 0.7f;
            marks = Add<GroundMarks>("ground marks");
            guide = new GuideMarks(transform);   // the guided start's place and thing (12 Nov)
            siteBars = Add<SiteBars>("site bars");
            if (crowd != null) crowd.Marks = marks;
            units.Marks = marks;   // after marks exists (13 Nov: set before it, units had none, so no burning flames)
            if (shots != null) shots.Marks = marks;
            bolts = Add<BoltRenderer>("lightning");
            towers = new TowerMotion(marks, transform);
            gameObject.AddComponent<UnitJets>();   // the pyromancer's short flame jet
            // Each tower's time between shots with the ammo it holds now: content's feeds.<item>.shotsPerSecond.
            var itemNames = sim.ItemNames;
            towers.SecondsPerShot = (kind, item) =>
            {
                var feeds = b[kind]?["feeds"] as JObject;
                if (feeds == null) return 0f;
                var feed = item >= 0 && item < itemNames.Count ? feeds[itemNames[item]] : null;
                float rate = (float?)feed?["shotsPerSecond"] ?? 0f;
                if (rate <= 0f) foreach (var f in feeds.Properties()) { rate = (float?)f.Value["shotsPerSecond"] ?? 0f; if (rate > 0f) break; }
                return rate > 0f ? 1f / rate : 0f;
            };
            FeelHooks.secondsPerShot = towers.SecondsPerShot;   // feel's draws in step with the shots
            // The bosses with a model of their own are drawn by BossLook, the crowd leaves them alone.
            bossLook = Add<BossLook>("bosses"); Mark("effects"); LoadingStage = "effects"; LoadingFraction = 11f / BuildSlicesCount; yield return null;
            bossLook.KindNames = sim.EnemyNames;
            bossLook.Marks = marks;
            // The second wave's creatures: anchors here, every part inside them moved by feel (CreatureMotion).
            creatures = Add<CreatureLook>("creatures");
            creatures.KindNames = sim.EnemyNames;
            creatures.Flying = sim.EnemyFlying;
            FeelHooks.creatures = creatures;
            if (crowd != null) { var skip = bossLook.Kinds(); skip.UnionWith(creatures.Kinds()); skip.ExceptWith(creatures.BakedKinds()); crowd.SkipKinds = skip; crowd.SkipSlot = creatures.IsNear; }
            oakMotion = new OakMotion();
            // A new run disposes the old one first, so its belt hooks never stay subscribed twice.
            makerPass?.Dispose();
            var sawRoot = new GameObject("saw pass").transform;
            sawRoot.SetParent(transform, false);
            makerPass = new MakerPass(sawRoot);
            lights = Add<BuildingLights>("building lights"); Mark("bosses and creatures"); LoadingStage = "bosses and creatures"; LoadingFraction = 12f / BuildSlicesCount; yield return null;
            lights.KindNames = sim.BuildingNames;
            night = Add<NightMood>("night mood");
            night.WallNames = sim.WallNames; night.BuildingNames = sim.BuildingNames; night.Marks = marks;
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
            HeroLook.NodeById = id => nodeIndex.TryGetValue(id, out var ni) ? (nodeLooks[ni].Kind, new Vector2(nodeLooks[ni].Pos.x, nodeLooks[ni].Pos.z)) : ((string, Vector2)?)null;
            hero = new HeroLook(transform, HeroScale);
            // The feel layer's lookups (World/Game/FeelHooks.cs).
            FeelHooks.Reset();
            FeelHooks.SetPortals(portalPlanes);
            FeelHooks.hero = () => hero?.Root;
            FeelHooks.heroModel = () => hero?.Model;
            FeelHooks.RaiseHeroMade(hero.Model); Mark("lights, night, hero"); LoadingStage = "lights, night, hero"; LoadingFraction = 13f / BuildSlicesCount; yield return null;
            FeelHooks.building = id => buildings.Find(id);
            FeelHooks.node = id => nodeRoots.TryGetValue(id, out var t) ? t : null;
            FeelHooks.nodeLeft = id => nodeIndex.TryGetValue(id, out var i) ? nodeLooks[i].Left : 0f;
            FeelHooks.nodeKind = id => nodeIndex.TryGetValue(id, out var i) ? nodeLooks[i].Kind : null;
            FeelHooks.Marks = marks;
            FeelHooks.inSight = (x, z) => runner.Cur.Visible(x, z);
            FeelHooks.worksiteKinds = new HashSet<string>();
            FeelHooks.storeKinds = new HashSet<string>();
            foreach (var name in sim.BuildingNames)
            {
                var role = (string)b[name]?["kind"];
                if (role is "extractor" or "refiner") FeelHooks.worksiteKinds.Add(name);
                if (role is "tower" or "storehouse") FeelHooks.storeKinds.Add(name);
            }
            FeelHooks.towerRoof = id => towers != null ? towers.RoofOf(id) : 0f;
            FeelHooks.makerSides = (kind, rotation) => runner.Sim is RealSim real ? real.MakerSides(kind, rotation) : null;
            FeelHooks.EnemyRaised -= RaisedFromCorpse; FeelHooks.EnemyRaised += RaisedFromCorpse;
            FeelHooks.shake = amount => rig?.Shake(amount);
            FeelHooks.shakeFor = (amount, seconds) => rig?.Shake(amount, seconds);
            FeelHooks.itemNames = runner.Sim.ItemNames;
            FeelHooks.itemLooks = belts.Looks;
            FeelHooks.RaiseRunStarted();

            Debug.Log($"WorldGame: {sim.ItemNames.Count} item looks, {crowd.Looks.Count} enemy looks, {shots.Looks.Count} projectile looks");
            Mark("the rest");
            LastBuildMs = buildClock.ElapsedMilliseconds;
            Debug.Log($"world build: {sim.Map.Name}, {sim.Map.GridWidth} x {sim.Map.GridHeight} cells, {LastBuildMs} ms in all: {buildStages}");
        }
        // Checks (the Range's giant over archers): posed bodies drawn for a slot whose live enemy is not that drawer's kind, and how many
        // posed bodies stand against live enemies of the posed kinds.
        public (int wrong, int drawn, int live) PosedAudit(RenderSnapshot s)
        {
            int wrong = 0, drawn = 0, live = 0; var en = s.Enemies;
            void One<T>(Dictionary<int, T> d, int kind) { foreach (var slot in d.Keys) { drawn++; if (slot >= en.High || !en.Alive[slot] || en.Kind[slot] != kind) wrong++; } }
            One(giants, giantKind); One(cats, catKind); One(clogs, clogKind); One(bombs, exploderKind); One(rams, ramKind);
            if (flyerKinds != null) foreach (var f in flyerKinds) One(f.Drawn, f.Kind);
            var kinds = new HashSet<int> { giantKind, catKind, clogKind, exploderKind, ramKind };
            if (flyerKinds != null) foreach (var f in flyerKinds) kinds.Add(f.Kind);
            for (int i = 0; i < en.High; i++) if (en.Alive[i] && kinds.Contains(en.Kind[i])) live++;
            return (wrong, drawn, live);
        }
        public static long LastBuildMs;
        // The world's loading state, read by ui through the bridge: on from the first frame of a build until the built world drew once.
        public static bool Loading { get => UiGameBridge.WorldLoading; set => UiGameBridge.WorldLoading = value; }
        public static string LoadingStage { get => UiGameBridge.WorldLoadingStage; set => UiGameBridge.WorldLoadingStage = value; }
        public static float LoadingFraction { get => UiGameBridge.WorldLoadingFraction; set => UiGameBridge.WorldLoadingFraction = value; }
        const float BuildSlicesCount = 13;
        bool building;
        System.Collections.IEnumerator BuildThen()
        {
            yield return null;   // one frame for the loading picture before any heavy work
            yield return BuildSlices();
            builtRun = runner.RunNumber;
            ready = true;
            Current = this;
            Hollowtide.UI.UiPortrait.Of = kind => Portrait(kind);   // 18 Nov (ui c6ad414e): the encyclopedia's animated portrait
            Hollowtide.UI.UiPortrait.End = EndPortrait;
            building = false;
            LoadingStage = "first picture"; LoadingFraction = 1f;
            yield return null; yield return null;   // drawn once, then the picture goes
            Loading = false;
        }
        public static float LastStartSeconds; bool menuTimed, playTimed; float playTimedAt;   // checks: the last world build in ms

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
        // The trees in a held camp's reach, drawn pulsing (WorkReach); how bright at the top of a blink; how many this frame (parade).
        ModelStamp[] litStamps;
        const float BlinkBright = 1.7f;
        public static int TreesBlinking;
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
        sealed class NodeLook { public int SimId; public bool Woods, Boulder, Dead, Known = true; public string Kind; public Vector3 Pos; public Quaternion Rot; public float Scale = 1f; public GameObject Root; public GameObject[] Pieces; public GameObject Dry; public int Shown = -1, Row = -1, Round; public float Left = 1f; }
        int nodeFog = -1;
        readonly List<NodeLook> nodeLooks = new List<NodeLook>();
        readonly Dictionary<int, Transform> nodeRoots = new Dictionary<int, Transform>();
        // A node's sim id to its place in nodeLooks. Its row in the snapshot is look.Row.
        readonly Dictionary<int, int> nodeIndex = new Dictionary<int, int>();
        int nodeSig, nodeRound;

        // The looks follow the sim's live nodes, keyed by id: a look for each new one, none for a gone
        // one, and every row found again (rows shift when a node goes). Runs only when the set changed.
        // It reads the snapshot, not NodeRemoved or NodeSprouted: those can be dropped when the event
        // buffer is full and they do not cover a resume. They are for effects.
        void SyncNodes(RenderSnapshot s)
        {
            if (s.NodeSig == 0 || s.NodeSig == nodeSig) return;
            nodeSig = s.NodeSig;
            nodeRound++;
            for (int i = 0; i < s.NodeCount; i++)
            {
                int id = s.NodeId[i];
                if (!nodeIndex.TryGetValue(id, out var at))
                {
                    terrain.AddNode(new NodeView { SimId = id, Id = "node" + id, Kind = s.NodeKind[i], X = s.NodeX[i], Y = s.NodeY[i], Radius = s.NodeRadius[i], Purity = s.NodePurity[i], Amount = s.NodeAmount[i] });
                    if (!nodeIndex.TryGetValue(id, out at)) continue;
                    var born = nodeLooks[at];
                    born.Known = FogRenderer.Off || FogRenderer.Known(s, born.Pos.x, born.Pos.z);
                    if (!born.Woods) born.Root.SetActive(born.Known);
                }
                nodeLooks[at].Row = i;
                nodeLooks[at].Round = nodeRound;
            }
            for (int i = nodeLooks.Count - 1; i >= 0; i--)
            {
                var look = nodeLooks[i];
                if (look.Round == nodeRound) continue;
                if (look.Root != null) Destroy(look.Root);
                nodeRoots.Remove(look.SimId);
                nodeIndex.Remove(look.SimId);
                int last = nodeLooks.Count - 1;
                if (i < last) { nodeLooks[i] = nodeLooks[last]; nodeIndex[nodeLooks[i].SimId] = i; }
                nodeLooks.RemoveAt(last);
            }
        }

        // A blighted filler tree (content's "look": "dead", a98ba55): drawn as a dead tree (prop_dead_tree).
        bool DeadSpot(float x, float y)
        {
            var dead = runner.Sim.Map.DeadNodes;
            for (int i = 0; i < dead.Count; i++) { float dx = dead[i].x - x, dy = dead[i].y - y; if (dx * dx + dy * dy < 0.25f) return true; }
            return false;
        }
        ModelStamp deadTreeStamp;
        ModelStamp feelPine, feelPineLit, feelStump;
        float leafNowP; bool leafNowAutumn, leafNowWinter;
        LeafyStamp leafyLit;
        // A gatherable tree is a pine (feel's conifer) or leafy: content's "tree" per node when the map carries it (to come), else
        // one in three from the node id, the same every run.
        public static bool IsPine(int simId) => pineBySim.TryGetValue(simId, out var pine) ? pine : (simId * 2654435761u) % 3 == 0;
        static readonly Dictionary<int, bool> pineBySim = new Dictionary<int, bool>();

        void DecorateNode(NodeView n, Transform root)
        {
            var rng = new System.Random(n.Id.GetHashCode());
            bool woods = n.Kind == "woods";
            float scale = n.Purity <= 0.5f ? 0.85f : n.Purity >= 2f ? 1.2f : 1f;
            float spread = Mathf.Min(0.95f * scale, n.Radius * 0.4f);
            if (n.SimId != 0) nodeIndex[n.SimId] = nodeLooks.Count;
            if (woods && n.SimId != 0 && runner.Sim is RealSim rsP && rsP.PineNodeIds != null) pineBySim[n.SimId] = n.Id != null && rsP.PineNodeIds.Contains(n.Id);   // content's "tree"
            if (woods)
            {
                // One big tree per node, drawn instanced in ShowNodes (thousands on the wooded maps):
                // no GameObject per tree.
                nodeLooks.Add(new NodeLook { SimId = n.SimId, Kind = n.Kind, Woods = true, Dead = DeadSpot(n.X, n.Y), Root = root.gameObject, Pos = root.position, Rot = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), Scale = scale });
                if (n.SimId != 0) nodeRoots[n.SimId] = root;
                return;
            }
            // A rock node is one big boulder, tree sized (about the node's radius), drawn instanced in
            // ShowNodes through three sizes by the stone left; no heaps of small rocks (Yassine).
            if (n.SimId != 0) { nodeRoots[n.SimId] = root; }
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
            var inArrow = WorldKit.Flat(SideIn);
            var outArrow = WorldKit.Flat(SideOut);
            float top = BeltRenderer.Top;
            void Box(Vector3 local, Quaternion rot, Vector3 size, Material m)
            {
                var b = WorldKit.Box(t, Vector3.zero, Quaternion.identity, size, m).transform;
                b.localPosition = local; b.localRotation = rot; b.localScale = size;
            }
            // Low, so the items sliding across it stay in sight; the crate stands in a corner, out of their way.
            float across = BeltRenderer.ForkSize;
            Box(Vector3.up * (top / 2f - 0.02f), Quaternion.identity, new Vector3(across + 0.02f, top - 0.04f, across + 0.02f), frame);
            Box(Vector3.up * (top - 0.04f), Quaternion.identity, new Vector3(across - 0.16f, 0.02f, across - 0.16f), plate);
            var crate = new GameObject("crate").transform;
            crate.SetParent(t, false);
            crate.localPosition = new Vector3(0.62f, across < RenderSnapshot.TileSize ? 0f : top - 0.03f, 0.62f);
            WorldKit.Model(crate, "World/Hex/crate_A_small", hexTex, Color.white, 0.46f * scale);
            // Chevrons: on a taking side pointing in (red, like a building's input), on the giving side out (blue).
            if (arrows) foreach (var (dir, inward) in new[] { (Vector3.forward, true), (Vector3.right, true), (Vector3.left, true), (Vector3.back, false) })
            {
                var point = inward ? -dir : dir;
                var rot = Quaternion.LookRotation(point);
                var tip = dir * (across / 2f - 0.2f) + point * 0.12f + Vector3.up * (top + 0.05f);
                foreach (float sgn in new[] { -1f, 1f })
                    Box(tip - point * 0.16f + rot * Vector3.right * (sgn * 0.16f), rot * Quaternion.Euler(0, sgn * -45f, 0), new Vector3(0.12f, 0.02f, 0.48f), inward ? inArrow : outArrow);
            }
            return go;
        }

        // Forks: a low plate on the line (items slide across it), an arm to the tile's edge on each side
        // with a neighbour, so the belts meet it; a small crate in one corner.
        // A small faint arrow on each free side of a fork, pointing out (it could split that way), and on
        // each free taking side of a merge, pointing in. A side with a belt, fork or building beside it
        // has no arrow: the belt itself shows the link (Yassine, 5 Nov).
        int splitterBelts = int.MinValue;
        Material forkFrame, forkPlate, forkFree;
        int splitterBuildings = int.MinValue;
        // Each unloader's board shows what it is set to take. Runs every frame: a pick changes no model.
        void ShowUnloaderSigns(RenderSnapshot s)
        {
            int kind = -1;
            if (buildings.KindNames != null) for (int k = 0; k < buildings.KindNames.Count; k++) if (buildings.KindNames[k] == "unloader") kind = k;
            if (kind < 0) return;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (s.BuildingKind[i] != kind) continue;
                var root = buildings.Find(s.BuildingId[i]);
                var sign = root != null ? root.GetComponentInChildren<UnloaderSign>() : null;   // a ruin has none
                if (sign == null) continue;
                int item = s.BuildingUnloaderItem[i];
                sign.Show(item, item >= 0 && item < belts.Looks.Count ? belts.Looks[item] : default);
            }
        }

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
            // Every tile with something on it: a building covers its whole footprint (its centre plus and minus its half width).
            float tile = RenderSnapshot.TileSize;
            var taken = new HashSet<Vector2Int>();
            Vector2Int CellAt(float x, float y) => new Vector2Int(Mathf.FloorToInt(x / tile), Mathf.FloorToInt(y / tile));
            void Take(float x, float y, float half)
            {
                if (half <= 0f) half = tile / 2f;
                var lo = CellAt(x - half + 0.05f, y - half + 0.05f);
                var hi = CellAt(x + half - 0.05f, y + half - 0.05f);
                for (int cx = lo.x; cx <= hi.x; cx++)
                    for (int cy = lo.y; cy <= hi.y; cy++)
                        taken.Add(new Vector2Int(cx, cy));
            }
            for (int b = 0; b < s.BeltCount; b++) Take(s.BeltPosX[b], s.BeltPosY[b], 0f);
            for (int b = 0; b < s.BuildingCount; b++) Take(s.BuildingX[b], s.BuildingY[b], s.BuildingHalf[b]);
            for (int b = 0; b < s.SplitterCount; b++) Take(s.SplitterX[b], s.SplitterY[b], 0f);
            Take(s.HearthX, s.HearthY, 0f);
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };   // 0 north, 1 east, 2 south, 3 west
            bool Free(float x, float y, int side) => !taken.Contains(CellAt(x + sides[side].x * tile, y + sides[side].z * tile));
            void Arms(float x, float y, Vector3 at, float h)
            {
                float size = BeltRenderer.ForkSize, arm = (tile - size) / 2f;
                if (arm <= 0f) return;
                for (int k = 0; k < 4; k++)
                {
                    if (Free(x, y, k)) continue;
                    var mid = at + sides[k] * (size + arm) / 2f;
                    var turn = Quaternion.LookRotation(sides[k]);
                    WorldKit.Box(splitterRoot, mid + Vector3.up * (h / 2f), turn, new Vector3(BeltRenderer.Width, h, arm), forkFrame);
                    WorldKit.Box(splitterRoot, mid + Vector3.up * (h + 0.01f), turn, new Vector3(BeltRenderer.Width - 0.2f, 0.02f, arm), forkPlate);
                }
            }
            // Oak: an arm on each side of a merge or junction where a belt meets it, the one that runs
            // items in where a belt brings them, the one that runs them out where a belt takes them.
            // Their treads scroll with the belts. Forks are gone (7 Nov): the junction does both.
            bool oakMerge = Oak.Has("belt_merge");
            void OakArm(Vector3 at, int side, string file, string arm, Vector3 armDir)
            {
                var frame = Oak.Mesh(file, arm);
                if (frame == null) return;
                var go = new GameObject(arm).transform;
                go.SetParent(splitterRoot, false);
                go.SetPositionAndRotation(at, Quaternion.LookRotation(sides[side]) * Quaternion.Inverse(Quaternion.LookRotation(armDir)));
                go.gameObject.AddComponent<MeshFilter>().sharedMesh = frame;
                go.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Oak.Palette();
                var tread = Oak.Mesh(file, arm + "_tread");
                if (tread == null) return;
                var top = new GameObject(arm + "_tread").transform;
                top.SetParent(go, false);
                top.gameObject.AddComponent<MeshFilter>().sharedMesh = tread;
                top.gameObject.AddComponent<MeshRenderer>().sharedMaterial = belts.TreadMaterial;
            }
            // A merge at rotation 0 takes on north, east and west; rotation turns it clockwise. A junction
            // takes and gives on any side, as the sim's links say. A junction with its own model
            // (belt_junction.glb) shows its arms itself: ShowJunctions.
            int merge = KindIndex("belt_merge"), junction = KindIndex("belt_junction");
            bool junctionModel = Oak.Has("belt_junction");
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int kind = s.BuildingKind[i];
                bool isJunction = kind == junction && junction >= 0;
                if (!isJunction && (kind != merge || merge < 0)) continue;
                if (isJunction && junctionModel) continue;
                int turn = Mathf.RoundToInt(s.BuildingRotation[i] / 90f);
                var at = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                int ins = s.BuildingInSides[i], outs = s.BuildingOutSides[i];
                if (oakMerge)
                    for (int k = 0; k < 4; k++)
                    {
                        if (Free(s.BuildingX[i], s.BuildingY[i], k)) continue;
                        bool giving = ins != 0 || outs != 0 ? (outs & (1 << k)) != 0 : (k - turn + 8) % 4 == 2;   // no links yet: a merge gives on its south side at rotation 0
                        bool taking = ins != 0 || outs != 0 ? (ins & (1 << k)) != 0 : !giving;
                        if (giving) OakArm(at, k, "belt_merge", "belt_merge_arm_back", Vector3.back);
                        else if (taking) OakArm(at, k, "belt_merge", "belt_merge_arm_ahead", Vector3.forward);
                    }
                else Arms(s.BuildingX[i], s.BuildingY[i], at, BeltRenderer.Top - 0.04f);
                if (isJunction) continue;
                foreach (int local in new[] { 0, 1, 3 })
                {
                    int side = (local + turn + 4) % 4;
                    if (Free(s.BuildingX[i], s.BuildingY[i], side)) Chevron(splitterRoot, at + Vector3.up * (BeltRenderer.Top + 0.01f), sides[side], true, forkFree);
                }
            }
        }

        // A model made for a bigger tile (the oak junction was made on the 2 m tile) shrunk across the ground
        // to the width it must fill; its height stays. A model already that wide or smaller is left as it is.
        static GameObject FitAcross(GameObject g, float width)
        {
            if (g == null) return g;
            var bb = WorldKit.Bounds(g.transform);
            float wide = Mathf.Max(bb.size.x, bb.size.z);
            if (wide > width * 1.1f)
            {
                float f = width / wide;
                var sc = g.transform.localScale;
                g.transform.localScale = new Vector3(sc.x * f, sc.y, sc.z * f);
            }
            return g;
        }

        int KindIndex(string name)
        {
            if (buildings.KindNames != null) for (int k = 0; k < buildings.KindNames.Count; k++) if (buildings.KindNames[k] == name) return k;
            return -1;
        }

        // The oak junction's own arms and arrow marks, per side n, e, s, w (n is +z): the rails
        // (belt_junction_arm_<side>) where any belt meets it, the in tread and arrow (_arm_<side>_in,
        // _arrow_<side>_in) where a belt brings items, the out ones where a belt takes them away, nothing
        // on a side with no belt. The paddle (lying along +z) swings to the side the junction last gave on. Set again only when a
        // junction's sides change or its model is made again.
        readonly Dictionary<int, (Transform root, int ins, int outs)> junctionShown = new Dictionary<int, (Transform, int, int)>();
        static readonly string[] SideLetters = { "n", "e", "s", "w" };
        void ShowJunctions(RenderSnapshot s)
        {
            ShowJunctions(s, "belt_junction");
            ShowJunctions(s, "belt_overflow");   // same parts under its own name; its plate stays as made
        }

        void ShowJunctions(RenderSnapshot s, string file)
        {
            int junction = KindIndex(file);
            if (junction < 0 || !Oak.Has(file)) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                if (s.BuildingKind[i] != junction || s.BuildingWrecked[i]) continue;
                var root = buildings.Find(s.BuildingId[i]);
                if (root == null) continue;
                int last = s.BuildingLastOut[i];
                if (last < 4)
                {
                    var paddle = Oak.Find(root, file + "_paddle");
                    if (paddle != null)
                    {
                        var want = Quaternion.Euler(0f, ((last - Mathf.RoundToInt(s.BuildingRotation[i] / 90f)) % 4 + 4) % 4 * 90f, 0f);
                        paddle.localRotation = Quaternion.RotateTowards(paddle.localRotation, want, 720f * dt);
                    }
                }
                int ins = s.BuildingInSides[i], outs = s.BuildingOutSides[i];
                if (junctionShown.TryGetValue(s.BuildingId[i], out var was) && was.root == root && was.ins == ins && was.outs == outs) continue;
                junctionShown[s.BuildingId[i]] = (root, ins, outs);
                int turn = Mathf.RoundToInt(s.BuildingRotation[i] / 90f);
                for (int local = 0; local < 4; local++)
                {
                    int side = (local + turn + 4) % 4;
                    bool isIn = (ins & (1 << side)) != 0, isOut = (outs & (1 << side)) != 0;
                    string l = SideLetters[local];
                    // The arm's frame on every side, so the junction fills its whole tile and a belt beside it meets
                    // wood, not grass (his 09:35 game: a hole between two junctions); tread and arrow only where a belt links.
                    Show(file + "_arm_" + l, true);
                    Show(file + "_arm_" + l + "_in", isIn); Show(file + "_arrow_" + l + "_in", isIn);
                    Show(file + "_arm_" + l + "_out", isOut); Show(file + "_arrow_" + l + "_out", isOut);
                }

                void Show(string node, bool on) { var n = Oak.Find(root, node); if (n != null && n.gameObject.activeSelf != on) n.gameObject.SetActive(on); }
            }
        }

        // A small chevron lying on top of a fork or merge near one side: pointing out of that side, or in.
        static void Chevron(Transform parent, Vector3 centre, Vector3 side, bool inward, Material m)
        {
            var point = inward ? -side : side;
            var rot = Quaternion.LookRotation(point);
            var tip = centre + side * (BeltRenderer.ForkSize / 2f - 0.26f) + point * 0.1f;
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
        // What ShowSockets drew last frame (the groupshake proof logs it per frame): buildings with notches, notches.
        public static int SocketBuildingsShown, SocketNotchesShown;
        void ShowSockets()
        {
            var ui = UiGameBridge.Current;
            if (ui == null) return;
            if (notchIn == null)
            {
                var cube = WorldKit.Primitive(PrimitiveType.Cube);
                // 19 Nov (Yassine: "Red is In, blue is Out and yellow is priority"): were green in and orange out.
                notchIn = new InstancedBatch(cube, WorldKit.Flat(SideIn), false);
                notchOut = new InstancedBatch(cube, WorldKit.Flat(SideOut), false);
                notchUsed = new InstancedBatch(cube, WorldKit.Flat(new Color(0.5f, 0.5f, 0.5f, 0.7f)), false);
                arrowIn = new InstancedBatch(cube, WorldKit.Flat(new Color(1f, 0.6f, 0.55f, 1f)), false);
                arrowOut = new InstancedBatch(cube, WorldKit.Flat(new Color(0.6f, 0.8f, 1f, 1f)), false);
            }
            notchIn.Clear(); notchOut.Clear(); notchUsed.Clear(); arrowIn.Clear(); arrowOut.Clear();
            socketGone.Clear();
            float now = Time.unscaledTime;
            int shownBuildings = 0, shownNotches = 0;
            foreach (var kv in UiGameBridge.Asked)
            {
                if (now - kv.Value > 0.4f) { socketGone.Add(kv.Key); continue; }
                if (!ui.SocketsOf(kv.Key, socketScratch)) continue;
                shownBuildings++; shownNotches += socketScratch.Count;
                foreach (var k in socketScratch)
                {
                    // side in degrees, 0 east and 90 north: the outward direction on the ground.
                    float a = k.angle * Mathf.Deg2Rad;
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
            SocketBuildingsShown = shownBuildings; SocketNotchesShown = shownNotches;
        }

        // Rifts: a wide portal facing the core, a stone arch with a dark tear and a glowing pool at its
        // foot, grey and empty once closed;
        // shown once their spot is seen (or an outpost sees them). Ruins: rubble, dark once looted.
        readonly List<(GameObject root, Material glow, GameObject tear, float x, float y)> riftLooks = new List<(GameObject, Material, GameObject, float, float)>();
        readonly List<PortalPlane> portalPlanes = new List<PortalPlane>();
        readonly List<RiftMotes> riftMotes = new List<RiftMotes>();
        readonly List<Light> riftLamps = new List<Light>();
        readonly List<List<(Transform t, Vector3 home, float phase)>> riftStones = new List<List<(Transform, Vector3, float)>>();
        readonly List<(GameObject root, float x, float y, bool looted)> ruinLooks = new List<(GameObject, float, float, bool)>();
        void BuildRiftsAndRuins(MapView map)
        {
            riftLooks.Clear(); ruinLooks.Clear(); portalPlanes.Clear(); riftMotes.Clear(); riftLamps.Clear(); riftStones.Clear();
            var core = new Vector2(runner.Cur.HearthX, runner.Cur.HearthY);
            var widths = (runner.Sim as RealSim)?.RiftWidths;
            int ri = 0;
            foreach (var (id, x, y) in map.Rifts)
            {
                // The rift's own portal width from the sim (the ranks walk out that wide); 10 m in a film or an old map.
                float w = widths != null && ri < widths.Count && widths[ri] > 0f ? widths[ri] : PortalLook.Width;
                ri++;
                var root = new GameObject("rift " + id).transform;
                root.SetParent(transform, false);
                root.position = WorldKit.ToWorld(x, y);
                // It faces the core in a straight line.
                var toCore = (core - new Vector2(x, y)).normalized;
                var way = new Vector3(toCore.x, 0f, toCore.y);
                if (way == Vector3.zero) way = Vector3.back;
                root.rotation = Quaternion.LookRotation(way);
                var tear = PortalLook.Make(root, w);
                var glow = WorldKit.Toon(new Color(0.45f, 0.15f, 0.6f), null, 0f, new Color(0.6f, 0.2f, 0.9f));
                WorldKit.Box(root, root.TransformPoint(0f, 0.06f, 0.5f), root.rotation, new Vector3(w - 1f, 0.05f, 3f), glow, PrimitiveType.Cylinder);
                riftLooks.Add((root.gameObject, glow, tear, x, y));
                // The warning from dusk (15 Nov, sim bbbebb3: no crowd gathers by day any more): a violet light in the chosen portal
                // that grows from nothing at dusk to full at nightfall, lighting the ground in front of it. Off by day and once closed.
                var lamp = new GameObject("rift warning light").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = new Vector3(0f, PortalLook.HeightFor(w) * 0.45f, 1.5f);
                lamp.type = LightType.Point; lamp.color = new Color(0.65f, 0.25f, 1f); lamp.range = w * 0.8f; lamp.intensity = 0f;
                lamp.shadows = LightShadows.None; lamp.enabled = false;
                riftLamps.Add(lamp);
                // Feel's violet motes rising off the rift (10 Nov): faint by day, strong at night on the one that attacks.
                var motes = root.gameObject.AddComponent<RiftMotes>();
                motes.Radius = w * 0.5f; motes.Strength = 0f;
                riftMotes.Add(motes);
                portalPlanes.Add(new PortalPlane { Centre = root.position, Out = way, Width = w, Height = PortalLook.HeightFor(w) });
                // 16 Nov, the abbey sketch "violet pulses and floating stones around the rifts": 7 small rocks round each rift, made
                // here once with the rift, that hang in the air and drift up and down (RiftStones in ShowRiftsAndRuins).
                var stones = new List<(Transform t, Vector3 home, float phase)>();
                for (int k = 0; k < 7; k++)
                {
                    float a = (k / 7f) * Mathf.PI * 2f + 0.4f;
                    var st = new GameObject("rift stone").transform;
                    st.SetParent(root, false);
                    float rad = w * 0.55f + (k % 3) * 0.6f;
                    var home = root.position + new Vector3(Mathf.Cos(a) * rad, 1.4f + (k % 4) * 0.7f, Mathf.Sin(a) * rad * 0.6f);
                    st.position = home;
                    WorldKit.Model(st, "Hex/rock_single_" + "AB"[k % 2], hexTex, new Color(0.62f, 0.55f, 0.72f), 0.5f + (k % 3) * 0.25f, false, 3f, true);
                    stones.Add((st, home, k * 1.3f));
                }
                riftStones.Add(stones);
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

        // A body stands back up (the necromancer's raise): the crowd or the creature model takes the nearest corpse.
        void RaisedFromCorpse(int id, string kind, Vector3 at, int raiser)
        {
            if (this == null) { FeelHooks.EnemyRaised -= RaisedFromCorpse; return; }
            int slot = SimIds.Slot(id);
            crowd?.Raised(slot, at.x, at.z);
            creatures?.Raised(slot, at);
        }
        void OnDestroy() { FeelHooks.EnemyRaised -= RaisedFromCorpse; UnhookPortrait(); PosedPicksOff(); }

        int riftFog = -1;
        // The rift that attacks tonight: the sim's chosen one when it says (RiftChosen), else any rift with a wave
        // written for tonight (boss nights open both, so both glow).
        static bool Chosen(RenderSnapshot s, int rift)
        {
            if (s.RiftChosen >= 0) return rift == s.RiftChosen;
            return rift < s.RiftCount && s.RiftWave[rift].Count > 0;
        }
        bool portalClosed;
        void ShowRiftsAndRuins(RenderSnapshot s)
        {
            for (int i = 0; i < riftLooks.Count; i++)
            {
                var (root, glow, tear, x, y) = riftLooks[i];
                bool seen = FogRenderer.Off || FogRenderer.Known(s, x, y) || (i < s.RiftCount && s.RiftVisible[i]);
                if (root.activeSelf != seen) root.SetActive(seen);
                // 18 Nov (easy mode): a rift asleep for the whole game is drawn closed and still: no tear, no glow, grey stone resting
                // on the ground, no motes, no warning light, so the player sees it will never open.
                bool dormant = i < s.RiftCount && s.RiftDormant[i];
                bool open = (i >= s.RiftCount || s.RiftOpen[i]) && !dormant;
                if (tear.activeSelf != open) { tear.SetActive(open); portalClosed = true; }
                // A dark violet pool that breathes, not a flat sticker: low base, a soft glow pulse.
                // From dusk (design, 10 Nov "the glowing side") the rift that attacks tonight glows strongly and
                // the others go dim, so the player sees which side to defend.
                float pulse = open ? 0.25f + 0.15f * Mathf.Sin(Time.time * 2.5f + i) : 0f;
                // 16 Nov, the abbey's 12 wide rifts: at 1.6 to 2.2 the pool read as one flat bright magenta disc; the chosen one now
                // breathes up to about 1 (still four times a sleeping one), the warning light does the rest.
                if (open && s.Phase >= 1) pulse = Chosen(s, i) ? (0.7f + 0.25f * Mathf.Sin(Time.time * 3.5f + i)) * Mathf.Max(0.3f, NightMood.Amount) + pulse : pulse * 0.4f;
                glow.SetColor("_EmissionColor", open ? new Color(0.55f, 0.2f, 0.85f) * pulse : Color.black);
                glow.SetColor("_BaseColor", open ? new Color(0.22f, 0.08f, 0.3f) : new Color(0.32f, 0.32f, 0.32f));
                // The floating stones: they drift slowly up and down and turn; a rift that attacks tonight lifts them higher and faster.
                if (i < riftStones.Count)
                {
                    float lift = open && s.Phase >= 1 && Chosen(s, i) ? 1f : 0.4f;
                    foreach (var (st, home, ph) in riftStones[i])
                    {
                        if (st == null) continue;
                        if (dormant) { st.position = home + Vector3.down * 0.15f; st.rotation = Quaternion.Euler(8f * Mathf.Sin(ph), ph * 40f, 6f * Mathf.Cos(ph)); continue; }   // fallen, still
                        st.position = home + Vector3.up * (lift * 0.6f + Mathf.Sin(Time.time * (0.6f + lift * 0.6f) + ph) * 0.35f);
                        st.rotation = Quaternion.Euler(0f, Time.time * 12f + ph * 40f, Mathf.Sin(Time.time * 0.5f + ph) * 10f);
                    }
                }
                // The motes: none by day or once closed; at night the chosen rift up to 1, a sleeping one about 0.3.
                if (i < riftMotes.Count && riftMotes[i] != null)
                    riftMotes[i].Strength = !open ? 0f : NightMood.Amount * (Chosen(s, i) ? 1f : 0.3f);
                if (i < riftLamps.Count && riftLamps[i] != null)
                {
                    float warn = open && s.Phase >= 1 && Chosen(s, i) ? Mathf.Clamp01(NightMood.Amount) : 0f;
                    var lamp = riftLamps[i];
                    // The world's shaders light in two hard steps, so a strong light is a flat magenta slab on the ground (15 Nov, savenight6
                    // pictures at intensity 6, range 1.3 portal widths): soft and short, a glow at the portal's foot.
                    lamp.intensity = warn * (1.2f + 0.3f * Mathf.Sin(Time.time * 3.5f + i));
                    bool lit = warn > 0.01f;
                    if (lamp.enabled != lit) lamp.enabled = lit;
                }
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

        void ShowNodes(RenderSnapshot s)
        {
            SyncNodes(s);
            int n = nodeLooks.Count;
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
            if (treeAutumnShown < 0f) foreach (var st in treeStamps) st.Tint(Color.Lerp(Color.white, AutumnTint, autumn));
            foreach (var st in treeStamps) st.Clear();
            // 18 Nov (feel 928bb145): about half the gatherable trees are feel's leafy ones, turning clump by clump with the season.
            if (leafy == null && Oak.Has("tree_leafy")) leafy = new LeafyStamp(3.4f);
            bool leafyOn = leafy != null && leafy.Ready;
            string seasonName = s.SeasonName ?? "";
            bool leafAutumn = seasonName.Equals("autumn", System.StringComparison.OrdinalIgnoreCase) || seasonName.Equals("fall", System.StringComparison.OrdinalIgnoreCase);
            float leafP = Mathf.Clamp01(SeasonProgressShown >= 0f ? SeasonProgressShown : s.SeasonProgress);
            if (leafyOn) leafy.Clear();
            CutTrees.LeafNow ??= () => (leafNowP, leafNowAutumn, leafNowWinter);   // feel 07be6262: a felled leafy top in the same colours
            leafNowP = leafP; leafNowAutumn = leafAutumn; leafNowWinter = s.Winter;
            bool feelTrees = leafyOn && Oak.Has("tree_conifer") && Oak.Has("tree_stump");
            if (feelTrees)
            {
                var pal = Oak.Picture("oak_palette");
                feelPine ??= new ModelStamp("tree_conifer", pal, Color.white, 3.8f, true);
                feelPineLit ??= new ModelStamp("tree_conifer", pal, Color.white, 3.8f, true);
                feelStump ??= new ModelStamp("tree_stump", pal, Color.white, 0.6f, true);
                leafyLit ??= new LeafyStamp(3.4f);
                feelPine.Clear(); feelPineLit.Clear(); feelStump.Clear(); leafyLit.Clear();
                float pulseF = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f);
                float k = Mathf.Lerp(1f, BlinkBright, pulseF);
                feelPineLit.Tint(Color.white * k); leafyLit.Brighten(k);
            }
            // Trees a held lumber camp would reach blink slowly, about once a second (12 Nov, Yassine after guided-wood: the
            // one small gold square was lost among the trees). The same trees drawn by a second set of stamps whose colour
            // pulses brighter; trees out of reach are drawn as always, nothing on them.
            bool blink = Hollowtide.Bridge.WorkReach.Now && Hollowtide.Bridge.WorkReach.Trees;
            if (blink)
            {
                litStamps ??= new[]
                {
                    new ModelStamp("Hex/tree_single_A", hexTex, Color.white, 3.6f, true),
                    new ModelStamp("Hex/tree_single_B", hexTex, Color.white, 2.8f, true),
                    new ModelStamp("Hex/tree_single_A", hexTex, Color.white, 2.0f, true),
                    new ModelStamp("World/Hex/trees_A_cut", hexTex, Color.white, 1.6f),
                };
                float pulse = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f);
                var lit = Color.Lerp(Color.white, AutumnTint, autumn) * Mathf.Lerp(1f, BlinkBright, pulse);
                foreach (var st in litStamps) { st.Tint(lit); st.Clear(); }
            }
            TreesBlinking = 0;
            var view = WorldKit.GroundRect(rig != null ? rig.Cam : null, 8f);
            bool feelDraws = FeelHooks.NodesDrawnByFeel.Count > 0;
            for (int i = 0; i < n; i++)
            {
                var look = nodeLooks[i];
                if (look.Row < 0 || look.Row >= s.NodeCount) continue;
                float left = s.NodeLeft[look.Row];
                look.Left = left;
                int want = left <= 0f ? 0 : left > 2f / 3f ? 3 : left > 1f / 3f ? 2 : 1;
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
                    if (look.Dead && want > 0 && Oak.Has("prop_dead_tree"))
                    {
                        deadTreeStamp ??= new ModelStamp("prop_dead_tree", Oak.Picture("oak_palette"), Color.white, 3.2f, true);
                        deadTreeStamp.Add(Matrix4x4.TRS(look.Pos, look.Rot, Vector3.one * look.Scale));
                    }
                    else if (feelTrees)
                    {
                        // 18 Nov (design, Yassine: "I still see old trees only"): every gatherable tree from feel's set. Leafy (three
                        // shapes, turning with the seasons) or feel's conifer, by content's "tree" per node when the map carries it, else
                        // from the node id, about two leafy for one pine. Smaller as it is cut; a stump when spent.
                        bool lit = blink && want > 0 && Hollowtide.Bridge.WorkReach.Reaches(look.Pos.x, look.Pos.z, s.NodeRadius[look.Row]);
                        if (lit) TreesBlinking++;
                        var at = Matrix4x4.TRS(look.Pos, look.Rot, Vector3.one * look.Scale * (want == 3 ? 1f : want == 2 ? 0.78f : want == 1 ? 0.55f : 1f));
                        if (want == 0) feelStump.Add(at);
                        else if (IsPine(look.SimId)) (lit ? feelPineLit : feelPine).Add(at);
                        else (lit ? leafyLit : leafy).Add(at, look.SimId, leafP, leafAutumn, s.Winter);
                    }
                    else if (blink && want > 0 && Hollowtide.Bridge.WorkReach.Reaches(look.Pos.x, look.Pos.z, s.NodeRadius[look.Row]))
                    {
                        litStamps[3 - want].Add(Matrix4x4.TRS(look.Pos, look.Rot, Vector3.one * look.Scale));
                        TreesBlinking++;
                    }
                    else if (leafyOn && want > 0 && (look.SimId * 2654435761u) % 2 == 0)
                        leafy.Add(Matrix4x4.TRS(look.Pos, look.Rot, Vector3.one * look.Scale * (want == 3 ? 1f : want == 2 ? 0.78f : 0.55f)), look.SimId, leafP, leafAutumn, s.Winter);
                    else treeStamps[want == 0 ? 3 : 3 - want].Add(Matrix4x4.TRS(look.Pos, look.Rot, Vector3.one * look.Scale));
                    continue;
                }
                if (look.Shown == want) continue;
                look.Shown = want;
                // Rock: one piece per third left.
                for (int k = 0; k < 3; k++) look.Pieces[k].SetActive(k < want);
                look.Dry.SetActive(want == 0);
            }
            foreach (var st in treeStamps) st.Draw();
            if (leafyOn) leafy.Draw();
            if (feelTrees) { feelPine.Draw(); feelPineLit.Draw(); feelStump.Draw(); leafyLit.Draw(); }
            if (blink) foreach (var st in litStamps) st.Draw();
            if (deadTreeStamp != null) { deadTreeStamp.Draw(); deadTreeStamp.Clear(); }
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

        // The buildings the golden oak set has, by content key, and the file each one is in.
        static readonly (string kind, string file)[] OakBuildings =
        {
            ("lumber_camp", "lumber_camp"), ("mine", "mine"), ("sawmill", "saw_table"), ("mason", "mason"), ("forge", "forge"), ("kiln", "kiln"),
            ("combiner", "combiner"), ("pot_maker", "pot_maker"), ("outpost", "outpost"), ("ballista_mast", "ballista_mast"), ("harpoon_pier", "harpoon_pier"), ("barracks", "barracks"), ("storehouse", "storehouse_rack"), ("unloader", "unloader"),
            ("arrow_tower", "arrow_tower"), ("flame_tower", "flame_tower"), ("frost_tower", "frost_tower"), ("catapult", "catapult"),
            ("tesla_tower", "tesla_tower"), ("holy_tower", "holy_tower"),
        };
        const float GateLength = 3f;   // the sim's gate, where a wall crosses a belt
        const float PalisadeMade = 1f, GateMade = 3f;   // how long content made the oak palisade piece and the gate (05536f2)

        // An oak item: made at belt size, standing on y 0, long along z. Arrows and pots take the item's
        // colour (their head and feathers, their glaze); the rest keep the palette's own. Null when missing.
        // 18 Nov (Yassine in winter: "cannot tell what they are"): items on belts, in piles and on the hero never take snow.
        static readonly Dictionary<Color, Material> itemMats = new Dictionary<Color, Material>();
        static Material ItemMaterial(Color tint)
        {
            if (itemMats.TryGetValue(tint, out var m) && m != null) return m;
            m = new Material(Oak.Palette(tint)) { name = "item " + tint, enableInstancing = true };
            m.SetFloat("_NoSnow", 1f);
            itemMats[tint] = m;
            return m;
        }
        static Material NoSnowItem(Material m) { if (m != null && m.HasProperty("_NoSnow")) m.SetFloat("_NoSnow", 1f); return m; }

        static BeltRenderer.ItemLook? OakItem(string name, Color c)
        {
            // 18 Nov (design): arrows ride as a tied packet lying flat, feel's item_<name>_bundle when it is in the art table.
            string file = "item_" + name;
            var bundle = Oak.Mesh(file + "_bundle", file + "_bundle");   // arrow_bundle finds feel's sheaf (item_arrow_bundle_bundle) first
            var mesh = bundle ?? Oak.Mesh(file, file);
            if (mesh == null) return null;
            // feel 6cd78955: a packet carries its own colours (the three arrow kinds told apart): drawn with the plain palette, no tint.
            bool tint = bundle == null && (name.Contains("arrow") || name.EndsWith("_pot"));
            var b = mesh.bounds;
            var look = new BeltRenderer.ItemLook { Mesh = mesh, Material = ItemMaterial(tint ? c : Color.white), Scale = Vector3.one, Size = b.size, Lift = -b.min.y, Turn = Quaternion.identity };
            // An arrow made standing up (taller than it is long) is laid flat along the belt (Yassine liked them lying down): turned a
            // quarter about x, its old z is its new height.
            if (name.Contains("arrow") && b.size.y > Mathf.Max(b.size.x, b.size.z))
            {
                look.Turn = Quaternion.Euler(90f, 0f, 0f);
                look.Size = new Vector3(b.size.x, b.size.z, b.size.y);
                look.Lift = b.max.z;
            }
            return look;
        }

        // A fork or merge's middle square without its arms: ShowSplitters lays an arm on each side that meets something.
        static GameObject OakHub(Transform root, string file)
        {
            var go = Oak.Make(root, file);
            if (go == null) return null;
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                if (tr.name.StartsWith(file + "_arm_")) tr.gameObject.SetActive(false);
            return go;
        }

        // The oak unloader, and a small board on a post behind its crate for UnloaderSign to show the
        // picked item on. The board keeps facing the camera however the building is turned.
        static GameObject OakUnloader(Transform root)
        {
            var go = Oak.Make(root, "unloader");
            if (go == null) return null;
            var wood = WorldKit.Toon(WorkBenches.Planed, null, 2f);
            var post = WorldKit.Box(go.transform, Vector3.zero, Quaternion.identity, Vector3.one, wood).transform;
            post.localPosition = new Vector3(0f, 1.0f, 0.72f); post.localScale = new Vector3(0.08f, 0.7f, 0.08f);
            var sign = new GameObject("sign").transform;
            sign.SetParent(go.transform, false);
            sign.SetPositionAndRotation(go.transform.TransformPoint(new Vector3(0f, 1.42f, 0.72f)), Quaternion.Euler(-35f, 0f, 0f));
            WorldKit.Box(sign, sign.position, sign.rotation, new Vector3(0.9f, 0.06f, 0.76f), wood);
            var board = sign.gameObject.AddComponent<UnloaderSign>();
            board.Reach = 0.66f;
            board.Top = 0.03f;
            return go;
        }

        // An oak gate's bar swings up while something is about to pass through: a belt item, the hero or
        // one of our units within 2 units of the gate's middle; it drops again after.
        readonly Dictionary<Transform, float> gateLift = new Dictionary<Transform, float>();
        public static bool GatesShutForPicture;   // the south gate scene's closed shot (a unit of ours stands in the abbey's gate)
        void LiftGates(RenderSnapshot s, float alpha)
        {
            if (walls == null) return;
            const float Near = 2f * 2f;
            float dt = Time.deltaTime;
            foreach (var (bar, at, rest) in walls.GateBars)
            {
                if (bar == null) continue;
                bool open = !GatesShutForPicture && Close(s.HeroX, s.HeroY);
                for (int i = 0; i < s.BeltItemCount && !open && !GatesShutForPicture; i++) open = Close(s.ItemX[i], s.ItemY[i]);
                for (int i = 0; i < s.Units.High && !open && !GatesShutForPicture; i++) open = s.Units.Alive[i] && Close(s.Units.X[i], s.Units.Y[i]);
                // 18 Nov (design: a gate never opens for monsters): a monster at the gate keeps it drawn shut, even with one of ours beside it.
                for (int i = 0; i < s.Enemies.High && open; i++) if (s.Enemies.Alive[i] && Close(s.Enemies.X[i], s.Enemies.Y[i])) open = false;
                gateLift.TryGetValue(bar, out float lift);
                lift = Mathf.MoveTowards(lift, open ? 1f : 0f, dt * 3f);
                gateLift[bar] = lift;
                float eased = lift * lift * (3f - 2f * lift);
                bar.localRotation = rest * Quaternion.AngleAxis(-80f * eased, Vector3.right);
                // feel d7aaf6fe: the two leaves swing with the bar, door_a +90 about y, door_b -90, both opening toward +x.
                if (walls.GateDoors.TryGetValue(bar, out var leaves))
                    foreach (var (door, restD, turn) in leaves) if (door != null) door.localRotation = restD * Quaternion.AngleAxis(turn * eased, Vector3.up);

                bool Close(float x, float y) { float dx = x - at.x, dy = y - at.z; return dx * dx + dy * dy < Near; }
            }
        }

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
            var look = new BeltRenderer.ItemLook { Material = NoSnowItem(WorldKit.Toon(c, null, 2.5f)), Turn = Quaternion.identity };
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
            return new BeltRenderer.ItemLook { Mesh = mesh, Material = NoSnowItem(WorldKit.Toon(tint, tex, 2.5f)), Scale = Vector3.one * scale, Size = b.size * scale, Lift = -b.min.y * scale, Turn = Quaternion.identity };
        }

        // The crossbow in a baked archer's right hand (12 Nov, first bake pictures: the crowd had none). A live archer gets it from
        // feel at run time (SkinnedMotion, CrossbowShot.Attach), which the bake never runs: the same RogueHooded crossbow is copied
        // into handslot.r here, renderers on (the pack imports it hidden), on its own copies of the materials so the bake's draw
        // order change never touches the hero's crossbow.
        static void BakeCrossbow(GameObject go)
        {
            var model = Hollowtide.World.CrossbowShot.Model();
            Transform hand = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "handslot.r") { hand = t; break; }
            if (model == null || hand == null) { Debug.LogError("crowd bake: bone_archer has no crossbow (no hand slot or no RogueHooded crossbow)"); return; }
            var cb = Object.Instantiate(model, hand, false).transform;
            cb.name = "2H_Crossbow";
            cb.localPosition = Vector3.zero; cb.localRotation = Quaternion.identity;
            cb.gameObject.SetActive(true);
            foreach (var r in cb.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = new Material(mats[i]);
                r.sharedMaterials = mats;
            }
        }

        // 19 Nov (Yassine: "Red is In, blue is Out and yellow is priority"): every in and out marker the world draws, one rule whatever the
        // model's palette. The filter's arrow and the overflow's front plate are the yellow ones (served first).
        public static readonly Color SideIn = new Color(0.9f, 0.2f, 0.15f, 0.95f), SideOut = new Color(0.2f, 0.5f, 1f, 0.95f);
        static Material sideInMat, sideOutMat, sideFirstMat;
        static GameObject SideArrows(GameObject go, string firstArrow = null)
        {
            sideFirstMat ??= WorldKit.Toon(new Color(1f, 0.85f, 0.1f), null, 0f, new Color(0.5f, 0.4f, 0.0f));   // the filter arrow's yellow
            if (go == null) return go;
            sideInMat ??= WorldKit.Toon(new Color(SideIn.r, SideIn.g, SideIn.b), null, 0f, new Color(0.45f, 0.08f, 0.05f));
            sideOutMat ??= WorldKit.Toon(new Color(SideOut.r, SideOut.g, SideOut.b), null, 0f, new Color(0.08f, 0.2f, 0.5f));
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (!n.Contains("_arrow_")) continue;
                var m = n == firstArrow ? sideFirstMat : n.EndsWith("_in") ? sideInMat : n.EndsWith("_out") ? sideOutMat : null;
                if (m == null) continue;
                var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = m; r.sharedMaterials = mats;
            }
            return go;
        }

        CrowdRenderer.KindLook EnemyLook(string name, Texture skel)
        {
            const string atk = Clips.Chop1H, die = Clips.DeathA;
            float s = CrowdScale;
            // The skinned skeletons (12 Nov): baked into the crowd with their live dress and feel's poses, so hundreds cost what
            // runners cost (150 skinned archers: 49 fps against 109). The nearest few stay live (CreatureLook's near set).
            if (CreatureLook.Baked(name))
            {
                var src = CreatureLook.SkinnedSource(name);
                var prefab = Resources.Load<GameObject>(src.model);
                if (prefab != null)
                {
                    (int, string, string)[] poses = name == "bone_archer"
                        ? new[] { (CrowdRenderer.Aim, Clips.Aim2H, "aim"), (CrowdRenderer.Reload, Clips.Aim2H, "reload"), (CrowdRenderer.Shoot, Clips.Aim2H, "shoot"), (CrowdRenderer.FireDraw, Clips.Aim2H, "fire_draw") }
                        : null;
                    string attack = name == "bone_archer" ? Clips.Aim2H : Clips.SpellRaise;
                    var baked = CrowdRenderer.BakeModel(name, prefab, go => { CreatureLook.DressSkinned(go, name); if (name == "bone_archer") BakeCrossbow(go); }, Clips.WalkSkeleton, attack, Clips.DeathSkeleton,
                        poses, (pose, t01, model) => FeelHooks.RaiseBakePose(name, pose, t01, model), src.size);
                    return baked;
                }
            }
            return name switch
            {
                "runner" => CrowdRenderer.Bake("Characters/Skeleton_Minion", skel, Color.white, Color.black, Clips.RunC, atk, die, s),
                "husk" => CrowdRenderer.Bake("Characters/Skeleton_Warrior", skel, Color.white, Color.black, Clips.WalkSkeleton, atk, die, s * 1.1f),
                "fire_elemental" => CrowdRenderer.Bake("Characters/Skeleton_Mage", skel, new Color(1f, 0.45f, 0.3f), new Color(0.6f, 0.15f, 0.02f), Clips.WalkA, Clips.Spellcast, die, s),
                "ice_elemental" => CrowdRenderer.Bake("Characters/Skeleton_Mage", skel, new Color(0.5f, 0.75f, 1f), new Color(0.08f, 0.2f, 0.45f), Clips.WalkA, Clips.Spellcast, die, s),
                "ghost" => CrowdRenderer.Bake("Characters/Skeleton_Rogue", skel, new Color(0.8f, 0.95f, 1f), new Color(0.2f, 0.25f, 0.3f), Clips.IdleB, atk, die, s, 0.3f),
                "bat" => CrowdRenderer.Bake("Characters/Skeleton_Rogue", skel, new Color(0.45f, 0.35f, 0.6f), Color.black, Clips.RunC, atk, die, s * 0.6f, 2.2f),
                // 19 Nov (feel b11895b2, Yassine: the exploder runs on the ground): the bat's body, on the ground; its TNT is WorldGame.Exploder.
                "exploder" => BakeExploder(skel, die, s),
                "golem" => CrowdRenderer.Bake("Characters/Skeleton_Warrior", skel, new Color(0.6f, 0.58f, 0.55f), Color.black, Clips.WalkSkeleton, atk, die, s * 1.8f),
                "rift_mother" => CrowdRenderer.Bake("Characters/Skeleton_Warrior", skel, new Color(0.75f, 0.35f, 0.75f), new Color(0.2f, 0.02f, 0.2f), Clips.WalkSkeleton, atk, die, s * 2.3f),
                // The bosses, until content's models come: the golem three times as big.
                "bone_hound" or "rift_ox" or "bone_dragon" or "skull_colossus" => CrowdRenderer.Bake("Characters/Skeleton_Warrior", skel, new Color(0.6f, 0.58f, 0.55f), Color.black, Clips.WalkSkeleton, atk, die, s * 1.8f * 3f),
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

        // A wall line's look from a to b (world points) under a parent, for the UI's wall ghost and the wall
        // upgrade preview: the same pieces the world lays for that kind (palisade, plank, stone, gate,
        // gate_plank, gate_stone). Null for a kind with no look.
        public GameObject MakeWallLook(string kind, Vector3 a, Vector3 b, Transform parent)
        {
            var t = walls != null ? walls.Lay(kind, a, b, parent) : null;
            return t != null ? t.gameObject : null;
        }

        // The same look fitted to new ends, for the UI's pooled wall ghost (WallRenderer.Refit). False: make it again with MakeWallLook.
        public bool RefitWallLook(GameObject look, string kind, Vector3 a, Vector3 b) => walls != null && look != null && walls.Refit(look.transform, kind, a, b);

        // Content's stone model for a building kind: <kind>_stone, else <its oak file>_stone. Null when neither exists.
        static string LevelFile(string kind, string suffix)
        {
            if (Oak.Has(kind + suffix)) return kind + suffix;
            foreach (var (k, file) in OakBuildings)
                if (k == kind && file != kind && Oak.Has(file + suffix)) return file + suffix;
            return null;
        }
        static string StoneFile(string kind)
        {
            if (Oak.Has(kind + "_stone")) return kind + "_stone";
            foreach (var (k, file) in OakBuildings)
                if (k == kind && file != kind && Oak.Has(file + "_stone")) return file + "_stone";
            return null;
        }

        // An oak wall piece made `made` metres long, stretched along the line to `length`, laid as it is.
        static WallRenderer.Look OakWall(string file, float made, float length) => new WallRenderer.Look
        {
            Piece = r => { var g = Oak.Make(r, file); g.transform.localScale = new Vector3(1f, 1f, length / made); return g; },
            PieceLength = length, Exact = true, File = file,
        };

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
                "holyPulse" => new Color(1f, 1f, 0.8f), "rock" => new Color(0.55f, 0.53f, 0.5f), "skullRock" => new Color(0.9f, 0.87f, 0.78f), "firePot" => new Color(0.8f, 0.2f, 0.1f),
                "icePot" => new Color(0.2f, 0.6f, 0.75f), _ => Color.white,
            };
            // Trails and lights for the hot, cold and heavy shots; plain arrows fly clean.
            bool hot = name == "flame" || name == "fireArrow" || name == "firePot";
            bool cold = name == "frost" || name == "icePot";
            var trail = hot || cold || (name == "rock" || name == "skullRock") ? WorldKit.Flat(new Color(c.r, c.g, c.b, 0.55f)) : null;
            var light = hot ? new Color(1f, 0.55f, 0.2f, 1f) : cold ? new Color(0.5f, 0.8f, 1f, 1f) : name == "arc" || name == "holyPulse" ? new Color(1f, 0.95f, 0.6f, 1f) : new Color(0, 0, 0, 0);
            // How high it arcs: arrows a little, pots and rocks a lot, bolts of flame and frost almost flat.
            float arc = (name == "rock" || name == "skullRock") ? 5f : name.Contains("Pot") ? 4f : name.Contains("rrow") ? 2.5f : 0.6f;
            // 18 Nov (feel 46e8e0b2): a projectile with a model file of its own name (Art/Feel/missiles: arrow, stoneArrow, ironArrow,
            // bolt, stoneBolt, ironBolt) is drawn from it, tip at its origin, flying point first. Volleys draw their own twelve arrows.
            // feel 2beeebdc: the catapult's rock from its own file, tumbling, keeping its high throw and its dust trail.
            // 19 Nov night (Yassine: a real skull in flight; feel 384aac6f skull_rock, the runner's own head): same flight as our rock.
            if ((name == "rock" || name == "skullRock") && ModelShot(name == "skullRock" && ArtTable.Model("skull_rock") != null ? "skull_rock" : "rock", 14f, arc) is ProjectileRenderer.Look rk) { rk.ArcOfThrow = 0.25f; rk.Trail = trail; rk.Spin = 1.3f; return rk; }
            if (!name.Contains("olley") && name != "fireArrow" && name != "rock" && ModelShot(name, name.Contains("olt") ? 30f : 18f, name.Contains("olt") ? 1f : arc) is ProjectileRenderer.Look own) return own;
            if (name.Contains("rrow") && arrow != null)
                return new ProjectileRenderer.Look { Mesh = arrow, Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * 1.4f, Turn = Quaternion.Euler(90, 0, 0), Speed = 18f, Arc = arc, Trail = name == "fireArrow" ? null : trail, Light = light, Fireball = name == "fireArrow" ? 0.35f : 0f };
            // 17 Nov (Yassine's new ballista, feel's ballista_bolt.glb): the bolt is its own wooden model, tip at its origin and the
            // shaft back along -z, so it flies point first along the arc; one mesh, its own palette material made instanced. A gentle
            // drop (1 m at the middle of a long shot). The sphere stays as the fallback while the model is not in the art table.
            if (name == "bolt")
            {
                var bp = ArtTable.Model("ballista_bolt");
                var mf = bp != null ? bp.GetComponentInChildren<MeshFilter>() : null;
                var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
                if (mf != null && mr != null && mr.sharedMaterial != null)
                    return new ProjectileRenderer.Look { Mesh = mf.sharedMesh, Material = new Material(mr.sharedMaterial) { name = "ballista bolt", enableInstancing = true }, Scale = mf.transform.lossyScale, Turn = mf.transform.rotation, Speed = 30f, Arc = 1f };
            }
            float size = (name == "rock" || name == "skullRock") ? 0.6f : name.Contains("Pot") ? 0.5f : 0.35f;   // the rock 0.6 m across (design, 9 Nov)
            // The fire pot is the fireball picture (0.7 m) in place of a ball; the flame shot is drawn as
            // a cone from the tower (FlameCone), so its own ball is hidden.
            if (name == "firePot") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Light = light, Fireball = 0.7f, Hidden = true };
            if (name.Contains("olley")) return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Hidden = true };   // twelve arrows of its own (WorldGame.Volley)
            if (name == "arc") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Hidden = true };   // drawn as a bolt on landing
            if (name == "flame") return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f), Scale = Vector3.one * size, Arc = arc, Light = light, Hidden = true };
            if (!((name == "rock" || name == "skullRock") || name.Contains("Pot") || name == "frost" || name == "holyPulse")) StandIns.Add("projectile " + name + " (a plain ball)");
            return new ProjectileRenderer.Look { Mesh = WorldKit.Primitive(PrimitiveType.Sphere), Material = WorldKit.Toon(c, null, 2f, c * 0.6f), Scale = Vector3.one * size, Speed = 14f, Arc = arc, Trail = trail, Light = light, ArcOfThrow = (name == "rock" || name == "skullRock") ? 0.25f : 0f };
        }

        static ProjectileRenderer.Look ModelShot(string file, float speed, float arc)
        {
            var mp = ArtTable.Model(file);
            var mf = mp != null ? mp.GetComponentInChildren<MeshFilter>() : null;
            var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || mr.sharedMaterial == null) return null;
            return new ProjectileRenderer.Look { Mesh = mf.sharedMesh, Material = new Material(mr.sharedMaterial) { name = file + " shot", enableInstancing = true }, Scale = mf.transform.lossyScale, Turn = mf.transform.rotation, Speed = speed, Arc = arc };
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
        // 18 Nov (Yassine: "a circle" of shadow that follows the camera, only with a low sun): the shadow range is a 30 m ball round
        // the camera, and past it nothing casts. With a low sun the long shadows stop dead on that ball's edge, an arc that travels
        // with the view. The range now reaches past the far edge of the screen (the camera's distance and a margin), a low sun's
        // shadows a little softer. The look panel's chosen reach stays the floor. AutoShadowReach off: the old fixed 30 m (pictures).
        public static bool AutoShadowReach = true;
        float shadowFloor = -1f, shadowSet = -1f;
        public float ShadowReachNow { get; private set; }
        void ShadowReach(float sunUp)
        {
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp == null) return;
            if (shadowFloor < 0f || !Mathf.Approximately(urp.shadowDistance, shadowSet)) shadowFloor = urp.shadowDistance;   // first look, or the look panel moved it
            float want = shadowFloor;
            // In 10 m steps, so zooming does not resize the shadow map every frame (that shimmers too).
            if (AutoShadowReach && rig != null) want = Mathf.Clamp(Mathf.Max(shadowFloor, Mathf.Ceil((rig.Distance * 1.8f + 20f) / 10f) * 10f), shadowFloor, 120f);
            if (!Mathf.Approximately(want, urp.shadowDistance)) urp.shadowDistance = want;
            shadowSet = urp.shadowDistance; ShadowReachNow = shadowSet;
            sun.shadowStrength = AutoShadowReach ? Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(14f, 35f, sunUp)) : 1f;
        }

        void Light(RenderSnapshot s)
        {
            float dt = Time.deltaTime;
            dayness = Mathf.MoveTowards(dayness, s.Phase == 0 ? 1f : s.Phase == 1 ? 0.55f : 0f, dt / 3f);
            duskness = Mathf.MoveTowards(duskness, s.Phase == 1 ? 1f : 0f, dt / 3f);
            winter = Mathf.MoveTowards(winter, s.Winter ? 1f : 0f, dt / 4f);
            bool isAutumn = string.Equals(s.SeasonName, "autumn", System.StringComparison.OrdinalIgnoreCase) || string.Equals(s.SeasonName, "fall", System.StringComparison.OrdinalIgnoreCase);
            autumn = Mathf.MoveTowards(autumn, isAutumn ? 1f : 0f, dt / 4f);
            if (Mathf.Abs(autumn - treeAutumnShown) > 0.01f || PropLayer.LeafMaterials.Count != leavesTinted)
            {
                treeAutumnShown = autumn;
                var tint = Color.Lerp(Color.white, AutumnTint, autumn);
                foreach (var m in treeTints) if (m != null) m.SetColor("_BaseColor", treeBase[m] * tint);
                if (treeStamps != null) foreach (var st in treeStamps) st.Tint(tint);
                // 16 Nov: the map decoration's pines (PropLayer.LeafMaterials) take the same one season tint.
                foreach (var m in PropLayer.LeafMaterials) if (m != null) m.SetColor("_BaseColor", tint);
                leavesTinted = PropLayer.LeafMaterials.Count;
            }
            var daySun = new Color(1f, 0.95f, 0.85f);
            var duskSun = new Color(1f, 0.6f, 0.35f);
            var nightSun = new Color(0.45f, 0.55f, 1f);
            // 19 Nov (sim rules 56, design): on a full moon night (from dusk) the night light is colder and brighter; a blood moon's red.
            fullMoon = Mathf.MoveTowards(fullMoon, (s.Moon == 2 || s.Moon == 3) && s.Phase != 0 ? 1f : 0f, dt / 3f);
            if (s.Moon == 3) bloodMoon = true; else if (s.Moon == 2) bloodMoon = false;
            nightSun = Color.Lerp(nightSun, bloodMoon ? new Color(1f, 0.5f, 0.45f) : new Color(0.75f, 0.85f, 1.15f), fullMoon);
            var sunCol = Color.Lerp(Color.Lerp(nightSun, daySun, dayness), duskSun, duskness * 0.8f);
            sun.color = sunCol;
            sun.intensity = Mathf.Lerp(0.95f, 1.3f, dayness) + 0.25f * fullMoon * (1f - dayness);   // 11 Nov: night is a cool colour mood, not darkness (was 0.75)
            ShowMoon();
            // 18 Nov (Yassine: the sun moves across the sky): by the sim's own clock (pause and speed follow), how far into the day or
            // dusk we are: the sun rises in the east (warm, low), climbs to noon, sinks west, and dusk is its sunset, never under 14
            // degrees so buildings stay readable; the night keeps the cool moon from the north. Its shadows turn and lengthen with it.
            if (s.Phase != sunPhase) { sunPhase = s.Phase; sunPhaseLen = Mathf.Max(1f, s.SecondsLeftInPhase); }
            sunPhaseLen = Mathf.Max(sunPhaseLen, s.SecondsLeftInPhase);
            float through = Mathf.Clamp01(1f - s.SecondsLeftInPhase / sunPhaseLen);
            float sunUp, sunAround; Color warm;
            // 18 Nov, later (Yassine: "forget the moving sun", the shadows still trembled): the sun stands at one pleasant angle all day
            // and dusk, so shadows never move; only its COLOURS keep the time of day: sunrise tones at the day's start, warming into
            // sunset tones through dusk. The night keeps the cool moon from the north.
            const float DayUp = 45f, DayAround = 30f;
            if (s.Phase == 0) { sunUp = DayUp; sunAround = DayAround; warm = Color.Lerp(new Color(1f, 0.72f, 0.5f), Color.white, Mathf.Clamp01(through * 6f)); }
            else if (s.Phase == 1) { sunUp = DayUp; sunAround = DayAround; warm = Color.Lerp(new Color(1f, 0.78f, 0.55f), new Color(1f, 0.55f, 0.32f), through); }
            else { sunUp = 40f; sunAround = 160f; warm = Color.white; }
            // 18 Nov (Yassine: mountain and tower shadows tremble as the sun moves): a sun turning a hair every frame makes the shadow map
            // shimmer. Its angles now move in 0.25 degree steps, each step taken at once (a shadow shifts by a few centimetres, not seen as a
            // jump), so between steps the light and its shadows are perfectly still, at any game speed. Only a big change (night falling,
            // a phase jump) still eases over.
            const float SunStep = 0.25f;
            var sunWant = Quaternion.Euler(Mathf.Round(sunUp / SunStep) * SunStep, Mathf.Round(sunAround / SunStep) * SunStep, 0f);
            if (Quaternion.Angle(sun.transform.rotation, sunWant) > 3f) sun.transform.rotation = Quaternion.RotateTowards(sun.transform.rotation, sunWant, 40f * dt);
            else if (sun.transform.rotation != sunWant) sun.transform.rotation = sunWant;
            if (s.Phase != 2) sun.color = sunCol * warm;
            SunHeight = sunUp; SunAround = sunAround;
            ShadowReach(sunUp);
            // 11 Nov (Yassine after night 6: "I couldn't follow what was happening"): the night ambient lifted so a big base
            // stays readable, still blue and cool (was 0.17, 0.21, 0.40).
            var amb = Color.Lerp(new Color(0.27f, 0.32f, 0.52f), new Color(0.36f, 0.4f, 0.47f), dayness);
            Shader.SetGlobalFloat("_HollowtideNight", 1f - dayness);   // the bodies' rim light grows at night (WorldToon)
            Shader.SetGlobalColor("_HollowtideAmbient", amb);
            Shader.SetGlobalFloat("_HollowtideSnow", winter);   // snow on every face that looks up (WorldToon)
            // Buildings, walls and bodies wear patches (13 Nov, Yassine: "snow residuals"): the three numbers in one place.
            Shader.SetGlobalFloat("_HollowtidePatchCover", PatchCover);
            Shader.SetGlobalFloat("_HollowtidePatchUp", PatchUp);
            Shader.SetGlobalFloat("_HollowtidePatchSize", PatchSize);
            // Past the map: the skirt and the clear colour share the season's land colour, dimmed at night (was a sky blue by day
            // and near black by night, which showed as a black band past the far edge).
            var edge = Color.Lerp(Color.Lerp(EdgeSummer, EdgeAutumn, autumn), EdgeWinter, winter) * Mathf.Lerp(0.42f, 1f, dayness);
            edge.a = 1f;
            EdgeNow = edge;
            if (skirt != null) skirt.SetColor("_BaseColor", edge);
            rig.Cam.backgroundColor = edge;
            // A painted ground keeps its own colours (the shader's snow whitens it in winter); the plain one is tinted.
            // Winter's white comes from the shader's patchy snow on every map now, so the ground keeps its own colour.
            ground.SetColor("_BaseColor", (groundPainted ? Color.white * new Color(0.94f, 1f, 0.94f) : GrassSummer) * Mathf.Lerp(0.88f, 1.02f, dayness));   // 18 Nov: a touch brighter by day, the painted ground nudged from yellow toward green
        }

        // A flat skirt far wider than any view, a little under the map's ground so it never shows through it; lit by nothing
        // (its colour is set each frame with the light, so it matches the clear colour exactly), casts and takes no shadow.
        void BuildSkirt()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "edge skirt";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(SkirtSize, SkirtSize, 1f);
            skirt = WorldKit.Flat(EdgeSummer);   // the flat unlit colour (in Resources, so in every build)
            skirt.renderQueue = 1990;   // drawn before everything, writing no depth: anything on the map draws over it
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = skirt;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // The core, a dummy 2 by 2 until the real one arrives (DESIGN.md, 5 Nov 13:40). It grows with its
        // level, placeholder art from the sets we have. Always a stone plinth with a tall standing stone
        // and a glowing crystal set in its top (Yassine, 5 Nov: no fire); then 2 a stone ring round it,
        // 3 iron braziers, 4 crystal lights, 5 banners. Each stage adds to the ones before.
        sealed class HearthLook
        {
            readonly Transform root;
            const float GemHeight = 3.5f;
            Transform gem;
            Light light;
            readonly Texture hexTex;

            // The oak core (Art/Models/oak/hearthfire.glb): its fence and its crystal on top, which turns.
            readonly bool oak;
            readonly Vector3 gemHome;

            Light MakeLight(Vector3 at)
            {
                var lg = new GameObject("light").transform;
                lg.SetParent(root, false);
                lg.position = at;
                var l = lg.gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.55f, 0.82f, 1f);
                return l;
            }

            public HearthLook(Transform root, Texture hexTex)
            {
                this.root = root;
                this.hexTex = hexTex;
                if (BuildFeelBase()) return;
                if (BuildBase()) return;
                var oakModel = Oak.Make(root, "hearthfire");
                var oakGem = oakModel != null ? Oak.Find(oakModel.transform, "hearthfire_crystal") : null;
                if (oakGem != null)
                {
                    oak = true;
                    gem = oakGem;
                    gemHome = gem.localPosition;
                    light = MakeLight(gem.position);
                    return;
                }
                if (oakModel != null) UnityEngine.Object.Destroy(oakModel);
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
                light = MakeLight(c0 + Vector3.up * GemHeight);
            }

            // ---- 16 Nov (Yassine): the main base, a tall wooden building that visibly takes in the belts, one look per level ----
            // KayKit Medieval Hexagon pieces (CC0, vendor/): 1 a hut, 2 a hall, 3 the hall on a stone base, 4 a tower over the hall,
            // 5 a keep. Every level has an open gate in the middle of each side with a plank lip in front, where belts plug in, so a
            // newcomer reads "bring everything here". Footprint 4 by 4 tiles. All five are made once and static batched (one draw per
            // material and level); Grow only switches which one shows. The crystal, small, floats over the roof of the level shown.
            GameObject[] levels;
            readonly float[] levelTop = new float[6];
            int levelShown = -1;
            const float Foot = 4f;   // tiles across, content's hearthfire "tiles"

            bool BuildBase()
            {
                if (ArtTable.Model("building_home_A_blue") == null && Resources.Load<GameObject>("Hex/building_home_A_blue") == null) return false;
                float tile = Hollowtide.Game.GameContent.TileSize, w = Foot * tile;
                var c0 = root.position;
                var wood = WorldKit.Toon(new Color(0.55f, 0.38f, 0.22f));
                var stone = WorldKit.Toon(new Color(0.56f, 0.56f, 0.6f));
                levels = new GameObject[6];
                var plank = WorldKit.Toon(new Color(0.72f, 0.52f, 0.3f));
                for (int lv = 1; lv <= 5; lv++)
                {
                    var lr = new GameObject("base level " + lv).transform;
                    lr.SetParent(root, false);
                    // 16 Nov, design after the first pictures: every level fills the 4 by 4 footprint and reads as THE main building from
                    // play height; wood dominant on 1 to 3 ("a tall wooden main base"), stone on 4 and 5.
                    // The floor: a timber deck on 1 and 2, a raised timber platform on posts on 3, the stone plinth on 4 and 5.
                    float floor;
                    if (lv <= 2) { WorldKit.Box(lr, c0 + Vector3.up * 0.15f, Quaternion.identity, new Vector3(w * 0.96f, 0.3f, w * 0.96f), wood); floor = 0.3f; }
                    else if (lv == 3)
                    {
                        WorldKit.Box(lr, c0 + Vector3.up * 0.95f, Quaternion.identity, new Vector3(w * 0.96f, 0.3f, w * 0.96f), wood);
                        foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                            WorldKit.Box(lr, c0 + new Vector3(sx * w * 0.42f, 0.4f, sz * w * 0.42f), Quaternion.identity, new Vector3(0.35f, 0.8f, 0.35f), wood);
                        floor = 1.1f;
                    }
                    else { WorldKit.Box(lr, c0 + Vector3.up * 0.3f, Quaternion.identity, new Vector3(w * 0.96f, 0.6f, w * 0.96f), stone); floor = 0.6f; }
                    GameObject Piece(string file, float size, float y, float turn = 0f)
                    {
                        var t = new GameObject(file).transform;
                        t.SetParent(lr, false);
                        t.position = c0 + Vector3.up * y;
                        t.rotation = Quaternion.Euler(0f, turn, 0f);
                        return WorldKit.Model(t, "Hex/" + file, hexTex, Color.white, size, false, 3f, true);
                    }
                    float Top() { var bb = WorldKit.Bounds(lr); return bb.max.y - c0.y; }
                    switch (lv)
                    {
                        case 1: Piece("building_home_A_blue", w * 0.9f, floor); break;
                        case 2: Piece("building_tavern_blue", w * 0.92f, floor); break;
                        case 3: Piece("building_tavern_blue", w * 0.92f, floor); Piece("building_home_A_blue", w * 0.5f, Top() - 0.3f, 90f); break;
                        case 4: Piece("building_tower_base_blue", w * 0.92f, floor); Piece("building_tower_A_blue", w * 0.6f, Top() - 0.05f); break;
                        default: Piece("building_castle_blue", w * 0.96f, floor); break;
                    }
                    float top = Top();
                    // The four belt doorways (design: "a clear doorway, the lip a full tile out, seen from play height on all four sides"):
                    // two posts and a lintel at the middle of each side, and a plank lip a whole tile long sticking out on the ground.
                    var frame = lv <= 3 ? wood : stone;
                    for (int side = 0; side < 4; side++)
                    {
                        var outv = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                        var across = new Vector3(outv.z, 0f, -outv.x);
                        var edge = c0 + outv * (w * 0.5f);
                        float doorW = tile * 1.1f, doorH = 1.9f;
                        foreach (float sgn in new[] { -1f, 1f })
                            WorldKit.Box(lr, edge + across * (sgn * (doorW * 0.5f + 0.12f)) + Vector3.up * (doorH * 0.5f), Quaternion.LookRotation(outv), new Vector3(0.24f, doorH, 0.3f), frame);
                        WorldKit.Box(lr, edge + Vector3.up * (doorH + 0.12f), Quaternion.LookRotation(outv), new Vector3(doorW + 0.5f, 0.24f, 0.3f), frame);
                        WorldKit.Box(lr, edge + outv * (tile * 0.5f) + Vector3.up * 0.05f, Quaternion.LookRotation(outv), new Vector3(doorW, 0.1f, tile), plank);
                    }
                    // 16 Nov, the abbey sketch's "tattered prayer banners beside the bonfire": two red banners on poles flanking the
                    // south doorway, on every level (the KayKit dungeon banner, plain red over our toon).
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        var bn = new GameObject("banner").transform;
                        bn.SetParent(lr, false);
                        bn.position = c0 + new Vector3(sgn * (tile * 1.1f + 0.6f), 0f, -(w * 0.5f + 0.5f));
                        bn.rotation = Quaternion.Euler(0f, 180f, 0f);
                        WorldKit.Model(bn, "Decor/banner_patternA_red", null, new Color(0.75f, 0.12f, 0.1f), 2.4f, true, 3f, true);
                    }
                    levelTop[lv] = top;
                    levels[lv] = lr.gameObject;
                    // 16 Nov, first pictures: the buildings did not show while the gates did. Static batching is left out until that is
                    // understood (a handful of renderers per level costs nothing); each level says what it holds, for the check log.
                    var parts = new List<string>();
                    foreach (var rd in lr.GetComponentsInChildren<Renderer>(true))
                        parts.Add($"{rd.name} {(rd.enabled ? "on" : "off")} {rd.bounds.size.x:0.0}x{rd.bounds.size.y:0.0}x{rd.bounds.size.z:0.0} at {rd.bounds.center - c0} {(rd.sharedMaterial != null ? rd.sharedMaterial.shader.name : "no material")}{(rd is MeshRenderer && rd.GetComponent<MeshFilter>()?.sharedMesh == null ? " NO MESH" : "")}");
                    Debug.Log($"base look: level {lv}: {parts.Count} renderers: " + string.Join("; ", parts));
                    lr.gameObject.SetActive(false);
                }
                gem = WorldKit.Box(root, c0 + Vector3.up * (levelTop[1] + 0.6f), Quaternion.identity, new Vector3(0.35f, 0.55f, 0.35f), WorldKit.Flat(new Color(0.45f, 0.9f, 1f, 1f))).transform;
                light = MakeLight(gem.position);
                Debug.Log($"base look: 5 levels, tops {levelTop[1]:0.0} {levelTop[2]:0.0} {levelTop[3]:0.0} {levelTop[4]:0.0} {levelTop[5]:0.0} m");
                return true;
            }

            // 18 Nov (feel f26c0bf4, design: wire it now): feel's main base, hearthfire_base_1/2/3, one per base level (3 and up: the
            // third). 24 bays round its 6 m sides, each a wall or a roll-up door: a bay is a door exactly where a belt tile ends at it
            // or leaves from it; its door rolls up over 0.5 s when the belt joins and down when it goes. The crystal and the light sit at
            // hearthfire_fire; the flame cones flicker. Bay order (feel): north k west to east, east north to south, south east to west,
            // west south to north, k 0 to 5 at -2.5 to 2.5 m.
            sealed class Bay { public Transform Wall, Frame, Tread, Door; public float Open; public Vector3 DoorRest; }
            // The door slides along its local y, open at DoorLift.
            // Round 4 (feel 7db47887, 18 Nov): the foot is 2.5 m with no room above a doorway, so the door slides DOWN into a slot under
            // the sill: closed 0, open -2.1.
            public const float DoorLift = -2.1f;
            GameObject[] feelLevels;
            readonly SeeThrough[] feelSee = new SeeThrough[4];
            // Round 4: the parts that fade, by name: hearthfire_upper (above the foot) and the foot's four sides, n e s w (doors kept solid).
            readonly SeeThrough[] feelUpper = new SeeThrough[4];
            readonly SeeThrough[,] feelSide = new SeeThrough[4, 4];
            readonly float[] feelTop = new float[4];
            readonly Dictionary<string, Bay>[] feelBays = new Dictionary<string, Bay>[4];
            readonly Transform[] feelFire = new Transform[4], feelFlame = new Transform[4];
            readonly HashSet<string> doorsWanted = new HashSet<string>();
            readonly HashSet<string> doorsAllowed = new HashSet<string>();
            public int DoorsOpen { get; private set; }
            static readonly string[] Sides = { "n", "e", "s", "w" };

            bool BuildFeelBase()
            {
                if (ArtTable.Model("hearthfire_base_1") == null) return false;
                feelLevels = new GameObject[4];
                for (int lv = 1; lv <= 3; lv++)
                {
                    string file = "hearthfire_base_" + lv;
                    if (ArtTable.Model(file) == null) file = "hearthfire_base_1";
                    var go = Oak.Make(root, file, Oak.Tread());
                    if (go == null) continue;
                    var bays = feelBays[lv] = new Dictionary<string, Bay>();
                    foreach (var side in Sides)
                        for (int k = 0; k < 6; k++)
                        {
                            string key = side + k;
                            var bay = new Bay { Wall = Oak.Find(go.transform, "hearthfire_wall_" + key), Frame = Oak.Find(go.transform, "hearthfire_bay_" + key), Tread = Oak.Find(go.transform, "hearthfire_bay_" + key + "_tread"), Door = Oak.Find(go.transform, "hearthfire_door_" + key) };
                            if (bay.Wall == null && bay.Door == null) continue;
                            if (bay.Door != null) bay.DoorRest = bay.Door.localPosition;
                            bays[key] = bay; SetBay(bay, false);
                        }
                    feelFire[lv] = Oak.Find(go.transform, "hearthfire_fire");
                    feelFlame[lv] = Oak.Find(go.transform, "hearthfire_flame");
                    feelSee[lv] = new SeeThrough(go);
                    var upper = Oak.Find(go.transform, "hearthfire_upper");
                    if (upper != null)
                    {
                        // The upper part and the frame (corner posts, the timber belt) fade together.
                        var up = new List<Renderer>(upper.GetComponentsInChildren<Renderer>(true));
                        var frame = Oak.Find(go.transform, "hearthfire_frame");
                        if (frame != null) up.AddRange(frame.GetComponentsInChildren<Renderer>(true));
                        feelUpper[lv] = new SeeThrough(up.ToArray());
                        // 18 Nov pass (design: too weak at level 1): a side is its foot part and its bays' walls and frames
                        // (hearthfire_wall_<side><k>, hearthfire_bay_<side><k>); never a door or a belt tread.
                        for (int sd = 0; sd < 4; sd++)
                        {
                            var keep = new List<Renderer>();
                            var part = Oak.Find(go.transform, "hearthfire_foot_" + Sides[sd]);
                            if (part != null) foreach (var r in part.GetComponentsInChildren<Renderer>(true)) keep.Add(r);
                            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                            {
                                string n = r.name;
                                for (var t = r.transform; t != null && t != go.transform; t = t.parent) if (t.name.StartsWith("hearthfire_wall_" + Sides[sd]) || (t.name.StartsWith("hearthfire_bay_" + Sides[sd]) && !t.name.EndsWith("_tread"))) { if (!n.StartsWith("hearthfire_door_") && !n.EndsWith("_tread") && !keep.Contains(r)) keep.Add(r); break; }
                            }
                            if (keep.Count > 0) feelSide[lv, sd] = new SeeThrough(keep.ToArray());
                        }
                    }
                    float top = 0f; foreach (var r in go.GetComponentsInChildren<Renderer>(true)) top = Mathf.Max(top, r.bounds.max.y - root.position.y);
                    feelTop[lv] = top;
                    feelLevels[lv] = go; go.SetActive(false);
                }
                var at = feelFire[1] != null ? feelFire[1].position : root.position + Vector3.up * 2.7f;
                gem = WorldKit.Box(root, at + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0.35f, 0.55f, 0.35f), WorldKit.Flat(new Color(0.45f, 0.9f, 1f, 1f) * 2.2f)).transform;   // brighter than 1: it blooms (the look pass)
                light = MakeLight(at);
                Debug.Log($"base look: feel's main base, bays {feelBays[1]?.Count ?? 0} on level 1");
                return true;
            }

            static void SetBay(Bay b, bool door)
            {
                if (b.Wall != null && b.Wall.gameObject.activeSelf == door) b.Wall.gameObject.SetActive(!door);
                foreach (var t in new[] { b.Frame, b.Tread, b.Door }) if (t != null && t.gameObject.activeSelf != door) t.gameObject.SetActive(door);
            }

            // The bays a belt ends at or leaves from: a belt tile just outside a side, its in or out side facing the base.
            void WantedDoors(RenderSnapshot s)
            {
                doorsWanted.Clear();
                float hx = s.HearthX, hy = s.HearthY;
                for (int i = 0; i < s.BeltCount; i++)
                {
                    float dx = s.BeltPosX[i] - hx, dy = s.BeltPosY[i] - hy;
                    int toward = -1; string side = null; float along = 0f;
                    if (dy > 3f && dy < 4f && Mathf.Abs(dx) < 3f) { side = "n"; toward = 2; along = dx + 2.5f; }
                    else if (dx > 3f && dx < 4f && Mathf.Abs(dy) < 3f) { side = "e"; toward = 3; along = 2.5f - dy; }
                    else if (dy < -3f && dy > -4f && Mathf.Abs(dx) < 3f) { side = "s"; toward = 0; along = 2.5f - dx; }
                    else if (dx < -3f && dx > -4f && Mathf.Abs(dy) < 3f) { side = "w"; toward = 1; along = dy + 2.5f; }
                    if (side == null || (s.BeltOut[i] != toward && s.BeltIn[i] != toward)) continue;
                    int k = Mathf.Clamp(Mathf.RoundToInt(along), 0, 5);
                    doorsWanted.Add(side + k);
                }
                // sim 842ef9e6: the base's own door tiles (a belt links only on those). When the sim lists them, only those bays open.
                if (s.DoorCount > 0)
                {
                    doorsAllowed.Clear();
                    for (int d = 0; d < s.DoorCount; d++)
                    {
                        float ex = s.DoorX[d] - hx, ey = s.DoorY[d] - hy; int sd = s.DoorSide[d];
                        string side = sd == 0 ? "n" : sd == 1 ? "e" : sd == 2 ? "s" : "w";
                        float along = sd == 0 ? ex + 2.5f : sd == 1 ? 2.5f - ey : sd == 2 ? 2.5f - ex : ey + 2.5f;
                        doorsAllowed.Add(side + Mathf.Clamp(Mathf.RoundToInt(along), 0, 5));
                    }
                    doorsWanted.IntersectWith(doorsAllowed);
                }
            }

            // 18 Nov (design): the upper part, above the doors, turns see through while the hero, the pointer (and the placing ghost
            // under it) or the selected thing is behind the base from the camera; the foot and doors stay solid.
            public const float SeeThroughFoot = 2.5f;   // round 4: the foot is 2.5 m
            public bool SeenThrough { get; private set; }
            void SeeThroughBase(RenderSnapshot s, int lv)
            {
                var see = feelSee[lv];
                if (see == null) return;
                var cam = Camera.main;
                var c = root.position; float foot = c.y + SeeThroughFoot, top = c.y + Mathf.Max(feelTop[lv], SeeThroughFoot + 1f);
                const float half = 3.2f;
                bool Behind(Vector3 p) => SeeThrough.Hides(cam, c, half, foot, top, p);
                bool want = false;
                if (s.HeroState != RenderSnapshot.HeroDead) want = Behind(WorldKit.ToWorld(s.HeroX, s.HeroY, 1f));
                var sel = SelectedAt?.Invoke();
                if (!want && sel.HasValue) want = Behind(WorldKit.ToWorld(sel.Value.x, sel.Value.y, 1f));
                if (!want && cam != null && Application.isFocused)
                {
                    var ray = cam.ScreenPointToRay(Input.mousePosition);
                    if (Mathf.Abs(ray.direction.y) > 0.01f)
                    {
                        var g = ray.origin + ray.direction * ((c.y - ray.origin.y) / ray.direction.y);
                        if (Mathf.Abs(g.x - c.x) > half || Mathf.Abs(g.z - c.z) > half) want = Behind(g + Vector3.up * 0.5f);
                    }
                }
                for (int k = 1; k <= 3; k++) if (k != lv)
                {
                    feelSee[k]?.Step(false, foot); feelUpper[k]?.Step(false, SeeThrough.Whole);
                    for (int sd = 0; sd < 4; sd++) feelSide[k, sd]?.Step(false, SeeThrough.Whole);
                }
                if (feelUpper[lv] == null) { see.Step(want, foot); SeenThrough = see.Amount > 0.5f; return; }
                // Round 4 parts (feel): the upper part whole, and the three foot sides not facing the camera (looking north: n, e, w).
                feelUpper[lv].Step(want, SeeThrough.Whole);
                int front = -1; float best = float.MinValue;
                if (cam != null)
                {
                    var to = cam.transform.position - c;
                    var outward = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };   // n e s w (map y is world z)
                    for (int sd = 0; sd < 4; sd++) { float d = Vector3.Dot(outward[sd], to); if (d > best) { best = d; front = sd; } }
                }
                for (int sd = 0; sd < 4; sd++) feelSide[lv, sd]?.Step(want && sd != front, SeeThrough.Whole);
                SeenThrough = feelUpper[lv].Amount > 0.5f;
            }

            void FeelShow(RenderSnapshot s, float t)
            {
                int lv = Mathf.Clamp(CoreStage > 0 ? CoreStage : s.HearthLevel, 1, 3);
                if (feelLevels[lv] == null) lv = 1;
                if (lv != levelShown)
                {
                    levelShown = lv;
                    for (int k = 1; k <= 3; k++) if (feelLevels[k] != null) feelLevels[k].SetActive(k == lv);
                }
                WantedDoors(s);
                SeeThroughBase(s, lv);
                DoorsOpen = 0;
                var bays = feelBays[lv];
                if (bays != null)
                    foreach (var kv in bays)
                    {
                        var b = kv.Value; bool want = doorsWanted.Contains(kv.Key);
                        b.Open = Mathf.MoveTowards(b.Open, want ? 1f : 0f, Time.deltaTime * 2f);   // 0.5 s up or down, also while paused
                        SetBay(b, want || b.Open > 0.001f);
                        if (b.Door != null) b.Door.localPosition = b.DoorRest + Vector3.up * (DoorLift * b.Open);   // round 4: slides down into the sill
                        if (b.Open > 0.99f) DoorsOpen++;
                    }
                var fire = feelFire[lv] != null ? feelFire[lv].position : root.position + Vector3.up * 2.7f;
                gem.gameObject.SetActive(s.HearthLit);
                gem.position = fire + Vector3.up * (0.6f + Mathf.Sin(t * 1.4f) * 0.06f);
                gem.rotation = Quaternion.Euler(0, t * 25f, 0) * Quaternion.Euler(35f, 0, 35f);
                if (feelFlame[lv] != null)
                {
                    feelFlame[lv].gameObject.SetActive(s.HearthLit);
                    float f = 1f + 0.08f * Mathf.Sin(t * 11f) + 0.05f * Mathf.Sin(t * 17.3f);
                    feelFlame[lv].localScale = new Vector3(1f, f, 1f);
                    feelFlame[lv].localRotation = Quaternion.Euler(0f, t * 30f, 0f);
                }
                light.transform.position = fire + Vector3.up * 0.4f;
                light.color = new Color(1f, 0.62f, 0.3f);
                light.intensity = s.HearthLit ? 0.8f + s.HearthLevel * 0.12f + Mathf.Sin(t * 9f) * 0.08f : 0f;
                light.range = 4f + s.HearthLevel * 1f;
            }

            void ShowLevel(int level)
            {
                level = Mathf.Clamp(level, 1, 5);
                if (level == levelShown) return;
                levelShown = level;
                for (int k = 1; k <= 5; k++) if (levels[k] != null) levels[k].SetActive(k == level);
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
                float t = Time.time;
                if (feelLevels != null) { FeelShow(s, t); return; }
                if (levels != null)
                {
                    int lv = CoreStage > 0 ? CoreStage : s.HearthLevel;
                    ShowLevel(lv);
                    gem.gameObject.SetActive(s.HearthLit);
                    float y = levelTop[Mathf.Clamp(lv, 1, 5)] + 0.6f + Mathf.Sin(t * 1.4f) * 0.06f;
                    gem.position = root.position + Vector3.up * y;
                    gem.rotation = Quaternion.Euler(0, t * 25f, 0) * Quaternion.Euler(35f, 0, 35f);
                    light.transform.position = gem.position;
                    light.intensity = s.HearthLit ? 0.7f + s.HearthLevel * 0.12f + Mathf.Sin(t * 1.4f) * 0.08f : 0f;
                    light.range = 3.5f + s.HearthLevel * 1f;
                    return;
                }
                ShowStage(CoreStage > 0 ? CoreStage : s.HearthLevel);
                // The crystal turns and breathes while the core lives; out, it is gone.
                gem.gameObject.SetActive(s.HearthLit);
                if (oak)
                {
                    gem.localPosition = gemHome + Vector3.up * (Mathf.Sin(t * 1.4f) * 0.06f);
                    gem.localRotation = Quaternion.Euler(0, t * 25f, 0);
                }
                else
                {
                    gem.position = root.position + Vector3.up * (GemHeight + Mathf.Sin(t * 1.4f) * 0.06f);
                    gem.rotation = Quaternion.Euler(0, t * 25f, 0) * Quaternion.Euler(35f, 0, 35f);
                }
                // 11 Nov (design, after the night base picture): the toon shader turns this light into two hard bands, so at
                // 15 m and full strength it laid a flat yellow disc over the base; about half the reach and low strength now.
                light.intensity = s.HearthLit ? 0.7f + s.HearthLevel * 0.12f + Mathf.Sin(t * 1.4f) * 0.08f : 0f;
                light.range = 3.5f + s.HearthLevel * 1f;
            }
        }
    }
}
