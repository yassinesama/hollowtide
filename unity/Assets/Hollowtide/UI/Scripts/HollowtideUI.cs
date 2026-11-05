using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The one entry point of the whole UI. Put the HollowtideUI prefab in a scene, then call
    // Bind(game) once with something that gives the state and takes commands. Everything else
    // (the bar, the top strip, placement, the world counters, selection, banners, end screens)
    // is built from code under this object.
    public class HollowtideUI : MonoBehaviour
    {
        [Tooltip("The camera that looks at the world. Empty means Camera.main.")]
        public Camera worldCamera;

        public IUiGame Game { get; private set; }
        public UiCatalog Catalog { get; private set; }
        public PlacementTool Placement { get; private set; }

        // Set by a script to drive the UI without a mouse (the screenshot run). Null means the real mouse.
        public UiInput? ScriptedInput;
        // Called after a restart has finished, for anything outside the UI that wants to know.
        public System.Action OnPlayAgain;
        // The one "is this spot seen" test (fog plus sight), shared with the world renderers.
        // The bridge sets it; a sign over anything it says no to is never drawn. Null: all seen.
        public System.Func<Vector2, bool> IsSeen;
        // True while the hero is the one the player is driving (nothing else selected). The world
        // renderer reads it to show or hide the ring under the hero; the UI draws no ring itself.
        public bool HeroRingOn { get; private set; }
        // Off in the game, where shift-world draws enemy bars; the test scene turns it on.
        public bool EnemyHealthBars;
        // The sim's snapping, set by the bridge (Sim.SnapPoint and Sim.SnapBuilding). Null: the same rule built in.
        public System.Func<Vector2, Vector2> SnapPoint { set => PlacementTool.SnapPointRule = value; }
        public System.Func<Vector2, float, Vector2> SnapBuilding { set => PlacementTool.SnapBuildingRule = value; }
        // One tile in world units, set by the bridge (GameContent.TileSize) when it moves to the tile
        // sim, with SnapPoint set to Sim.SnapTile. Left unset, the UI keeps the old sim's rules.
        public float TileSize { set => PlacementTool.Tile = value; }

        Canvas canvas;
        BuildBar bar;
        StampPanel stamps;
        TutorialCard tutorial;
        StartMenu menu;
        int speedBeforeMenu = 1;
        string builtStepBar = "";
        TopStrip top;
        WorldOverlay overlay;
        SelectionPanel selection;
        CursorLabel cursor;
        Banners banners;
        HeroControls hero;
        TouchLayout touch;
        RectTransform safeRoot;
        int builtRing = int.MinValue, builtLoaded;
        float stripHeight = 44f;

        // The phone layout is on (see TouchLayout). ForceTouch turns it on for testing.
        public bool ForceTouch;
        public bool IsTouch { get; private set; }
        // Where the stick points, x east and y north on the screen, length 0 to 1. shift-world walks the hero by it.
        public Vector2 StickDirection => touch != null ? touch.StickDirection : Vector2.zero;
        public void SendHero(UiCommand cmd) => Send(cmd, Game.State.hero.pos);
        // Set by the bridge to CameraRig.Panning: while it is true, no click or touch walks the hero.
        public System.Func<bool> CameraPanning;

        // Two modes, never both (DESIGN 11e). Build mode: a tool in hand, or on touch the drawer
        // open. The camera detaches and pans, the hero takes no order. Otherwise hero mode: the
        // camera follows the hero. shift-world reads this every frame.
        public bool BuildMode => Placement != null && (Placement.Active || (touch != null && touch.DrawerOpen));
        // The UI owns the current one finger or left drag (moving the ghost, drawing a line): no panning.
        public bool UsingPointer => Placement != null && (Placement.Dragging || (touch != null && touch.GhostDragging)
            || (touch == null && Placement.Active && Placement.Row.mode != PlaceMode.Belt && Placement.Row.mode != PlaceMode.Wall)
            // Touch: with a belt, a wall or take down in hand, the one finger is the UI's from the
            // moment it lands, so the camera never pans it and the line's end stays put.
            || (touch != null && Placement.Active && Input.touchCount == 1 && touch.FingerOnWorld
                && (Placement.Row.mode == PlaceMode.Belt || Placement.Row.mode == PlaceMode.Wall || Placement.Row.mode == PlaceMode.Dismantle || Placement.DrawsRow)));
        // The small Find hero button: shift-world re-locks the camera on the hero.
        public System.Action OnFindHero;
        // A tap on the minimap: move the camera to this sim position and detach it from the hero.
        public System.Action<Vector2> OnMinimapGo;
        // shift-world's look maker (WorldGame.MakeLook): the building's real model under a parent,
        // in its stone look when asked. The reinforced ghost uses it; null keeps the plain box.
        public System.Func<string, bool, Transform, GameObject> MakeBuildingLook;
        Minimap minimap;

        // One audio hook (shift-world plays the sounds): "click" for any UI button, "place" when a
        // build lands, "refused" when the game says no, "dismantle" when something comes down,
        // "hopper_empty" when a tower's hopper runs dry at night, then every ten seconds while it
        // stays dry. The position is the sim spot, null for screen sounds.
        public System.Action<string, Vector2?> OnSound;
        void Sound(string name, Vector2? at = null) => OnSound?.Invoke(name, at);
        readonly System.Collections.Generic.Dictionary<int, float> dryTowers = new System.Collections.Generic.Dictionary<int, float>();
        readonly System.Collections.Generic.List<int> dryGone = new System.Collections.Generic.List<int>();

        void WatchHoppers(UiState s)
        {
            bool night = s.clock.phase == UiPhase.Night;
            dryGone.Clear();
            foreach (var id in dryTowers.Keys) dryGone.Add(id);
            if (night)
                foreach (var b in s.buildings)
                {
                    var row = Catalog.Row(b.kind);
                    if (row == null || !row.isTower || b.wrecked || !b.hasHopper || b.hopper.count > 0) continue;
                    dryGone.Remove(b.id);
                    if (!dryTowers.TryGetValue(b.id, out var lastAt) || Time.unscaledTime - lastAt >= 10f)
                    {
                        dryTowers[b.id] = Time.unscaledTime;
                        if (IsSeen == null || IsSeen(b.pos)) Sound("hopper_empty", b.pos);
                    }
                }
            foreach (var id in dryGone) dryTowers.Remove(id);
        }
        public void FindHero() => OnFindHero?.Invoke();

        static bool WantsTouch()
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-touch") return true;
            var url = Application.absoluteURL ?? "";
            if (url.Contains("touch=1")) return true;
            if (Application.isMobilePlatform) return true;
            return Input.touchSupported && !Input.mousePresent;
        }

        // Keeps every panel inside the screen's safe area (notches, rounded corners).
        // "-safeinset 0.06" fakes a notch of 6 percent on each side, for testing on a Mac.
        RectTransform turnSign;

        // Phone held upright: everything hides behind one sign asking to turn it sideways.
        void PortraitSign()
        {
            bool portrait = IsTouch && Screen.height > Screen.width;
            if (portrait && turnSign == null)
            {
                var dim = UiKit.Image("TurnYourPhone", transform, new Color(0.06f, 0.05f, 0.04f, 1f));
                dim.raycastTarget = true;
                turnSign = dim.rectTransform.Fill();
                var phone = UiKit.Framed("phone", dim.transform, UiKit.PanelLight);
                phone.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(150, 90));
                var t = UiKit.Label("text", dim.transform, "Turn your phone sideways to play", 34, UiKit.Gold, TextAnchor.MiddleCenter, true);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(-60, 120));
            }
            if (turnSign != null)
            {
                turnSign.gameObject.SetActive(portrait);
                turnSign.SetAsLastSibling();
            }
            safeRoot.gameObject.SetActive(!portrait);
        }

        void FitSafeArea()
        {
            var r = Screen.safeArea;
            float fake = SafeInset;
            if (fake > 0) r = new Rect(Screen.width * fake, 0, Screen.width * (1 - 2 * fake), Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            safeRoot.anchorMin = new Vector2(r.xMin / Screen.width, r.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(r.xMax / Screen.width, r.yMax / Screen.height);
            safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
        }
        static float safeInset = -1f;
        static float SafeInset
        {
            get
            {
                if (safeInset >= 0) return safeInset;
                safeInset = 0f;
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-safeinset") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out safeInset);
                return safeInset;
            }
        }

        // The bar and the admin panel list only the open rings; rebuild them when the ring changes.
        void RebuildForRing(bool keepTool = false)
        {
            builtRing = Catalog.maxRing;
            if (bar != null) { if (!keepTool) Placement.Cancel(); bar.Destroy(); }
            bar = new BuildBar(safeRoot, Catalog, PickRow, IsTouch);
            if (admin != null)
            {
                bool wasOpen = admin.Open;
                admin.Destroy();
                admin = new AdminPanel(safeRoot, Catalog, 50f, bar.Root.sizeDelta.y + 14f, () => Game.State,
                    cmd => Game.Send(cmd, r => admin.ShowResult(cmd, r)), RestartWith, IsTouch);
            admin.RestartAtRing = ring => RestartWith(Game.State.mapId ?? "first", ring);
            admin.game = Game;
                if (wasOpen) admin.Toggle();
                if (IsTouch) { admin.BelowStrip(stripHeight); admin.TouchWords(); }
            }
            if (IsTouch) bar.Root.anchoredPosition = new Vector2(0, 130);
        }
        AdminPanel admin;
        Ghost marks;
        UiPhase seenPhase = (UiPhase)(-1);
        float phaseLength = 1f;
        int speedBeforePause = 1;
        Hints hints;
        readonly System.Collections.Generic.Dictionary<string, int> lastCarry = new System.Collections.Generic.Dictionary<string, int>();
        readonly System.Collections.Generic.Dictionary<string, int> lastPile = new System.Collections.Generic.Dictionary<string, int>();

        // The lumber camp's kind: its own row since content split the drill, the old drill before.
        string CampKind => Catalog.rows.Exists(r => r.kind == "lumber_camp") ? "lumber_camp" : "drill";

        // At start, ask the game about every bar button that places a building, far from anything:
        // a kind it does not know (unknown_kind) is logged by name, so a wrong bar id shows at once
        // instead of when Yassine presses the button.
        System.Collections.IEnumerator CheckBarKinds()
        {
            yield return new WaitForSecondsRealtime(2f);
            var far = Game.State.hearthfire.pos + new Vector2(5000f, 5000f);
            var asks = new System.Collections.Generic.List<BarRow>();
            foreach (var r in Catalog.rows) if (r.mode == PlaceMode.Point && r.kind != "dismantle" && Catalog.Shows(r)) asks.Add(r);
            int bad = 0;
            foreach (var r in asks)
            {
                var cmd = new PlaceBuilding { kind = r.kind, pos = far, rotation = 0 };
                UiResult res = default; bool known = false;
                float until = Time.realtimeSinceStartup + 3f;
                while (Time.realtimeSinceStartup < until)
                {
                    known = Game.TryCheck(cmd, out res) && res.reason != "unchecked";
                    if (known) break;
                    yield return null;
                }
                if (known && (res.reason == "unknown_kind" || res.reason == "no_kind"))
                {
                    bad++;
                    Debug.LogWarning("[ui] bar button \"" + r.label + "\" sends kind \"" + r.kind + "\", which the game does not know");
                }
            }
            Debug.Log("[ui] bar check: " + asks.Count + " building buttons asked, " + bad + " unknown to the game");
        }

        public void Bind(IUiGame game, UiCatalog catalog = null)
        {
            Game = game;
            Catalog = catalog ?? HollowtideCatalog.Create();
            // The same entry twice (same kind and same name) is shown once.
            var seen = new System.Collections.Generic.HashSet<string>();
            Catalog.rows.RemoveAll(r => !seen.Add(r.kind + "|" + r.label));
            StartCoroutine(CheckBarKinds());
            if (canvas == null) Build();
            // Start any build with "-uishot <file.png> [seconds] [steps...]" to take one picture of
            // the screen after a wait (default 8 s) and quit. Steps set the scene first:
            //   admin            open the admin panel
            //   fire             select the Hearthfire
            //   phase=Dusk       send DebugSetPhase (Day, Dusk, Night) through the game
            //   tool=arrow_tower pick a bar button; the ghost sits at the screen spot below
            //   at=0.62,0.5      where the scripted mouse is, as fractions of the screen
            //   tip=tesla_tower  show that button's tooltip
            //   select=forge     select the first building of that kind
            //   map=equilibrium  restart on that map first (the other steps run after it)
            //   carry=wood       give 20 to the pile and load them onto the hero from the Hearthfire
            //   rate=runner,60   set a monster kind's spawn rate a minute
            //   worstwall        two seconds before the picture, select and hover the most damaged wall
            //   mendworst        with worstwall: also send the hero's HeroUnload into it
            // This is how shift-ui checks the UI inside the real game without anyone clicking.
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-uishot")
                {
                    float wait = 8f;
                    var steps = new System.Collections.Generic.List<string>();
                    for (int j = i + 2; j < args.Length && !args[j].StartsWith("-"); j++)
                    {
                        if (float.TryParse(args[j], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w)) wait = w;
                        else steps.Add(args[j]);
                    }
                    StartCoroutine(OneShot(args[i + 1], wait, steps));
                }
        }

        System.Collections.IEnumerator OneShot(string path, float wait, System.Collections.Generic.List<string> steps)
        {
            // Let the game run a moment first, then set the scene, then wait and shoot.
            yield return new WaitForSecondsRealtime(Mathf.Min(2f, wait / 2f));
            Vector2 at = new Vector2(0.62f, 0.5f);
            bool keepHeld = false;
            var mapStep = steps.Find(x => x.StartsWith("map="));
            if (mapStep != null)
            {
                bool ready = false;
                Game.RestartOnMap(mapStep.Substring(4), () => ready = true);
                float until = Time.realtimeSinceStartup + 20f;
                while (!ready && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(2f);
            }
            var ringStep = steps.Find(x => x.StartsWith("ring="));
            if (ringStep != null)
            {
                // ring=1: restart this map with everything up to that ring open (ring 0 has no forge).
                bool ready = false;
                Game.RestartOnMapAtRing(Game.State.mapId, int.Parse(ringStep.Substring(5)), () => ready = true);
                float until = Time.realtimeSinceStartup + 20f;
                while (!ready && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(2f);
            }
            foreach (var st in steps)
            {
                var kv = st.Split('=');
                string key = kv[0], val = kv.Length > 1 ? kv[1] : null;
                if (key == "admin") admin.Toggle();
                else if (key == "fire") selection.Select(Game.State.hearthfire.id, false);
                else if (key == "phase") Send(new DebugSetPhase { phase = val });
                else if (key == "tool") PickTool(val);
                else if (key == "tip") ForceTooltip(val);
                else if (key == "carry")
                {
                    Send(new DebugGive { item = val, count = 20 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    Send(new HeroLoad { storehouseId = Game.State.hearthfire.id, item = val });
                    yield return new WaitForSecondsRealtime(1.5f);
                }
                else if (key == "laybelt")
                {
                    // A lumber camp on the woods nearest the fire and a belt from it to the fire.
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var ls = Game.State; UiNode wood = null;
                    foreach (var n in ls.nodes) if (n.kind == "woods" && (wood == null || (n.pos - ls.hearthfire.pos).sqrMagnitude < (wood.pos - ls.hearthfire.pos).sqrMagnitude)) wood = n;
                    if (wood != null)
                    {
                        var camp = PlacementTool.SnapBuilding(wood.pos, 2f);
                        Game.Send(new PlaceBuilding { kind = CampKind, pos = camp, rotation = 0 }, r => Debug.Log("ui shot: lumber camp at " + camp + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(0.5f);
                        var fire = ls.hearthfire.pos;
                        var a = PlacementTool.SnapPoint(camp + new Vector2(camp.x < fire.x ? 1.5f : -1.5f, 0));
                        var corner = PlacementTool.SnapPoint(new Vector2(fire.x, a.y));
                        var end = PlacementTool.SnapPoint(new Vector2(fire.x, fire.y + (a.y > fire.y ? 2f : -2f)));
                        var cmd = new PlaceBelt(); cmd.points.Add(a); cmd.points.Add(corner); cmd.points.Add(end);
                        Game.Send(cmd, r => Debug.Log("ui shot: belt " + a + " " + corner + " " + end + " -> ok " + r.ok + " " + r.reason));
                    }
                }
                else if (key == "routebelt")
                {
                    // A lumber camp on the woods nearest the fire, then the belt tool: click the camp,
                    // click the fire, and the game's route waits for Enter (the picture shows it).
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var rs = Game.State; UiNode near = null;
                    foreach (var n in rs.nodes) if (n.kind == "woods" && (near == null || (n.pos - rs.hearthfire.pos).sqrMagnitude < (near.pos - rs.hearthfire.pos).sqrMagnitude)) near = n;
                    if (near != null)
                    {
                        var spot = PlacementTool.SnapBuilding(near.pos, 2f);
                        Game.Send(new PlaceBuilding { kind = CampKind, pos = spot, rotation = 0 }, r => Debug.Log("ui shot: lumber camp at " + spot + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(1f);
                        PickTool("belt");
                        foreach (var target in new[] { spot, rs.hearthfire.pos })
                        {
                            var sp = Cam.WorldToScreenPoint(Ghost.Ground(target));
                            var m = new Vector2(sp.x, sp.y);
                            ScriptedInput = new UiInput { mouse = m, leftDown = true, leftHeld = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m, leftUp = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m }; yield return new WaitForSecondsRealtime(0.8f);
                        }
                        Debug.Log("ui shot: route proposed " + Placement.Proposed + ", label: " + Placement.CursorText);
                    }
                }
                else if (key == "placerot")
                {
                    // Rotation through the real R key path: pick the arrow tower, press R once (scripted
                    // input, as the keyboard would), click to place, and log what the command carried.
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    PickTool(val ?? "arrow_tower");
                    var spot = Game.State.hearthfire.pos + new Vector2(6, 0);
                    var sp = Cam.WorldToScreenPoint(Ghost.Ground(spot));
                    var m = new Vector2(sp.x, sp.y);
                    ScriptedInput = new UiInput { mouse = m }; yield return null;
                    Debug.Log("ui shot: rotation before R " + Placement.Rotation);
                    ScriptedInput = new UiInput { mouse = m, rotate = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = m }; yield return null;
                    Debug.Log("ui shot: rotation after R " + Placement.Rotation + ", hint: " + Placement.CursorText);
                    var cmd = new PlaceBuilding { kind = Placement.Row.kind, pos = PlacementTool.SnapBuilding(spot, Placement.Row.size), rotation = Placement.Rotation };
                    Debug.Log("ui shot: PlaceBuilding would carry rotation " + cmd.rotation);
                    ScriptedInput = new UiInput { mouse = m, leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = m, leftUp = true }; yield return null;
                    yield return new WaitForSecondsRealtime(1f);
                    foreach (var b in Game.State.buildings)
                        if ((b.pos - spot).sqrMagnitude < 4f) Debug.Log("ui shot: placed " + b.kind + " id " + b.id + " rotation in state " + b.rotation);
                }
                else if (key == "drawwall")
                {
                    // An arrow tower east of the fire, then a palisade dragged across it and on: the
                    // picture shows the plan (a gap round the tower). The log has every piece.
                    Send(new DebugGive { item = "wood", count = 200 }); Send(new DebugGive { item = "stone", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    var towerAt = PlacementTool.SnapBuilding(fire + new Vector2(6, 4), 2f);
                    Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = towerAt, rotation = 0 }, r => Debug.Log("ui shot: tower -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1f);
                    PickTool("palisade");
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var a0 = towerAt + new Vector2(-6, 0); var b0 = towerAt + new Vector2(6, 0);
                    ScriptedInput = new UiInput { mouse = Scr(a0), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(a0 + new Vector2(1, 0)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(b0), leftHeld = true }; yield return new WaitForSecondsRealtime(1f);
                    var wcmd = new PlaceWall { from = PlacementTool.SnapPoint(a0), to = PlacementTool.SnapPoint(b0), kind = "palisade" };
                    if (Game.TryCheck(wcmd, out var wr) && wr.plan != null)
                        foreach (var wp in wr.plan) Debug.Log("ui shot: wall piece " + wp.from + " to " + wp.to + " " + wp.status + (wp.gate ? " gate" : "") + " " + wp.reason);
                    Debug.Log("ui shot: wall hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "lwall")
                {
                    // An L wall through the real UI path (the palisade tool dragged with a corner), then
                    // the plan per leg in the log; a second L too long for the pile, which must lay nothing.
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    PickTool("palisade");
                    var a0 = PlacementTool.SnapPoint(fire + new Vector2(-8, 5)); var b0 = PlacementTool.SnapPoint(fire + new Vector2(4, 9));
                    ScriptedInput = new UiInput { mouse = Scr(a0), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(a0 + new Vector2(1, 0)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(b0), leftHeld = true }; yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: L wall hint before release: " + Placement.CursorText);
                    int woodBefore = Game.State.Pile("wood");
                    ScriptedInput = new UiInput { mouse = Scr(b0), leftUp = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(b0) }; yield return new WaitForSecondsRealtime(1.5f);
                    Debug.Log("ui shot: walls in state " + Game.State.walls.Count + ", wood " + woodBefore + " -> " + Game.State.Pile("wood"));
                    var big = new PlaceWall { kind = "palisade" };
                    big.points.Add(PlacementTool.SnapPoint(fire + new Vector2(-30, -12))); big.points.Add(PlacementTool.SnapPoint(fire + new Vector2(30, -12))); big.points.Add(PlacementTool.SnapPoint(fire + new Vector2(30, -30)));
                    int wallsBefore = Game.State.walls.Count;
                    Game.Send(big, r =>
                    {
                        int blockedN = 0; if (r.plan != null) foreach (var wp in r.plan) if (wp.status == "blocked") blockedN++;
                        Debug.Log("ui shot: long L -> ok " + r.ok + " reason " + r.reason + ", plan pieces " + (r.plan?.Count ?? 0) + ", blocked " + blockedN + ", walls before " + wallsBefore);
                    });
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: walls after the long L " + Game.State.walls.Count);
                    keepHeld = true;
                }
                else if (key == "hover" && val != null)
                {
                    // The mouse on the first building of that kind: the hover card and its arrows.
                    Placement.Cancel();
                    var hb = Game.State.buildings.Find(x => x.kind == val);
                    if (hb != null) { var q = Cam.WorldToScreenPoint(Ghost.Ground(hb.pos)); ScriptedInput = new UiInput { mouse = new Vector2(q.x, q.y) }; keepHeld = true; }
                    Debug.Log("ui shot: hover " + val + " -> " + (hb != null ? hb.id.ToString() : "none"));
                }
                else if (key == "edit" && val != null)
                {
                    // Select the first building of that kind, press E, move the ghost 4 m east, turn it once.
                    Placement.Cancel();
                    var eb = Game.State.buildings.Find(x => x.kind == val);
                    if (eb != null)
                    {
                        selection.Select(eb.id, false);
                        var q0 = Cam.WorldToScreenPoint(Ghost.Ground(eb.pos + new Vector2(4, 0)));
                        ScriptedInput = new UiInput { mouse = new Vector2(q0.x, q0.y), edit = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = new Vector2(q0.x, q0.y), rotate = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = new Vector2(q0.x, q0.y) }; yield return new WaitForSecondsRealtime(0.5f);
                        Debug.Log("ui shot: edit " + val + " id " + eb.id + ", in hand " + Placement.MovingId + ", rotation " + Placement.Rotation + ", hint: " + Placement.CursorText);
                        keepHeld = true;
                    }
                }
                else if (key == "neartower")
                {
                    // An arrow tower 3 m east of the hero, for the hero panel's "10 wood = 100 arrows".
                    var at3 = PlacementTool.SnapBuilding(Game.State.hero.pos + new Vector2(3, 0), Catalog.Row("arrow_tower")?.size ?? 2f);
                    Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = at3, rotation = 0 }, r => Debug.Log("ui shot: tower by the hero -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: hero columns: " + Game.State.hero.stackCount + " " + Game.State.hero.stackItem);
                }
                else if (key == "walk" && val != null)
                {
                    // A right click at that screen spot (fractions), as the mouse would: a walk order.
                    var xy = val.Split(',');
                    var m = new Vector2(Screen.width * float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), Screen.height * float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
                    ScriptedInput = new UiInput { mouse = m, rightDown = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = m }; yield return new WaitForSecondsRealtime(1f);
                    var h = Game.State.hero;
                    Debug.Log("ui shot: walk order, hero at " + h.pos + ", will stop at " + (h.hasMoveTo ? h.moveTo.ToString() : "unknown") + ", marker at " + hero.MoveMarker);
                    keepHeld = true;
                }
                else if (key == "beltpath")
                {
                    // Belts piece by piece through the real UI path, the last one held for the picture:
                    //   beltpath=s      a drag shaped like an S          beltpath=u      a U turn
                    //   beltpath=round  a drag round an arrow tower      beltpath=comb   into a combiner from north and south
                    //   beltpath=clicks five single clicks: east, east, a quarter turn north, north, east
                    Send(new DebugGive { item = "wood", count = 300 }); Send(new DebugGive { item = "stone", count = 200 }); Send(new DebugGive { item = "iron", count = 50 });
                    Send(new DebugRevealAll { on = true });   // the test spot may be in the fog
                    yield return new WaitForSecondsRealtime(0.5f);
                    var O = PlacementTool.SnapPoint(Game.State.hearthfire.pos + new Vector2(-6, -24));
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    System.Collections.IEnumerator Drag(Vector2[] way, bool release)
                    {
                        ScriptedInput = new UiInput { mouse = Scr(O + way[0]), leftDown = true, leftHeld = true }; yield return null;
                        for (int w = 1; w < way.Length; w++)
                        {
                            var a = O + way[w - 1]; var b = O + way[w];
                            int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.4f));
                            for (int k = 1; k <= n; k++) { ScriptedInput = new UiInput { mouse = Scr(Vector2.Lerp(a, b, k / (float)n)), leftHeld = true }; yield return null; }
                        }
                        for (int k = 0; k < 10; k++) { ScriptedInput = new UiInput { mouse = Scr(O + way[way.Length - 1]), leftHeld = true }; yield return new WaitForSecondsRealtime(0.1f); }
                        Debug.Log("ui shot: belt path " + val + ": " + Placement.LineInfo + "; hint: " + Placement.CursorText);
                        if (release)
                        {
                            ScriptedInput = new UiInput { mouse = Scr(O + way[way.Length - 1]), leftUp = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = Scr(O + way[way.Length - 1]) }; yield return new WaitForSecondsRealtime(1f);
                        }
                    }
                    if (val == "round" || val == "comb")
                    {
                        string kind = val == "round" ? "arrow_tower" : "combiner";
                        var bAt = PlacementTool.SnapBuilding(O + new Vector2(4, 0), Catalog.Row(kind)?.size ?? 2f);
                        Game.Send(new PlaceBuilding { kind = kind, pos = bAt, rotation = 0 }, r => Debug.Log("ui shot: " + kind + " at " + bAt + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(1f);
                    }
                    // Bring the spot to the middle of the screen: the game's camera through its hook,
                    // the test scene's camera moved by hand.
                    var look = O + new Vector2(2, 0);
                    if (OnMinimapGo != null) { OnMinimapGo(look); yield return new WaitForSecondsRealtime(1.5f); }
                    else
                    {
                        var ray = Cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));
                        if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float dist))
                        {
                            var mid = ray.GetPoint(dist);
                            Cam.transform.position += new Vector3(look.x - mid.x, 0, look.y - mid.z);
                        }
                        yield return null;
                    }
                    PickTool("belt");
                    yield return null;
                    if (val == "s") yield return Drag(new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 4), new Vector2(8, 4) }, false);
                    else if (val == "detour")
                    {
                        // Start, a right click at a waypoint north of the line, then the end east: start, waypoint, end.
                        ScriptedInput = new UiInput { mouse = Scr(O), leftDown = true, leftHeld = true }; yield return null;
                        for (int k = 1; k <= 10; k++) { ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(0.4f * k, 0.5f * k)), leftHeld = true }; yield return null; }
                        ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(4, 5)), leftHeld = true, rightDown = true }; yield return null;
                        for (int k = 0; k < 10; k++) { ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(9, 0)), leftHeld = true }; yield return new WaitForSecondsRealtime(0.1f); }
                        Debug.Log("ui shot: belt path detour: " + Placement.LineInfo + "; hint: " + Placement.CursorText);
                    }
                    else if (val == "retreat")
                    {
                        // Out 5 tiles east and back to 2, still held: the road is 2 tiles and nothing is laid yet.
                        int before = Game.State.belts.Count;
                        yield return Drag(new[] { new Vector2(0, 0), new Vector2(10, 0), new Vector2(4, 0) }, false);
                        Debug.Log("ui shot: retreat, belts before " + before + ", while held " + Game.State.belts.Count);
                    }
                    else if (val == "u") yield return Drag(new[] { new Vector2(0, 0), new Vector2(6, 0), new Vector2(6, 4), new Vector2(0, 4) }, false);
                    else if (val == "round") yield return Drag(new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 3), new Vector2(6, 3), new Vector2(6, 0), new Vector2(9, 0) }, false);
                    else if (val == "comb")
                    {
                        yield return Drag(new[] { new Vector2(0, 4), new Vector2(4, 4), new Vector2(4, 1.4f) }, true);
                        Debug.Log("ui shot: belts after the first " + Game.State.belts.Count);
                        yield return Drag(new[] { new Vector2(0, -4), new Vector2(4, -4), new Vector2(4, -1.4f) }, false);
                    }
                    else if (val == "clicks")
                    {
                        ScriptedInput = new UiInput { mouse = Scr(O), rotate = true }; yield return null;
                        foreach (var c in new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 2), new Vector2(2, 4), new Vector2(4, 4) })
                        {
                            var m = Scr(O + c);
                            ScriptedInput = new UiInput { mouse = m, leftDown = true, leftHeld = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m, leftUp = true }; yield return null;
                            ScriptedInput = new UiInput { mouse = m }; yield return new WaitForSecondsRealtime(0.8f);
                            Debug.Log("ui shot: click at " + (O + c) + ": " + Placement.LineInfo + "; belts now " + Game.State.belts.Count);
                        }
                        ScriptedInput = new UiInput { mouse = Scr(O + new Vector2(4, 2)) };
                    }
                    keepHeld = true;
                }
                else if (key == "beltend")
                {
                    // The belt tool dragged by the real UI path and held, for the picture:
                    //   beltend=tower  end on the tile west of a tower: the last tile must feed it
                    //   beltend=forka  two forks side by side, the cursor on the first (forkb: the second): the end glues to that one
                    //   beltend=round  a wall between a camp and a tower: the game's road round it, green
                    Send(new DebugGive { item = "wood", count = 300 }); Send(new DebugGive { item = "stone", count = 200 }); Send(new DebugGive { item = "iron", count = 50 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var bs = Game.State; var fire = bs.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    float tSize = Catalog.Row("arrow_tower")?.size ?? 2f;
                    Vector2 from, to;
                    if (val == "forka" || val == "forkb")
                    {
                        var f0 = PlacementTool.SnapPoint(fire + new Vector2(-12, -7));
                        var bc = new PlaceBelt(); bc.points.Add(f0); bc.points.Add(f0 + new Vector2(8, 0));
                        Game.Send(bc, r => Debug.Log("ui shot: belt for the forks -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(0.8f);
                        foreach (var dx in new[] { 2f, 4f })
                        {
                            var at2 = PlacementTool.SnapPoint(f0 + new Vector2(dx, 0));
                            Game.Send(new PlaceSplitter { pos = at2, rotation = 0 }, r => Debug.Log("ui shot: fork at " + at2 + " -> ok " + r.ok + " " + r.reason));
                            yield return new WaitForSecondsRealtime(0.8f);
                        }
                        var forks = bs.buildings.FindAll(b => b.kind == "splitter");
                        forks.Sort((x, y) => x.pos.x.CompareTo(y.pos.x));
                        foreach (var b in forks) Debug.Log("ui shot: fork id " + b.id + " at " + b.pos);
                        var aim = forks.Count == 0 ? f0 : forks[val == "forka" ? 0 : forks.Count - 1].pos;
                        from = PlacementTool.SnapPoint(aim + new Vector2(0, 6)); to = aim + new Vector2(0.2f, 0.3f);
                    }
                    else
                    {
                        var towerAt = PlacementTool.SnapBuilding(fire + new Vector2(9, 5), tSize);
                        Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = towerAt, rotation = 0 }, r => Debug.Log("ui shot: tower at " + towerAt + " -> ok " + r.ok + " " + r.reason));
                        yield return new WaitForSecondsRealtime(0.8f);
                        var westSocket = towerAt + new Vector2(-tSize / 2f, 0);
                        to = westSocket + new Vector2(-0.8f, 0.3f);
                        from = PlacementTool.SnapPoint(towerAt + new Vector2(-8, 4));
                        if (val == "round")
                        {
                            // A forge west of the tower gives out east and west; a wall in between.
                            var forgeAt = PlacementTool.SnapBuilding(towerAt + new Vector2(-9, 0), Catalog.Row("forge")?.size ?? 2f);
                            Game.Send(new PlaceBuilding { kind = "forge", pos = forgeAt, rotation = 0 }, r => Debug.Log("ui shot: forge at " + forgeAt + " -> ok " + r.ok + " " + r.reason));
                            var wall = new PlaceWall { kind = "palisade" };
                            wall.points.Add(PlacementTool.SnapPoint(towerAt + new Vector2(-4, -3))); wall.points.Add(PlacementTool.SnapPoint(towerAt + new Vector2(-4, 3)));
                            wall.from = wall.points[0]; wall.to = wall.points[1];
                            Game.Send(wall, r => Debug.Log("ui shot: wall between -> ok " + r.ok + " " + r.reason));
                            yield return new WaitForSecondsRealtime(1f);
                            var fg = bs.buildings.Find(x => x.kind == "forge" && (x.pos - forgeAt).sqrMagnitude < 1f);
                            from = fg != null ? fg.pos + new Vector2((Catalog.Row("forge")?.size ?? 2f) / 2f + 0.3f, 0) : forgeAt;
                        }
                    }
                    PickTool("belt");
                    ScriptedInput = new UiInput { mouse = Scr(from), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(from + (to - from).normalized * 1.5f), leftHeld = true }; yield return null;
                    for (int k = 0; k < 30; k++) { ScriptedInput = new UiInput { mouse = Scr(to), leftHeld = true }; yield return new WaitForSecondsRealtime(0.1f); }
                    Debug.Log("ui shot: belt line " + Placement.LineInfo + "; hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "stampbox" && val != null)
                {
                    // stampbox=box: the Copy box held over a belt and a tower. stampbox=ghost: let go and
                    // carry the stamp to fresh ground, held for the picture, every piece green or red.
                    Send(new DebugGive { item = "wood", count = 300 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var boxAt = PlacementTool.SnapPoint(fire + new Vector2(-10, -6));
                    var line = new PlaceBelt(); line.points.Add(boxAt + new Vector2(-4, 0)); line.points.Add(boxAt + new Vector2(4, 0));
                    Game.Send(line, r => Debug.Log("ui shot: belt -> ok " + r.ok + " " + r.reason));
                    Game.Send(new PlaceBuilding { kind = "arrow_tower", pos = boxAt + new Vector2(0, 2), rotation = 0 }, r => Debug.Log("ui shot: tower -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1.5f);
                    PickTool("stamp");
                    var boxTo = boxAt + new Vector2(6, 6);
                    ScriptedInput = new UiInput { mouse = Scr(boxAt + new Vector2(-6, -2)), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(boxTo), leftHeld = true }; yield return new WaitForSecondsRealtime(0.5f);
                    if (val == "ghost" || val == "lay")
                    {
                        ScriptedInput = new UiInput { mouse = Scr(boxTo), leftUp = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = Scr(boxAt + new Vector2(0, 12)) }; yield return new WaitForSecondsRealtime(1f);
                    }
                    if (val == "lay")
                    {
                        // A real click lays it, then the mouse moves away so the laid pieces show.
                        int beltsBefore = Game.State.belts.Count, towersBefore = Game.State.buildings.Count;
                        var drop = Scr(boxAt + new Vector2(0, 12));
                        ScriptedInput = new UiInput { mouse = drop, leftDown = true, leftHeld = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = drop, leftUp = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = Scr(boxAt + new Vector2(10, 20)) }; yield return new WaitForSecondsRealtime(1.5f);
                        Debug.Log("ui shot: stamp laid, belts " + beltsBefore + " -> " + Game.State.belts.Count + ", buildings " + towersBefore + " -> " + Game.State.buildings.Count);
                    }
                    Debug.Log("ui shot: stamp " + val + ", hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "wallshort")
                {
                    // A wall line longer than the wood: the green edges are laid, the red skipped.
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    Send(new DebugGive { item = "wood", count = 12 - Game.State.Pile("wood") });
                    yield return new WaitForSecondsRealtime(0.5f);
                    PickTool("palisade");
                    var wa = fire + new Vector2(-8, 8); var wb = fire + new Vector2(8, 8);
                    ScriptedInput = new UiInput { mouse = Scr(wa), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(wa + new Vector2(2, 0)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(wb), leftHeld = true }; yield return new WaitForSecondsRealtime(1.5f);
                    Debug.Log("ui shot: wall short of wood, hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "beltflank")
                {
                    // A belt dragged to end against the side of a running belt: the ghost says it stops there.
                    Send(new DebugGive { item = "wood", count = 100 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var mid = PlacementTool.SnapPoint(fire + new Vector2(-10, -6));
                    var running = new PlaceBelt(); running.points.Add(mid + new Vector2(-4, 0)); running.points.Add(mid + new Vector2(4, 0));
                    Game.Send(running, r => Debug.Log("ui shot: belt -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(1f);
                    PickTool("belt");
                    var top = mid + new Vector2(0, 8); var end = mid + new Vector2(0, 2);
                    ScriptedInput = new UiInput { mouse = Scr(top), leftDown = true, leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(top + new Vector2(0, -2)), leftHeld = true }; yield return null;
                    ScriptedInput = new UiInput { mouse = Scr(end), leftHeld = true }; yield return new WaitForSecondsRealtime(1.5f);
                    Debug.Log("ui shot: belt against a belt, hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "gateghost")
                {
                    // gateghost=plain or turned: the gate ghost held off centre: one tile edge, corner to corner.
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var spot = PlacementTool.SnapPoint(fire + new Vector2(6, 6)) + new Vector2(0.4f, 0.8f);
                    PickTool("gate");
                    ScriptedInput = new UiInput { mouse = Scr(spot) }; yield return null;
                    if (val == "turned") { ScriptedInput = new UiInput { mouse = Scr(spot), rotate = true }; yield return null; ScriptedInput = new UiInput { mouse = Scr(spot) }; }
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: gate ghost, hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "forkghost" && val != null)
                {
                    // forkghost=belt, entrance, exit or row: the fork ghost held there for the picture.
                    Send(new DebugGive { item = "wood", count = 1000 }); Send(new DebugGive { item = "iron", count = 1000 }); Send(new DebugGive { item = "stone", count = 1000 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fire = Game.State.hearthfire.pos;
                    Vector2 Scr(Vector2 w) { var q = Cam.WorldToScreenPoint(Ghost.Ground(w)); return new Vector2(q.x, q.y); }
                    var spot = PlacementTool.SnapPoint(fire + new Vector2(-10, -6));
                    string ghostKind = "splitter";
                    if (val == "belt" || val == "row")
                    {
                        var bc = new PlaceBelt(); bc.points.Add(spot + new Vector2(-4, 0)); bc.points.Add(spot + new Vector2(4, 0));
                        Game.Send(bc, r => Debug.Log("ui shot: belt -> ok " + r.ok + " " + r.reason));
                    }
                    else
                    {
                        string kind = val == "entrance" ? "arrow_tower" : "forge";   // a forge gives on its west side, level 2 or more
                        var bAt = PlacementTool.SnapBuilding(fire + new Vector2(9, 5), Catalog.Row(kind)?.size ?? 2f);
                        // The first spot with its tile and the one west of it empty: equilibrium is crowded.
                        for (int tries = 0; tries < 40; tries++)
                        {
                            var free = Game.State;
                            if (Picked.At(free, bAt, Catalog, false).kind == Picked.Kind.None && Picked.At(free, bAt + new Vector2(-2, 0), Catalog, false).kind == Picked.Kind.None) break;
                            bAt += new Vector2(0, tries % 2 == 0 ? 2 : -2) * (tries + 1);
                        }
                        Game.Send(new PlaceBuilding { kind = kind, pos = bAt, rotation = 0 }, r => Debug.Log("ui shot: building -> ok " + r.ok + " " + r.reason));
                        // Where a player would hover: the tile touching its west side, off centre.
                        spot = bAt + new Vector2(-(Catalog.Row(kind)?.size ?? 2f) / 2f - 0.9f, 0);
                    }
                    yield return new WaitForSecondsRealtime(1.5f);
                    PickTool(ghostKind);
                    ScriptedInput = new UiInput { mouse = Scr(spot) }; yield return null;
                    if (val == "row")
                    {
                        ScriptedInput = new UiInput { mouse = Scr(spot), leftDown = true, leftHeld = true }; yield return null;
                        ScriptedInput = new UiInput { mouse = Scr(spot + new Vector2(0, 8)), leftHeld = true };
                    }
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("ui shot: fork ghost at " + spot + ", hint: " + Placement.CursorText);
                    keepHeld = true;
                }
                else if (key == "fork")
                {
                    // A belt fork dropped in the middle of a fresh belt, then taken down by its own id.
                    Send(new DebugGive { item = "wood", count = 100 }); Send(new DebugGive { item = "iron", count = 20 });
                    yield return new WaitForSecondsRealtime(0.5f);
                    var f0 = PlacementTool.SnapPoint(Game.State.hearthfire.pos + new Vector2(-10, -6));
                    var bc = new PlaceBelt(); bc.points.Add(f0); bc.points.Add(f0 + new Vector2(8, 0));
                    Game.Send(bc, r => Debug.Log("ui shot: belt for the fork -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(0.8f);
                    var forkAt = PlacementTool.SnapPoint(f0 + new Vector2(4, 0));
                    Game.Send(new PlaceSplitter { pos = forkAt, rotation = 0 }, r => Debug.Log("ui shot: fork at " + forkAt + " -> ok " + r.ok + " " + r.reason));
                    yield return new WaitForSecondsRealtime(0.8f);
                    var fk = Game.State.buildings.Find(x => x.kind == "splitter");
                    var under = Picked.At(Game.State, forkAt, Catalog, false);
                    Debug.Log("ui shot: fork in state " + (fk != null ? fk.id.ToString() : "none") + "; picked under it: " + under.kind + " id " + under.id);
                    if (fk != null) Game.Send(new Remove { id = fk.id }, r => Debug.Log("ui shot: Remove fork " + fk.id + " -> ok " + r.ok + " " + r.reason + " belts now " + Game.State.belts.Count));
                }
                else if (key == "wave" && val != null)
                {
                    // wave=3: every night's waves three times as big, through the same command as the admin slider.
                    Send(new DebugWaveMultiplier { multiplier = float.Parse(val, System.Globalization.CultureInfo.InvariantCulture) });
                    yield return new WaitForSecondsRealtime(0.5f);
                    Debug.Log("ui shot: wave size now " + Game.State.waveMultiplier);
                }
                else if (key == "rate" && val != null)
                {
                    var kr = val.Split(',');
                    Send(new DebugSetSpawnRate { kind = kr[0], perMinute = float.Parse(kr[1], System.Globalization.CultureInfo.InvariantCulture) });
                }
                else if (key == "select") { var b = Game.State.buildings.Find(x => x.kind == val); if (b != null) selection.Select(b.id, false); }
                else if (key == "at" && val != null)
                {
                    var xy = val.Split(',');
                    at = new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            if (!keepHeld && steps.Exists(x => x.StartsWith("tool=") || x.StartsWith("at=")))
                ScriptedInput = new UiInput { mouse = new Vector2(Screen.width * at.x, Screen.height * at.y) };
            float rest = Mathf.Max(0.5f, wait - Mathf.Min(2f, wait / 2f));
            if (steps.Contains("takebelt"))
            {
                // Reproduce "a full belt cannot be taken down": the dismantle tool on a middle piece of
                // the busiest-looking run, with the id sent and the game's exact answers in the log.
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, rest - 3f));
                rest = 3f;
                var bs = Game.State.belts;
                Debug.Log("ui shot: belts in state " + bs.Count);
                if (bs.Count > 0)
                {
                    var piece = bs[bs.Count / 2];
                    var mid = (piece.from + piece.to) / 2f;
                    PickTool("dismantle");
                    var sp = Cam.WorldToScreenPoint(Ghost.Ground(mid));
                    ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
                    yield return null; yield return null;
                    var hit = Picked.At(Game.State, mid, Catalog, false);
                    Debug.Log("ui shot: belt piece id " + piece.id + " from " + piece.from + " to " + piece.to + "; picked under it: " + hit.kind + " id " + hit.id);
                    bool known = Game.TryCheck(new Remove { id = piece.id }, out var chk);
                    Debug.Log("ui shot: check Remove " + piece.id + " -> known " + known + " ok " + chk.ok + " reason " + chk.reason);
                    if (steps.Contains("wholerun"))
                    {
                        int before = bs.Count;
                        Game.Send(new RemoveBeltRun { id = piece.id }, r =>
                        {
                            var refund = new System.Text.StringBuilder();
                            if (r.refund != null) foreach (var kv in r.refund) refund.Append(kv.Value).Append(' ').Append(kv.Key).Append(' ');
                            Debug.Log("ui shot: RemoveBeltRun " + piece.id + " answered ok " + r.ok + " reason " + r.reason + " refund " + refund + "; belts before " + before);
                        });
                    }
                    else
                        Game.Send(new Remove { id = piece.id }, r => Debug.Log("ui shot: Remove " + piece.id + " answered ok " + r.ok + " reason " + r.reason));
                }
            }
            if (steps.Contains("worstwall"))
            {
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, rest - 2f));
                rest = 2f;
                UiWall worst = null;
                foreach (var w in Game.State.walls)
                    if (!w.unbreakable && w.maxHp > 0 && (worst == null || w.hp / w.maxHp < worst.hp / worst.maxHp)) worst = w;
                if (worst != null)
                {
                    selection.Select(worst.id, false);
                    var mid = (worst.from + worst.to) / 2f;
                    var sp = Cam.WorldToScreenPoint(Ghost.Ground(mid));
                    ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
                    Debug.Log("ui shot: worst wall " + worst.id + " " + worst.kind + " hp " + worst.hp + " of " + worst.maxHp);
                    if (steps.Contains("mendworst")) Send(new HeroUnload { targetId = worst.id }, mid);
                }
            }
            yield return new WaitForSecondsRealtime(rest);
            if (steps.Contains("takebelt")) Debug.Log("ui shot: belts in state at the picture " + Game.State.belts.Count);
            if (steps.Contains("findhero")) { FindHero(); yield return new WaitForSecondsRealtime(1.5f); }
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("ui screenshot saved: " + path);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        void Build()
        {
            UiKit.OnAnyClick = () => Sound("click");
            canvas = gameObject.GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            if (gameObject.GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
                es.transform.SetParent(transform, false);
            }

            marks = new Ghost("SelectionMarks");
            Placement = new PlacementTool(Catalog);
            Placement.OnApplied = Applied;
            Placement.OnStampDone = Say;
            overlay = new WorldOverlay(canvas, Catalog);
            IsTouch = ForceTouch || WantsTouch();
            // Phone: a smaller reference makes every panel bigger, so even the small buttons
            // (28 units) come out near 60 pixels on a 3x landscape iPhone.
            if (IsTouch) scaler.referenceResolution = new Vector2(1100, 620);
            safeRoot = UiKit.Rect("Safe", transform).Fill();
            top = new TopStrip(safeRoot, Catalog, speed => Send(new SetSpeed { speed = speed }), () => admin.Toggle());
            bar = new BuildBar(safeRoot, Catalog, PickRow, IsTouch);
            builtRing = Catalog.maxRing;
            selection = new SelectionPanel(safeRoot, Catalog, bar.Root.sizeDelta.y + 14f,
                rule => Send(new SetTargetRule { id = selection.SelectedId, rule = rule }),
                () => { var b = Game.State.buildings.Find(x => x.id == selection.SelectedId); Send(new Remove { id = selection.SelectedId }, b != null ? b.pos : (Vector2?)null); },
                () => Send(new GrowHearthfire(), Game.State.hearthfire.pos),
                () => { var b = Game.State.buildings.Find(x => x.id == selection.SelectedId); if (b != null) Send(new Rebuild { id = b.id }, b.pos); });
            hero = new HeroControls(safeRoot, canvas, Catalog, bar.Root.sizeDelta.y + 14f, (cmd, at) => Send(cmd, at));
            selection.Check = cmd => Game.TryCheck(cmd, out var r) && r.reason != "unchecked" ? r : (UiResult?)null;
            admin = new AdminPanel(safeRoot, Catalog, 50f, bar.Root.sizeDelta.y + 14f, () => Game.State,
                cmd => Game.Send(cmd, r => admin.ShowResult(cmd, r)), RestartWith, IsTouch);
            admin.RestartAtRing = ring => RestartWith(Game.State.mapId ?? "first", ring);
            admin.game = Game;
            stamps = new StampPanel(safeRoot, Placement);
            top.OnMusic = () => Game.SetMusicOn(!Game.IsMusicOn);
            top.OnSounds = () => Game.SetSoundsOn(!Game.IsSoundsOn);
            tutorial = new TutorialCard(safeRoot, stripHeight + 22f, IsTouch);
            menu = new StartMenu(safeRoot, IsTouch, mode =>
            {
                banners.SetRestarting(true);
                Game.StartGame(mode, () => { menu.Close(); NewRunReady(); });
            }, stop =>
            {
                if (stop) { speedBeforeMenu = Game.State.clock.speed; Send(new SetSpeed { speed = 0 }); }
                else Send(new SetSpeed { speed = speedBeforeMenu });
            });
            top.OnMenu = () => menu.Ask();
            tutorial.OnSkip = () => Send(new SkipTutorial());
            tutorial.OnRealGame = () => Send(new StartRealGame());
            tutorial.BarButton = kind => bar.ButtonOnScreen(kind);
            tutorial.WorldToScreen = p => { var q = Cam.WorldToScreenPoint(Ghost.Ground(p)); return new Vector2(q.x, q.y); };
            banners = new Banners(safeRoot, Catalog);
            banners.OnPlayAgain = PlayAgain;
            cursor = new CursorLabel(canvas);
            hoverCard = new BuildingCard(safeRoot, Catalog, "HoverCard");
            hoverCard.Root.anchorMin = hoverCard.Root.anchorMax = hoverCard.Root.pivot = Vector2.zero;
            selection.OnEdit = EditSelected;
            selection.OnUpgrade = id => { var ub = Game.State.buildings.Find(x => x.id == id); Send(new UpgradeBuilding { id = id }, ub != null ? ub.pos : (Vector2?)null); };
            hints = new Hints(safeRoot, bar.Root.sizeDelta.y + 150f);
            minimap = new Minimap(safeRoot, Catalog, 180f, new Vector2(-8, bar.Root.sizeDelta.y + 14f));
            minimap.OnGo = p => OnMinimapGo?.Invoke(p);
            minimap.OnFindHero = FindHero;
            if (IsTouch)
            {
                // Phone: the stick and Act own the bottom corners, so the hero and selection
                // panels move to the top left, the bar becomes a drawer above the Build button.
                touch = new TouchLayout(safeRoot, Catalog, this);
                touch.OnEmptyTap = () => { selection.Clear(); hero.CloseLoadMenu(); };
                float stripH = top.UseTwoRows();
                stripHeight = stripH;
                banners.BelowStrip(stripH);
                admin.BelowStrip(stripH);
                admin.TouchWords();
                hero.Panel.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -stripH - 8), hero.Panel.sizeDelta);
                selection.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -stripH - 8), selection.Root.sizeDelta);
                bar.Root.anchoredPosition = new Vector2(0, 130);
                hero.TouchWords();
                hero.BigButtons();
                hero.Compact();
                hints.Touch = true;
                // Phone: smaller, above the round buttons on the right.
                minimap.Place(new Vector2(-8, 200f), 120f);
                Placement.ConfirmMode = true;
            }
        }

        public void PickTool(string kind) { var r = Catalog.Row(kind); if (r != null) PickRow(r); }
        public void Select(int id, bool isUnit = false) => selection.Select(id, isUnit);
        public void ForceTooltip(string kind) => bar.ForceTooltip(kind);
        public void OpenLoadMenu(int storehouseId, Vector2 pos) => hero.OpenLoadMenu(storehouseId, pos);
        public void CloseLoadMenu() => hero.CloseLoadMenu();
        public void PressPlayAgain() => PlayAgain();
        public void ToggleAdmin() => admin.Toggle();

        // For the bridge: a short text that rises over a spot on the ground, like a damage number
        // from a BuildingDamaged event. Goes through the fog test like every other sign.
        public void Float(string text, Vector2 simPos, Color color) => overlay?.Float(text, simPos, color);

        // Play again: ask the game for a new run, show "Restarting" until it answers, then clear
        // everything the UI remembers about the old run.
        void PlayAgain() => RestartWith(null);

        // Play again (mapId null: same map) or the admin panel's map buttons.
        public void RestartWith(string mapId) => RestartWith(mapId, -1);

        // A new run has started: clear everything the UI remembers about the old one.
        void NewRunReady()
        {
            Placement.Cancel();
            selection.Clear();
            hero.CloseLoadMenu();
            seenPhase = (UiPhase)(-1);
            speedBeforePause = 1;
            banners.ResetRun();
            top.ResetRun();
            admin.ResetRun();
            OnPlayAgain?.Invoke();
        }

        // ring -1 keeps the map's own ring.
        public void RestartWith(string mapId, int ring)
        {
            banners.SetRestarting(true);
            System.Action done = NewRunReady;
            if (mapId == null) Game.Restart(done);
            else if (ring >= 0) Game.RestartOnMapAtRing(mapId, ring, done);
            else Game.RestartOnMap(mapId, done);
        }

        void PickRow(BarRow row)
        {
            touch?.Close();
            Placement.Pick(row);
            selection.Clear();
        }

        // Sends without waiting; the answer floats over the spot when it comes back.
        void Send(UiCommand cmd, Vector2? at = null)
        {
            Game.Send(cmd, r => { if (at.HasValue) Applied(cmd, r, at.Value); });
        }

        void Applied(UiCommand cmd, UiResult r, Vector2 at)
        {
            if (!r.ok) { overlay.Float(Catalog.ReasonText(r.reason), at, UiKit.Bad); Sound("refused", at); return; }
            if (cmd is GrowHearthfire) { overlay.Float("Level up", at, UiKit.Gem); return; }
            if (cmd is Rebuild) { overlay.Float("Rebuilt", at, UiKit.Good); return; }
            if (cmd is PlaceBuilding || cmd is PlaceBelt || cmd is PlaceWall || cmd is PlaceSplitter) Sound("place", at);
            if (cmd is Remove || cmd is RemoveBeltRun)
            {
                Sound("dismantle", at);
                var sb = new StringBuilder();
                if (r.refund != null) foreach (var kv in r.refund) { if (sb.Length > 0) sb.Append("  "); sb.Append('+').Append(kv.Value).Append(' ').Append(Catalog.ItemName(kv.Key)); }
                overlay.Float(sb.Length > 0 ? sb.ToString() : "taken down", at, UiKit.Good);
                if (selection.SelectedId != 0 && cmd is Remove rm && rm.id == selection.SelectedId) selection.Clear();
            }
        }

        Camera Cam => worldCamera != null ? worldCamera : Camera.main;

        public Camera WorldCamera => Cam;
        public float UiScale => canvas.scaleFactor;
        public Vector2? GroundAt(Vector2 screen) => GroundUnder(screen);

        // Phones: how many pixels above the finger (below it near the top) the zoomed window sits.
        public float LoupeLift(Vector2 finger)
        {
            float k = UiScale, half = Loupe.Points / 2f;
            const float captionRoom = 34f;
            return PickLift.Lift(finger.y, (half + Loupe.FingerGap) * k, Screen.height, (stripHeight + 8f + half + captionRoom) * k, (half + 8f + captionRoom) * k);
        }

        Vector2? GroundUnder(Vector2 mouse)
        {
            var cam = Cam;
            if (cam == null) return null;
            var ray = cam.ScreenPointToRay(mouse);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float d)) return null;
            var p = ray.GetPoint(d);
            return new Vector2(p.x, p.z);
        }

        void Update()
        {
            if (Game == null || canvas == null) return;
            var s = Game.State;
            FitSafeArea();
            PortraitSign();
            if (Catalog.maxRing != builtRing || Catalog.loadedVersion != builtLoaded) { builtLoaded = Catalog.loadedVersion; RebuildForRing(); }
            // The bar lists what the core has unlocked: a level up adds rows and keeps the tool in hand.
            // First Night: each step says what the bar shows, and the sim asks for the real game at the end.
            var tut = Game.State.tutorial;
            string stepBar = tut.active ? "step:" + string.Join(",", tut.bar) : "";
            if (stepBar != builtStepBar)
            {
                builtStepBar = stepBar;
                Catalog.stepBar = tut.active ? tut.bar : null;
                RebuildForRing(true);
            }
            int coreLevel = Game.State.hearthfire.level;
            if (coreLevel != Catalog.coreLevel) { bool up = coreLevel > Catalog.coreLevel; Catalog.coreLevel = coreLevel; RebuildForRing(up); }
            if (menu != null && menu.Open) { hints.Hide(); menu.Keys(); return; }
            var input = ScriptedInput ?? UiInput.FromMouse();
            // Escape with nothing to let go of: leave for the menu. Read now, before the tools let go.
            bool escapeToMenu = input.cancel && !Placement.Active && selection.SelectedId == 0 && !hero.LoadMenuOpen && !admin.Open && !(touch != null && touch.DrawerOpen);
            if (touch != null && ScriptedInput == null)
                input = touch.Shape(input, s, Placement, id => selection.Select(id, s.units != null && System.Array.Exists(s.units, u => u.id == id && id != 0)),
                    p => { var g = GroundUnder(p); return g == null ? default : Picked.At(s, g.Value, Catalog, true); });
            var ground = GroundUnder(input.mouse);
            bool ended = s.result != UiRunResult.Playing;

            // Space pauses and comes back to the speed before; 1, 2, 3 pick a speed.
            if (!ended && input.pause) Send(new SetSpeed { speed = s.clock.speed > 0 ? 0 : Mathf.Max(1, speedBeforePause) });
            if (s.clock.speed > 0) speedBeforePause = s.clock.speed;
            // 1 to 3 are the speeds, except in build mode, where the numbers pick the towers.
            if (!ended && input.speedKey > 0 && !BuildMode) Send(new SetSpeed { speed = input.speedKey });
            if (BuildMode) input.load = false;   // Enter confirms a line there; it opens the load menu only outside it
            // A bar key picks its button when the bar is there (always with a mouse, the drawer open on a phone).
            if (escapeToMenu) menu.Ask();
            if (!ended && input.undo) UndoLast();
            if (!ended && input.copy) PickTool("stamp");
            if (!ended && ScriptedInput == null && !UiInput.CommandHeld && (touch == null || touch.DrawerOpen))
            {
                var keyed = bar.KeyPressed(BuildMode);
                if (keyed != null) PickRow(keyed);
            }
            if (Input.GetKeyDown(KeyCode.F12)) SaveScreenshot();
            ToastFrame();
            if (input.admin) admin.Toggle();

            if (s.clock.phase != seenPhase) { seenPhase = s.clock.phase; phaseLength = Mathf.Max(1f, s.clock.secondsLeftInPhase); }

            string cursorText = null; Color cursorColor = UiKit.Text;
            hoverBuilding = null; hoverQuiet = null;
            if (!ended && Placement.Active)
            {
                Placement.Update(input, ground, Game);
                cursorText = Placement.CursorText; cursorColor = Placement.CursorColor;
            }
            else if (!ended) WorldClicks(input, ground, s, ref cursorText);
            if (ended && Placement.Active) Placement.Cancel();
            bar.Active = Placement.Row;

            hero.AllowWalkClick = !IsTouch && !BuildMode && Input.touchCount == 0 && !(CameraPanning != null && CameraPanning());
            // Escape leaves build mode: drops the tool, or closes the drawer.
            if (input.cancel && touch != null && touch.DrawerOpen && !Placement.Active) touch.Close();
            WatchUnload(s);
            WatchHoppers(s);
            hints.Refresh(s);
            DrawMarks(s);
            DrawEnemyRoad(s);
            top.Refresh(s, phaseLength);
            top.ShowSound(Game.IsMusicOn, Game.IsSoundsOn);
            if (Time.frameCount % 30 == 0) top.ShowNight(s.clock.phase == UiPhase.Night ? "" : NightWords.Line(s.nextNight, Catalog.EnemyName));
            bar.Refresh(s);
            bar.Root.gameObject.SetActive(!bar.Empty && (touch == null || touch.DrawerOpen));
            stamps?.Refresh();
            tutorial?.Refresh(s.tutorial);
            touch?.Refresh(s, Placement, bar);
            if (touch == null)
            {
                // The bar always fits the screen's width: with many rings open it shrinks a little.
                float room = safeRoot.rect.width - 16f;
                float k = Mathf.Min(1f, room / Mathf.Max(1f, bar.Root.sizeDelta.x));
                bar.Root.localScale = new Vector3(k, k, 1);
            }
            selection.Refresh(s);
            hero.Refresh(s, Cam, selection.SelectedId == 0 && !ended);
            admin.Refresh(s, s.hearthfire.pos);
            // The admin panel uses the same corner: the minimap steps aside while it is open.
            minimap.Root.gameObject.SetActive(!admin.Open);
            if (!admin.Open) minimap.Refresh(s, Cam, IsSeen);
            overlay.IsSeen = IsSeen;
            overlay.EnemyBars = EnemyHealthBars;
            overlay.Refresh(s, Cam);
            banners.Refresh(s);
            // A finger does not hover: on touch, hints under the finger only while placing.
            if (IsTouch && !Placement.Active) cursorText = null;
            if (touch != null && touch.Aiming) { touch.Caption(cursorText, cursorColor); cursorText = null; }
            if (input.overUi && top.HoveredItem != null) { cursor.Show(top.HoveredItem + " in the pile", UiKit.Text, input.mouse); return; }
            cursor.Show(input.overUi && !Placement.Dragging ? null : cursorText, cursorColor, input.mouse);
            HoverCard(s, input);
            SocketArrows(s);
        }

        // ----- F12: a picture of the whole screen -----
        // Saved to ~/Desktop/hollowtide-shots/hollowtide-<date>-<time>.png (no spaces, so a click on the
        // path opens it), then a short "Saved" toast. Not on the web build, which has no desktop.
        Text toast;
        float toastShowAt = -1f, toastUntil = -1f;

        void SaveScreenshot()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer) return;
            try
            {
                string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "hollowtide-shots");
                System.IO.Directory.CreateDirectory(dir);
                string file = System.IO.Path.Combine(dir, "hollowtide-" + System.DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss") + ".png");
                ScreenCapture.CaptureScreenshot(file);
                Debug.Log("[ui] screenshot " + file);
                ToastFrame();
                toast.text = "Saved";
                toastShowAt = Time.unscaledTime + 0.15f;   // after the capture, so the toast is not in the picture
                toastUntil = toastShowAt + 1.5f;
            }
            catch (System.Exception e) { Debug.LogWarning("[ui] screenshot failed: " + e.Message); }
        }

        // A short word in the middle of the screen, the same place F12 says Saved.
        void Say(string words)
        {
            ToastFrame();
            toast.text = words;
            toastShowAt = Time.unscaledTime;
            toastUntil = toastShowAt + 2f;
        }

        // Takes the last placement back (Cmd Z, the Undo button on a phone).
        public void UndoLast()
        {
            int n = Placement.Undo(Game);
            Say(n == 0 ? "Nothing to undo" : n == 1 ? "Took 1 piece back" : "Took " + n + " pieces back");
        }

        void ToastFrame()
        {
            if (toast == null)
            {
                toast = UiKit.Label("toast", safeRoot, "Saved", 18, UiKit.Gold, TextAnchor.MiddleCenter, true);
                toast.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(200, 30));
                toast.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            }
            float now = Time.unscaledTime;
            bool on = now >= toastShowAt && now < toastUntil;
            toast.gameObject.SetActive(on);
            if (on) { var c = toast.color; c.a = Mathf.Clamp01((toastUntil - now) / 0.4f); toast.color = c; }
        }

        // ----- the building card over the world, socket arrows, edit mode -----
        BuildingCard hoverCard;
        UiBuilding hoverBuilding;
        string hoverQuiet;
        // Build mode: a faint dotted line on the ground from the rift to the core, to show where to wall.
        static readonly Color RoadDot = new Color(1f, 0.4f, 0.3f, 0.35f);
        Ghost roadGhost;
        readonly List<Vector2> roadDrawn = new List<Vector2>();
        readonly List<(float x, float y)> roadPoints = new List<(float x, float y)>();
        List<(float x, float y)> roadDots = new List<(float x, float y)>();

        void DrawEnemyRoad(UiState s)
        {
            bool show = BuildMode && s.enemyRoad.Count >= 2;
            if (!show && roadGhost == null) return;
            roadGhost ??= new Ghost("EnemyRoad");
            roadGhost.Begin();
            if (show)
            {
                bool same = roadDrawn.Count == s.enemyRoad.Count;
                for (int i = 0; same && i < roadDrawn.Count; i++) same = roadDrawn[i] == s.enemyRoad[i];
                if (!same)
                {
                    roadDrawn.Clear(); roadDrawn.AddRange(s.enemyRoad);
                    roadPoints.Clear();
                    foreach (var p in s.enemyRoad) roadPoints.Add((p.x, p.y));
                    roadDots = RoadDots.Along(roadPoints, PlacementTool.WorldPerTile);
                }
                foreach (var (x, y) in roadDots) roadGhost.Box(Ghost.Ground(new Vector2(x, y), 0.04f), new Vector3(0.3f, 0.08f, 0.3f), 0f, RoadDot);
            }
            roadGhost.End();
        }

        Ghost socketGhost;   // made on first use: a Ghost loads its shader, which a constructor may not
        readonly System.Collections.Generic.List<UiSocket> arrowSockets = new System.Collections.Generic.List<UiSocket>();

        // Hovering a placed building with the mouse: the same card as the bar's, with the live line
        // (health, what it eats now and how many shots are left). A finger does not hover.
        void HoverCard(UiState s, UiInput input)
        {
            if (hoverCard == null) return;
            var b = hoverBuilding;
            if (b == null || IsTouch || input.overUi || Placement.Active || (b.kind == "splitter" && !facingIds.Contains(b.id))) { hoverCard.Hide(); return; }
            var row = Catalog.Row(b.kind);
            string live = BuildingCard.LiveLine(b, row, Catalog);
            if (hoverQuiet != null && !b.wrecked) live += "\nQuiet: " + hoverQuiet;
            if (facingIds.Contains(b.id)) live += "\nNothing flows: two outputs face each other";
            hoverCard.Show(row, row != null ? row.label : b.kind, null, false, live, b.wrecked ? UiKit.Bad : UiKit.Gold);
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            var size = hoverCard.Root.sizeDelta;
            var area = safeRoot.rect.size;
            var at = new Vector2(input.mouse.x / k + 22f, input.mouse.y / k + 24f);
            at.x = Mathf.Min(at.x, area.x - size.x - 8f);
            at.y = Mathf.Min(at.y, area.y - size.y - 60f);
            hoverCard.Root.anchoredPosition = at;
        }

        // A red arrow pointing in on every side that takes, a blue arrow pointing out on every side
        // that gives: on the hovered and the selected building, and on every building while the
        // build bar has a tool in hand or the phone's drawer is open.
        void SocketArrows(UiState s)
        {
            socketGhost ??= new Ghost("SocketArrows");
            socketGhost.Begin();
            bool all = Placement.Active || (touch != null && touch.DrawerOpen);
            foreach (var b in s.buildings)
            {
                if (b.kind == "splitter" || b.wrecked) continue;
                bool show = all || b == hoverBuilding || (!selection.SelectedIsUnit && b.id == selection.SelectedId);
                if (!show || (IsSeen != null && !IsSeen(b.pos))) continue;
                var row = Catalog.Row(b.kind);
                float size = row != null ? row.size : 2f;
                if (Game.TrySockets(b.id, arrowSockets))
                    foreach (var so in arrowSockets) PlacementTool.DrawSocketOn(socketGhost, b.pos, size, so.side, so.input);
                else if (row != null)
                {
                    foreach (var side in row.inputs) PlacementTool.DrawSocketOn(socketGhost, b.pos, size, BarRow.Turned(side, b.rotation), true);
                    foreach (var side in row.outputs) PlacementTool.DrawSocketOn(socketGhost, b.pos, size, BarRow.Turned(side, b.rotation), false);
                }
            }
            // Two placed pieces whose outputs face each other: nothing can flow. Both blue arrows
            // flash red, whatever is selected, and the hover card says why.
            FindFaceOffs(s);
            var flash = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f ? new Color(1f, 0.15f, 0.1f, 0.95f) : PlacementTool.OutColor;
            foreach (var (b, angle, size) in faceOffs)
                if (IsSeen == null || IsSeen(b.pos)) PlacementTool.DrawSocketOn(socketGhost, b.pos, size, angle, false, flash);
            socketGhost.End();
        }

        // Outputs of a fork or merge that meet another building's output head on (the same point,
        // opposite directions), from the catalog's sides turned by each building's rotation.
        readonly System.Collections.Generic.List<(UiBuilding b, int angle, float size)> faceOffs = new System.Collections.Generic.List<(UiBuilding, int, float)>();
        readonly System.Collections.Generic.HashSet<int> facingIds = new System.Collections.Generic.HashSet<int>();

        void FindFaceOffs(UiState s)
        {
            faceOffs.Clear(); facingIds.Clear();
            foreach (var a in s.buildings)
            {
                if (a.wrecked || a.kind != "belt_merge") continue;   // a fork has no sides of its own
                var ra = Catalog.Row(a.kind); if (ra == null) continue;
                float sa = ra.size;
                foreach (var oa in ra.outputs)
                {
                    int angA = BarRow.Turned(oa, a.rotation);
                    var pa = a.pos + new Vector2(Mathf.Cos(angA * Mathf.Deg2Rad), Mathf.Sin(angA * Mathf.Deg2Rad)) * (sa / 2f);
                    foreach (var b in s.buildings)
                    {
                        if (b == a || b.wrecked || b.kind == "splitter" || (b.pos - a.pos).sqrMagnitude > 16f) continue;
                        var rb = Catalog.Row(b.kind); if (rb == null) continue;
                        float sb = rb.size;
                        foreach (var ob in rb.outputs)
                        {
                            int angB = BarRow.Turned(ob, b.rotation);
                            if (((angA - angB) % 360 + 360) % 360 != 180) continue;
                            var pb = b.pos + new Vector2(Mathf.Cos(angB * Mathf.Deg2Rad), Mathf.Sin(angB * Mathf.Deg2Rad)) * (sb / 2f);
                            if ((pa - pb).sqrMagnitude > 0.01f) continue;
                            faceOffs.Add((a, angA, sa)); faceOffs.Add((b, angB, sb));
                            facingIds.Add(a.id); facingIds.Add(b.id);
                        }
                    }
                }
            }
        }

        // Edit mode: the selected building comes up as a ghost (R turns it), a click drops it with
        // the game's MoveBuilding, Escape or right click puts it back where it was.
        // E picks the selected building up when one is selected and no tool is in hand; otherwise it
        // stays the camera's turn key (the camera checks this before turning).
        public bool EditKeyTaken => Placement != null && !Placement.Active && selection != null && selection.SelectedId != 0 && !selection.SelectedIsUnit;

        public void EditSelected()
        {
            if (selection.SelectedId == 0 || selection.SelectedIsUnit) return;
            var b = Game.State.buildings.Find(x => x.id == selection.SelectedId);
            if (b == null || b.wrecked) return;
            Placement.PickUp(b);
            selection.Clear();
        }

        // No tool in hand: left click selects, right click moves a barracks rally flag when one is
        // selected and otherwise drives the hero, Escape clears, hovering a tower says how well it is fed.
        void WorldClicks(UiInput input, Vector2? ground, UiState s, ref string cursorText)
        {
            // E, or the panel's Edit: the selected building in hand as a ghost.
            if (input.edit && !input.overUi && EditKeyTaken) EditSelected();
            if (input.cancel && !hero.LoadMenuOpen) selection.Clear();
            var hit = ground != null && !input.overUi ? Picked.At(s, ground.Value, Catalog, true) : default;
            bool rallyClick = false;
            if (selection.SelectedId != 0 && !selection.SelectedIsUnit)
            {
                var sb = s.buildings.Find(x => x.id == selection.SelectedId);
                var sr = sb != null ? Catalog.Row(sb.kind) : null;
                rallyClick = sr != null && sr.hasRally;
            }
            if (ground == null || input.overUi)
            {
                var none = default(Picked);
                string ignore = null;
                hero.World(new UiInput { weapon = input.weapon, call = input.call, release = input.release, cancel = input.cancel }, null, none, s, ref ignore);
                return;
            }
            if (input.leftDown)
            {
                hero.CloseLoadMenu();
                if (hit.kind == Picked.Kind.Unit) selection.Select(hit.id, true);
                else if (hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Wall) selection.Select(hit.id, false);
                else selection.Clear();
            }
            if (hit.kind == Picked.Kind.Gap)
            {
                var belt = Catalog.Row("belt");
                float len = (hit.to - hit.from).magnitude;
                int wood = belt != null ? belt.LineCost("wood", len / PlacementTool.Tile) : 0;   // the price is per tile
                cursorText = "Broken belt. Right click to repair it (" + wood + " wood)";
                if (input.rightDown)
                {
                    var cmd = new PlaceBelt();
                    cmd.points.Add(hit.from); cmd.points.Add(hit.to);
                    var at = hit.pos;
                    Game.Send(cmd, r => overlay.Float(r.ok ? "Repaired" : Catalog.ReasonText(r.reason), at, r.ok ? UiKit.Good : UiKit.Bad));
                    return;
                }
            }
            if (input.rightDown && rallyClick)
                Send(new SetRally { barracksId = selection.SelectedId, pos = PlacementTool.SnapPoint(ground.Value) }, ground.Value);
            if (hit.kind == Picked.Kind.Wall)
            {
                var w = s.walls.Find(x => x.id == hit.id);
                if (w != null && w.hp < w.maxHp && !w.unbreakable)
                {
                    var wr = Catalog.Row(w.kind);
                    cursorText = (wr != null ? wr.label : w.kind) + ", " + Mathf.CeilToInt(w.hp) + " of " + Mathf.CeilToInt(w.maxHp) + "\n" + SelectionPanel.WallRepairLine(w, Catalog);
                }
            }
            if (hit.kind == Picked.Kind.Building)
            {
                var row = Catalog.Row(hit.building.kind);
                // Any building: say why it is quiet when the sim says it is.
                var quiet = Catalog.StallText(hit.building.stall);
                hoverBuilding = hit.building;
                hoverQuiet = quiet;
            }
            var heroInput = input;
            if (rallyClick) heroInput.rightDown = false;
            hero.World(heroInput, ground, hit, s, ref cursorText);
        }

        // When what the hero carries of an item goes down and the pile of that item goes up in the
        // same frame, he just unloaded into the pile: float "+N wood" under that pile counter.
        void WatchUnload(UiState s)
        {
            var h = s.hero;
            foreach (var kv in lastCarry)
            {
                int now = h.Count(kv.Key);
                if (now >= kv.Value) continue;
                int pileBefore = lastPile.TryGetValue(kv.Key, out var p) ? p : 0;
                int gain = Mathf.Min(kv.Value - now, s.Pile(kv.Key) - pileBefore);
                if (gain > 0) top.FloatGain(kv.Key, gain);
            }
            lastCarry.Clear(); lastPile.Clear();
            for (int c = 0; c < 2; c++)
            {
                var item = h.ItemAt(c);
                if (item == null || h.CountAt(c) <= 0) continue;
                lastCarry[item] = h.Count(item);
                lastPile[item] = s.Pile(item);
            }
        }

        void DrawMarks(UiState s)
        {
            marks.Begin();
            if (selection.SelectedId != 0)
            {
                if (selection.SelectedIsUnit)
                {
                    for (int i = 0; i < s.unitCount; i++)
                        if (s.units[i].id == selection.SelectedId) marks.Square(s.units[i].pos, 1.2f, new Color(0.4f, 1f, 0.4f, 0.9f));
                }
                else
                {
                    var b = s.buildings.Find(x => x.id == selection.SelectedId);
                    if (b != null)
                    {
                        var row = Catalog.Row(b.kind);
                        marks.Square(b.pos, (row != null ? row.size : 2f) + 0.6f, new Color(0.4f, 1f, 0.4f, 0.9f));
                        if (b.hasRally) { marks.Bar(b.pos, b.rally, 0.08f, 0.05f, new Color(1f, 0.85f, 0.3f, 0.7f)); marks.Box(Ghost.Ground(b.rally, 0.9f), new Vector3(0.15f, 1.8f, 0.15f), 0, new Color(1f, 0.85f, 0.3f, 0.95f)); }
                    }
                }
            }
            // First Night's glowing line, once the player stalls on it.
            var tl = s.tutorial;
            if (tl.active && tl.stalled && !tl.done && tl.isLine) marks.Bar(tl.from, tl.to, 0.5f, 0.1f, new Color(1f, 0.85f, 0.3f, 0.8f));

            // A belt that ends in the open: a small yellow post at its end, items will stop there.
            foreach (var b in s.belts)
            {
                if (!b.deadEnd || (IsSeen != null && !IsSeen(b.to))) continue;
                marks.Box(Ghost.Ground(b.to, 0.5f), new Vector3(0.35f, 1f, 0.35f), 0, new Color(1f, 0.8f, 0.2f, 0.9f));
            }

            // Broken belt pieces: a dashed red line where the piece was.
            foreach (var g in s.beltGaps)
            {
                if (IsSeen != null && !IsSeen((g.from + g.to) / 2f)) continue;
                var d = g.to - g.from;
                float len = d.magnitude;
                int dashes = Mathf.Max(1, Mathf.FloorToInt(len / 0.5f));
                for (int i = 0; i < dashes; i += 2)
                {
                    var a = g.from + d * (i / (float)dashes);
                    var b = g.from + d * (Mathf.Min(i + 1, dashes) / (float)dashes);
                    marks.Bar(a, b, 0.35f, 0.08f, new Color(1f, 0.3f, 0.2f, 0.85f));
                }
            }
            if (hero.MoveMarkerAge < 0.7f)
            {
                float k = 1f - hero.MoveMarkerAge / 0.7f;
                marks.Square(hero.MoveMarker, 0.6f + 0.8f * k, new Color(0.4f, 1f, 0.4f, k));
            }
            // The hero's ground ring belongs to the world renderer; the UI only says when it is on.
            HeroRingOn = !s.hero.dead && selection.SelectedId == 0;
            marks.End();
        }
    }
}
