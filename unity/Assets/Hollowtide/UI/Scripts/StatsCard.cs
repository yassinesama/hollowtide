using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The building card (DESIGN.md "the building card", 8 Nov): a click on a building opens it beside
    // the building. Pictures, not words: item icons, one number a line, colour that means something
    // (green made, amber needed, the health bar green, amber or red), the words in hover tips only.
    // The same shape for every kind: icon and name, health, eats, makes, the tower block, the target
    // picture buttons. Rates come from the game (IUiGame.TryBuildingStats); until it answers the
    // numbers read "...".
    public class StatsCard
    {
        const float W = 250f, Pad = 10f, RowH = 24f;
        static readonly Color Made = new Color(0.5f, 0.9f, 0.4f), Needed = new Color(1f, 0.7f, 0.3f), Dim = new Color(0.66f, 0.6f, 0.5f);
        static readonly Color BarBack = new Color(0f, 0f, 0f, 0.55f);

        readonly UiCatalog catalog;
        readonly RectTransform root, bodies;   // bodies: the holder of one built body per layout
        RectTransform body;                     // the body shown now
        readonly Image icon;
        readonly Text title;
        readonly UiBuildingStats stats = new UiBuildingStats();
        string builtKey;
        int shownId;

        // Live pieces, filled again every frame.
        Image healthFill; Text healthText;
        Dictionary<string, Text> eatNumbers = new Dictionary<string, Text>(), makeNumbers = new Dictionary<string, Text>();
        Dictionary<string, Image> eatFills = new Dictionary<string, Image>();
        Dictionary<string, Image> ammoFills = new Dictionary<string, Image>();
        Dictionary<string, Text> ammoNumbers = new Dictionary<string, Text>();
        Text rangeText, shotsText, heroText;
        // The cooking row: a ring filling round the picture of what is being made; idle, the items
        // it still waits for with how many short.
        RectTransform cookRow;
        Image cookRing, cookIcon;
        List<Image> waitIcons = new List<Image>();
        List<Text> waitNumbers = new List<Text>();
        Text cookNeeds;     // idle: "needs 5 stone" beside the greyed picture of what it makes next (9 Nov)
        BarRow cardRow;
        Dictionary<string, Text> eatCounts = new Dictionary<string, Text>();
        Image[] ruleFrames = new Image[7];
        Button[] ruleButtons = new Button[7];   // FocusPlan.TowerRow order: target rules and focus words in one row (11 Nov)
        // Sends SetFocus for the shown tower (null clears).
        public System.Action<int, string> OnFocus;
        string shownFocus;

        public bool Open => root.gameObject.activeSelf || (card != null && card.Open);
        // The one card (18 Nov): makers and towers show on it; the other kinds move over one by one.
        ThingCard card;
        public ThingCard Card => card;
        public bool ThingOpen => card != null && card.Open;
        const int Badges = 6;
        readonly Image[] badges = new Image[Badges];
        readonly string[] badgeTips = new string[Badges];
        readonly Dictionary<string, string> boostNotes = new Dictionary<string, string>();   // number name to "without boosts" words
        public string HoverTip { get; private set; }
        // Sends SetTargetRule for the shown building.
        public System.Action<int, UiTargetRule> OnRule;
        // Pause or Resume on a producing building's card (11 Nov): id and the paused state to set.
        public System.Action<int, bool> OnPause;
        Button pauseButton; Text pauseText; Image pausePic;
        bool shownPaused;
        // Flyers first and Nearest light up once the game answers TryBuildingStats (the same sim
        // commit brings both); until then they show grey.
        public bool NewRulesLive;

        public StatsCard(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            var panel = UiKit.Framed("StatsCard", parent, UiKit.Panel);
            panel.raycastTarget = true;
            root = panel.rectTransform;
            card = new ThingCard(parent, catalog);
            card.OnPause = (id, p) => OnPause?.Invoke(id, p);
            card.OnRule = (id, r) => OnRule?.Invoke(id, r);
            card.OnFocus = (id, w) => OnFocus?.Invoke(id, w);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
            root.sizeDelta = new Vector2(W, 100);
            icon = UiKit.Image("icon", root, Color.white);
            icon.preserveAspect = true;
            icon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad, -Pad), new Vector2(36, 36));
            title = UiKit.Label("name", root, "", 17, UiKit.Gold, TextAnchor.MiddleLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(Pad + 44, -Pad), new Vector2(-Pad * 2 - 44 - 66, 22));
            // A small badge per tech boosting it (11 Nov), under the name; hovering says which and what.
            for (int i = 0; i < Badges; i++)
            {
                var img = UiKit.Image("boost " + i, root, Color.white);
                img.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 44 + i * 20, -Pad - 22), new Vector2(16, 16));
                img.preserveAspect = true;
                int k = i;
                TipLive(img.gameObject, () => badgeTips[k]);
                img.gameObject.SetActive(false);
                badges[i] = img;
            }
            // Top right of the card, beside the name: shown only for a building that makes something.
            pauseButton = UiKit.Button("pause building", root, "Pause", 13, () => OnPause?.Invoke(shownId, !shownPaused));
            pauseButton.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-Pad, -Pad - 6), new Vector2(32, 28));
            pauseText = pauseButton.GetComponentInChildren<Text>();
            CardKeys.Bind(pauseButton, CardKeyPlan.Pause);
            // 16 Nov: the pause picture, lit while the building is paused; the words are the tip.
            pausePic = UiKit.Picture(pauseButton, UiIcons.Group.Controls, "pause", 4f);
            UiKit.AddTip(pauseButton.gameObject, () => shownPaused ? "Paused: click to run it again" : "Pause this building");
            pauseButton.gameObject.SetActive(false);
            bodies = UiKit.Rect("bodies", root);
            bodies.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -Pad - 42), new Vector2(0, 10));
            root.gameObject.SetActive(false);
        }

        public void Hide() { card?.Hide(); root.gameObject.SetActive(false); shownId = 0; HoverTip = null; liveTip = null; }

        // A hover tip on any piece: its words show at the cursor while the mouse is on it.
        void Tip(GameObject go, string words)
        {
            var g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            var trig = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => HoverTip = words);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (HoverTip == words) HoverTip = null; });
            trig.triggers.Add(enter); trig.triggers.Add(exit);
        }

        // A hover tip whose words change while it shows (the seconds left).
        System.Func<string> liveTip;
        void TipLive(GameObject go, System.Func<string> words)
        {
            var g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            var trig = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => liveTip = words);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (liveTip == words) liveTip = null; HoverTip = null; });
            trig.triggers.Add(enter); trig.triggers.Add(exit);
        }

        float y;   // where the next row goes, down from the top of the body

        Image Bar(Transform parent, float x, float yy, float w, float h, Color c, out Image fill)
        {
            var back = UiKit.Image("bar", parent, BarBack);
            back.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, yy), new Vector2(w, h));
            fill = UiKit.Image("fill", back.transform, c);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(1, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            fill.raycastTarget = false;
            return back;
        }

        static void SetFill(Image fill, float f)
        {
            var r = fill.rectTransform;
            r.anchorMax = new Vector2(Mathf.Clamp01(f), 1);
            r.offsetMax = Vector2.zero;
        }

        Text Number(Transform parent, float yy, Color c)
        {
            var t = UiKit.Label("number", parent, "", 14, c, TextAnchor.MiddleRight, true);
            t.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-Pad, yy), new Vector2(80, RowH));
            return t;
        }

        Image ItemIcon(Transform parent, string item, float x, float yy)
        {
            var img = UiKit.Image("item " + item, parent, Color.white);
            img.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, yy - 2), new Vector2(20, 20));
            UiIcons.Apply(img, UiIcons.Group.Items, item, catalog.ItemColor(item));
            return img;
        }

        void Line()
        {
            var l = UiKit.Image("line", body, new Color(0.8f, 0.63f, 0.28f, 0.35f));
            l.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(Pad, y - 3), new Vector2(-Pad * 2, 1));
            l.raycastTarget = false;
            y -= 7;
        }

        // Lays out the rows once per building (and when its item lists change).
        void Build(UiBuilding b, BarRow row, List<string> eats, List<string> makes, bool tower)
        {
            eatNumbers.Clear(); makeNumbers.Clear(); eatFills.Clear(); ammoFills.Clear(); ammoNumbers.Clear(); eatCounts.Clear();
            cookRow = null; cookRing = cookIcon = null; cookNeeds = null; waitIcons.Clear(); waitNumbers.Clear();
            cardRow = row;
            makeRects.Clear(); stockInTexts.Clear(); stallText = null; inputBatch.Clear(); needLines = null; ammoCounts.Clear();
            rangeText = shotsText = heroText = null;
            for (int i = 0; i < ruleButtons.Length; i++) { ruleFrames[i] = null; ruleButtons[i] = null; }
            y = 0;

            // Health: the bar, its number at the right.
            var hb = Bar(body, Pad, y - 7, W - Pad * 2 - 90, 10, Made, out healthFill);
            Tip(hb.gameObject, "Health");
            healthText = Number(body, y, UiKit.Text);
            y -= RowH;

            if (eats.Count > 0)
            {
                Line();
                foreach (var item in eats)
                {
                    var ic = ItemIcon(body, item, Pad, y);
                    Tip(ic.gameObject, "Eats " + catalog.ItemName(item) + ". The bar is how full it is, the number how much it needs a minute at full speed");
                    var bb = Bar(body, Pad + 28, y - 8, 90, 8, Needed, out var f);
                    bb.raycastTarget = false;
                    eatFills[item] = f;
                    // The hopper's count beside its bar: "4/10".
                    var cnt = UiKit.Label("count", body, "", 12, UiKit.Text, TextAnchor.MiddleLeft);
                    cnt.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 124, y), new Vector2(50, RowH));
                    eatCounts[item] = cnt;
                    eatNumbers[item] = Number(body, y, Needed);
                    y -= RowH;
                }
            }
            bool makesUnits = row != null && row.recipes.Exists(r => !string.IsNullOrEmpty(r.unit));
            if (makes.Count > 0 || makesUnits)
            {
                Line();
                BuildMakerBlock(row);
                foreach (var item in makes)
                {
                    var ic = ItemIcon(body, item, Pad, y);
                    Tip(ic.gameObject, "Makes " + catalog.ItemName(item) + ", this many a minute at full speed");
                    makeNumbers[item] = Number(body, y, Made);
                    string mk = item, mtip = "Made a minute";
                    TipLive(makeNumbers[item].gameObject, () => mtip + (boostNotes.TryGetValue("make " + mk, out var note) ? note : ""));
                    y -= RowH;
                }
            }
            if (tower)
            {
                Line();
                rangeText = TowerLine("range", "Range: how far it shoots");
                shotsText = TowerLine("shots", "Shots a minute now, and the most it can fire");
                heroText = TowerLine("hero", "The hero's ring: towers inside it fire faster");   // 18 Nov
                // One line per item it is fed (content's feed rows: wood, stone...), with the damage a
                // shot; the bar shows only when that item is also an ammo line of its own.
                var ammoItems = new List<string>();
                if (row != null) foreach (var k in row.eats) if (!ammoItems.Contains(k)) ammoItems.Add(k);
                if (ammoItems.Count == 0) foreach (var a in b.ammo) if (!ammoItems.Contains(a.item)) ammoItems.Add(a.item);
                foreach (var item in ammoItems)
                {
                    var ic = ItemIcon(body, item, Pad, y);
                    Tip(ic.gameObject, catalog.ItemName(item) + ": shots inside, and the damage of one shot");
                    var bb = Bar(body, Pad + 28, y - 8, 90, 8, UiKit.Gold, out var f);
                    bb.raycastTarget = false;
                    ammoFills[item] = f;
                    // Shots inside "7/10" beside the bar, coloured (11 Nov).
                    var ac = UiKit.Label("shots", body, "", 12, UiKit.Text, TextAnchor.MiddleLeft, true);
                    ac.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 124, y), new Vector2(60, RowH));
                    ammoCounts[item] = ac;
                    ammoNumbers[item] = Number(body, y, UiKit.Bad);
                    y -= RowH;
                }
            }
            if (tower && row != null && row.hasTargetRule)
            {
                Line();
                for (int i = 0; i < FocusPlan.TowerRow.Length; i++)
                {
                    var (ri, word) = FocusPlan.TowerRow[i];
                    Button btn;
                    if (ri >= 0)
                    {
                        var rule = (UiTargetRule)ri;
                        // A rule clears a focus the tower had, so one slot is lit at a time.
                        btn = UiKit.Button("rule pic " + i, body, null, 12, () => { if (!string.IsNullOrEmpty(shownFocus)) OnFocus?.Invoke(shownId, null); OnRule?.Invoke(shownId, rule); });
                        RulePicture(btn.transform, rule);
                        Tip(btn.gameObject, CardPlan.RuleTips[ri]);
                    }
                    else
                    {
                        btn = UiKit.Button("rule pic " + i, body, null, 12, () => OnFocus?.Invoke(shownId, FocusPlan.Click(shownFocus, word)));
                        FocusPicture(btn.transform, word);
                        Tip(btn.gameObject, FocusPlan.Tip(word) + ". Click again to clear");
                    }
                    btn.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + i * 33, y - 2), new Vector2(31, 32));
                    ruleButtons[i] = btn;
                    ruleFrames[i] = btn.GetComponent<Image>();
                }
                y -= 40;
            }
            root.sizeDelta = new Vector2(W, Pad + 42 - y + Pad);
        }

        // ----- the maker block (Makers that make sense, 10 Nov) -----
        // One rectangle per thing it makes: its picture with a green veil rising as it is made, a thin
        // bar under it, the output stock "3/10" at its foot. Under them the inputs as "7/10" and why it
        // is stopped in plain words. A barracks has no queue: a unit walks out as soon as it is made.
        const float RectW = 52f, RectH = 70f, RectGap = 6f;
        class MakeRect { public string item, unit, tip; public Image frame, pic, veil, bar; public Text stock; public Image[] pips; }
        List<MakeRect> makeRects = new List<MakeRect>();
        Dictionary<string, Text> stockInTexts = new Dictionary<string, Text>();
        Dictionary<string, int> inputBatch = new Dictionary<string, int>();   // what one batch needs of each input
        ItemLines needLines;   // "Waiting for coal" as the coal picture and "0/2" in red (11 Nov)
        Dictionary<string, Text> ammoCounts = new Dictionary<string, Text>();
        Text stallText;

        // One built body per layout (14 Nov, the leak rule "reuse, never create or destroy per event"): the first building
        // of a layout builds it, every later one of the same layout shows it again. Bounded by building kinds. Each body
        // keeps its own live pieces; switching loads them into the fields the refresh writes.
        sealed class Body
        {
            public RectTransform rect; public float height;
            public Image healthFill; public Text healthText, rangeText, shotsText, heroText, cookNeeds, stallText;
            public Dictionary<string, Text> eatNumbers = new Dictionary<string, Text>(), makeNumbers = new Dictionary<string, Text>(), ammoNumbers = new Dictionary<string, Text>(), eatCounts = new Dictionary<string, Text>(), stockInTexts = new Dictionary<string, Text>(), ammoCounts = new Dictionary<string, Text>();
            public Dictionary<string, Image> eatFills = new Dictionary<string, Image>(), ammoFills = new Dictionary<string, Image>();
            public RectTransform cookRow; public Image cookRing, cookIcon;
            public List<Image> waitIcons = new List<Image>(); public List<Text> waitNumbers = new List<Text>();
            public BarRow cardRow;
            public Image[] ruleFrames = new Image[7]; public Button[] ruleButtons = new Button[7];
            public List<MakeRect> makeRects = new List<MakeRect>();
            public Dictionary<string, int> inputBatch = new Dictionary<string, int>();
            public ItemLines needLines;
        }
        readonly Dictionary<string, Body> built = new Dictionary<string, Body>();
        Body current;
        public int BodiesBuilt => built.Count;   // shots

        void Load(Body d)
        {
            if (current != null && current != d) current.rect.gameObject.SetActive(false);
            current = d; d.rect.gameObject.SetActive(true); body = d.rect;
            healthFill = d.healthFill; healthText = d.healthText; rangeText = d.rangeText; shotsText = d.shotsText; heroText = d.heroText; cookNeeds = d.cookNeeds; stallText = d.stallText;
            eatNumbers = d.eatNumbers; makeNumbers = d.makeNumbers; ammoNumbers = d.ammoNumbers; eatCounts = d.eatCounts; stockInTexts = d.stockInTexts; ammoCounts = d.ammoCounts;
            eatFills = d.eatFills; ammoFills = d.ammoFills; cookRow = d.cookRow; cookRing = d.cookRing; cookIcon = d.cookIcon;
            waitIcons = d.waitIcons; waitNumbers = d.waitNumbers; cardRow = d.cardRow; ruleFrames = d.ruleFrames; ruleButtons = d.ruleButtons;
            makeRects = d.makeRects; inputBatch = d.inputBatch; needLines = d.needLines;
            root.sizeDelta = new Vector2(W, d.height);
        }

        void Save(Body d)
        {
            d.height = root.sizeDelta.y;
            d.healthFill = healthFill; d.healthText = healthText; d.rangeText = rangeText; d.shotsText = shotsText; d.heroText = heroText; d.cookNeeds = cookNeeds; d.stallText = stallText;
            d.cookRow = cookRow; d.cookRing = cookRing; d.cookIcon = cookIcon; d.cardRow = cardRow; d.needLines = needLines;
        }

        void BuildMakerBlock(BarRow row)
        {
            int per = MakerPlan.PerRow(W - Pad * 2);
            int n = 0;
            var ins = new List<string>();
            foreach (var r in row.recipes)
            {
                foreach (var kv in r.input)
                {
                    if (!ins.Contains(kv.Key)) ins.Add(kv.Key);
                    inputBatch[kv.Key] = Mathf.Max(inputBatch.TryGetValue(kv.Key, out var had) ? had : 0, kv.Value);
                }
                string unit = string.IsNullOrEmpty(r.unit) ? null : r.unit, item = null;
                if (unit == null) foreach (var kv in r.output) { item = kv.Key; break; }
                if (unit == null && item == null) continue;
                float x = Pad + (n % per) * (RectW + RectGap), yy = y - (n / per) * (RectH + RectGap);
                var mr = new MakeRect { item = item, unit = unit };
                mr.frame = UiKit.Image("make " + (unit ?? item), body, new Color(0f, 0f, 0f, 0.45f));
                mr.frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, yy), new Vector2(RectW, RectH));
                mr.pic = UiKit.Image("pic", mr.frame.transform, Color.white);
                mr.pic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(40, 40));
                if (unit != null) UiIcons.Apply(mr.pic, UiIcons.Group.Units, unit, UiKit.Gold, UiKit.Circle);
                else UiIcons.Apply(mr.pic, UiIcons.Group.Items, item, catalog.ItemColor(item));
                mr.pic.raycastTarget = false;
                mr.veil = UiKit.Image("progress", mr.pic.transform, new Color(0.5f, 0.9f, 0.4f, 0.4f));
                mr.veil.rectTransform.anchorMin = Vector2.zero; mr.veil.rectTransform.anchorMax = new Vector2(1, 0);
                mr.veil.rectTransform.offsetMin = mr.veil.rectTransform.offsetMax = Vector2.zero;
                mr.veil.raycastTarget = false;
                var back = Bar(mr.frame.transform, 5, -47, RectW - 10, 5, Made, out mr.bar);
                back.raycastTarget = false;
                mr.stock = UiKit.Label("out", mr.frame.transform, "", 12, UiKit.Text, TextAnchor.MiddleCenter, true);
                mr.stock.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(0, 16));
                mr.stock.raycastTarget = false;
                // A unit: five small pips at the foot instead of a stock, filled for each one queued.
                if (unit != null)
                {
                    mr.pips = new Image[MakerPlan.QueueShown];
                    for (int p = 0; p < mr.pips.Length; p++)
                    {
                        mr.pips[p] = UiKit.Image("pip " + p, mr.frame.transform, Dim, UiKit.Circle);
                        mr.pips[p].rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2((p - 2) * 9, 5), new Vector2(7, 7));
                        mr.pips[p].raycastTarget = false;
                    }
                }
                TipLive(mr.frame.gameObject, () => mr.tip);
                makeRects.Add(mr);
                n++;
            }
            y -= ((n + per - 1) / per) * (RectH + RectGap);
            // The inputs: a small picture and "7/10" each, wrapping.
            float ix = Pad;
            foreach (var item in ins)
            {
                if (ix > W - Pad - 60) { ix = Pad; y -= 22; }
                var ic = ItemIcon(body, item, ix, y);
                Tip(ic.gameObject, catalog.ItemName(item) + " inside, and the most it holds");
                var t = UiKit.Label("in " + item, body, "", 12, UiKit.Text, TextAnchor.MiddleLeft, true);
                t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(ix + 22, y), new Vector2(40, RowH));
                stockInTexts[item] = t;
                ix += 66;
            }
            if (ins.Count > 0) y -= RowH;
            stallText = UiKit.Label("stall", body, "", 13, Needed, TextAnchor.MiddleLeft, true);
            stallText.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(Pad, y), new Vector2(-Pad * 2, 20));
            needLines = new ItemLines(body, catalog);
            needLines.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad, y), new Vector2(W - Pad * 2, 20));
            y -= 22;
        }

        void RefreshMaker(UiBuilding b, bool known)
        {
            if (makeRects.Count == 0 && stallText == null) return;
            string firstWords = null;
            foreach (var mr in makeRects)
            {
                UiMakeSlot slot = null;
                if (known) foreach (var m in stats.making) if ((mr.unit != null && m.unit == mr.unit) || (mr.item != null && m.item == mr.item)) { slot = m; break; }
                bool running; float prog; string words;
                // The game gives the stall per building: a stopped recipe takes the building's reason
                // and what it is short of, unless its own slot says more.
                if (slot != null) { running = slot.running; prog = slot.progress; words = running ? null : MakerPlan.Stall(slot.stall ?? b.stall, slot.missing.Count > 0 ? slot.missing : stats.missing, catalog.ItemName); }
                else
                {
                    // An older game: only what is cooking, and the building's own stall.
                    running = known && ((mr.item != null && stats.cookingItem == mr.item) || (mr.unit != null && stats.cookingUnit == mr.unit));
                    prog = running ? stats.progress : 0f;
                    words = null;
                }
                mr.veil.rectTransform.anchorMax = new Vector2(1, Mathf.Clamp01(prog));
                mr.veil.rectTransform.offsetMax = Vector2.zero;
                SetFill(mr.bar, prog);
                mr.pic.color = new Color(1f, 1f, 1f, running ? 1f : 0.55f);
                mr.frame.color = running ? new Color(0.1f, 0.25f, 0.08f, 0.6f) : words != null ? new Color(0.3f, 0.08f, 0.05f, 0.6f) : new Color(0f, 0f, 0f, 0.45f);
                string outWords = "";
                bool full = false;
                if (mr.item != null && known)
                    foreach (var st in stats.stocksOut) if (st.item == mr.item) { outWords = MakerPlan.Stock(st.count, st.cap); full = MakerPlan.Full(st.count, st.cap); }
                mr.stock.text = outWords;
                int queued = slot != null ? Mathf.Clamp(slot.queued, 0, MakerPlan.QueueShown) : 0;
                if (mr.pips != null) for (int p = 0; p < mr.pips.Length; p++) mr.pips[p].color = p < queued ? Made : new Color(0.25f, 0.23f, 0.2f);

                mr.stock.color = full ? Needed : UiKit.Text;
                string name = mr.unit ?? catalog.ItemName(mr.item);
                mr.tip = name + (running ? ", " + Mathf.RoundToInt(prog * 100f) + " percent made" : words != null ? ": " + words : ", ready to start") + (outWords.Length > 0 ? ". Stock " + outWords : "") + (mr.pips != null ? ". Enough in stock for " + queued + " more" : "");
                if (firstWords == null) firstWords = words;
            }
            foreach (var kv in stockInTexts)
            {
                string words = ""; bool full = false;
                bool found = false;
                if (known) foreach (var st in stats.stocksIn) if (st.item == kv.Key) { words = MakerPlan.Stock(st.count, st.cap); full = MakerPlan.Full(st.count, st.cap); found = true; }
                if (!found) { var h = HopperOf(b, kv.Key); if (h != null) { words = MakerPlan.Stock(h.count, h.max); full = MakerPlan.Full(h.count, h.max); } }
                kv.Value.text = words;
                // Red below one batch, green with enough for one, amber full (11 Nov).
                int haveIn = 0, capIn = 0;
                if (known) foreach (var st in stats.stocksIn) if (st.item == kv.Key) { haveIn = st.count; capIn = st.cap; }
                if (!found) { var h2 = HopperOf(b, kv.Key); if (h2 != null) { haveIn = h2.count; capIn = h2.max; } }
                kv.Value.color = words.Length == 0 ? UiKit.Text : UiKit.ToneColor(CountPlan.ToneOf(haveIn, inputBatch.TryGetValue(kv.Key, out var bt) ? bt : 0, capIn));
            }
            // Why it is stopped: paused by hand first, then the first stopped recipe's words, else the building's own reason.
            if (b.paused || b.stall == "paused") firstWords = "Paused";
            if (firstWords == null) firstWords = MakerPlan.Stall(b.stall, known ? stats.missing : null, catalog.ItemName);
            // "Waiting for coal" reads as the coal picture and "0/2" in red; other reasons stay short words.
            var shortOf = new Dictionary<string, int>();
            if (firstWords != null && firstWords.StartsWith("Waiting for") && known)
            {
                foreach (var m in stats.making) if (!m.running) foreach (var kv in m.missing) if (kv.Value > 0) shortOf[kv.Key] = kv.Value;
                foreach (var kv in stats.missing) if (kv.Value > 0 && !shortOf.ContainsKey(kv.Key)) shortOf[kv.Key] = kv.Value;
            }
            needLines.Begin(W - Pad * 2);
            if (shortOf.Count > 0)
            {
                needLines.Line("Needs");
                foreach (var kv in shortOf)
                {
                    int have = 0;
                    foreach (var st in stats.stocksIn) if (st.item == kv.Key) have = st.count;
                    int need = inputBatch.TryGetValue(kv.Key, out var bn) && bn > have ? bn : have + kv.Value;
                    needLines.Count(kv.Key, have, need);
                }
            }
            needLines.End();
            stallText.text = shortOf.Count > 0 ? "" : firstWords ?? "";
        }

        // The cooking row at the top of the makes block.
        void BuildCookRow()
        {
            cookRow = UiKit.Rect("cooking", body);
            cookRow.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, y), new Vector2(0, 34));
            var back = UiKit.Image("ring back", cookRow, new Color(0f, 0f, 0f, 0.5f), UiKit.Circle);
            back.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad, -2), new Vector2(30, 30));
            cookRing = UiKit.Image("ring", back.transform, Made, UiKit.Circle);
            cookRing.rectTransform.Fill();
            cookRing.type = Image.Type.Filled;
            cookRing.fillMethod = Image.FillMethod.Radial360;
            cookRing.fillOrigin = (int)Image.Origin360.Top;
            cookRing.fillClockwise = true;
            cookRing.raycastTarget = false;
            var hole = UiKit.Image("hole", back.transform, UiKit.Panel, UiKit.Circle);
            hole.rectTransform.Fill(3f);
            hole.raycastTarget = false;
            cookIcon = UiKit.Image("what", back.transform, Color.white);
            cookIcon.rectTransform.Fill(6f);
            cookIcon.preserveAspect = true;
            cookIcon.raycastTarget = false;
            TipLive(back.gameObject, () => cookTip);
            for (int i = 0; i < 4; i++)
            {
                var ic = UiKit.Image("wait " + i, cookRow, Color.white);
                ic.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 40 + i * 50, -7), new Vector2(20, 20));
                var n = UiKit.Label("short " + i, cookRow, "", 14, Needed, TextAnchor.MiddleLeft, true);
                n.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 62 + i * 50, -4), new Vector2(28, 24));
                waitIcons.Add(ic); waitNumbers.Add(n);
            }
            cookNeeds = UiKit.Label("needs", cookRow, "", 13, Needed, TextAnchor.MiddleLeft, true);
            cookNeeds.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(Pad + 40, -4), new Vector2(-Pad - 44, 24));
            y -= 38;
        }

        // Fills the cooking row from the game's answer: the ring and picture while it makes something,
        // the shortfall icons while it waits.
        void RefreshCook(bool known)
        {
            if (cookRow == null) return;
            bool cooking = known && (!string.IsNullOrEmpty(stats.cookingItem) || !string.IsNullOrEmpty(stats.cookingUnit));
            cookRing.fillAmount = cooking ? Mathf.Clamp01(stats.progress) : 0f;
            // Idle: the picture of what it makes next, greyed, and what it lacks in words (9 Nov).
            var next = cooking || cardRow == null ? (null, false) : CardPlan.Next(cardRow.recipes.ConvertAll(r => (r.unit, (IDictionary<string, int>)r.output)));
            cookIcon.enabled = cooking || next.kind != null;
            string tip;
            if (cooking)
            {
                cookIcon.color = Color.white;
                if (!string.IsNullOrEmpty(stats.cookingItem)) UiIcons.Apply(cookIcon, UiIcons.Group.Items, stats.cookingItem, catalog.ItemColor(stats.cookingItem));
                else UiIcons.Apply(cookIcon, UiIcons.Group.Units, stats.cookingUnit, UiKit.Gold, UiKit.Circle);
                string what = !string.IsNullOrEmpty(stats.cookingItem) ? catalog.ItemName(stats.cookingItem) : stats.cookingUnit;
                tip = "Making " + what + ", " + Mathf.RoundToInt(stats.progress * 100f) + " percent" + (stats.secondsLeft > 0 ? ", " + Mathf.CeilToInt(stats.secondsLeft) + " s left" : "");
            }
            else
            {
                if (next.kind != null)
                {
                    if (next.isUnit) UiIcons.Apply(cookIcon, UiIcons.Group.Units, next.kind, UiKit.Gold, UiKit.Circle);
                    else UiIcons.Apply(cookIcon, UiIcons.Group.Items, next.kind, catalog.ItemColor(next.kind));
                    cookIcon.color = new Color(1f, 1f, 1f, 0.55f);   // faded: not started, still readable on the dark ring
                }
                string nextName = next.kind == null ? null : next.isUnit ? next.kind : catalog.ItemName(next.kind);
                string needs = known ? CardPlan.Needs(stats.missing, catalog.ItemName) : "";
                tip = needs.Length > 0 ? (nextName != null ? "Next: " + nextName + ", " : "") + "it " + needs + " before it can start" : nextName != null ? "Next: " + nextName + ", idle" : "Idle";
            }
            cookNeeds.text = !cooking && known ? CardPlan.Needs(stats.missing, catalog.ItemName) : "";
            // The words carry the shortfall now; the old icon row stays hidden.
            for (int i = 0; i < waitIcons.Count; i++) { waitIcons[i].enabled = false; waitNumbers[i].text = ""; }
            cookTip = tip;
        }
        string cookTip;

        Text TowerLine(string name, string tip)
        {
            // A small grey mark at the left says which number it is: a ring for the reach, a dot
            // trail for the shots. The words are in the tip.
            var mark = UiKit.Image(name + " mark", body, Dim, UiKit.Circle);
            mark.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 2, y - 4), name == "range" ? new Vector2(16, 16) : new Vector2(8, 8));
            if (name == "range")
            {
                var hole = UiKit.Image("hole", mark.transform, UiKit.Panel, UiKit.Circle);
                hole.rectTransform.Fill(3f);
                hole.raycastTarget = false;
            }
            else
                for (int k = 1; k < 3; k++)
                {
                    var dot = UiKit.Image("dot", body, Dim, UiKit.Circle);
                    dot.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad + 2 + k * 6, y - 8), new Vector2(5, 5));
                    dot.raycastTarget = false;
                }
            Tip(mark.gameObject, tip);
            var t = UiKit.Label(name, body, "", 14, UiKit.Text, TextAnchor.MiddleLeft, true);
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(Pad + 28, y), new Vector2(-Pad * 2 - 28, RowH));
            TipLive(t.gameObject, () => tip + (boostNotes.TryGetValue(name, out var note) ? note : ""));
            y -= RowH;
            return t;
        }

        // The picture on a focus button: a boss's face for Boss, an archer for Archers.
        public static void FocusPicture(Transform t, string word)
        {
            var pic = UiKit.Image("pic", t, Color.white);
            pic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
            var (group, kind) = FocusRow.Picture(word);   // the group's focus row draws the same pictures (18 Nov)
            UiIcons.Apply(pic, group, kind, Color.white);
            pic.raycastTarget = false;
        }

        // The picture on each target button.
        public static void RulePicture(Transform t, UiTargetRule rule)
        {
            // Nearest, Weakest and Flyers first wear the focus row's pictures, the same as a group's (18 Nov).
            string same = rule == UiTargetRule.Weakest ? "lowest_hp" : rule == UiTargetRule.FlyersFirst ? "flyers"
                : rule == UiTargetRule.Strongest || rule == UiTargetRule.ClosestToHearthfire ? null : "nearest";
            if (same != null) { FocusPicture(t, same); return; }
            switch (rule)
            {
                case UiTargetRule.Strongest:
                case UiTargetRule.Weakest:
                {
                    // A health bar: full for the highest health, a sliver for the lowest.
                    var back = UiKit.Image("hp", t, BarBack);
                    back.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 7));
                    var fill = UiKit.Image("fill", back.transform, UiKit.Bad);
                    fill.rectTransform.Place(new Vector2(0, 0), new Vector2(rule == UiTargetRule.Strongest ? 1f : 0.2f, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                    back.raycastTarget = fill.raycastTarget = false;
                    break;
                }
                case UiTargetRule.ClosestToHearthfire:
                {
                    // The core's gem, the way the top strip draws it.
                    var gem = UiKit.Image("gem", t, UiKit.Gem);
                    gem.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 14));
                    gem.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                    gem.raycastTarget = false;
                    break;
                }
                case UiTargetRule.FlyersFirst:
                {
                    var bat = UiKit.Image("bat", t, Color.white);
                    bat.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
                    UiIcons.Apply(bat, UiIcons.Group.Enemies, "bat", new Color(0.5f, 0.4f, 0.6f));
                    bat.raycastTarget = false;
                    break;
                }
                default:
                {
                    // Nearest: a ring with a dot in it.
                    var ring = UiKit.Image("ring", t, UiKit.Text, UiKit.Circle);
                    ring.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));
                    var hole = UiKit.Image("hole", ring.transform, UiKit.PanelLight, UiKit.Circle);
                    hole.rectTransform.Fill(3f);
                    var dot = UiKit.Image("dot", ring.transform, UiKit.Bad, UiKit.Circle);
                    dot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6));
                    ring.raycastTarget = hole.raycastTarget = dot.raycastTarget = false;
                    break;
                }
            }
        }

        // Shows the card for building b beside its spot on screen (pixels), or hides it.
        public void Refresh(UiBuilding b, IUiGame game, Vector2? screenAt, float uiScale, Vector2 area)
        {
            if (b == null || b.wrecked) { Hide(); return; }
            var row = catalog.Row(b.kind);
            if (ThingCard.Takes(b, row))
            {
                root.gameObject.SetActive(false);
                card.Show(b, row, game);
                return;
            }
            card.Hide();
            var eats = CardPlan.Eats(row != null ? row.eats : null, row != null ? row.recipes.ConvertAll(r => (IDictionary<string, int>)r.input) : null, HopperItems(b));
            var makes = CardPlan.Makes(row != null ? row.makes : null, row != null ? row.recipes.ConvertAll(r => (IDictionary<string, int>)r.output) : null);
            bool tower = row != null && (row.isTower || b.showsAmmo);
            if (tower) eats.Clear();   // a tower's food is its ammo: the tower block shows it
            // The layout: what the body shows rows for. A building of a layout seen before shows that body again.
            string ammoKey = tower && (row == null || row.eats.Count == 0) ? string.Join(",", b.ammo.ConvertAll(a => a.item)) : "";
            string key = b.kind + "|" + string.Join(",", eats) + "|" + string.Join(",", makes) + "|" + tower + "|" + ammoKey;
            if (key != builtKey || shownId != b.id)
            {
                builtKey = key;
                shownId = b.id;
                title.text = row != null ? row.label : b.kind;
                var pic = UiIcons.Get(UiIcons.Group.Buildings, b.kind);
                icon.enabled = pic != null; if (pic != null) icon.sprite = pic;
                if (built.TryGetValue(key, out var have)) Load(have);
                else
                {
                    var d = new Body { rect = UiKit.Rect("body " + built.Count, bodies) };
                    d.rect.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, 10));
                    built[key] = d;
                    Load(d);
                    Build(b, row, eats, makes, tower);
                    Save(d);
                }
            }

            // Pause or Resume: makers, camps and mines, the barracks (anything with a recipe or a work circle).
            bool producer = row != null && (row.recipes.Count > 0 || row.workRadius > 0f) && !tower;
            pauseButton.gameObject.SetActive(producer);
            shownPaused = b.paused || b.stall == "paused";
            pauseText.text = shownPaused ? "Resume" : "Pause";
            var pf = pauseButton.GetComponent<Image>();
            pf.color = shownPaused ? new Color(1f, 0.85f, 0.35f, 1f) : UiKit.TextDim;
            pausePic.color = shownPaused ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.85f);
            bool known = game != null && game.TryBuildingStats(b.id, stats);
            if (known) NewRulesLive = true;
            // The tech badges: the tech's own picture, "Sharp saws: 20 percent faster" on hover.
            int nb = 0;
            if (known)
                foreach (var id in stats.boosts)
                {
                    if (nb >= Badges) break;
                    var tech = catalog.techs.Find(t => t.id == id);
                    UiIcons.Apply(badges[nb], UiIcons.Group.Tech, id, UiKit.Gem);
                    badgeTips[nb] = (tech != null ? tech.name + ": " + tech.line : id);
                    badges[nb].gameObject.SetActive(true);
                    nb++;
                }
            for (int i = nb; i < Badges; i++) badges[i].gameObject.SetActive(false);
            boostNotes.Clear();

            // Health.
            float f = b.maxHp > 0 ? b.hp / b.maxHp : 0f;
            SetFill(healthFill, f);
            int band = CardPlan.HealthBand(b.hp, b.maxHp);
            healthFill.color = band == 0 ? Made : band == 1 ? Needed : UiKit.Bad;
            healthText.text = Mathf.CeilToInt(b.hp) + "/" + Mathf.CeilToInt(b.maxHp);

            foreach (var kv in eatNumbers)
            {
                kv.Value.text = CardPlan.PerMinute(known ? Rate(kv.Key, false) : (float?)null);
                var h = HopperOf(b, kv.Key);
                eatFills[kv.Key].transform.parent.gameObject.SetActive(h != null);
                if (h != null) SetFill(eatFills[kv.Key], h.max > 0 ? (float)h.count / h.max : 0f);
                eatCounts[kv.Key].text = h != null ? h.count + "/" + h.max : "";
            }
            RefreshCook(known);
            RefreshMaker(b, known);
            if (liveTip != null) HoverTip = liveTip();
            foreach (var kv in makeNumbers)
            {
                // Stopped (output full, waiting...): 0/min now, its running rate in the tip (13 Nov: "Output full" beside "7/min").
                bool stopped = known && Stopped(b, kv.Key);
                // Full speed, steady (16 Nov); stopped shows it greyed with "stopped now" in the tip.
                kv.Value.text = CardPlan.PerMinute(known ? Rate(kv.Key, true) : (float?)null);
                float liveMade = known ? LiveRate(kv.Key, true) : -1f;
                // Boosted by a tech: the number in gold, the plain one in its tip (11 Nov).
                float plain = known ? PlainRate(kv.Key) : -1f;
                bool boosted = !stopped && plain >= 0f && Rate(kv.Key, true) > plain + 0.01f;
                kv.Value.color = stopped ? UiKit.TextDim : boosted ? UiKit.Gold : Made;
                boostNotes["make " + kv.Key] = (stopped ? ". Stopped now; " + CardPlan.PerMinute(Rate(kv.Key, true)) + " when running"
                    : boosted ? ". Boosted by your techs; " + CardPlan.PerMinute(plain) + " without" : "")
                    + (liveMade >= 0f ? ". Now " + CardPlan.PerMinute(liveMade) + ", full speed " + CardPlan.PerMinute(Rate(kv.Key, true)) : "");
            }
            if (rangeText != null)
            {
                float range = known && stats.range > 0 ? stats.range : row != null ? row.range : 0f;
                rangeText.text = range > 0 ? Mathf.RoundToInt(range) + " m" : "...";
                shotsText.text = known ? Mathf.RoundToInt(stats.shotsPerMinute) + " of " + Mathf.RoundToInt(stats.maxShotsPerMinute) + "/min" : "...";
                bool rangeUp = known && stats.plainRange > 0 && stats.range > stats.plainRange + 0.01f;
                bool shotsUp = known && stats.plainShotsPerMinute > 0 && stats.shotsPerMinute > stats.plainShotsPerMinute + 0.01f;   // world compares the shots now (11 Nov)
                rangeText.color = rangeUp ? UiKit.Gold : UiKit.Text;
                shotsText.color = shotsUp ? UiKit.Gold : UiKit.Text;
                boostNotes["range"] = rangeUp ? ". Boosted by your techs; " + Mathf.RoundToInt(stats.plainRange) + " m without" : "";
                boostNotes["shots"] = shotsUp ? ". Boosted by your techs; " + Mathf.RoundToInt(stats.plainShotsPerMinute) + "/min without" : "";
                // A fed tower holding fire on purpose says why on the shots line (11 Nov), never "no ammo".
                var hold = LightWords.IdleLine(b.idle, b.holdFire);
                // Inside the hero's ring (18 Nov): a clear gold line, and the rate without then with him.
                if (heroText != null)
                {
                    heroText.text = b.heroBoosted ? HeroBoostPlan.TowerLine(catalog.heroBoostPct) : HeroBoostPlan.NotNear;
                    heroText.color = b.heroBoosted ? UiKit.Gold : Dim;
                    if (b.heroBoosted && known) { shotsText.text = HeroBoostPlan.Rate(stats.maxShotsPerMinute, catalog.heroBoostPct); shotsText.color = UiKit.Gold; }
                }
                if (hold != null) { shotsText.text = hold; shotsText.color = UiKit.Flame; }
                foreach (var kv in ammoNumbers)
                {
                    float dmg = row != null && row.damage.TryGetValue(kv.Key, out var d) ? d : 0f;
                    if (dmg <= 0 && known && b.ammo.Count > 0 && b.ammo[0].item == kv.Key) dmg = stats.damagePerShot;
                    kv.Value.text = dmg > 0 ? Mathf.RoundToInt(dmg).ToString() : "...";
                    UiAmmoLine? line = null;
                    foreach (var a in b.ammo) if (a.item == kv.Key) line = a;
                    ammoFills[kv.Key].transform.parent.gameObject.SetActive(line != null);
                    if (line != null) SetFill(ammoFills[kv.Key], line.Value.maxShots > 0 ? (float)line.Value.shots / line.Value.maxShots : 0f);
                    if (ammoCounts.TryGetValue(kv.Key, out var ac))
                    {
                        int shots = line != null ? line.Value.shots : 0, max = line != null ? line.Value.maxShots : 0;
                        ac.text = CountPlan.Text(shots, 0, max);
                        ac.color = UiKit.ToneColor(CountPlan.ToneOf(shots, 1, max));
                    }
                }
            }
            shownFocus = b.focus;
            int litSlot = FocusPlan.TowerLit((int)b.targetRule, b.focus);
            for (int i = 0; i < ruleButtons.Length; i++)
            {
                if (ruleButtons[i] == null) continue;
                bool on = litSlot == i;
                int ri = FocusPlan.TowerRow[i].rule;
                bool live = ri < 0 || ri < 3 || NewRulesLive;
                ruleButtons[i].interactable = live;
                ruleFrames[i].color = on ? Color.white : live ? UiKit.Gold : new Color(0.4f, 0.38f, 0.35f);
                ruleFrames[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.PanelLight;
            }

            // Beside the building, kept on screen.
            var size = root.sizeDelta;
            Vector2 at = screenAt.HasValue ? screenAt.Value / Mathf.Max(0.01f, uiScale) + new Vector2(40, -size.y / 2f) : new Vector2(area.x - size.x - 12, area.y / 2f);
            at.x = Mathf.Clamp(at.x, 8, area.x - size.x - 8);
            at.y = Mathf.Clamp(at.y, 150, area.y - size.y - 60);
            root.anchoredPosition = at;
            root.gameObject.SetActive(true);
        }

        // This item's recipe is not running now: its own slot says so, or (an older game) the building has a stall.
        bool Stopped(UiBuilding b, string item)
        {
            foreach (var m in stats.making) if (m.item == item) return !m.running;
            return !string.IsNullOrEmpty(b.stall) && b.stall != "none";
        }

        float PlainRate(string item)
        {
            foreach (var r in stats.rates) if (r.item == item) return r.plainMadePerMinute;
            return -1f;
        }

        // The figure the card shows: full speed when the game gives it (16 Nov), else the last minute's count.
        float Rate(string item, bool made)
        {
            foreach (var r in stats.rates) if (r.item == item) { float rated = made ? r.ratedMadePerMinute : r.ratedNeededPerMinute; return rated >= 0f ? rated : made ? r.madePerMinute : r.neededPerMinute; }
            return 0f;
        }

        // The last minute's count, for the tip ("now 9"); -1 when the card already shows it.
        float LiveRate(string item, bool made)
        {
            foreach (var r in stats.rates) if (r.item == item) { float rated = made ? r.ratedMadePerMinute : r.ratedNeededPerMinute; return rated >= 0f ? (made ? r.madePerMinute : r.neededPerMinute) : -1f; }
            return -1f;
        }

        static List<string> HopperItems(UiBuilding b)
        {
            var list = new List<string>();
            if (b.hasHopper && b.hopper.item != null) list.Add(b.hopper.item);
            foreach (var h in b.moreHoppers) if (h.item != null) list.Add(h.item);
            return list;
        }

        static UiHopper HopperOf(UiBuilding b, string item)
        {
            if (b.hasHopper && b.hopper.item == item) return b.hopper;
            foreach (var h in b.moreHoppers) if (h.item == item) return h;
            return null;
        }
    }
}
