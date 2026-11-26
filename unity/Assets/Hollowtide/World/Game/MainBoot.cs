using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The one object the Main scene starts from. It starts the real sim through the runner (ring 0
    // for now), finds shift-ui's HollowtideUI prefab and binds it, and refreshes the UI every frame.
    // Switches for hidden runs and look checks live in LookChecks.
    [DefaultExecutionOrder(-100)]
    public sealed class MainBoot : MonoBehaviour
    {
        public bool Threaded = true;
        public ulong Seed = 1;
        public int MaxRing = 0;

        SimRunner runner;
        UiGameBridge ui;
        LookChecks looks;
        PlaytestLog log;
        AdminScript admin;

        void Start()
        {
            RenderSwitches.Apply();   // -switch ssao=0, msaa=1, renderscale=0.75, opaque=0, depth=0 (measuring, 14 Nov)
            runner = gameObject.AddComponent<SimRunner>();
            runner.Threaded = Threaded;
            runner.Seed = Seed;
            var cmd = System.Environment.GetCommandLineArgs();
            var (playtest, map, space, swarm, replay) = ReadLaunch(cmd);
            bool useBot = playtest == "bot";
            if (RanACheck(cmd)) return;
            // A plain launch is the normal game; -tutorial starts First Night, for scripts.
            UiGameBridge.TutorialRun = Array.IndexOf(cmd, "-tutorial") >= 0 || (replay != null && replay.Tutorial);
            if (replay != null && replay.Tutorial && replay.GuidedId != null) UiGameBridge.GuidedRunId = replay.GuidedId;   // a guided run's replay plays that guided game
            if (UiGameBridge.TutorialRun && map == null) runner.MapName = GameMaps.Tutorial;   // First Night stays on its own map
            var allContent = ContentSource.LoadAll();
            // A plain launch opens on the start menu (design, 11 Nov): nothing resumes by itself, since replaying a
            // long save took three minutes before the first frame. Behind the menu a paused stand-in run on the
            // play map, which never writes the save (SaveSlot.Held); Continue or a new game replaces it.
            // 16 Nov (design, make play-abbey): a -map launch of a playable map saves like a plain launch, so his abbey has a Continue.
            // It skips the menu (design: fewest clicks into the abbey): the save of that map is continued when there is one, behind the
            // menu's load panel; with none, a new game on it starts and saves. Which maps save is one rule, GameMaps.Playable (test beds and
            // Range never save); test runs never save (TestRun.Muted).
            SaveSlot.Init(replay == null && (map == null || GameMaps.Playable(runner.MapName)));
            UiGameBridge.Saved = UiGameBridge.TutorialRun ? null : SaveSlot.Load(allContent);
            bool mapLaunch = map != null && replay == null && SaveSlot.Enabled;
            bool resumeMap = mapLaunch && UiGameBridge.Saved != null && GameMaps.Id(UiGameBridge.Saved.MapName) == GameMaps.Id(runner.MapName);
            bool menuFirst = SaveSlot.Enabled && !UiGameBridge.TutorialRun && (!mapLaunch || resumeMap);
            if (mapLaunch) Debug.Log(resumeMap ? $"save: {runner.MapName} launch, continuing its save"
                : UiGameBridge.Saved != null ? $"save: {runner.MapName} launch, a new game: its first save replaces the saved game on {UiGameBridge.Saved.MapName} (one slot)"
                : $"save: {runner.MapName} launch, no save of it: a new game");
            UiGameBridge.MenuUp = menuFirst;
            SaveSlot.Held = menuFirst;
            if (menuFirst && map == null) runner.MapName = GameMaps.MenuStandIn;   // 19 Nov: no mountain hold (2885 rocks) behind the menu
            MaxRing = replay != null ? replay.Ring : UiGameBridge.MapRing(runner.MapName, MaxRing);
            // -ring 2: a test run (muted, never the player's game) may open later rings, for units in a look check.
            int ringAt = Array.IndexOf(cmd, "-ring");
            if (TestRun.Muted && replay == null && ringAt >= 0 && ringAt + 1 < cmd.Length && int.TryParse(cmd[ringAt + 1], out var testRing)) MaxRing = testRing;
            runner.MaxRing = MaxRing;
            if (replay != null)
            {
                gameObject.AddComponent<ReplayBanner>().File = replay;
                if (replay.HasBox) { WorldGame.LookAt = replay.Centre; WorldGame.LookDistance = replay.Distance; }
            }
            ISimSource Make() => FilmSource.NextFilm != null ? new FilmSource() : new RealSim { MaxRing = MaxRing, UseBot = useBot, Replay = replay };   // a film plays from FilmSource (13 Nov)
            BeginRun(Make, menuFirst, useBot);
            if (playtest != null) { log = new PlaytestLog(runner); WorldGame.Follow = true; CameraRig.ExternalControl = true; }
            ui = new UiGameBridge(runner);
            if (resumeMap) ui.ContinueSave(null);   // the menu's load panel shows the progress, then the game runs
            UiGameBridge.StoreHalfOf = (id, g) => WorldGame.Current == null ? UiStoreHalf.None : WorldGame.Current.StoreHalfAt(id, WorldKit.ToWorld(g.x, g.y)) switch { WorldGame.StoreHalf.In => UiStoreHalf.In, WorldGame.StoreHalf.Out => UiStoreHalf.Out, _ => UiStoreHalf.None };
            UiGameBridge.GroundAt = Ground.At;   // box selection boxes things on hills where they are drawn
            // Frames a second: vsync and 60 while playing, 15 when the window is behind or the game paused.
            gameObject.AddComponent<FrameCap>();
            FrameCap.Menu = () => UiGameBridge.MenuUp;
            FrameCap.Calm = () => { var c = SimRunner.Instance != null ? SimRunner.Instance.Cur : null; if (c == null) return false; for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i]) return false; return true; };   // no monster alive
            FrameCap.Paused = () => runner.Speed == 0;   // the runner's pace: the snapshot's speed cannot change while paused
            var hud = FindAnyObjectByType<HollowtideUI>();
            if (hud != null)
            {
                WireGroundAndGhost(hud);
                WireCameraAndLooks(hud, allContent);
            }
            else Debug.Log("MainBoot: no HollowtideUI prefab in the scene, running without the UI");
            // After the UI bridge exists: the admin playtest sends its commands through it.
            if (playtest == "admin") admin = new AdminScript(ui);
            if (swarm >= 0 && swarm + 1 < cmd.Length)
            {
                var shots = gameObject.AddComponent<SwarmShot>();
                shots.Runner = runner; shots.Ui = ui; shots.Folder = cmd[swarm + 1]; shots.Space = space;
                if (swarm + 2 < cmd.Length && int.TryParse(cmd[swarm + 2], out var tick)) shots.Tick = tick;
            }
            looks = new LookChecks(runner, ui, this);
            looks.Read();
            // -parade <scene>: the headless check plays its scene and quits with its verdict (12 Nov, make parade).
            var paradeScene = Parade.SceneArg();
            if (paradeScene != null) new Parade(runner, ui, this, paradeScene);
            // &play=<record id> on the page address, -play on the Mac (24 Nov, shift-audit's phone check): that record opened as a player
            // would from Replays, playing at normal speed, no proof scene driving it.
            int playAt = Array.IndexOf(TestRun.Args, "-play");
            if (paradeScene == null && playAt >= 0 && playAt + 1 < TestRun.Args.Length) StartCoroutine(PlayRecord(TestRun.Args[playAt + 1]));
            gameObject.AddComponent<PerfLog>();   // frame, sim step and memory into Player.log (14 Nov: his slow day 7, measured next time)
            UiGameBridge.StartWatch = () => new Parade(runner, ui, this, "watchbuilds", quitAtEnd: false);   // the test menu's "Test: his builds"
            Hollowtide.UI.StartMenu.StartWatch = UiGameBridge.StartWatch;   // ui's start menu shows the entry while this is set (ui ff6ec17)
        }

        // How this launch was asked for, from the page address and the command line: a playtest, which map, the crowd spacing, a swarm shot, a replay file.
        (string playtest, string map, string space, int swarm, ReplayFile replay) ReadLaunch(string[] cmd)
        {
            // playtest=bot: shift-sim's bot plays; playtest=admin: a short admin sequence. Both log
            // "playtest:" lines (read by game/tools/playtest.py) and the camera follows the action.
            string playtest = null;
            foreach (var (k, v) in LookChecks.Address()) if (k == "playtest") playtest = v;
            for (int i = 0; i + 1 < cmd.Length; i++) if (cmd[i] == "-playtest") playtest = cmd[i + 1];
            // Which world: map=equilibrium in the page address, or -map maps/equilibrium.json on the
            // command line. The map sets its own ring (its "maxRing"), read from the map file.
            string map = null;
            foreach (var (k, v) in LookChecks.Address()) if (k == "map") map = v;
            for (int i = 0; i + 1 < cmd.Length; i++) if (cmd[i] == "-map") map = cmd[i + 1];
            // -swarmshots <folder> [tick]: the same swarm for each spacing, see SwarmShot. The clock waits for it.
            string space = "1.0";
            foreach (var (k, v) in LookChecks.Address())
                if (k == "space" && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var scale)) { RealSim.CrowdSpacing = scale; space = v; }
            int swarm = Array.IndexOf(cmd, "-swarmshots");
            if (swarm >= 0) { map = GameMaps.Play; runner.SetSpeed(0); }
            // -replay <file>: a test or a run log played on screen, on its own map, seed and ring.
            ReplayFile replay = null;
            for (int i = 0; i + 1 < cmd.Length; i++)
                if (cmd[i] == "-replay")
                {
                    try
                    {
                        replay = ReplayFile.Load(cmd[i + 1]);
                        foreach (var p in replay.Problems) Debug.Log("replay: " + p);
                        map = replay.Map;
                        runner.Seed = replay.Seed;
                        RunLog.Enabled = false;   // a replay is not a new run to keep
                    }
                    catch (Exception e) { Debug.LogError("replay could not load: " + e.Message); replay = null; }
                }
            if (map != null)
            {
                map = map.Replace("\\", "/");
                if (map.StartsWith("content/")) map = map.Substring(8);
                if (map.EndsWith(".json")) map = map.Substring(0, map.Length - 5);
                if (!map.StartsWith("maps/")) map = "maps/" + map;
                runner.MapName = map;
            }
            return (playtest, map, space, swarm, replay);
        }

        // The check modes that run one check with no window and quit (save, resume, slot copy, state, a bot run): true when one ran.
        bool RanACheck(string[] cmd)
        {
            // -botrun <personality> -seed <n> -map <map> [-out <id>] [-why "<line>"] (13 Nov): one bot game for the replay viewer,
            // played and written with no window, then the app quits (Bridge/Replays.cs). Never the player's save.
            // -savecheck (13 Nov): the game state written and read back in this very app (Bridge/Replays.cs SaveCheck), then quit.
            if (Array.IndexOf(cmd, "-savecheck") >= 0)
            {
                SaveSlot.Init(false);
                try { SaveCheck.Run(); }
                catch (Exception e) { Debug.Log("savecheck: FAIL " + e); }
                Application.Quit();
                return true;
            }
            // -resumecheck (14 Nov): a save written, offered, continued and drawn, and a save of another sim deleted, on a file of its own.
            if (Array.IndexOf(cmd, "-resumecheck") >= 0)
            {
                try { ResumeCheck.Run(); }
                catch (Exception e) { Debug.Log("resumecheck: FAIL " + e); }
                Application.Quit();
                return true;
            }
            // -slotcheck <copy of save-2.txt> (15 Nov): his slot's copy read and continued as the launch and the menu do (Bridge/Replays.cs).
            int slotcheck = Array.IndexOf(cmd, "-slotcheck");
            if (slotcheck >= 0 && slotcheck + 1 < cmd.Length)
            {
                try { ResumeCheck.RunSlotCopy(cmd[slotcheck + 1]); }
                catch (Exception e) { Debug.Log("resumecheck: FAIL " + e); }
                Application.Quit();
                return true;
            }
            int statecheck = Array.IndexOf(cmd, "-statecheck");
            if (statecheck >= 0 && statecheck + 1 < cmd.Length)
            {
                SaveSlot.Init(false);
                try { StateCheck.Run(cmd[statecheck + 1], runner.MapName); }
                catch (Exception e) { Debug.LogError("statecheck failed: " + e); }
                Application.Quit();
                return true;
            }
            int botrun = Array.IndexOf(cmd, "-botrun");
            if (botrun >= 0 && botrun + 1 < cmd.Length)
            {
                SaveSlot.Init(false);
                RunLog.Enabled = false;
                ulong botSeed = 1; string outId = null, why = null; int stopAt = 0;
                for (int i = 0; i + 1 < cmd.Length; i++)
                {
                    if (cmd[i] == "-seed") ulong.TryParse(cmd[i + 1], out botSeed);
                    if (cmd[i] == "-out") outId = cmd[i + 1];
                    if (cmd[i] == "-why") why = cmd[i + 1];
                    if (cmd[i] == "-stopat") int.TryParse(cmd[i + 1], out stopAt);
                }
                string botMap = runner.MapName;
                try { BotRecord.Run(cmd[botrun + 1], botSeed, botMap, outId, why, 3, stopAt); }   // ring 3: the tournament's SimOptions default, so the game matches its hash
                catch (Exception e) { Debug.LogError("botrun failed: " + e); }
                Application.Quit();
                return true;
            }
            return false;
        }

        // The run starts; a map that fails to load leaves the menu up over the empty stand-in, saying why.
        void BeginRun(System.Func<ISimSource> Make, bool menuFirst, bool useBot)
        {
            try { runner.Begin(Make); if (menuFirst) runner.SetSpeed(0); }
            catch (Exception e)
            {
                // A map that fails to load never stops the game, and never quietly becomes another map (19 Nov, design: the abbey failed
                // and runs went on in maps/first): the menu stays up over the empty stand-in, saying why, nothing started.
                UiGameBridge.LastMapError = $"{runner.MapName.Replace("maps/", "")} could not load: {e.Message.Split('\n')[0]}";
                UiGameBridge.MapCannotLoad = "This map cannot be loaded: " + UiGameBridge.LastMapError;
                Debug.LogError("map load failed, the menu stays up: " + UiGameBridge.LastMapError + "\n" + e);   // the whole exception with its stack (14 Nov: his valley resume said only "Object reference not set")
                runner.MapName = GameMaps.MenuStandIn;
                UiGameBridge.MenuUp = true; SaveSlot.Held = true;
                MaxRing = UiGameBridge.MapRing(runner.MapName, 0);
                runner.MaxRing = MaxRing;
                runner.Begin(() => FilmSource.NextFilm != null ? new FilmSource() : new RealSim { MaxRing = MaxRing, UseBot = useBot });
            }
        }

        // What the screens ask the world: is a spot seen, the ground under the pointer, heights for ghosts, snapping, a building's drawn size.
        void WireGroundAndGhost(HollowtideUI hud)
        {
            // One test for "is this spot seen", shared by the world renderers and every UI sign.
            hud.IsSeen = p => runner.Cur.Visible(p.x, p.y);
            CameraRig.EditKeyTaken = () => hud != null && hud.EditKeyTaken;
            // The faint build grid: the ground under the pointer while a tool is in hand.
            WorldGame.GridAt = () =>
            {
                var cam = Camera.main;
                if (cam == null || !hud.Placement.Active) return null;
                var mouse = hud.ScriptedInput.HasValue ? hud.ScriptedInput.Value.mouse : (Vector2)Input.mousePosition;
                return WorldKit.PickGround(cam.ScreenPointToRay(mouse));   // plateaus included (11 Nov)
            };
            hud.PickGround = WorldKit.PickGround;   // clicks, ghosts and placements on the plateaus land where pointed (11 Nov)
            Ghost.SteepestGrade = Hollowtide.Bridge.MapView.SteepestGrade;   // one number, the rules' (FTT-178)
            Ghost.HeightAt = p => Ground.At(p.x, p.y);   // what ui draws on the ground stands on the plateaus too (a grid read)
            Ghost.FootAt = (p, half) => Ground.Footprint(p.x, p.y, half);
            SoundPlayer.JunkKind = k => (runner?.Sim as RealSim)?.ThrowsJunk(k) ?? false;
            BossLook.KindRadius = k => (runner?.Sim as RealSim)?.EnemyRadius(k) ?? 0f;
            LookTable.ContentSize = name => { var sim = runner?.Sim as RealSim; if (sim == null) return 0f; int k = -1; var names = sim.EnemyNames; for (int i = 0; i < names.Count; i++) if (names[i] == name) k = i; return k >= 0 ? sim.EnemyRadius(k) : 0f; };   // "like" rows' drawn size (23 Nov)
            UiGameBridge.Pose = () => { var r = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null; return r == null ? null : $"focus x {r.Focus.x:0.0} z {r.Focus.z:0.0}, yaw {r.Yaw:0}, distance {r.Distance:0.0}"; };
            UiGameBridge.LookAt = p => { var r = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null; if (r != null) r.Jump(WorldKit.ToWorld(p.x, p.y), r.Distance); };
            Ghost.GroundTile = (p, yaw, size, lift) => WorldKit.GhostTile(Ground.At, p, yaw, size, lift);   // 20 Nov: a unit cube of this size on the slope, measured at its own ends   // 19 Nov (ui a469e44e): the ghost's belt pieces on the slope, as built   // 19 Nov: a placing ghost stands where its building will (ui 3be73a70)
            hud.SnapPoint = RealSim.SnapTile;
            hud.SnapBuilding = RealSim.SnapBuilding;
            HeroLook.RingOn = () => hud.HeroRingOn;
            HeroLook.AuraWanted = () => hud.HeroAuraWanted;   // FTT-296: the aura ring only while the hero is picked
            // 17 Nov (Yassine: "why doesn't it automatically use the size of the building?"): each building's drawn footprint,
            // measured from its model, for ui's selection square and its click (ui 432c752); 0 when the world has none.
            hud.DrawnSize = id =>
            {
                var b = WorldGame.Current != null ? WorldGame.Current.Buildings : null;
                if (b == null) return (0f, Vector2.zero);
                float size = b.Footprint(id, out var mid);
                return (size, new Vector2(mid.x, mid.z));
            };
        }

        // The camera and the screens: panning, sounds, the world's own looks for ghosts, build mode, find hero, the minimap, what is selected; then the screens are bound.
        void WireCameraAndLooks(HollowtideUI hud, System.Collections.Generic.Dictionary<string, string> allContent)
        {
            this.hud = hud;
            // One finger pans unless the UI owns that finger (dragging the ghost, drawing a belt).
            CameraRig.OneFingerPanAllowed = () => hud.IsTouch && !hud.UsingPointer;
            hud.CameraPanning = () => CameraRig.Panning;
            hud.OnSound = (name, at) => WorldGame.Sounds?.PlayUi(name, at);
            WorldGame.Shrugged = hud.HitShrugged;   // immune and resisted hits (14 Nov)
            // The ghost of a building placed reinforced: the world's own look, in stone.
            hud.MakeBuildingLook = (kind, stone, parent) => { var wg = FindAnyObjectByType<WorldGame>(); return wg != null ? wg.MakeLook(kind, stone, parent) : null; };
            // The wall ghost and the wall upgrade preview: the world's own pieces for that wall or gate kind.
            hud.MakeWallLook = (kind, a, b, parent) => { var wg = FindAnyObjectByType<WorldGame>(); return wg != null ? wg.MakeWallLook(kind, a, b, parent) : null; };
            hud.RefitWallLook = (look, kind, a, b) => { var wg = FindAnyObjectByType<WorldGame>(); return wg != null && wg.RefitWallLook(look, kind, a, b); };   // ui's pooled wall ghost (14 Nov)
            // Build mode: the camera lets go of the hero; the Find hero button locks it again.
            CameraRig.InBuildMode = () => hud.BuildMode;
            // The belt tool in hand: every building on screen shows its ins and outs.
            WorldGame.AllSockets = () => hud.Placement.Active && hud.Placement.Row != null && hud.Placement.Row.mode == PlaceMode.Belt;
            hud.OnFindHero = () => { var r = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null; r?.FindHero(); };   // jump to him and follow (14 Nov)
            // A tap on the minimap: the camera goes there and lets go of the hero.
            hud.OnMinimapGo = p => { var r = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null; if (r == null) return; r.Locked = false; r.Focus = WorldKit.ToWorld(p.x, p.y); };
            WorldGame.SelectedAt = hud.SelectedAt;
            WorldGame.SelectedBeltIds = hud.SelectedBeltIds;   // FTT-221: the selected belt's run is drawn lit
            WorldGame.EnemySelected = () => hud.EnemyCardId;   // 19 Nov night (ui): the enemy whose card is open, 0 none
            WorldGame.StoreHalfHover = () => hud.HoverHalf;   // FTT-170: the half under the pointer is lit
            WorldGame.EnemyHovered = () => hud.EnemyHoverId;   // ui 358a2d55: the enemy under the mouse, 0 none (its reach ring)   // 18 Nov (ui f6ae0ebb): the see-through base knows what is selected
            ui.Catalog = UiGameBridge.MakeCatalog(allContent, MaxRing);
            hud.Bind(ui, ui.Catalog);
            CameraRig.NoEdgePan = hud.IsTouch;   // known only after Bind
        }

        HollowtideUI hud;
        Vector2 lastSteer;
        float steerSent;

        // The phone stick (shift-ui draws it): walk the hero in its direction, turned by the camera's
        // yaw so "up" on the stick is "away from the camera". Sent when it changes, at most 10 a second,
        // and once as zero when the thumb lets go.
        void Steer()
        {
            if (hud == null || !hud.IsTouch) return;
            var stick = hud.StickDirection;
            if (stick.sqrMagnitude < 0.04f) stick = Vector2.zero;
            if (stick == Vector2.zero && lastSteer == Vector2.zero) return;
            if (stick != Vector2.zero && (stick - lastSteer).sqrMagnitude < 0.01f) return;
            if (stick != Vector2.zero && Time.unscaledTime - steerSent < 0.1f) return;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            var turned = Quaternion.Euler(0, rig != null ? rig.Yaw : 0f, 0) * new Vector3(stick.x, 0, stick.y);
            ui.Steer(new Vector2(turned.x, turned.z));
            lastSteer = stick;
            steerSent = Time.unscaledTime;
        }

        void Update()
        {
            Steer();
            looks?.Step();
            // F10: write the current layout next to the run log, for a bug report.
            if (Input.GetKeyDown(KeyCode.F10)) runner.Ask(() => runner.Sim is RealSim real ? real.DumpLayout() : "no sim", r => Debug.Log("layout written: " + r));
        }

        // The UI state built from the snapshot each frame (13 Nov: what a frame costs around the tick, read by the parade).
        public static float AvgRefreshMs;
        static readonly System.Diagnostics.Stopwatch refreshClock = System.Diagnostics.Stopwatch.StartNew();

        System.Collections.IEnumerator PlayRecord(string id)
        {
            // On the web the records' index comes down after launch.
            for (float t = 0f; t < 60f && ReplayStore.Records().Find(r => r.id == id) == null; t += Time.unscaledDeltaTime) yield return null;
            if (ReplayStore.Records().Find(r => r.id == id) == null) { Debug.LogWarning("play: no record " + id); yield break; }
            bool started = false;
            ui.StartReplay("rec:" + id, () => started = true);
            for (float t = 0f; t < 60f && !(started && ui.ReplayOn); t += Time.unscaledDeltaTime) yield return null;
            if (!ui.ReplayOn) { Debug.LogWarning("play: record " + id + " did not start"); yield break; }
            // &speed=<1|2|3|5|10>: the speed button pressed at the start (24 Nov, the replay pace check).
            int sp = Array.IndexOf(TestRun.Args, "-speed"), chosen = 1;
            if (sp >= 0 && sp + 1 < TestRun.Args.Length) int.TryParse(TestRun.Args[sp + 1], out chosen);
            ui.ReplayControl(new UiReplayCommand { play = true, speed = Mathf.Max(1, chosen) });
            Debug.Log("play: record " + id + " playing at " + ui.Replay.speed + "x");
            // Every 5 s where it is and how fast it really goes; at its end (the last tick, or no tick for 5 s) its tick and hash.
            int end = ui.Replay.ticks, lastTick = -1; float lastMove = Time.realtimeSinceStartup, nextLine = Time.realtimeSinceStartup + 5f;
            while (ui.ReplayOn)
            {
                var c = runner.Cur;
                int tick = c != null ? c.Tick : 0;
                if (tick != lastTick) { lastTick = tick; lastMove = Time.realtimeSinceStartup; }
                if (Time.realtimeSinceStartup >= nextLine)
                {
                    nextLine += 5f;
                    Debug.Log($"play: tick {tick}, speed {ui.Replay.speed}, {runner.RealTicksPerSecond:0} ticks a second (real)");
                }
                if (tick >= end || Time.realtimeSinceStartup - lastMove > 5f) break;
                yield return null;
            }
            string hash = null; bool told = false;
            runner.Ask(() => runner.Sim is RealSim real ? real.StateHash() : "not a record", h => { hash = h as string; told = true; });
            for (float t = 0f; t < 10f && !told; t += Time.unscaledDeltaTime) yield return null;
            Debug.Log($"play: ended at tick {(runner.Cur != null ? runner.Cur.Tick : -1)}, hash {hash}");
        }

        void LateUpdate()
        {
            if (!WorkLayer.On) HeroLook.AfterPoses();   // the stack on his back, after the clips posed him; with feel on, after feel's pose (WorkLayer)
            if (runner == null || runner.Sim == null) return;
            long r0 = refreshClock.ElapsedTicks;
            ui.Refresh();
            NightTrialsView.Poll(runner);   // 16 Nov: trials on for his folder's games, and the copy the screen reads
            LiveLink.Step(runner);   // 16 Nov: the wave page's live/ files, on his Mac only (off unless the maps come from the repo)
            float rms = (refreshClock.ElapsedTicks - r0) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            AvgRefreshMs = AvgRefreshMs <= 0f ? rms : AvgRefreshMs * 0.95f + rms * 0.05f;
            looks?.LateStep();
            log?.Step();
            admin?.Step();
        }
    }
}
