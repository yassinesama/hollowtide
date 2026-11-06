using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The bottom bar: buttons built from the catalog table, grouped, each with an icon, a name and a
    // cost, on one line with a mouse and two bigger lines on a phone (BarLayout). A button greys out
    // and names the missing mineral when the pile cannot pay for it. Clicking one hands its row to the
    // placement tool. The Walls and the Towers each share one slot that shows one variant, with an
    // arrow or a hold for the list of all of them (BarFamilies).
    public class BuildBar
    {
        const float ButtonW = 74f, ButtonH = 80f, GroupGap = 16f, LabelH = 20f, LineGap = 6f;
        const float TouchScale = 1.3f;   // a thumb, not a pointer: about 96 by 104
        readonly float scale = 1f, gap = 4f;

        class Slot
        {
            public BarRow row;
            public RectTransform rect;
            public Image frame, shade;
            public Text need;
            public Image needBack;
            public Text[] costNumbers;
            public string[] costItems;
            public string[] family;       // null for a row with a button of its own
            public float heldSince = -1f;
            public bool ateClick;         // the hold opened the list, so this release picks nothing
        }

        readonly UiCatalog catalog;
        readonly List<Slot> slots = new List<Slot>();
        readonly BarMap<BarRow> map = new BarMap<BarRow>();
        readonly System.Action<BarRow> onPick;
        BuildingCard card;
        Slot hovered, forcedTip;
        BarRow forcedRow;
        public RectTransform Root { get; private set; }
        public BarRow Active { get; set; }

        // Removes the bar and its tooltip, so a new one can be built (the ring changed).
        public void Destroy()
        {
            Object.Destroy(Root.gameObject);
            Object.Destroy(card.Root.gameObject);
        }

        public BuildBar(Transform canvas, UiCatalog catalog, System.Action<BarRow> onPick, bool touch = false)
        {
            this.catalog = catalog;
            this.onPick = onPick;
            this.touch = touch;
            if (touch) { scale = TouchScale; gap = 8f; }
            float stepW = ButtonW * scale + gap, lineH = LabelH + 7f + ButtonH * scale;

            var groups = new List<string>();
            // Only the rows of the rings the game has opened; the others are absent, not greyed.
            System.Predicate<BarRow> shown = catalog.Shows;
            foreach (var g in catalog.groups) if (catalog.GroupSlots(g).Count > 0) groups.Add(g);
            var lines = BarLayout.Lines(groups, touch);

            // Width from the table: every button plus the gaps between groups, on the widest line.
            float width = 0f;
            foreach (var l in lines)
            {
                float w = 40f - GroupGap;
                foreach (var g in l) w += catalog.GroupSlots(g).Count * stepW - gap + GroupGap;
                width = Mathf.Max(width, w);
            }
            float height = lines.Count * lineH + (lines.Count - 1) * LineGap + 11f;

            var bar = UiKit.Framed("BuildBar", canvas, UiKit.Panel);
            bar.raycastTarget = true; // clicks on the bar never reach the world
            Root = bar.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(width, height));

            // One key per button, in bar order (BarKeys).
            var allShown = new List<BarRow>();
            foreach (var l in lines) foreach (var g in l) allShown.AddRange(catalog.GroupSlots(g));
            // Every variant carries its family's key, for when the slot turns to it.
            foreach (var r in catalog.rows) if (BarFamilies.Of(r.kind) != null && !allShown.Contains(r)) allShown.Add(r);
            BarKeys.Assign(allShown);

            float y = 0f;
            foreach (var l in lines)
            {
                float x = 10f;
                foreach (var g in l)
                {
                    var rows = catalog.GroupSlots(g);
                    float gw = rows.Count * stepW - gap;
                    var gl = UiKit.Label("group " + g, bar.transform, g, 13, UiKit.Gold, TextAnchor.MiddleLeft, true);
                    gl.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + 2, y - 3), new Vector2(gw, LabelH));
                    var line = UiKit.Image("group line", bar.transform, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.35f));
                    line.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y - LabelH - 2), new Vector2(gw, 1.5f));
                    foreach (var row in rows)
                    {
                        slots.Add(MakeButton(bar.transform, row, new Vector2(x, y - LabelH - 7)));
                        x += stepW;
                    }
                    x += GroupGap - gap;
                }
                y -= lineH + LineGap;
            }
            card = new BuildingCard(canvas, catalog, "Tooltip");
        }

        // index -1 adds a slot; otherwise the button replaces that slot's.
        Slot MakeButton(Transform parent, BarRow row, Vector2 topLeft, int index = -1)
        {
            var s = new Slot { row = row, family = BarFamilies.Of(row.kind) };
            var frame = UiKit.Framed(row.kind, parent, UiKit.PanelLight);
            frame.raycastTarget = true;
            s.frame = frame;
            s.rect = frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), topLeft, new Vector2(ButtonW, ButtonH));
            s.rect.localScale = new Vector3(scale, scale, 1f);
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            if (index < 0) { index = map.Count; map.Add(BarKeys.Corner(row), row); }
            else map.Set(index, BarKeys.Corner(row), row);
            int at = index;
            button.onClick.AddListener(() =>
            {
                if (s.ateClick) { s.ateClick = false; return; }
                CloseList();
                onPick(map.Click(at));
            });

            var icon = UiKit.Image("icon", frame.transform, row.icon);
            icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -5), new Vector2(32, 32));
            var iconEdge = icon.gameObject.AddComponent<Outline>();
            iconEdge.effectColor = new Color(0, 0, 0, 0.8f);
            if (row.mode != PlaceMode.Dismantle && row.mode != PlaceMode.Repair && row.mode != PlaceMode.Stamp) UiIcons.Apply(icon, UiIcons.Group.Buildings, row.kind, row.icon);
            if (row.mode == PlaceMode.Dismantle)
                UiKit.Label("x", icon.transform, "X", 22, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            if (row.mode == PlaceMode.Repair)
                UiKit.Label("plus", icon.transform, "+", 26, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            if (row.mode == PlaceMode.Stamp)
            {
                // Copy: two sheets, one over the other, drawn here like Take down's X.
                var centre = new Vector2(0.5f, 0.5f);
                UiKit.Image("copy back", icon.transform, new Color(1f, 1f, 1f, 0.55f)).rectTransform.Place(centre, centre, centre, new Vector2(-3, 3), new Vector2(15, 15));
                UiKit.Image("copy front", icon.transform, Color.white).rectTransform.Place(centre, centre, centre, new Vector2(3, -3), new Vector2(15, 15));
            }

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
            if (n == 0 && row.mode == PlaceMode.Dismantle)
            {
                var free = UiKit.Label("refund", frame.transform, "full refund", 10, UiKit.TextDim);
                free.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 13), new Vector2(0, 14));
            }

            s.shade = UiKit.Image("shade", frame.transform, new Color(0, 0, 0, 0.55f));
            s.shade.rectTransform.Fill(2f);
            // A dark strip behind the words: red on the icon could not be read.
            s.needBack = UiKit.Image("need back", frame.transform, new Color(0, 0, 0, 0.8f));
            s.needBack.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(-4, 16));
            s.need = UiKit.Label("need", frame.transform, "", 11, UiKit.Bad, TextAnchor.MiddleCenter, true);
            s.need.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(0, 16));

            bool hasList = s.family != null && catalog.ListRows(s.family).Count > 1;
            if (hasList)
            {
                float side = touch ? 30f : 18f;
                var arrow = UiKit.Button("variants", frame.transform, "^", touch ? 15 : 12, () => ToggleList(s));
                arrow.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-2, -2), new Vector2(side, side));
            }

            var trigger = frame.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => hovered = s);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (hovered == s) hovered = null; });
            trigger.triggers.Add(enter); trigger.triggers.Add(exit);
            if (hasList)
            {
                var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                down.callback.AddListener(_ => { s.ateClick = false; s.heldSince = Time.unscaledTime; });
                var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                up.callback.AddListener(_ => s.heldSince = -1f);
                trigger.triggers.Add(down); trigger.triggers.Add(up);
            }
            return s;
        }

        // The family's list, going up from its slot: every variant, the locked ones grey with their level.
        class ListEntry
        {
            public BarRow row;
            public Button button;
            public Image icon;
            public Text name, right;
        }

        const float HoldToOpen = 0.4f;
        readonly List<ListEntry> listEntries = new List<ListEntry>();
        RectTransform listRoot;
        Slot listFor;
        BarRow listHover;
        readonly bool touch;
        public bool ListOpen => listFor != null;

        public void CloseList()
        {
            listFor = null; listHover = null;
            if (listRoot != null) listRoot.gameObject.SetActive(false);
        }

        void ToggleList(Slot s) { if (listFor == s) CloseList(); else OpenList(s); }

        void OpenList(Slot s)
        {
            var rows = catalog.ListRows(s.family);
            if (rows.Count < 2) return;
            if (listRoot == null)
            {
                var back = UiKit.Framed("FamilyList", Root, UiKit.Panel);
                back.raycastTarget = true;
                listRoot = back.rectTransform;
            }
            listFor = s;
            float rowH = touch ? 52f : 34f, w = touch ? 280f : 230f;
            float x = Mathf.Clamp(s.rect.anchoredPosition.x, 4f, Root.sizeDelta.x - w - 4f);
            listRoot.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(x, 6f), new Vector2(w, rows.Count * rowH + 12f));
            for (int i = 0; i < rows.Count; i++)
            {
                if (i == listEntries.Count) listEntries.Add(MakeEntry());
                var e = listEntries[i];
                e.row = rows[i];
                e.button.gameObject.SetActive(true);
                e.button.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6f + i * rowH), new Vector2(-12, rowH - 4));
                e.name.text = rows[i].label;
            }
            for (int i = rows.Count; i < listEntries.Count; i++) { listEntries[i].row = null; listEntries[i].button.gameObject.SetActive(false); }
            listRoot.gameObject.SetActive(true);
        }

        ListEntry MakeEntry()
        {
            var e = new ListEntry();
            e.button = UiKit.Button("variant", listRoot, null, 13, null);
            e.button.onClick.AddListener(() => PickFromList(e.row));
            e.icon = UiKit.Image("icon", e.button.transform, Color.white);
            e.icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(5, 0), new Vector2(24, 24));
            int size = touch ? 15 : 13;
            e.name = UiKit.Label("name", e.button.transform, "", size, UiKit.Text, TextAnchor.MiddleLeft, true);
            e.name.rectTransform.Place(new Vector2(0, 0), new Vector2(0.6f, 1), new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(-34, 0));
            e.right = UiKit.Label("right", e.button.transform, "", size - 1, UiKit.TextDim, TextAnchor.MiddleRight);
            e.right.rectTransform.Place(new Vector2(0.6f, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(-6, 0));
            var trigger = e.button.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => listHover = e.row);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => { if (listHover == e.row) listHover = null; });
            trigger.triggers.Add(enter); trigger.triggers.Add(exit);
            return e;
        }

        // A pick closes the list, becomes the slot's variant and is the tool in hand.
        void PickFromList(BarRow row)
        {
            var family = BarFamilies.Of(row.kind);
            CloseList();
            catalog.familyPick[family[0]] = row.kind;
            if (Active != row) onPick(row);
        }

        // Locked: its level. Open: what it costs, or the need words as on the bar.
        void RefreshList(UiState state)
        {
            foreach (var e in listEntries)
            {
                if (e.row == null) continue;
                bool open = catalog.Unlocked(e.row.kind);
                e.button.interactable = open;
                UiIcons.Apply(e.icon, UiIcons.Group.Buildings, e.row.kind, e.row.icon);
                if (!open) e.icon.color = new Color(0.45f, 0.45f, 0.45f, 0.8f);
                e.name.color = !open ? UiKit.TextDim : e.row == listFor.row ? UiKit.Gold : UiKit.Text;
                string miss = open ? Missing(e.row, state, catalog, out _) : null;
                e.right.color = miss != null ? UiKit.Bad : UiKit.TextDim;
                e.right.text = !open ? "Level " + e.row.level : miss != null ? "need " + catalog.ItemName(miss) : CostWords(e.row);
            }
        }

        string CostWords(BarRow row)
        {
            var parts = new List<string>();
            foreach (var kv in row.cost) parts.Add((row.costIsPerMetre ? Rate(row, kv.Key) : kv.Value.ToString()) + " " + catalog.ItemName(kv.Key));
            return string.Join(", ", parts) + (row.costIsPerMetre ? " a tile" : "");
        }

        // The slot's button again, for another variant, in the same place.
        void Swap(int index, BarRow row)
        {
            var old = slots[index];
            var s = MakeButton(old.rect.parent, row, old.rect.anchoredPosition, index);
            slots[index] = s;
            if (hovered == old) hovered = s;
            if (forcedTip == old) forcedTip = s;
            if (listFor == old) CloseList();
            Object.Destroy(old.rect.gameObject);
        }

        // The slot that holds this kind, under any of its variants.
        Slot SlotOf(string kind) => slots.Find(x => x.row.kind == kind || (x.family != null && System.Array.IndexOf(x.family, kind) >= 0));

        // For the screenshot run: the list of the slot holding this kind.
        public void ShowList(string kind) { var s = SlotOf(kind); if (s != null) OpenList(s); }

        // The tool in hand is the family's last used; a slot follows what its family now shows.
        void FollowFamilies()
        {
            var inHand = Active != null ? BarFamilies.Of(Active.kind) : null;
            if (inHand != null && catalog.Unlocked(Active.kind)) catalog.familyPick[inHand[0]] = Active.kind;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.family == null) continue;
                var want = catalog.SlotRow(s.family);
                if (want != null && want != s.row) Swap(i, want);
            }
        }

        // A hold opens the list as the arrow does; a tap anywhere else closes it.
        void WatchList()
        {
            foreach (var s in slots)
                if (s.heldSince >= 0f && Time.unscaledTime - s.heldSince >= HoldToOpen)
                {
                    s.heldSince = -1f;
                    s.ateClick = true;
                    OpenList(s);
                }
            if (listFor == null) return;
            if (!Root.gameObject.activeInHierarchy) { CloseList(); return; }
            if (!Input.GetMouseButtonDown(0)) return;
            var at = (Vector2)Input.mousePosition;
            if (!RectTransformUtility.RectangleContainsScreenPoint(listRoot, at, null) && !RectTransformUtility.RectangleContainsScreenPoint(listFor.rect, at, null)) CloseList();
        }

        public bool Empty => slots.Count == 0;

        // Where a kind's button is on the screen, for the tutorial's arrow; null when it is not on the bar.
        public Vector2? ButtonOnScreen(string kind)
        {
            var s = SlotOf(kind);
            if (s == null || !Root.gameObject.activeInHierarchy) return null;
            return (Vector2)s.rect.position;
        }

        // The row whose key was pressed this frame, or null (BarKeyMap says what picks when).
        public BarRow KeyPressed(bool buildMode)
        {
            foreach (var s in slots)
            {
                var r = s.row;
                var code = r.towerDigit > 0 ? KeyCode.Alpha0 + r.towerDigit : r.keyCode;
                if (code == KeyCode.None || !Input.GetKeyDown(code)) continue;
                var hit = map.Press(BarKeys.Corner(r), buildMode);
                if (hit == null) continue;
                if (s.family == null) return hit;
                return catalog.Row(BarFamilies.KeyPick(s.family, catalog.Unlocked, r.kind, Active?.kind));
            }
            return null;
        }

        // For the screenshot run: show the tooltip of one button as if hovered.
        public void ForceTooltip(string kind) { forcedTip = kind != null ? SlotOf(kind) : null; forcedRow = kind != null ? catalog.Row(kind) : null; }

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
            FollowFamilies();
            WatchList();
            if (listFor != null) RefreshList(state);
            foreach (var s in slots)
            {
                string miss = Missing(s.row, state, catalog, out _);
                s.shade.enabled = miss != null;
                s.need.text = miss != null ? "need " + catalog.ItemName(miss) : "";
                s.needBack.enabled = miss != null;
                for (int i = 0; i < s.costItems.Length; i++)
                    s.costNumbers[i].color = state.Pile(s.costItems[i]) >= Need(s.row, s.costItems[i]) ? UiKit.Text : UiKit.Bad;
                var fill = s.frame.transform.GetChild(0).GetComponent<Image>();
                fill.color = Active == s.row ? new Color(0.45f, 0.34f, 0.14f, 1f) : UiKit.PanelLight;
                s.frame.color = Active == s.row ? Color.white : UiKit.Gold;
            }

            // A closed drawer (phone) takes its tooltip with it.
            if (!Root.gameObject.activeInHierarchy) hovered = null;
            var tip = hovered ?? forcedTip;
            // With the list open the card follows the list's rows and stays beside it.
            var tipRow = listFor != null ? listHover : hovered != null ? hovered.row : forcedRow ?? forcedTip?.row;
            if (tipRow == null) { card.Hide(); return; }
            var words = new StringBuilder(tipRow.hint);
            foreach (var (ring, line) in tipRow.ringHints) if (ring <= catalog.maxRing) words.Append(' ').Append(line);
            string m = Missing(tipRow, state, catalog, out int shortBy);
            card.Show(tipRow, tipRow.label, words.ToString(), true, m != null ? "Not enough " + catalog.ItemName(m) + ": you have " + state.Pile(m) + ", need " + Need(tipRow, m) : null, UiKit.Bad);
            // Follow the bar's own scale (it shrinks to fit narrow screens) and stay on screen.
            float k = Root.localScale.x;
            float barLeft = -Root.sizeDelta.x / 2f;
            float half = ((RectTransform)Root.parent).rect.width / 2f - BuildingCard.Width / 2f - 4f;
            float x = 0f;
            if (listFor != null)
            {
                float left = barLeft + listRoot.anchoredPosition.x, gapped = BuildingCard.Width / 2f + 8f;
                x = (left + listRoot.sizeDelta.x + gapped) * k;
                if (x > half) x = (left - gapped) * k;
            }
            else x = (barLeft + tip.rect.anchoredPosition.x + ButtonW * scale / 2f) * k;
            card.Root.anchoredPosition = new Vector2(Mathf.Clamp(x, -half, half), Root.anchoredPosition.y + Root.sizeDelta.y * k + 8f);
        }
    }
}
