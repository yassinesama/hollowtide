using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The start menu (11 Nov: shown first, before any map loads). Continue (only with a save, "Night 3,
    // Mountain hold"), Play: The abbey big (16 Nov, Yassine: the jam game), the guided start, Campaign and Endless smaller, a replay row for each guided game, and a small Tests
    // group of maps. 1 to 5 pick them with a keyboard. After a pick a loading bar follows the game's LoadProgress. In game the
    // pause menu's "Back to menu" saves and comes here. A save from an older version offers Continue
    // (old version) or New game, 1 and 2 on a keyboard.
    public class StartMenu
    {
        public const string Play = "play", FirstNight = "tutorial", Sandbox = "sandbox";
        public const string Campaign = "campaign", Endless = "endless", MapPrefix = "map:";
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
        public System.Action<string> OnReplay;   // start this replay (the game loads it, then the menu closes)
        readonly Image shade, loadFill;
        readonly Text loadWords, testsHead;
        readonly Button continueButton, abbeyButton, guidedButton, campaignButton, endlessButton;
        readonly Text abbeyLine, guidedLine, campaignLine, normalHead, replayHead;
        readonly RectTransform replayRow;
        readonly Text continueLine;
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
        public RectTransform Root => root;

        public StartMenu(Transform parent, bool touch, System.Action<string> onStart, System.Action<bool> onPause)
        {
            this.onStart = onStart; this.onPause = onPause;
            string K(string key) => touch ? "" : key + "   ";   // a phone has no 1 2 3
            var holder = UiKit.Image("Menu", parent, new Color(0, 0, 0, 0));
            holder.raycastTarget = true;
            root = holder.rectTransform;
            root.Fill();
            shade = UiKit.Image("backdrop", root, new Color(0.02f, 0.02f, 0.05f, 0.78f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;

            choices = UiKit.Rect("choices", root).Fill();
            var title = UiKit.Label("title", choices, "Hollowtide", 44, UiKit.Gold, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(600, 70));
            this.touch = touch;
            title.rectTransform.anchoredPosition = new Vector2(0, 262);
            continueButton = Choice(0, K("1") + "Continue", "", "continue", out continueLine, Continue);
            // The big entry (16 Nov, Yassine): the abbey, the jam game; the guided start, the campaign and endless smaller below.
            abbeyButton = Choice(1, K("2") + MenuPlan.Entries(false)[0].label, "The jam game: hold the abbey for four nights.", "abbey", out abbeyLine, () => Pick(MenuPlan.Abbey));
            guidedButton = Choice(1, K("3") + "Guided start", "Learn the game in two short games: wood, then stone.", "guided start", out guidedLine, () => Pick(GuidedStart));
            campaignButton = Choice(2, "Campaign", "The valley, twelve nights. The real game.", "campaign", out campaignLine, () => Pick(Campaign));
            endlessButton = UiKit.Button("endless", choices, "Endless", 20, () => Pick(Endless));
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
            testsRow.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -172), new Vector2(760, 40));
            var cb = UiKit.Button("credits", choices, "Credits", 16, ShowCredits);
            cb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180, -250), new Vector2(160, 40));
            // Replays (13 Nov, Yassine): the bots' games, watched with a transport bar.
            var replayEntry = MenuPlan.Entries(false).Find(e => e.mode == MenuPlan.Replays);
            var rb = UiKit.Button("replays", choices, replayEntry.label, 16, ShowReplays);
            rb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -250), new Vector2(160, 40));
            var exitEntry = MenuPlan.Entries(false).Find(e => e.mode == MenuPlan.Exit);
            var xb = UiKit.Button("exit", choices, exitEntry.label, 16, () => OnExit?.Invoke());
            xb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(180, -250), new Vector2(160, 40));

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
            var head = UiKit.Label("head", credits, "Credits", 30, UiKit.Gold, TextAnchor.MiddleCenter, true);
            head.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(600, 50));
            var body = UiKit.Label("lines", credits, string.Join("\n\n", CreditLines), 16, UiKit.Text, TextAnchor.UpperLeft);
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
            replayRows.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -92), new Vector2(1100, 680));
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
            ResumeChoice(1, K("2") + "New game", () => Pick(Campaign));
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
        // who did both gets the campaign as the big entry.
        public static void NoteGuided(UiTutorial t)
        {
            if (t == null || !t.finished || string.IsNullOrEmpty(t.gameId)) return;
            string key = DoneKey + t.gameId;
            if (PlayerPrefs.GetInt(key, 0) == 1) return;
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
            Debug.Log("ui: guided game " + t.gameId + " finished, remembered");
        }

        public static bool GuidedBothDone => PlayerPrefs.GetInt(DoneKey + GuidedWood, 0) == 1 && PlayerPrefs.GetInt(DoneKey + GuidedStone, 0) == 1;

        static void SetLabel(Button b, string words) { var t = b.GetComponentInChildren<Text>(); if (t != null) t.text = words; }

        static void At(Component c, float y, Vector2 size) { var r = (RectTransform)c.transform; r.anchoredPosition = new Vector2(r.anchoredPosition.x, y); r.sizeDelta = size; }

        // The abbey big at the top (16 Nov, Yassine), then a row of three smaller choices: the guided start, the campaign, endless.
        void Arrange()
        {
            string K(string key) => touch ? "" : key + "   ";
            var big = new Vector2(520, 70);
            var row = new Vector2(250, 50);
            SetLabel(abbeyButton, K("2") + MenuPlan.Entries(false)[0].label);
            SetLabel(guidedButton, K("3") + "Guided start");
            SetLabel(campaignButton, K("4") + "Campaign");
            SetLabel(endlessButton, K("5") + "Endless");
            normalHead.text = "More";
            At(abbeyButton, 92, big); At(abbeyLine, 46, new Vector2(520, 22)); abbeyLine.enabled = true;
            At(normalHead, 12, new Vector2(460, 22));
            ((RectTransform)guidedButton.transform).anchoredPosition = new Vector2(-266, -26); ((RectTransform)guidedButton.transform).sizeDelta = row;
            ((RectTransform)campaignButton.transform).anchoredPosition = new Vector2(0, -26); ((RectTransform)campaignButton.transform).sizeDelta = row;
            ((RectTransform)endlessButton.transform).anchoredPosition = new Vector2(266, -26); ((RectTransform)endlessButton.transform).sizeDelta = row;
            guidedLine.enabled = false; campaignLine.enabled = false;
            At(replayHead, -66, new Vector2(460, 22));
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
            const float h = 30f, hh = 28f, gap = 2f;
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.heading)
                {
                    if (i > 0) y += 8f;
                    var head = UiKit.Label("group " + i, replayContent, r.title, 17, r.playable ? UiKit.Gold : UiKit.TextDim, TextAnchor.MiddleLeft, true);
                    head.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -y), new Vector2(1080, hh));
                    replayLines.Add(head.gameObject);
                    y += hh + gap;
                    continue;
                }
                string id = r.id;
                var b = UiKit.Button("replay " + id, replayContent, "", 15, () => PickReplay(id));
                b.interactable = r.playable;
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -y), new Vector2(1096, h));
                var own = b.GetComponentInChildren<Text>(); if (own != null) own.enabled = false;
                Color main = r.playable ? UiKit.Text : UiKit.TextDim;
                void Col(string name, string words, float x, float w, Color c, bool bold)
                {
                    var t = UiKit.Label(name, b.transform, words, 15, c, TextAnchor.MiddleLeft, bold);
                    t.raycastTarget = false;
                    t.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(w, 0));
                }
                Col("title", r.title, 24, 330, main, r.playable);
                Col("reached", r.reached, 360, 300, main, false);
                Col("why", r.why, 670, 420, r.playable ? UiKit.Gold : UiKit.TextDim, false);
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
            if (DifficultyPlan.Asks(mode, MenuPlan.Abbey, Campaign)) { AskDifficulty(mode); return; }
            if (diffRoot != null) diffRoot.gameObject.SetActive(false);
            Debug.Log("ui: start menu pick " + mode);
            string m = DifficultyPlan.Base(mode);
            ShowLoading(m == MenuPlan.Abbey ? "Loading the abbey..." : m == Campaign ? "Loading the valley..." : m == Endless ? "Loading Endless..." : m == GuidedStart ? "Loading the guided start..." : m.StartsWith(GuidedStart) ? "Loading the guided game..." : "Loading...");
            onStart(mode);
        }

        // The difficulty (18 Nov, Yassine): two big cards, Easy (one rift open) and Normal (both), each with a small map of the
        // rifts that wake. Keys 1 and 2 pick, Escape goes back.
        RectTransform diffRoot;
        string diffMode;
        public bool AskingDifficulty => diffRoot != null && diffRoot.gameObject.activeSelf;
        void AskDifficulty(string mode)
        {
            diffMode = mode;
            if (diffRoot == null)
            {
                var shade = UiKit.Image("difficulty", root, new Color(0.03f, 0.03f, 0.06f, 0.92f));
                shade.raycastTarget = true;
                diffRoot = shade.rectTransform.Fill();
                var title = UiKit.Label("title", diffRoot, "How hard?", 32, UiKit.Gold, TextAnchor.MiddleCenter, true);
                title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(500, 44));
                for (int i = 0; i < DifficultyPlan.All.Length; i++) DiffCard(DifficultyPlan.All[i], i);
                var back = UiKit.Button("difficulty back", diffRoot, "Back (Esc)", 15, () => diffRoot.gameObject.SetActive(false));
                back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -200), new Vector2(160, 34));
            }
            diffRoot.SetAsLastSibling();
            diffRoot.gameObject.SetActive(true);
        }

        void DiffCard(string d, int i)
        {
            var card = UiKit.Button("difficulty " + d, diffRoot, null, 15, () => Pick(DifficultyPlan.Mode(diffMode, d)));
            card.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? -170 : 170, 0), new Vector2(300, 300));
            var t = card.transform;
            var name = UiKit.Label("name", t, (i + 1) + "  " + DifficultyPlan.Title(d), 28, UiKit.Gold, TextAnchor.UpperCenter, true);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(0, 36));
            // The small map: the land, the fire in the middle, a rift on each side; a sleeping rift is grey.
            var map = UiKit.Image("map", t, new Color(0.2f, 0.28f, 0.16f));
            map.raycastTarget = false;
            map.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(200, 130));
            var fire = UiKit.Image("fire", map.transform, UiKit.Flame, UiKit.Circle);
            fire.raycastTarget = false;
            fire.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 18));
            for (int r = 0; r < 2; r++)
            {
                bool awake = r < DifficultyPlan.OpenRifts(d);
                var rift = UiKit.Image("rift", map.transform, awake ? new Color(0.85f, 0.2f, 0.25f) : new Color(0.45f, 0.45f, 0.45f, 0.7f), UiKit.Circle);
                rift.raycastTarget = false;
                rift.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(r == 0 ? -70 : 70, r == 0 ? 30 : -30), new Vector2(22, 22));
                var tag = UiKit.Label("tag", rift.transform, awake ? "open" : "asleep", 11, Color.white, TextAnchor.UpperCenter, true);
                tag.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(60, 14));
            }
            var line = UiKit.Label("line", t, DifficultyPlan.Line(d), 15, UiKit.Text, TextAnchor.UpperCenter);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(-30, 60));
        }

        void Continue()
        {
            var g = Game?.Invoke();
            if (g == null || !g.HasSave) return;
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
            loading.gameObject.SetActive(true);
        }

        // The menu as the game opens, and from "Back to menu": the big choices, Continue only with a save.
        public void ShowStart(bool noMap = false)
        {
            onPause(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            // Nothing loaded yet: a solid screen, not a dim view of a world that is not there.
            shade.color = new Color(0.03f, 0.03f, 0.06f, 1f);   // a dark ground, map or not (the HUD is hidden too)
            question.gameObject.SetActive(false);
            resume.gameObject.SetActive(false);
            credits.gameObject.SetActive(false);
            loading.gameObject.SetActive(false);
            choices.gameObject.SetActive(true);
            RefreshChoices();
            Debug.Log("ui: start menu shown after " + Time.realtimeSinceStartup.ToString("0.0") + " s, " + Words);
        }

        Text versionLine, versionSim;
        public string VersionWords => versionLine.text + (versionSim.text.Length > 0 ? " / " + versionSim.text : "");   // shots

        void RefreshChoices()
        {
            var g = Game?.Invoke();
            versionLine.text = VersionPlan.Menu(g?.BuildTime, g?.BuildKind);
            versionSim.text = VersionPlan.Sim(g?.SimCommit, g?.ContentCommit);
            bool save = g != null && g.HasSave;
            continueButton.gameObject.SetActive(save);
            continueLine.text = save ? (g.SaveSummary ?? "Your last game") : "";
            Arrange();
            var maps = g != null ? g.TestMaps : null;
            string key = (maps == null ? "" : string.Join("|", maps.ConvertAll(m => m.id))) + (StartWatch != null ? "|his builds" : "");
            if (key == testsBuiltFor) return;
            testsBuiltFor = key;
            foreach (var b in testButtons) Object.Destroy(b.gameObject);
            testButtons.Clear();
            int maps0 = maps != null ? maps.Count : 0, n = maps0 + (StartWatch != null ? 1 : 0);
            testsHead.enabled = n > 0;
            const float w = 140f, gap = 8f;
            float x0 = -(n * w + (n - 1) * gap) / 2f + w / 2f;
            for (int i = 0; i < n; i++)
            {
                if (i == maps0)
                {
                    var hb = UiKit.Button("test his builds", testsRow, HisBuildsWords, 14, () => { Debug.Log("ui: start menu pick his builds"); Close(); StartWatch?.Invoke(); });
                    hb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * (w + gap), 0), new Vector2(w, 34));
                    testButtons.Add(hb);
                    continue;
                }
                var m = maps[i];
                var b = UiKit.Button("test " + m.id, testsRow, m.name, 14, () => Pick(MapPrefix + m.id));
                b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * (w + gap), 0), new Vector2(w, 34));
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
        public string Words => (continueButton.gameObject.activeSelf ? "Continue (" + continueLine.text + "), " : "") + "The abbey (big), Guided start, Campaign, Endless" + ", Guided 1, Guided 2, Replays, Exit game" + (testButtons.Count > 0 ? ", tests " + testButtons.Count : "") + (loading.gameObject.activeSelf ? ", loading" : "");

        // While open the keyboard belongs to the menu; the loading bar follows the game.
        public void Keys()
        {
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
            if (AskingDifficulty)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) Pick(DifficultyPlan.Mode(diffMode, DifficultyPlan.Easy));
                else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(DifficultyPlan.Mode(diffMode, DifficultyPlan.Normal));
                else if (Input.GetKeyDown(KeyCode.Escape)) diffRoot.gameObject.SetActive(false);
                return;
            }
            if (resume.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) Stay();
                else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(Campaign);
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
            if (Input.GetKeyDown(KeyCode.Alpha1)) Continue();
            else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(MenuPlan.Abbey);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) Pick(GuidedStart);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) Pick(Campaign);
            else if (Input.GetKeyDown(KeyCode.Alpha5)) Pick(Endless);
        }
    }
}
