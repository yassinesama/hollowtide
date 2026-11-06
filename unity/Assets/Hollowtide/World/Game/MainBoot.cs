using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The one object the Main scene starts from. It starts the real sim through the runner (ring 0
    // for now), finds shift-ui's HollowtideUI prefab and binds it, and refreshes the UI every frame.
    //
    // Page address settings, for hidden screenshots: speed=3 runs the game three times faster;
    // opening=1 sends a short real opening (lumber camps, belts, a fletcher, a storehouse, two arrow
    // towers, the hero carrying wood to the fire) through the same door the UI uses.
    [DefaultExecutionOrder(-100)]
    public sealed class MainBoot : MonoBehaviour
    {
        public bool Threaded = true;
        public ulong Seed = 1;
        public int MaxRing = 0;

        SimRunner runner;
        UiGameBridge ui;
        Opening opening;
        PlaytestLog log;
        AdminScript admin;

        void Start()
        {
            runner = gameObject.AddComponent<SimRunner>();
            runner.Threaded = Threaded;
            runner.Seed = Seed;
            // playtest=bot: shift-sim's bot plays; playtest=admin: a short admin sequence. Both log
            // "playtest:" lines (read by game/tools/playtest.py) and the camera follows the action.
            string playtest = null;
            foreach (var (k, v) in Address()) if (k == "playtest") playtest = v;
            var cmd = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < cmd.Length; i++) if (cmd[i] == "-playtest") playtest = cmd[i + 1];
            bool useBot = playtest == "bot";
            // Which world: map=equilibrium in the page address, or -map maps/equilibrium.json on the
            // command line. The map sets its own ring (its "maxRing"), read from the map file.
            string map = null;
            foreach (var (k, v) in Address()) if (k == "map") map = v;
            for (int i = 0; i + 1 < cmd.Length; i++) if (cmd[i] == "-map") map = cmd[i + 1];
            // -swarmshots <folder> [tick]: the same swarm for each spacing, see SwarmShot. The clock waits for it.
            string space = "1.0";
            foreach (var (k, v) in Address())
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
            // A plain launch is the normal game; -tutorial starts First Night, for scripts.
            UiGameBridge.TutorialRun = Array.IndexOf(cmd, "-tutorial") >= 0 || (replay != null && replay.Tutorial);
            if (UiGameBridge.TutorialRun && map == null) runner.MapName = GameMaps.Tutorial;   // First Night stays on its own map
            var allContent = ContentSource.LoadAll();
            // A plain launch carries on with the saved game, if there is one.
            SaveSlot.Init(map == null && replay == null);
            var saved = UiGameBridge.TutorialRun ? null : SaveSlot.Load(allContent);
            if (saved != null) { runner.MapName = saved.MapName; runner.Seed = saved.Seed; }
            MaxRing = saved != null ? saved.Ring : replay != null ? replay.Ring : UiGameBridge.MapRing(runner.MapName, MaxRing);
            runner.MaxRing = MaxRing;
            if (replay != null)
            {
                gameObject.AddComponent<ReplayBanner>().File = replay;
                if (replay.HasBox) { WorldGame.LookAt = replay.Centre; WorldGame.LookDistance = replay.Distance; }
            }
            // The factory runs again on every restart: only the first sim resumes.
            string resume = saved?.Text;
            RealSim Make() { var sim = new RealSim { MaxRing = MaxRing, UseBot = useBot, Replay = replay, ResumeText = resume }; resume = null; return sim; }
            try { runner.Begin(Make); }
            catch (Exception e)
            {
                // A map that fails to load never stops the game: say why, start the first map.
                UiGameBridge.LastMapError = $"{runner.MapName.Replace("maps/", "")} could not load: {e.Message.Split('\n')[0]}";
                Debug.LogError("map load failed, starting the first map: " + UiGameBridge.LastMapError);
                runner.MapName = GameMaps.Fallback;
                MaxRing = UiGameBridge.MapRing(runner.MapName, 0);
                runner.MaxRing = MaxRing;
                runner.Begin(() => new RealSim { MaxRing = MaxRing, UseBot = useBot });
            }
            if (playtest != null) { log = new PlaytestLog(runner); WorldGame.Follow = true; CameraRig.ExternalControl = true; }
            ui = new UiGameBridge(runner);
            // Frames a second: vsync and 60 while playing, 15 when the window is behind or the game paused.
            gameObject.AddComponent<FrameCap>();
            FrameCap.Paused = () => runner.Cur != null && runner.Cur.Speed == 0;
            var hud = FindAnyObjectByType<HollowtideUI>();
            if (hud != null)
            {
                // One test for "is this spot seen", shared by the world renderers and every UI sign.
                hud.IsSeen = p => UiGameBridge.Visible(runner.Cur, p.x, p.y);
                CameraRig.EditKeyTaken = () => hud != null && hud.EditKeyTaken;
                hud.TileSize = RenderSnapshot.TileSize;
                // The faint build grid: the ground under the pointer while a tool is in hand.
                WorldGame.GridAt = () =>
                {
                    var cam = Camera.main;
                    if (cam == null || !hud.Placement.Active) return null;
                    var mouse = hud.ScriptedInput.HasValue ? hud.ScriptedInput.Value.mouse : (Vector2)Input.mousePosition;
                    var ray = cam.ScreenPointToRay(mouse);
                    if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float d)) return null;
                    var p = ray.GetPoint(d);
                    return new Vector2(p.x, p.z);
                };
                hud.SnapPoint = RealSim.SnapTile;
                hud.SnapBuilding = RealSim.SnapBuilding;
                HeroLook.RingOn = () => hud.HeroRingOn;
                this.hud = hud;
                // One finger pans unless the UI owns that finger (dragging the ghost, drawing a belt).
                CameraRig.OneFingerPanAllowed = () => hud.IsTouch && !hud.UsingPointer;
                hud.CameraPanning = () => CameraRig.Panning;
                hud.OnSound = (name, at) => WorldGame.Sounds?.PlayUi(name, at);
                // The ghost of a building placed reinforced: the world's own look, in stone.
                hud.MakeBuildingLook = (kind, stone, parent) => { var wg = FindAnyObjectByType<WorldGame>(); return wg != null ? wg.MakeLook(kind, stone, parent) : null; };
                // Build mode: the camera lets go of the hero; the Find hero button locks it again.
                CameraRig.InBuildMode = () => hud.BuildMode;
                // The belt tool in hand: every building on screen shows its ins and outs.
                WorldGame.AllSockets = () => hud.Placement.Active && hud.Placement.Row != null && hud.Placement.Row.mode == PlaceMode.Belt;
                hud.OnFindHero = () => { var r = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null; r?.Relock(); };
                // A tap on the minimap: the camera goes there and lets go of the hero.
                hud.OnMinimapGo = p => { var r = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null; if (r == null) return; r.Locked = false; r.Focus = WorldKit.ToWorld(p.x, p.y); };
                ui.Catalog = UiGameBridge.MakeCatalog(allContent, MaxRing);
                hud.Bind(ui, ui.Catalog);
                CameraRig.NoEdgePan = hud.IsTouch;   // known only after Bind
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
            foreach (var (k, v) in Address())
            {
                if (k == "speed" && int.TryParse(v, out var sp)) ui.Send(new SetSpeed { speed = sp }, null);
                if (k == "opening" && v == "1") opening = new Opening(runner);
                if (k == "night" && v == "1") ui.Send(new DebugSetPhase { phase = "Night" }, r => Debug.Log("night: " + (r.ok ? "ok" : r.reason)));
                // splitter=-26_17: give wood and place a splitter there, for a look at one.
                if (k == "splitter") { var xy = v.Split('_'); if (xy.Length == 2 && float.TryParse(xy[0], out var sx) && float.TryParse(xy[1], out var sy)) { ui.Send(new DebugGive { item = "wood", count = 50 }, null); ui.Send(new PlaceSplitter { pos = new Vector2(sx, sy) }, r => Debug.Log("splitter: " + (r.ok ? "ok" : r.reason))); } }
                // wall=palisade_-11_8_-5_8: a wall from (-11, 8) to (-5, 8) six seconds in, for a look at a gate.
                if (k == "wallat" && float.TryParse(v, out var wat)) wallAt = wat;
                if (k == "wall") { var w = v.Split('_'); if (w.Length == 5 && float.TryParse(w[1], out var x1) && float.TryParse(w[2], out var y1) && float.TryParse(w[3], out var x2) && float.TryParse(w[4], out var y2)) wallToLay = new PlaceWall { kind = w[0], from = new Vector2(x1, y1), to = new Vector2(x2, y2) }; }
                // Look checks: gather=1 sends the hero to the nearest node of woods (or gather=stone);
                // unit=knight_4 drops units beside the fire; place=flame_tower_8_-6 gives what it costs and
                // places it; fill=1 fills every tower; reveal=1 lifts the fog. All at three seconds.
                if (k == "gather") gatherKind = v == "1" ? "woods" : v;
                if (k == "unit") { var u = v.Split('_'); if (u.Length == 2 && int.TryParse(u[1], out var uc)) { unitKind = u[0]; unitCount = uc; } }
                if (k == "place") { int c1 = v.LastIndexOf('_'), c2 = v.LastIndexOf('_', c1 - 1); if (c2 > 0 && float.TryParse(v.Substring(c2 + 1, c1 - c2 - 1), out var px) && float.TryParse(v.Substring(c1 + 1), out var py)) toPlace.Add((v.Substring(0, c2), new Vector2(px, py))); }
                if (k == "fill" && v == "1") fillHoppers = true;
                // give=0: place= spends the real pile instead of being given 200 of everything.
                if (k == "give" && v == "0") giveForPlace = false;
                // core=2: the core at that level, before place= runs, so higher buildings can be placed.
                if (k == "core" && int.TryParse(v, out var cl)) coreLevel = cl;
                // press=menu+Leave: from four seconds in, press these UI buttons by name, one a second, for a look.
                if (k == "press") StartCoroutine(Press(v.Split('+')));
                // belt=-3_7_-3_1_-1_1: a belt through those points, laid after the place= buildings. Repeatable.
                if (k == "belt")
                {
                    var bp = v.Split('_');
                    var line = new PlaceBelt();
                    for (int i = 0; i + 1 < bp.Length; i += 2) if (float.TryParse(bp[i], out var bx) && float.TryParse(bp[i + 1], out var by)) line.points.Add(new Vector2(bx, by));
                    toBelts.Add(line);
                }
                // camera=x_y_distance: a look check's camera, close in on a spot.
                if (k == "yaw" && float.TryParse(v, out var yw)) WorldGame.LookYaw = yw;
                if (k == "camera") { var c3 = v.Split('_'); if (c3.Length == 3 && float.TryParse(c3[0], out var cx) && float.TryParse(c3[1], out var cy) && float.TryParse(c3[2], out var cd)) { WorldGame.LookAt = new Vector2(cx, cy); WorldGame.LookDistance = cd; } }
                // fxlog=1: once a second, how many enemies burn, are slowed, frozen, stunned.
                if (k == "fxlog" && v == "1") fxLog = true;
                // herolog=1: once a second, where the hero stands (the click check reads it).
                if (k == "herolog" && v == "1") heroLog = true;
                // feed=catapult.fire_pot: that tower kind loaded with that ammo (after the fill).
                if (k == "feed") { int cut = v.IndexOf('.'); if (cut < 0) cut = v.LastIndexOf('_'); if (cut > 0) toFeed.Add((v.Substring(0, cut), v.Substring(cut + 1))); }
                if (k == "reveal" && v == "1") ui.Send(new DebugRevealAll { on = true }, null);
                if (k == "spawn") { var kc = v.Split('_'); if (kc.Length == 2 && int.TryParse(kc[1], out var c)) { spawnKind = kc[0]; spawnCount = c; } }
            }
            // The same switches when the Mac app is started from the command line, for checks:
            //   -opening   -speed 3   -spawn runner 12   -night   -worldshot /path/file.png 20
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i], n1 = i + 1 < args.Length ? args[i + 1] : null, n2 = i + 2 < args.Length ? args[i + 2] : null;
                if (a == "-opening") opening = new Opening(runner);
                if (a == "-speed" && int.TryParse(n1, out var sp)) ui.Send(new SetSpeed { speed = sp }, null);
                // -corestage 5: draw the core at that level, for a look at its stages.
                if (a == "-corestage" && int.TryParse(n1, out var stage)) WorldGame.CoreStage = stage;
                if (a == "-night") ui.Send(new DebugSetPhase { phase = "Night" }, r => Debug.Log("night: " + (r.ok ? "ok" : r.reason)));
                if (a == "-spawn" && int.TryParse(n2, out var count)) { spawnKind = n1; spawnCount = count; }
                if (a == "-worldshot") { shotPath = n1; shotAt = float.TryParse(n2, out var t) ? t : 15f; }
            }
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

        string spawnKind, shotPath;
        int spawnCount;
        float shotAt;
        bool spawned, shot;

        string gatherKind, unitKind;
        int unitCount;
        bool fillHoppers, looksDone, fxLog, heroLog;
        float fxLogAt, heroLogAt;
        readonly System.Collections.Generic.List<(string kind, string item)> toFeed = new System.Collections.Generic.List<(string, string)>();
        float feedAt = -1f;
        readonly System.Collections.Generic.List<(string kind, Vector2 pos)> toPlace = new System.Collections.Generic.List<(string, Vector2)>();
        readonly System.Collections.Generic.List<PlaceBelt> toBelts = new System.Collections.Generic.List<PlaceBelt>();
        int coreLevel;
        bool giveForPlace = true;

        System.Collections.IEnumerator Press(string[] names)
        {
            yield return new WaitForSeconds(4f);
            foreach (var name in names)
            {
                bool pressed = false;
                foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                    if (b.gameObject.name == name) { b.onClick.Invoke(); pressed = true; break; }
                Debug.Log($"press {name}: {(pressed ? "ok" : "no such button")}");
                yield return new WaitForSeconds(1f);
            }
        }

        void LookChecks()
        {
            if (looksDone || Time.time < 3f) return;
            looksDone = true;
            var st = ui.State;
            if (coreLevel > 0) ui.Send(new DebugSetCoreLevel { level = coreLevel }, r => Debug.Log($"core level {coreLevel}: " + (r.ok ? "ok" : r.reason)));
            if (toPlace.Count > 0 && giveForPlace) foreach (var item in new[] { "wood", "stone", "iron", "copper", "lapis", "silver", "crystal" }) ui.Send(new DebugGive { item = item, count = 200 }, null);
            foreach (var (kind, pos) in toPlace) ui.Send(new PlaceBuilding { kind = kind, pos = pos }, r => Debug.Log($"place {kind}: " + (r.ok ? "ok" : r.reason)));
            foreach (var line in toBelts) ui.Send(line, r => Debug.Log("place belt: " + (r.ok ? "ok" : r.reason)));
            if (fillHoppers) ui.Send(new DebugFillHoppers(), r => Debug.Log("fill: " + (r.ok ? "ok" : r.reason)));
            if (toFeed.Count > 0 || fillHoppers) feedAt = Time.time + 1f;
            if (unitKind != null) ui.Send(new DebugSpawnUnit { kind = unitKind, pos = st.hearthfire.pos + new Vector2(3f, -3f), count = unitCount }, r => Debug.Log($"unit {unitKind}: " + (r.ok ? "ok" : r.reason)));
            if (gatherKind != null)
            {
                UiNode best = null; float bd = float.MaxValue;
                foreach (var n in st.nodes) { if (n.kind != gatherKind) continue; float d = (n.pos - st.hero.pos).sqrMagnitude; if (d < bd) { bd = d; best = n; } }
                if (best != null) ui.Send(new HeroGather { nodeId = best.id }, r => Debug.Log($"gather {best.kind} at ({best.pos.x:F0}, {best.pos.y:F0}): " + (r.ok ? "ok" : r.reason)));
                else Debug.Log("gather: no " + gatherKind + " node");
            }
        }

        PlaceWall wallToLay;
        float wallAt = 6f;

        void Update()
        {
            Steer();
            LookChecks();
            // F10: write the current layout next to the run log, for a bug report.
            if (Input.GetKeyDown(KeyCode.F10)) runner.Ask(() => runner.Sim is RealSim real ? real.DumpLayout() : "no sim", r => Debug.Log("layout written: " + r));
            if (fxLog && Time.time > fxLogAt)
            {
                fxLogAt = Time.time + 1f;
                var en = runner.Cur.Enemies; int burn = 0, slow = 0, frozen = 0, stun = 0, alive = 0; string frozenAt = "";
                for (int i = 0; i < en.High; i++) { if (!en.Alive[i]) continue; alive++; byte f = en.Effects[i]; if ((f & 1) != 0) burn++; if ((f & 2) != 0) slow++; if ((f & 4) != 0) { frozen++; if (frozen == 1) frozenAt = $" first frozen at ({en.X[i]:F0}, {en.Y[i]:F0})"; } if ((f & 8) != 0) stun++; }
                Debug.Log($"fx: {alive} enemies, burning {burn}, slowed {slow}, frozen {frozen}, stunned {stun}{frozenAt}");
            }
            if (heroLog && Time.time > heroLogAt)
            {
                heroLogAt = Time.time + 1f;
                Debug.Log($"hero: {runner.Cur.HeroX:F1} {runner.Cur.HeroY:F1}");
            }
            // Feeding waits a second so the placed towers exist; it runs on the sim's own thread.
            // Fill and feed again every 5 s, so the towers never run dry during a look check.
            if (feedAt > 0f && Time.time > feedAt)
            {
                feedAt = Time.time + 5f;
                if (fillHoppers) ui.Send(new DebugFillHoppers(), null);
                foreach (var (kind, item) in toFeed)
                {
                    var (fk, fi) = (kind, item);
                    runner.Ask(() => runner.Sim is RealSim real ? real.DebugFeed(fk, fi) : "no sim", r => Debug.Log($"feed {fk} {fi}: {r}"));
                }
            }
            if (wallToLay != null && Time.time > wallAt)
            {
                var w = wallToLay; wallToLay = null;
                ui.Send(new DebugGive { item = "wood", count = 100 }, null);
                ui.Send(new DebugGive { item = "stone", count = 100 }, null);
                if (ui.TryCheck(w, out var check) && check.plan != null)
                    foreach (var piece in check.plan) Debug.Log($"wall plan: ({piece.from.x:F0}, {piece.from.y:F0}) to ({piece.to.x:F0}, {piece.to.y:F0}) {(piece.gate ? "gate " : "")}{piece.status} {piece.reason}");
                ui.Send(w, r => Debug.Log($"wall: {(r.ok ? "ok" : r.reason)}, {r.plan?.Count ?? 0} pieces, gates {r.plan?.FindAll(x => x.gate).Count ?? 0}"));
            }
            if (spawnKind != null && !spawned && Time.time > 3f)
            {
                spawned = true;
                ui.Send(new DebugSpawnEnemy { kind = spawnKind, riftIndex = -1, count = spawnCount }, r => Debug.Log($"spawn {spawnKind} x{spawnCount}: " + (r.ok ? "ok" : r.reason)));
            }
            if (shotPath != null && !shot && Time.time > shotAt)
            {
                shot = true;
                ScreenCapture.CaptureScreenshot(shotPath);
                Debug.Log("worldshot saved: " + shotPath);
                Invoke(nameof(Quit), 1.5f);
            }
        }

        void Quit() => Application.Quit();

        void LateUpdate()
        {
            if (runner == null || runner.Sim == null) return;
            ui.Refresh();
            opening?.Step();
            log?.Step();
            admin?.Step();
        }

        static IEnumerable<(string, string)> Address()
        {
            // The web address's ?a=1&b=2, and on the Mac app the same switches as -switch a=1 -switch b=2.
            var url = Application.absoluteURL;
            int q = url.IndexOf('?');
            if (q >= 0)
                foreach (var pair in url.Substring(q + 1).Split('&'))
                {
                    var kv = pair.Split('=');
                    if (kv.Length == 2) yield return (kv[0], kv[1]);
                }
            var cmd = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < cmd.Length; i++)
                if (cmd[i] == "-switch")
                {
                    var kv = cmd[i + 1].Split('=');
                    if (kv.Length == 2) yield return (kv[0], kv[1]);
                }
        }
    }

    // Writes one plain line per thing worth knowing in a playtest: phase changes, placements, deaths
    // per phase, the Hearthfire's level and health, the bot's own lines, the run's end, and any error.
    public sealed class PlaytestLog
    {
        readonly SimRunner runner;
        readonly List<string> bot = new List<string>();
        int killedAtPhase;
        int killsThisPhase, lastPhase = -1, phaseDay, lastOutcome, framesThisPhase, peakEnemies;
        float frameSum, frameWorst, worstAtEnemies;

        public PlaytestLog(SimRunner runner)
        {
            this.runner = runner;
            Application.logMessageReceived += (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) Debug.Log("playtest: ERROR " + msg); };
        }

        public void Step()
        {
            var s = runner.Cur;
            // Frame time and the enemy count, so a phase line says how heavy it was.
            float ms = Time.unscaledDeltaTime * 1000f;
            int alive = 0;
            for (int i = 0; i < s.Enemies.High; i++) if (s.Enemies.Alive[i]) alive++;
            framesThisPhase++; frameSum += ms;
            if (ms > frameWorst && framesThisPhase > 10) { frameWorst = ms; worstAtEnemies = alive; }
            peakEnemies = Mathf.Max(peakEnemies, alive);
            var names = runner.Sim.BuildingNames;
            foreach (var e in runner.Events)
            {
                if (e.Type == EventTypes.Died && e.Other == 1) killsThisPhase++;
                if (e.Type == EventTypes.BuildingPlaced) Debug.Log($"playtest: day {s.Day} placed {(e.Kind >= 0 && e.Kind < names.Count ? names[e.Kind] : "?")} at ({e.X:F0}, {e.Y:F0})");
                if (e.Type == EventTypes.BuildingDestroyed) Debug.Log($"playtest: day {s.Day} lost {(e.Kind >= 0 && e.Kind < names.Count ? names[e.Kind] : "?")} at ({e.X:F0}, {e.Y:F0})");
            }
            if (s.Phase != lastPhase)
            {
                int killedTotal = s.Stats.TryGetValue("enemiesKilled", out var kt) ? kt : 0;
                int producedTotal = s.Stats.TryGetValue("itemsProduced", out var pt) ? pt : 0;
                int lostTotal = s.Stats.TryGetValue("towersLost", out var lt) ? lt : 0;
                if (lastPhase >= 0) Debug.Log($"playtest: day {phaseDay} {PhaseName(lastPhase)} ended, {killedTotal - killedAtPhase} enemies killed ({killedTotal} in the run), {producedTotal} items produced, {lostTotal} buildings lost, peak {peakEnemies} enemies alive, frame {frameSum / Mathf.Max(1, framesThisPhase):F1} ms average, {frameWorst:F1} ms worst (with {worstAtEnemies} enemies), sim tick {runner.AvgTickMs:F2} ms");
                framesThisPhase = 0; frameSum = 0; frameWorst = 0; peakEnemies = 0;
                Debug.Log($"playtest: day {s.Day} {PhaseName(s.Phase)} starts, Hearthfire level {s.HearthLevel}, lit {s.HearthLit}, pile wood {Pile(s, "wood")}, arrows {Pile(s, "arrow")}, buildings {s.BuildingCount}, belts {s.BeltCount}");
                lastPhase = s.Phase;
                phaseDay = s.Day;
                killsThisPhase = 0;
                killedAtPhase = killedTotal;
            }
            if (runner.Sim is RealSim real) { bot.Clear(); real.DrainBotLog(bot); foreach (var line in bot) Debug.Log("playtest: bot " + line); }
            if (s.Outcome != lastOutcome) { lastOutcome = s.Outcome; Debug.Log($"playtest: RUN {(s.Outcome == 1 ? "WON" : "LOST")} on day {s.Day}"); }
        }

        int Pile(RenderSnapshot s, string item)
        {
            var n = runner.Sim.ItemNames;
            for (int i = 0; i < n.Count; i++) if (n[i] == item) return s.Pile[i];
            return 0;
        }

        static string PhaseName(int p) => p == 0 ? "day" : p == 1 ? "dusk" : "night";
    }

    // The admin playtest: ten runners at each rift by day, 100 wood, grow the fire, jump to night,
    // three seconds apart, each step logged so the screenshot after it can be matched.
    public sealed class AdminScript
    {
        readonly UiGameBridge ui;
        float t;
        int step;

        public AdminScript(UiGameBridge ui) { this.ui = ui; }

        public void Step()
        {
            t += Time.deltaTime;
            if (t < 3f + step * 3f) return;
            UiCommand c = step switch
            {
                0 => new DebugSpawnEnemy { kind = "runner", riftIndex = -1, count = 10 },
                1 => new DebugGive { item = "wood", count = 100 },
                2 => new GrowHearthfire(),
                3 => new DebugSetPhase { phase = "Night" },
                _ => null,
            };
            if (c == null) return;
            int n = step + 1;
            string name = c.GetType().Name;
            ui.Send(c, r => Debug.Log($"playtest: admin step {n} {name}: {(r.ok ? "ok" : r.reason)}"));
            step++;
        }
    }

    // A short real opening on the first map, sent one command per second through the runner like a
    // player would (positions from shift-sim's headless bot, which proves them). Used for screenshots.
    public sealed class Opening
    {
        readonly SimRunner runner;
        readonly List<object> plan = new List<object>();
        int next;
        float wait = 1f;
        int heroStep;
        float heroWait = 4f;

        static Vector2 V(float x, float y) => new Vector2(x, y);

        public Opening(SimRunner runner)
        {
            this.runner = runner;
            plan.Add(new PlaceBuilding { kind = "drill", pos = V(-8, 11) });
            plan.Add(new PlaceBelt { points = { V(-8, 10), V(-8, 6) } });
            plan.Add(new PlaceBuilding { kind = "storehouse", pos = V(-8, 4.5f) });
            plan.Add(new PlaceBuilding { kind = "drill", pos = V(9, 13) });
            plan.Add(new PlaceBelt { points = { V(9, 12), V(9, 8) } });
            plan.Add(new PlaceBuilding { kind = "fletcher", pos = V(9, 7) });
            plan.Add(new PlaceBelt { points = { V(8, 7), V(-4, 7), V(-4, 0) } });
            plan.Add(new PlaceBelt { points = { V(10, 7), V(11, 7), V(11, 0) } });
            plan.Add(new PlaceBuilding { kind = "arrow_tower", pos = V(-4, -1) });
            plan.Add(new PlaceBuilding { kind = "arrow_tower", pos = V(11, -1) });
        }

        public void Step()
        {
            float dt = Time.deltaTime;
            wait -= dt;
            if (next < plan.Count && wait <= 0f)
            {
                var c = plan[next++];
                runner.Send(c, (ok, reason) => Debug.Log($"opening: {c.GetType().Name} {(ok ? "ok" : reason)}"));
                wait = 1f;
            }
            if (next < plan.Count) return;
            // Then the hero shuttles wood from the storehouse to the Hearthfire.
            heroWait -= dt;
            if (heroWait > 0f) return;
            var s = runner.Cur;
            int store = -1;
            for (int i = 0; i < s.BuildingCount; i++)
                if (s.BuildingKind[i] >= 0 && s.BuildingKind[i] < runner.Sim.BuildingNames.Count && runner.Sim.BuildingNames[s.BuildingKind[i]] == "storehouse") store = s.BuildingId[i];
            if (store < 0) { heroWait = 2f; return; }
            if (heroStep % 2 == 0) runner.Send(new HeroLoad { storehouseId = store, item = "wood" }, (ok, r) => Debug.Log("opening: hero load " + (ok ? "ok" : r)));
            else runner.Send(new HeroUnload { targetId = s.HearthId }, (ok, r) => Debug.Log("opening: hero unload " + (ok ? "ok" : r)));
            heroStep++;
            heroWait = 12f;
        }
    }
}
