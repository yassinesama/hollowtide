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
    public partial class HollowtideUI : MonoBehaviour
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

        Canvas canvas;
        BuildBar bar;
        StampPanel stamps;
        StartMenu menu;
        bool menuFirstShown;
        PauseMenu pause;
        TechPage tech;
        BookPage book;
        int speedBeforeMenu = 1;
        string builtStepBar = "";
        TopStrip top;
        WorldOverlay overlay;
        public WorldOverlay Overlay => overlay;   // shots
        public Rect? BannerScreenRect => banners?.ScreenRect;   // shots
        SelectionPanel selection;
        GroupPanel group;
        StatsCard statsCard;
        public int CardBodies => statsCard != null ? statsCard.BodiesBuilt : 0;   // shots: building card bodies made
        NodeCard nodeCard;
        public string NodeCardWords => nodeCard != null ? nodeCard.Words : "";   // shots
        public void HideNodeCard() => nodeCard?.Hide();
        CursorLabel cursor;
        PerfPanel perf;
        HeroPortrait portrait;
        public HeroPortrait Portrait => portrait;   // shots
        float lastHeroKey = -10f;

        // The hero alone selected (the portrait's click, H): his square and his orders, nothing else.
        public void SelectHero()
        {
            selection.Clear(); group.Clear(); attackArmed = false;
            heroPicked = Game != null && !Game.State.hero.dead;
        }
        public PerfPanel Perf => perf;   // shots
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
        // The UI owns the current left drag (drawing a line): no panning. Never on touch, where the
        // finger always slides the map and the tools aim at the middle of the screen.
        public bool UsingPointer => Placement != null && touch == null
            && (boxOn || Placement.Dragging || (Placement.Active && Placement.Row.mode != PlaceMode.Belt && Placement.Row.mode != PlaceMode.Wall));
        // The small Find hero button: shift-world re-locks the camera on the hero.
        public System.Action OnFindHero;
        // A tap on the minimap: move the camera to this sim position and detach it from the hero.
        public System.Action<Vector2> OnMinimapGo;
        // shift-world's look maker (WorldGame.MakeLook): the building's real model under a parent,
        // in its stone look when asked. The reinforced ghost uses it; null keeps the plain box.
        public System.Func<string, bool, Transform, GameObject> MakeBuildingLook;
        // shift-world's wall look maker (WorldGame.MakeWallLook): the real pieces for one wall line of a
        // kind from a to b (world points) under a parent. The wall ghost and the upgrade preview lay them
        // under their tint; null keeps the plain bars.
        public System.Func<string, Vector3, Vector3, Transform, GameObject> MakeWallLook;
        // shift-world's refit (WorldGame.RefitWallLook): an old wall look fitted to new ends, so wall ghosts are reused.
        public System.Func<GameObject, string, Vector3, Vector3, bool> RefitWallLook;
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
                    // A tower that lists its ammo is judged on it: a catapult keeps its stone as shots, not in the hopper (11 Nov).
                    bool dry = b.showsAmmo ? b.ammo.Count == 0 : b.hasHopper && b.hopper.count <= 0;
                    if (row == null || !row.isTower || b.wrecked || !dry) continue;
                    dryGone.Remove(b.id);
                    if (!dryTowers.TryGetValue(b.id, out var lastAt) || Time.unscaledTime - lastAt >= 10f)
                    {
                        dryTowers[b.id] = Time.unscaledTime;
                        if (IsSeen == null || IsSeen(b.pos)) Sound("hopper_empty", b.pos);
                    }
                }
            foreach (var id in dryGone) dryTowers.Remove(id);
        }
        // For world's parade check (audit, 12 Nov): the words the cards show on why this building or unit is idle
        // or not well, exactly as the panel prints them; null when they say nothing. No screen needed.
        public string WhyIdle(int id)
        {
            var s = Game != null ? Game.State : null;
            if (s == null || id == 0) return null;
            var b = s.buildings.Find(x => x.id == id);
            if (b != null) return StuckWords(b) ?? LightWords.IdleLine(b.idle, b.holdFire) ?? LightWords.Text(b.light, b.lightReason, b.kind);
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == id) return LightWords.Idle(s.units[i].idle);
            return null;
        }

        // A router stuck with an item no exit takes (sim NoTaker): the item, where its exits go, what those take. Null
        // for any other building or reason.
        readonly List<UiPieceLink> stuckLinks = new List<UiPieceLink>();
        public string StuckWords(UiBuilding b)
        {
            if (b == null || b.idle != "NoTaker" || Game == null) return null;
            string item = b.hasHopper && !string.IsNullOrEmpty(b.hopper.item) ? Catalog.ItemName(b.hopper.item).ToLowerInvariant() : null;
            var exits = new List<(string name, IList<string> takes)>();
            if (Game.TryLinks(b.id, stuckLinks))
                foreach (var l in stuckLinks)
                {
                    if (!l.outFlow) continue;
                    var to = Game.State.buildings.Find(x => x.id == l.otherId);
                    string kind = to != null ? to.kind : l.otherKind;
                    var row = Catalog.Row(kind);
                    var takes = new List<string>();
                    foreach (var it in to != null && to.accepts.Count > 0 ? to.accepts : row != null ? row.eats : new List<string>()) takes.Add(Catalog.ItemName(it).ToLowerInvariant());
                    exits.Add((row != null ? row.label : kind, takes));
                }
            return LightWords.RouterStuck(item, exits);
        }

        public void FindHero() { if (Game != null && HeroLost(Game.State)) Say("Hero lost: press Recall (Shift+H)"); else OnFindHero?.Invoke(); }

        // The game says it cannot show him, or his spot is not a real place on the map.
        static bool HeroLost(UiState s)
        {
            var h = s.hero;
            if (h.dead) return false;   // down: he comes back at the core by himself
            if (h.lost) return true;
            bool real = !float.IsNaN(h.pos.x) && !float.IsNaN(h.pos.y) && !float.IsInfinity(h.pos.x) && !float.IsInfinity(h.pos.y);
            if (!real) return true;
            var b = s.map.bounds;
            return b.width > 0 && !b.Contains(h.pos);
        }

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
                    cmd => Game.Send(cmd, r => { var no = admin.ShowResult(cmd, r); if (no != null) { SayAtPointer(no); Refused(null, null); } }), RestartWith, IsTouch);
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

        void Build()
        {
            BuildCanvas();

            marks = Ghost.OnTop("SelectionMarks");   // seen through cliffs (11 Nov)
            Placement = new PlacementTool(Catalog);
            Placement.OnApplied = Applied;
            Placement.OnStampDone = Say;
            Placement.OnRefused = Refused;
            overlay = new WorldOverlay(canvas, Catalog);
            IsTouch = ForceTouch || WantsTouch();
            Picked.Reach = IsTouch ? 0.6f : 0f;   // a finger beside a one metre belt still takes it
            // Phone: a smaller reference makes every panel bigger, so even the small buttons
            // (28 units) come out near 60 pixels on a 3x landscape iPhone.
            if (IsTouch) gameObject.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1100, 620);
            safeRoot = UiKit.Rect("Safe", transform).Fill();
            top = new TopStrip(safeRoot, Catalog, speed => Send(new SetSpeed { speed = speed }), () => admin.Toggle());
            // The next level's price, always on screen under "Level N" (16 Nov, design); a click opens the fire's card.
            levelGoal = new LevelGoal(safeRoot, Catalog, 44f);
            levelGoal.OnClick = () => { if (Game != null) Select(Game.State.hearthfire.id); };
            range = new RangeOverlay(safeRoot, Catalog) { OnLane = i => Game?.FocusLane(i), Send = cmd => Send(cmd) };
            // At night: what is left of the wave, Find for the last few, the cap bar in its last minute (16 Nov).
            wave = new WavePanel(safeRoot, Catalog);
            faultBanner = new FaultBanner(safeRoot);
            faultBanner.OnRestore = () => Send(new RestoreLastDusk());
            adviceLine = new AdviceLine(safeRoot, Catalog);
            adviceLine.OnFind = p => OnMinimapGo?.Invoke(p);   // the camera pans there, as a minimap click does
            wave.OnFind = p => OnMinimapGo?.Invoke(p);
            sizeCard = new SizeCard(safeRoot, Catalog);
            bar = new BuildBar(safeRoot, Catalog, PickRow, IsTouch);
            BuildBar.OnShort = w => { Say(w); Refused("short", null); };   // a greyed member pressed (19 Nov)
            builtRing = Catalog.maxRing;
            BuildSelectionAndCards();
            admin = new AdminPanel(safeRoot, Catalog, 50f, bar.Root.sizeDelta.y + 14f, () => Game.State,
                cmd => Game.Send(cmd, r => { var no = admin.ShowResult(cmd, r); if (no != null) { SayAtPointer(no); Refused(null, null); } }), RestartWith, IsTouch);
            admin.RestartAtRing = ring => RestartWith(Game.State.mapId ?? "first", ring);
            admin.game = Game;
            stamps = new StampPanel(safeRoot, Placement);
            top.OnMusic = () => Game.SetMusicOn(!Game.IsMusicOn);
            top.OnSounds = () => Game.SetSoundsOn(!Game.IsSoundsOn);
            BuildMenus();
            tech = new TechPage(safeRoot, Catalog);
            tech.OnBuy = row => Game.Send(new Research { id = row.id }, r => { Say(r.ok ? row.name + " learnt" : Catalog.ReasonText(r.reason)); if (!r.ok) Refused(r.reason, null); });
            top.OnTech = tech.Toggle;
            book = new BookPage(safeRoot, Catalog);
            top.OnBook = book.Toggle;
            top.OnRedBadge = NextRed;
            BuildTutorialAndBanners();
            cursor = new CursorLabel(canvas);
            perf = new PerfPanel(safeRoot);
            portrait = new HeroPortrait(safeRoot);
            portrait.OnSelect = SelectHero;
            portrait.OnCentre = FindHero;
            menu.OnPerfToggle = perf.Toggle;
            menu.PerfOn = () => perf.On;
            cursor.catalogForBill = Catalog;
            hoverCard = new BuildingCard(safeRoot, Catalog, "HoverCard");
            hoverCard.Root.anchorMin = hoverCard.Root.anchorMax = hoverCard.Root.pivot = Vector2.zero;
            WireTheOneCard();
            hints = new Hints(safeRoot, bar.Root.sizeDelta.y + 16f, Catalog);   // just over the bar, off the field's middle (19 Nov)
            minimap = new Minimap(safeRoot, Catalog, 180f, new Vector2(-8, bar.Root.sizeDelta.y + 14f));
            minimap.OnGo = p => OnMinimapGo?.Invoke(p);
            minimap.OnFindHero = FindHero;
            minimap.PickGround = ray => PickGround?.Invoke(ray);
            if (IsTouch) BuildTouchLayout();
        }

        // The canvas every screen sits on, scaled with the screen, and the event system that feeds clicks to it.
        void BuildCanvas()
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
        }

        // The selection panel, the one card, the resource card, the box selection panel and the hero's controls, with the orders they send.
        void BuildSelectionAndCards()
        {
            selection = new SelectionPanel(safeRoot, Catalog, bar.Root.sizeDelta.y + 14f,
                rule => Send(new SetTargetRule { id = selection.SelectedId, rule = rule }),
                () => { var b = Game.State.buildings.Find(x => x.id == selection.SelectedId); Send(new Remove { id = selection.SelectedId }, b != null ? b.pos : (Vector2?)null); },
                () => Send(new GrowHearthfire(), Game.State.hearthfire.pos),
                () => { var b = Game.State.buildings.Find(x => x.id == selection.SelectedId); if (b != null) Send(new Rebuild { id = b.id }, b.pos); });
            statsCard = new StatsCard(safeRoot, Catalog);
            LightWords.IsBarracks = k => ContentData.Traits(k).makesUnits;   // from its row: a recipe makes a unit
            statsCard.Card.Check = cmd => CheckMemo.TryCheck(Game, cmd, out var gr) ? gr : (UiResult?)null;
            statsCard.Card.Send = (cmd, at) => Send(cmd, at);
            nodeCard = new NodeCard(safeRoot);
            statsCard.OnPause = (id, on) => { var pb = Game.State.buildings.Find(x => x.id == id); Send(new SetPaused { id = id, paused = on }, pb != null ? pb.pos : (Vector2?)null); };
            statsCard.OnRule = (id, rule) => { var tb = Game.State.buildings.Find(x => x.id == id); Send(new SetTargetRule { id = id, rule = rule }, tb != null ? tb.pos : (Vector2?)null); };
            statsCard.OnFocus = (id, word) => { var tb = Game.State.buildings.Find(x => x.id == id); var sf = new SetFocus { rule = word }; sf.ids.Add(id); Send(sf, tb != null ? tb.pos : (Vector2?)null); };
            selection.RulesOnCard = true;
            group = new GroupPanel(safeRoot, Catalog, bar.Root.sizeDelta.y + 14f);
            group.Check = cmd => CheckMemo.TryCheck(Game, cmd, out var gr) ? gr : (UiResult?)null;   // the last answer, never a blink (15 Nov)
            group.Send = (cmd, at) => Send(cmd, at);
            group.OnCopy = () => CopyGroup();
            group.OnRelocate = () => MoveGroupNow();
            group.WalkThenDo = WalkThenDo;
            selection.WalkThenDo = WalkThenDo;
            group.OnTooFar = HeroTooFar;
            selection.OnTooFar = HeroTooFar;
            selection.OnKeep = id => { var b = Game.State.buildings.Find(x => x.id == id); Send(new CancelTakeDown { id = id }, b != null ? b.pos : (Vector2?)null); };
            selection.OnDismiss = id => { var du = new DismissUnit(); du.ids.Add(id); Vector2? at = null; var st = Game.State; for (int i = 0; i < st.unitCount; i++) if (st.units[i].id == id) at = st.units[i].pos; Send(du, at); selection.Clear(); };
            // Any order that moves the hero drops a walk-then-do errand.
            hero = new HeroControls(safeRoot, canvas, Catalog, bar.Root.sizeDelta.y + 14f, (cmd, at) => { if (MovesHero(cmd)) errand = null; Send(cmd, at); }, SayNo);
            selection.Check = cmd => CheckMemo.TryCheck(Game, cmd, out var r) ? r : (UiResult?)null;
            selection.StuckWords = StuckWords;
        }

        // The start menu, the pause menu and the replay viewer, with what each of their buttons does.
        void BuildMenus()
        {
            menu = new StartMenu(safeRoot, IsTouch, mode =>
            {
                banners.SetRestarting(true);
                StartWithPicture(() => Game.StartGame(mode, () => { menu.Close(); NewRunReady(); startPending = false; }));
            }, HoldWorld);
            pause = new PauseMenu(safeRoot);
            pause.OnResume = ClosePause;
            pause.OnRestart = () => { ClosePause(); PlayAgain(); };
            // "Back to menu": the game saves, then the start menu (11 Nov).
            pause.OnMainMenu = BackToMenu;
            // Exit game (12 Nov, Yassine): the save first, then the app closes.
            pause.OnExit = () => { Debug.Log("ui: exit game from the pause menu, saving first"); Game.SaveAndLeave(QuitApp); };
            menu.Game = () => Game;
            // The replay viewer (13 Nov): the list starts one, the bar drives it, Back returns to the list.
            replayView = new ReplayView(safeRoot);
            menu.OnReplay = id => Game.StartReplay(id, () => menu.Close());
            replayView.Send = c => Game.ReplayControl(c);
            replayView.OnBack = () => Game.LeaveReplay(() => { replayView.Show(false); menu.ShowReplays(); });
            // The bar's "need wood" from the sim's own bill when the game gives one (12 Nov sweep).
            var billPays = new Dictionary<string, int>(); var billMissing = new Dictionary<string, int>();
            BuildBar.SimBill = kind =>
            {
                billPays.Clear(); billMissing.Clear();
                if (Game == null || !Game.TryBill(kind, out string why, billPays, billMissing)) return (false, null, 0);
                string item = why != null && why.StartsWith("not_enough_") ? why.Substring("not_enough_".Length) : null;
                return (true, item, item != null && billMissing.TryGetValue(item, out int n) ? n : 0);
            };
            menu.OnExit = QuitApp;   // the start menu has no game running: "Back to menu" saved already
            // A replay that ended differently from the save says so (world's ResumeMismatch, 13 Nov).
            menu.OnContinue = done => { banners.SetRestarting(true); StartWithPicture(() => Game.ContinueSave(() => { done(); NewRunReady(); startPending = false; var mm = Game.ResumeMismatch; if (!string.IsNullOrEmpty(mm)) Say(mm); })); };
            menu.OnLoadCancelled = () => banners.SetRestarting(false);   // 13 Nov: Cancel or Escape while a save loads
            pause.OnMusic = v => Game.SetMusicVolume(v);
            pause.OnEffects = v => Game.SetEffectsVolume(v);
            top.OnMenu = OpenPause;
        }

        // The tutorial's parts (spotlight, step card, map arrow, drawn key), then the banners and the end of night panel.
        void BuildTutorialAndBanners()
        {
            spotlight = new Spotlight(canvas.transform, safeRoot);
            // Every tutorial step is on the step card (19 Nov: the old First Night card went).
            questLog = new QuestLog(safeRoot, Catalog);
            questLog.WhyWords = r => Catalog.ReasonText(r);
            questLog.OnSkip = () => Send(new SkipTutorial());
            questLog.OnSound = n => Sound(n);   // "step_new", "step_done" (sound's rows)
            questLog.OnRealGame = () => Send(new StartRealGame());
            questLog.OnStepButton = label => Send(new TutorialButton { label = label });
            // The next guided game, asked from the finish card (the bridge starts it: GuidedId and NextMap).
            questLog.OnNextGame = id => { banners.SetRestarting(true); StartWithPicture(() => Game.StartGame("guided:" + id, () => { menu?.Close(); NewRunReady(); startPending = false; })); };
            worldPointer = new WorldPointer(safeRoot);
            // The drawn key over the button a step brings in (16 Nov); keys mean nothing on a phone.
            if (!IsTouch)
            {
                keyHint = new KeyHint(safeRoot);
                keyHint.BarButton = kind => bar.ButtonOnScreen(kind);
                keyHint.WeaponButton = () => hero != null && hero.OnCard ? statsCard?.Card.HeroWeaponOnScreen : hero?.WeaponOnScreen;
            }
            banners = new Banners(safeRoot, Catalog);
            banners.ToScreen = p => { var cam = Cam; if (cam == null) return null; var q = cam.WorldToScreenPoint(Ghost.Ground(p)); return q.z > 0 ? new Vector2(q.x, q.y) : (Vector2?)null; };
            banners.OnPlayAgain = PlayAgain;
            // The end of night panel over everything but the menus (16 Nov), and in place of game over on a defeat.
            nightPanel = new NightPanel(safeRoot, Catalog);
            nightPanel.OnReplay = ReplayNight;
            nightPanel.OnRestart = PlayAgain;
            // A desktop build quits; the web has nothing to quit to, so it goes to the start menu.
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            banners.QuitWords = web ? "Main menu" : "Quit";
            banners.OnQuit = () => { if (web) BackToMenu(); else Application.Quit(); };
        }

        // The one card carries the selection panel's buttons: what each does, and how an upgrade is sent.
        void WireTheOneCard()
        {
            selection.OnEdit = EditSelected;
            selection.OnFind = p => OnMinimapGo?.Invoke(p);   // the camera pans there, as a minimap click does
            selection.OnPick = OpenPickMenu;
            statsCard.Card.ActionState = selection.ActionState;
            statsCard.Card.Press = selection.Press;
            statsCard.Card.Upgrade = selection.UpgradeInfo;
            statsCard.Card.Restore = selection.RestoreInfo;
            statsCard.Card.Info = selection.InfoText;
            statsCard.Card.OnPick = OpenPickMenu;
            selection.Order = (cmd, at) => Send(cmd, at);
            selection.OnUpgrade = id =>
            {
                // A gate steps up in place through the wall command; a building upgrades.
                var uw = Game.State.walls.Find(x => x.id == id);
                var up = GroupPanel.ReinforceCommand(uw);
                if (up != null) { Send(up, (uw.from + uw.to) / 2f); return; }
                var ub = Game.State.buildings.Find(x => x.id == id);
                Send(new UpgradeBuilding { id = id }, ub != null ? ub.pos : (Vector2?)null);
            };
        }

        // Phone: the stick and Act own the bottom corners, so panels move up and the bar becomes a drawer.
        void BuildTouchLayout()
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

        public void PickTool(string kind) { var r = Catalog.Row(kind); if (r != null) PickRow(r); }
        public void Select(int id, bool isUnit = false) => selection.Select(id, isUnit);
        public void HoverGate(bool on) => statsCard.Card.HoverGate(on);   // shots
        public string HeroHealthWords => statsCard.Card.HeroHealthWords;   // shots
        public string CardFocusPictures => statsCard.Card.FocusPictures;   // shots
        public string CardPriceWords => statsCard.Card.PriceWords;   // shots
        public string QuestLogWords => questLog != null ? questLog.Words : "";   // shots
        public bool GatePreviewShown => statsCard.Card.GatePreview != null;   // shots
        public void ShowBookPage(string kind) { if (kind == null) book.Hide(); else book.ShowPage(kind); }   // shots
        // Shots: nothing selected and the hero not picked, as after Escape, without opening the pause menu.
        public void ClearPicks() { selection.Clear(); group.Clear(); heroPicked = false; }
        // For the screenshot run: what the group panel holds.
        public int GroupCount => group.Members.Count;
        public GroupPanel Group => group;   // shots: the panel holds still while the hero walks
        public void ClearGroup() => group.Clear();
        // Shots: these units as a box selection would take them, and the picture tiles' words ("x6 Archer, x2 Knight").
        public void SelectUnits(List<int> unitIds) { selection.Clear(); group.Set(GroupPanel.From(Game.State, Catalog, new List<int>(), new List<int>(), unitIds, null)); }
        public string GroupTileWords => group.TileWords;
        // Shots: the group panel as a box over these buildings would fill it.
        public void GroupOfWalls(List<int> wallIds) => group.Set(GroupPanel.From(Game.State, Catalog, new List<int>(), wallIds, new List<int>(), null));   // the shot run's R check
        public void GroupOf(List<int> buildingIds) => group.Set(GroupPanel.From(Game.State, Catalog, buildingIds, new List<int>(), new List<int>(), null));
        public void OpenTech() => tech.Show();
        public bool CardOpen => statsCard.Open;
        public void ShowMapTip(bool on) { if (top != null) top.MapTipForced = on; }   // shots
        public void CloseTech() => tech.Hide();
        public void ForceTooltip(string kind) => bar.ForceTooltip(kind);
        public void ShowBarList(string kind) => bar.ShowList(kind);
        public void CloseBarList() => bar.CloseList();
        public void PressBarGroup(string group) { var r = bar.PressGroup(group); if (r != null) PickRow(r); }
        public string BarShows(string group) => bar.ShownKind(group);
        public bool BarGroupGreyed(string group) => bar.GroupGreyed(group);   // shots
        public bool BarNewShown => bar.NewShown;   // shots
        public string BarNeedOn(string group) => bar.NeedOn(group);   // shots
        public void OpenLoadMenu(int storehouseId, Vector2 pos) => hero.OpenLoadMenu(storehouseId, pos);
        public void CloseLoadMenu() => hero.CloseLoadMenu();
        public void OpenPickMenu(int id, Vector2 pos)
        {
            if (Game.State.buildings.Exists(b => b.id == id && ContentData.Traits(b.kind).filter)) hero.OpenFilterMenu(id, pos);
            else hero.OpenPickMenu(id, pos);
        }
        public void PressPlayAgain() => PlayAgain();
        public void ToggleAdmin() => admin.Toggle();
        // "Leave this game?" straight away (the pause menu's Main menu goes through here).
        public void OpenMenu() => menu.Ask();
        public string MenuWords => menu.Words;
        public bool MenuFirstAskShown => menu.FirstAskShown;   // shots
        public void MenuAskTutorial() => menu.AskTutorial();   // shots
        public void MenuShowStart() => menu.ShowStart();   // shots
        public string MenuVersion => menu.VersionWords;   // shots: "Build 13 Nov 23:09 · quick / sim e26fa93"
        public string StripVersion => top != null ? top.VersionStamp : "";
        public bool MenuLoadingSave => menu.LoadingSave;   // shots: the save loading panel with its Cancel
        public string MenuLoadWords => menu.LoadWords;

        // The items unlocked this game (11 Nov, pickers never move): anything the pile has held, and
        // every item an unlocked building costs, eats, needs or makes. It only grows during a game.
        readonly HashSet<string> knownItems = new HashSet<string>();
        void KnownItemsFrame(UiState s)
        {
            top.Known = knownItems;
            hero.KnownItems = knownItems;
            foreach (var kv in s.pile) if (kv.Value > 0) knownItems.Add(kv.Key);
            if (Time.frameCount % 30 != 0 && knownItems.Count > 0) return;
            foreach (var r in Catalog.rows)
            {
                if (!Catalog.Unlocked(r.kind) || !Catalog.InRun(r)) continue;
                foreach (var kv in r.cost) knownItems.Add(kv.Key);
                foreach (var e in r.eats) knownItems.Add(e);
                foreach (var m in r.makes) knownItems.Add(m);
                foreach (var rc in r.recipes) { foreach (var kv in rc.input) knownItems.Add(kv.Key); foreach (var kv in rc.output) knownItems.Add(kv.Key); }
            }
        }

        // The start menu stands alone (11 Nov): every other piece of the canvas fades out under it,
        // through a CanvasGroup, so each panel keeps its own on and off. Looked at every frame while
        // hidden: a piece made meanwhile fades too.
        bool hudHidden;
        void HideHud(bool hide)
        {
            if (!hide && !hudHidden) return;
            hudHidden = hide;
            foreach (Transform t in transform)
            {
                if (t == safeRoot) { foreach (Transform c in safeRoot) if (c != menu.Root && (replayView == null || c != replayView.Root)) Fade(c, hide); }
                else Fade(t, hide);
            }
        }

        static void Fade(Transform t, bool hide)
        {
            var g = t.GetComponent<CanvasGroup>();
            if (g == null) { if (!hide) return; g = t.gameObject.AddComponent<CanvasGroup>(); }
            g.alpha = hide ? 0f : 1f;
            g.blocksRaycasts = !hide;
        }
        // The pause menu's "Back to menu", and the web's Main menu at the end: save, then the start menu.
        public void BackToMenu()
        {
            pause.Hide();
            Game.SaveAndLeave(() => menu.ShowStart());
        }

        // Stops or restarts the world through the same pause as Space (SetSpeed 0), so the game's
        // Paused and Unpaused sounds play. A second stop while already stopped keeps the speed it had
        // before, and coming back never lands on a paused game.
        void HoldWorld(bool stop)
        {
            int now = Game.State.clock.speed;
            if (stop) { if (now > 0) { speedBeforeMenu = now; Send(new SetSpeed { speed = 0 }); } }
            else Send(new SetSpeed { speed = Mathf.Max(1, speedBeforeMenu) });
        }

        // The pause menu: the top strip's Menu button, or Escape with nothing in hand.
        public bool PauseOpen => pause != null && pause.Open;

        static void QuitApp()
        {
            Debug.Log("ui: exit game");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        public void OpenPause()
        {
            if (pause.Open || menu.Open) return;
            HoldWorld(true);
            pause.Show(Game.MusicVolume, Game.EffectsVolume);
        }
        public void ClosePause()
        {
            if (!pause.Open) return;
            pause.Hide();
            HoldWorld(false);
        }
        // For the screenshot run: drag the sliders.
        public void SetPauseSliders(float music, float effects) { pause.SetMusicSlider(music); pause.SetEffectsSlider(effects); }

        // For the bridge: a short text that rises over a spot on the ground, like a damage number
        // from a BuildingDamaged event. Goes through the fog test like every other sign.
        public void Float(string text, Vector2 simPos, Color color) => overlay?.Float(text, simPos, color);
        // A no the UI says itself, looking and sounding like a refusal from the game.
        public void SayNo(string text, Vector2 simPos) { Float(text, simPos, UiKit.Bad); Refused(null, simPos); }

        // A refusal beside the pointer where he clicked, for 2.5 s (17 Nov): never a silent no on a button.
        string pointerNo;
        float pointerNoUntil;
        Vector2 pointerNoAt, lastPointer;
        public string PointerNoWords => Time.unscaledTime < pointerNoUntil ? pointerNo : null;   // shots
        public void SayAtPointer(string words)
        {
            pointerNo = string.IsNullOrEmpty(words) ? ReasonWords.NoReason : words;
            pointerNoAt = lastPointer;
            pointerNoUntil = Time.unscaledTime + 2.5f;
        }

        // A hit an enemy shrugged off (14 Nov, Yassine): a small "immune" or "resisted" over it. World calls this on sim's Bounced
        // (immune: no damage) and on a Hit sim flags as resisted. At most one mark per enemy every 0.8 s, so a volley is one mark.
        public const float ShrugEvery = 0.8f;
        readonly Dictionary<int, float> shruggedAt = new Dictionary<int, float>();
        public string LastShrugWords { get; private set; }   // shots
        public void HitShrugged(int enemyId, Vector2 simPos, bool immune)
        {
            float now = Time.unscaledTime;
            if (shruggedAt.TryGetValue(enemyId, out float last) && now - last < ShrugEvery) return;
            shruggedAt[enemyId] = now;
            if (shruggedAt.Count > 200) shruggedAt.Clear();
            LastShrugWords = immune ? "immune" : "resisted";
            Float(LastShrugWords, simPos + new Vector2(0f, 1.2f), immune ? UiKit.TextDim : UiKit.Gold);
        }

        // Every refusal makes a sound (14 Nov, Yassine): a click blocked on screen or a no from the game. The sound event says
        // which: RefusalSound.Plain, Far (the hero says he is too far) or HeroDown (he says he is down). LastRefusalSound: shots.
        public string LastRefusalSound { get; private set; }
        public void Refused(string reason, Vector2? at)
        {
            LastRefusalSound = RefusalSound.Of(reason);
            Sound(LastRefusalSound, at);
        }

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
            group.Clear();
            savedGroups.ClearAll(); attackArmed = false; heroPicked = false;   // unit ids start over with the run
            knownItems.Clear(); top.ResetRow();   // a new game unlocks its own items
            enemyCard?.Close();
            hero.CloseLoadMenu();
            pause.Hide();
            tech.Hide();
            book.Hide();
            seenPhase = (UiPhase)(-1);
            speedBeforePause = 1;
            banners.ResetRun();
            nightPanel?.Reset();
            top.ResetRun();
            admin.ResetRun();
            OnPlayAgain?.Invoke();
        }

        // ring -1 keeps the map's own ring.
        public void RestartWith(string mapId, int ring)
        {
            banners.SetRestarting(true);
            System.Action done = () => { NewRunReady(); startPending = false; };
            StartWithPicture(() =>
            {
                if (mapId == null) Game.Restart(done);
                else if (ring >= 0) Game.RestartOnMapAtRing(mapId, ring, done);
                else Game.RestartOnMap(mapId, done);
            });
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
            Game.Send(cmd, r =>
            {
                if (at.HasValue) Applied(cmd, r, at.Value);
                // An order with nowhere on the map to float its answer (a card, a panel or an admin button): a refusal shows the
                // game's words beside the pointer (17 Nov, Yassine pressed Replay this night four times and "nothing happens").
                else if (!r.ok) { SayAtPointer(Catalog.ReasonText(r.reason, Game.State, TargetOf(cmd))); Refused(r.reason, null); }
            });
        }

        void Applied(UiCommand cmd, UiResult r, Vector2 at)
        {
            if (!r.ok)
            {
                var no = (cmd is PlaceBelt || cmd is PlaceBeltPiece ? Catalog.Words.BridgeShort(r.reason, r.bridges != null ? r.bridges.Count : 0, r.bridgeCost) : null)
                    ?? Catalog.ReasonText(r.reason, Game.State, TargetOf(cmd));
                overlay.Float(string.IsNullOrEmpty(no) ? ReasonWords.NoReason : no, at, UiKit.Bad);   // never a silent no
                Refused(r.reason, at);
                // Already joined (13 Nov: he tried three times, the join was there but did not look like one): the line's
                // tiles and the building pulse green for 2 s, so he sees where they are connected.
                if (r.reason == "already_linked" && cmd is PlaceBelt joined) FlashJoined(joined);
                return;
            }
            // What his own order took from the pile shows as built on the "a minute" line, not as used (16 Nov).
            if (!(cmd is DebugGive)) top.NoteSpent(r.pays ?? r.cost);
            if (cmd is GrowHearthfire) { overlay.Float("Level up", at, UiKit.Gem); return; }
            if (cmd is Rebuild) { overlay.Float("Rebuilt", at, UiKit.Good); return; }
            if (cmd is RebuildAll all)
            {
                // "Rebuilt 6, 2 not: not enough stone" from the answer per ruin.
                int done = all.ids.Count, no = 0; string why = null;
                if (r.perId != null) { done = 0; foreach (var a in r.perId) if (a.reason == null) done++; else { no++; why ??= a.reason; } }
                Sound("place", at);
                overlay.Float("Rebuilt " + done + (no > 0 ? ", " + no + " not: " + Catalog.Words.Refused(why).ToLower() : ""), at, no > 0 ? UiKit.Flame : UiKit.Good);
                return;
            }
            if (cmd is RepairWall) { Sound("place", at); overlay.Float("Mended", at, UiKit.Good); return; }
            if (cmd is CancelTakeDown) { Sound("place", at); overlay.Float("Kept", at, UiKit.Good); return; }
            // A unit order some of them refused (a knight cannot hit a flyer): "2 cannot: they cannot hit a flyer" (10 Nov).
            if ((cmd is MoveUnits || cmd is AttackTarget || cmd is AttackMove) && r.perId != null)
            {
                int no = 0; string why = null;
                foreach (var a in r.perId) if (a.reason != null) { no++; why ??= a.reason; }
                if (no > 0) overlay.Float(no + " cannot: " + Catalog.Words.Refused(why).ToLower(), at, UiKit.Flame);
                return;
            }
            if (cmd is PlaceBuilding || cmd is PlaceBelt || cmd is PlaceWall) Sound("place", at);
            if (!string.IsNullOrEmpty(r.warning)) overlay.Float(Catalog.ReasonText(r.warning), at, UiKit.Flame);   // placed, with a caution (9 Nov)
            if (cmd is Remove || cmd is RemoveBeltRun)
            {
                Sound("dismantle", at);
                // A timed take down has only started: its refund floats when it ends (WatchTakenDown).
                if (!(cmd is Remove once) || refundShown.Add(once.id)) FloatRefund(r.refund, at);
                if (cmd is Remove taken) Placement.NoteTakeDown(taken.id);   // Undo can call it off while it is coming down
                if (selection.SelectedId != 0 && cmd is Remove rm && rm.id == selection.SelectedId) selection.Clear();
            }
        }

        // A frame taken down gives its refund both in the answer and as finished, so each thing floats once.
        readonly HashSet<int> refundShown = new HashSet<int>();

        void FloatRefund(Dictionary<string, int> refund, Vector2 at)
        {
            if (refund == null || refund.Count == 0) return;
            var sb = new StringBuilder();
            foreach (var kv in refund) { if (sb.Length > 0) sb.Append("  "); sb.Append('+').Append(kv.Value).Append(' ').Append(Catalog.ItemName(kv.Key)); }
            overlay.Float(sb.ToString(), at, UiKit.Good);
        }

        // What finished coming down this frame: the list is replaced every frame, so it is read once here.
        void WatchTakenDown(UiState s)
        {
            foreach (var d in s.takenDown)
                if (d.refund != null && d.refund.Count > 0 && refundShown.Add(d.id)) FloatRefund(d.refund, d.pos);
        }

        // The thing a refused command was about, for the words of a "busy".
        static int TargetOf(UiCommand cmd) => cmd is UpgradeBuilding u ? u.id : cmd is MoveBuilding m ? m.id : cmd is Rebuild b ? b.id : cmd is RepairWall w ? w.id : 0;

        Camera Cam => worldCamera != null ? worldCamera : Camera.main;

        public Camera WorldCamera => Cam;
        public float UiScale => canvas.scaleFactor;

        // The world's own ground pick (shift-world's WorldKit.PickGround, 11 Nov): it follows plateaus and
        // ramps, so a click on high ground lands where it points. Unset: the flat plane at height 0.
        public System.Func<Ray, Vector2?> PickGround;

        Vector2? GroundUnder(Vector2 mouse)
        {
            var cam = Cam;
            if (cam == null) return null;
            var ray = cam.ScreenPointToRay(mouse);
            if (PickGround != null) { var hit = PickGround(ray); if (hit != null) return hit; }
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float d)) return null;
            var p = ray.GetPoint(d);
            return new Vector2(p.x, p.z);
        }

        // A too far action (9 Nov): the hero walks to a point in reach, and the orders go out when he
        // gets there. Another walk, gather, load or unload order drops it; the selection stays.
        class Errand { public List<(UiCommand cmd, Vector2 at)> cmds; public Vector2 stop; public bool moving; public float since; }
        Errand errand;
        public bool ErrandWaiting => errand != null;   // shots
        public void DropErrand() => errand = null;     // shots: a test walk must not rebuild later shots' ruins

        void WalkThenDo(List<(UiCommand cmd, Vector2 at)> cmds, Vector2 stop)
        {
            if (cmds == null || cmds.Count == 0) return;
            errand = new Errand { cmds = cmds, stop = stop, since = Time.unscaledTime };
            Send(new HeroMove { pos = stop }, stop);
        }

        static bool MovesHero(UiCommand cmd) => cmd is HeroMove || cmd is HeroGather || cmd is HeroLoad || cmd is HeroUnload;

        void ErrandFrame(UiState s)
        {
            if (errand == null) return;
            var h = s.hero;
            if (h.hasMoveTo) errand.moving = true;
            // He walked off to somewhere else (a right click on the ground): drop it.
            if (h.hasMoveTo && (h.moveTo - errand.stop).sqrMagnitude > 9f) { errand = null; return; }
            bool there = (h.pos - errand.stop).sqrMagnitude < 0.25f;   // half a metre: 1.5 m short could leave the nearest thing out of reach
            bool stopped = errand.moving && !h.hasMoveTo;   // stopped as close as the ground lets him
            // Never set off (the ground gave him no road): send it anyway after a moment, so the game
            // answers with its words instead of the click doing nothing.
            bool stuck = !errand.moving && Time.unscaledTime - errand.since > 1.5f;
            if (!there && !stopped && !stuck) return;
            var go = errand; errand = null;
            foreach (var (cmd, at) in go.cmds) Send(cmd, at);
        }

        // The loading screen while a save resumes (19 Nov): world calls ShowLoading every frame until the run stands, then
        // HideLoading once. Below 0: a turning ring instead of the bar. While it shows, the UI under it takes no input.
        LoadingCover loadingCover;
        public bool LoadingShown => loadingCover != null && loadingCover.Visible;   // shots
        public void ShowLoading(float progress)
        {
            if (loadingCover == null) loadingCover = new LoadingCover(transform);
            loadingCover.Show(progress);
        }
        public void HideLoading() => loadingCover?.Hide();

        // Every way into a game (19 Nov, world: the sim's start freezes the main thread before the world builds): the loading
        // picture goes up, one frame draws, then the start; it stays while the world builds in slices, then fades.
        bool startPending, coverForWorld;
        float startAt;
        public void StartWithPicture(System.Action start)
        {
            if (loadingCover == null) loadingCover = new LoadingCover(transform);
            loadingCover.Show(-1f, "Loading", null);
            coverForWorld = true; startPending = true; startAt = Time.unscaledTime;
            StartCoroutine(AfterAFrame(start));
        }
        System.Collections.IEnumerator AfterAFrame(System.Action start)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            start();
        }
        void WorldLoadingFrame()
        {
            if (Game == null) return;
            bool building = Game.WorldLoading;
            if (building)
            {
                if (loadingCover == null) loadingCover = new LoadingCover(transform);
                loadingCover.Show(Game.WorldLoadingFraction, "Building the world", Game.WorldLoadingStage);
                coverForWorld = true; startPending = false;
                return;
            }
            if (startPending && Time.unscaledTime - startAt > 10f) startPending = false;   // the world never said: do not hold forever
            if (coverForWorld && !startPending) { coverForWorld = false; loadingCover?.Hide(); }
        }

        void Update()
        {
            WorldLoadingFrame();
            if (loadingCover != null) { loadingCover.Tick(); if (loadingCover.Blocking) return; }
            if (Game == null || canvas == null) return;
            var s = Game.State;
            FitSafeArea();
            PortraitSign();
            ErrandFrame(s);
            BarFollowsTheGame();
            if (ScreenTakesTheFrame()) return;
            var input = ScriptedInput ?? UiInput.FromMouse();
            EscapeCloses(ref input);
            // Escape with nothing to let go of: leave for the menu. Read now, before the tools let go.
            bool escapeToMenu = input.cancel && !Placement.Active && selection.SelectedId == 0 && !nodeCard.Open && !group.Active && !attackArmed && !hero.LoadMenuOpen && !admin.Open && !(touch != null && touch.DrawerOpen);
            if (touch != null && ScriptedInput == null)
                input = touch.Shape(input, s, Placement, id => selection.Select(id, s.units != null && System.Array.Exists(s.units, u => u.id == id && id != 0)),
                    p => { var g = GroundUnder(p); return g == null ? default : Picked.At(s, g.Value, Catalog, true); });
            var ground = GroundUnder(input.mouse);
            bool ended = s.result != UiRunResult.Playing;
            // The enemy under the mouse (19 Nov, Yassine: its reach and dome rings show on hover; world draws them): 0 for none,
            // over the UI or with a tool in hand.
            EnemyHoverId = ground != null && !input.overUi && !Placement.Active && !ended ? EnemyAt(s, ground.Value, out _) : 0;
            // A selected thing's card keys (17 Nov, Yassine): with a building, unit or enemy clicked on purpose and no tool in hand,
            // the letter on a shown card button clicks it and wins over the bar letter and the global key (E edit, R turn, X the Take
            // down tool). Never with only the hero (his card is always there), never a number: the numbers stay the bar's.
            // 18 Nov evening (Yassine: R did nothing on walls): a box of walls counts too, and a scripted run reaches it through
            // UiKeys.Press like a real key (the R restore check).
            bool cardKeyUsed = !ended && !Placement.Active && !UiInput.CommandHeld && !input.groupRecall && !input.shift
                && CardKeyPlan.Wins("A", selection.SelectedId != 0 || GroupHasBuildings || GroupHasWalls) && CardKeys.Fire();
            if (cardKeyUsed) { input.edit = false; input.rotate = false; input.attackKey = false; }

            GlobalKeys(ref input, s, ended, cardKeyUsed, escapeToMenu);

            if (s.clock.phase != seenPhase) { seenPhase = s.clock.phase; phaseLength = Mathf.Max(1f, s.clock.secondsLeftInPhase); }

            string cursorText = null; Color cursorColor = UiKit.Text;
            ToolFrame(input, ground, s, ended, ref cursorText, ref cursorColor);
            HudFrame(s);
            CardsFrame(s, ended);
            PanelsFrame(s, input, ended);
            // A finger does not hover: on touch, hints under the finger only while placing.
            if (IsTouch && !Placement.Active) cursorText = null;
            // Before every early return below (17 Nov, world's shot: the sawmill's hover card stayed up long after the pointer left,
            // because a tip or a refusal returned before it was refreshed).
            HoverCard(s, input);
            lastPointer = IsTouch && Input.touchCount > 0 ? (Vector2)Input.GetTouch(0).position : input.mouse;
            PointerWords(s, input, ended, cursorText, cursorColor);
        }

        // The bar follows the game: the ring, what the tutorial step shows, the core's level.
        void BarFollowsTheGame()
        {
            if (Catalog.maxRing != builtRing || Catalog.loadedVersion != builtLoaded) { builtLoaded = Catalog.loadedVersion; RebuildForRing(); }
            // The bar lists what the core has unlocked: a level up adds rows and keeps the tool in hand.
            // First Night: each step says what the bar shows, and the sim asks for the real game at the end.
            var tut = Game.State.tutorial;
            // A guided step (12 Nov) names its bar in its allow list: bar:<kind>, and the belt for a belt step.
            var stepKinds = tut.Guided ? Spotlight.BarOf(tut, Catalog.IsBarKind) : tut.bar;
            // A step limits the bar only when it names one (19 Nov, world's quick smoke: the first day's opening names none and
            // the whole bar went empty); the opening never limits it.
            bool limits = tut.active && !tut.opening && (tut.Guided || tut.bar.Count > 0);
            string stepBar = limits ? "step:" + string.Join(",", stepKinds) : "";
            if (stepBar != builtStepBar)
            {
                builtStepBar = stepBar;
                Catalog.stepBar = limits ? stepKinds : null;
                RebuildForRing(true);
            }
            int coreLevel = Game.State.hearthfire.level;
            if (coreLevel != Catalog.coreLevel) { bool up = coreLevel > Catalog.coreLevel; Catalog.coreLevel = coreLevel; RebuildForRing(up); }
        }

        // The start menu, a replay or the pause menu owns this frame: true when the game's own frame must not run.
        bool ScreenTakesTheFrame()
        {
            // A save from an older version came back: ask once, before anything else.
            if (!Game.State.resumedOld) resumeAsked = false;
            else if (menu != null && !resumeAsked) { resumeAsked = true; menu.AskResume(); speedBeforeMenu = Mathf.Max(1, speedBeforeMenu); }   // Continue never lands on a paused game
            // The game opens on the start menu, before any real map (11 Nov).
            if (menu != null && Game.MenuFirst && !menu.Open && !menuFirstShown) { menuFirstShown = true; menu.ShowStart(true); }
            if (menu != null && menu.Open) { replayView?.Show(false); hints.Hide(); HideHud(true); menu.SetProblem(Game.MapLoadProblem); menu.Keys(); return true; }
            // A replay plays: the world and the transport bar, no tools and no commands (13 Nov).
            if (Game.ReplayOn && replayView != null)
            {
                hints.Hide(); HideHud(true); replayView.Show(true);
                replayView.Frame(Game.Replay, ScriptedInput == null, k => k == "hero" ? "Hero" : Catalog.Row(k)?.label ?? k);
                return true;
            }
            replayView?.Show(false);
            HideHud(false);
            // While paused the keyboard belongs to the menu: Escape (or Space) carries on.
            if (pause.Open)
            {
                hints.Hide(); hoverCard?.Hide();
                if (ScriptedInput == null && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space))) { if (pause.Asking) pause.CancelAsk(); else ClosePause(); }
                return true;
            }
            return false;
        }

        // Escape and R go first to what is open over the game: the night panel, the ember tree, the Book, a bar list.
        void EscapeCloses(ref UiInput input)
        {
            // The end of night panel takes R for Replay this night while it shows.
            if (nightPanel != null && nightPanel.Showing && input.rotate) { input.rotate = false; ReplayNight(); }
            // The ember tree is open: Escape closes it and does nothing else.
            if (tech.Open && input.cancel) { tech.Hide(); input.cancel = false; }
            if (book.Open && input.cancel) { book.Hide(); input.cancel = false; }
            // Escape closes an open bar list; with a tool in hand it goes on to drop the tool too.
            if (input.cancel && bar.ListOpen) { bar.CloseList(); if (!Placement.Active) input.cancel = false; }
        }

        // The keys that work anywhere in the game: pause and speeds, unit groups, undo, the hero, copy, the bar's keys, the admin panel.
        void GlobalKeys(ref UiInput input, UiState s, bool ended, bool cardKeyUsed, bool escapeToMenu)
        {
            // Space pauses and comes back to the speed before; F1, F2, F3 pick a speed.
            if (!ended && input.pause) Send(new SetSpeed { speed = s.clock.speed > 0 ? 0 : Mathf.Max(1, speedBeforePause) });
            if (s.clock.speed > 0) speedBeforePause = s.clock.speed;
            // A plain number opens the bar's group (16 Nov, Yassine: "press 1 and then 1, I get the belt"); the saved unit
            // groups moved to Ctrl or Cmd plus a number to save and Alt plus a number to take back. On a phone the numbers
            // stay the drawer's. The speeds are F1 F2 F3 (10 Nov).
            bool unitKey = input.numberKey > 0 && (input.groupSave || input.groupRecall);
            bool numbersPickGroups = !unitKey && (touch == null || BuildMode || bar.ListOpen);
            if (!ended && unitKey) GroupKey(input, s);
            if (!ended && input.speedKey > 0) Send(new SetSpeed { speed = input.speedKey });
            if (BuildMode) input.load = false;   // Enter confirms a line there; it opens the load menu only outside it
            // A bar key picks its button when the bar is there (always with a mouse, the drawer open on a phone).
            if (escapeToMenu) { if (ended) menu.Ask(); else OpenPause(); }
            if (!ended && input.undo) UndoLast();
            // Shift+H recalls the hero; H with nowhere to show him says what to do (11 Nov).
            if (!ended && input.recall) Send(new RecallHero(), s.hero.pos);
            // H selects the hero, H twice quickly centres the camera on him and follows (14 Nov, Yassine); Shift+H stays Recall.
            if (!ended && input.findHero && !input.overUi)
            {
                bool twice = Time.unscaledTime - lastHeroKey <= HeroPortrait.DoubleClick;
                lastHeroKey = twice ? -10f : Time.unscaledTime;
                if (twice) FindHero(); else SelectHero();
            }
            // Ctrl or Cmd C: a box selection in hand as a stamp (14 Nov, Yassine); with nothing selected, the Copy tool's box.
            if (!ended && input.copy) { if (!CopyGroup()) PickTool("stamp"); }
            bool laneKey = Game.State.rangeMap && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));   // Shift+number: a Range lane, not a group
            if (!ended && !cardKeyUsed && !laneKey && ScriptedInput == null && !UiInput.CommandHeld && (touch == null || touch.DrawerOpen))
            {
                var keyed = bar.KeyPressed(numbersPickGroups);
                if (keyed != null && !bar.RefuseShort(keyed)) PickRow(keyed);   // a key on a greyed member: as a click (19 Nov)
            }
            if (Input.GetKeyDown(KeyCode.F12)) SaveScreenshot();
            ToastFrame();
            if (input.admin) admin.Toggle();
        }

        // The tool in hand, or clicks on the world with none; what the pointer says comes back in cursorText.
        void ToolFrame(UiInput input, Vector2? ground, UiState s, bool ended, ref string cursorText, ref Color cursorColor)
        {
            hoverBuilding = null;
            swordWanted = 0;
            if (!ended && Placement.Active)
            {
                Placement.WallLooks.Make = MakeWallLook;
                Placement.WallLooks.Refit = RefitWallLook;
                Placement.Update(input, ground, Game);
                cursorText = Placement.CursorText; cursorColor = Placement.CursorColor;
                if (Placement.ShowsArrows && !string.IsNullOrEmpty(cursorText)) cursorText += "\n" + PlacementTool.ArrowKey;
            }
            else if (!ended) { Placement.IdleFrame(Game); WorldClicks(input, ground, s, ref cursorText); }
            if (ended && Placement.Active) Placement.Cancel();
            bar.Active = Placement.MovingId != 0 ? null : Placement.Row;   // a building in hand for a move is no group's tool

            hero.AllowWalkClick = !IsTouch && !BuildMode && Input.touchCount == 0 && !(CameraPanning != null && CameraPanning());
            // Escape leaves build mode: drops the tool, or closes the drawer.
            if (input.cancel && touch != null && touch.DrawerOpen && !Placement.Active) touch.Close();
        }

        // Everything that only shows the state: marks, the top strip, the wave panel, advice, the bar, the selection.
        void HudFrame(UiState s)
        {
            WatchUnload(s);
            WatchTakenDown(s);
            WatchHoppers(s);
            hints.Refresh(s);
            DrawMarks(s);
            top.Moon = Game.MoonTonight;
            top.Refresh(s, phaseLength);
            if (s.rangeMap && s.dayOnly) { if (levelGoal.Showing) levelGoal.Hide(); } else levelGoal.Refresh(s);   // the Range opens every level: no level bar
            ThingCard.RangeOn = s.rangeMap; ThingCard.Counts = s.towerCounts; ThingCard.EndlessAmmo = s.endlessAmmo;
            range?.Refresh(s, Cam, CoverUnits());
            sizeCard.Refresh(s);
            // One stack at the top centre (18 Nov evening): the wave panel under the strip, the dusk or dawn banner under it, the advice under that.
            wave.Refresh(s, CoverUnits(), tonightKinds, tonightWords, tonightRifts, BossLine() ?? banners.PhaseLine);
            if (s.rangeMap && s.advice != null) s.advice = null;   // the Range: no advice (19 Nov)
            adviceLine.Refresh(s, Mathf.Max(banners.Bottom, wave.Bottom));
            faultBanner.Refresh(s);   // under the dusk or night banner while it shows
            top.VersionDown(levelGoal.Showing ? levelGoal.Height + 6f : 0f);
            CountReds(s);
            top.ShowSound(Game.IsMusicOn, Game.IsSoundsOn);
            top.ShowEmbers(s.embers);
            if (Input.GetKeyDown(KeyCode.F4)) perf.Toggle();   // the performance numbers (14 Nov); F1 to F3 are the speeds
            perf.Frame(s);
            portrait.Refresh(s.hero, CoverUnits());
            tech.Refresh(s);
            // The tutorial card sits where this line goes, and it says what comes itself.
            if (Time.frameCount % 30 == 0) top.ShowVersion(VersionPlan.Strip(Game.BuildTime, Game.BuildKind) + (s.nightTrialsOn ? "   Night trials on" : ""), safeRoot);   // which build (13 Nov); the night trials tag (16 Nov)
            // What comes tonight, for the wave panel (the strip's own Tonight chip is gone: one place tells the wave).
            if (Time.frameCount % 30 == 0)
            {
                TonightSides(s, out string sideWords);
                tonightWords = sideWords.TrimStart('.', ' ');
                if (tonightWords.Length > 0) tonightWords = char.ToLowerInvariant(tonightWords[0]) + tonightWords.Substring(1);
                tonightKinds = NightWords.Kinds(s.nextNight);
                tonightRifts.Clear();
                for (int ri = 0; ri < s.rifts.Count; ri++) if (s.rifts[ri].open && s.rifts[ri].nextWave.Count > 0) tonightRifts.Add(ri);
                top.ShowNight("");
            }
            bar.Refresh(s);
            bar.Root.gameObject.SetActive(!bar.Empty && (touch == null || touch.DrawerOpen));
            stamps?.Refresh();
            StartMenu.NoteGuided(s.tutorial);
            touch?.Refresh(s, Placement, bar);
            if (touch == null)
            {
                // The bar always fits the screen's width: with many rings open it shrinks a little.
                float room = safeRoot.rect.width - 16f;
                float k = Mathf.Min(1f, room / Mathf.Max(1f, bar.Root.sizeDelta.x));
                bar.Root.localScale = new Vector3(k, k, 1);
            }
            selection.Refresh(s);
            group.Refresh(s);
            EnemyGroupFrame(s);
        }

        // The one card: the selected building, wall, trap or unit, the resource card, the hero when nothing is selected.
        void CardsFrame(UiState s, bool ended)
        {
            SelectedThingCard(s);
            if (statsCard.ThingOpen) selection.HideFrame();   // one card: it carries the selection card's buttons
            ResourceCardFrame(s);
            bool heroShows = selection.SelectedId == 0 && !group.Active && !ended;
            hero.OnCard = !IsTouch;
            hero.Refresh(s, Cam, heroShows);
            // The hero on the one card (19 Nov) when nothing is selected; an enemy's card takes the card while it is open.
            // Not while a tool is in hand (19 Nov, 08p): the card is tall and the ground under it is where he builds.
            if (hero.OnCard && heroShows && !Placement.Active && !tech.Open && !pause.Open && (enemyCard == null || !enemyCard.Shown))
            {
                var hw = hero.CardWords(s);
                statsCard.Card.OnHero = hero.Press;
                statsCard.Card.ShowHero(s.hero, hw.status, hw.color, hw.col0, hw.col1, Catalog.heroBoostRadius);
            }
        }

        // The one card for what is selected: a building, the base, a wall, a wall ruin, a trap or a unit.
        void SelectedThingCard(UiState s)
        {
            // The building card beside the selected building.
            var cardFor = selection.SelectedId != 0 && !selection.SelectedIsUnit && !tech.Open && !pause.Open && selection.SelectedId != s.hearthfire.id ? s.buildings.Find(x => x.id == selection.SelectedId) : null;   // the base has its own card
            if (cardFor != null)
            {
                var cam = Cam;
                Vector2? spot = null;
                if (cam != null) { var q = cam.WorldToScreenPoint(Ghost.Ground(cardFor.pos, 1f)); if (q.z > 0) spot = new Vector2(q.x, q.y); }
                statsCard.Refresh(cardFor, Game, spot, canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f, safeRoot.rect.size);
            }
            else statsCard.Hide();
            // A wall, a gate or a wall ruin on the one card (18 Nov evening).
            if (cardFor == null && selection.SelectedId != 0 && !selection.SelectedIsUnit && !tech.Open && !pause.Open)
            {
                var sw = s.walls.Find(x => x.id == selection.SelectedId);
                if (selection.SelectedId == s.hearthfire.id) statsCard.Card.ShowBase(s.hearthfire, selection.BaseNote, s.Pile);
                else if (sw != null) statsCard.Card.ShowWall(sw, Catalog.Row(sw.kind));
                else
                {
                    var sr = s.wallRuins.Find(x => x.id == selection.SelectedId);
                    if (sr != null) statsCard.Card.ShowRuin(sr, Catalog.Row(sr.kind));
                    else { var st = s.traps.Find(x => x.id == selection.SelectedId); if (st != null) statsCard.Card.ShowTrap(st, Catalog.Row(st.kind)); }
                }
            }
            // A unit on the one card (19 Nov): health, reach, why it waits, how to move it, Focus first, Dismiss.
            if (selection.SelectedId != 0 && selection.SelectedIsUnit && !tech.Open && !pause.Open)
            {
                for (int i = 0; i < s.unitCount; i++)
                {
                    if (s.units[i].id != selection.SelectedId) continue;
                    var u = s.units[i];
                    string why = LightWords.Idle(u.idle);
                    string unitName = string.IsNullOrEmpty(u.kind) ? "Unit" : char.ToUpper(u.kind[0]) + u.kind.Substring(1).Replace('_', ' ');
                    statsCard.Card.ShowUnit(u, unitName, (why != null ? why + ".\n" : "") + "Right click the ground to move it. " + BarKeyMap.AttackMoveKey + " then a click: attack-move.");
                    break;
                }
            }
        }

        // The resource card, beside the tree clump, rock or deposit clicked last.
        void ResourceCardFrame(UiState s)
        {
            // The resource card (13 Nov): beside the tree clump, rock or deposit clicked last.
            if (nodeCard.Open)
            {
                if (tech.Open || pause.Open || Placement.Active || selection.SelectedId != 0) nodeCard.Hide();
                else
                {
                    var n = s.nodes.Find(x => x.id == nodeCard.NodeId);
                    Vector2? nodeSpot = null;
                    var ncam = Cam;
                    if (n != null && ncam != null) { var q = ncam.WorldToScreenPoint(Ghost.Ground(n.pos, 1f)); if (q.z > 0) nodeSpot = new Vector2(q.x, q.y) / (canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f); }
                    nodeCard.Frame(s, Catalog, nodeSpot, safeRoot.rect.size);
                }
            }
        }

        // The admin panel, minimap, overlay, banners, orders, focus, the spotlight and the alerts.
        void PanelsFrame(UiState s, UiInput input, bool ended)
        {
            admin.Refresh(s, s.hearthfire.pos);
            // The admin panel uses the same corner: the minimap steps aside while it is open.
            minimap.Root.gameObject.SetActive(!admin.Open);
            if (!admin.Open) minimap.Refresh(s, Cam, IsSeen);
            overlay.IsSeen = IsSeen;
            overlay.EnemyBars = EnemyHealthBars;
            overlay.TopCoverPx = top != null ? top.CoverPx : 0f;
            overlay.MessageBox = MessageScreenRect;
            overlay.BannerBox = banners.ScreenRect;
            overlay.Refresh(s, Cam);
            // Panels hung from the top start under what the strip covers now, in the safe area's units.
            float coverUnits = CoverUnits();
            banners.Under(Mathf.Max(coverUnits, wave.Bottom - 8f));   // under the wave panel
            nightPanel.CanReplay = s.canRetryNight;
            nightPanel.Refresh(s.nightResult, s.clock.phase);
            banners.HideEnd = nightPanel.CoversDefeat;
            banners.HideAll = nightPanel.Showing;   // the dawn banner said the same; it sat on the panel's top edge (16 Nov)
            banners.Refresh(s);
            OrdersFrame(s, input);
            FocusFrame(s, input, ended);
            if (book.Open) statsCard.Hide();   // the Book covers the game: no card over it (19 Nov shot)
            else if (statsCard.ThingOpen)
            {
                float sf = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
                statsCard.Card.Fit(safeRoot.rect.height - TopCoverPx / sf - 12f);
            }
            KnownItemsFrame(s);
            SpotlightFrame(s);
            AlertsFrame(s, input);
            EdgeAlertsFrame(s);
            HolderFrame(s);
        }

        // The words beside the pointer: a refusal first, then what the pointer is over, then the tool's own line.
        void PointerWords(UiState s, UiInput input, bool ended, string cursorText, Color cursorColor)
        {
            if (PointerNoWords != null) { SocketArrows(s); cursor.Show(pointerNo, UiKit.Bad, pointerNoAt); return; }
            SocketArrows(s);   // before the hover returns below: skipped, its arrows stayed up (14 Nov, world's perf file)
            if (input.overUi && top.RedHovered && !IsTouch) { cursor.Show(redIds.Count == 1 ? "1 building stopped. Click to go there" : redIds.Count + " buildings stopped. Click for the next", UiKit.Text, input.mouse); return; }
            if (input.overUi && statsCard.HoverTip != null && !IsTouch) { cursor.Show(statsCard.HoverTip, UiKit.Text, input.mouse); return; }
            if (input.overUi && perf.HoverTip != null && !IsTouch) { cursor.Show(perf.HoverTip, UiKit.Text, input.mouse); return; }
            if (input.overUi && FocusTip != null && !IsTouch) { cursor.Show(FocusTip, UiKit.Text, input.mouse); return; }
            if (input.overUi && top.SpeedTip != null && !IsTouch) { cursor.Show(top.SpeedTip, UiKit.Text, input.mouse); return; }
            // A picture button's words (16 Nov: pictures, not text): beside the pointer, or a moment after a tap on a phone.
            var picTip = UiKit.TipNow;
            if (picTip != null && (input.overUi || IsTouch)) { cursor.Show(picTip, UiKit.Text, IsTouch && Input.touchCount > 0 ? (Vector2)Input.GetTouch(0).position : input.mouse); return; }
            if (input.overUi && top.HoveredItem != null) { cursor.Show(top.HoveredItem + " in the pile", UiKit.Text, input.mouse); return; }
            bool showBill = !ended && Placement.Active && !(input.overUi && !Placement.Dragging);
            cursor.Show(input.overUi && !Placement.Dragging ? null : cursorText, cursorColor, input.mouse, showBill ? Placement.CursorBill : null, s.Pile);
        }

        // A step's demonstration in gold (19 Nov, Yassine: "show the animation of gold ghost of building the right belt from the
        // lumberjack to the base, one at a time"): the mark presses at the start, pieces appear one by one with the mark leading,
        // it lets go at the end, a pause, again (DemoPlan). Nothing is placed; it stops while he drags and starts over after.
        string demoFor; float demoFrom;
        public bool DemoShowing { get; private set; }   // shots
        void DemoFrame(UiTutorial tl)
        {
            bool on = tl.active && !tl.done && tl.demoKind != null && tl.demoKind == Catalog.PlainBelt?.kind && tl.demoLine.Count > 1 && !Placement.Dragging;
            DemoShowing = on;
            if (!on) { demoFor = null; return; }
            string key = tl.gameId + ":" + tl.game + ":" + tl.step;
            if (key != demoFor) { demoFor = key; demoFrom = Time.unscaledTime; }
            var line = tl.demoLine;
            int n = line.Count;
            var (shown, markAt, pressed) = DemoPlan.At(Time.unscaledTime - demoFrom, n);
            var gold = new Color(1f, 0.82f, 0.3f, 0.8f);
            float w = PlacementTool.Tile * 0.55f;
            if (shown > 0) marks.Box(Ghost.Ground(line[0], 0.08f), new Vector3(w, 0.16f, w), 0f, gold);
            for (int i = 1; i < shown; i++) marks.Bar(line[i - 1], line[i], w, 0.16f, gold);
            if (markAt < 0f) return;
            int k = Mathf.Clamp(Mathf.FloorToInt(markAt), 0, n - 1);
            var at = k + 1 < n ? Vector2.Lerp(line[k], line[k + 1], markAt - k) : line[k];
            var bright = new Color(1f, 0.92f, 0.55f, 1f);
            marks.Ring(at, pressed ? 0.55f : 0.85f, bright);
            marks.Box(Ghost.Ground(at, pressed ? 0.35f : 0.8f), new Vector3(0.22f, 0.5f, 0.22f), 45f, bright);
        }

        // Every ghost's pieces, once a frame after all of them are done (14 Nov: no GameObject per piece any more).
        void LateUpdate() => Ghost.RenderAll();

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
                var cam = Cam;
                string pose = Game?.CameraPose ?? (cam != null ? "camera at " + cam.transform.position.ToString("F1") + ", angles " + cam.transform.eulerAngles.ToString("F1") : "camera unknown");
                Debug.Log("[ui] screenshot " + file + "  " + pose);   // the pose too, so a picture can be taken again from his spot
                ToastFrame();
                toast.text = "Saved";
                toastShowAt = Time.unscaledTime + 0.15f;   // after the capture, so the toast is not in the picture
                toastUntil = toastShowAt + 1.5f;
            }
            catch (System.Exception e) { Debug.LogWarning("[ui] screenshot failed: " + e.Message); }
        }

        // A click on a greyed, too far button (13 Nov, Yassine: "say the hero needs to be closer, make it more obvious"):
        // big words in the middle of the screen for 2 s and a line from the hero to the thing.
        public const string HeroCloserWords = "The hero needs to be closer";
        Text farMessage;
        float farUntil;
        Vector2 farAt;
        public string FarMessageShown => farMessage != null && farMessage.gameObject.activeSelf ? farMessage.text : "";   // shots
        public void HeroTooFar(Vector2 at)
        {
            if (farMessage == null)
            {
                farMessage = UiKit.Label("hero closer", safeRoot, HeroCloserWords, 28, UiKit.Flame, TextAnchor.MiddleCenter, true);
                farMessage.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(700, 44));
                farMessage.raycastTarget = false;
                farMessage.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.95f);
            }
            farAt = at;
            farUntil = Time.unscaledTime + 2f;
            Refused("too_far", at);
            farMessage.transform.SetAsLastSibling();
            farMessage.gameObject.SetActive(true);
            Debug.Log("ui: too far, the hero needs to be closer to " + at);
        }

        readonly List<Vector2> joinedTiles = new List<Vector2>();
        int joinedBuilding;
        float joinedUntil;
        public bool JoinedFlashing => Time.unscaledTime < joinedUntil;   // shots
        void FlashJoined(PlaceBelt b)
        {
            joinedTiles.Clear();
            for (int i = 1; i < b.points.Count; i++)
            {
                var a = b.points[i - 1]; var c = b.points[i];
                int n = Mathf.Max(1, Mathf.RoundToInt((c - a).magnitude / PlacementTool.Tile));
                for (int k = i == 1 ? 0 : 1; k <= n; k++) joinedTiles.Add(Vector2.Lerp(a, c, k / (float)n));
            }
            joinedBuilding = b.pressedOn ?? 0;
            joinedUntil = Time.unscaledTime + 2f;
        }

        void JoinedFrame(UiState s)
        {
            if (!JoinedFlashing) return;
            float pulse = 0.45f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
            var green = new Color(0.3f, 1f, 0.4f, pulse);
            foreach (var t in joinedTiles)
                if (Picked.At(s, t, Catalog, false).kind != Picked.Kind.Building) marks.Square(t, PlacementTool.Tile * 0.9f, green);
            var bld = joinedBuilding != 0 ? s.buildings.Find(x => x.id == joinedBuilding) : null;
            if (bld != null) { var row = Catalog.Row(bld.kind); marks.Square(bld.pos, (row != null ? row.size : PlacementTool.Tile) + 0.4f, green); }
        }

        void FarMessageFrame(UiState s)
        {
            JoinedFrame(s);
            if (farMessage == null) return;
            bool on = Time.unscaledTime < farUntil;
            if (farMessage.gameObject.activeSelf != on) farMessage.gameObject.SetActive(on);
            if (on && !s.hero.dead) marks.Bar(s.hero.pos, farAt, 0.18f, 0.08f, new Color(1f, 0.6f, 0.2f, 0.85f));
        }

        // A short word in the middle of the screen, the same place F12 says Saved.
        string heldToast;   // a toast waiting while a mission shows big
        void Say(string words)
        {
            if (questLog != null && questLog.Plan.HoldsOthers) { heldToast = words; return; }
            ToastFrame();
            toast.text = words;
            toast.transform.SetAsLastSibling();   // above the ember tree and the menus
            toastShowAt = Time.unscaledTime;
            toastUntil = toastShowAt + 2f;
        }

        // The guided start (12 Nov): only what the step allows shows, lit; a building it does not name cannot be
        // opened. Last in the frame, after every panel refreshed.
        Spotlight spotlight;
        QuestLog questLog;
        ReplayView replayView;
        public QuestLog Quests => questLog;
        // For the shots' frame check: what the spotlight lights (screen rects) and the frames it drew round them.
        public List<Rect> SpotTargets => spotLit;
        public List<Rect> SpotFrames => spotlight != null ? spotlight.FrameRects() : new List<Rect>();
        readonly List<Rect> spotLit = new List<Rect>();
        readonly List<string> litTokens = new List<string>();
        int selectedSent;
        LevelGoal levelGoal;
        WavePanel wave;
        List<(string kind, int count)> tonightKinds;
        string tonightWords;
        readonly List<int> tonightRifts = new List<int>();
        FaultBanner faultBanner;
        AdviceLine adviceLine;
        public bool StripClockShown => top != null && top.ClockShown;   // shots
        public bool StripMoonShown => top != null && top.MoonShown;   // shots
        RangeOverlay range;
        public int RangeTags => range != null ? range.TagsShown : 0;   // shots
        public int RangeNumbers => range != null ? range.NumbersShown : 0;   // shots
        public FaultBanner Fault => faultBanner;   // shots
        SizeCard sizeCard;
        public WavePanel Wave => wave;   // shots
        public LevelGoal Goal => levelGoal;   // shots
        string selectedStep;
        public int SelectionSentFor => selectedSent;   // shots

        // Night replay (16 Nov): back to this night's dusk; the panel opens again on the next result.
        NightPanel nightPanel;
        public NightPanel Night => nightPanel;   // shots
        // The panel closes only when the game takes it; a refusal stays on the panel with its words (17 Nov).
        void ReplayNight() => Game.Send(new RetryNight(), r => { if (r.ok) nightPanel?.Reset(); else { SayAtPointer(Catalog.ReasonText(r.reason, Game.State, 0)); Refused(r.reason, null); } });

        // The tutorial's drawn key: what this step allows that the one before did not, until the player uses it.
        KeyHint keyHint;
        readonly Vector2[] placeRing = new Vector2[WorldPointer.MarkDots];
        const float PlaceRingMetres = 2f;
        // Building id to its drawn side and middle (map metres, size 0 unknown), from the world: marks and clicks use the larger
        // of that and the game's footprint (17 Nov).
        public System.Func<int, (float size, Vector2 centre)> DrawnSize { get => BuildingBox.Drawn; set => BuildingBox.Drawn = value; }
        // A tower's reach on the ground: the game's live range (its ammo and research) when it says, else its kind's range with
        // research, else content's; the least range in red inside. Selected strong, hovered light; placing draws its own.
        readonly UiBuildingStats ringStats = new UiBuildingStats();
        void TowerRing(UiBuilding b, BarRow row, float alpha)
        {
            if (b == null || row == null || !row.isTower || b.wrecked || Game == null) return;   // the attack ring
            float r = b.reach > 0f ? b.reach : Game.TryBuildingStats(b.id, ringStats) && ringStats.range > 0f ? ringStats.range : Game.GhostRange(b.kind);
            if (r <= 0f) r = row.range;
            if (r > 0f)
            {
                marks.Ring(b.pos, r, AttackRing(alpha));
                if (row.minRange > 0f) marks.Ring(b.pos, row.minRange, new Color(1f, 0.25f, 0.2f, alpha * 0.8f));
            }
        }

        // One colour per meaning (17 Nov, Yassine: "I also want to see the range of units as well as building"): attack orange,
        // gather green, sight blue. A building with a reach shows each of its rings.
        static Color AttackRing(float a) => new Color(1f, 0.55f, 0.2f, a);
        static Color GatherRing(float a) => new Color(0.45f, 1f, 0.45f, a);
        static Color SightRing(float a) => new Color(0.6f, 0.85f, 1f, a);
        void ReachRings(UiBuilding b, BarRow row, float alpha)
        {
            if (b == null || row == null || b.wrecked) return;
            if (row.isTower) { TowerRing(b, row, alpha); return; }
            // The game's own reach when it says (sim BuildingReach), else content's; its meaning from content's kind.
            if (row.contentKind == "extractor" || row.workRadius > 0f) { float r = b.reach > 0f ? b.reach : row.workRadius; if (r > 0f) marks.Ring(b.pos, r, GatherRing(alpha)); return; }
            if (row.contentKind == ContentWords.RoleOutpost) { float r = b.reach > 0f ? b.reach : row.sight; if (r > 0f) marks.Ring(b.pos, r, SightRing(alpha)); return; }   // every building sees a little; only a watch post's sight is its job
            if (b.reach > 0f) marks.Ring(b.pos, b.reach, SupportRing(alpha));   // a repairer's reach
        }
        static Color SupportRing(float a) => new Color(0.75f, 0.55f, 1f, a);

        // Where tonight comes from: each rift that sends tonight, by compass from the base, new when tonight is its first night
        // (17 Nov, Yassine: "before Night 2, mention to the player that there are going to be attacks on the south wall").
        readonly List<(float, bool)> tonightSides = new List<(float, bool)>();
        List<(float degrees, bool isNew)> TonightSides(UiState s, out string words)
        {
            tonightSides.Clear();
            var names = new List<string>();
            foreach (var r in s.rifts)
            {
                if (!r.open || (r.nextWave.Count == 0 && !s.wakingRifts.Contains(r.id))) continue;
                // The side it attacks (sim RiftSide, 18 Nov), else where it lies.
                string side = CompassPlan.SideWord(r.side) ?? CompassPlan.Side(s.hearthfire.pos.x, s.hearthfire.pos.y, r.pos.x, r.pos.y);
                bool isNew = RiftIsNew(s, r);
                tonightSides.Add((r.side >= 0 ? SideMath.SimToAngle(r.side) : CompassPlan.Degrees(s.hearthfire.pos.x, s.hearthfire.pos.y, r.pos.x, r.pos.y), isNew));
                if (side.Length > 0) names.Add(isNew ? CompassPlan.NewSideWords(side) : "from the " + side);
            }
            words = names.Count > 0 ? ". " + char.ToUpperInvariant(names[0][0]) + string.Join(", ", names).Substring(1) : "";
            return tonightSides;
        }
        // Tonight is this rift's first night (the day before it, by sim Rift.OpensNight).
        public static bool RiftIsNew(UiState s, UiRift r) => r.opensNight > 1 && r.opensNight == s.clock.day && s.clock.phase != UiPhase.Night;

        WorldPointer worldPointer;   // the arrow on the map over a guided step's building (16 Nov)
        public bool WorldPointerShown => worldPointer != null && worldPointer.Shown;   // shots
        public bool StripDayFits(string words) => top != null && top.DayFits(words);   // shots
        public KeyHint Keys => keyHint;   // shots
        string hintStep;
        readonly List<string> allowBefore = new List<string>(), allowNow = new List<string>();
        UiWeapon weaponAtStep;
        bool hintUsed;
        void KeyHintFrame(UiState s)
        {
            if (keyHint == null) return;
            var t = s.tutorial;
            if (!t.active || t.finished) { keyHint.Hide(); hintStep = null; allowNow.Clear(); return; }
            string step = t.game + ":" + t.step;
            if (step != hintStep)
            {
                allowBefore.Clear();
                if (hintStep != null) allowBefore.AddRange(allowNow);
                allowNow.Clear(); allowNow.AddRange(t.allow);
                hintStep = step; hintUsed = false; weaponAtStep = s.hero.weapon;
            }
            var h = KeyHintPlan.For(t.allow, allowBefore, t.text + " " + t.missionText, k => Catalog.Row(k)?.label, Catalog.ChordOf, k => k == Catalog.PlainBelt?.kind);
            if (h != null && h.Value.kind != null && Placement.Row != null && Placement.Row.kind == h.Value.kind) hintUsed = true;
            if (h != null && h.Value.point == KeyHintPlan.WeaponPoint && s.hero.weapon != weaponAtStep) hintUsed = true;
            keyHint.Refresh(hintUsed || t.done ? null : h);
        }

        void SpotlightFrame(UiState s)
        {
            if (spotlight == null) return;
            var t = s.tutorial;
            // "coverRoad" (19 Nov): while this step places a tower, the road cells its reach covers are lit.
            Placement.CoverRoad = t != null && t.active && !t.done && t.helperKind == "coverRoad";
            // The mission: big, then into the log under the strip; one popup at a time (12 Nov, Yassine).
            bool toastUp = toast != null && toast.gameObject.activeSelf;
            float logLeft = portrait != null && portrait.ScreenRect != null ? HeroPortrait.RightEdge : 8f;
            // The step card is the Tutorial's alone (19 Nov, Yassine: the tutorial is separate from the game); the plain game has none.
            questLog.Refresh(t, CoverUnits(), MissionPlan.PopupHolds(toastUp, banners.Showing, banners.ShownFor), logLeft);
            KeyHintFrame(s);
            TutorialPointerFrame(s, t);
            if (!questLog.Plan.HoldsOthers && heldToast != null) { var w = heldToast; heldToast = null; Say(w); }
            // A card opened in a tutorial tells the sim, for a "click the building" step. A new step sends the card already open
            // again (16 Nov, Yassine stuck on "read the camp's light": his camp was selected before the step began, so nothing went).
            string stepKey = t.active ? t.game + ":" + t.step : null;
            if (stepKey != selectedStep) { selectedStep = stepKey; selectedSent = 0; }
            if (t.active && selection.SelectedId != 0 && selection.SelectedId != selectedSent) { selectedSent = selection.SelectedId; Send(new SelectBuilding { id = selectedSent }); }
            if (selection.SelectedId == 0) selectedSent = 0;
            LightTheStepsButtons(s, t);
            spotlight.Apply(t, spotLit, litTokens);
        }

        // The gold arrow a step puts on the map (over a building, a unit, a hurt wall, a place) and the ring where it sends a unit.
        // Each helper of content names its own spot; a later one in this list wins over an earlier one.
        void TutorialPointerFrame(UiState s, UiTutorial t)
        {
            Vector2? at = null;
            var cam = Cam;
            bool guided = t.Guided && !t.done && cam != null, running = t.active && !t.done && cam != null;
            // A guided step that asks to click a building: over its look building until its card is open.
            if (guided && t.lookAt != 0 && selection.SelectedId != t.lookAt)
            {
                var lb = s.buildings.Find(x => x.id == t.lookAt);
                if (lb != null) AimAt(ref at, cam, lb.pos, 2.5f);
            }
            // "arrowToUnit" (16 Nov, content's "Your fire mage can move: click him, then right click by the gate"): the arrow
            // over the first unit of the step's kind until one of that kind is selected, then over the step's spot.
            if (guided && t.helperKind == "arrowToUnit" && (t.hasSpot || !string.IsNullOrEmpty(t.helperUnit)))
            {
                var world = UnitArrowSpot(s, t);
                if (world.HasValue) AimAt(ref at, cam, world.Value, 2.5f);
            }
            // "arrowToWall" (17 Nov, content's repair step "Press Y, then click the wall"): the arrow over the most hurt piece.
            if (guided && t.helperKind == "arrowToWall")
            {
                float low = 1f;
                var worst = MostHurtWall(s, ref low);
                if (worst != null) AimAt(ref at, cam, (worst.from + worst.to) / 2f, 1.5f);
            }
            // "arrowToHurt" (19 Nov, content's repair lesson): the arrow over the thing most in need, until nothing is hurt.
            if (running && t.helperKind == "arrowToHurt")
            {
                var spot = MostHurtSpot(s);
                if (spot != null) AimAt(ref at, cam, spot.Value, 1.8f);
            }
            // "arrowToBuilding" (sim 1e69c97): the arrow over the nearest building or wall piece of the helper's kind (the gate).
            // With "ui": "focus" (content's towerFocus step), once a building is selected the arrow moves to its Focus first row.
            if (guided && t.helperKind == "arrowToBuilding" && t.hasSpot)
            {
                var row = t.helperUi == "focus" && selection.SelectedId != 0 && !selection.SelectedIsUnit && focusRow != null ? focusRow.TopMiddle : null;
                if (row.HasValue) at = row;
                else AimAt(ref at, cam, t.spot, 2.5f);
            }
            // "arrowToPlace" (19 Nov, the guided opening: an arrow on the ground per step): over the step's place, the whole step.
            if (running && t.helperKind == "arrowToPlace" && t.hasSpot) AimAt(ref at, cam, t.spot, 2.5f);
            worldPointer?.Refresh(at);
            PlaceRingFrame(t, cam);
        }

        // Where a spot of the map, this high over the ground, shows on the screen. Behind the camera: at stays as it was.
        void AimAt(ref Vector2? at, Camera cam, Vector2 world, float height)
        {
            var q = cam.WorldToScreenPoint(Ghost.Ground(world, height));
            if (q.z > 0) at = new Vector2(q.x, q.y);
        }

        // "arrowToUnit": the first unit of the step's kind (or the step's spot) until one is selected, then the place to send it.
        Vector2? UnitArrowSpot(UiState s, UiTutorial t)
        {
            bool picked = false;
            for (int i = 0; i < s.unitCount; i++)
                if (selection.SelectedIsUnit && selection.SelectedId == s.units[i].id && (string.IsNullOrEmpty(t.helperUnit) ? t.hasSpot && (s.units[i].pos - t.spot).sqrMagnitude < 4f : s.units[i].kind == t.helperUnit)) { picked = true; break; }
            // Sim 1e69c97: Spot is the unit itself; the place to send it (the helper's "place", the gate side) is Place.
            if (picked) return t.hasPlace ? t.place : (Vector2?)null;
            if (t.hasSpot) return t.spot;
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].kind == t.helperUnit) return s.units[i].pos;
            return null;
        }

        // The wall piece with the smallest share of health left, under low; low comes back as its share. Null: none is hurt that much.
        static UiWall MostHurtWall(UiState s, ref float low)
        {
            UiWall worst = null;
            foreach (var w in s.walls) if (w.maxHp > 0f && w.hp < w.maxHp && w.hp / w.maxHp < low) { low = w.hp / w.maxHp; worst = w; }
            return worst;
        }

        // The thing most in need: a ruin first, else the most hurt building, tower or wall piece (its share of health left).
        Vector2? MostHurtSpot(UiState s)
        {
            Vector2? spot = null; float low = 1f;
            foreach (var b in s.buildings)
            {
                if (b.id == s.hearthfire.id) continue;
                float share = b.wrecked ? 0f : b.maxHp > 0f ? b.hp / b.maxHp : 1f;
                if (share < low - 0.001f || (b.wrecked && spot == null)) { low = share; spot = b.pos; }
            }
            var wall = MostHurtWall(s, ref low);
            if (wall != null) spot = (wall.from + wall.to) / 2f;
            return spot != null && low < 1f ? spot : null;
        }

        // The place the step sends the unit to (sim Place, the gate side): a pulsing ring on the ground, the whole step.
        void PlaceRingFrame(UiTutorial t, Camera cam)
        {
            Vector2[] ring = null;
            bool placeMark = t.helperKind == "arrowToPlace" && t.hasSpot;
            var markAt = t.hasPlace ? t.place : t.spot;
            if ((t.Guided || placeMark) && t.active && !t.done && cam != null && (t.hasPlace || placeMark))
            {
                ring = placeRing;
                for (int i = 0; i < WorldPointer.MarkDots && ring != null; i++)
                {
                    float a = i * Mathf.PI * 2f / WorldPointer.MarkDots;
                    var q = cam.WorldToScreenPoint(Ghost.Ground(markAt + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * PlaceRingMetres, 0.05f));
                    if (q.z <= 0) ring = null; else ring[i] = new Vector2(q.x, q.y);
                }
            }
            worldPointer?.RefreshMark(ring);
        }

        // A guided step lights the bar buttons it brings in, by each button's own rect.
        void LightTheStepsButtons(UiState s, UiTutorial t)
        {
            spotLit.Clear();
            if (t.Guided)
            {
                if (selection.SelectedId != 0)
                {
                    var b = s.buildings.Find(x => x.id == selection.SelectedId);
                    if (!Spotlight.MaySelect(t, selection.SelectedId, b?.kind)) selection.Clear();
                }
                // The button's own rect, never a square guessed round a point (a retina screen showed it off by half a button).
                // Only what this step brings in, until it is done (16 Nov): a kind it still allows from before stays unlit.
                litTokens.Clear();
                litTokens.AddRange(KeyHintPlan.Lit(t.allow, allowBefore, t.done || t.finished));
                foreach (var kind in Spotlight.BarOf(t, Catalog.IsBarKind))
                {
                    if (!litTokens.Contains("bar:" + kind) && !litTokens.Contains(kind)) continue;   // lit by "bar:<kind>" or by its bare name
                    var rt = bar.ButtonRect(kind);
                    if (rt != null) spotLit.Add(Spotlight.ScreenRect(rt));
                }
            }
        }

        // Screen pixels the top strip and its lines cover, for the overlay and the shots' overlap check.
        public float TopCoverPx => top != null ? top.CoverPx : 0f;
        public Text NightLabel => top?.NightLabel;   // shots: the "Tonight:" line

        // The same, measured down from the top of the safe area in canvas units.
        static readonly Vector3[] safeCorners = new Vector3[4];
        float CoverUnits()
        {
            if (top == null) return 0f;
            safeRoot.GetWorldCorners(safeCorners);
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            return Mathf.Max(0f, (safeCorners[1].y - (Screen.height - top.CoverPx)) / k);
        }

        // Takes the last placement back (Cmd Z, the Undo button on a phone).
        public void UndoLast()
        {
            int n = Placement.Undo(Game, out int kept);
            if (kept > 0) { Say(kept == 1 ? "Kept it, the take down is called off" : "Kept " + kept + ", the take downs are called off"); return; }
            Say(n == 0 ? "Nothing to undo" : n == 1 ? "Took 1 piece back" : "Took " + n + " pieces back");
        }

        void ToastFrame()
        {
            if (toast == null)
            {
                // A dark plate under the line (14 Nov, shots 20q: "Hero lost" over a building's tag was unreadable).
                toastBack = UiLook.Card("toast back", safeRoot, true);   // the card look (19 Nov)
                toastBack.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(200, 34));
                toastBack.raycastTarget = false;
                toastFade = toastBack.gameObject.AddComponent<CanvasGroup>();
                toastFade.blocksRaycasts = false;
                toast = UiLook.Label("toast", safeRoot, "Saved", 19, UiKit.Gold, TextAnchor.MiddleCenter, true);
                toast.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(200, 30));
                toast.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            }
            float now = Time.unscaledTime;
            bool on = now >= toastShowAt && now < toastUntil;
            toast.gameObject.SetActive(on);
            if (on) { var c = toast.color; c.a = Mathf.Clamp01((toastUntil - now) / 0.4f); toast.color = c; }
            // Under the phase banner while it shows, never on its title (12 Nov: "Hero lost" over "Dusk").
            float below = banners != null ? banners.Bottom : 0f;
            // Under the night or day attack line too (17 Nov, world's shot: "Day 3: you can build far..." sat on it).
            if (wave != null) below = Mathf.Max(below, wave.Bottom);
            // With no banner: under the resource strip and its "a minute" line, never on them (14 Nov shots: the plate hid the numbers).
            toast.rectTransform.anchoredPosition = new Vector2(0, below > 0f ? -below - 6f : -Mathf.Max(ToastTop, CoverUnits() + 6f));
            toastBack.gameObject.SetActive(on);
            if (on)
            {
                toastBack.transform.SetAsLastSibling(); toast.transform.SetAsLastSibling();   // over any other line of this canvas
                toastBack.rectTransform.anchoredPosition = toast.rectTransform.anchoredPosition;
                toastBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(toast.preferredWidth, toast.rectTransform.rect.width) + 40f, toast.rectTransform.rect.height + 6f);
                toastFade.alpha = toast.color.a;
                // Its box on the screen, for world's building tags to hide under it (14 Nov: "Hero lost" crossed by a tag).
                var corners = new Vector3[4]; toastBack.rectTransform.GetWorldCorners(corners);
                MessageScreenRect = new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
            }
            else MessageScreenRect = null;
        }

        // The floating message's box in screen pixels while it shows, null otherwise. World hides its tags that overlap it.
        public Rect? MessageScreenRect { get; private set; }
        Image toastBack;
        CanvasGroup toastFade;
        const float ToastTop = 112f;

        // ----- the red badge: how many buildings have stopped, a press goes to the next -----
        readonly System.Collections.Generic.List<int> redIds = new System.Collections.Generic.List<int>();
        int lastRedId;

        void CountReds(UiState s)
        {
            redIds.Clear();
            foreach (var b in s.buildings) if (b.light == UiLight.Red && !b.wrecked) redIds.Add(b.id);
            if (s.hearthfire.light == UiLight.Red) redIds.Add(s.hearthfire.id);
            top.ShowRed(redIds.Count);
        }

        void NextRed()
        {
            var s = Game.State;
            int id = LightWords.NextRed(redIds, lastRedId);
            if (id == 0) return;
            lastRedId = id;
            var b = s.buildings.Find(x => x.id == id);
            OnMinimapGo?.Invoke(b != null ? b.pos : s.hearthfire.pos);
        }

        // ----- the building card over the world, socket arrows, edit mode -----
        BuildingCard hoverCard;
        UiBuilding hoverBuilding;
        bool resumeAsked;
        Ghost socketGhost;   // made on first use: a Ghost loads its shader, which a constructor may not
        readonly System.Collections.Generic.List<UiPieceLink> arrowLinks = new System.Collections.Generic.List<UiPieceLink>();

        // Hovering a placed building with the mouse: the same card as the bar's, with the live line
        // (health, what it eats now and how many shots are left). A finger does not hover.
        void HoverCard(UiState s, UiInput input)
        {
            if (hoverCard == null) return;
            var b = hoverBuilding;
            // The selected building already shows its own card: no second one on top of it.
            if (b == null || IsTouch || input.overUi || Placement.Active || tech.Open || pause.Open || (statsCard.Open && b.id == selection.SelectedId)) { hoverCard.Hide(); return; }
            var row = Catalog.Row(b.kind);
            string live = BuildingCard.LiveLine(b, row, Catalog);
            var why = LightWords.Text(b.light, b.lightReason, b.kind);
            if (why != null && !b.wrecked) live += "\n" + why;
            hoverCard.Show(row, row != null ? row.label : b.kind, null, false, live, b.wrecked ? UiKit.Bad : UiKit.Gold);
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            var size = hoverCard.Root.sizeDelta;
            var area = safeRoot.rect.size;
            var at = new Vector2(input.mouse.x / k + 22f, input.mouse.y / k + 24f);
            at.x = Mathf.Min(at.x, area.x - size.x - 8f);
            at.y = Mathf.Min(at.y, area.y - size.y - 60f);
            hoverCard.Root.anchoredPosition = at;
        }

        // A red arrow pointing in where a belt feeds it, a blue arrow pointing out where it feeds a
        // belt: on the hovered and the selected building, and on every building while the build bar
        // has a tool in hand or the phone's drawer is open. The belts decide the sides.
        void SocketArrows(UiState s)
        {
            socketGhost ??= new Ghost("SocketArrows");
            socketGhost.Begin();
            bool all = Placement.Active || (touch != null && touch.DrawerOpen);
            foreach (var b in s.buildings)
            {
                if (b.wrecked) continue;
                var row = Catalog.Row(b.kind);
                bool overflow = ContentData.Traits(b.kind).TurnsWithR;   // the ones with a side keep a gold arrow
                bool focus = b == hoverBuilding || (!selection.SelectedIsUnit && b.id == selection.SelectedId);
                bool show = all || focus;
                if (!show || (IsSeen != null && !IsSeen(b.pos))) continue;
                float size = row != null ? row.size : PlacementTool.Tile;
                bool known = Game.TryLinks(b.id, arrowLinks);
                int front = overflow ? FrontAngle(b) : -1;
                if (overflow) FrontArrow(b, size);
                if (known)
                    foreach (var l in arrowLinks)
                        if (!(l.outFlow && SideMath.SimToAngle(l.side) == front)) PlacementTool.DrawSocketOn(socketGhost, b.pos, size, SideMath.SimToAngle(l.side), !l.outFlow);
            }
            // Laid traps: the way their stakes point, while a trap is in hand, and on the selected one (18 Nov, Yassine).
            bool trapInHand = Placement.Active && Placement.Row != null && Placement.Row.mode == PlaceMode.Trap;
                foreach (var t in s.traps)
                    if (t.facing >= 0 && (trapInHand || (!selection.SelectedIsUnit && t.id == selection.SelectedId)) && (IsSeen == null || IsSeen(t.from))) PlacementTool.DrawSocketOn(socketGhost, (t.from + t.to) / 2f, PlacementTool.Tile, SideMath.SimToAngle(t.facing), false, PlacementTool.NeutralMark, 0.9f);
            socketGhost.End();
        }

        // The overflow junction's first way, the side he set with R, as the same yellow arrow the placement ghost shows (16 Nov,
        // Yassine: "the yellow says that"), on the hovered or selected junction; its other ways out stay blue out arrows.
        static int FrontAngle(UiBuilding b) => SideMath.SimToAngle(b.filterSide >= 0 ? b.filterSide : (2 + ((b.rotation / 90) % 4 + 4) % 4) % 4);   // south (sim side 2) at rotation 0
        void FrontArrow(UiBuilding b, float size)
        {
            int front = FrontAngle(b);
            PlacementTool.DrawSocketOn(socketGhost, b.pos, size, front, false, PlacementTool.ArrowEdge, 1.4f, 0.2f);
            PlacementTool.DrawSocketOn(socketGhost, b.pos, size, front, false, PlacementTool.FrontGold, 1.4f, 0f);
        }

        // Edit mode: the selected building comes up as a ghost (R turns it), a click drops it with
        // the game's MoveBuilding, Escape or right click puts it back where it was.
        // Where the selected building or unit stands on the map, null when nothing is selected (18 Nov, world: the tall base
        // turns see-through when it hides it). World's bridge sets WorldGame.SelectedAt = ui.SelectedAt once at start.
        public Vector2? SelectedAt()
        {
            var s = Game?.State;
            if (s == null || selection == null || selection.SelectedId == 0) return null;
            int id = selection.SelectedId;
            if (selection.SelectedIsUnit) { for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == id) return s.units[i].pos; return null; }
            foreach (var b in s.buildings) if (b.id == id) return b.pos;
            return null;
        }

        // E picks the selected building up when one is selected and no tool is in hand; otherwise it
        // stays the camera's turn key (the camera checks this before turning).
        public bool EditKeyTaken => Placement != null && !Placement.Active && ((selection != null && selection.SelectedId != 0 && !selection.SelectedIsUnit) || GroupHasBuildings);

        // A box selection with at least one building: E picks the group up, the camera does not turn.
        bool GroupHasBuildings
        {
            get
            {
                if (group == null || !group.Active) return false;
                foreach (var m in group.Members) if (m.thing == GroupThing.Building) return true;
                return false;
            }
        }

        bool GroupHasWalls
        {
            get
            {
                if (group == null || !group.Active) return false;
                foreach (var m in group.Members) if (m.thing == GroupThing.Wall) return true;
                return false;
            }
        }

        // The box selection in hand as a stamp to lay copies of. False when nothing in it can be copied.
        public bool CopyGroup()
        {
            if (group == null || !group.Active) return false;
            int n = Placement.HoldGroup(Game.State, group.Members, false);
            if (n == 0) return false;
            group.Clear();
            Say("Copied " + n + " pieces: R turns it, click lays a copy");
            return true;
        }

        // The box selection's buildings and the belts between them in hand, to drop elsewhere with one MoveGroup.
        public bool MoveGroupNow()
        {
            if (!GroupHasBuildings) return false;
            int n = Placement.HoldGroup(Game.State, group.Members, true);
            if (n == 0) return false;
            group.Clear();
            return true;
        }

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
            pickScreen = input.mouse;
            // E, or the panel's Edit: the selected building in hand as a ghost.
            if (input.edit && !input.overUi && EditKeyTaken) { if (!MoveGroupNow()) EditSelected(); }
            if (Placement.Active || BuildMode) attackArmed = false;
            else if (AttackMoveFrame(input, ground, s, ref cursorText)) return;
            if (input.cancel && !hero.LoadMenuOpen) { selection.Clear(); group.Clear(); heroPicked = false; nodeCard.Hide(); attackRingId = 0; }
            if (BoxDrag(input, s)) return;
            // Units (and the hero with them) selected: a right click walks them there, or attacks the
            // enemy under it (10 Nov). One unit alone walks, not the hero (9 Nov, 13:27 game).
            if (input.rightDown && ground != null && !input.overUi && OrderRightClick(input, ground.Value, s)) return;
            // Something that can attack is selected: a sword over an enemy.
            // The sword before the click: a left click attacks with the selection, a right click with the hero too (13 Nov).
            if (ground != null && !input.overUi && (CanAttackNow(s) || CanAttackRight(s)) && EnemyAt(s, ground.Value, out _) != 0) { swordWanted = 1; cursorText = CanAttackNow(s) ? "Attack" : "Right click: attack"; }
            if (group.MoveArmed) cursorText = "Right click where they should stand";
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
                if (OrderClick(input, hit, ground.Value, s)) return;
                group.Clear();
                heroPicked = false;
                if (hit.kind == Picked.Kind.Unit) selection.Select(hit.id, true);
                else if (hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Wall || hit.kind == Picked.Kind.Ruin || hit.kind == Picked.Kind.Trap) selection.Select(hit.id, false);
                else selection.Clear();
                // A tree clump, rock or deposit: its card with what is left (13 Nov).
                if (hit.kind == Picked.Kind.Node && hit.node != null) nodeCard.Show(hit.node.id); else nodeCard.Hide();
            }
            if (hit.kind == Picked.Kind.Gap)
            {
                var belt = Catalog.PlainBelt;
                float len = (hit.to - hit.from).magnitude;
                int wood = belt != null ? belt.LineCost("wood", len / PlacementTool.Tile) : 0;   // the price is per tile
                cursorText = "Broken belt. Right click to repair it (" + wood + " wood)";
                if (input.rightDown)
                {
                    var cmd = new PlaceBelt();
                    cmd.points.Add(hit.from); cmd.points.Add(hit.to);
                    var at = hit.pos;
                    Game.Send(cmd, r => { overlay.Float(r.ok ? "Repaired" : Catalog.ReasonText(r.reason), at, r.ok ? UiKit.Good : UiKit.Bad); if (!r.ok) Refused(r.reason, at); });
                    return;
                }
            }
            if (input.rightDown && rallyClick)
                Send(new SetRally { barracksId = selection.SelectedId, pos = PlacementTool.SnapPoint(ground.Value) }, ground.Value);
            if (hit.kind == Picked.Kind.Wall)
            {
                var w = s.walls.Find(x => x.id == hit.id);
                if (w != null && w.hp < w.maxHp)
                {
                    var wr = Catalog.Row(w.kind);
                    cursorText = (wr != null ? wr.label : w.kind) + ", " + Mathf.CeilToInt(w.hp) + " of " + Mathf.CeilToInt(w.maxHp) + "\n" + SelectionPanel.WallRepairLine(w, Catalog);
                }
            }
            if (hit.kind == Picked.Kind.Building)
            {
                hoverBuilding = hit.building;
            }
            // The core has no hover card: its lantern's reason goes on the cursor.
            if (hit.kind == Picked.Kind.Hearthfire) cursorText = LightWords.Text(s.hearthfire.light, s.hearthfire.lightReason) ?? cursorText;
            var heroInput = input;
            if (rallyClick) heroInput.rightDown = false;
            hero.World(heroInput, ground, hit, s, ref cursorText);
        }

        // ----- the box selection: left drag with nothing in hand -----
        bool boxArmed, boxOn;
        Vector2 boxStart;
        Image boxImage;
        readonly List<int> boxBuildings = new List<int>(), boxWalls = new List<int>(), boxUnits = new List<int>();
        public bool BoxSelecting => boxOn;

        // True while the drag is a box (the click under it is not a click then). On release, the
        // things inside: one becomes the normal selection, several the group panel.
        bool BoxDrag(UiInput input, UiState s)
        {
            if (touch != null) return false;   // a finger slides the map
            if (input.leftDown && !input.overUi) { boxArmed = true; boxStart = input.mouse; }
            if (!boxArmed) { ShowBox(false, default); return false; }
            if (input.leftHeld && !boxOn && (input.mouse - boxStart).magnitude > 10f) boxOn = true;
            var r = Rect.MinMaxRect(Mathf.Min(boxStart.x, input.mouse.x), Mathf.Min(boxStart.y, input.mouse.y), Mathf.Max(boxStart.x, input.mouse.x), Mathf.Max(boxStart.y, input.mouse.y));
            if (boxOn) ShowBox(true, r);
            if (input.leftUp || !input.leftHeld)
            {
                bool was = boxOn;
                boxArmed = boxOn = false;
                ShowBox(false, default);
                if (was) { PickInBox(r, s, input.shift); return true; }
            }
            return boxOn;
        }

        void PickInBox(Rect r, UiState s, bool add)
        {
            if (!Game.TryPickInRect(r, boxBuildings, boxWalls, boxUnits)) ProjectInBox(r, s);
            var list = GroupPanel.From(s, Catalog, boxBuildings, boxWalls, boxUnits, IsSeen);
            // The hero comes too when the box holds him (10 Nov).
            var cam = Cam;
            if (!s.hero.dead && cam != null)
            {
                var q = cam.WorldToScreenPoint(Ghost.Ground(s.hero.pos, 1f));
                if (q.z > 0 && r.Contains(new Vector2(q.x, q.y))) list.Insert(0, OrderPlan.Hero);
            }
            // Nothing of ours in the box but monsters (19 Nov): the monsters as a group.
            if (list.Count == 0 && !add) { var en = EnemiesIn(r, s); if (en.Count > 0) { SelectEnemies(en); return; } }
            // Shift: the box adds to what was selected.
            if (add) list = OrderPlan.Merge(Selected(s, true), list);
            SetSelected(list, s, true);
        }

        // The game could not tell: the middles through our own camera, on flat ground.
        void ProjectInBox(Rect r, UiState s)
        {
            boxBuildings.Clear(); boxWalls.Clear(); boxUnits.Clear();
            var cam = Cam;
            if (cam == null) return;
            bool In(Vector2 p, float up) { var q = cam.WorldToScreenPoint(Ghost.Ground(p, up)); return q.z > 0 && r.Contains(new Vector2(q.x, q.y)); }
            foreach (var b in s.buildings) if (In(b.pos, 1f)) boxBuildings.Add(b.id);
            foreach (var w in s.walls) if (In((w.from + w.to) / 2f, 1f)) boxWalls.Add(w.id);
            foreach (var wr in s.wallRuins) if (In((wr.from + wr.to) / 2f, 1f)) boxWalls.Add(wr.id);   // ruins ride with the walls: Restore builds them back
            for (int i = 0; i < s.unitCount; i++) if (In(s.units[i].pos, 0.8f)) boxUnits.Add(s.units[i].id);
        }

        void ShowBox(bool on, Rect r)
        {
            if (boxImage == null)
            {
                if (!on) return;
                boxImage = UiKit.Image("SelectBox", transform, new Color(0.4f, 1f, 0.4f, 0.12f));
                boxImage.raycastTarget = false;
                var o = boxImage.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.4f, 1f, 0.4f, 0.9f); o.effectDistance = new Vector2(2, -2);
                var rt = boxImage.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            }
            boxImage.gameObject.SetActive(on);
            if (!on) return;
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            boxImage.rectTransform.anchoredPosition = r.min / k;
            boxImage.rectTransform.sizeDelta = r.size / k;
            boxImage.rectTransform.SetAsLastSibling();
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
            EnemyGroupMarks(s);
            FarMessageFrame(s);   // a too far click: the line from the hero to the thing, and the words
            SelectionMarks(s);
            TutorialMarks(s);

            BeltMarks(s);
            if (hero.MoveMarkerAge < 0.7f)
            {
                float k = 1f - hero.MoveMarkerAge / 0.7f;
                marks.Square(hero.MoveMarker, 0.6f + 0.8f * k, new Color(0.4f, 1f, 0.4f, k));
            }
            GroupMarks(s);
            BuildQueueMarks(s);
            // Make gate hovered (19 Nov): the pieces that would become the gate, lit gold on the ground.
            var gp = statsCard.Card.GatePreview;
            if (gp != null) foreach (var piece in gp) marks.Square((piece.from + piece.to) / 2f, Mathf.Max(PlacementTool.Tile * 0.9f, (piece.to - piece.from).magnitude), new Color(1f, 0.82f, 0.3f, 0.75f));
            if (heroPicked && !s.hero.dead) { marks.Square(s.hero.pos, 1.4f, new Color(0.4f, 1f, 0.4f, 0.9f)); if (s.hero.range > 0f) marks.Ring(s.hero.pos, s.hero.range, AttackRing(0.85f)); }   // clicked on his own (11 Nov)
            // A hovered tower's reach, lighter than a selected one's (17 Nov, Yassine: "When I click on a turret, I want to see its
            // range. Or even when I hover them").
            if (hoverBuilding != null && hoverBuilding.id != selection.SelectedId && !Placement.Active) ReachRings(hoverBuilding, Catalog.Row(hoverBuilding.kind), 0.4f);
            HeroRingOn = !s.hero.dead && selection.SelectedId == 0 && !group.Active;
            marks.End();
        }

        // The attack order's red ring, and the selected unit or building with its reach and rally flag.
        void SelectionMarks(UiState s)
        {
            // The enemy the last attack order went at: a red ring until it dies or another order goes out (13 Nov).
            if (attackRingId != 0)
            {
                bool alive = false;
                for (int i = 0; i < s.enemyCount; i++)
                    if (s.enemies[i].id == attackRingId) { alive = true; marks.Ring(s.enemies[i].pos, 0.9f, new Color(1f, 0.25f, 0.2f, 0.95f)); break; }
                if (!alive) attackRingId = 0;
            }
            if (selection.SelectedId != 0)
            {
                if (selection.SelectedIsUnit)
                {
                    for (int i = 0; i < s.unitCount; i++)
                        if (s.units[i].id == selection.SelectedId) { marks.Square(s.units[i].pos, 1.2f, new Color(0.4f, 1f, 0.4f, 0.9f)); if (s.units[i].range > 0f) marks.Ring(s.units[i].pos, s.units[i].range, AttackRing(0.85f)); }
                }
                else
                {
                    var b = s.buildings.Find(x => x.id == selection.SelectedId);
                    if (b != null)
                    {
                        var row = SelectedBox(b);
                        ReachRings(b, row, 0.85f);
                        if (b.hasRally) { marks.Bar(b.pos, b.rally, 0.08f, 0.05f, new Color(1f, 0.85f, 0.3f, 0.7f)); marks.Box(Ghost.Ground(b.rally, 0.9f), new Vector3(0.15f, 1.8f, 0.15f), 0, new Color(1f, 0.85f, 0.3f, 0.95f)); }
                    }
                }
            }
        }

        // What a tutorial step draws on the ground: the old glowing line, the gold demonstration, the suggested places.
        void TutorialMarks(UiState s)
        {
            // First Night's glowing line, once the player stalls on it.
            var tl = s.tutorial;
            // Old First Night only: a guided step is free (12 Nov), and a straight gold line from giver to taker
            // read as "lay it here" beside the real route ghost.
            if (tl.active && tl.stalled && !tl.done && tl.isLine && !TopStrip.GuidedGame(s)) marks.Bar(tl.from, tl.to, 0.5f, 0.1f, new Color(1f, 0.85f, 0.3f, 0.8f));
            // The step's suggested places (19 Nov, the first day: "3 spots highlighted in gold on the ground where a lumber camp could
            // go"): a gold square on the ground each, the size of the building the step places, softly pulsing.
            DemoFrame(tl);
            if (tl.active && !tl.done && tl.spots.Count > 0)
            {
                float side = Catalog.Row(tl.spotsKind ?? tl.barKind)?.size ?? 2f;
                float glow = 0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
                foreach (var sp in tl.spots)
                {
                    marks.Box(Ghost.Foot(sp, side / 2f, 0.03f), new Vector3(side, 0.06f, side), 0, new Color(1f, 0.82f, 0.3f, glow));
                    marks.Square(sp, side, new Color(1f, 0.85f, 0.3f, 0.95f));
                }
            }
        }

        // Belts that need a look: a post where one ends in the open or is refused, dashes where a piece broke.
        void BeltMarks(UiState s)
        {
            // A belt that ends in the open: a small yellow post at its end, items will stop there. One that ends at a building
            // that does not take what comes (17 Nov, a belt into the main base, jammed): the same post, red.
            foreach (var b in s.belts)
            {
                if ((!b.deadEnd && !b.endRefused) || (IsSeen != null && !IsSeen(b.to))) continue;
                marks.Box(Ghost.Ground(b.to, 0.5f), new Vector3(0.35f, 1f, 0.35f), 0, b.endRefused ? new Color(1f, 0.3f, 0.2f, 0.95f) : new Color(1f, 0.8f, 0.2f, 0.9f));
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
        }

        // A box selection: every member marked on the ground.
        void GroupMarks(UiState s)
        {
            // The hero's ground ring belongs to the world renderer; the UI only says when it is on.
            // A box selection: every member marked, a wall piece along its length.
            foreach (var m in group.Members)
            {
                if (m.thing == GroupThing.Wall) { var w = s.walls.Find(x => x.id == m.id); if (w != null) marks.Bar(w.from, w.to, 0.7f, 0.06f, new Color(0.4f, 1f, 0.4f, 0.9f)); }
                else if (m.thing == GroupThing.Unit) { for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == m.id) marks.Square(s.units[i].pos, 1.2f, new Color(0.4f, 1f, 0.4f, 0.9f)); }
                else if (m.thing == GroupThing.Hero) { if (!s.hero.dead) marks.Square(s.hero.pos, 1.4f, new Color(0.4f, 1f, 0.4f, 0.9f)); }
                else { var b = s.buildings.Find(x => x.id == m.id); if (b != null) SelectedBox(b); }
            }
        }

        // The green square round a selected building, a little wider than its footprint. Gives back its bar row.
        BarRow SelectedBox(UiBuilding b)
        {
            var row = Catalog.Row(b.kind);
            var box = BuildingBox.Of(b.id, b.pos, row != null ? row.size : PlacementTool.Tile);
            marks.Square(box.centre, box.side + 0.6f, new Color(0.4f, 1f, 0.4f, 0.9f));
            return row;
        }

        // What the hero still has to walk to and build, drawn pale on the ground.
        void BuildQueueMarks(UiState s)
        {
            // The hero's queued builds (17 Nov, Yassine: placing out of reach is accepted, he walks there and builds): each a pale
            // ghost (a building's box, a wall's line, a ring on a piece to mend), a line from him to the first and on to the next.
            if (s.buildQueue.Count > 0 && !s.hero.dead)
            {
                var ghost = new Color(0.55f, 0.8f, 1f, 0.45f);
                var path = new Color(0.55f, 0.8f, 1f, s.walkingToBuild ? 0.85f : 0.45f);
                Vector2 prev = s.hero.pos;
                foreach (var q in s.buildQueue)
                {
                    if (q.belt != null && q.belt.Count >= 2) { for (int i = 1; i < q.belt.Count; i++) marks.Bar(q.belt[i - 1], q.belt[i], 0.6f, 0.15f, ghost); }   // a belt walked along and laid stretch by stretch
                    else if (q.wall) marks.Bar(q.from, q.to, 0.5f, 0.8f, ghost);
                    else if (q.repairId != 0) marks.Ring(q.spot, 1f, new Color(0.45f, 1f, 0.45f, 0.7f));
                    else { float side = Catalog.Row(q.kind)?.size ?? PlacementTool.Tile; marks.Box(Ghost.Foot(q.pos, side / 2f, 0.6f), new Vector3(side, 1.2f, side), q.rotation, ghost); }
                    marks.Bar(prev, q.spot, 0.08f, 0.05f, path);
                    prev = q.spot;
                }
            }
        }
    }
}
