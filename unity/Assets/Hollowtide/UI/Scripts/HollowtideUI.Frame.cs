using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // One frame of the screens, step by step: the bar follows the game, menus, keys, the tool in hand, the panels, the cards, the pointer's words.
    public partial class HollowtideUI
    {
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
            // The end of run screen is up (21 Nov): letters go to the name box, not to the game (the rest is off once a run ended).
            if (runEnd != null && runEnd.Showing) { input.cancel = false; input.admin = false; input.rotate = false; }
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
            if (menu != null && menu.Open) { replayView?.Show(false); StopWatching(); hints.Hide(); HideHud(true); menu.SetProblem(Game.MapLoadProblem); menu.Keys(); return true; }
            // A replay plays: the world and the transport bar, no tools and no commands (13 Nov).
            if (Game.ReplayOn && replayView != null) { FilmFrame(Game.State); return true; }
            StopWatching();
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

        // A film plays (13 Nov; 22 Nov, Yassine: the replay "lacks information", "I cannot see the resources"): every panel a live game
        // shows, read from the film's own state by the same frame steps (the strip, the wave, the fire, the cards, health and ammo, the
        // hero), and nothing to press: no tool, no keys, the build bar and the strip's buttons hidden, every other control greyed. The
        // transport bar drives it. Leaving the film gives every control back.
        bool watching;
        void FilmFrame(UiState s)
        {
            if (!watching) { watching = true; ClearPicks(); Placement.Cancel(); }
            HideHud(false);
            if (s.clock.phase != seenPhase) { seenPhase = s.clock.phase; phaseLength = Mathf.Max(1f, s.clock.secondsLeftInPhase); }
            bool ended = s.result != UiRunResult.Playing;
            top.Watch(true);
            top.Known = null;   // every item the film's pile holds, not the ones known in the game left behind
            var none = default(UiInput);
            // Clicks pick as in the game, read only (23 Nov, replay-click): the group's rows narrow it, its actions are gone.
            group.ReadOnly = true;
            DockForFilm(true);
            bool escapeTaken = FilmClicks(ScriptedInput ?? UiInput.FromMouse(), s);
            HudFrame(s);
            CardsFrame(s, ended);
            PanelsFrame(s, none, ended);
            bar.Root.gameObject.SetActive(false);
            LockControls(true);
            replayView.Show(true);
            replayView.Root.SetAsLastSibling();   // nothing drawn on the HUD ever covers the play bar and Back to list
            replayView.Frame(Game.Replay, ScriptedInput == null && !escapeTaken, k => k == "hero" ? "Hero" : Catalog.Row(k)?.label ?? k);
            if (replayView.Slim) CleanFilm(s);
        }

        // A touch screen's film is a clean view (24 Nov, his phone: the panels covered the film): every panel fades but the slim
        // bar, unless its Panels switch is on; the minimap shows small only with its Map switch. Both start off with each film.
        bool filmPanels, filmMap;
        void CleanFilm(UiState s)
        {
            var c = s.clock;
            replayView.SetTop(ReplayPlan.SlimTop(c.phase == UiPhase.Night, c.day, c.nightCount, c.secondsLeftInPhase,
                s.nightEnemiesLeft, s.hearthfire.hp, s.hearthfire.maxHp, top.FirstPile(k => Catalog.Row(k)?.label ?? k)), filmPanels, filmMap);
            FadePanels(!filmPanels);
            minimap.Root.localScale = Vector3.one * (filmPanels ? 1f : 0.6f);
        }
        void FadePanels(bool clean)
        {
            foreach (Transform t in safeRoot)
                if (t != menu.Root && t != replayView.Root) Fade(t, clean && !(filmMap && t == minimap.Root));
        }
        void StopWatching()
        {
            if (!watching) return;
            watching = false;
            group.ReadOnly = false;
            DockForFilm(false);
            ClearPicks();   // the film's buildings are not the game's
            top.Watch(false);
            LockControls(false);
            if (replayView.Slim) { FadePanels(false); minimap.Root.localScale = Vector3.one; filmPanels = filmMap = false; }
        }
        // How far below the top edge a panel hung from the top left reaches (canvas units), 0 when it is not on screen.
        static float BelowTop(RectTransform r) => r != null && r.gameObject.activeInHierarchy ? -r.anchoredPosition.y + r.sizeDelta.y : 0f;

        // In a film the one card and the group panel stand on the play bar, not under it, and every card button hides
        // (CardPlan.Shows); after it they go back down to the build bar's level.
        float groupFoot = -1f;
        void DockForFilm(bool on)
        {
            ThingCard.Film = on;
            var card = statsCard.Card.Root;
            card.anchoredPosition = new Vector2(card.anchoredPosition.x, on ? ReplayPlan.DockFoot : ThingCard.Foot);
            var g = group.Root;
            if (groupFoot < 0f) groupFoot = g.anchoredPosition.y;
            g.anchoredPosition = new Vector2(g.anchoredPosition.x, on ? ReplayPlan.DockFoot : groupFoot);
        }
        // Greys every control on the HUD but the transport bar, the menu and the group panel (read only in a film: its rows narrow
        // the group, its actions are hidden). A panel made meanwhile is caught on the next frame.
        void LockControls(bool on)
        {
            foreach (Transform c in safeRoot)
            {
                if (c == menu.Root || c == replayView.Root || c == group.Root) continue;
                var g = c.GetComponent<CanvasGroup>();
                if (g == null) { if (!on) continue; g = c.gameObject.AddComponent<CanvasGroup>(); }
                g.interactable = !on;
            }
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
            // H selects the hero, H twice quickly centres the camera on him and follows (14 Nov, Yassine).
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
            if (AdminPanel.Offered && Input.GetKeyDown(KeyCode.F12)) SaveScreenshot();
            ClearCapToast(Game.State);
            ToastFrame();
            if (input.admin) admin.Toggle();
        }

        // The tool in hand, or clicks on the world with none; what the pointer says comes back in cursorText.
        void ToolFrame(UiInput input, Vector2? ground, UiState s, bool ended, ref string cursorText, ref Color cursorColor)
        {
            hoverBuilding = null;
            swordWanted = 0; materialWanted = null; hero.HalfArrow = 0; hero.HalfId = 0; hero.HalfItem = null;
            if (!ended && Placement.Active)
            {
                Placement.WallLooks.Make = MakeWallLook;
                Placement.WallLooks.Refit = RefitWallLook;
                Placement.WallLooks.MakeBuilding = MakeBuildingLook;
                Placement.Update(input, ground, Game);
                cursorText = Placement.CursorText; cursorColor = Placement.CursorColor;
                if (Placement.ShowsArrows && !string.IsNullOrEmpty(cursorText)) cursorText += "\n" + PlacementTool.ArrowKey(ArrowKeyWords.Yellow(Placement.PlacingFilter));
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
            // The hint line speaks to the player, not to someone watching a film (22 Nov, design); and a film must not use up the
            // once-a-launch hints of the player's own game.
            if (watching) hints.Hide(); else hints.Refresh(s);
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
            adviceLine.Refresh(s, portrait.Root);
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
            if (!watching) StartMenu.NoteGuided(s.tutorial);   // a film is not the player's own guided game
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
                    else
                    {
                        var st = s.traps.Find(x => x.id == selection.SelectedId);
                        if (st != null) statsCard.Card.ShowTrap(st, Catalog.Row(st.kind));
                        else { var sb = s.belts.Find(x => x.id == selection.SelectedId); if (sb != null) statsCard.Card.ShowBelt(sb, Catalog.PlainBelt); }   // a belt tile on the one card (26 Nov, FTT-251)
                    }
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
            if (!admin.Open) minimap.Refresh(s, Cam);
            overlay.EnemyBars = EnemyHealthBars;
            overlay.TopCoverPx = top != null ? top.CoverPx : 0f;
            overlay.MessageBox = MessageScreenRect;
            overlay.BannerBox = banners.ScreenRect;
            overlay.Refresh(s, Cam);
            // Panels hung from the top start under what the strip covers now, in the safe area's units.
            float coverUnits = CoverUnits();
            banners.Under(Mathf.Max(coverUnits, wave.Bottom - 8f));   // under the wave panel
            nightPanel.CanReplay = s.canRetryNight;
            nightPanel.ScoreNext = RunBoardPlan.Counts(s.score, s.clock.nightCount, s.tutorial.active, Game.RunCounts) && Game.RunBoard != null;
            // A film never shows the night result or the run end (23 Nov, Yassine: at a film's end "I can't click exit or
            // anything"): both dim the whole screen over the play bar. The bar's own line says the film is over.
            nightPanel.Refresh(watching ? null : s.nightResult, s.clock.phase);
            if (watching) runEnd.Hide(); else if (!nightPanel.CoversDefeat) runEnd.Refresh(s, Game);
            banners.HideEnd = nightPanel.CoversDefeat || nightPanel.ScoreNext;   // a run on the board ends on RunEnd, never the old game over
            banners.HideAll = nightPanel.Showing;   // the dawn banner said the same; it sat on the panel's top edge (16 Nov)
            banners.Refresh(s);
            OrdersFrame(s, input);
            FocusFrame(s, input, ended);
            if (book.Open) statsCard.Hide();   // the Book covers the game: no card over it (19 Nov shot)
            else if (statsCard.ThingOpen)
            {
                float sf = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
                float lowest = Mathf.Max(TopCoverPx / sf, Mathf.Max(BelowTop(portrait.Root), watching ? BelowTop(replayView.NumbersBox) : 0f));
                statsCard.Card.Fit(CardPlan.CardRoom(safeRoot.rect.height, statsCard.Card.Root.anchoredPosition.y, lowest));
            }
            if (!watching) KnownItemsFrame(s);   // a film's pile never adds to the items known in the player's own game
            SpotlightFrame(s);
            AlertsFrame(s, input);
            EdgeAlertsFrame(s);
            HolderFrame(s);
            WorksIconFrame();   // FTT-509: the item of the node a mine or camp ghost will work
        }

        // The words beside the pointer: a refusal first, then what the pointer is over, then the tool's own line.
        void PointerWords(UiState s, UiInput input, bool ended, string cursorText, Color cursorColor)
        {
            ghostPrice.Show(null, UiKit.Text, Vector2.zero, null, null);   // shown again below when a building ghost is in hand
            rotateBadge.Hide();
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
            // One building ghost in hand: its price floats over it (with the slope line on a ramp); the pointer keeps the words.
            var slopeLine = Placement.SlopeExtra != null ? Catalog.Words.SlopeLine(Placement.SlopeExtra) : null;
            BuildBar.SlopeNote = (Placement.Row?.kind, slopeLine);
            var cam = Cam;
            var ghostAt = showBill && Placement.GhostTop is Vector3 gt && cam != null ? cam.WorldToScreenPoint(gt) : Vector3.zero;
            bool overGhost = ghostAt.z > 0f && Placement.CursorBill.Count > 0;
            if (overGhost)
            {
                ghostPrice.Show(slopeLine, UiKit.Text, new Vector2(ghostAt.x, ghostAt.y), Placement.CursorBill, s.Pile, true);
                var (mid, top) = ghostPrice.TopMiddle;
                rotateBadge.Show(Placement.RotateLine, mid, top);   // card rotate-hint, FTT-529: the R keycap on its own box above the price
            }
            cursor.Show(input.overUi && !Placement.Dragging ? null : cursorText, cursorColor, input.mouse, showBill && !overGhost ? Placement.CursorBill : null, s.Pile);
        }
    }
}
