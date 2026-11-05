using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The bottom bar: one row of buttons built from the catalog table, grouped, each with an
    // icon, a name and a cost. A button greys out and names the missing mineral when the pile
    // cannot pay for it. Clicking one hands its row to the placement tool.
    public class BuildBar
    {
        const float ButtonW = 74f, ButtonH = 80f, Gap = 4f, GroupGap = 16f, LabelH = 20f;

        class Slot
        {
            public BarRow row;
            public RectTransform rect;
            public Image frame, shade;
            public Text need;
            public Text[] costNumbers;
            public string[] costItems;
        }

        readonly UiCatalog catalog;
        readonly List<Slot> slots = new List<Slot>();
        readonly System.Action<BarRow> onPick;
        BuildingCard card;
        Slot hovered, forcedTip;
        public RectTransform Root { get; private set; }
        public BarRow Active { get; set; }
        // The Stone toggle: build reinforced. Lit while on (or while Shift is held, shown by the caller).
        public bool StoneOn;
        public bool StoneLit;
        const float StoneW = 62f;
        Image stoneFrame;
        Text stoneText;

        // Removes the bar and its tooltip, so a new one can be built (the ring changed).
        public void Destroy()
        {
            Object.Destroy(Root.gameObject);
            Object.Destroy(card.Root.gameObject);
        }

        public BuildBar(Transform canvas, UiCatalog catalog, System.Action<BarRow> onPick)
        {
            this.catalog = catalog;
            this.onPick = onPick;

            // Width from the table: every button plus the gaps between groups.
            var groups = new List<string>();
            // Only the rows of the rings the game has opened; the others are absent, not greyed.
            System.Predicate<BarRow> shown = catalog.Shows;
            foreach (var g in catalog.groups) if (catalog.rows.Exists(r => r.group == g && shown(r))) groups.Add(g);
            float width = 20f;
            foreach (var g in groups) width += catalog.rows.FindAll(r => r.group == g && shown(r)).Count * (ButtonW + Gap) - Gap + GroupGap;
            width -= GroupGap;
            width += 20f + StoneW + Gap;

            var bar = UiKit.Framed("BuildBar", canvas, UiKit.Panel);
            bar.raycastTarget = true; // clicks on the bar never reach the world
            Root = bar.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(width, ButtonH + LabelH + 18f));

            // One key per button, in bar order (BarKeys).
            var allShown = new List<BarRow>();
            foreach (var g in groups) allShown.AddRange(catalog.rows.FindAll(r => r.group == g && shown(r)));
            BarKeys.Assign(allShown);

            // At the left: the Stone toggle, to build what can be reinforced straight in stone.
            stoneFrame = UiKit.Framed("stone toggle", bar.transform, UiKit.PanelLight);
            stoneFrame.raycastTarget = true;
            stoneFrame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -LabelH - 7), new Vector2(StoneW, ButtonH));
            var sb2 = stoneFrame.gameObject.AddComponent<Button>();
            sb2.targetGraphic = stoneFrame;
            sb2.onClick.AddListener(() => StoneOn = !StoneOn);
            var sIcon = UiKit.Image("icon", stoneFrame.transform, catalog.ItemColor("stone"));
            sIcon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(28, 28));
            UiIcons.Apply(sIcon, UiIcons.Group.Items, "stone", catalog.ItemColor("stone"));
            stoneText = UiKit.Label("name", stoneFrame.transform, "Stone", 13, UiKit.Text, TextAnchor.MiddleCenter, true);
            stoneText.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(-4, 16));
            var sHint = UiKit.Label("hint", stoneFrame.transform, "or Shift", 10, UiKit.TextDim, TextAnchor.MiddleCenter);
            sHint.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 13), new Vector2(0, 14));

            float x = 10f + StoneW + Gap;
            foreach (var g in groups)
            {
                var rows = catalog.rows.FindAll(r => r.group == g && shown(r));
                float gw = rows.Count * (ButtonW + Gap) - Gap;
                var gl = UiKit.Label("group " + g, bar.transform, g, 13, UiKit.Gold, TextAnchor.MiddleLeft, true);
                gl.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + 2, -3), new Vector2(gw, LabelH));
                var line = UiKit.Image("group line", bar.transform, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.35f));
                line.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -LabelH - 2), new Vector2(gw, 1.5f));
                foreach (var row in rows)
                {
                    slots.Add(MakeButton(bar.transform, row, new Vector2(x, -LabelH - 7)));
                    x += ButtonW + Gap;
                }
                x += GroupGap - Gap;
            }
            card = new BuildingCard(canvas, catalog, "Tooltip");
        }

        Slot MakeButton(Transform parent, BarRow row, Vector2 topLeft)
        {
            var s = new Slot { row = row };
            var frame = UiKit.Framed(row.kind, parent, UiKit.PanelLight);
            frame.raycastTarget = true;
            s.frame = frame;
            s.rect = frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), topLeft, new Vector2(ButtonW, ButtonH));
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.onClick.AddListener(() => onPick(row));

            var icon = UiKit.Image("icon", frame.transform, row.icon);
            icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -5), new Vector2(32, 32));
            var iconEdge = icon.gameObject.AddComponent<Outline>();
            iconEdge.effectColor = new Color(0, 0, 0, 0.8f);
            if (row.mode != PlaceMode.Dismantle) UiIcons.Apply(icon, UiIcons.Group.Buildings, row.kind, row.icon);
            if (row.unbreakable)
            {
                // A small padlock in the corner: this wall cannot fall.
                var shackle = UiKit.Image("lock shackle", frame.transform, UiKit.Gold, UiKit.Circle);
                shackle.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-7, -5), new Vector2(10, 10));
                var hole = UiKit.Image("lock hole", shackle.transform, UiKit.PanelLight, UiKit.Circle);
                hole.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5, 5));
                var body = UiKit.Image("lock body", frame.transform, UiKit.Gold);
                body.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-6, -11), new Vector2(12, 9));
            }
            if (row.mode == PlaceMode.Dismantle)
                UiKit.Label("x", icon.transform, "X", 22, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Fill();

            var name = UiKit.Label("name", frame.transform, BarKeys.Highlighted(row), 13, UiKit.Text, TextAnchor.MiddleCenter, true);
            name.supportRichText = true;
            // The key in the icon's top left corner.
            string corner = BarKeys.Corner(row);
            if (corner.Length > 0)
            {
                var kb = UiKit.Image("key", frame.transform, new Color(0, 0, 0, 0.7f));
                var kt = UiKit.Label("k", kb.transform, corner, 10, new Color(1f, 0.83f, 0.3f), TextAnchor.MiddleCenter, true);
                float kw = Mathf.Max(14f, kt.preferredWidth + 6f);
                kb.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(3, -3), new Vector2(kw, 13));
                kt.rectTransform.Fill();
            }
            // Plain names can be long ("Lightning tower"): the text shrinks to fit the button.
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.verticalOverflow = VerticalWrapMode.Truncate;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 8;
            name.resizeTextMaxSize = 13;
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(-4, 16));

            // Cost: a small coloured square per mineral and the number.
            int n = row.cost.Count;
            s.costItems = new string[n];
            s.costNumbers = new Text[n];
            float pairW = 34f, startX = -(n * pairW) / 2f;
            int i = 0;
            foreach (var kv in row.cost)
            {
                var sq = UiKit.Image("cost " + kv.Key, frame.transform, catalog.ItemColor(kv.Key));
                sq.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(startX + i * pairW, 13), new Vector2(12, 12));
                UiIcons.Apply(sq, UiIcons.Group.Items, kv.Key, catalog.ItemColor(kv.Key));
                var num = UiKit.Label("n", frame.transform, row.costIsPerMetre ? Rate(row, kv.Key) + " a tile" : kv.Value.ToString(), 11, UiKit.Text, TextAnchor.MiddleLeft);
                num.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(startX + i * pairW + 13, 13), new Vector2(24, 14));
                s.costItems[i] = kv.Key; s.costNumbers[i] = num;
                i++;
            }
            if (n == 0)
            {
                var free = UiKit.Label("refund", frame.transform, "full refund", 10, UiKit.TextDim);
                free.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 13), new Vector2(0, 14));
            }

            s.shade = UiKit.Image("shade", frame.transform, new Color(0, 0, 0, 0.55f));
            s.shade.rectTransform.Fill(2f);
            s.need = UiKit.Label("need", frame.transform, "", 11, UiKit.Bad, TextAnchor.MiddleCenter, true);
            s.need.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(0, 16));

            var trigger = frame.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => hovered = s);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (hovered == s) hovered = null; });
            trigger.triggers.Add(enter); trigger.triggers.Add(exit);
            return s;
        }

        // The row whose key was pressed this frame, or null. Letters that are also hero keys (L loads)
        // and the tower numbers (1 to 3 are also the speeds) only pick a button in build mode.
        public BarRow KeyPressed(bool buildMode)
        {
            foreach (var s in slots)
            {
                var r = s.row;
                // No bar letter is a camera key (W A S D Q E); L, also the hero's load menu, waits for build mode.
                bool shared = r.keyCode == HeroControls.LoadKey;
                if (r.keyCode != KeyCode.None && Input.GetKeyDown(r.keyCode) && (buildMode || !shared)) return r;
                if (r.towerDigit > 0 && buildMode && Input.GetKeyDown(KeyCode.Alpha0 + r.towerDigit)) return r;
            }
            return null;
        }

        // For the screenshot run: show the tooltip of one button as if hovered.
        public void ForceTooltip(string kind) => forcedTip = slots.Find(s => s.row.kind == kind);

        static string Rate(BarRow row, string item) => row.Rate(item).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        // What the pile is short of for this row, or null when it can pay. A line needs one tile's worth.
        static int Need(BarRow row, string item) => row.costIsPerMetre ? Mathf.Max(1, row.LineCost(item, 1f)) : row.cost[item];

        // What the pile is short of for this row, or null when it can pay.
        public static string Missing(BarRow row, UiState state, UiCatalog catalog, out int shortBy)
        {
            shortBy = 0;
            foreach (var kv in row.cost)
            {
                int have = state.Pile(kv.Key);
                int need = Need(row, kv.Key);
                if (have < need) { shortBy = need - have; return kv.Key; }
            }
            return null;
        }

        public void Refresh(UiState state)
        {
            if (stoneFrame != null)
            {
                bool lit = StoneOn || StoneLit;
                stoneFrame.color = lit ? Color.white : UiKit.Gold;
                stoneFrame.transform.GetChild(0).GetComponent<Image>().color = lit ? new Color(0.45f, 0.45f, 0.48f) : UiKit.PanelLight;
                stoneText.text = lit ? "Stone: on" : "Stone";
            }
            foreach (var s in slots)
            {
                string miss = Missing(s.row, state, catalog, out _);
                s.shade.enabled = miss != null;
                s.need.text = miss != null ? "need " + catalog.ItemName(miss) : "";
                for (int i = 0; i < s.costItems.Length; i++)
                    s.costNumbers[i].color = state.Pile(s.costItems[i]) >= Need(s.row, s.costItems[i]) ? UiKit.Text : UiKit.Bad;
                var fill = s.frame.transform.GetChild(0).GetComponent<Image>();
                fill.color = Active == s.row ? new Color(0.45f, 0.34f, 0.14f, 1f) : UiKit.PanelLight;
                s.frame.color = Active == s.row ? Color.white : UiKit.Gold;
            }

            // A closed drawer (phone) takes its tooltip with it.
            if (!Root.gameObject.activeInHierarchy) hovered = null;
            var tip = hovered ?? forcedTip;
            if (tip == null) { card.Hide(); return; }
            var words = new StringBuilder(tip.row.hint);
            foreach (var (ring, line) in tip.row.ringHints) if (ring <= catalog.maxRing) words.Append(' ').Append(line);
            string m = Missing(tip.row, state, catalog, out int shortBy);
            card.Show(tip.row, tip.row.label, words.ToString(), true, m != null ? "Not enough " + catalog.ItemName(m) + ": you have " + state.Pile(m) + ", need " + Need(tip.row, m) : null, UiKit.Bad);
            // Follow the bar's own scale (it shrinks to fit narrow screens) and stay on screen.
            float k = Root.localScale.x;
            float barLeft = -Root.sizeDelta.x / 2f;
            float x = (barLeft + tip.rect.anchoredPosition.x + ButtonW / 2f) * k;
            float half = ((RectTransform)Root.parent).rect.width / 2f - BuildingCard.Width / 2f - 4f;
            card.Root.anchoredPosition = new Vector2(Mathf.Clamp(x, -half, half), Root.anchoredPosition.y + Root.sizeDelta.y * k + 8f);
        }
    }
}
