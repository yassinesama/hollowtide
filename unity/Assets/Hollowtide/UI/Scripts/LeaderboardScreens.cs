using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The end of a run on the abbey (21 Nov, card leaderboard): when the fire goes out, nights held big, the time into the last
    // night, the rank among this device's runs, the run summary, and a box for a name (no email, no account). The run is saved at
    // once with the name typed last, so closing the game here loses nothing; a new name replaces it (same run id). Then Retry or
    // Menu. Every number comes from the rules' RunScore through the bridge; the store is IUiGame.RunBoard.
    public sealed class RunEnd
    {
        readonly RectTransform root;
        readonly Text held, into, rank, summary;
        readonly InputField nameBox;
        UiRunScore shownFor;
        RunLine line;
        IRunBoard board;
        public Action OnRetry, OnMenu;
        public Func<string, string> EnemyName;

        public bool Showing => root.gameObject.activeSelf;
        public bool Typing => Showing && nameBox.isFocused;
        public string Words => Showing ? held.text + " / " + into.text + " / " + rank.text + " / " + summary.text + " / name " + nameBox.text : "";   // shots

        public RunEnd(Transform canvas)
        {
            var dim = UiKit.Image("RunEnd", canvas, new Color(0, 0, 0, 0.75f));
            dim.raycastTarget = true;
            root = dim.rectTransform.Fill();
            var card = UiLook.Card("card", dim.transform);
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580, 470));
            var t = card.transform;
            var title = UiKit.Label("title", t, "The main base is destroyed", 26, UiKit.Bad, TextAnchor.UpperCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(0, 32));
            held = UiKit.Label("held", t, "", 46, UiKit.Gold, TextAnchor.UpperCenter, true);
            held.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -58), new Vector2(0, 56));
            into = UiKit.Label("into", t, "", 18, UiKit.Text, TextAnchor.UpperCenter);
            into.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(0, 24));
            rank = UiKit.Label("rank", t, "", 24, UiKit.Flame, TextAnchor.UpperCenter, true);
            rank.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -152), new Vector2(0, 30));
            summary = UiKit.Label("summary", t, "", 15, UiKit.TextDim, TextAnchor.UpperCenter);
            summary.horizontalOverflow = HorizontalWrapMode.Wrap;
            summary.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -194), new Vector2(-60, 44));
            var ask = UiKit.Label("ask", t, "Your name on the board", 16, UiKit.Text, TextAnchor.MiddleCenter, true);
            ask.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -258), new Vector2(400, 22));
            nameBox = NameBox(t);
            ((RectTransform)nameBox.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -286), new Vector2(320, 46));
            nameBox.onEndEdit.AddListener(_ => Rename());
            var retry = UiKit.Button("retry", t, "Retry", 20, () => Leave(OnRetry));
            retry.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-110, 26), new Vector2(190, 48));
            var menu = UiKit.Button("menu", t, "Menu", 20, () => Leave(OnMenu));
            menu.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(110, 26), new Vector2(190, 48));
            UiLook.Fonts(card.transform);
            root.gameObject.SetActive(false);
        }

        // Proof scenes: a name typed and confirmed, then Menu pressed, as his hands would.
        public void TypeName(string typed) { nameBox.text = typed; Rename(); }
        public void Hide() => root.gameObject.SetActive(false);   // a film never shows it (replay-click)
        public void PressMenu() => Leave(OnMenu);

        // A plain text box in the card look: dark fill, gold edge, the typed name centred, a grey hint while empty.
        static InputField NameBox(Transform parent)
        {
            var edge = UiKit.Framed("name box", parent, new Color(0.05f, 0.04f, 0.03f, 1f));
            edge.raycastTarget = true;
            var box = edge.gameObject.AddComponent<InputField>();
            var text = UiKit.Label("text", edge.transform, "", 22, UiKit.Text, TextAnchor.MiddleCenter, true);
            text.rectTransform.Fill(8f);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.supportRichText = false;
            var hint = UiKit.Label("hint", edge.transform, RunBoardPlan.NoName, 22, UiKit.TextDim, TextAnchor.MiddleCenter);
            hint.rectTransform.Fill(8f);
            hint.fontStyle = FontStyle.Italic;
            box.textComponent = text;
            box.placeholder = hint;
            box.targetGraphic = edge;
            box.characterLimit = RunBoardPlan.NameMax;
            box.lineType = InputField.LineType.SingleLine;
            return box;
        }

        // Every frame. Opens once per ended run that counts, saves it at once, and stays until Retry or Menu.
        public void Refresh(UiState s, IUiGame game)
        {
            bool counts = RunBoardPlan.Counts(s.score, s.clock.nightCount, s.tutorial.active, game.RunCounts) && game.RunBoard != null;
            if (!counts) { if (s.score == null) shownFor = null; root.gameObject.SetActive(false); return; }
            if (ReferenceEquals(shownFor, s.score)) return;   // already open, or closed with Retry or Menu
            shownFor = s.score;
            board = game.RunBoard;
            line = RunBoardPlan.FromScore(s.score, Guid.NewGuid().ToString("N"), board.LastName, s.mapId, Build(game), DateTime.Now);
            nameBox.text = board.LastName ?? "";
            held.text = s.score.nightsSurvived + (s.score.nightsSurvived == 1 ? " night held" : " nights held");
            into.text = "The fire fell " + NightResultPlan.Clock(s.score.secondsInLastNight) + " into night " + (s.score.nightsSurvived + 1) + ".";
            summary.text = RunBoardPlan.Summary(line, EnemyName);
            rank.text = "";
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Save();
        }

        static string Build(IUiGame game) => VersionPlan.Strip(game.BuildTime, game.BuildKind);

        void Save()
        {
            var saving = line;
            board.Submit(saving, ok =>
            {
                if (saving != line) return;
                board.Top(int.MaxValue, all => { if (saving == line) rank.text = RunBoardPlan.RankWords(RunBoardPlan.Rank(all, line), all.Count); });
            });
        }

        // A new name typed: the same run saved again under it.
        void Rename()
        {
            if (line == null) return;
            var name = RunBoardPlan.CleanName(nameBox.text);
            if (name == line.name) return;
            line.name = name;
            Save();
        }

        void Leave(Action then)
        {
            Rename();
            root.gameObject.SetActive(false);
            line = null;
            then?.Invoke();
        }
    }

    // The menu's Leaderboard (21 Nov): the top 20, best first, one row each (place, name, nights, the time into the last night,
    // the day), this device's best lit in gold. Asked of the store each time it opens.
    public sealed class BoardPanel
    {
        readonly RectTransform root, rows;
        readonly Text empty;
        readonly List<GameObject> made = new List<GameObject>();
        public bool Open => root.gameObject.activeSelf;
        public Transform Root => root;   // opened from the menu, so the menu's HUD fade leaves it alone (HollowtideUI.HideHud)
        public int RowCount { get; private set; }   // shots
        // Shots: open AND drawn (21 Nov: the first proof counted six rows on a board the menu's fade had at alpha 0).
        public bool Visible
        {
            get
            {
                if (!Open) return false;
                float a = 1f;
                for (var t = root; t != null; t = t.parent as RectTransform) { var g = t.GetComponent<CanvasGroup>(); if (g != null) a *= g.alpha; }
                return a > 0.5f;
            }
        }

        public BoardPanel(Transform canvas)
        {
            root = UiKit.Rect("leaderboard", canvas).Fill();
            // A shade over the whole menu, then a solid card (21 Nov: the menu's question showed through the card).
            var dim = UiKit.Image("dim", root, new Color(0.02f, 0.02f, 0.04f, 0.75f));
            dim.rectTransform.Fill();
            dim.raycastTarget = true;
            var card = UiKit.Image("card", root, new Color(0.07f, 0.06f, 0.05f, 1f));
            card.raycastTarget = true;
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720, 760));
            var head = UiKit.Label("head", root, "Leaderboard", 32, UiKit.Gold, TextAnchor.MiddleCenter, true);
            head.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 340), new Vector2(600, 44));
            var sub = UiKit.Label("sub", root, "Nights held on the abbey. On this device for now.", 15, UiKit.TextDim, TextAnchor.MiddleCenter);
            sub.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 306), new Vector2(600, 22));
            rows = UiKit.Rect("rows", root);
            rows.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, 286), new Vector2(660, 580));
            empty = UiKit.Label("empty", root, "No runs yet. Hold the main base as long as you can.", 18, UiKit.TextDim, TextAnchor.MiddleCenter);
            empty.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660, 40));
            var back = UiKit.Button("back", root, "Back", 22, Hide);
            back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -340), new Vector2(180, 52));
            UiLook.Fonts(root);
            root.gameObject.SetActive(false);
        }

        public void Hide() => root.gameObject.SetActive(false);

        public void Show(IRunBoard board)
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Fill(null, null);
            board?.Top(RunBoardPlan.BoardSize, top => Fill(top, board.Device));
        }

        void Fill(List<RunLine> top, string device)
        {
            foreach (var g in made) UnityEngine.Object.Destroy(g);
            made.Clear();
            RowCount = top?.Count ?? 0;
            empty.gameObject.SetActive(RowCount == 0);
            if (top == null) return;
            var best = RunBoardPlan.BestOf(top, device);
            const float h = 28f;
            for (int i = 0; i < top.Count; i++)
            {
                var r = top[i];
                bool mine = r == best;
                var bg = UiKit.Image("row " + (i + 1), rows, mine ? new Color(0.85f, 0.65f, 0.25f, 1f) : (i % 2 == 0 ? new Color(1, 1, 1, 0.04f) : new Color(0, 0, 0, 0)));
                bg.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -i * h), new Vector2(0, h - 2));
                made.Add(bg.gameObject);
                var c = mine ? new Color(0.08f, 0.06f, 0.03f, 1f) : UiKit.Text;   // dark on the gold bar (21 Nov: gold on gold could not be read)
                Cell(bg.transform, (i + 1) + ".", 16, 50, TextAnchor.MiddleRight, c, true);
                Cell(bg.transform, r.name, 76, 260, TextAnchor.MiddleLeft, c, mine);
                Cell(bg.transform, r.nights + (r.nights == 1 ? " night" : " nights"), 350, 120, TextAnchor.MiddleRight, c, true);
                Cell(bg.transform, NightResultPlan.Clock(r.seconds), 480, 70, TextAnchor.MiddleRight, c, false);
                Cell(bg.transform, RunBoardPlan.Day(r.date), 570, 80, TextAnchor.MiddleRight, mine ? c : UiKit.TextDim, false);
            }
            UiLook.Fonts(rows);
        }

        static void Cell(Transform row, string words, float x, float w, TextAnchor align, Color c, bool bold)
        {
            var t = UiKit.Label("cell", row, words, 17, c, align, bold);
            t.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(w, 0));
        }
    }
}
