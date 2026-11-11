using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The start menu (11 Nov: shown first, before any map loads). Continue (only with a save, "Night 3,
    // Mountain hold"), Campaign (the valley), Endless, and a small Tests group of maps. 1, 2, 3 pick the
    // big ones with a keyboard. After a pick a loading bar follows the game's LoadProgress. In game the
    // pause menu's "Back to menu" saves and comes here. A save from an older version offers Continue
    // (old version) or New game, 1 and 2 on a keyboard.
    public class StartMenu
    {
        public const string Play = "play", FirstNight = "tutorial", Sandbox = "sandbox";
        public const string Campaign = "campaign", Endless = "endless", MapPrefix = "map:";

        // Credit lines the licences ask for, word for word from docs/sound/CREDITS.md. Add a line here for anything new.
        public static readonly string[] CreditLines =
        {
            "Thatched Villagers Kevin MacLeod (incompetech.com) Licensed under Creative Commons: By Attribution 4.0 License http://creativecommons.org/licenses/by/4.0/",
            "Grass footsteps: \"Footsteps on different surfaces\" by congusbongus (https://opengameart.org/content/footsteps-on-different-surfaces), made from \"footstep-grass.wav\" by swuing (https://freesound.org/people/swuing/sounds/38874/). Licence: CC-BY 3.0 (https://creativecommons.org/licenses/by/3.0/). Cut and levelled for this game.",
            "Models by KayKit and Quaternius, CC0",
        };

        readonly RectTransform root, choices, question, resume, credits, loading, testsRow;
        readonly Image shade, loadFill;
        readonly Text loadWords, testsHead;
        readonly Button continueButton;
        readonly Text continueLine;
        readonly System.Collections.Generic.List<Button> testButtons = new System.Collections.Generic.List<Button>();
        // The game behind the menu: a save to continue, the test maps, the loading progress.
        public System.Func<IUiGame> Game;
        public System.Action<System.Action> OnContinue;   // resume the save, then the callback when it stands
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
            continueButton = Choice(0, K("1") + "Continue", "", "continue", out continueLine, Continue);
            Choice(1, K("2") + "Campaign", "The valley, twelve nights. The real game.", Campaign);
            Choice(2, K("3") + "Endless", "No last night: how long can you hold?", Endless);
            // Tests: one small button per map the game lists.
            testsHead = UiKit.Label("tests head", choices, "Tests", 15, UiKit.TextDim, TextAnchor.MiddleCenter, true);
            testsHead.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -178), new Vector2(460, 22));
            testsRow = UiKit.Rect("tests", choices);
            testsRow.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -192), new Vector2(760, 40));
            var cb = UiKit.Button("credits", choices, "Credits", 16, ShowCredits);
            cb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -280), new Vector2(160, 40));

            // After a pick: the words and a bar that follows the game's LoadProgress.
            loading = UiKit.Rect("loading", root).Fill();
            loadWords = UiKit.Label("words", loading, "Loading...", 26, UiKit.Text, TextAnchor.MiddleCenter, true);
            loadWords.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(600, 40));
            var lb = UiKit.Image("bar", loading, new Color(0, 0, 0, 0.6f));
            lb.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(420, 14));
            loadFill = UiKit.Image("fill", lb.transform, UiKit.Gold);
            loadFill.rectTransform.anchorMin = Vector2.zero; loadFill.rectTransform.anchorMax = new Vector2(0, 1);
            loadFill.rectTransform.offsetMin = loadFill.rectTransform.offsetMax = Vector2.zero;
            loading.gameObject.SetActive(false);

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

            question = UiKit.Rect("question", root).Fill();
            var words = UiKit.Label("words", question, "Leave this game?", 30, UiKit.Text, TextAnchor.MiddleCenter, true);
            words.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(600, 50));
            Answer("Yes", -110, Leave);
            Answer("No", 110, Stay);

            resume = UiKit.Rect("resume", root).Fill();
            var old = UiKit.Label("words", resume, "This save comes from an older version of the game.\nIt may play differently now.", 24, UiKit.Text, TextAnchor.MiddleCenter, true);
            old.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(760, 80));
            ResumeChoice(0, K("1") + "Continue (old version)", Stay);
            ResumeChoice(1, K("2") + "New game", () => Pick(Campaign));
            resume.gameObject.SetActive(false);

            root.gameObject.SetActive(false);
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
            Debug.Log("ui: start menu pick " + mode);
            ShowLoading(mode == Campaign ? "Loading the valley..." : mode == Endless ? "Loading Endless..." : "Loading...");
            onStart(mode);
        }

        void Continue()
        {
            var g = Game?.Invoke();
            if (g == null || !g.HasSave) return;
            ShowLoading("Loading " + (g.SaveSummary ?? "your save") + "...");
            Debug.Log("ui: start menu pick continue (" + g.SaveSummary + ")");
            OnContinue?.Invoke(Close);
        }

        void ShowLoading(string words)
        {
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

        void RefreshChoices()
        {
            var g = Game?.Invoke();
            bool save = g != null && g.HasSave;
            continueButton.gameObject.SetActive(save);
            continueLine.text = save ? (g.SaveSummary ?? "Your last game") : "";
            var maps = g != null ? g.TestMaps : null;
            string key = maps == null ? "" : string.Join("|", maps.ConvertAll(m => m.id));
            if (key == testsBuiltFor) return;
            testsBuiltFor = key;
            foreach (var b in testButtons) Object.Destroy(b.gameObject);
            testButtons.Clear();
            int n = maps != null ? maps.Count : 0;
            testsHead.enabled = n > 0;
            const float w = 140f, gap = 8f;
            float x0 = -(n * w + (n - 1) * gap) / 2f + w / 2f;
            for (int i = 0; i < n; i++)
            {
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
            if (root.gameObject.activeSelf) Debug.Log("ui: start menu closed, the game is on after " + Time.realtimeSinceStartup.ToString("0.0") + " s");
            resume.gameObject.SetActive(false);
            loading.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        // For the screenshot log: what the choices show.
        public string Words => (continueButton.gameObject.activeSelf ? "Continue (" + continueLine.text + "), " : "") + "Campaign, Endless" + (testButtons.Count > 0 ? ", tests " + testButtons.Count : "") + (loading.gameObject.activeSelf ? ", loading" : "");

        // While open the keyboard belongs to the menu; the loading bar follows the game.
        public void Keys()
        {
            if (loading.gameObject.activeSelf)
            {
                var g = Game?.Invoke();
                float p = g != null ? g.LoadProgress : -1f;
                loadFill.rectTransform.anchorMax = new Vector2(p >= 0 ? Mathf.Clamp01(p) : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f) * 0.5f, 1);
                loadFill.rectTransform.offsetMax = Vector2.zero;
                return;
            }
            if (resume.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) Stay();
                else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(Campaign);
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
            else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(Campaign);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) Pick(Endless);
        }
    }
}
