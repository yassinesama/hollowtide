using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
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

        // What a new run resets, one entry per part of the world, declared in that part's file beside its state.
        // No initializer on the list: the parts' declarations (static fields in other files of this class) may run before this
        // file's, in any order; PerRun makes the list on first use.
        static List<System.Action<WorldGame>> runResets;
        static bool PerRun(System.Action<WorldGame> reset) { (runResets ??= new List<System.Action<WorldGame>>()).Add(reset); return true; }
        // This file's own: the sun, the landing lights (children, made again on the next landing), the stand-in list, the enemies' shared presence.
        static readonly bool newRunWorld = PerRun(w => { if (w.sun != null) Destroy(w.sun.gameObject); w.flashes = null; StandIns.Clear(); EnemyPresence.Clear(); });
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
                for (int k = 0; k < names.Count && k < shots.Looks.Count; k++) if (LookTable.ShotIs(names[k], "plainArrow")) stuckLook = shots.Looks[k];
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
        public WallRenderer Walls => walls;
        public CameraRig Rig => rig;
        public GroundMarks Marks => marks;   // the proof scenes' look at what marks were drawn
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
                kinds[k] = new BarLayer.KindBar { Top = top, Width = bars.Width * Mathf.Max(1f, tall / 1.3f), Always = LookTable.Effect(names[k], "barAlways") == "true" };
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
        // 26 Nov (FTT-221): the belt ids of the selected belt's run, filled by ui; the belts draw them lit. Null or empty when none.
        public static System.Func<IReadOnlyList<int>> SelectedBeltIds;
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
                if (LookTable.By(n) == "creature" || (bossLook != null && bossLook.Owns(k))) continue;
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
                // Every part of the world starts again with the new run: each declared its own reset beside its state (PerRun), so a
                // new part cannot be forgotten here. 19 Nov (the Range: "for the archer, I see the giant as well"): a hand written list
                // of every part's caches stood here, and one was missed.
                if (runResets != null) foreach (var reset in runResets) reset(this);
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
                case 12: ShowUnloaderSigns(cur); ShowStocks(cur); break;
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
                case 24:
                    {
                        belts.HighlightIds.Clear();   // 26 Nov, FTT-221: the selected belt's run, lit by the belts' own pass
                        var litBelts = SelectedBeltIds?.Invoke();
                        if (litBelts != null) foreach (int litId in litBelts) belts.HighlightIds.Add(litId);
                        belts.Show(cur, a, view2); break;
                    }
                case 25: crowd.Show(prev, cur, a, view2); break;
                case 26: if (bossLook != null) { bossLook.WallsFrom = cur; bossLook.WallNames = runner.Sim.WallNames; }   // the flame crash on stone (rules 35)
                    bossLook?.Show(prev, cur, a); break;
                case 27: creatures?.Show(prev, cur, a); ShowExploders(prev, cur, a); ShowPosed(prev, cur, a); break;
                case 28: units.Show(prev, cur, a); break;
                case 29: shots.Show(cur, a, view2); ShowWindups(prev, cur, a); break;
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
                if (WindupBall(source, out at)) return true;   // a shot grown over it leaves from its ball (WorldGame.Windup)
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

        // The camera with its rig (where it starts, what it may follow) and the sun. Called once by BuildSlices, first.
        void CameraAndSun()
        {
            var sim = runner.Sim;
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
        }

        // The small effects (hits, plank bits, ground marks, site bars, lightning) and the towers' motion with its time between
        // shots. Called once by BuildSlices, after the sounds.
        void EffectsAndTowers(Hollowtide.Game.Catalog cat)
        {
            var sim = runner.Sim;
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
                var feeds = cat?.Building(kind)?.Feeds;
                if (feeds == null || feeds.Count == 0) return 0f;
                float rate = 0f;
                if (item >= 0 && item < itemNames.Count) foreach (var f in feeds) if (f.Item == itemNames[item]) rate = f.ShotsPerSecond ?? 0f;
                if (rate <= 0f) foreach (var f in feeds) { rate = f.ShotsPerSecond ?? 0f; if (rate > 0f) break; }
                return rate > 0f ? 1f / rate : 0f;
            };
            FeelHooks.secondsPerShot = towers.SecondsPerShot;   // feel's draws in step with the shots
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

            CameraAndSun();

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
            // The typed catalog of the content just read (sim/Game/Catalog.cs): this file parses no content. Null only when the rules refuse the content.
            Hollowtide.Game.Catalog cat = null;
            try { cat = ContentSource.Read(content); } catch (System.Exception e) { Debug.LogWarning("world: the content catalog was not read: " + e.Message); }
            if (cat != null) belts.Speed = cat.Tables.Belt.Speed;
            belts.ItemNames = sim.ItemNames;
            foreach (var name in sim.ItemNames)
            {
                var c = Hex(cat?.Item(name)?.Color, Color.grey);
                belts.Looks.Add(OakItem(name, c) ?? ItemLook(name, c, hexTex));
            }

            // Buildings
            buildings = Add<BuildingRenderer>("buildings"); Mark("belts and road"); LoadingStage = "belts and road"; LoadingFraction = 7f / BuildSlicesCount; yield return null;
            buildings.KindNames = sim.BuildingNames;
            belts.BuildingNames = sim.BuildingNames;   // FTT-320: the belt ends at a machine's mouth tilt up to its bed
            BuildingMakers(cat);   // WorldGame.Looks.cs: every building kind's maker, from the look table

            // Walls: the wood fence for the palisade, the stone wall, the gate piece
            walls = Add<WallRenderer>("walls"); Mark("building looks"); LoadingStage = "building looks"; LoadingFraction = 8f / BuildSlicesCount; yield return null;
            walls.KindNames = sim.WallNames;
            WallLooks();   // WorldGame.Looks.cs: every wall kind's piece, from the look table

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
            shots.BoltLook = -1; for (int i = 0; i < sim.ProjectileNames.Count; i++) if (LookTable.ShotIs(sim.ProjectileNames[i], "pierceLook")) shots.BoltLook = i;

            bars = Add<BarLayer>("health bars");
            bars.Kinds = EnemyBars(sim.EnemyNames);
            Mark("crowd, units, shots"); LoadingStage = "crowd, units, shots"; yield return null;
            Sounds = Add<SoundPlayer>("sounds");
            Sounds.Setup(runner, rig, content); Mark("sounds"); LoadingStage = "sounds"; LoadingFraction = 10f / BuildSlicesCount; yield return null;
            EffectsAndTowers(cat);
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
                var role = cat?.Building(name)?.ContentKind;
                if (role is "extractor" or "refiner") FeelHooks.worksiteKinds.Add(name);
                if (role is "tower" or ContentWords.RoleStore) FeelHooks.storeKinds.Add(name);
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
            One(bombs, exploderKind);
            var (posedWrong, posedDrawn) = Posed.Audit(s); wrong += posedWrong; drawn += posedDrawn;
            var kinds = new HashSet<int> { exploderKind };
            foreach (int k in Posed.KindNumbers) kinds.Add(k);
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
            StartOpening();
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

    }
}
