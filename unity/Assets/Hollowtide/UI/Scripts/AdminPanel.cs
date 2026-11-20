using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The admin panel for playing around, in every jam build. The backquote key (under Escape)
    // or the Admin button on the top strip opens and closes it. One scrolling column on the right:
    // spawn enemies at the rifts, spawn units at the hero, give items, jump the clock and the
    // season, skip the night, the three cheats, kill all enemies, fill every hopper.
    // Every button is one admin command from CONTRACT.md section 4; the sim does the work.
    public class AdminPanel
    {
        public const KeyCode ToggleKey = KeyCode.BackQuote;
        const float Width = 300f;
        float RowH = 28f;   // 48 on touch, so every row is big enough for a thumb

        readonly UiCatalog catalog;
        readonly System.Action<UiCommand> send;
        readonly RectTransform root, content;
        readonly Text status;
        int riftChoice = -1;   // -1 every open rift, else the rift's index in the state list
        readonly List<(int index, Image frame)> riftButtons = new List<(int, Image)>();
        Image allRifts;
        RectTransform riftRow;
        int riftCount = -1;
        bool fireImmortal, revealAll, godMode, endlessPile;
        readonly List<System.Action> refreshers = new List<System.Action>();

        // One slider per monster kind: how many a minute keep spawning. Moving it sends
        // DebugSetSpawnRate at most four times a second; when left alone it shows the sim's value.
        class Rate { public string kind; public Slider slider; public Text label; public float pending = -1f; public float lastSent, lastTouched; }
        readonly List<Rate> rates = new List<Rate>();
        Slider waveSlider; Text waveLabel; float wavePending = -1f, waveSent, waveTouched;
        Slider batchSlider; Text batchLabel; float batchPending = -1f, batchSent, batchTouched;
        Slider radiusSlider; Text radiusLabel; float radiusPending = -1f, radiusSent, radiusTouched;
        RectTransform mapBox;
        // Next night: one row per enemy kind, its whole night's count changed with the buttons (DebugSetNextNight).
        class NightRow { public string kind; public Text label; public int live, shown = -1; public float touched = -10f; }
        readonly List<NightRow> nightRows = new List<NightRow>();
        RectTransform nextBox;
        Text nextEmpty;
        string nextKinds;
        System.Action<string> restartOn;
        readonly List<(string id, Image frame, Text text, string label)> mapButtons = new List<(string, Image, Text, string)>();
        int mapsShown = -1;

        void BuildMapButtons()
        {
            foreach (var mb in mapButtons) Object.Destroy(mb.frame.gameObject);
            mapButtons.Clear();
            foreach (var (id, label) in catalog.maps)
            {
                string m = id;
                var b = UiKit.Button("map " + id, mapBox, label, 12, () => restartOn(m));
                b.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
                mapButtons.Add((id, b.GetComponent<Image>(), b.GetComponentInChildren<Text>(), label));
            }
            mapsShown = catalog.maps.Count;
        }

        public bool Open => root.gameObject.activeSelf;
        public void Destroy() => Object.Destroy(root.gameObject);
        public void TouchWords() { if (status.text.StartsWith("Key")) status.text = "Tap Admin to close"; }
        public void BelowStrip(float stripHeight) => root.offsetMax = new Vector2(root.offsetMax.x, -stripHeight - 6f);
        public void Toggle() => root.gameObject.SetActive(!Open);

        public System.Action<int> RestartAtRing;
        // The game, for the frame cap (set by the entry component).
        public IUiGame game;
        readonly Image[] ringFrames = new Image[4];

        public AdminPanel(Transform parent, UiCatalog catalog, float top, float bottom, System.Func<UiState> state, System.Action<UiCommand> send, System.Action<string> restartOn, bool touch = false)
        {
            if (touch) RowH = 48f;
            this.catalog = catalog;
            this.send = send;
            var panel = UiKit.Framed("AdminPanel", parent, UiKit.Panel);
            panel.raycastTarget = true;
            root = panel.rectTransform;
            root.anchorMin = new Vector2(1, 0); root.anchorMax = new Vector2(1, 1); root.pivot = new Vector2(1, 0.5f);
            root.offsetMin = new Vector2(-Width - 8, bottom); root.offsetMax = new Vector2(-8, -top);

            var title = UiKit.Label("title", panel.transform, "Admin, for playing around", 16, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(-20, 20));
            status = UiKit.Label("status", panel.transform, "Key ` opens and closes this", 12, UiKit.TextDim, TextAnchor.UpperLeft);
            status.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -28), new Vector2(-20, 16));

            // The scrolling column.
            var view = UiKit.Image("view", panel.transform, new Color(0, 0, 0, 0.01f));
            view.raycastTarget = true;
            view.rectTransform.anchorMin = Vector2.zero; view.rectTransform.anchorMax = Vector2.one;
            view.rectTransform.offsetMin = new Vector2(6, 6); view.rectTransform.offsetMax = new Vector2(-6, -48);
            view.gameObject.AddComponent<RectMask2D>();
            content = UiKit.Rect("content", view.transform);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 4; col.padding = new RectOffset(4, 4, 2, 8);
            col.childControlWidth = true; col.childControlHeight = true; col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = view.rectTransform;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            // Maps: a new run on that map.
            // Maps: every map the game offers (made by hand or generated), the current one marked.
            // The list is rebuilt when the game offers more maps.
            Chapter("Map");
            Header("Start a new run on");
            mapBox = UiKit.Rect("maps", body);
            var mv = mapBox.gameObject.AddComponent<VerticalLayoutGroup>();
            mv.spacing = 4; mv.childControlWidth = true; mv.childControlHeight = true; mv.childForceExpandWidth = true; mv.childForceExpandHeight = false;
            this.restartOn = restartOn;
            // Restart this map at a ring: every stage of the game, without playing up to it.
            Header("Restart this map at ring");
            var ringRow = Row();
            for (int r = 0; r < 4; r++) { int ring = r; ringFrames[r] = SmallButton(ringRow, "Ring " + r, () => RestartAtRing?.Invoke(ring)); }

            // The coming night's enemies, each count changeable (16 Nov): rows follow the game's list.
            Chapter("Next night");
            nextBox = body;
            nextEmpty = UiKit.Label("none", body, "Not known yet: an endless map, or the night is already on.", 12, UiKit.TextDim, TextAnchor.MiddleLeft, true);
            nextEmpty.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
            // Night trials (sim, 16 Nov): each night keeps its dusk and ends on the result panel; a lost night waits for a replay.
            TileToggle(TileRow(), UiIcons.Group.Controls, "moon", "Night trials: each night keeps its dusk and ends on the result panel", () => state().nightTrialsOn, v => send(new NightTrials { on = v }));
            // Back to this night's dusk with the counts above, by day or in the middle of the night (16 Nov).
            replayNight = SmallButton(Row(), "Replay this night", () => send(new RetryNight()));
            UiKit.AddTip(replayNight.gameObject, () => state().canRetryNight ? null : "There is no night to replay yet");

            // Enemies.
            Chapter("Enemies: spawn at the rifts");
            riftRow = Row();
            allRifts = SmallButton(riftRow, "All rifts", () => riftChoice = -1);
            // One picture per enemy (16 Nov, "Admin could have image too"), its name in the tip.
            RectTransform enemyRow = null; int enemiesIn = 0;
            foreach (var kind in catalog.enemyOrder)
            {
                if (!catalog.Open(kind)) continue;
                string k = kind;
                if (enemyRow == null || enemiesIn == TilesPerRow) { enemyRow = TileRow(); enemiesIn = 0; }
                // By day the core heals every hit, so a boss jumps the clock to night first (that also starts tonight's waves).
                Tile(enemyRow, UiIcons.Group.Enemies, k, "Spawn 1 " + Singular(catalog.EnemyName(kind)), () =>
                {
                    if (catalog.IsBoss(k) && state().clock.phase != UiPhase.Night) send(new DebugSetPhase { phase = "Night" });
                    send(new DebugSpawnEnemy { kind = k, riftIndex = riftChoice, count = 1 });
                });
                enemiesIn++;
            }

            // Monsters per minute.
            Chapter("Keep spawning");
            foreach (var kind in catalog.enemyOrder)
            {
                if (!catalog.Open(kind)) continue;
                var r = new Rate { kind = kind };
                var row = UiKit.Rect("rate " + kind, body);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH + 6;
                r.label = UiKit.Label("label", row, "", 12, UiKit.Text, TextAnchor.UpperLeft, true);
                r.label.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(4, 0), new Vector2(-8, 16));
                r.slider = UiKit.Slider(row, 0f, 120f, v => { r.pending = Mathf.Round(v); r.lastTouched = Time.unscaledTime; });
                r.slider.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(4, 2), new Vector2(-8, 14));
                rates.Add(r);
            }
            // Keep spawning comes out in batches, this many seconds apart.
            {
                var row = UiKit.Rect("spawn batch", body);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH + 6;
                batchLabel = UiKit.Label("label", row, "", 12, UiKit.Text, TextAnchor.UpperLeft, true);
                batchLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(4, 0), new Vector2(-8, 16));
                batchSlider = UiKit.Slider(row, 5f, 30f, v => { batchPending = Mathf.Round(v); batchTouched = Time.unscaledTime; });
                batchSlider.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(4, 2), new Vector2(-8, 14));
            }
            // Wave size: every night's waves times this, on any map.
            {
                var row = UiKit.Rect("wave size", body);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH + 6;
                waveLabel = UiKit.Label("label", row, "", 12, UiKit.Text, TextAnchor.UpperLeft, true);
                waveLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(4, 0), new Vector2(-8, 16));
                waveSlider = UiKit.Slider(row, 0f, 10f, v => { wavePending = Mathf.Round(v * 4f) / 4f; waveTouched = Time.unscaledTime; });
                waveSlider.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(4, 2), new Vector2(-8, 14));
            }
            Wide("Stop all spawning", () =>
            {
                foreach (var r in rates) { r.pending = -1f; r.slider.SetValueWithoutNotify(0); r.lastTouched = Time.unscaledTime; send(new DebugSetSpawnRate { kind = r.kind, perMinute = 0 }); }
            });

            // Build circle round the hero, in tiles; 0 turns it off.
            Chapter("Build circle");
            {
                var row = UiKit.Rect("build circle", body);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH + 6;
                radiusLabel = UiKit.Label("label", row, "", 12, UiKit.Text, TextAnchor.UpperLeft, true);
                radiusLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(4, 0), new Vector2(-8, 16));
                radiusSlider = UiKit.Slider(row, 0f, 200f, v => { radiusPending = Mathf.Round(v); radiusTouched = Time.unscaledTime; });
                radiusSlider.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(4, 2), new Vector2(-8, 14));
            }
            // Units.
            bool anyUnit = false;
            foreach (var kind in catalog.unitKinds) if (catalog.UnitOpen(kind)) anyUnit = true;
            if (anyUnit)
            {
                Chapter("Units: spawn at the hero");
                var unitRow = TileRow();
                foreach (var kind in catalog.unitKinds)
                {
                    if (!catalog.UnitOpen(kind)) continue;
                    string k = kind;
                    Tile(unitRow, UiIcons.Group.Units, k, "Spawn 1 " + kind + " at the hero", () => send(new DebugSpawnUnit { kind = k, pos = state().hero.pos, count = 1 }));
                }
            }

            // Items.
            Chapter("Pile and core");
            Header("Give 100 to the pile");
            Wide("Core: one level up", () => send(new DebugSetCoreLevel { level = state().hearthfire.level + 1 }));
            Wide("Rich: 1000 of everything", () => { foreach (var richItem in catalog.pileOrder) send(new DebugGive { item = richItem, count = 1000 }); });
            RectTransform itemRow = null; int inRow = 0;
            foreach (var item in catalog.pileOrder)
            {
                if (!catalog.Open(item)) continue;
                if (itemRow == null || inRow == TilesPerRow) { itemRow = TileRow(); inRow = 0; }
                string it = item;
                Tile(itemRow, UiIcons.Group.Items, it, "Give 100 " + catalog.ItemName(item), () => send(new DebugGive { item = it, count = 100 }));
                inRow++;
            }

            // Time.
            Chapter("Time");
            var phases = Row();
            phases.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            foreach (var ph in new[] { "Day", "Dusk", "Night" }) { string p = ph; Tile(phases, UiIcons.Group.Controls, p == "Day" ? "sun" : p == "Dusk" ? "dusk" : "moon", "Jump the clock to " + p.ToLowerInvariant(), () => send(new DebugSetPhase { phase = p })); }
            var seasons = Row();
            foreach (var se in new[] { "Summer", "Autumn", "Winter", "Spring" }) { string x = se; SmallButton(seasons, x, () => send(new DebugSetSeason { season = x })); }
            Wide("Skip the night (kill all, go to dawn)", () => send(new DebugSkipNight()));

            // Cheats, shown as on or off.
            Chapter("Cheats");
            var cheats = TileRow();
            TileToggle(cheats, UiIcons.Group.Buildings, ContentData.Picture("base"), "Core cannot fall", () => fireImmortal, v => { fireImmortal = v; send(new DebugFireImmortal { on = v }); });
            TileToggle(cheats, UiIcons.Group.Controls, "eye", "Reveal the whole map", () => revealAll, v => { revealAll = v; send(new DebugRevealAll { on = v }); });
            TileToggle(cheats, UiIcons.Group.Controls, "shield", "Hero cannot die", () => godMode, v => { godMode = v; send(new DebugHeroGodMode { on = v }); });
            TileToggle(cheats, UiIcons.Group.Controls, "infinity", "Endless pile", () => endlessPile, v => { endlessPile = v; send(new DebugEndlessPile { on = v }); });

            // Frame cap: 30 saves battery and heat, 60 is smoother.
            Chapter("Frame cap");
            var capRow = Row();
            foreach (var fps in new[] { 30, 60 })
            {
                int f = fps;
                var b = SmallButton(capRow, fps + " a second", () => game?.SetFrameCap(f));
                refreshers.Add(() => Highlight(b, game != null && game.FrameCap == f));
            }

            Chapter("Fight");
            Wide("Kill all enemies", () => send(new DebugKillAllEnemies()));
            Wide("Fill every tower hopper", () => send(new DebugFillHoppers()));

            root.gameObject.SetActive(false);
        }

        static string Singular(string plural)
        {
            if (plural.StartsWith("the ")) plural = plural.Substring(4);
            return plural.EndsWith("s") ? plural.Substring(0, plural.Length - 1) : plural;
        }

        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "DebugSpawnEnemy", "Spawn enemy" }, { "DebugSpawnUnit", "Spawn unit" }, { "DebugGive", "Give" },
            { "DebugSetPhase", "Jump the clock" }, { "DebugSetSeason", "Change the season" }, { "DebugSkipNight", "Skip the night" },
            { "DebugFireImmortal", "Core cannot fall" }, { "DebugRevealAll", "Reveal the map" }, { "DebugKillAllEnemies", "Kill all enemies" },
            { "DebugHeroGodMode", "Hero cannot die" }, { "DebugEndlessPile", "Endless pile" }, { "DebugFillHoppers", "Fill hoppers" }, { "DebugWaveMultiplier", "Wave size" }, { "DebugBuildRadius", "Build circle" }, { "DebugSetSpawnRate", "Spawn rate" }, { "DebugSetNextNight", "Next night" }, { "RetryNight", "Replay this night" }, { "NightTrials", "Night trials" },
        };

        // A chapter: a header button that opens or closes everything under it, remembered between games
        // (16 Nov: the panel had grown too long to scroll). Rows made after it go inside it.
        RectTransform body;
        void Chapter(string title)
        {
            string key = "hollowtide.admin.open." + title;
            var head = UiKit.Button("chapter " + title, content, null, 13, null);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
            // Each chapter's own picture before its name (16 Nov).
            var (hg, hk) = ChapterIcon(title);
            var hi = UiKit.Image("icon", head.transform, Color.white);
            hi.raycastTarget = false;
            hi.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(20, 20));
            UiIcons.Apply(hi, hg, hk, Color.gray);
            hi.preserveAspect = true;
            var label = UiKit.Label("text", head.transform, "", 13, UiKit.Gold, TextAnchor.MiddleLeft, true);
            label.rectTransform.Fill();
            label.rectTransform.offsetMin = new Vector2(10, 0);
            var box = UiKit.Rect("chapter " + title + " body", content);
            var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 4; v.padding = new RectOffset(8, 0, 0, 6);
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            void Show(bool open)
            {
                box.gameObject.SetActive(open);
                label.text = (open ? "-        " : "+        ") + title;
            }
            Show(PlayerPrefs.GetInt(key, 0) == 1);
            head.onClick.AddListener(() =>
            {
                bool open = !box.gameObject.activeSelf;
                Show(open);
                PlayerPrefs.SetInt(key, open ? 1 : 0);
                PlayerPrefs.Save();
            });
            body = box;
        }

        // The picture of a chapter, by its title.
        static (UiIcons.Group, string) ChapterIcon(string title)
        {
            if (title.StartsWith("Map")) return (UiIcons.Group.Controls, "map");
            if (title.StartsWith("Next night")) return (UiIcons.Group.Controls, "moon");
            if (title.StartsWith("Enemies") || title.StartsWith("Keep spawning")) return (UiIcons.Group.Enemies, ContentData.FirstEnemy());
            if (title.StartsWith("Build circle")) return (UiIcons.Group.Controls, "circle");
            if (title.StartsWith("Units")) return (UiIcons.Group.Units, ContentData.FirstUnit());
            if (title.StartsWith("Pile")) return (UiIcons.Group.Items, "wood");
            if (title.StartsWith("Time")) return (UiIcons.Group.Controls, "sun");
            if (title.StartsWith("Cheats")) return (UiIcons.Group.Controls, "star");
            if (title.StartsWith("Frame")) return (UiIcons.Group.Controls, "frames");
            if (title.StartsWith("Fight")) return (UiIcons.Group.Units, "hero_sword");
            return (UiIcons.Group.Controls, title);
        }

        // A row of picture tiles, and one tile: its picture, its words in the tip (16 Nov, "Admin could have image too").
        const int TilesPerRow = 6;
        RectTransform TileRow()
        {
            var r = Row();
            r.GetComponent<LayoutElement>().preferredHeight = 40;
            r.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            return r;
        }
        Image Tile(RectTransform row, UiIcons.Group g, string kind, string tip, System.Action onClick)
        {
            var b = UiKit.Button(kind, row, tip, 12, onClick);
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 40;
            UiKit.Picture(b, g, kind, 3f);
            UiKit.AddTip(b.gameObject, () => tip);
            return b.GetComponent<Image>();
        }
        // An on or off as a tile: in colour with a bright frame when on, greyed when off.
        void TileToggle(RectTransform row, UiIcons.Group g, string kind, string tip, System.Func<bool> get, System.Action<bool> set)
        {
            var b = UiKit.Button(kind, row, tip, 12, null);
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 40;
            var pic = UiKit.Picture(b, g, kind, 3f);
            b.onClick.AddListener(() => set(!get()));
            UiKit.AddTip(b.gameObject, () => tip + (get() ? ": on" : ": off"));
            var frame = b.GetComponent<Image>();
            refreshers.Add(() =>
            {
                bool on = get();
                frame.color = on ? new Color(1f, 0.85f, 0.35f, 1f) : UiKit.TextDim;
                frame.transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.Panel;
                pic.color = on ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.8f);
            });
        }

        void Header(string text)
        {
            var t = UiKit.Label("header", body, text, 12, UiKit.TextDim, TextAnchor.LowerLeft, true);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;
        }

        RectTransform Row()
        {
            var r = UiKit.Rect("row", body);
            r.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 4; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            return r;
        }

        Image replayNight;

        Image SmallButton(RectTransform row, string label, System.Action onClick)
        {
            var b = UiKit.Button(label, row, label, 12, onClick);
            return b.GetComponent<Image>();
        }

        void Wide(string label, System.Action onClick) => SmallButton(Row(), label, onClick);

        void Toggle(string label, System.Func<bool> get, System.Action<bool> set)
        {
            var b = UiKit.Button(label, Row(), label, 12, null);
            var text = b.GetComponentInChildren<Text>();
            var frame = b.GetComponent<Image>();
            b.onClick.AddListener(() => set(!get()));
            refreshers.Add(() =>
            {
                text.text = label + ": " + (get() ? "on" : "off");
                frame.color = get() ? Color.white : UiKit.Gold;
                frame.transform.GetChild(0).GetComponent<Image>().color = get() ? new Color(0.45f, 0.34f, 0.14f) : UiKit.PanelLight;
            });
        }

        // A new run starts with every cheat off.
        public void ResetRun() { fireImmortal = revealAll = godMode = endlessPile = false; riftChoice = -1; }

        // Returns the words of a no, so the caller can float them over the map too (never a silent zero).
        public string ShowResult(UiCommand cmd, UiResult r)
        {
            string name = Names.TryGetValue(cmd.GetType().Name, out var n) ? n : cmd.GetType().Name;
            string why = r.ok ? null : NoWords(cmd, r.reason);
            status.text = r.ok ? name + ": done" : name + ": " + why;
            status.color = r.ok ? UiKit.Good : UiKit.Bad;
            return why;
        }

        // A unit or monster kind the map dropped answers unknown_kind (9 Nov): say which, in words.
        string NoWords(UiCommand cmd, string reason)
        {
            string kind = cmd is DebugSpawnUnit su ? su.kind : cmd is DebugSpawnEnemy se ? se.kind : null;
            if (reason == "unknown_kind" && kind != null) return "The map has no " + kind.Replace('_', ' ') + " at this ring";
            return catalog.Words.Refused(reason);
        }

        // The rows follow the kinds the game lists for the coming night; a count just changed here shows
        // for a moment before the game's answer replaces it.
        void RefreshNextNight(UiState s)
        {
            var plan = AdminPlan.NextNight(s.nextNight);
            string kinds = string.Join(",", plan.ConvertAll(x => x.kind));
            if (kinds != nextKinds)
            {
                nextKinds = kinds;
                foreach (var r in nightRows) Object.Destroy(r.label.transform.parent.gameObject);
                nightRows.Clear();
                foreach (var g in plan)
                {
                    var r = new NightRow { kind = g.kind };
                    var row = UiKit.Rect("next " + g.kind, nextBox);
                    row.gameObject.AddComponent<LayoutElement>().preferredHeight = RowH;
                    var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                    h.spacing = 3; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;
                    r.label = UiKit.Label("label", row, "", 12, UiKit.Text, TextAnchor.MiddleLeft, true);
                    r.label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                    foreach (int step in AdminPlan.Steps)
                    {
                        int d = step;
                        var b = UiKit.Button((d > 0 ? "+" : "") + d, row, (d > 0 ? "+" : "") + d, 11, () =>
                        {
                            int from = r.shown >= 0 && Time.unscaledTime - r.touched < 1.5f ? r.shown : r.live;
                            r.shown = Mathf.Max(0, from + d);
                            r.touched = Time.unscaledTime;
                            send(new DebugSetNextNight { enemy = r.kind, count = r.shown });
                        });
                        b.gameObject.AddComponent<LayoutElement>().preferredWidth = 34;
                    }
                    nightRows.Add(r);
                }
            }
            nextEmpty.gameObject.SetActive(nightRows.Count == 0);
            foreach (var r in nightRows)
            {
                var g = plan.Find(x => x.kind == r.kind);
                r.live = g.total;
                int n = r.shown >= 0 && Time.unscaledTime - r.touched < 1.5f ? r.shown : r.live;
                r.label.text = AdminPlan.Words(catalog.EnemyName(r.kind), n);
            }
        }

        // Called every frame while open: rift buttons follow the map, toggles show on or off.
        public void Refresh(UiState s, Vector2 hearthfire)
        {
            if (!Open) return;
            RefreshNextNight(s);
            if (replayNight != null) { var g = replayNight.GetComponent<CanvasGroup>() ?? replayNight.gameObject.AddComponent<CanvasGroup>(); g.alpha = s.canRetryNight ? 1f : 0.45f; }
            if (s.rifts.Count != riftCount)
            {
                riftCount = s.rifts.Count;
                foreach (var (_, f) in riftButtons) Object.Destroy(f.gameObject);
                riftButtons.Clear();
                for (int i = 0; i < s.rifts.Count; i++)
                {
                    int index = i;
                    riftButtons.Add((i, SmallButton(riftRow, Direction(s.rifts[i].pos - hearthfire), () => riftChoice = index)));
                }
            }
            Highlight(allRifts, riftChoice == -1);
            foreach (var (i, f) in riftButtons) Highlight(f, riftChoice == i);
            foreach (var r in refreshers) r();
            if (catalog.maps.Count != mapsShown) BuildMapButtons();
            for (int r = 0; r < 4; r++) Highlight(ringFrames[r], catalog.maxRing == r);
            foreach (var mb in mapButtons)
            {
                bool here = mb.id == s.mapId;
                Highlight(mb.frame, here);
                mb.text.text = here ? mb.label + "  (playing)" : mb.label;
            }
            if (waveSlider != null)
            {
                if (wavePending >= 0 && Time.unscaledTime - waveSent > 0.25f)
                {
                    send(new DebugWaveMultiplier { multiplier = wavePending });
                    waveSent = Time.unscaledTime; wavePending = -1f;
                }
                bool touchingWave = Time.unscaledTime - waveTouched < 1f;
                if (!touchingWave) waveSlider.SetValueWithoutNotify(s.waveMultiplier);
                float wv = touchingWave ? Mathf.Round(waveSlider.value * 4f) / 4f : s.waveMultiplier;
                waveLabel.text = "Wave size: " + wv.ToString("0.##") + " times" + (wv == 1f ? " (normal)" : "");

                if (batchPending >= 0 && Time.unscaledTime - batchSent > 0.25f)
                {
                    send(new DebugSetSpawnBatch { seconds = Mathf.RoundToInt(batchPending) });
                    batchSent = Time.unscaledTime; batchPending = -1f;
                }
                bool touchingBatch = Time.unscaledTime - batchTouched < 1f;
                if (!touchingBatch) batchSlider.SetValueWithoutNotify(s.spawnBatchSeconds);
                batchLabel.text = "Batch every " + (touchingBatch ? Mathf.RoundToInt(batchSlider.value) : s.spawnBatchSeconds) + " s";

                if (radiusPending >= 0 && Time.unscaledTime - radiusSent > 0.25f)
                {
                    send(new DebugBuildRadius { tiles = radiusPending });
                    radiusSent = Time.unscaledTime; radiusPending = -1f;
                }
                bool touchingRadius = Time.unscaledTime - radiusTouched < 1f;
                if (!touchingRadius) radiusSlider.SetValueWithoutNotify(s.buildRadiusTiles);
                int tiles = Mathf.RoundToInt(touchingRadius ? radiusSlider.value : s.buildRadiusTiles);
                radiusLabel.text = tiles == 0 ? "Build circle: off" : "Build circle: " + tiles + " tiles";
            }
            foreach (var r in rates)
            {
                if (r.pending >= 0 && Time.unscaledTime - r.lastSent > 0.25f)
                {
                    send(new DebugSetSpawnRate { kind = r.kind, perMinute = r.pending });
                    r.lastSent = Time.unscaledTime; r.pending = -1f;
                }
                // Left alone for a second: follow the sim's live value.
                float live = s.spawnRates.TryGetValue(r.kind, out var v) ? v : 0f;
                bool touching = Time.unscaledTime - r.lastTouched < 1f;
                if (!touching) r.slider.SetValueWithoutNotify(live);
                var name = catalog.EnemyName(r.kind);
                r.label.text = char.ToUpper(name[0]) + name.Substring(1) + ": " + Mathf.RoundToInt(touching ? r.slider.value : live) + " a minute";
            }
        }

        static void Highlight(Image frame, bool on)
        {
            frame.color = on ? Color.white : UiKit.Gold;
            frame.transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.PanelLight;
        }

        // A rift is named by where it lies from the Hearthfire: west, east, north, south.
        static string Direction(Vector2 d) => Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? (d.x < 0 ? "West" : "East") : (d.y < 0 ? "South" : "North");
    }
}
