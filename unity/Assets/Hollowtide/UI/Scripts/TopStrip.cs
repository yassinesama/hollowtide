using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The strip across the top: the clock (day, phase, time left, season), the pile as a row of
    // mineral squares with counts, the core's level with a gem, and the speed buttons.
    public partial class TopStrip
    {
        const float H = 44f;
        readonly UiCatalog catalog;
        readonly Text day, phase, timeLeft, seasonText, fireText, fullText, mapText;
        readonly Image mapTip, endlessTag;
        bool mapTipWanted;
        public bool MapTipForced;   // shots: the map name box shown without a pointer
        readonly Image seasonIcon, phaseBar, phaseBarBack, flame;
        readonly List<(string item, GameObject go, Text count)> pile = new List<(string, GameObject, Text)>();
        readonly RectTransform pileRow;
        readonly Image[] speedFrames = new Image[4];
        // Under the strip: what each item gained and lost over the last game minute.
        readonly Dictionary<string, PileRate> rates = new Dictionary<string, PileRate>();
        readonly Text rateLine;
        Image rateBack;   // a dark band behind the "a minute" line, so it reads over the world (17 Nov)
        float rateClock;
        string rateMap;

        // How many buildings have stopped, last in the pile row. A press goes to the next one.
        readonly RectTransform redBadge;
        readonly Image redHit;
        readonly Text redCount;
        public System.Action OnRedBadge;
        public bool RedHovered { get; private set; }

        // Zero hides it.
        public void ShowRed(int count)
        {
            bool on = count > 0;
            if (redBadge.gameObject.activeSelf != on) redBadge.gameObject.SetActive(on);
            if (!on) { RedHovered = false; return; }
            var words = count.ToString();
            if (redCount.text != words) redCount.text = words;
        }

        // The name of the pile item under the mouse, so the cursor label can say "coal".
        public string HoveredItem { get; private set; }
        // The items unlocked this game (HollowtideUI keeps it): each keeps its cell, a 0 shown grey (11 Nov).
        public ICollection<string> Known;
        readonly List<string> stripRow = new List<string>();
        public void ResetRow() => stripRow.Clear();
        public string SpeedTip { get; set; }   // the speed button under the mouse, with its key; set by the shots too

        // "+10 wood" under a pile counter when the hero brings something in, so the player sees
        // where the carried items went. Gains close together add up on one label.
        class Gain { public Text text; public int total; public float last; }
        readonly Dictionary<string, Gain> gains = new Dictionary<string, Gain>();
        readonly Transform stripRoot;

        public void FloatGain(string item, int amount)
        {
            if (!gains.TryGetValue(item, out var g))
            {
                var t = UiKit.Label("gain " + item, stripRoot, "", 15, UiKit.Good, TextAnchor.MiddleCenter, true);
                t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                t.rectTransform.sizeDelta = new Vector2(140, 22);
                t.raycastTarget = false;
                g = gains[item] = new Gain { text = t };
            }
            if (Time.unscaledTime - g.last > 1.5f) g.total = 0;
            g.total += amount;
            g.last = Time.unscaledTime;
        }

        RectTransform stripRect;
        public RectTransform Root => stripRect;

        // A film plays (22 Nov, Yassine: "in the replay I cannot see the resources"): the strip stays, read from the film's own
        // state, with its buttons hidden, since nobody plays a film. Off again, the buttons it hid come back, and only those.
        readonly List<GameObject> hiddenForFilm = new List<GameObject>();
        public bool Watching { get; private set; }
        public void Watch(bool on)
        {
            if (Watching == on) return;
            Watching = on;
            if (on)
            {
                foreach (var b in stripRect.GetComponentsInChildren<Button>(false))
                    if (!b.transform.IsChildOf(pileRow)) { b.gameObject.SetActive(false); hiddenForFilm.Add(b.gameObject); }
                ShowRed(0);   // the stopped buildings of the game left behind, not the film's
            }
            else { foreach (var g in hiddenForFilm) if (g != null) g.SetActive(true); hiddenForFilm.Clear(); }
        }
        // Shots and the replay check: the counts the pile row shows now, "wood 12, stone 3"; empty when none shows.
        public string PileWords
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                if (!pileRow.gameObject.activeInHierarchy) return "";
                foreach (var (item, go, count) in pile) if (go.activeSelf) sb.Append(sb.Length > 0 ? ", " : "").Append(item).Append(' ').Append(count.text);
                return sb.ToString();
            }
        }

        // The first item the pile row shows and its count ("wood 120"), for a touch replay's slim top line; empty when none shows.
        public string FirstPile(System.Func<string, string> name)
        {
            foreach (var (item, go, count) in pile) if (go.activeSelf) return name(item) + " " + count.text;
            return "";
        }

        // Phone width: the pile gets its own second line, everything else moves to the first.
        public float UseTwoRows()
        {
            const float tall = 100f;
            foreach (RectTransform child in stripRect)
            {
                if (child == pileRow || child.name == "fill") continue;
                child.anchoredPosition += new Vector2(0, 22);
                // Buttons at least 48 units tall on a phone, for a thumb.
                if (child.GetComponent<Button>() != null) child.sizeDelta = new Vector2(child.sizeDelta.x, 48f);
            }
            // Its own centred second line on a phone.
            pileRow.anchorMin = pileRow.anchorMax = pileRow.pivot = new Vector2(0.5f, 0.5f);
            pileRow.anchoredPosition = new Vector2(0, -26);
            redHit.rectTransform.sizeDelta = new Vector2(48, 48);   // for a thumb; the dot stays small
            // Full screen matters most on a phone: it takes the far right corner, under the thumb.
            var fullRect = stripRect.Find("fullscreen") as RectTransform;
            var adminRect = stripRect.Find("admin") as RectTransform;
            if (fullRect != null && adminRect != null)
            {
                fullRect.anchoredPosition = new Vector2(-10, fullRect.anchoredPosition.y);
                adminRect.anchoredPosition = new Vector2(-280, adminRect.anchoredPosition.y);
                // Clear of Admin there: Mus, Snd and Menu step left.
                foreach (var name in new[] { "Mus", "Snd", "menu", "tech" })
                {
                    var r = stripRect.Find(name) as RectTransform;
                    if (r != null) r.anchoredPosition += new Vector2(-56, 0);
                }
                foreach (var name in new[] { "gem", "fire" })
                {
                    var r = stripRect.Find(name) as RectTransform;
                    if (r != null) r.anchoredPosition += new Vector2(-64, 0);
                }
                for (int i = 0; i < 4; i++)
                {
                    var sp = stripRect.Find("speed " + i) as RectTransform;
                    if (sp != null) sp.anchoredPosition = new Vector2(-116 - (3 - i) * 40, sp.anchoredPosition.y);
                }
            }
            stripRect.sizeDelta = new Vector2(stripRect.sizeDelta.x, tall);
            nightBox.anchoredPosition = new Vector2(0, -tall - RateLineH);
            twoRows = true;
            return tall;
        }

        // The small line under the income line: what tonight brings. Empty hides it.
        const float RateLineH = 16f;
        readonly Text nightLine;
        public Text NightLabel => nightLine;   // shots: its lines and its box on the screen

        // Which build this is (13 Nov): small, just under the strip's right end, always shown, so F12 shots carry it.
        Text versionStamp;
        public string VersionStamp => versionStamp != null ? versionStamp.text : "";
        public void ShowVersion(string words, Transform canvas)
        {
            if (versionStamp == null)
            {
                versionStamp = UiKit.Label("version stamp", canvas, "", 11, UiKit.TextDim, TextAnchor.UpperRight);
                versionStamp.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -H - 2), new Vector2(220, 16));
                versionStamp.raycastTarget = false;
                versionStamp.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            }
            if (versionStamp.text != words) versionStamp.text = words;
        }
        // The build line steps down under the level goal while that shows (16 Nov).
        public void VersionDown(float dy)
        {
            if (versionStamp == null) return;
            float y = -H - 2 - dy;
            if (Mathf.Abs(versionStamp.rectTransform.anchoredPosition.y - y) > 0.5f) versionStamp.rectTransform.anchoredPosition = new Vector2(-10, y);
        }
        const int NightKinds = 6;
        readonly List<(RectTransform root, RectTransform turn, Image[] strokes, Text isNew)> sideArrows = new List<(RectTransform, RectTransform, Image[], Text)>();
        (RectTransform, RectTransform, Image[], Text) MakeSideArrow()
        {
            var root = UiKit.Rect("side", nightBox);
            root.anchorMin = root.anchorMax = new Vector2(0, 0.5f); root.sizeDelta = new Vector2(22, 22);
            var turn = UiKit.Rect("turn", root); turn.sizeDelta = Vector2.zero;
            var strokes = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var bar = UiKit.Image("stroke", turn, UiKit.Text);
                bar.raycastTarget = false;
                if (i == 0) bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 3));
                else { bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(8, 0), new Vector2(8, 3)); bar.rectTransform.localRotation = Quaternion.Euler(0, 0, i == 1 ? 40 : -40); }
                strokes[i] = bar;
            }
            var tag = UiKit.Label("new", root, "new", 11, UiKit.Gold, TextAnchor.MiddleLeft, true);
            tag.raycastTarget = false;
            tag.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(30, 18));
            return (root, turn, strokes, tag);
        }
        RectTransform nightBox;
        string nightTip;
        readonly List<(Image icon, Text count)> nightIcons = new List<(Image, Text)>();

        // kinds: the coming night's kinds and counts (pictures); null or empty shows the words themselves. sides: where each
        // rift sends from, by compass from the base (north up, as the minimap), a new side in gold with "new" (17 Nov).
        public void ShowNight(string words, List<(string kind, int count)> kinds = null, List<(float degrees, bool isNew)> sides = null)
        {
            bool on = words.Length > 0;
            if (nightBox.gameObject.activeSelf != on) nightBox.gameObject.SetActive(on);
            if (!on) return;
            bool pics = kinds != null && kinds.Count > 0;
            nightTip = pics ? words : null;
            string shown = pics ? "Tonight" : words;
            if (nightLine.text != shown) nightLine.text = shown;
            nightLine.alignment = pics ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            float x = 8f + (pics ? nightLine.preferredWidth + 10f : 0f);
            for (int i = 0; i < nightIcons.Count; i++)
            {
                bool k = pics && i < kinds.Count;
                nightIcons[i].icon.enabled = k; nightIcons[i].count.enabled = k;
                if (!k) continue;
                UiIcons.Apply(nightIcons[i].icon, UiIcons.Group.Enemies, kinds[i].kind, catalog.EnemyColor(kinds[i].kind));
                nightIcons[i].icon.rectTransform.anchoredPosition = new Vector2(x, 0);
                nightIcons[i].count.text = kinds[i].count.ToString();
                nightIcons[i].count.rectTransform.anchoredPosition = new Vector2(x + 24f, 0);
                x += 24f + Mathf.Max(18f, nightIcons[i].count.preferredWidth) + 12f;
            }
            for (int i = 0; i < sideArrows.Count || (sides != null && i < sides.Count); i++)
            {
                bool shows = pics && sides != null && i < sides.Count;
                if (i >= sideArrows.Count) sideArrows.Add(MakeSideArrow());
                var a = sideArrows[i];
                if (a.root.gameObject.activeSelf != shows) a.root.gameObject.SetActive(shows);
                if (!shows) continue;
                if (i == 0) x += 4f;
                a.root.anchoredPosition = new Vector2(x + 11f, 0);
                a.turn.localRotation = Quaternion.Euler(0, 0, sides[i].degrees);
                var col = sides[i].isNew ? UiKit.Gold : UiKit.Text;
                foreach (var st in a.strokes) st.color = col;
                a.isNew.enabled = sides[i].isNew;
                x += sides[i].isNew ? 52f : 26f;
            }
            if (pics) nightBox.sizeDelta = new Vector2(x, 28f);
            else
            {
                float w = Mathf.Min(760f, nightLine.preferredWidth + 20f);
                int lines = Mathf.Max(1, Mathf.CeilToInt((nightLine.preferredWidth + 4f) / 744f));
                nightBox.sizeDelta = new Vector2(w, 8f + lines * 18f);
            }
        }

        public System.Action OnMusic, OnSounds, OnMenu, OnTech, OnBook;
        // The Tech button's badge: the embers not spent yet, hidden at zero.
        RectTransform emberBadge;
        Text emberCount;
        public void ShowEmbers(int embers)
        {
            bool on = embers > 0;
            if (emberBadge.gameObject.activeSelf != on) emberBadge.gameObject.SetActive(on);
            var words = embers.ToString();
            if (on && emberCount.text != words) emberCount.text = words;
        }
        readonly GameObject musicBar, soundsBar;
        public void ShowSound(bool music, bool sounds) { musicBar.SetActive(!music); soundsBar.SetActive(!sounds); }

        static GameObject Toggle(Transform t, string label, float x, System.Action onClick)
        {
            var b = UiKit.Button(label, t, label, 12, onClick);
            b.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(38, 30));
            // 16 Nov: a speaker or a note, the red bar across when off; the words are the tip.
            UiKit.Picture(b, UiIcons.Group.Controls, label == "Mus" ? "music" : "sound", 5f);
            UiKit.AddTip(b.gameObject, () => label == "Mus" ? "Music on or off" : "Sounds on or off");
            var cross = UiKit.Image("off", b.transform, UiKit.Bad);
            cross.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 3));
            cross.rectTransform.localRotation = Quaternion.Euler(0, 0, 30);
            cross.raycastTarget = false;
            return cross.gameObject;
        }

        public TopStrip(Transform canvas, UiCatalog catalog, System.Action<int> onSpeed, System.Action onAdmin)
        {
            this.catalog = catalog;
            var strip = UiLook.Card("TopStrip", canvas, true);   // the card look, slim (19 Nov)
            strip.raycastTarget = true;
            stripRoot = strip.transform;
            stripRect = strip.rectTransform;
            strip.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 2), new Vector2(-12, H));
            // On a dark plate (17 Nov: plain text over the world); by day the coming night's kinds as pictures with counts, the
            // words in the tooltip.
            var nightPlate = UiLook.Card("tonight", canvas, true);
            nightBox = nightPlate.rectTransform;
            nightBox.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -H - RateLineH), new Vector2(760, 26));
            nightLine = UiKit.Label("words", nightBox, "", 14, UiKit.Text, TextAnchor.MiddleCenter, true);
            nightLine.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16, -4));
            nightLine.horizontalOverflow = HorizontalWrapMode.Wrap; nightLine.verticalOverflow = VerticalWrapMode.Overflow;
            nightLine.raycastTarget = false;
            for (int i = 0; i < NightKinds; i++)
            {
                var ic = UiKit.Image("kind", nightBox, Color.white);
                ic.raycastTarget = false;
                ic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(22, 22));
                var cn = UiKit.Label("count", nightBox, "", 13, UiKit.Text, TextAnchor.MiddleLeft, true);
                cn.raycastTarget = false;
                cn.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(34, 22));
                nightIcons.Add((ic, cn));
            }
            UiKit.AddTip(nightPlate.gameObject, () => nightTip);
            nightBox.gameObject.SetActive(false);
            var t = strip.transform;

            // Clock, left.
            day = UiKit.Label("day", t, "Day 1", 20, UiKit.Gold, TextAnchor.MiddleLeft, true);
            day.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(DayWidth, 30));   // "Night 12 of 12": the count from content (8 Nov)
            // A long name shrinks, one line, until it fits its place, which ends 6 short of the phase word (19 Nov, Yassine's shot
            // "The first nightNight": Unity's own best fit let it run up to the word).
            day.horizontalOverflow = HorizontalWrapMode.Overflow; day.verticalOverflow = VerticalWrapMode.Overflow;
            phase = UiKit.Label("phase", t, "Day", 18, UiKit.Text, TextAnchor.MiddleLeft, true);
            phase.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(128, 4), new Vector2(70, 24));
            timeLeft = UiKit.Label("time", t, "2:00", 18, UiKit.Text, TextAnchor.MiddleRight, true);
            timeLeft.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(186, 4), new Vector2(54, 24));
            phaseBarBack = UiKit.Image("phase bar back", t, new Color(0, 0, 0, 0.6f));
            phaseBarBack.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(128, -13), new Vector2(112, 5));
            phaseBar = UiKit.Image("phase bar", phaseBarBack.transform, UiKit.Gold);
            phaseBar.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(112, 0));
            seasonIcon = UiKit.Image("season icon", t, Color.yellow, UiKit.Circle);
            seasonIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(254, 0), new Vector2(24, 24));
            seasonText = UiKit.Label("season", t, "Summer", 16, UiKit.Text, TextAnchor.MiddleLeft);
            seasonText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(284, 0), new Vector2(80, 24));

            // The map's name has no room on the strip beside a long pile (9 Nov): it shows in a small
            // box under the season chip while the pointer is over the chip.
            var chip = UiKit.Image("season chip", t, new Color(0, 0, 0, 0));
            chip.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(252, 0), new Vector2(112, 30));
            chip.raycastTarget = true;
            mapTip = UiKit.Image("map tip", t, new Color(0.08f, 0.07f, 0.05f, 0.92f));
            mapTip.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(252, -20), new Vector2(220, 24));
            mapTip.raycastTarget = false;
            mapText = UiKit.Label("map", mapTip.transform, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
            mapText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4, 0), new Vector2(-12, 0));
            mapText.raycastTarget = false;
            mapTip.gameObject.SetActive(false);
            UiKit.OnHover(chip.gameObject, () => mapTipWanted = true, () => mapTipWanted = false);

            // Pile, centre. Built once from the catalog order, items with 0 are hidden.
            pileRow = UiKit.Rect("pile", t);
            // Starts just right of the season (the map name moved off the strip, 9 Nov) and grows right,
            // so a long pile uses the free left half instead of running into the level and the buttons.
            pileRow.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(372, 0), new Vector2(10, H - 8));
            var layout = pileRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10; layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandWidth = false; layout.childControlWidth = true; layout.childControlHeight = true;
            var fit = pileRow.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var item in catalog.pileOrder) AddPileCell(item);
            // "endless" before the pile while the admin's endless pile is on (9 Nov), so a recording is
            // never taken for a real game. First in the row, so new item cells never push past it.
            endlessTag = UiKit.Image("endless tag", pileRow, new Color(0.55f, 0.15f, 0.6f, 0.95f));
            endlessTag.raycastTarget = false;
            endlessTag.gameObject.AddComponent<LayoutElement>().preferredWidth = 64;
            var endlessWords = UiKit.Label("words", endlessTag.transform, "endless", 13, Color.white, TextAnchor.MiddleCenter, true);
            endlessWords.rectTransform.Fill();
            endlessTag.transform.SetAsFirstSibling();
            endlessTag.gameObject.SetActive(false);
            // In the row itself, so it always sits right after the last item, however many show.
            redBadge = UiKit.Rect("red badge", pileRow);
            redBadge.gameObject.AddComponent<LayoutElement>().preferredWidth = 28;
            var dot = UiKit.Image("dot", redBadge, UiKit.Bad, UiKit.Circle);
            dot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 28));
            redCount = UiKit.Label("count", dot.transform, "", 16, Color.white, TextAnchor.MiddleCenter, true);
            redCount.rectTransform.Fill();
            redHit = UiKit.Image("hit", redBadge, new Color(0, 0, 0, 0));
            redHit.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36, 36));
            redHit.raycastTarget = true;
            var redPress = redHit.gameObject.AddComponent<Button>();
            redPress.targetGraphic = dot;
            redPress.onClick.AddListener(() => { UiKit.OnAnyClick?.Invoke(); OnRedBadge?.Invoke(); });
            UiKit.OnHover(redHit.gameObject, () => RedHovered = true, () => RedHovered = false);
            redBadge.gameObject.SetActive(false);
            rateBack = UiKit.Image("income back", t, new Color(0.12f, 0.1f, 0.08f, 0.85f));
            rateBack.raycastTarget = false;
            rateBack.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(10, RateLineH));
            rateBack.enabled = false;
            rateLine = UiKit.Label("income", t, "", 12, UiKit.Text, TextAnchor.MiddleCenter, true);
            rateLine.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(700, RateLineH));
            rateLine.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

            // Speed buttons, far right.
            // Keys: Space pauses, F1 F2 F3 pick the speed (the numbers belong to the unit groups, 10 Nov).
            string[] names = { "||", "1x", "2x", "3x" }, pictures = { "pause", "speed1", "speed2", "speed3" };
            string[] tips = { "Pause (Space)", "Normal speed (F1)", "Fast (F2)", "Fastest (F3)" };
            for (int i = 0; i < 4; i++)
            {
                int speed = i;
                var b = UiKit.Button("speed " + i, t, names[i], 15, () => onSpeed(speed));
                b.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-84 - (3 - i) * 40, 0), new Vector2(36, 30));
                speedFrames[i] = b.GetComponent<Image>();
                UiKit.Picture(b, UiIcons.Group.Controls, pictures[i], 5f);   // 16 Nov: pictures, not text; the words are the tip
                string tip = tips[i];
                UiKit.OnHover(b.gameObject, () => SpeedTip = tip, () => { if (SpeedTip == tip) SpeedTip = null; });
            }

            // Admin, far right: opens the admin panel (same as the backquote key).
            var admin = UiKit.Button("admin", t, "Admin", 13, () => onAdmin());
            admin.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(64, 30));
            admin.gameObject.SetActive(AdminPanel.Offered);

            // Music and Sounds, left of Full screen: a red bar across means off.
            musicBar = Toggle(t, "Mus", -300, () => OnMusic?.Invoke());
            soundsBar = Toggle(t, "Snd", -342, () => OnSounds?.Invoke());
            var menu = UiKit.Button("menu", t, "Menu", 13, () => OnMenu?.Invoke(), click: false);   // the pause it opens plays the sound
            menu.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-384, 0), new Vector2(44, 30));
            // Tech, left of Menu: the ember tree. An orange badge counts the embers not spent yet.
            var tech = UiKit.Button("tech", t, "Tech", 13, () => OnTech?.Invoke());
            tech.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-432, 0), new Vector2(44, 30));
            tech.gameObject.SetActive(false);   // 1 Dec (his ask): hidden, kept in the code; Book takes its place
            // Book, left of Menu (18 Nov): every monster, building and recipe.
            var book = UiKit.Button("book", t, "Book", 13, () => OnBook?.Invoke());
            book.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-432, 0), new Vector2(44, 30));
            emberBadge = UiKit.Image("embers", tech.transform, UiKit.Flame, UiKit.Circle).rectTransform;
            emberBadge.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-2, -2), new Vector2(18, 18));
            emberBadge.GetComponent<Image>().raycastTarget = false;
            emberCount = UiKit.Label("count", emberBadge, "0", 12, Color.black, TextAnchor.MiddleCenter, true);
            emberCount.rectTransform.Fill();
            emberBadge.gameObject.SetActive(false);

            // Full screen, left of the speed buttons. On the web this asks the browser for the whole
            // screen (it only allows that from a click), on the desktop it fills the screen.
            // Edge panning only works when the game has the whole screen.
            // "Full" and not "Full screen" since 8 Nov: the Tech button needed the room.
            var full = UiKit.Button("fullscreen", t, "Full", 13, ToggleFull);   // 50 wide: "Window" fits too
            full.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-248, 0), new Vector2(50, 30));
            fullText = full.GetComponentInChildren<Text>();
            full.GetComponent<RectTransform>().sizeDelta = new Vector2(36, 30);
            UiKit.Picture(full, UiIcons.Group.Controls, "fullscreen", 5f);   // 16 Nov: the four corners; the words are the tip
            UiKit.AddTip(full.gameObject, () => IsFull ? "Back to a window" : "Full screen");

            // The core's level, right of the pile: a small cyan gem, a square stood on its corner.
            flame = UiKit.Image("gem", t, UiKit.Gem);
            flame.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-628, 0), new Vector2(18, 18));   // 18 Nov: left of the Book button
            flame.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            var shine = UiKit.Image("shine", flame.transform, new Color(0.8f, 0.98f, 1f));
            shine.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));
            fireText = UiKit.Label("fire", t, "Level 1", 17, UiKit.Text, TextAnchor.MiddleLeft, true);
            fireText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(-598, 0), new Vector2(70, 24));
            // How long he has played this game (18 Nov): real time, stopped while paused, kept in the save (world counts it).
            playTime = UiKit.Label("play time", t, "", 13, UiKit.TextDim, TextAnchor.MiddleRight, true);
            playTime.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-656, 0), new Vector2(64, 24));
            UiKit.AddTip(playTime.gameObject, () => "Time played in this game (it stops while paused)");
        }
        Text playTime;

        // An accepted order's price (what the pile gives for it): counted as built, not as used (16 Nov).
        public void NoteSpent(Dictionary<string, int> paid)
        {
            if (paid == null) return;
            foreach (var kv in paid) if (rates.TryGetValue(kv.Key, out var r)) r.Spend(kv.Value);
        }

        // A new run: its start pile is not income.
        public void ResetRun()
        {
            foreach (var item in new List<string>(rates.Keys)) rates[item] = new PileRate();
            rateClock = 0f;
            rateLine.text = "";
            if (rateBack != null) rateBack.enabled = false;
        }

        // Game seconds, so a pause stops the count and 3x speed is still per game minute.
        void RatesFrame(UiState s)
        {
            if (s.mapId != rateMap) { rateMap = s.mapId; ResetRun(); }
            rateClock += Time.unscaledDeltaTime * s.clock.speed;
            if (rateClock < 1f) return;
            rateClock = Mathf.Min(rateClock - 1f, 1f);
            // Before the first state the pile reads empty, and the start pile would count as income.
            if (!pile.Exists(p => s.Pile(p.item) > 0)) return;
            var line = new System.Text.StringBuilder();
            foreach (var (item, _, _) in pile)
            {
                var r = rates[item];
                r.Second(s.Pile(item));
                if (r.In == 0 && r.Out == 0 && r.Built == 0) continue;
                line.Append(line.Length == 0 ? "a minute: " : "   ").Append(PileRate.Words(catalog.ItemName(item), r.In, r.Out, r.Built));
            }
            rateLine.text = line.ToString();
            rateBack.enabled = line.Length > 0;
            rateBack.rectTransform.anchoredPosition = rateLine.rectTransform.anchoredPosition;
            rateBack.rectTransform.sizeDelta = new Vector2(rateLine.preferredWidth + 16f, RateLineH);
        }

        // One cell of the pile row: icon and count, its name on hover. Built once per kind; a kind
        // the catalog does not list gets its cell the first time the pile holds it (9 Nov).
        void AddPileCell(string item)
        {
            var cell = UiKit.Rect(item, pileRow);
            var cl = cell.gameObject.AddComponent<HorizontalLayoutGroup>();
            cl.spacing = 5; cl.childAlignment = TextAnchor.MiddleLeft; cl.childForceExpandWidth = false;
            cl.childControlWidth = true; cl.childControlHeight = false;
            var sq = UiKit.Image("icon", cell, catalog.ItemColor(item));
            sq.gameObject.AddComponent<LayoutElement>().preferredWidth = 22;
            sq.rectTransform.sizeDelta = new Vector2(22, 22);
            sq.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            UiIcons.Apply(sq, UiIcons.Group.Items, item, catalog.ItemColor(item));
            var n = UiLook.Label("count", cell, "0", 17, UiKit.Text, TextAnchor.MiddleLeft);
            n.horizontalOverflow = HorizontalWrapMode.Wrap;
            n.gameObject.AddComponent<LayoutElement>().minWidth = 22;
            n.rectTransform.sizeDelta = new Vector2(30, 24);
            var hit = cell.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true;
            string name = catalog.ItemName(item);
            UiKit.OnHover(cell.gameObject, () => HoveredItem = name, () => { if (HoveredItem == name) HoveredItem = null; });
            pile.Add((item, cell.gameObject, n));
            rates[item] = new PileRate();
            redBadge?.SetAsLastSibling();   // the badge stays after the last item
        }

        bool twoRows;

        // The resource row shrinks to the room it has, so a big pile never runs under the level and the
        // buttons (11 Nov), but never below 85 percent (12 Nov): past that it takes its own line under the
        // strip, on a dark band, and the income and tonight lines step down. Phone: its own centred line already.
        bool pileBelow;
        Image pileBand;
        const float BelowH = 42f;   // the band's height plus a gap, so the income line does not touch it (12 Nov)
        void FitPile()
        {
            float stripW = stripRect.rect.width;
            if (twoRows)
            {
                float s1 = PileList.Fit(pileRow.rect.width, stripW - 16f);
                if (Mathf.Abs(pileRow.localScale.x - s1) > 0.001f) pileRow.localScale = new Vector3(s1, s1, 1f);
                return;
            }
            var (below, s) = PileList.Place(pileRow.rect.width, stripW - 728f - 372f, stripW - 16f);   // the play time and the gem span 720 to 628 from the right (18 Nov)
            if (Mathf.Abs(pileRow.localScale.x - s) > 0.001f) pileRow.localScale = new Vector3(s, s, 1f);
            if (below == pileBelow) return;
            pileBelow = below;
            if (pileBand == null)
            {
                pileBand = pileRow.gameObject.AddComponent<Image>();
                pileBand.raycastTarget = false;
            }
            pileBand.color = below ? new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 0.92f) : new Color(0, 0, 0, 0);
            if (below)
            {
                pileRow.anchorMin = pileRow.anchorMax = new Vector2(0.5f, 0f);
                pileRow.pivot = new Vector2(0.5f, 1f);
                pileRow.anchoredPosition = new Vector2(0, -2f);
            }
            else
            {
                pileRow.anchorMin = pileRow.anchorMax = pileRow.pivot = new Vector2(0, 0.5f);
                pileRow.anchoredPosition = new Vector2(372, 0);
            }
            float drop = below ? BelowH : 0f;
            rateLine.rectTransform.anchoredPosition = new Vector2(0, -2f - drop);
            nightBox.anchoredPosition = new Vector2(0, -H - RateLineH - drop);
        }

        // For the shots: the row sits on its own line under the strip.
        public bool PileBelow => pileBelow;

        // A guided game: the guided start's games, no clock and no night count.
        public static bool GuidedGame(UiState s) => s.tutorial != null && s.tutorial.active && (s.tutorial.games > 0 || s.tutorial.Guided);

        // How far down from the top of the screen, in screen pixels, the strip and its lines reach: the
        // strip, the resource row when it has its own line, the income line and the tonight line.
        // World signs stay out of it (12 Nov: a "Core level 2" tag showed through the resource band).
        static readonly Vector3[] corners = new Vector3[4];
        public float CoverPx
        {
            get
            {
                float lowest = Screen.height;
                void Low(RectTransform r) { if (r == null || !r.gameObject.activeInHierarchy) return; r.GetWorldCorners(corners); lowest = Mathf.Min(lowest, corners[0].y); }
                Low(stripRect);
                if (pileBelow || twoRows) Low(pileRow);
                if (!string.IsNullOrEmpty(rateLine.text)) Low(rateLine.rectTransform);
                Low(nightBox);
                return Screen.height - lowest;
            }
        }

        const float DayWidth = 108f;   // from x 14, so it ends at 122 and the phase word starts at 128
        const int DayMax = 20, DayMin = 11;
        string dayFitFor;

        // The day label one size smaller at a time until its words fit DayWidth on one line; only when the words change.
        void FitDay()
        {
            if (day.text == dayFitFor) return;
            dayFitFor = day.text;
            day.fontSize = DayMax;
            while (day.fontSize > DayMin && day.preferredWidth > DayWidth) day.fontSize--;
        }

        // Shots: whether these words fit the day label without reaching the phase word.
        public bool DayFits(string words)
        {
            string was = day.text;
            day.text = words; FitDay();
            bool fits = day.preferredWidth <= DayWidth;
            day.text = was; FitDay();
            return fits;
        }

        // A moon night (19 Nov, design): the season's disc becomes a small moon tile on the card look, white for a full moon, red for
        // a blood moon, with content's words under the pointer (words.json "moons": "full", "blood"). Nothing else shows for it.
        public int Moon;
        UiLook.Tile moonTile;
        public bool MoonShown => moonTile != null && moonTile.rect.gameObject.activeSelf;   // shots
        public static string MoonWords(int moon)
        {
            string key = moon == 3 ? "blood" : "full";
            string w = ContentData.Word("moons", key);
            return !string.IsNullOrEmpty(w) ? w : moon == 3 ? "Blood moon: the monsters are at their strongest tonight" : "Full moon: monsters are enraged tonight";
        }
        void MoonFrame()
        {
            bool on = Moon == 2 || Moon == 3;
            if (moonTile == null)
            {
                if (!on) return;
                moonTile = UiLook.MakeTile(stripRoot, 28f);
                moonTile.rect.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(266, 0), new Vector2(28, 28));
                moonTile.fill.raycastTarget = true;
                UiKit.AddTip(moonTile.rect.gameObject, () => MoonWords(Moon));
            }
            if (moonTile.rect.gameObject.activeSelf != on) moonTile.rect.gameObject.SetActive(on);
            if (seasonIcon.gameObject.activeSelf == on) seasonIcon.gameObject.SetActive(!on);
            if (!on) return;
            UiIcons.Apply(moonTile.pic, UiIcons.Group.Controls, "moon", Color.white);
            moonTile.pic.color = Moon == 3 ? new Color(0.95f, 0.2f, 0.12f, 1f) : Color.white;
        }

        public bool ClockShown => timeLeft.text.Length > 0 && phaseBarBack.gameObject.activeSelf;   // shots

        bool fonted;

        public void Refresh(UiState s, float phaseLength)
        {
            // The card's faces on everything the strip built (19 Nov); a pile cell made later gets the body face where it is made.
            if (!fonted) { fonted = true; UiLook.Fonts(stripRoot); UiLook.Fonts(nightBox); }
            FitPile();
            playTime.text = s.playSeconds >= 0f ? NightResultPlan.PlayTime(s.playSeconds) : "";
            var c = s.clock;
            day.text = "Day " + c.day;
            phase.text = c.phase.ToString();
            phase.color = c.phase == UiPhase.Night ? new Color(0.6f, 0.7f, 1f) : c.phase == UiPhase.Dusk ? UiKit.Flame : UiKit.Text;
            // A night has no countdown to dawn any more (16 Nov: it ends when its wave is cleared); the line under the strip says what is left.
            timeLeft.text = s.nightHeld ? "held" : c.phase == UiPhase.Night && s.nightEnemiesLeft >= 0 ? "" : UiKit.Clock(c.secondsLeftInPhase);   // the necromancer holds the night: time is up, no dawn yet (sim NightHeld, 10 Nov)
            float left = phaseLength > 0 ? Mathf.Clamp01(c.secondsLeftInPhase / phaseLength) : 0f;
            phaseBar.rectTransform.sizeDelta = new Vector2(112 * left, 0);
            phaseBar.color = phase.color;
            // The season by its content name (8 Nov: any number of seasons).
            string sn = c.seasonName;
            var tint = SeasonWords.Tint(sn);
            seasonIcon.color = new Color(tint.r, tint.g, tint.b);
            MoonFrame();
            seasonText.text = SeasonWords.Name(sn);
            string nights = SeasonWords.StripLabel(c.phase == UiPhase.Night, c.day, c.nightCount);
            day.text = nights.Contains(" of ") ? nights.Replace(" of ", "<size=14> of ") + "</size>" : nights;   // the total smaller, so it fits
            FitDay();
            // A guided game has no timer and no twelve nights (12 Nov, Yassine's shot "Night 1 of 12, Day 3:00"):
            // the phase word stays (Day, Dusk, Night), the clock, its bar and the night count go.
            if (GuidedGame(s)) { day.text = ""; timeLeft.text = ""; phaseBar.rectTransform.sizeDelta = new Vector2(0, 0); }
            // No day timer on the very first day (19 Nov, Yassine via design): sim holds the day while its steps run.
            bool held = c.dayHeld || s.dayOnly || (QuestLog.FirstDay(s.tutorial) && c.day <= 1 && c.phase == UiPhase.Day);   // the Range: no day clock
            if (held) timeLeft.text = "";
            if (phaseBarBack.gameObject.activeSelf == held) phaseBarBack.gameObject.SetActive(!held);
            // The Range (19 Nov, design): the strip slims to the map's name and the speed buttons.
            bool range = s.rangeMap;
            foreach (var g in new Component[] { phase, timeLeft, phaseBarBack, seasonIcon, seasonText, pileRow, fireText, rateLine })
                if (g != null && g.gameObject.activeSelf == range) g.gameObject.SetActive(!range);
            if (range) { day.text = string.IsNullOrEmpty(s.mapName) ? "The Range" : s.mapName; FitDay(); if (nightBox.gameObject.activeSelf) nightBox.gameObject.SetActive(false); }
            mapText.text = string.IsNullOrEmpty(s.mapName) ? "" : s.mapName;
            bool tipOn = (mapTipWanted || MapTipForced) && mapText.text.Length > 0;
            if (tipOn) mapTip.rectTransform.sizeDelta = new Vector2(Mathf.Max(80f, mapText.preferredWidth + 16f), 24f);
            if (mapTip.gameObject.activeSelf != tipOn) { mapTip.gameObject.SetActive(tipOn); if (tipOn) mapTip.transform.SetAsLastSibling(); }

            if (endlessTag.gameObject.activeSelf != s.endlessPile) endlessTag.gameObject.SetActive(s.endlessPile);
            foreach (var extra in PileList.Unlisted(catalog.pileOrder, s.pile))
                if (!pile.Exists(x => x.item == extra)) AddPileCell(extra);
            // Pickers never move (11 Nov): the row holds what is unlocked this game, grouped at the start,
            // anything unlocked later at the end; a 0 shows grey and keeps its place.
            if (Known != null && PileList.Grow(stripRow, catalog.pileOrder, Known, catalog.itemGroups))
            {
                foreach (var k in stripRow) if (!pile.Exists(x => x.item == k)) AddPileCell(k);
                for (int i = 0; i < stripRow.Count; i++) { var cell = pile.Find(x => x.item == stripRow[i]).go; if (cell != null) cell.transform.SetSiblingIndex(i); }
                redBadge?.SetAsLastSibling();
            }
            foreach (var (item, go, count) in pile)
            {
                int n = s.Pile(item);
                bool on = (Known != null ? stripRow.Contains(item) : n > 0) && PileList.OnStrip(item, catalog.itemGroups);   // FTT-511: materials only
                if (go.activeSelf != on) go.SetActive(on);
                count.text = gains.TryGetValue(item, out var gn) && gn.total > 0 && Time.unscaledTime - gn.last < 2f ? n + " <color=#7fe07a>+" + gn.total + "</color>" : n.ToString();
                count.color = n > 0 ? UiKit.Text : UiKit.TextDim;
            }

            RatesFrame(s);

            // 17 Nov: drawn over the count it read "+5 w54d"; the gain now sits inside the count ("54 +5", above).
            foreach (var kv in gains) kv.Value.text.enabled = false;

            var hf = s.hearthfire;
            fireText.text = hf.lit ? "Level " + hf.level : "Main base destroyed";
            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);
            flame.rectTransform.localScale = hf.lit ? new Vector3(pulse, pulse, 1) : Vector3.one * 0.6f;
            flame.color = hf.lit ? UiKit.Gem : new Color(0.3f, 0.3f, 0.3f);

            fullText.text = IsFull ? "Window" : "Full";

            for (int i = 0; i < 4; i++)
            {
                bool on = c.speed == i;
                speedFrames[i].color = on ? Color.white : UiKit.Gold;
                speedFrames[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.PanelLight;
            }
        }
    }
}
