using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The start menu (11 Nov: shown first, before any map loads). Continue (only with a save, "Night 3,
    // Mountain hold"), Play: The abbey big (16 Nov, Yassine: the jam game), the guided start smaller, a replay row for each guided game, and a small Tests
    // group of maps. 1 to 5 pick them with a keyboard. After a pick a loading bar follows the game's LoadProgress. In game the
    // pause menu's "Back to menu" saves and comes here. A save from an older version offers Continue
    // (old version) or New game, 1 and 2 on a keyboard.
    public class StartMenu
    {
        public const string Play = "play", Sandbox = "sandbox";
        public const string MapPrefix = "map:";
        // The guided start (12 Nov, Yassine): "guided:" plays tutorial.json's "start" game, then Next game goes on;
        // "guided:<id>" replays one. The two ids the replay row offers, and the keys that remember a finished one.
        public const string GuidedStart = MenuPlan.GuidedStart, GuidedWood = MenuPlan.GuidedWood, GuidedStone = MenuPlan.GuidedStone;
        const string DoneKey = "hollowtide.guided.done.";

        // Credit lines the licences ask for, word for word from docs/sound/CREDITS.md. Add a line here for anything new.
        public static readonly string[] CreditLines =
        {
            "Thatched Villagers Kevin MacLeod (incompetech.com) Licensed under Creative Commons: By Attribution 4.0 License http://creativecommons.org/licenses/by/4.0/",
            "Grass footsteps: \"Footsteps on different surfaces\" by congusbongus (https://opengameart.org/content/footsteps-on-different-surfaces), made from \"footstep-grass.wav\" by swuing (https://freesound.org/people/swuing/sounds/38874/). Licence: CC-BY 3.0 (https://creativecommons.org/licenses/by/3.0/). Cut and levelled for this game.",
            "Models by KayKit and Quaternius, CC0",
        };

        readonly RectTransform root, choices, question, resume, credits, loading, testsRow, replays, replayRows, replayContent;
        readonly Text replayEmpty;
        readonly System.Collections.Generic.List<GameObject> replayLines = new System.Collections.Generic.List<GameObject>();
        public System.Action OnBoard;   // the Leaderboard button (21 Nov)
        public System.Action<string> OnReplay;   // start this replay (the game loads it, then the menu closes)
        readonly Image shade, loadFill;
        // The still picture behind the start menu (19 Nov, Yassine: "it should just be an image, a screen static", no map under
        // it). Backdrop when set, else world's World/menu_backdrop (the abbey at dusk, no HUD), else the dark ground alone.
        public static Texture2D Backdrop;
        readonly RawImage picture;
        readonly AspectRatioFitter pictureFit;
        public bool PictureShown => picture != null && picture.gameObject.activeSelf && picture.texture != null;   // shots
        readonly Text loadWords, testsHead;
        readonly Button continueButton, rangeButton;
        readonly Text normalHead, replayHead;
        // One per MenuPlan.Games entry, with its line under it (1 Dec, FTT-526).
        readonly System.Collections.Generic.List<Button> gameButtons = new System.Collections.Generic.List<Button>();
        readonly System.Collections.Generic.List<Text> gameLines = new System.Collections.Generic.List<Text>();
        readonly RectTransform replayRow;
        readonly Text continueLine;
        readonly System.Collections.Generic.List<RectTransform> footer = new System.Collections.Generic.List<RectTransform>();   // Credits, Leaderboard, Replays, Exit: below the Tests grid (FTT-266)
        readonly System.Collections.Generic.List<Button> testButtons = new System.Collections.Generic.List<Button>();
        // The game behind the menu: a save to continue, the test maps, the loading progress.
        public System.Func<IUiGame> Game;
        public System.Action<System.Action> OnContinue;
        // "Test: his builds" (14 Nov, design): plays back Yassine's reported belt gestures in the watch scene. Set by the
        // game (world's MainBoot, from UiGameBridge.StartWatch); the entry is hidden while it is null.
        public static System.Action StartWatch;
        public const string HisBuildsWords = "Test: his builds";
        public System.Action OnExit;   // quit the app (the start menu has nothing unsaved)   // resume the save, then the callback when it stands
        string testsBuiltFor;
        readonly System.Action<string> onStart;
        readonly System.Action<bool> onPause;   // true: stop the world, false: carry on

        public bool Open => root.gameObject.activeSelf;

        // A map that could not load (19 Nov): one plain line low on the menu, in the flame colour; null hides it.
        Text problem;
        public string ProblemWords => problem != null && problem.gameObject.activeSelf ? problem.text : "";   // shots
        public void SetProblem(string words)
        {
            bool on = !string.IsNullOrEmpty(words);
            if (problem == null)
            {
                if (!on) return;
                problem = UiLook.Label("map problem", root, "", 17, UiKit.Flame, TextAnchor.MiddleCenter);
                problem.horizontalOverflow = HorizontalWrapMode.Wrap;
                problem.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(-120, 48));
                problem.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            }
            if (on) { problem.text = words; problem.transform.SetAsLastSibling(); }
            if (problem.gameObject.activeSelf != on) problem.gameObject.SetActive(on);
        }
        public RectTransform Root => root;

        public StartMenu(Transform parent, bool touch, System.Action<string> onStart, System.Action<bool> onPause)
        {
            this.onStart = onStart; this.onPause = onPause;
            string K(string key) => touch ? "" : key + "   ";   // a phone has no 1 2 3
            var holder = UiKit.Image("Menu", parent, new Color(0, 0, 0, 0));
            holder.raycastTarget = true;
            root = holder.rectTransform;
            root.Fill();
            // The picture fills the screen, cut rather than stretched, under the shade that darkens it.
            var frameRect = UiKit.Rect("picture frame", root).Fill();
            frameRect.gameObject.AddComponent<RectMask2D>();
            picture = new GameObject("picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            picture.transform.SetParent(frameRect, false);
            picture.rectTransform.anchorMin = picture.rectTransform.anchorMax = picture.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            picture.raycastTarget = false;
            pictureFit = picture.gameObject.AddComponent<AspectRatioFitter>();
            pictureFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            picture.gameObject.SetActive(false);
            shade = UiKit.Image("backdrop", root, new Color(0.02f, 0.02f, 0.05f, 0.78f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;

            choices = UiKit.Rect("choices", root).Fill();
            var title = UiKit.Label("title", choices, ContentData.GameTitle, 44, UiKit.Gold, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(600, 70));
            this.touch = touch;
            title.rectTransform.anchoredPosition = new Vector2(0, 262);
            var logo = Resources.Load<Texture2D>(MenuPlan.LogoPath);   // the cover's logo in place of the words (MenuPlan.LogoTop); the words when it is missing
            if (logo != null && logo.height > 0)
            {
                title.gameObject.SetActive(false);
                var art = UiKit.Rect("title logo", choices).gameObject.AddComponent<RawImage>();
                art.texture = logo; art.raycastTarget = false;
                float tall = MenuPlan.LogoTop - MenuPlan.LogoFoot;
                art.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0, MenuPlan.LogoFoot), new Vector2(tall * logo.width / logo.height, tall));
            }
            continueButton = Choice(0, K("1") + "Continue", "", "continue", out continueLine, Continue);
            // The big entry (16 Nov, Yassine): the abbey, the jam game; the guided start and endless smaller below.
            foreach (var e in MenuPlan.Games(false))
            {
                string mode = e.mode;
                gameButtons.Add(Choice(1, K(MenuPlan.GameKey(gameButtons.Count).ToString()) + e.label, e.line, mode, out var line, () => Pick(mode)));
                gameLines.Add(line);
            }
            rangeButton = UiKit.Button("range", choices, "Range", 20, () => Pick(MenuPlan.Range));
            UiKit.AddTip(rangeButton.gameObject, () => "A test ground: lanes of one monster kind each, build without limit and read each tower's numbers");
            normalHead = UiKit.Label("normal head", choices, "Normal game", 15, UiKit.TextDim, TextAnchor.MiddleCenter, true);
            // Replay one guided game.
            replayHead = UiKit.Label("replay head", choices, "Play a guided game again", 15, UiKit.TextDim, TextAnchor.MiddleCenter, true);
            replayRow = UiKit.Rect("replay", choices);
            replayRow.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -98), new Vector2(560, 40));
            // The replay row comes from MenuPlan, so the check sees the same labels and modes.
            var guidedAgain = MenuPlan.Entries(false).FindAll(e => e.mode.StartsWith(GuidedStart) && e.mode != GuidedStart);
            for (int i = 0; i < guidedAgain.Count; i++) { var r = guidedAgain[i]; Small(replayRow, r.label, (i - (guidedAgain.Count - 1) / 2f) * 284f, 276f, () => Pick(r.mode)); }
            // Tests: one small button per map the game lists.
            testsHead = UiKit.Label("tests head", choices, "Tests", 15, UiKit.TextDim, TextAnchor.MiddleCenter, true);
            testsHead.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -158), new Vector2(460, 22));
            testsRow = UiKit.Rect("tests", choices);
            testsRow.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -TestsGridPlan.TopY), new Vector2(760, 40));
            var cb = UiKit.Button("about", choices, MenuPlan.AboutTitle, 16, ShowCredits);   // FTT-515: the small link to the page that says what the game is (credits at its end)
            cb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-110, -250), new Vector2(220, 40)); footer.Add(cb.GetComponent<RectTransform>());
            // The leaderboard (21 Nov): the top 20 runs, this device's best lit (LeaderboardScreens.cs).
            var boardEntry = MenuPlan.Entries(false).Find(e => e.mode == MenuPlan.Board);
            var bb = UiKit.Button("leaderboard", choices, boardEntry.label, 16, () => OnBoard?.Invoke());
            bb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-90, -250), new Vector2(160, 40)); bb.gameObject.SetActive(false);   // FTT-515: hidden
            // Replays (13 Nov, Yassine): the bots' games, watched with a transport bar.
            var replayEntry = MenuPlan.Entries(false).Find(e => e.mode == MenuPlan.Replays);
            var rb = UiKit.Button("replays", choices, replayEntry.label ?? "Replays", 16, ShowReplays);
            // FTT-515 hid it; 30 Nov (FTT-521, his ask to watch the bot play the tutorial): back on the Mac game only, never online.
            rb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-90, -250), new Vector2(160, 40)); rb.gameObject.SetActive(AdminPanel.Offered);
            var exitEntry = MenuPlan.Entries(false).Find(e => e.mode == MenuPlan.Exit);
            var xb = UiKit.Button("exit", choices, exitEntry.label, 16, () => OnExit?.Invoke());
            xb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(110, -250), new Vector2(160, 40)); footer.Add(xb.GetComponent<RectTransform>());
            // 1 Dec (his play: "The replay button is on top of another one I can't read"): the footer is one row, About, Replays when it is
            // offered, Exit, side by side from MenuPlan.RowXs; Replays is in the footer list, so the startmenu scene measures it too.
            if (AdminPanel.Offered) footer.Insert(1, rb.GetComponent<RectTransform>());
            var footXs = MenuPlan.RowXs(footer.ConvertAll(f => f.sizeDelta.x), MenuPlan.FooterGap);
            for (int i = 0; i < footer.Count; i++) footer[i].anchoredPosition = new Vector2(footXs[i], footer[i].anchoredPosition.y);

            // After a pick: the words and a bar that follows the game's LoadProgress.
            loading = UiKit.Rect("loading", root).Fill();
            loadWords = UiKit.Label("words", loading, "Loading...", 26, UiKit.Text, TextAnchor.MiddleCenter, true);
            loadWords.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(600, 40));
            var lb = UiKit.Image("bar", loading, new Color(0, 0, 0, 0.6f));
            lb.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(420, 14));
            loadFill = UiKit.Image("fill", lb.transform, UiKit.Gold);
            loadFill.rectTransform.anchorMin = Vector2.zero; loadFill.rectTransform.anchorMax = new Vector2(0, 1);
            loadFill.rectTransform.offsetMin = loadFill.rectTransform.offsetMax = Vector2.zero;
            // Loading a save (13 Nov): what it is doing in plain words, and a way out that leaves the save as it was.
            loadDoing = UiKit.Label("doing", loading, "", 17, UiKit.TextDim, TextAnchor.MiddleCenter);
            loadDoing.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -44), new Vector2(760, 26));
            loadCancel = UiKit.Button("cancel load", loading, LoadPlan.CancelWords, 18, CancelLoading);
            loadCancel.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(200, 44));
            loadCancel.gameObject.SetActive(false);
            loading.gameObject.SetActive(false);

            // Which build this is (13 Nov): bottom of the menu, read at a glance, the sim commit small under it.
            versionLine = UiKit.Label("version", root, "", 18, UiKit.Gold, TextAnchor.MiddleLeft, true);
            versionLine.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16, 30), new Vector2(420, 26));   // bottom left: the centred Back buttons sit at the bottom middle
            versionSim = UiKit.Label("version sim", root, "", 12, UiKit.TextDim, TextAnchor.MiddleLeft);
            versionSim.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16, 12), new Vector2(420, 18));

            credits = UiKit.Rect("credits", root).Fill();
            // A solid card behind the lines, so nothing of the game shows through the shade.
            var card = UiKit.Image("card", credits, new Color(0.07f, 0.06f, 0.05f, 0.97f));
            card.rectTransform.Place(new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.96f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var head = UiKit.Label("head", credits, MenuPlan.AboutTitle, 30, UiKit.Gold, TextAnchor.MiddleCenter, true);
            head.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(600, 50));
            var body = UiKit.Label("lines", credits, string.Join("\n\n", MenuPlan.AboutLines) + "\n\nCredits\n\n" + string.Join("\n\n", CreditLines), 16, UiKit.Text, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.rectTransform.Place(new Vector2(0.1f, 0.2f), new Vector2(0.9f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(0, -130));
            var back = UiKit.Button("back", credits, "Back", 22, HideCredits);
            back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(180, 56));
            credits.gameObject.SetActive(false);

            // The replay list: one line a game, greyed with its reason when it cannot replay on this build.
            replays = UiKit.Rect("replay list", root).Fill();
            var rcard = UiKit.Image("card", replays, new Color(0.07f, 0.06f, 0.05f, 0.97f));
            rcard.rectTransform.Place(new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.97f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var rhead = UiKit.Label("head", replays, "Replays", 30, UiKit.Gold, TextAnchor.MiddleCenter, true);
            rhead.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(600, 44));
            replayRows = UiKit.Rect("rows", replays);
            // The rows fill the card's width and stop above Back, so a small screen neither cuts a row nor hides one under Back.
            replayRows.anchorMin = new Vector2(0.06f, 0.04f); replayRows.anchorMax = new Vector2(0.94f, 0.97f);
            replayRows.offsetMin = new Vector2(0, 100); replayRows.offsetMax = new Vector2(0, -92);
            // The rows scroll (mouse wheel or drag) when the groups run past the card.
            var vpImg = UiKit.Image("viewport", replayRows, new Color(0, 0, 0, 0.01f));
            vpImg.raycastTarget = true;
            var viewport = vpImg.rectTransform;
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one; viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            replayContent = UiKit.Rect("content", viewport);
            replayContent.anchorMin = new Vector2(0, 1); replayContent.anchorMax = new Vector2(1, 1); replayContent.pivot = new Vector2(0.5f, 1);
            replayContent.anchoredPosition = Vector2.zero; replayContent.sizeDelta = new Vector2(0, 0);
            var scroll = replayRows.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = replayContent;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30f;
            replayEmpty = UiKit.Label("empty", replays, "No replays yet: the bots' games come with the next build.", 18, UiKit.TextDim, TextAnchor.MiddleCenter);
            replayEmpty.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 40));
            var rback = UiKit.Button("back", replays, "Back", 22, HideReplays);
            rback.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(180, 52));
            replays.gameObject.SetActive(false);

            question = UiKit.Rect("question", root).Fill();
            var words = UiKit.Label("words", question, "Leave this game?", 30, UiKit.Text, TextAnchor.MiddleCenter, true);
            words.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(600, 50));
            Answer("Yes", -110, Leave);
            Answer("No", 110, Stay);
            // The options (14 Nov, Yassine): the performance numbers, on or off, remembered (also F4 in the game).
            perfSwitch = UiKit.Button("perf switch", question, PerfPlan.SwitchOff, 17, () => { OnPerfToggle?.Invoke(); ShowPerfSwitch(); });
            perfSwitch.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(400, 44));

            resume = UiKit.Rect("resume", root).Fill();
            var old = UiKit.Label("words", resume, "This save comes from an older version of the game.\nIt may play differently now.", 24, UiKit.Text, TextAnchor.MiddleCenter, true);
            old.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(760, 80));
            ResumeChoice(0, K("1") + "Continue (old version)", Stay);
            ResumeChoice(1, K("2") + "New game", () => Pick(MenuPlan.Abbey));
            resume.gameObject.SetActive(false);

            root.gameObject.SetActive(false);
        }

        readonly bool touch;

        Button Small(RectTransform row, string name, float x, float w, System.Action act)
        {
            var b = UiKit.Button(name, row, name, 16, () => act());
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, 0), new Vector2(w, 38));
            return b;
        }

        // A guided game finished (its last step passed): remembered on this machine, so a returning player
        // who did both keeps the abbey as the big entry.
        public static void NoteGuided(UiTutorial t)
        {
            if (t == null || !t.finished || string.IsNullOrEmpty(t.gameId)) return;
            string key = DoneKey + t.gameId;
            SetPref(TutorialDoneKey);   // any finished tutorial game: the first launch offer never comes again
            if (PlayerPrefs.GetInt(key, 0) == 1) return;
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
            Debug.Log("ui: guided game " + t.gameId + " finished, remembered");
        }

        // The first launch (19 Nov, Yassine): no save and the tutorial never finished, a card offers it once.
        public const string TutorialDoneKey = "hollowtide.tutorial.done", TutorialAskedKey = "hollowtide.tutorial.asked";
        static bool Pref(string k) { try { return PlayerPrefs.GetInt(k, 0) == 1; } catch { return false; } }
        static void SetPref(string k) { try { PlayerPrefs.SetInt(k, 1); PlayerPrefs.Save(); } catch { } }
        RectTransform firstAsk;
        public bool FirstAskShown => firstAsk != null && firstAsk.gameObject.activeSelf;   // shots

        void MaybeAskTutorial(IUiGame g)
        {
            if (!MenuPlan.TutorialOffered || g == null || g.HasSave || Pref(TutorialDoneKey) || Pref(TutorialAskedKey)) return;   // FTT-505: no first-run ask while the tutorial is off
            AskTutorial();
        }

        public void AskTutorial()   // also the shots'
        {
            if (firstAsk == null)
            {
                var card = UiLook.Card("first ask", root);
                firstAsk = card.rectTransform;
                firstAsk.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 230));
                UiLook.TitlePlate(firstAsk, ContentData.GameTitle, -14, 44);
                var ask = UiLook.Label("ask", firstAsk, "Play the tutorial first?", 26, UiKit.Gold, TextAnchor.MiddleCenter, true);
                ask.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -76), new Vector2(-40, 36));
                var why = UiLook.Label("why", firstAsk, "It shows the game one step at a time.", 15, UiLook.Muted, TextAnchor.MiddleCenter);
                why.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(-40, 22));
                var yes = UiKit.Button("first ask yes", firstAsk, "Yes", 18, () => { SetPref(TutorialAskedKey); firstAsk.gameObject.SetActive(false); Pick(MenuPlan.TutorialMap); });
                yes.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-120, 24), new Vector2(200, 46));
                var no = UiKit.Button("first ask no", firstAsk, "No", 18, FirstAskNo);   // 1 Dec (his words: "if they say no, don't launch a game, go to the main menu")
                no.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(120, 24), new Vector2(200, 46));
                UiLook.Fonts(firstAsk);
            }
            choices.gameObject.SetActive(false);
            firstAsk.SetAsLastSibling();
            firstAsk.gameObject.SetActive(true);
        }

        public static bool GuidedBothDone => PlayerPrefs.GetInt(DoneKey + GuidedWood, 0) == 1 && PlayerPrefs.GetInt(DoneKey + GuidedStone, 0) == 1;

        static void SetLabel(Button b, string words) { var t = b.GetComponentInChildren<Text>(); if (t != null) t.text = words; }

        static void At(Component c, float y, Vector2 size) { var r = (RectTransform)c.transform; r.anchoredPosition = new Vector2(r.anchoredPosition.x, y); r.sizeDelta = size; }

        // The abbey big at the top (16 Nov, Yassine), then the guided start, then a row of two smaller choices: endless and the range.
        void Arrange()
        {
            string K(string key) => touch ? "" : key + "   ";
            var big = new Vector2(520, 70);
            var row = new Vector2(250, 50);
            normalHead.text = "";   // FTT-515: nothing under the maps
            // The games top to bottom (1 Dec, FTT-526): tutorial, abbey, two rifts, each from its MenuPlan.Games entry.
            var games = MenuPlan.Games(false);
            for (int i = 0; i < gameButtons.Count && i < games.Count; i++)
            {
                SetLabel(gameButtons[i], K(MenuPlan.GameKey(i).ToString()) + games[i].label);
                At(gameButtons[i], MenuPlan.GameY(i), games[i].big ? big : new Vector2(520, 58));
                At(gameLines[i], MenuPlan.GameY(i) - MenuPlan.GameLineBelow, new Vector2(520, 22)); gameLines[i].enabled = true;
            }
            At(normalHead, -70, new Vector2(460, 22)); rangeButton.gameObject.SetActive(false);   // FTT-515: the Range is hidden (its map stays)
            var third = new Vector2(170, 50);
            ((RectTransform)rangeButton.transform).anchoredPosition = new Vector2(0, -104); ((RectTransform)rangeButton.transform).sizeDelta = third;
            replayHead.enabled = false; replayRow.gameObject.SetActive(false);
            At(continueButton, 190, new Vector2(460, 60)); At(continueLine, 150, new Vector2(460, 22));
        }

        // The list, built fresh each time from the game's index (about 20).
        public void ShowReplays()
        {
            onPause(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            choices.gameObject.SetActive(false); credits.gameObject.SetActive(false); question.gameObject.SetActive(false);
            resume.gameObject.SetActive(false); loading.gameObject.SetActive(false);
            replays.gameObject.SetActive(true);
            foreach (var g in replayLines) Object.Destroy(g);
            replayLines.Clear();
            var list = Game?.Invoke()?.Replays ?? new System.Collections.Generic.List<UiReplayEntry>();
            replayEmpty.enabled = list.Count == 0;
            // Each game reads apart (13 Nov, Yassine): "yassine, valley, seed 14", the night reached, the why line;
            // playable first, a heading per bot and map, the greyed ones at the bottom. Three columns, scrolls past the card.
            var rows = ReplayPlan.ListRows(list.ConvertAll(e => new ReplayPlan.Game { id = e.id, personality = e.personality, map = e.map, reached = e.reached, why = e.why, playable = e.playable, notPlayable = e.notPlayable }));
            const float h = ReplayPlan.RowHeight, hh = 28f, gap = 2f;
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.heading)
                {
                    if (i > 0) y += 8f;
                    var head = UiKit.Label("group " + i, replayContent, r.title, 17, r.playable ? UiKit.Gold : UiKit.TextDim, TextAnchor.MiddleLeft, true);
                    head.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(8, -y), new Vector2(-16, hh));
                    head.horizontalOverflow = HorizontalWrapMode.Wrap; head.resizeTextForBestFit = true;
                    head.resizeTextMinSize = ReplayPlan.RowTextMin; head.resizeTextMaxSize = 17;
                    replayLines.Add(head.gameObject);
                    y += hh + gap;
                    continue;
                }
                string id = r.id;
                var b = UiKit.Button("replay " + id, replayContent, "", 15, () => PickReplay(id));
                b.interactable = r.playable;
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -y), new Vector2(0, h));
                var own = b.GetComponentInChildren<Text>(); if (own != null) own.enabled = false;
                Color main = r.playable ? UiKit.Text : UiKit.TextDim;
                void Col(int col, string words, Color c, bool bold)
                {
                    var t = UiKit.Label("col " + col, b.transform, words, ReplayPlan.RowText, c, TextAnchor.MiddleLeft, bold);
                    t.raycastTarget = false;
                    t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
                    t.resizeTextForBestFit = true; t.resizeTextMinSize = ReplayPlan.RowTextMin; t.resizeTextMaxSize = ReplayPlan.RowText;
                    var (from, to) = ReplayPlan.Columns[col];
                    t.rectTransform.Place(new Vector2(from, 0), new Vector2(to, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                }
                Col(0, r.title, main, r.playable);
                Col(1, r.reached, main, false);
                Col(2, r.why, r.playable ? UiKit.Gold : UiKit.TextDim, false);
                replayLines.Add(b.gameObject);
                y += h + gap;
            }
            replayContent.sizeDelta = new Vector2(replayContent.sizeDelta.x, y);
            replayContent.anchoredPosition = Vector2.zero;
            Debug.Log("ui: replay list shown, " + list.Count + " games, " + rows.Count + " lines");
        }

        void HideReplays() { replays.gameObject.SetActive(false); choices.gameObject.SetActive(true); RefreshChoices(); }

        void PickReplay(string id)
        {
            Debug.Log("ui: replay picked " + id);
            replays.gameObject.SetActive(false);
            ShowLoading("Loading the replay...");
            OnReplay?.Invoke(id);
        }

        // The first-time question's No: asked once, then the main menu, no game started (1 Dec, his ask).
        void FirstAskNo() { SetPref(TutorialAskedKey); firstAsk.gameObject.SetActive(false); choices.gameObject.SetActive(true); RefreshChoices(); }
        void ShowCredits() { choices.gameObject.SetActive(false); credits.gameObject.SetActive(true); }
        void HideCredits() { credits.gameObject.SetActive(false); choices.gameObject.SetActive(true); }

        void ResumeChoice(int i, string name, System.Action act)
        {
            var b = UiKit.Button(name, resume, name, 24, () => act());
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10 - i * 84), new Vector2(460, 64));
        }

        // A save from an older version came back: stop the world and offer both ways on.
        public void AskResume()
        {
            onPause(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            question.gameObject.SetActive(false);
            choices.gameObject.SetActive(false);
            credits.gameObject.SetActive(false);
            resume.gameObject.SetActive(true);
        }

        Button Choice(int i, string name, string line, string mode) => Choice(i, name, line, mode, out _, () => Pick(mode));

        Button Choice(int i, string name, string line, string id, out Text lineText, System.Action act)
        {
            var b = UiKit.Button(id, choices, name, 24, () => act());
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 140 - i * 100), new Vector2(460, 60));
            lineText = UiKit.Label("line", choices, line, 15, UiKit.TextDim, TextAnchor.MiddleCenter);
            lineText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 100 - i * 100), new Vector2(460, 22));
            return b;
        }

        // A pick: the loading bar until the game says the new run stands.
        void Pick(string mode)
        {
            Debug.Log("ui: start menu pick " + mode);
            ShowLoading(mode == MenuPlan.Abbey ? "Loading the abbey..." : mode == GuidedStart || mode == MenuPlan.TutorialMap ? "Loading the tutorial..." : mode.StartsWith(GuidedStart) ? "Loading the tutorial..." : "Loading...");
            onStart(mode);
        }

        void Continue()
        {
            var g = Game?.Invoke();
            if (g == null || !g.HasSave || g.SaveCannotLoad != null) return;   // a save this build cannot load: New game is the way
            ShowLoading(LoadPlan.Title, true);
            Debug.Log("ui: start menu pick continue (" + g.SaveSummary + ")");
            int run = ++loadRun;
            OnContinue?.Invoke(() => { if (run == loadRun) Close(); });   // a cancelled load never closes the menu later
        }

        // Cancel or Escape while a save loads: the game stops it (the save file stays as it was) and the start menu comes back.
        Text loadDoing;
        Button loadCancel;
        bool loadingSave;
        int loadRun;
        public System.Action OnLoadCancelled;
        public bool LoadingSave => loading.gameObject.activeSelf && loadingSave;   // shots
        public string LoadWords => loadWords.text + " / " + loadDoing.text;      // shots
        public void CancelLoading()
        {
            if (!LoadingSave) return;
            loadRun++;
            Debug.Log("ui: save load cancelled");
            var g = Game?.Invoke();
            loadCancel.interactable = false;
            loadDoing.text = "Stopping...";
            stopping = true;
            g?.CancelLoad();   // the start menu comes back once the game says LoadCancelled (Keys)
        }
        bool stopping;

        void BackFromCancel()
        {
            stopping = false; loadingSave = false;
            OnLoadCancelled?.Invoke();
            ShowStart();
        }

        void ShowLoading(string words, bool save = false)
        {
            loadingSave = save; stopping = false;
            loadCancel.gameObject.SetActive(save);
            loadCancel.interactable = true;
            loadDoing.text = save ? LoadPlan.Doing(null) : "";
            loadWords.text = words;
            choices.gameObject.SetActive(false);
            question.gameObject.SetActive(false);
            if (firstAsk != null) firstAsk.gameObject.SetActive(false);
            loading.gameObject.SetActive(true);
        }

        // The menu as the game opens, and from "Back to menu": the big choices, Continue only with a save.
        public void ShowStart(bool noMap = false)
        {
            onPause(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            // Nothing loaded: the still picture darkened a little so the menu reads, else a solid dark ground (the HUD is hidden too).
            var tex = Backdrop != null ? Backdrop : Resources.Load<Texture2D>("World/menu_backdrop");
            picture.texture = tex;
            picture.gameObject.SetActive(tex != null);
            if (tex != null) pictureFit.aspectRatio = tex.height > 0 ? (float)tex.width / tex.height : 16f / 9f;
            shade.color = tex != null ? new Color(0.03f, 0.03f, 0.06f, 0.45f) : new Color(0.03f, 0.03f, 0.06f, 1f);
            question.gameObject.SetActive(false);
            resume.gameObject.SetActive(false);
            credits.gameObject.SetActive(false);
            loading.gameObject.SetActive(false);
            choices.gameObject.SetActive(true);
            if (firstAsk != null) firstAsk.gameObject.SetActive(false);
            RefreshChoices();
            MaybeAskTutorial(Game?.Invoke());
            Debug.Log("ui: start menu shown after " + Time.realtimeSinceStartup.ToString("0.0") + " s, " + Words);
        }

        Text versionLine, versionSim;
        public string VersionWords => versionLine.text + (versionSim.text.Length > 0 ? " / " + versionSim.text : "");   // shots

        // The Continue entry: the save's words, or greyed with why this build cannot load it (19 Nov). Every frame while open,
        // so the game's answer shows as soon as it comes.
        void RefreshContinue(IUiGame g)
        {
            bool save = g != null && g.HasSave;
            if (continueButton.gameObject.activeSelf != save) continueButton.gameObject.SetActive(save);
            string cannot = save ? g.SaveCannotLoad : null;
            continueButton.interactable = cannot == null;
            var cw = continueButton.GetComponentInChildren<Text>();
            if (cw != null) cw.color = cannot == null ? UiKit.Text : new Color(0.5f, 0.47f, 0.42f, 1f);   // greyed: it cannot be pressed
            var cf = continueButton.GetComponent<Image>();
            if (cf != null) cf.color = cannot == null ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            continueLine.text = save ? (cannot ?? g.SaveSummary ?? "Your last game") : "";
            continueLine.color = cannot != null ? UiKit.Flame : UiKit.TextDim;
        }

        void RefreshChoices()
        {
            var g = Game?.Invoke();
            versionLine.text = VersionPlan.Menu(g?.BuildTime, g?.BuildKind);
            versionSim.text = VersionPlan.Sim(g?.SimCommit, g?.ContentCommit, g?.LiveNumbers ?? false);
            RefreshContinue(g);
            Arrange();
            var maps = g != null ? g.TestMaps : null;
            string key = (maps == null ? "" : string.Join("|", maps.ConvertAll(m => m.id))) + (StartWatch != null ? "|his builds" : "");
            if (key == testsBuiltFor) return;
            testsBuiltFor = key;
            foreach (var b in testButtons) Object.Destroy(b.gameObject);
            testButtons.Clear();
            int maps0 = maps != null ? maps.Count : 0, n = maps0 + (StartWatch != null ? 1 : 0);
            testsHead.enabled = false; testsRow.gameObject.SetActive(false); n = 0; maps0 = 0;   // FTT-515: no test maps on the menu (files kept)
            // A grid (FTT-266): each map a button with its own line under it, as the abbey choice shows its line (TestsGridPlan).
            var cells = TestsGridPlan.Cells(n);
            testsRow.sizeDelta = new Vector2(testsRow.sizeDelta.x, Mathf.Max(40f, TestsGridPlan.Height(n)));
            foreach (var f in footer) f.anchoredPosition = new Vector2(f.anchoredPosition.x, TestsGridPlan.FooterY(n));
            for (int i = 0; i < n; i++)
            {
                var at = new Vector2(cells[i].x, -cells[i].y);
                Button b; string line;
                if (i == maps0)
                {
                    b = UiKit.Button("test his builds", testsRow, HisBuildsWords, 14, () => { Debug.Log("ui: start menu pick his builds"); Close(); StartWatch?.Invoke(); });
                    line = "";
                }
                else
                {
                    var m = maps[i];
                    b = UiKit.Button("test " + m.id, testsRow, m.name, 14, () => Pick(MapPrefix + m.id));
                    line = m.line ?? "";
                }
                b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), at, new Vector2(TestsGridPlan.CellW, TestsGridPlan.ButtonH));
                var words = UiKit.Label("line", b.transform, line, 11, UiKit.TextDim, TextAnchor.UpperCenter);
                words.raycastTarget = false;
                words.horizontalOverflow = HorizontalWrapMode.Wrap;
                words.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(TestsGridPlan.CellW, TestsGridPlan.LineH));
                testButtons.Add(b);
            }
        }

        void Answer(string name, float x, System.Action act)
        {
            var b = UiKit.Button(name, question, name, 22, () => act());
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -20), new Vector2(180, 60));
        }

        // The top strip's Menu button, or Escape with nothing in hand: stop the world and ask.
        public void Ask()
        {
            onPause(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            resume.gameObject.SetActive(false);
            credits.gameObject.SetActive(false);
            question.gameObject.SetActive(true);
            choices.gameObject.SetActive(false);
            ShowPerfSwitch();
        }

        Button perfSwitch;
        public System.Action OnPerfToggle;
        public System.Func<bool> PerfOn;
        void ShowPerfSwitch()
        {
            if (perfSwitch == null) return;
            perfSwitch.gameObject.SetActive(OnPerfToggle != null);
            var t = perfSwitch.GetComponentInChildren<Text>();
            if (t != null) t.text = (PerfOn != null && PerfOn() ? PerfPlan.SwitchOn : PerfPlan.SwitchOff) + " (" + PerfPlan.KeyName + ")";
        }

        void Leave()
        {
            question.gameObject.SetActive(false);
            choices.gameObject.SetActive(true);
            RefreshChoices();
        }

        void Stay()
        {
            root.gameObject.SetActive(false);
            onPause(false);
        }

        public void Close()
        {
            replays.gameObject.SetActive(false);
            if (root.gameObject.activeSelf) Debug.Log("ui: start menu closed, the game is on after " + Time.realtimeSinceStartup.ToString("0.0") + " s");
            resume.gameObject.SetActive(false);
            loading.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        // For the screenshot log: what the choices show.
        public string Words => (continueButton.gameObject.activeSelf ? "Continue (" + continueLine.text + "), " : "") + "Play (big), Tutorial, Leaderboard, Replays, Exit game" + (testButtons.Count > 0 ? ", tests " + testButtons.Count : "") + (loading.gameObject.activeSelf ? ", loading" : "");

        // While open the keyboard belongs to the menu; the loading bar follows the game.
        public void Keys()
        {
            float fit = MenuPlan.FitScale(root.rect.height);   // a phone held sideways is shorter than the menu (21 Nov)
            choices.localScale = new Vector3(fit, fit, 1f);
            if (loading.gameObject.activeSelf)
            {
                var g = Game?.Invoke();
                float p = g != null ? g.LoadProgress : -1f;
                if (loadingSave)
                {
                    // A save: the game's own tick over the tick to reach, and what it is doing.
                    if (stopping) { if (g == null || g.LoadCancelled) BackFromCancel(); return; }
                    var st = g != null ? UiLoadState.From(g.LoadTickReached, g.LoadTickTarget, g.LoadWay, g.LoadWhyReplay) : null;
                    float f = LoadPlan.Fill(st);
                    if (f >= 0f) p = f;
                    loadDoing.text = LoadPlan.Doing(st);
                    if (Input.GetKeyDown(KeyCode.Escape)) CancelLoading();
                }
                loadFill.rectTransform.anchorMax = new Vector2(p >= 0 ? Mathf.Clamp01(p) : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f) * 0.5f, 1);
                loadFill.rectTransform.offsetMax = Vector2.zero;
                return;
            }
            if (resume.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) Stay();
                else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(MenuPlan.Abbey);
                return;
            }
            if (replays.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) HideReplays();
                return;
            }
            if (credits.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) HideCredits();
                return;
            }
            if (question.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Y)) Leave();
                else if (Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.Escape)) Stay();
                return;
            }
            if (FirstAskShown)
            {
                if (Input.GetKeyDown(KeyCode.Y) || Input.GetKeyDown(KeyCode.Return)) { SetPref(TutorialAskedKey); Pick(MenuPlan.TutorialMap); }
                else if (Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.Escape)) FirstAskNo();
                return;
            }
            RefreshContinue(Game?.Invoke());
            if (Input.GetKeyDown(KeyCode.Alpha1)) Continue();
            else
            {
                var games = MenuPlan.Games(false);   // keys 2, 3, 4: the games in their order (FTT-526)
                for (int i = 0; i < games.Count; i++) if (Input.GetKeyDown(KeyCode.Alpha0 + MenuPlan.GameKey(i))) { Pick(games[i].mode); break; }
            }
        }
    }
}
