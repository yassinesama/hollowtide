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
        RectTransform tooltip;
        Text tipTitle, tipBody, tipNeed;
        Image tipIcon;
        Slot hovered, forcedTip;
        public RectTransform Root { get; private set; }
        public BarRow Active { get; set; }

        // Removes the bar and its tooltip, so a new one can be built (the ring changed).
        public void Destroy()
        {
            Object.Destroy(Root.gameObject);
            Object.Destroy(tooltip.gameObject);
        }

        public BuildBar(Transform canvas, UiCatalog catalog, System.Action<BarRow> onPick)
        {
            this.catalog = catalog;
            this.onPick = onPick;

            // Width from the table: every button plus the gaps between groups.
            var groups = new List<string>();
            // Only the rows of the rings the game has opened; the others are absent, not greyed.
            System.Predicate<BarRow> shown = r => r.ring <= catalog.maxRing;
            foreach (var g in catalog.groups) if (catalog.rows.Exists(r => r.group == g && shown(r))) groups.Add(g);
            float width = 20f;
            foreach (var g in groups) width += catalog.rows.FindAll(r => r.group == g && shown(r)).Count * (ButtonW + Gap) - Gap + GroupGap;
            width -= GroupGap;
            width += 20f;

            var bar = UiKit.Framed("BuildBar", canvas, UiKit.Panel);
            bar.raycastTarget = true; // clicks on the bar never reach the world
            Root = bar.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(width, ButtonH + LabelH + 18f));

            float x = 10f;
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
            MakeTooltip(canvas);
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

            var name = UiKit.Label("name", frame.transform, row.label, 13, UiKit.Text, TextAnchor.MiddleCenter, true);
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
                var num = UiKit.Label("n", frame.transform, row.costIsPerMetre ? Rate(row, kv.Key) + "/m" : kv.Value.ToString(), 11, UiKit.Text, TextAnchor.MiddleLeft);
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

        void MakeTooltip(Transform canvas)
        {
            var tip = UiKit.Framed("Tooltip", canvas, UiKit.Panel);
            tooltip = tip.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(300, 92));
            tipTitle = UiKit.Label("title", tip.transform, "", 17, UiKit.Gold, TextAnchor.UpperLeft, true);
            tipTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(-20, 20));
            tipBody = UiKit.Label("body", tip.transform, "", 13, UiKit.Text, TextAnchor.UpperLeft);
            tipBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            tipBody.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -30), new Vector2(-62, 40));
            tipIcon = UiKit.Image("icon", tip.transform, Color.white);
            tipIcon.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -6), new Vector2(40, 40));
            tipNeed = UiKit.Label("need", tip.transform, "", 13, UiKit.Bad, TextAnchor.LowerLeft, true);
            tipNeed.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(10, 8), new Vector2(-20, 18));
            tooltip.gameObject.SetActive(false);
        }

        // For the screenshot run: show the tooltip of one button as if hovered.
        public void ForceTooltip(string kind) => forcedTip = slots.Find(s => s.row.kind == kind);

        static string Rate(BarRow row, string item) => row.Rate(item).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        // What the pile is short of for this row, or null when it can pay. A line needs one metre's worth.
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
            tooltip.gameObject.SetActive(tip != null);
            if (tip == null) return;
            tipTitle.text = tip.row.label;
            // The model's picture in the corner; nothing when there is no picture yet.
            var pic = tip.row.mode == PlaceMode.Dismantle ? null : UiIcons.Get(UiIcons.Group.Buildings, tip.row.kind);
            tipIcon.enabled = pic != null;
            if (pic != null) { tipIcon.sprite = pic; tipIcon.preserveAspect = true; }
            var sb = new StringBuilder(tip.row.hint);
            foreach (var (ring, line) in tip.row.ringHints) if (ring <= catalog.maxRing) sb.Append(' ').Append(line);
            if (tip.row.cost.Count > 0)
            {
                sb.Append("\nCost: ");
                int i = 0;
                foreach (var kv in tip.row.cost) { if (i++ > 0) sb.Append(", "); sb.Append(tip.row.costIsPerMetre ? Rate(tip.row, kv.Key) : kv.Value.ToString()).Append(' ').Append(catalog.ItemName(kv.Key)); }
                if (tip.row.costIsPerMetre) sb.Append(" per metre");
            }
            tipBody.text = sb.ToString();
            // Grow the tooltip with its text, so longer lines never spill out of the box.
            float bodyH = Mathf.Max(36f, tipBody.preferredHeight + 4f);
            tipBody.rectTransform.sizeDelta = new Vector2(-62, bodyH);   // clear of the picture in the corner
            tooltip.sizeDelta = new Vector2(300, 58 + bodyH);
            string m = Missing(tip.row, state, catalog, out int shortBy);
            tipNeed.text = m != null ? "Not enough " + catalog.ItemName(m) + ": you have " + state.Pile(m) + ", need " + Need(tip.row, m) : "";
            // Follow the bar's own scale (it shrinks to fit narrow screens) and stay on screen.
            float k = Root.localScale.x;
            float barLeft = -Root.sizeDelta.x / 2f;
            float x = (barLeft + tip.rect.anchoredPosition.x + ButtonW / 2f) * k;
            float half = ((RectTransform)Root.parent).rect.width / 2f - 156f;
            tooltip.anchoredPosition = new Vector2(Mathf.Clamp(x, -half, half), Root.anchoredPosition.y + Root.sizeDelta.y * k + 8f);
        }
    }
}
