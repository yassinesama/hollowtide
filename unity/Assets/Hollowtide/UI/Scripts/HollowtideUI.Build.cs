using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Building every screen once, in draw order: the canvas, the strip and bar, selection and cards, menus, the tutorial's parts, the phone layout.
    public partial class HollowtideUI
    {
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
            if (IsTouch) gameObject.GetComponent<CanvasScaler>().referenceResolution = TouchReference;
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
            BuildBar.OnShort = w => { Say(w, UiKit.Bad); Refused("short", null); };   // a greyed member pressed (19 Nov), in red (23 Nov)
            // A click with a capped kind at its cap (23 Nov, camp-cap): nothing is placed, the words in red until the cap rises.
            PlacementTool.OnCapRefused = (kind, w) => { Say(w, UiKit.Bad); capToastFor = kind; Refused("at_limit", null); };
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
            ghostPrice = new CursorLabel(canvas) { catalogForBill = Catalog };
            rotateBadge = new RotateBadge(canvas, Catalog);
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
            hero.HalfAt = (id, at) => Game.StoreHalfAt(id, at);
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
            pause.KindLabel = k => Catalog.Row(k)?.label;   // FTT-485: the Keys list names each bar letter's building
            // Exit game (12 Nov, Yassine): the save first, then the app closes.
            pause.OnExit = () => { Debug.Log("ui: exit game from the pause menu, saving first"); Game.SaveAndLeave(QuitApp); };
            menu.Game = () => Game;
            // The replay viewer (13 Nov): the list starts one, the bar drives it, Back returns to the list.
            replayView = new ReplayView(safeRoot, IsTouch);   // a touch screen gets the clean slim form (24 Nov)
            replayView.OnPanels = () => filmPanels = !filmPanels;
            replayView.OnMap = () => filmMap = !filmMap;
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
            menu.OnContinue = done => { banners.SetRestarting(true); StartWithPicture(() => Game.ContinueSave(() => { done(); NewRunReady(); startPending = false; var mm = Game.ResumeMismatch; if (!string.IsNullOrEmpty(mm)) Say(mm); }), cover: false); };   // the menu's load panel is its picture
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
            // The leaderboard (21 Nov): the end of a run with its name box, and the board the menu opens.
            runEnd = new RunEnd(safeRoot);
            runEnd.OnRetry = PlayAgain;
            runEnd.OnMenu = BackToMenu;
            runEnd.EnemyName = k => Catalog.EnemyName(k);
            boardPanel = new BoardPanel(safeRoot);
            menu.OnBoard = () => boardPanel.Show(Game.RunBoard);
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
                if (Game.State.belts.Exists(x => x.id == id)) { var bt = Game.State.belts.Find(x => x.id == id); Send(new UpgradeBeltRun { id = id }, (bt.from + bt.to) / 2f); return; }   // FTT-290: a belt tile upgrades its whole run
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

        // Proof scenes (FTT-485): the pause menu with its Keys card open, and that card's rows as text.
        public string OpenKeys() { OpenPause(); pause.Keys.Show(pause.KindLabel); return pause.Keys.Words; }
    }
}
