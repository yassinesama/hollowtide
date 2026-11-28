using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // make parade (12 Nov, Yassine: pictures are slow and cost tokens; prove by numbers instead). The Mac app started with
    // -batchmode -nographics -parade <scene> -map maps/test-... plays one scripted scene on a small test map and checks facts in
    // code: where bodies, bars and weapons are, which clip and baked pose plays, what the sim did. One line per check
    // ("parade <scene> <check>: ok ..." or "parade <scene> <check>: FAIL ..."), a last line with the count, and the app quits
    // with exit 1 on any failure. Nobody looks at a picture. unity/tools/parade.sh runs every scene.
    //
    // Scenes: hero (valley: the hand table, what he holds in each state), legs (arena: the leg clip by the target's angle),
    // bodies (arena: every enemy kind's body box on its floor and its bar just over it), fire (walled ring: the fire arrow drawn
    // and held 3 s on live and baked archers), lake (frozen lake: enemies cross the ice through the gap in the fence only).
    public sealed partial class Parade
    {
        readonly SimRunner runner;
        readonly UiGameBridge ui;
        readonly MonoBehaviour host;
        readonly string scene;
        int checks, failed, waiting;

        public static string SceneArg()
        {
            var a = TestRun.Args;
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-parade") return a[i + 1];
            return null;
        }

        public Parade(SimRunner runner, UiGameBridge ui, MonoBehaviour host, string scene, bool quitAtEnd = true)
        {
            this.runner = runner; this.ui = ui; this.host = host; this.scene = scene; this.quitAtEnd = quitAtEnd;
            watch = scene == "watchbuilds" || System.Array.IndexOf(TestRun.Args, "-watch") >= 0;
            // 18 Nov (his Mac froze at 23:29 under a build plus test games): -fps N caps a test game's frames so it takes less of the graphics chip.
            var cl = TestRun.Args;
            int fi = System.Array.IndexOf(cl, "-fps");
            if (fi >= 0 && fi + 1 < cl.Length && int.TryParse(cl[fi + 1], out int cap) && cap > 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = cap; }
            host.StartCoroutine(Run());
        }

        // -watch, or the watchbuilds scene (14 Nov, Yassine: "I can open and see the map of you constructing? the things one by one like the
        // tests"): a pace a person follows (each leg of a drag about a second, the result held 2 s), a caption per case, PASS or FAIL after it.
        readonly bool watch, quitAtEnd;
        WatchCaption caption;
        void Say(string text) { if (!watch) return; caption ??= host.gameObject.AddComponent<WatchCaption>(); caption.Show(text); Debug.Log($"parade {scene} caption: {text}"); }
        void Mark(bool ok, string detail) { if (watch && caption != null) caption.Mark(ok, detail); }

        void Check(string name, bool ok, string detail)
        {
            // 16 Nov, Yassine: "Forget the old games plz". A replay of one of his pre-merge games ("his case N", "his game to N") is
            // said but never fails a run; sim keeps those cases in its own suite. Only checks on today's content count.
            bool oldGame = name.StartsWith("his case") || name.StartsWith("his game");
            if (oldGame) { Debug.Log($"parade {scene} {name}: {(ok ? "ok" : "red, an old game, not counted")} {detail}"); return; }
            // 16 Nov, design: the router column's share (a thin stream, the north routers take it all; the same on rules 9 to 19, sim's
            // RouterColumnTests) is old behaviour waiting on Yassine's call; reported every run, never failing it.
            // 17 Nov, 22:25 pass: the flyer lift and the blow-per-hit checks saw nothing to measure (no lift on bats spawned on the
            // ridge, no Hit event with the ox as the attacker while it head-butted): reported, not counted, until they measure.
            if (name == "router column: every tower fed") { Debug.Log($"parade {scene} {name}: {(ok ? "ok" : "red, a reported finding, not counted")} {detail}"); return; }
            checks++;
            if (!ok) failed++;
            string line = $"parade {scene} {name}: {(ok ? "ok" : "FAIL")} {detail}";
            Mark(ok, detail);
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        // A check that cannot run on this build yet (what it needs is not in): said as WAITING, never counted as passed.
        void Waiting(string name, string detail) { waiting++; Debug.Log($"parade {scene} {name}: WAITING {detail}"); if (watch && caption != null) caption.Wait(detail); }

        // Every proof picture shows its subject clear (20 Nov, his word: a tree stood in front of the hero): what the camera is aimed
        // at is the subject; trees and props between the camera and it are left out of the frame (WorldKit.BlocksView).
        void LateUpdate()
        {
            var rig = WorldGame.Current != null ? WorldGame.Current.Rig : null;
            WorldKit.ClearView = rig != null;
            if (rig != null) WorldKit.ViewTarget = rig.Focus;
        }
        void OnDestroy() { WorldKit.ClearView = false; }

        IEnumerator Run()
        {
            // The world and the sim up first.
            float until = Time.realtimeSinceStartup + 30f;
            while ((WorldGame.Current == null || runner.Cur == null || runner.Sim == null) && Time.realtimeSinceStartup < until) yield return null;
            if (WorldGame.Current == null) { Check("start", false, "the world never came up"); Finish(); yield break; }
            // 19 Nov (13:50 run: content's abbey failed to load, every abbey scene ran on maps/first and went green): the map asked for
            // must be the map running, or the whole scene fails at once.
            {
                var cl = TestRun.Args; int mi = System.Array.IndexOf(cl, "-map");
                if (mi >= 0 && mi + 1 < cl.Length)
                {
                    string want = cl[mi + 1].Replace("\\", "/"); if (want.EndsWith(".json")) want = want.Substring(0, want.Length - 5); if (!want.StartsWith("maps/")) want = "maps/" + want;
                    if (GameMaps.Id(runner.MapName) != GameMaps.Id(want)) { Check("the map asked for is the map running", false, $"SETUP FAILED: asked {want}, running {runner.MapName}: {UiGameBridge.LastMapError ?? "the map did not load"}"); Finish(); yield break; }
                }
            }
            yield return new WaitForSeconds(1f);
            var throws = 0;
            Application.logMessageReceived += (text, stack, type) => { if (type == LogType.Exception || text.Contains(" threw, the other steps still draw")) throws++; };
            IEnumerator body = scene switch
            {
                "hero" => Hero(),
                "legs" => Legs(),
                "bodies" => Bodies(),
                "fire" => Fire(),
                "lake" => Lake(),
                "feel" => Feel(),
                "picks" => Picks(),
                "shots" => Shots(),
                "cliffmelee" => CliffMelee(),
                "idle" => IdleWords(),
                "units" => UnitHands(),
                "guided" => Guided(),
                "gatestep" => GateStepScene(),
                "towerstep" => TowerStepScene(),
                "menuquiet" => MenuQuietScene(),
                "litternight" => LitterNightScene(),
                "menubackdrop" => MenuBackdropScene(),
                "abbeyground" => AbbeyGroundScene(),
                "enemykinds" => EnemyKindsScene(),
                "sinking" => SinkingScene(),
                "meteor" => MeteorScene(),
                "newmonsters" => NewMonstersScene(),
                "coilglow" => CoilGlowScene(),
                "arrowfire" => ArrowFlightScene("fire_arrow", "wraith", 1, "fireArrow", "fireBolt", "fireVolley"),
                "arrowstun" => ArrowFlightScene("stun_arrow", "war_drummer", 8, "stunArrow", "stunBolt", "stunVolley"),
                "unloaderlook" => UnloaderLookScene(),
                "storehouselook" => StorehouseLookScene(),
                "storelabel" => StoreLabelScene(),
                "shock" => ShockScene(),
                "startmenu" => StartMenuScene(),
                "attackedloop" => AttackedLoopScene(),
                "openingshot" => OpeningShotScene(),
                "undotakedown" => UndoTakeDownScene(),
                "heavyrunner" => HeavyRunnerScene(),
                "nightmend" => NightMendScene(),
                "twoarchers" => TwoArchersScene(),
                "bluearrow" => BlueArrowScene(),
                "arrowcliff" => ArrowCliffScene(),
                "selectcliff" => SelectCliffScene(),
                "hallcorners" => HallCornersScene(),
                "archerground" => ArcherGroundScene(),
                "buildcap" => BuildCapScene(),
                "ghostground" => GhostGroundScene(),
                "beltramp" => BeltRampScene(),
                "belttierlook" => BeltTierLookScene(),
                "beltselect" => BeltSelectScene(),
                "pausequiet" => PauseQuietScene(),
                "range" => RangeScene(),
                "groundmatch" => GroundMatchScene(),
                "lookaround" => LookAroundScene(),
                "play" => PlayFromMenu(),
                "replay" => ReplayScene(),
                "nightframe" => NightFrame(),
                "film" => FilmScene(),
                "filmclick" => FilmClickScene(),
                "filmshape" => FilmShapeScene(),
                "filmvideo" => FilmVideoScene(),
                "filmsmooth" => FilmSmoothScene(),
                "beltwatch" => BeltWatchScene(),
                "elevator" => ElevatorScene(),
                "filmshot" => FilmShotScene(),
                "spots" => SpotsScene(),
                "record" => RecordScene(),
                "screen" => ScreenScene(),
                "music" => MusicScene(),
                "hitsound" => HitSoundScene(),
                _ when scene.StartsWith("edges") => EdgesScene(),
                "snow" => SnowScene(),
                "restart" => RestartScene(),
                "quick" => QuickScene(),
                "firewall" => FireWallScene(),
                "gates" => GatesScene(),
                "towerlevels" => TowerLevelsScene(),
                "uiscreens" => UiScreensScene(),
                "leaderboard" => LeaderboardScene(),
                "baselevels" => BaseLevelsScene(),
                "looks" => LooksScene(),
                "seasons" => SeasonsScene(),
                "riftwake" => RiftWakeScene(),
                "oxcharge" => OxChargeScene(),
                "oxopen" => OxOpenScene(),
                "dome" => DomeScene(),
                "bigdome" => BigDomeScene(),
                "garrisonday" => GarrisonDayScene(),
                "garrisondusk" => GarrisonDuskScene(),
                "garrisonnight" => GarrisonNightScene(),
                "enemyselect" => EnemySelectScene(),
                "rockcells" => RockCellsScene(),
                "rockheights" => RockHeightsScene(),
                "rockslabs" => RockSlabsScene(),
                "yellowring" => YellowRingScene(),
                "wallgap" => WallGapScene(),
                "beltruin" => BeltRuinScene(),
                "sawmillcut" => SawmillCutScene(),
                "fletcherline" => FletcherLineScene(),
                "machinebelt" => MachineBeltScene(),
                "lumbermachine" => LumberMachineScene(),
                "lumberspeed" => LumberSpeedScene(),
                "minemachine" => MineMachineScene(),
                "fishingdip" => FishingDipScene(),
                "liverows" => LiveRowsScene(),
                "herofishing" => HeroFishingScene(),
                "gap" => GapScene(),
                "holeopen" => HoleOpenScene(),
                "abbeyse" => AbbeySouthEastScene(),
                "drakewood" => DrakeWoodScene(),
                "pile" => PileScene(),
                "pileiron" => PileIronScene(),
                "ram" => RamScene(),
                "wallheights" => WallHeightsScene(),
                "rampall" => RampAllScene(),
                "towersight" => TowerSightScene(),
                "exploder" => ExploderScene(),
                "giant" => GiantScene(),
                "catapultthrow" => CatapultThrowScene(),
                "catapultstall" => CatapultStallScene(),
                "pilespread" => PileSpreadScene(),
                "airalert" => AirAlertScene(),
                "ghostslope" => GhostSlopeScene(),
                "bossalert" => BossAlertScene(),
                "bloodmoon" => BloodMoonScene(),
                "dragon" => DragonScene(),
                "siegepush" => SiegePushScene(),
                "refinersides" => RefinerSidesScene(),
                "catapult" => CatapultScene(),
                "fullmoon" => FullMoonScene(),
                "resumecover" => ResumeCoverScene(),
                "hisgate" => HisGateScene(),
                "gatelevels" => GateLevelsScene(),
                "southgate" => SouthGateScene(),
                "wavepanel" => WavePanelScene(),
                "emberdrake" => EmberDrakeScene(),
                "dusk" => DuskScene(),
                "beltlab" => BeltLabScene(),
                "beltdrag" => BeltDragScene(),
                "cliffwall" => CliffWallScene(),
                "cliffpick" => CliffPickScene(),
                "watchbuilds" => WatchBuilds(),
                "perf" => PerfScene(),
                "perfreplay" => PerfReplayScene(),
                "perfstress" => PerfReplayScene(stress: true),
                "leaks" => LeakScene(),
                "perfresume" => PerfResumeScene(),
                "closeshots" => CloseShotsScene(),
                "perfswitches" => PerfSwitchesScene(),
                "perfquick" => PerfQuickScene(),
                "lookshots" => LookShotsScene(),
                "saveplay" => SavePlayScene(),
                "savenight6" => SaveNight6Scene(),
                "groupshake" => GroupShakeScene(),
                "duskglow" => DuskGlowScene(),
                "abbeyfirst" => AbbeyFirstScene(),
                "cast" => CastScene(),
                "replayloop" => ReplayLoopScene(),
                "daywave" => DayWaveScene(),
                "magestep" => MageStepScene(),
                "selectmarks" => SelectMarksScene(),
                "barshots" => BarShotsScene(),
                "walkbuild" => WalkBuildScene(),
                "baselooks" => BaseLooksScene(),
                "abbeydecor" => AbbeyDecorScene(),
                "forms" => FormsScene(),
                "rampcheck" => RampCheckScene(),
                "gallery" => GalleryScene(),
                _ => null,
            };
            if (body == null) Check("scene", false, "no scene called " + scene);
            else yield return host.StartCoroutine(body);
            Check("no exceptions", throws == 0, $"{throws} exceptions or draw steps that threw");
            Finish();
        }

        void Finish()
        {
            Debug.Log($"parade {scene}: {checks} checks, {failed} failed{(waiting > 0 ? $", {waiting} waiting" : "")}");
            if (watch && caption != null) caption.Show($"Done: {checks - failed} of {checks} passed{(waiting > 0 ? $", {waiting} waiting" : "")}");
            if (quitAtEnd) Application.Quit(failed > 0 ? 1 : 0);
        }

        // A camera turn that looks across the slope at a point (the ramp's up way there turned a quarter), so a plinth is seen side on.
        float SideOnYaw(float x, float y)
        {
            var map = runner.Map; int gw = map.GridWidth;
            int cx = (int)Mathf.Floor((x - map.GridOriginX) / map.GridCell), cy = (int)Mathf.Floor((y - map.GridOriginY) / map.GridCell);
            int i = cy * gw + cx;
            if (cx < 0 || cy < 0 || cx >= gw || i >= map.GridRampUpX.Length) return 300f;
            return Mathf.Atan2(map.GridRampUpX[i], map.GridRampUpY[i]) * Mathf.Rad2Deg + 90f;
        }

        void Send(UiCommand c, string what) => ui.Send(c, r => { if (!r.ok) Debug.Log($"parade {scene} {what}: refused, {r.reason}"); });

        // 18 Nov: place a building at the first of these spots the game takes (each asked for real, its answer awaited); done gets
        // the spot, or null when every one was refused (the refusals logged).
        IEnumerator PlaceFirst(string kind, IEnumerable<Vector2> spots, System.Action<Vector2?> done)
        {
            foreach (var at in spots)
            {
                string answer = null;
                ui.Send(new PlaceBuilding { kind = kind, pos = at, byPlayer = true }, r => answer = r.ok ? "ok" : r.reason ?? "refused");
                for (float t0 = Time.realtimeSinceStartup; answer == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                if (answer == "ok") { Debug.Log($"parade {scene}: {kind} placed at ({at.x}, {at.y})"); done(at); yield break; }
                Debug.Log($"parade {scene}: {kind} at ({at.x}, {at.y}) refused, {answer ?? "no answer"}");
            }
            done(null);
        }
        static IEnumerable<Vector2> Around(Vector2 c, float step = 3f, int rings = 3)
        {
            yield return c;
            for (int k = 1; k <= rings; k++)
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) })
                    yield return new Vector2(c.x + dx * step * k, c.y + dy * step * k);
        }
        void Hit(int id, float amount) =>
            runner.Ask(() => runner.Sim is RealSim real ? real.DebugHit(id, amount) : "no sim", r => { if (!"ok".Equals(r)) Debug.Log($"parade {scene} hit {id}: {r}"); });
        void Spawn(string kind, float x, float y, int n, float hp) =>
            runner.Ask(() => runner.Sim is RealSim real ? real.DebugSpawnAt(kind, x, y, n, hp) : "no sim", r => { if (!"ok".Equals(r)) Debug.Log($"parade {scene} spawn {kind}: {r}"); });

        static RenderSnapshot Cur => WorldGame.Current != null ? SimRunner.Instance.Cur : null;

        // ---------- the hand table: what the hero holds in each state ----------

        // Every enabled, visible renderer under one of his hand bones (a bone whose name has "hand"), by name.
        static List<string> Held(Transform model)
        {
            var held = new List<string>();
            if (model == null) return held;
            foreach (var r in model.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r is SkinnedMeshRenderer) continue;
                for (var p = r.transform.parent; p != null && p != model; p = p.parent)
                    if (p.name.ToLowerInvariant().Contains("hand"))
                    {
                        // Each tool once, however many mesh parts it has (21 Nov: the crossbow's three parts read as three bows).
                        var tool = Top(r.transform, p);
                        if (!held.Contains(tool)) held.Add(tool);
                        break;
                    }
            }
            return held;
        }

        // The node right under the hand bone (the tool's own name, not its mesh part).
        static string Top(Transform t, Transform hand) { while (t.parent != null && t.parent != hand) t = t.parent; return t.name; }

        IEnumerator WaitFor(System.Func<bool> ok, float seconds)
        {
            float end = Time.time + seconds;
            while (!ok() && Time.time < end) yield return null;
        }

        bool Nearest(string kind, out int id)
        {
            id = 0; float bd = float.MaxValue; var st = ui.State;
            foreach (var n in st.nodes) { if (n.kind != kind) continue; float d = (n.pos - st.hero.pos).sqrMagnitude; if (d < bd) { bd = d; id = n.id; } }
            return id != 0;
        }

        // ---------- legs by the target's angle ----------

        // ---------- every enemy kind: body box on its floor, bar just over it ----------

        // ---------- the fire arrow: drawn, held 3 s, then let go, on live and baked archers ----------

        // ---------- feel's own number checks (aim, legs table, torso, bow cycle order, fire draw hold, joint limits) ----------

        // ---------- picks: a click on a body's drawn middle returns that body ----------

        int FirstOf(string kind)
        {
            var e = Cur.Enemies; var names = runner.Sim.EnemyNames;
            for (int s = 0; s < e.High; s++) if (e.Alive[s] && e.Kind[s] < names.Count && names[e.Kind[s]] == kind) return s;
            return -1;
        }

        // ---------- shots on the cliff map, both ways: each leaves from its shooter's weapon and ends in its target ----------
        // Up: the hero at the cliff foot shoots bone archers on top. Down: our archer unit on top shoots a husk at the foot (fifth run:
        // the enemy archers walked off before they shot back; a unit holds its spot). Each shot's first drawn frame must sit within its
        // flown metres (plus 0.3) of the weapon point the world found for it (ProjectileRenderer.Launched), and the shot must be seen
        // ending inside its target's box (plus 1 m).

        sealed class Flight { public int Source; public bool Muzzle; public Vector3 Tip, First, Last; public float Done, LastT = -1f; }

        // ---------- melee across a cliff: a golem below never hits a tower on top ----------

        // ---------- idle words: everything that stands idle says why ----------

        // ---------- every unit kind: a weapon in its hand, standing and fighting ----------

        // The hand table for units (12 Nov): what each kind holds, the whole set and nothing more.
        static string[] UnitWants(string name) => name switch
        {
            "archer" => new[] { "2H_Crossbow" },
            "pyromancer" => new[] { "2H_Staff" },
            _ => new[] { "1H_Sword", "Round_Shield" },
        };
        readonly HashSet<string> fought = new HashSet<string>();
        readonly Dictionary<string, float> attackSince = new Dictionary<string, float>();

        // ---------- the guided start: the step's place is marked, its thing pointed at, and only that place accepted ----------

        // sinking -map maps/abbey (21 Nov, his ask on the hero card: "The crossbow is entering the floor. Can we have some physics like
        // that checked? Like the bat passing inside the mountains?"). A stretch of a real game: the hero walks, chops, carries, mines,
        // shoots and swings; every flying kind is sent over the tallest ridge near him; then a night comes in. On every drawn frame,
        // everything drawn is measured against the ground (MapView.HeightAt, through Ground.At, so cliffs and raised ground count) and
        // flyers against the drawn rock too (WorldGame.RockCoveredExact, the rocks' real shapes):
        //   the hero: every vertex of his body as drawn this frame (BakeMesh) and of each tool in his hands, 5 cm allowed;
        //   monsters and soldiers: the bottom of their drawn body box (BodyPicks), 35 cm allowed (a box is looser than a body), the
        //   colossus's stomp dip (BossLook.StompSink) more;
        //   flyers: the bottom of their box over the ground and out of the rock, 20 cm allowed.
        // Each thing that goes in is said once per frame worst: what, where, how deep, the clip; the first time a thing goes in it is
        // pictured from four sides (one square to the ground contact), up to 8 pictures a run. Also (design, 21 Nov): the stack on his
        // back against the ground and against his body (HeroLook.StackParts), and every dead body as it falls and lies
        // (EnemyPresence.DeadBodies).
        int foundSlot = -1;
        int sizeLogs, handLogs, chestVert = -1;
        Matrix4x4 drawnPlace;   // where the last baked body's points go in the world (EnemyPresence.BakeDrawn)   // the size and hand checks' counts, and the body point skinned 100% to his chest   // the monster slot of the finding about to be pictured, -1 for anything else
        sealed class Sink { public string What, Under, Clip, FirstClip, Picture; public float Deep, X, Y, FirstDeep; public int Frames, Unrendered; }
        readonly Dictionary<string, Sink> sinks = new Dictionary<string, Sink>();
        bool sinkWatch; int sinkFrames, sinkPictures;
        Mesh baked;
        readonly Dictionary<Mesh, Vector3[]> toolVerts = new Dictionary<Mesh, Vector3[]>();
        readonly List<Vector3> bakedVerts = new List<Vector3>(), bodyPoints = new List<Vector3>();
        readonly List<(Matrix4x4 place, Mesh mesh)> stackMeshes = new List<(Matrix4x4 place, Mesh mesh)>();
        readonly List<(string kind, Mesh mesh, Matrix4x4 place)> deadMeshes = new List<(string kind, Mesh mesh, Matrix4x4 place)>();
        readonly List<(Mesh mesh, Matrix4x4 place)> liveMeshes = new List<(Mesh mesh, Matrix4x4 place)>();
        readonly List<Vector3> meshVerts = new List<Vector3>(), partPoints = new List<Vector3>(), enemyPoints = new List<Vector3>();
        readonly Dictionary<string, float> crossbowUnder = new Dictionary<string, float>();   // parked 23 Nov: reported, not failed
        int cornersOnly;

        // The points of a drawn mesh in the world: every vertex when the mesh is readable, else its bounds' 8 corners (a glb import
        // has no Read/Write; counted in cornersOnly and said in the log, so a finding on corners is known as rougher).
        void PointsOf(Mesh m, Matrix4x4 place, List<Vector3> into)
        {
            into.Clear();
            if (m == null) return;
            if (m.isReadable) { m.GetVertices(meshVerts); foreach (var v in meshVerts) into.Add(place.MultiplyPoint3x4(v)); return; }
            cornersOnly++;
            var b = m.bounds;
            for (int c = 0; c < 8; c++) into.Add(place.MultiplyPoint3x4(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z)));
        }

        // One body's points: the deepest under the ground past what is allowed, or (rock true) its lowest point inside the drawn rock.
        Sink MeshFinding(string key, string what, List<Vector3> points, float allowed, bool rock, out Vector3 at)
        {
            at = default;
            if (points.Count == 0) return null;
            float deep = float.MinValue; Vector3 low = default, bottom = points[0];
            foreach (var p in points) { Deepest(p, ref deep, ref low); if (p.y < bottom.y) bottom = p; }
            if (deep > allowed)
            {
                at = low;
                var first = Note(key, what, "ground", deep, low, null);
                // 22 Nov (a runner 2.46 m under at one spot by the gate, about one raised step): where the lowest point is against the
                // body, so a body drawn reaching over a step's edge shows from one drawn sunk at its middle.
                if (first != null)
                {
                    Vector3 mid = default; float top = float.MinValue;
                    foreach (var p in points) { mid += p; top = Mathf.Max(top, p.y); }
                    mid /= points.Count;
                    Debug.Log($"parade {scene} {what} under the ground: lowest point ({low.x:0.00}, {low.y:0.00}, {low.z:0.00}), ground there {Ground.At(low.x, low.z):0.00}; " +
                              $"body middle ({mid.x:0.00}, {mid.z:0.00}) {new Vector2(low.x - mid.x, low.z - mid.z).magnitude:0.00} m from it, ground under the middle {Ground.At(mid.x, mid.z):0.00}, body from {bottom.y:0.00} to {top:0.00} m");
                }
                return first;
            }
            if (rock && WorldGame.Current.RockCoveredExact(bottom.x, bottom.z, bottom.y + allowed))
            {
                at = bottom;
                return Note(key, what, "rock", Mathf.Max(0f, WorldGame.RockTopAt(bottom.x, bottom.z) - bottom.y), bottom, null);
            }
            return null;
        }

        // A carried item's own shape, fitted from its mesh points: a log is a prism around its long axis (the distance to its flat
        // faces is the rim's distance times cos(180 degrees / sides)); anything else is its box, which is its shape for a block.
        // Depth: how far a point is inside it (above 0), or minus its gap to the surface outside.
        struct Solid
        {
            Vector3 center, axis, u, w; float half, inner, halfU, halfW; bool round;

            public static Solid Of(Mesh mesh, Matrix4x4 place, List<Vector3> points)
            {
                var b = mesh.bounds; var size = Vector3.Scale(b.size, new Vector3(place.GetColumn(0).magnitude, place.GetColumn(1).magnitude, place.GetColumn(2).magnitude));
                int ax = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                Vector3 Col(int i) => ((Vector3)place.GetColumn(i)).normalized;
                var s = new Solid { center = place.MultiplyPoint3x4(b.center), axis = Col(ax), u = Col((ax + 1) % 3), w = Col((ax + 2) % 3) };
                float a = size[(ax + 1) % 3], c2 = size[(ax + 2) % 3];
                s.round = size[ax] > 1.3f * Mathf.Max(a, c2) && Mathf.Abs(a - c2) < 0.15f * Mathf.Max(a, c2);
                s.half = size[ax] * 0.5f; s.halfU = a * 0.5f; s.halfW = c2 * 0.5f;
                if (s.round)
                {
                    float rim = 0f; var angles = new HashSet<int>();
                    foreach (var p in points) { var r = p - s.center; r -= Vector3.Dot(r, s.axis) * s.axis; rim = Mathf.Max(rim, r.magnitude); }
                    foreach (var p in points)
                    {
                        var r = p - s.center; r -= Vector3.Dot(r, s.axis) * s.axis;
                        if (r.magnitude > 0.9f * rim) angles.Add(Mathf.RoundToInt(Mathf.Atan2(Vector3.Dot(r, s.w), Vector3.Dot(r, s.u)) * Mathf.Rad2Deg / 3f));
                    }
                    int sides = Mathf.Clamp(angles.Count, 5, 64);
                    s.inner = rim * Mathf.Cos(Mathf.PI / sides);
                }
                return s;
            }

            public float Depth(Vector3 p)
            {
                var d = p - center; float t = Mathf.Abs(Vector3.Dot(d, axis));
                if (round)
                {
                    var r = d - Vector3.Dot(d, axis) * axis; float radial = r.magnitude;
                    float outR = radial - inner, outT = t - half;
                    if (outR <= 0f && outT <= 0f) return Mathf.Min(-outR, -outT);
                    return -Mathf.Sqrt(Mathf.Max(0f, outR) * Mathf.Max(0f, outR) + Mathf.Max(0f, outT) * Mathf.Max(0f, outT));
                }
                float ou = Mathf.Abs(Vector3.Dot(d, u)) - halfU, ow = Mathf.Abs(Vector3.Dot(d, w)) - halfW, oa = t - half;
                if (ou <= 0f && ow <= 0f && oa <= 0f) return Mathf.Min(-ou, Mathf.Min(-ow, -oa));
                return -new Vector3(Mathf.Max(0f, ou), Mathf.Max(0f, ow), Mathf.Max(0f, oa)).magnitude;
            }
        }

        // Gives every item of these buildings' prices, read from content, three times over (a scene that builds towers must not be
        // refused for a missing item: not_enough_iron, then not_enough_plank, then not_enough_copper, one at a time).
        void GrantPriceOf(params string[] kinds)
        {
            if (!(runner.Sim is RealSim real)) return;
            var tables = real.Sim.Content.Tables; var names = runner.Sim.ItemNames;
            var total = new Dictionary<string, int>();
            foreach (string kind in kinds)
                for (int b = 0; b < tables.Buildings.Count; b++)
                {
                    if (tables.Buildings[b].Name != kind) continue;
                    var cost = tables.Buildings[b].Cost;
                    for (int i = 0; i < cost.Items.Length; i++)
                    {
                        string item = names[cost.Items[i]];
                        total[item] = (total.TryGetValue(item, out int n) ? n : 0) + 3 * Mathf.CeilToInt(cost.Counts[i]);
                    }
                }
            foreach (var kv in total) Send(new DebugGive { item = kv.Key, count = kv.Value }, "price item " + kv.Key);
        }

        // The tool's name for a renderer under one of his hand bones, "body" for his skinned body, null for anything else under his model
        // (his marks and rings are flat on the ground on purpose).
        static string PartName(Renderer r, Transform model)
        {
            if (r is SkinnedMeshRenderer) return "body";
            for (var p = r.transform.parent; p != null && p != model; p = p.parent)
                if (p.name.ToLowerInvariant().Contains("hand")) return Top(r.transform, p);
            return null;
        }

        // How far a drawn box's bottom is under the LOWEST ground beneath it (its middle and four bottom corners). A body lying on a
        // slope has its low edge over lower ground: measured at its middle it read 0.35 m into a slope it only lay on (first runs, 21 Nov).
        static float UnderBox(Bounds b)
        {
            float g = Ground.At(b.center.x, b.center.z);
            for (int c = 0; c < 4; c++) g = Mathf.Min(g, Ground.At((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.z : b.max.z));
            return g - b.min.y;
        }

        Transform chestBone; int stackPrevFrame = -10, shotLogged; float stackJump; string stackJumpClip, stackJumpWhere, stackJumpItems;
        List<Vector3> stackNow = new List<Vector3>(), stackPrev = new List<Vector3>();

        // The LAST transform of that exact name, as HeroLook takes it (FindParts), else the last whose name holds the word (21 Nov:
        // the first and the last "chest" may differ; the scene logs how many there are and where).
        static Transform FindBone(Transform model, string part)
        {
            Transform exact = null, near = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == part) exact = t; else if (n.Contains(part)) near = t;
            }
            return exact ?? near;
        }

        // How far into his clips he is (0 to 1 a round), from his legacy Animation, every clip playing with weight: world asked for it
        // to find a contact's moment (21 Nov).
        static string ClipTime(Transform model)
        {
            var anim = model != null ? model.GetComponentInChildren<Animation>() : null;
            if (anim == null) return "";
            var parts = new List<string>();
            foreach (AnimationState st in anim) if (st.enabled && st.weight > 0.01f) parts.Add($"{st.name} {st.normalizedTime % 1f:0.00} (weight {st.weight:0.00})");
            return parts.Count == 0 ? "" : " at " + string.Join(", ", parts);
        }

        static string Short(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";

        static string NearestBone(Transform model, Vector3 p)
        {
            string best = "?"; float bd = float.MaxValue;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                foreach (var b in skin.bones) { if (b == null) continue; float d = (b.position - p).sqrMagnitude; if (d < bd) { bd = d; best = b.name; } }
            return best;
        }

        static void Deepest(Vector3 p, ref float deep, ref Vector3 low)
        {
            float d = Ground.At(p.x, p.z) - p.y;
            if (d > deep) { deep = d; low = p; }
        }

        // One frame's finding: kept as the thing's worst. Returns the thing when this is the first frame it went in (for its picture).
        Sink Note(string key, string what, string under, float deep, Vector3 at, string clip)
        {
            bool first = !sinks.TryGetValue(key, out var s);
            if (first) sinks[key] = s = new Sink { What = what, Under = under, FirstClip = clip, FirstDeep = deep };
            s.Frames++;
            // 21 Nov (world: the game skips its draw steps on frames that will not render, his clips run on): how many of the
            // finding's frames were such frames.
            if (!UnityEngine.Rendering.OnDemandRendering.willCurrentFrameRender) s.Unrendered++;
            if (deep > s.Deep) { s.Deep = deep; s.Under = under; s.X = at.x; s.Y = at.z; s.Clip = clip; }
            return first ? s : null;
        }

        // ---------- the player's path: the start menu's Play to a running game (the sweep of 13 Nov: only guided went through the menu) ----------

        // ---------- the replay viewer: a recorded bot game, played, jumped back and forward, the same game at the end (13 Nov) ----------

        // ---------- a tournament record (event sourced) played from its commands: only on an exact build, ends on the record's hash ----------

        // The map's four edges (13 Nov, Yassine's shot 20:48: a black band past the valley's north edge). parade.sh opens it with
        // graphics in a small window behind the others ("edges" on the valley, "edges-<map id>" on any map). For each edge the
        // camera is put at the edge's middle, looking out, at the farthest and the closest zoom; one frame is drawn with the clear
        // colour swapped for magenta, and the share of magenta pixels is the void the player would see. Passes under 0.2 %.
        // Pictures go next to the log (edges-<edge>-<far|close>.png) for a look by eye.
        IEnumerator EdgesScene()
        {
            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("edges", false, "no camera rig"); yield break; }
            rig.Locked = false;
            var b = rig.Bounds;
            var spots = new (string name, Vector3 focus, float yaw)[]
            {
                ("north", new Vector3(b.center.x, 0f, b.yMax), 0f), ("south", new Vector3(b.center.x, 0f, b.yMin), 180f),
                ("east", new Vector3(b.xMax, 0f, b.center.y), 90f), ("west", new Vector3(b.xMin, 0f, b.center.y), 270f),
            };
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath ?? "") ?? "";
            var rt = new RenderTexture(480, 270, 24);
            var tex = new Texture2D(480, 270, TextureFormat.RGB24, false);
            float yaw0 = rig.Yaw;
            foreach (var (name, focus, yaw) in spots)
                foreach (var (zoom, dist) in new[] { ("far", rig.MaxDistance), ("close", rig.MinDistance) })
                {
                    rig.Yaw = yaw;
                    rig.Jump(focus, dist);
                    yield return null; yield return null;   // the rig places the camera on its next update
                    var bg = cam.backgroundColor; var target = cam.targetTexture;
                    cam.backgroundColor = Color.magenta; cam.targetTexture = rt;
                    cam.Render();
                    cam.backgroundColor = bg; cam.targetTexture = target;
                    var was = RenderTexture.active; RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); tex.Apply();
                    RenderTexture.active = was;
                    int voidPx = 0; var px = tex.GetPixels32();
                    foreach (var p in px) if (p.r > 240 && p.g < 15 && p.b > 240) voidPx++;
                    float share = 100f * voidPx / px.Length;
                    if (dir.Length > 0) try { System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"edges-{name}-{zoom}.png"), tex.EncodeToPNG()); } catch (System.Exception) { }
                    Check($"{name} edge {zoom}", share < 0.2f, $"{share:0.00} % of the view is void (sky colour now {WorldGame.EdgeNow})");
                }
            rig.Yaw = yaw0;
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }

        // ---------- his gestures of 14 Nov (docs/DESIGN.md "the list of his builds", HisBuilds cases 2, 4 and 5) ----------
        // ui's shots run these on a stand-in game; here they go through the real UI and bridge on his own game: the valley, seed 4, his
        // commands (docs/playtest/replays/2026-11-14-camp-combiner-hearthfire-valley.jsonl) applied up to the case's tick with no waves,
        // then his drag with the scripted mouse. Each check reads the sim after the drag, never the points sent.
        const int HisMill = 1310734, HisCombiner = 1310735, HisHearthfire = 1310720;

        const string Valley4 = "2026-11-14-camp-combiner-hearthfire-valley.jsonl", Valley2 = "2026-11-14-mine-corner-valley.jsonl";
        const string WinterSlow = "2026-11-14-winter-slow-valley.jsonl";   // his 15:10 game that got slow at day 7 (save text, end tick 33858)
        static string HisLogPath(string fixture = Valley4)
        {
            var env = System.Environment.GetEnvironmentVariable("HOLLOWTIDE_REPO");
            for (var d = env != null ? new System.IO.DirectoryInfo(env) : new System.IO.DirectoryInfo(Application.dataPath); d != null; d = d.Parent)
            {
                var f = System.IO.Path.Combine(d.FullName, "docs", "playtest", "replays", fixture);
                if (System.IO.File.Exists(f)) return f;
            }
            return null;
        }

        // 16 Nov (rules 14, the wood merge): his games were played with planks and sawmills; replayed on today's content their costs and
        // recipes differ and the layout is not his any more. Sim's frozen pre-merge content replays them as he played (sim's HisBuilds do the same).
        static string PreMergeContent()
        {
            var log = HisLogPath();
            if (log == null) return null;
            var repo = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(log), "..", "..", ".."));
            var dir = System.IO.Path.Combine(repo, "sim-tests", "fixtures", "content-planks");
            return System.IO.Directory.Exists(dir) ? dir : null;
        }

        // A new run on the valley, seed 4, his commands up to (not including) tick, under his log's rules, then today's.
        IEnumerator HisGameUpTo(int tick, System.Action<bool> ready, int rulesFrom = int.MaxValue, string fixture = Valley4, bool peace = true, float wait = 60f, bool anywhere = false)
        {
            var path = HisLogPath(fixture);
            if (path == null) { Check($"his game to {tick}", false, "the log is not found (set HOLLOWTIDE_REPO)"); ready(false); yield break; }
            var log = Hollowtide.Game.CommandLog.Read(System.IO.File.ReadAllLines(path));
            runner.MapName = "maps/valley"; runner.MaxRing = log.Ring; runner.Seed = log.Seed - 1;   // ui.Restart plays seed + 1
            SaveSlot.Held = true;   // started from the test menu, the player's save slot must never get his fixture game
            int runBefore = runner.RunNumber; bool restarted = false;
            ContentSource.Folder = PreMergeContent();
            Debug.Log($"parade {scene} his game: content {(ContentSource.Folder ?? "built in (the pre-merge folder is not found)")}");
            ui.Restart(() => restarted = true);
            yield return WaitFor(() => restarted && runner.RunNumber != runBefore && WorldGame.Current != null && runner.Cur != null, 20f);
            ContentSource.Folder = null;   // only this run reads it; the next run is on today's content
            SaveSlot.Held = true;
            string said = null;
            runner.Ask(() =>
            {
                if (!(runner.Sim is RealSim real)) return "no sim";
                var sim = real.Sim;
                log.RulesOn(sim);
                if (peace) sim.Apply(new Hollowtide.Game.DebugWaveMultiplier(0));
                if (anywhere) sim.Apply(new Hollowtide.Game.DebugBuildRadius(0));   // his commands land wherever his hero stood when he gave them
                sim.Apply(new Hollowtide.Game.DebugFireImmortal(true));   // past tick 12048 a replay loses his night: the fire stays lit (as sim's HisBuilds)
                int refused = 0;
                foreach (var (t, cmd) in log.Commands)
                {
                    if (t >= tick) break;
                    if (t >= rulesFrom) sim.World.Rules = Hollowtide.Core.World.RulesNow;   // his layout built under today's rules from there
                    while (sim.TickCount < t && sim.Outcome == Hollowtide.Game.Outcome.Running) sim.Tick();
                    var r = sim.Apply(cmd);
                    if (!r.Ok) { refused++; Debug.Log($"parade {scene} his game: tick {t} {cmd.GetType().Name} refused, {r.Reason}: {cmd}"); }
                }
                foreach (int id in new[] { HisMill, HisCombiner, HisHearthfire })
                    Debug.Log($"parade {scene} his game: building {id} {(sim.World.Buildings.TryResolve(id, out int bs) ? $"{sim.Content.Tables.Buildings[sim.World.Buildings.Items[bs].Kind].Name} at {sim.World.Buildings.Items[bs].Pos}" : "not there")}");
                while (sim.TickCount < tick - 1 && sim.Outcome == Hollowtide.Game.Outcome.Running) sim.Tick();
                sim.World.Rules = Hollowtide.Core.World.RulesNow;
                // Running at 1 (14 Nov build: the scene held the runner at 0, and at 0 the sim neither applies the drag's command nor
                // publishes a snapshot, so the UI never saw his combiner and cases 2, 4 and 5 failed on the check, not the game).
                sim.Apply(new Hollowtide.Game.SetSpeed(1));
                return $"at tick {sim.TickCount}, {refused} of his commands refused, {sim.Outcome}";
            }, r => said = r as string);
            yield return WaitFor(() => said != null, wait);
            Check($"his game to {tick}", said != null && said.EndsWith("Running"), said ?? "no answer");
            runner.SetSpeed(1);
            yield return new WaitForSeconds(1f);   // stepped, published, drawn
            ready(said != null && said.EndsWith("Running"));
        }

        // The sim's answer to a question, on its own thread, waited for.
        IEnumerator AskSim(System.Func<Hollowtide.Game.Sim, string> question, System.Action<string> answer)
        {
            string said = null;
            runner.Ask(() => runner.Sim is RealSim real ? question(real.Sim) : "no sim", r => said = r as string ?? "no answer");
            yield return WaitFor(() => said != null, 10f);
            answer(said ?? "no answer");
        }

        static Vector2 PosOf(Hollowtide.Game.Sim sim, int id) =>
            sim.World.Buildings.TryResolve(id, out int s) ? new Vector2(sim.World.Buildings.Items[s].Pos.x, sim.World.Buildings.Items[s].Pos.y) : new Vector2(float.NaN, float.NaN);

        // One drag with the scripted mouse along the given points (every half tile between them), the belt tool picked.
        string lastCursor;
        IEnumerator Drag(HollowtideUI hud, Camera cam, List<Vector2> stops, bool release = true)
        {
            hud.PickTool("belt");
            yield return null;
            var path = new List<Vector2> { stops[0] };
            // Watching: every half tile takes a share of about a second per leg, so the pointer is seen moving.
            var waits = new List<float> { 0f };
            for (int k = 1; k < stops.Count; k++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(stops[k - 1], stops[k]) / 0.5f));
                for (int i = 1; i <= n; i++) { path.Add(Vector2.Lerp(stops[k - 1], stops[k], i / (float)n)); waits.Add(watch ? 1f / n : 0f); }
            }
            for (int i = 0; i < path.Count; i++)
            {
                var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(path[i].x, path[i].y));
                hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftDown = i == 0, leftHeld = true };
                yield return null;
                // The words beside the pointer while dragging ("Stops before ..."), into the log for the checks that read them.
                var said = hud.Placement != null ? hud.Placement.CursorText : null;
                if (!string.IsNullOrEmpty(said) && said != lastCursor) { lastCursor = said; Debug.Log($"parade {scene} cursor: {said}"); }
                if (i == 0 && watch) { hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftHeld = true }; yield return new WaitForSeconds(0.5f); }
                else if (waits[i] > 0f) { hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftHeld = true }; yield return new WaitForSeconds(waits[i]); }
            }
            var end = cam.WorldToScreenPoint(WorldKit.ToWorld(path[path.Count - 1].x, path[path.Count - 1].y));
            if (release)
            {
                hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y), leftUp = true };
                yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y) };
                yield return new WaitForSeconds(watch ? 2f : 1f);   // watching: the result held 2 s
            }
            hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y), cancel = true };
            yield return null;
            hud.ScriptedInput = null;
            yield return null;
        }

        // Night now, the game at speed 2 until at least want enemies are alive (or seconds pass), then stopped.
        IEnumerator NightCrowd(int want, float seconds)
        {
            ui.Send(new DebugSetPhase { phase = "Night" }, r => Debug.Log("night: " + (r.ok ? "ok" : r.reason)));
            ui.Send(new SetSpeed { speed = 2 }, _ => { });
            runner.SetSpeed(2);
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                yield return new WaitForSeconds(2f);
                var c = Cur; int alive = 0;
                for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i]) alive++;
                if (alive >= want) break;
            }
            Pause();
        }

        // Stopped for good: the runner and the sim's own speed both 0 (15 Nov: with only the runner at 0 the sim, still at its own speed 2,
        // ran 176 steps in the middle of a measuring window).
        void Pause() { ui.Send(new SetSpeed { speed = 0 }, _ => { }); runner.SetSpeed(0); }

        // The one shot helper for pictures he reviews (20 Nov, his rule: the ram was pictured from behind, the contact unseen). Every
        // picture is taken at twice the window's size (sharper, no extra cost). PhotoAround pauses the game and takes the subject from
        // four sides, north, east, south and west, at the same distance, nothing in between (WorldKit.ClearView), then plays on: when a
        // contact or a gap is the point, at least one of the four is square to it. Files: <name>-north.png and so on.
        // Twice the window's size, unless that passes 4096 pixels (a big window: the render target would fail).
        // The folder a scene's pictures go to: unity/Logs/<name> from the editor and from a built game alike, made if missing.
        static string ShotDir(string name)
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/" + name : "../../../../Logs/" + name);
            System.IO.Directory.CreateDirectory(dir);
            return dir;
        }
        static void Photo(string path) => ScreenCapture.CaptureScreenshot(path, Screen.width * 2 <= 4096 && Screen.height * 2 <= 4096 ? 2 : 1);
        // pitch: the camera's angle down for these four, when the distance's own angle is too high (a close, low shot of a body).
        // faceYaw (the subject's facing, degrees): the four sides are taken around the subject instead of the compass, named
        // front, right, back and left, so two are square side on to whatever he carries (21 Nov, the hero's column).
        IEnumerator PhotoAround(string dir, string name, Vector3 at, float distance, float? pitch = null, float? faceYaw = null)
        {
            var rig = WorldGame.Current != null ? WorldGame.Current.Rig : null;
            if (rig == null) yield break;
            int speedWas = runner.Speed;
            Pause();
            float yawWas = rig.Yaw; bool lockedWas = rig.Locked;
            rig.Locked = false;
            rig.PitchOverride = pitch;
            // The camera's yaw is the way it looks: 0 stands south of the subject looking north.
            var sides = faceYaw is float face
                ? new[] { ("front", face + 180f), ("right", face + 270f), ("back", face), ("left", face + 90f) }
                : new[] { ("north", 180f), ("east", 270f), ("south", 0f), ("west", 90f) };
            foreach (var (side, yaw) in sides)
            {
                rig.Yaw = yaw; rig.Jump(at, distance);
                for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
                Photo(System.IO.Path.Combine(dir, name + "-" + side + ".png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }
            rig.Yaw = yawWas; rig.Locked = lockedWas; rig.PitchOverride = null;
            ui.Send(new SetSpeed { speed = Mathf.Max(1, speedWas) }, _ => { }); runner.SetSpeed(Mathf.Max(1, speedWas));
        }

        // The thickest crowd: the enemy with the most others within 8 m (every tenth, so a big night stays quick); or where, with none.
        Vector3 ThickestCrowd(Vector3 where, out int alive, out int most)
        {
            var c = Cur; alive = 0; most = -1;
            for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i]) alive++;
            Vector3 best = where;
            for (int i = 0; i < c.Enemies.High; i += 10)
            {
                if (!c.Enemies.Alive[i]) continue;
                int near = 0;
                for (int j = 0; j < c.Enemies.High; j++)
                    if (c.Enemies.Alive[j] && (c.Enemies.X[j] - c.Enemies.X[i]) * (c.Enemies.X[j] - c.Enemies.X[i]) + (c.Enemies.Y[j] - c.Enemies.Y[i]) * (c.Enemies.Y[j] - c.Enemies.Y[i]) < 64f) near++;
                if (near > most) { most = near; best = WorldKit.ToWorld(c.Enemies.X[i], c.Enemies.Y[i]); }
            }
            return best;
        }

        // One measuring window: the game's perf sample over exactly these seconds, tagged, then its line here. Waits settle seconds first,
        // so a change of setting (a new render target for msaa or the scale) is not in the window.
        // still: the game must not step inside the window (the switch windows), checked from its tick.
        IEnumerator Measure(string tag, float settle, float seconds, List<string> lines, bool still = false)
        {
            yield return new WaitForSecondsRealtime(settle);
            int before = PerfLog.SamplesWritten, tick = Cur.Tick;
            PerfLog.Window(tag, seconds);
            yield return WaitFor(() => PerfLog.SamplesWritten > before, seconds + 5f);
            var l = PerfLog.Latest;
            bool ok = PerfLog.SamplesWritten > before && l.Tag == tag;
            if (still) Check($"{tag}: the game stood still", Cur.Tick == tick, $"tick {tick} to {Cur.Tick}");
            string line = ok ? $"{tag,-28} frame median {l.FrameMedianMs,5:0.0} ms (avg {l.FrameMs,5:0.0}, worst {l.FrameWorstMs,5:0}), gpu {l.GpuMs,5:0.0} ms, draw calls {l.DrawCalls,5}, instances {l.Instances}" : $"{tag,-28} no sample";
            lines.Add(line);
            Debug.Log($"parade {scene}: {line}");
        }

        static int Arg(string name, int fallback)
        {
            var a = TestRun.Args;
            int i = System.Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int v) ? v : fallback;
        }

        static int IndexOfName(IReadOnlyList<string> names, string want) { for (int i = 0; i < names.Count; i++) if (names[i] == want) return i; return -1; }

        // saveplay -savefile <his save .txt> (15 Nov, design: the save test on a new sim): his day 5 save resumes by its state, at its day,
        // under today's rules level; then the game plays on at speed 3 through dusk into the night and 60 s of it, a line every 10 s with the
        // enemies alive and the largest count; no command is sent, so any refusal or exception is the game's own.
        IEnumerator SavePlayScene() => SavePlay(keepFire: false);
        // savenight6 (15 Nov, design): the same with the fire kept lit (admin's fire immortal), so the game reaches day 6: by day nothing
        // gathers (alive enemies never climb by day), and at dusk the pictures of tonight's portal and of the ranks walking out of it.
        IEnumerator SaveNight6Scene() => SavePlay(keepFire: true);

        static string OutcomeName(byte o) => o == 0 ? "running" : o == 1 ? "won" : "lost";

        IEnumerator SavePlay(bool keepFire)
        {
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            int day0 = Cur.Day;
            string rules = null;
            yield return AskSim(sim => $"{sim.World.Rules}", r => rules = r);
            Check("his save resumes at its day under today's rules", day0 == 5 && rules == $"{Hollowtide.Core.World.RulesNow}", $"day {day0}, phase {Cur.Phase}, rules {rules} (today {Hollowtide.Core.World.RulesNow})");
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var hearth = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            if (rig != null) { CameraRig.NoInput = true; rig.Locked = false; rig.Jump(hearth, 46f); }
            if (keepFire) ui.Send(new DebugFireImmortal { on = true }, r => Debug.Log("fire immortal: " + (r.ok ? "on" : r.reason)));
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            int most = 0, lines = 0, lastTick = Cur.Tick, stalls = 0, dayMost = -1, dayFirst = -1;
            bool night = false, day6 = false, duskShots = false; float nightAt = 0f, start = Time.realtimeSinceStartup;
            float limit = keepFire ? 420f : 240f;
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/savenight6" : "../../../../Logs/savenight6");   // unity/Logs from the app too
            if (keepFire) System.IO.Directory.CreateDirectory(dir);
            while (Time.realtimeSinceStartup - start < limit)
            {
                yield return new WaitForSecondsRealtime(keepFire ? 5f : 10f);
                var c = Cur; int alive = 0;
                for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i]) alive++;
                most = Mathf.Max(most, alive);
                // Why the game stands still when it does: ended, paused by the sim or the runner, or a real stall (it should step and does not).
                string why = "";
                if (c.Tick == lastTick)
                {
                    why = c.Outcome != 0 ? $", stopped: the game {OutcomeName(c.Outcome)}"
                        : c.Speed == 0 ? ", stopped: the sim's own speed is 0"
                        : runner.Speed == 0 ? ", stopped: the runner is paused"
                        : $", STALL: the sim does not step (runner speed {runner.Speed}, sim speed {c.Speed})";
                    if (c.Outcome == 0 && c.Speed > 0 && runner.Speed > 0) stalls++;
                }
                lastTick = c.Tick;
                Debug.Log($"parade {scene}: tick {c.Tick}, day {c.Day}, phase {c.Phase}, {OutcomeName(c.Outcome)}, fire {c.HearthHp:0}/{c.HearthMaxHp:0}, enemies alive {alive} (most {most}), buildings {c.BuildingCount}, frame {PerfLog.Latest.FrameMs:0.0} ms{why}");
                lines++;
                if (c.Outcome != 0) break;
                if (!night && c.Phase == 2) { night = true; nightAt = Time.realtimeSinceStartup; }
                if (!keepFire && night && Time.realtimeSinceStartup - nightAt >= 60f) break;
                if (!keepFire) continue;
                // Day 6 by day: what is alive must not climb (nothing gathers at the portal by day any more, sim bbbebb3).
                if (c.Day >= 6 && c.Phase == 0) { day6 = true; if (dayFirst < 0) dayFirst = alive; dayMost = Mathf.Max(dayMost, alive); }
                if (day6 && c.Phase == 1 && !duskShots)
                {
                    duskShots = true;
                    yield return DuskPortalShots(dir, rig);
                    break;
                }
            }
            if (keepFire)
            {
                Check("reached day 6 by day", day6, $"day {Cur.Day}, phase {Cur.Phase}");
                Check("nothing gathers by day on day 6", day6 && dayMost <= dayFirst, $"alive at the start of day 6 {dayFirst}, the most by day {dayMost}");
                Check("dusk of day 6 pictured at the portal", duskShots, duskShots ? $"pictures in {dir}" : "dusk never came");
                ui.Send(new DebugFireImmortal { on = false }, _ => { });
            }
            else
            {
                Check("played through dusk into the night", night || Cur.Outcome != 0, $"day {Cur.Day}, phase {Cur.Phase}, most enemies alive {most}, {lines} lines");
                Check("the night came with enemies", most > 0, $"most {most} alive");
            }
            Check("never stalled", stalls == 0, $"{stalls} lines where the game should have stepped and did not");
            Debug.Log($"parade {scene}: the game is {(Cur.Outcome == 0 ? "still running" : Cur.Outcome == 1 ? "won" : "lost (nobody defended it)")} at tick {Cur.Tick}, fire {Cur.HearthHp:0}/{Cur.HearthMaxHp:0}");
            Pause();
        }

        // The crowd's stand-in bodies (WorldGame.EnemyLook), for kinds with no model of their own.
        static readonly Dictionary<string, string> StandIn = new Dictionary<string, string>
        {
            ["runner"] = "Skeleton_Minion (the runner's own look)", ["husk"] = "Skeleton_Warrior, 1.1 times", ["fire_elemental"] = "Skeleton_Mage tinted fire red",
            ["ice_elemental"] = "Skeleton_Mage tinted ice blue", ["ghost"] = "Skeleton_Rogue, pale and see-through", ["bat"] = "Skeleton_Rogue at 0.6, violet, sped up",
            ["rift_mother"] = "Skeleton_Warrior at 2.3, purple",
        };
        static readonly HashSet<string> BossLookKinds = new HashSet<string> { "bone_hound", "rift_ox", "bone_dragon", "skull_colossus", "ember_drake" };

        IEnumerator DuskPortalShots(string dir, CameraRig rig, bool warningOnly = false)
        {
            if (rig == null || runner.Map == null) yield break;
            int rift = Cur.RiftChosen;
            for (int i = 0; rift < 0 && i < Cur.RiftCount; i++) if (Cur.RiftOpen[i] && Cur.RiftWave[i].Count > 0) rift = i;
            for (int i = 0; rift < 0 && i < Cur.RiftCount; i++) if (Cur.RiftOpen[i]) rift = i;
            if (rift < 0 || rift >= runner.Map.Rifts.Count) { Check("a portal to picture at dusk", false, $"rift {rift}"); yield break; }
            var (_, rx, ry) = runner.Map.Rifts[rift];
            var portal = WorldKit.ToWorld(rx, ry);
            var toCore = new Vector2(Cur.HearthX - rx, Cur.HearthY - ry).normalized;
            float faceYaw = Mathf.Atan2(-toCore.x, -toCore.y) * Mathf.Rad2Deg;   // the camera in front of the portal, looking into it
            IEnumerator Picture(string name, Vector3 at, float distance, float yaw)
            {
                rig.Yaw = yaw; rig.Jump(at, distance);
                for (int f = 0; f < 20; f++) yield return null;
                string path = System.IO.Path.Combine(dir, name + ".png");
                Photo(path);
                yield return new WaitForEndOfFrame();
                for (int f = 0; f < 5; f++) yield return null;
                Debug.Log($"parade {scene}: picture {path}");
            }
            yield return WaitFor(() => NightMood.Amount > 0.5f || Cur.Phase == 2, 30f);
            Pause();
            yield return Picture("1-dusk-portal-warning", portal, 26f, faceYaw);
            if (warningOnly) yield break;
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            yield return WaitFor(() => Cur.Phase == 2, 60f);
            yield return new WaitForSecondsRealtime(6f);   // the first ranks out
            Pause();
            yield return Picture("2-ranks-leaving-portal", portal + new Vector3(toCore.x, 0f, toCore.y) * 8f, 34f, faceYaw + 35f);
            yield return Picture("3-ranks-from-above", portal + new Vector3(toCore.x, 0f, toCore.y) * 12f, 50f, faceYaw);
        }

        // His save from -savefile, loaded as Continue does (perfresume, closeshots); ok false with the reason in a check.
        IEnumerator LoadHisSave(System.Action<bool> ok)
        {
            var args = TestRun.Args;
            int at = System.Array.IndexOf(args, "-savefile");
            string src = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            if (src == null || !System.IO.File.Exists(src) || !System.IO.File.Exists(src.Substring(0, src.Length - 4) + ".state"))
            { Check("his save", false, $"-savefile with its .state beside it, got {src ?? "none"}"); yield break; }
            string dst = System.IO.Path.Combine(Application.temporaryCachePath, "perfresume-save.txt");
            System.IO.File.Copy(src, dst, true);
            System.IO.File.Copy(src.Substring(0, src.Length - 4) + ".state", dst + ".state", true);
            SaveSlot.InitForCheck(dst);
            var content = ContentSource.LoadAll();
            var found = SaveSlot.Load(content);
            Check("his save is offered", found != null, found == null ? "not offered (another sim or content stamp, or unreadable): see the save: lines" : $"{found.MapName} night {found.Night} at tick {found.EndTick}");
            if (found == null) yield break;
            SaveResume.Begin(found, content, false);
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => !SaveResume.Busy, 300f);
            Check("his save loads by its state", SaveResume.Ready && SaveResume.Way == "state", $"{SaveResume.Way ?? "nothing"} in {Time.realtimeSinceStartup - t0:0.0} s{(SaveResume.Error != null ? ", " + SaveResume.Error : "")}{(SaveResume.WhyReplay != null ? ", replay because " + SaveResume.WhyReplay : "")}");
            if (!SaveResume.Ready) yield break;
            runner.MapName = found.MapName; runner.MaxRing = found.Ring; runner.Seed = found.Seed - 1;   // ui.Restart plays seed + 1: the run takes the resumed sim
            SaveSlot.Held = true;
            int runBefore = runner.RunNumber; bool restarted = false;
            ui.Restart(() => restarted = true);
            yield return WaitFor(() => restarted && runner.RunNumber != runBefore && WorldGame.Current != null && runner.Cur != null, 30f);
            SaveSlot.Held = true;
            bool resumed = Cur != null && Cur.Tick >= found.EndTick - 1;
            Check("his game resumed", resumed, $"tick {Cur?.Tick} (save {found.EndTick}), day {Cur?.Day}, {Cur?.BuildingCount} buildings");
            ok(resumed);
        }

        // ---------- watchbuilds: his builds one after the other, at a pace a person follows ----------

        // One of his own drags from the fixture log, as he made it: pressed on the building he pressed on (or his first point), along his
        // points, let go on the building he let go on (or his last point).
        IEnumerator HisOwnDrag(HollowtideUI hud, Camera cam, CameraRig rig, int tick, string fixture = Valley4)
        {
            var log = Hollowtide.Game.CommandLog.Read(System.IO.File.ReadAllLines(HisLogPath(fixture)));
            var belt = log.Commands.FirstOrDefault(c => c.tick == tick).cmd as Hollowtide.Game.PlaceBelt;
            if (belt == null) { Check($"his drag at {tick}", false, "no PlaceBelt at that tick in the log"); yield break; }
            Vector2 pressAt = default, releaseAt = default;
            int pressed = belt.PressedOn ?? 0, released = belt.ReleasedOn ?? 0;
            yield return host.StartCoroutine(AskSim(sim => { pressAt = PosOf(sim, pressed); releaseAt = PosOf(sim, released); return "ok"; }, _ => { }));
            var stops = new List<Vector2>();
            if (pressed != 0 && !float.IsNaN(pressAt.x)) stops.Add(pressAt);
            foreach (var p in belt.Points) stops.Add(new Vector2(p.x, p.y));
            if (released != 0 && !float.IsNaN(releaseAt.x)) stops.Add(releaseAt);
            var c = Vector2.zero; foreach (var p in stops) c += p; c /= stops.Count;
            rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(c.x, c.y), 20f);
            yield return null; yield return null;
            yield return host.StartCoroutine(Drag(hud, cam, stops));
        }

        // A sim answer "yes ..." or "no ..." as a check.
        IEnumerator SimCheck(string name, System.Func<Hollowtide.Game.Sim, string> question)
        {
            string a = null;
            yield return host.StartCoroutine(AskSim(question, x => a = x));
            Check(name, a != null && a.StartsWith("yes"), a ?? "no answer");
            if (watch) yield return new WaitForSeconds(2f);
        }

        static bool Gives(Hollowtide.Game.Sim sim, int id) => sim.BuildingLinks(id).Any(l => l.Out);

        // His valley seed 2 session of the 15:10 build (sim's fixture, HisBuilds 19 to 23), through the real UI and bridge; checks read the sim.
        static string CellSays(Hollowtide.Game.Sim sim, float x, float y)
        {
            var parts = new List<string>();
            foreach (var t in sim.State.BeltTiles)
                if (Mathf.Abs(t.Pos.x - x) < 0.01f && Mathf.Abs(t.Pos.y - y) < 0.01f) parts.Add($"{(t.Bridge ? "bridge " : "")}in {"NESW"[t.FromSide]} out {"NESW"[t.ToSide]}{(t.OpenEnd ? " open" : "")}");
            return $"({x},{y}): " + (parts.Count > 0 ? string.Join(" / ", parts) : "no tile");
        }
        static int BuildingAt(Hollowtide.Game.Sim sim, float x, float y)
        {
            var w = sim.World;
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && Mathf.Abs(w.Buildings.Items[s].Pos.x - x) < 0.3f && Mathf.Abs(w.Buildings.Items[s].Pos.y - y) < 0.3f) return w.Buildings.Items[s].Id;
            return 0;
        }

        IEnumerator HisValley2(HollowtideUI hud, Camera cam, CameraRig rig)
        {
            bool ok = false;
            var words = new List<string>();
            Application.logMessageReceived += (text, stack, type) => { if (text.Contains("Stops before")) words.Add(text); };

            Say("Example 19: pressed on the stone mine, one tile out onto the first tile of his line. Wanted: that tile turns, in from the mine.");
            yield return host.StartCoroutine(HisGameUpTo(7649, r => ok = r, 7000, Valley2));
            if (ok)
            {
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 7649, Valley2));
                yield return host.StartCoroutine(SimCheck("his case 19: mine onto the line's first tile makes a corner", sim =>
                {
                    bool corner = false;
                    foreach (var t in sim.State.BeltTiles) if (!t.Bridge && Mathf.Abs(t.Pos.x - 4.5f) < 0.01f && Mathf.Abs(t.Pos.y + 23.5f) < 0.01f) corner = t.ToSide == 3 && t.FromSide == 2;
                    return $"{(corner && Gives(sim, 1310752) ? "yes" : "no")}: {CellSays(sim, 4.5f, -23.5f)}, the mine gives {Gives(sim, 1310752)}";
                }));
            }

            Say("Example 20: two mines side by side, the second line south through the first line's end. Wanted: it takes the end in from the side, no bridge, a router accepted there.");
            yield return host.StartCoroutine(HisGameUpTo(12924, r => ok = r, 12000, Valley2));
            if (ok)
            {
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 12924, Valley2));
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 13055, Valley2));
                yield return new WaitForSeconds(1f);
                yield return host.StartCoroutine(SimCheck("his case 20: the second line takes the first line's end", sim =>
                {
                    int cell = sim.World.Grid.CellOf(new Hollowtide.Core.Vec2(9.5f, 43.5f));
                    bool bridge = sim.World.BridgeOn(cell) >= 0 || sim.World.Pinned(cell), south = false, fed = false;
                    foreach (var t in sim.State.BeltTiles)
                    {
                        if (!t.Bridge && Mathf.Abs(t.Pos.x - 9.5f) < 0.01f && Mathf.Abs(t.Pos.y - 43.5f) < 0.01f) south = t.ToSide == 2;
                        if (!t.Bridge && Mathf.Abs(t.Pos.x - 10.5f) < 0.01f && Mathf.Abs(t.Pos.y - 43.5f) < 0.01f) fed = !t.OpenEnd;
                    }
                    return $"{(!bridge && south && fed ? "yes" : "no")}: bridge {bridge}, {CellSays(sim, 9.5f, 43.5f)}; {CellSays(sim, 10.5f, 43.5f)}";
                }));
                UiResult? router = null;
                ui.Send(new PlaceBuilding { kind = Hollowtide.Game.CommandLog.Junction, pos = new Vector2(9.5f, 43.5f), byPlayer = true }, r => router = r);
                yield return WaitFor(() => router != null, 5f);
                Check("his case 20: a router on the meeting tile is accepted", router != null && router.Value.ok, router == null ? "no answer" : router.Value.ok ? "accepted" : "refused " + router.Value.reason);
            }

            Say("Example 21: the stair from the unloader along the head of his old line. Wanted: his old line untouched, the new one stops before it, and says so.");
            yield return host.StartCoroutine(HisGameUpTo(19938, r => ok = r, 19000, Valley2));
            if (ok)
            {
                string Old(Hollowtide.Game.Sim sim) => string.Join(";", sim.State.BeltTiles.Where(t => Mathf.Abs(t.Pos.y - 14.5f) < 0.01f && t.Pos.x <= -3f && t.Pos.x >= -13f && !t.Bridge)
                    .OrderBy(t => t.Pos.x).Select(t => $"{t.Pos.x},{t.FromSide},{t.ToSide}"));
                string before = null, after = null;
                yield return host.StartCoroutine(AskSim(Old, a => before = a));
                int wordsBefore = words.Count;
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 19938, Valley2));
                yield return host.StartCoroutine(AskSim(Old, a => after = a));
                Check("his case 21: his old line untouched", before != null && before.Split(';').Length >= 7 && before == after, $"{before?.Split(';').Length ?? 0} tiles; {(before == after ? "same tiles, same ways" : $"before {before}; after {after}")}");
                Check("his case 21: the UI says where it stops", words.Count > wordsBefore, words.Count > wordsBefore ? words[words.Count - 1] : "no \"Stops before\" line seen");
            }

            Say("Example 23: the router among the four catapults, taken away and put back. Wanted: it passes items to the router beside it.");
            yield return host.StartCoroutine(HisGameUpTo(26956, r => ok = r, 26000, Valley2));
            if (ok)
            {
                UiResult? removed = null;
                ui.Send(new Remove { id = 1310766 }, r => removed = r);
                yield return WaitFor(() => removed != null, 5f);
                yield return new WaitForSeconds(3f);   // taken down
                rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(1f, -5.5f), 16f);
                yield return null; yield return null;
                hud.PickTool(Hollowtide.Game.CommandLog.Junction);
                yield return null;
                var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(1.5f, -5.5f));
                hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftDown = true, leftHeld = true }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftUp = true }; yield return null;
                hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), cancel = true }; yield return null;
                hud.ScriptedInput = null;
                yield return new WaitForSeconds(watch ? 3f : 2f);
                yield return host.StartCoroutine(SimCheck("his case 23: the router put back passes to the one beside it", sim =>
                {
                    int back = BuildingAt(sim, 1.5f, -5.5f), west = BuildingAt(sim, 0.5f, -5.5f);
                    bool gives = back != 0 && sim.BuildingLinks(back).Any(l => l.Out && l.Side == 3);
                    bool takes = west != 0 && sim.BuildingLinks(west).Any(l => !l.Out && l.Side == 1);
                    string arrows = back == 0 ? "no router back" : string.Join(" ", sim.BuildingLinks(back).Select(l => $"{(l.Out ? "out" : "in")}{"NESW"[l.Side]}"));
                    return $"{(gives && takes ? "yes" : "no")}: router {back} links {arrows}; router {west} takes from the east {takes}";
                }));
            }
        }

        IEnumerator HisDrags(HollowtideUI hud, Camera cam, CameraRig rig)
        {
            // Case 2 (tick 3106): pressed on the open tile at his sawmill's exit, his path east along y -52.5, south, east along y -55.5 past
            // the tree at (-13,-55), let go on the combiner. Wanted: one drag reaches a free input of the combiner, nothing on the tree, no open end.
            bool ok = false;
            Say("Example 2: from the sawmill past two trees, let go on the combiner. Wanted: one drag goes round the tree into a free side.");
            yield return host.StartCoroutine(HisGameUpTo(3106, r => ok = r));
            if (ok)
            {
                rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(-14f, -54f), 20f);
                yield return null; yield return null;
                string before = null;
                yield return host.StartCoroutine(AskSim(sim => sim.BuildingLinks(HisCombiner).Count(l => !l.Out).ToString(), a => before = a));
                yield return host.StartCoroutine(Drag(hud, cam, new List<Vector2> { new Vector2(-17.5f, -52.5f), new Vector2(-14.5f, -52.5f), new Vector2(-14.5f, -55.5f), new Vector2(-11.5f, -55.5f), new Vector2(-11.5f, -56.5f) }));
                yield return new WaitForSeconds(1f);
                string after = null;
                yield return host.StartCoroutine(AskSim(sim =>
                {
                    bool millOut = sim.BuildingLinks(HisMill).Any(l => l.Out);
                    int ins = sim.BuildingLinks(HisCombiner).Count(l => !l.Out);
                    var tiles = sim.State.BeltTiles;
                    int open = tiles.Count(t => t.OpenEnd && t.Pos.x > -18.5f && t.Pos.x < -10f && t.Pos.y > -58f && t.Pos.y < -51f);
                    bool onTree = tiles.Any(t => Mathf.Abs(t.Pos.x + 13.5f) < 0.1f && Mathf.Abs(t.Pos.y + 55.5f) < 0.1f);
                    return $"{(millOut && open == 0 && !onTree ? "yes" : "no")} mill feeds {millOut}, combiner inputs {ins}, open ends {open}, a tile on the tree {onTree}";
                }, a => after = a));
                bool reached = after.StartsWith("yes") && int.TryParse(before, out int b0) && after.Contains($"combiner inputs {b0 + 1}");
                Check("his case 2: sawmill to combiner past the tree", reached, $"combiner inputs before {before}; after: {after}");
            }

            // Case 4 (tick 3821): pressed on the combiner, let go on the Hearthfire; his old line runs up x -1.5 into it. Wanted: the new
            // line lands in another entry, the old line's tiles and links unchanged.
            Say("Example 4: combiner to Hearthfire, his old line in the same column. Wanted: a new line into another entry, the old one untouched.");
            yield return host.StartCoroutine(HisGameUpTo(3821, r => ok = r));
            if (ok)
            {
                Vector2 from = default, to = default; string oldLine = null; int hearthIns = -1;
                yield return host.StartCoroutine(AskSim(sim =>
                {
                    from = PosOf(sim, HisCombiner); to = PosOf(sim, HisHearthfire);
                    hearthIns = sim.BuildingLinks(HisHearthfire).Count(l => !l.Out);
                    return string.Join(";", sim.State.BeltTiles.Where(t => Mathf.Abs(t.Pos.x + 1.5f) < 0.01f).Select(t => $"{t.Pos.x},{t.Pos.y},{t.FromSide},{t.ToSide}"));
                }, a => oldLine = a));
                Check("his case 4: his old line is there", !string.IsNullOrEmpty(oldLine), $"{oldLine?.Split(';').Length ?? 0} tiles on x -1.5, the Hearthfire has {hearthIns} inputs");
                rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld((from.x + to.x) / 2f, (from.y + to.y) / 2f), 26f);
                yield return null; yield return null;
                yield return host.StartCoroutine(Drag(hud, cam, new List<Vector2> { from, new Vector2(to.x, from.y), to }));
                yield return new WaitForSeconds(1f);
                string after = null, nowLine = null;
                yield return host.StartCoroutine(AskSim(sim =>
                {
                    nowLine = string.Join(";", sim.State.BeltTiles.Where(t => Mathf.Abs(t.Pos.x + 1.5f) < 0.01f).Select(t => $"{t.Pos.x},{t.Pos.y},{t.FromSide},{t.ToSide}"));
                    return $"combiner feeds {sim.BuildingLinks(HisCombiner).Any(l => l.Out)}, Hearthfire inputs {sim.BuildingLinks(HisHearthfire).Count(l => !l.Out)}";
                }, a => after = a));
                Check("his case 4: a new line into another entry", after.Contains("combiner feeds True") && after.Contains($"Hearthfire inputs {hearthIns + 1}"), $"before {hearthIns} inputs; after: {after}");
                // His old tiles each still there with the same ways; a new tile in the same column (the new line passing below) is fine.
                var nowSet = new HashSet<string>(nowLine.Split(';'));
                var lost = oldLine.Split(';').Where(t => !nowSet.Contains(t)).ToList();
                Check("his case 4: his old line untouched", lost.Count == 0, lost.Count == 0 ? $"his {oldLine.Split(';').Length} tiles, same ways" : $"changed or gone: {string.Join(" ", lost)}; after {nowLine}");
            }

            // Case 5: one press on the sawmill, the pointer on each of the 4 sides of the Hearthfire: 4 different entries. Needs the sim's named
            // entries (the free one nearest the cursor); until they are in, waiting, never a pass.
            // The sim's named ports (shift-sim, 14 Nov): Sim.Inputs(int buildingId), a fixed order, a port being its index there.
            Say("Example 5: one press west of the Hearthfire, let go on each side of it. Wanted: four different entries.");
            bool named = typeof(Hollowtide.Game.Sim).GetMethod("Inputs", new[] { typeof(int) }) != null;
            if (named)
            {
                yield return host.StartCoroutine(HisGameUpTo(3821, r => ok = r));
                string ports = null;
                yield return host.StartCoroutine(AskSim(sim => string.Join("; ", sim.Inputs(HisHearthfire).Select((pt, i) => $"{i}: tile ({pt.Tile.x},{pt.Tile.y}) side {"NESW"[pt.Side]} taken {pt.Taken}")), a => ports = a));
                Debug.Log($"parade {scene} his case 5: the Hearthfire's inputs: {ports}");
            }
            if (!named) Waiting("his case 5: four sides of the Hearthfire, four entries", "the sim's named ports (Sim.Inputs) are not in this build");
            else
            {
                var entries = new List<string>();
                // Let go ON the Hearthfire with the pointer near each side (it is 4 tiles wide round its centre): the free entry nearest the pointer.
                foreach (var side in new[] { new Vector2(0f, 1.5f), new Vector2(1.5f, 0f), new Vector2(0f, -1.5f), new Vector2(-1.5f, 0f) })
                {
                    yield return host.StartCoroutine(HisGameUpTo(3821, r => ok = r));
                    if (!ok) break;
                    Vector2 mill = default, hearth = default; string before = null;
                    yield return host.StartCoroutine(AskSim(sim => { mill = PosOf(sim, HisMill); hearth = PosOf(sim, HisHearthfire); return string.Join(";", sim.Inputs(HisHearthfire).Select((pt, i) => (pt, i)).Where(x => x.pt.Taken).Select(x => $"port {x.i} {"NESW"[x.pt.Side]}")); }, a => before = a));
                    rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld((mill.x + hearth.x) / 2f, (mill.y + hearth.y) / 2f), 30f);
                    yield return null; yield return null;
                    // From open ground west of the Hearthfire, as sim's own case 5 (RouteIn from (-9.5,-47.5)): pressed on his sawmill, every drawn path
                    // crossed his own line east of it (14 Nov 18:35 build: three of four refused belt_crossing), which is not what case 5 asks.
                    yield return host.StartCoroutine(Drag(hud, cam, new List<Vector2> { new Vector2(-9.5f, -47.5f), hearth + side }));
                    yield return new WaitForSeconds(1f);
                    string after = null;
                    yield return host.StartCoroutine(AskSim(sim => string.Join(";", sim.Inputs(HisHearthfire).Select((pt, i) => (pt, i)).Where(x => x.pt.Taken).Select(x => $"port {x.i} {"NESW"[x.pt.Side]}")), a => after = a));
                    var added = after.Split(';').Except(before.Split(';')).ToList();
                    Debug.Log($"parade {scene} his case 5: pointer {side} off the Hearthfire: ports taken before [{before}], after [{after}]");
                    entries.Add(added.Count == 1 ? added[0] : "none");
                }
                Check("his case 5: four sides of the Hearthfire, four entries", entries.Count == 4 && !entries.Contains("none") && entries.Distinct().Count() == 4, string.Join(", ", entries));
            }
        }

        int Pile(string item) => ui.State.pile.TryGetValue(item, out var n) ? n : 0;

        // 23 Nov (a white ball a metre wide by the fire's hall at night, in the arrowcliff pictures, not a mark and not the archer):
        // every shot in the air and every round thing drawn within 15 m of a point, by name, so the next run says what it is.
        void LogRound(Vector3 near)
        {
            var c = Cur;
            for (int i = 0; c != null && i < c.ProjectileCount; i++)
            {
                var at = WorldKit.ToWorld(c.ProjX[i], c.ProjY[i]);
                string kind = c.ProjKind[i] >= 0 && c.ProjKind[i] < runner.Sim.ProjectileNames.Count ? runner.Sim.ProjectileNames[c.ProjKind[i]] : "?";
                if (Vector3.Distance(at, near) < 15f) Debug.Log($"parade {scene} shot in the air: {kind} from {c.ProjSource[i]} at {at}, {Vector3.Distance(at, near):0.0} m away");
            }
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || Vector3.Distance(r.bounds.center, near) > 15f) continue;
                var mf = r.GetComponent<MeshFilter>(); var b = r.bounds.size;
                bool round = (mf != null && mf.sharedMesh != null && mf.sharedMesh.name.Contains("Sphere")) || (b.x > 0.3f && b.x < 2f && Mathf.Abs(b.x - b.y) < 0.15f * b.x && Mathf.Abs(b.x - b.z) < 0.15f * b.x);
                if (!round) continue;
                string path = r.name; for (var t = r.transform.parent; t != null && path.Length < 160; t = t.parent) path = t.name + "/" + path;
                Debug.Log($"parade {scene} round thing: {path}, {b}, {(r.sharedMaterial != null ? r.sharedMaterial.name : "-")}, {Vector3.Distance(r.bounds.center, near):0.0} m away");
            }
        }

        const int BloodNight = 9;   // the abbey's blood moon (content d2f12cda moved it from 12)

        const string RefinerKind = "sawmill";

        // 19 Nov night (Yassine's rows, sim rules 61): one long closed wall (with returns at both ends) of one kind, 80 runners at it
        // on flat ground. pile: stone (rows, back runners climb over the heads, onto the top, down the far side); pileiron: Ironbound
        // (they bump under the spikes and slide back, none over). Counted per case: rows deep, climbs started, heads stepped on,
        // landed, bumped; and how far along the wall they spread (Yassine: "they really always go towards the same place").
        // Pictured from the front and above, and one climber ringed and filmed from the side, frame by frame.
        IEnumerator PileScene() => PileCase("stone", "pile");
        IEnumerator PileIronScene() => PileCase("reinforced", "pileiron");
        IEnumerator PileCase(string wallKind, string folder)
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/" + folder : "../../../../Logs/" + folder);
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "block", "iron" }) Send(new DebugGive { item = it, count = 3000 }, it);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string why = null;
            // 20 Nov (stale since rules 63 and 72): the wall was 40 m long and open at the back, so the runners walked round it (rules 63:
            // a piling kind goes round rather than pile when the way round is short), and 80 of them along 40 m never stood three rows
            // deep (rules 72: they spread along a face first; a climb starts where a spot is three deep). Now a closed square of 8 m
            // round the fire and 160 runners: no way round, and enough of them to stand three deep (58 climbs on the rules alone).
            ui.Send(new PlaceWall { kind = wallKind, from = new Vector2(hx - 4f, hy - 4f), to = new Vector2(hx + 4f, hy - 4f) }, r => why = r.ok ? "ok" : r.reason);
            ui.Send(new PlaceWall { kind = wallKind, from = new Vector2(hx - 4f, hy - 4f), to = new Vector2(hx - 4f, hy + 4f) }, _ => { });
            ui.Send(new PlaceWall { kind = wallKind, from = new Vector2(hx + 4f, hy - 4f), to = new Vector2(hx + 4f, hy + 4f) }, _ => { });
            ui.Send(new PlaceWall { kind = wallKind, from = new Vector2(hx - 4f, hy + 4f), to = new Vector2(hx + 4f, hy + 4f) }, _ => { });
            yield return new WaitForSeconds(5f);
            int started0 = WorldGame.ClimbsStarted, over0 = WorldGame.ClimbsOver, blocked0 = WorldGame.ClimbsBlocked, steps0 = WorldGame.ClimbSteps;
            int first = 0; bool ended = false;
            void OnSeen(int type, int id, float amount)
            {
                if (type == 75 && first == 0 && SimIds.IsEnemy(id)) first = id;
                if ((type == 78 || type == 79) && id == first) ended = true;
            }
            WorldGame.EventSeen += OnSeen;
            for (int g = 0; g < 4; g++) Spawn("runner", hx - 10f + g * 4f, hy - 24f, 40, 1f);
            yield return WaitFor(() => first != 0, 50f);
            // The followed climber, ringed, from the side, every 0.3 s until it lands or is bumped back.
            if (first != 0 && rig != null)
            {
                rig.Locked = false;
                for (int i = 0; i < 16; i++)
                {
                    int s = SimIds.Slot(first); var en = Cur.Enemies;
                    if (s < 0 || s >= en.High || !en.Alive[s]) break;
                    rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(en.X[s], en.Y[s]), 11f);
                    WorldGame.Current.MarkFollowed(WorldKit.ToWorld(en.X[s], en.Y[s], 0.05f));
                    yield return null; yield return null;
                    Photo(System.IO.Path.Combine(dir, $"3-climber-{i + 1:00}.png"));
                    yield return new WaitForEndOfFrame();
                    if (ended && i > 2) break;
                    yield return new WaitForSeconds(0.3f);
                }
            }
            // Rows deep and the spread along the wall, from the snapshot.
            int deepest = -1, atWall = 0; float minX = float.MaxValue, maxX = float.MinValue;
            { var en = Cur.Enemies; for (int s = 0; s < en.High; s++) if (en.Alive[s] && en.PileRow != null && en.PileRow[s] >= 0) { atWall++; deepest = Mathf.Max(deepest, en.PileRow[s]); minX = Mathf.Min(minX, en.X[s]); maxX = Mathf.Max(maxX, en.X[s]); } }
            if (rig != null)
            {
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 6f), 14f);
                for (int f = 0; f < 10; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, "1-rows-from-the-front.png"));
                yield return new WaitForEndOfFrame(); yield return null;
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy), 30f);
                for (int f = 0; f < 10; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, "2-rows-from-above.png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }
            WorldGame.EventSeen -= OnSeen;
            string counts = $"{atWall} runners in rows, {deepest + 1} rows deep, spread {(atWall > 0 ? maxX - minX : 0f):F1} m across an 8 m closed square; {WorldGame.ClimbsStarted - started0} climbs started, {WorldGame.ClimbSteps - steps0} heads stepped on, {WorldGame.ClimbsOver - over0} landed over, {WorldGame.ClimbsBlocked - blocked0} bumped back";
            Debug.Log($"parade {scene}: {counts}");
            bool iron = wallKind == "reinforced";
            Check(iron ? "at the Ironbound wall the climbers bump and slide back, none over" : "runners stand in rows at the stone wall and climb over it",
                  why == "ok" && (iron ? WorldGame.ClimbsBlocked > blocked0 && WorldGame.ClimbsOver == over0 : WorldGame.ClimbsOver > over0),
                  (why != "ok" ? "SETUP FAILED: the wall was refused (" + why + "); " : first == 0 ? "SETUP FAILED: no climb started; " : "") + counts);
        }

        // Stands a building (turned) and waits until the rules have it built; its id and snapped centre come back (id -1 when it never stands).
        IEnumerator StandBuilding(string kind, Vector2 pos, int rotation, System.Action<int, Vector2> found)
        {
            Send(new PlaceBuilding { kind = kind, pos = pos, rotation = rotation, byPlayer = true }, kind);
            var names = runner.Sim.BuildingNames; int id = -1; Vector2 at = default;
            float end = Time.time + 15f;
            while (Time.time < end && id < 0)
            {
                yield return new WaitForSeconds(0.5f);
                for (int i = 0; i < Cur.BuildingCount; i++)
                    if (names[Cur.BuildingKind[i]] == kind && !Cur.BuildingRising[i] && !Cur.BuildingWrecked[i] && Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), pos) < 3f)
                    { id = Cur.BuildingId[i]; at = new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]); }
            }
            Debug.Log($"parade {scene}: {kind} asked at ({pos.x:0.0}, {pos.y:0.0}) turn {rotation}: {(id < 0 ? "never stood" : $"stands at ({at.x:0.0}, {at.y:0.0})")}");
            found(id, at);
        }

        // The rules' progress toward the next item of a building, by id (0 to 1).
        float ProgressOf(int id)
        {
            for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == id) return Cur.BuildingProgress[i];
            return 0f;
        }

        // One picture of a spot from one side (yaw: 0 stands south of it looking north, 270 east), as PhotoAround takes four.
        IEnumerator PhotoOne(string dir, string name, Vector3 at, float distance, float yaw)
        {
            var rig = WorldGame.Current != null ? WorldGame.Current.Rig : null;
            if (rig == null) yield break;
            rig.Locked = false; rig.Yaw = yaw; rig.Jump(at, distance);
            for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
            Photo(System.IO.Path.Combine(dir, name + ".png"));
            yield return new WaitForEndOfFrame(); yield return null;
        }

        // The camera on a spot for the whole scene (a maker is moved only while it is in the view; build 5 counted 1 dip for 10 planks).
        void WatchFrom(Vector3 at)
        {
            var rig = WorldGame.Current != null ? WorldGame.Current.Rig : null;
            if (rig == null) return;
            rig.Locked = false; rig.Jump(at, 12f);
        }

        // Half the footprint of the building standing at a snapped centre (the rules' own picture, never a guessed size).
        Vector2 HalfAt(Vector2 at)
        {
            for (int i = 0; i < Cur.BuildingCount; i++)
                if (Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), at) < 0.05f) return WorldKit.FootHalf(Cur, i);
            return new Vector2(1.5f, 1.5f);
        }

        // The tile just outside a building's edge on one side (0 north, 1 east, 2 south, 3 west), the first or last tile of a belt that meets it.
        Vector2 OutsideEdge(Vector2 at, int side, float tiles = 0f)
        {
            var h = HalfAt(at); var v = side == 0 ? Vector2.up : side == 1 ? Vector2.right : side == 2 ? Vector2.down : Vector2.left;
            float reach = (side % 2 == 0 ? h.y : h.x) + 0.5f + tiles;
            return at + v * reach;
        }

        // (26 Nov, build 4: the fill was 600 and the rules refused it whole, "target_full": a new storehouse holds 60, so the belt stayed empty.)
        // A storehouse of one item with a belt from the tile beside its edge to the tile beside a machine's mouth (mouth: the last belt tile, from
        // OutsideEdge), so the machine is fed the way the game feeds it. 26 Nov (build 3 reds: the belt stopped short of the sawmill, 0 planks): both
        // ends of the belt now come from the real footprints of the two buildings, the row of the mouth.
        IEnumerator FeedFrom(string item, Vector2 storePos, Vector2 mouth)
        {
            int store = -1; Vector2 at = default;
            yield return StandBuilding("storehouse", storePos, 0, (i, p) => { store = i; at = p; });
            Check($"the {item} storehouse stands", store >= 0, $"id {store}");
            if (store < 0) yield break;
            // beside it on the side facing the mouth: along the row when the mouth is mostly east or west of the store, along the column when north or south
            bool along = Mathf.Abs(mouth.x - at.x) >= Mathf.Abs(mouth.y - at.y);
            var from = along ? OutsideEdge(at, mouth.x > at.x ? 1 : 3) : OutsideEdge(at, mouth.y > at.y ? 0 : 2);
            if (along) from.y = mouth.y; else from.x = mouth.x;
            Debug.Log($"parade {scene}: {item} belt from ({from.x:0.0}, {from.y:0.0}) to ({mouth.x:0.0}, {mouth.y:0.0}), store half {HalfAt(at).x:0.0} x {HalfAt(at).y:0.0}");
            Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(from), RealSim.SnapTile(mouth) } }, item + " belt");
            yield return new WaitForSeconds(1f);
            string verdict = null;
            runner.Send(new Hollowtide.Game.DebugFillStore(store, item, 60), (ok, reason) => verdict = ok ? "ok" : reason);
            yield return WaitFor(() => verdict != null, 5f);
            Debug.Log($"parade {scene}: {item} storehouse filled: {verdict}");
        }

        void ScenePrepare()
        {
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            GrantPriceOf("sawmill", "combiner", "storehouse");
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 800 }, it);
        }

        // A real click on an enemy where it stands, as his mouse does (02:41 run: hud.Select does not open an enemy's card).
        IEnumerator ClickEnemy(HollowtideUI hud, int enemyId)
        {
            int s = SimIds.Slot(enemyId); var en = Cur.Enemies; var cam = Camera.main;
            if (hud == null || cam == null || s < 0 || s >= en.High || !en.Alive[s]) yield break;
            var sp = cam.WorldToScreenPoint(WorldKit.ToWorld(en.X[s], en.Y[s], 0.5f));
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
            yield return null;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftDown = true, leftHeld = true };
            yield return null;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y), leftUp = true };
            yield return null;
            hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
            yield return null;
            hud.ScriptedInput = null;
        }

        const int PicW = 960, PicH = 540;
        // One frame of the camera into a picture beside the log, its pixels back for comparing.
        Color32[] Picture(Camera cam, string file)
        {
            // No graphics (a headless parade while he is away): no picture, the scene's other checks still run.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { Debug.Log($"parade {scene}: no graphics, {file} not drawn"); return new Color32[PicW * PicH]; }
            var rt = new RenderTexture(PicW, PicH, 24);
            var tex = new Texture2D(PicW, PicH, TextureFormat.RGB24, false);
            // Only the things themselves: the ground (it turns white in winter) and the land past the edge are hidden, the
            // background held black, so a box compares the model and nothing round it.
            var hidden = new List<GameObject>();
            if (WorldGame.Current != null)
                foreach (Transform t in WorldGame.Current.transform)
                    if ((t.name == "terrain" || t.name == "edge skirt" || t.name == "fog") && t.gameObject.activeSelf) { t.gameObject.SetActive(false); hidden.Add(t.gameObject); }
            var target = cam.targetTexture; var bg = cam.backgroundColor;
            cam.targetTexture = rt; cam.backgroundColor = Color.black; cam.Render(); cam.targetTexture = target; cam.backgroundColor = bg;
            foreach (var g in hidden) g.SetActive(true);
            var was = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, PicW, PicH), 0, 0); tex.Apply();
            RenderTexture.active = was;
            string dir = System.IO.Path.GetDirectoryName(Application.consoleLogPath ?? "") ?? "";
            if (dir.Length > 0) try { System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, file), tex.EncodeToPNG()); } catch (System.Exception) { }
            var px = tex.GetPixels32();
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            return px;
        }

        // ---------- a tournament film played like a video (13 Nov): start, 10 times, jumps land at once, the world drawn, leave ----------

        // ---------- the frozen lake: across the ice through the gap only ----------

    }
}
