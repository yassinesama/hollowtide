using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The bottom bar: one button per group, showing the member last used (Yassine, 7 Nov). A click opens
    // the group's list going up: each member is its picture and name, grey while locked. No price is written on
    // a tile or a line (19 Nov, Yassine: "just show them and hovering will tell how much resources we need"): the
    // hover card gives the price as have/need and what is missing. A group with nothing unlocked keeps its button, greyed. Another group swaps the list; the open group or a pick
    // closes it. On a phone it is the same bar, bigger, inside the Build drawer.
    public class BuildBar
    {
        const float ButtonW = 74f, ButtonH = 72f, EdgeX = 10f, EdgeY = 7f;
        const float TouchScale = 1.3f;   // a thumb, not a pointer: about 96 by 94
        readonly float scale = 1f, gap = 4f;

        class Slot
        {
            public string group;
            public BarRow row;            // the member the button shows; null when the group has none to show
            public bool open;             // that member is unlocked; if not, the button is grey
            public KeyCode keyCode;
            public RectTransform rect;
            public Image frame, edge;
            public float x;                 // where it sits; a hovered or held tile lifts above it (18 Nov)
            public Image icon;
            public Color iconColor;         // its own colour, back when it can pay
            public UiLook.Tile need;        // the first material its row cannot pay, on the tile's corner (19 Nov)
            public bool allShort;           // every unlocked member is short: the whole group greys
            public bool shortNow;           // the member it shows cannot be paid now: the whole tile greys (19 Nov, Yassine)
            public Text name;
            public Text count;              // "2/4" for a kind with a cap (rules 109), empty without one
            public Image countBack;         // its dark plate, shown only with a count
        }

        // A kind with a cap (rules 109, State.BuildCap): its "have/cap" on the button, red at the cap. The button stays live (23 Nov,
        // camp-cap: not a dead grey button): picking it up shows a red ghost with "4/4", and a click places nothing (PlacementTool).
        static bool Full(UiState s, string kind) => s != null && kind != null && s.buildCaps.TryGetValue(kind, out var c) && c.Full;
        static string CapCount(UiState s, string kind) => s != null && kind != null && s.buildCaps.TryGetValue(kind, out var c) ? ReasonWords.CapCount(c.have, c.cap) : "";

        // Prices gate the start by material (19 Nov, Yassine: "the rest will be greyed because no planks yet"): a member whose
        // price the pile cannot pay is greyed, with the picture of the first missing material on its corner; pressing it says
        // what is missing and picks nothing; it lights up the moment the pile can pay. OnShort says the words (HollowtideUI).
        public static System.Action<string> OnShort;
        // The kinds a level just brought, glowing NewSeconds from when they came (static: the bar is built again on a level change).
        public static readonly HashSet<string> NewKinds = new HashSet<string>();
        static HashSet<string> lastShown;
        static int lastLevel;
        static float newSince = -1f;
        const float NewSeconds = 6f;
        bool NewGlow(string kind) => NewKinds.Contains(kind) && newSince >= 0f && Time.unscaledTime - newSince < NewSeconds;
        public bool NewShown => newSince >= 0f && Time.unscaledTime - newSince < NewSeconds && NewKinds.Count > 0;   // shots
        // 19 Nov, Yassine ("the look of the things you can't build should be clear, gray the whole thing, not just red text"): what the pile
        // cannot pay is grey all over, its picture, its name and its tile; what can be built keeps its normal colours.
        // 25 Nov (cosmetic-screens, Yassine: "the icon of building isn't showing when not enough resources, always showing"): the old tint
        // (0.34 grey) multiplied the picture to near black, under its black outline: it read as a missing icon. Now a soft dim: the picture
        // stays plain to see, a little greyer and fainter than a building he can pay; the missing material shows on its corner.
        static readonly Color ShortIcon = new Color(0.66f, 0.66f, 0.68f, 0.85f);
        float shortCheckedAt = -1f;

        static UiLook.Tile NeedTile(Transform parent, float size, Vector2 anchor, Vector2 at)
        {
            var t = UiLook.MakeTile(parent, size);
            t.rect.Place(anchor, anchor, new Vector2(0.5f, 0.5f), at, new Vector2(size, size));
            t.rect.gameObject.SetActive(false);
            return t;
        }

        void ShowNeed(UiLook.Tile t, string item)
        {
            bool on = item != null;
            if (t.rect.gameObject.activeSelf != on) t.rect.gameObject.SetActive(on);
            if (on) UiIcons.Apply(t.pic, UiIcons.Group.Items, item, catalog.ItemColor(item));
        }

        // What pressing a short member says: "Needs 3 more planks".
        string ShortWords(BarRow row, string item, int shortBy) =>
            "Needs " + (shortBy > 0 ? shortBy + " more " : "") + catalog.ItemName(item) + " for the " + row.label.ToLowerInvariant();

        // Every quarter second: which groups have every unlocked member short, and each button's first missing material.
        void RefreshShort(UiState state)
        {
            if (Time.unscaledTime - shortCheckedAt < 0.25f) return;
            shortCheckedAt = Time.unscaledTime;
            foreach (var s in slots)
            {
                bool anyOpen = false, anyPays = false;
                foreach (var r in catalog.Members(s.group))
                {
                    if (IsTool(r) || !catalog.Unlocked(r.kind)) continue;
                    anyOpen = true;
                    if (Missing(r, state, catalog, out _) == null) { anyPays = true; break; }
                }
                s.allShort = anyOpen && !anyPays;
                string miss = s.open && s.row != null && !IsTool(s.row) ? Missing(s.row, state, catalog, out _) : null;
                if (s.need != null) ShowNeed(s.need, miss);
                if (s.icon != null && s.row != null && s.open && !IsTool(s.row)) s.icon.color = miss != null ? ShortIcon : s.iconColor;
                s.shortNow = miss != null;
                if (s.name != null && s.open) s.name.color = miss != null ? UiKit.TextDim : UiKit.Text;
                if (s.count != null)
                {
                    s.count.text = s.open && s.row != null ? CapCount(state, s.row.kind) : "";
                    s.count.color = s.row != null && Full(state, s.row.kind) ? UiKit.Bad : UiKit.Gold;
                    bool shows = s.count.text.Length > 0;
                    if (s.countBack.gameObject.activeSelf != shows) s.countBack.gameObject.SetActive(shows);
                }
            }
        }
        // A member the pile cannot pay, picked by a click or a key (19 Nov, design: one behaviour): nothing in hand, the one line of
        // what is missing and the refusal sound. True when it refused.
        public bool RefuseShort(BarRow row)
        {
            if (row == null || IsTool(row) || lastState == null || !catalog.Unlocked(row.kind)) return false;
            string miss = Missing(row, lastState, catalog, out int shortBy);
            if (miss == null) return false;
            OnShort?.Invoke(ShortWords(row, miss, shortBy));
            return true;
        }

        public bool GroupGreyed(string group) => slots.Exists(x => x.group == group && x.allShort);   // shots
        public string CountOn(string group) => slots.Find(x => x.group == group)?.count?.text ?? "";   // shots: "4/4"
        public string NeedOn(string group) { var s = slots.Find(x => x.group == group); return s != null && s.need != null && s.need.rect.gameObject.activeSelf ? s.need.pic.sprite?.name : null; }   // shots

        readonly UiCatalog catalog;
        readonly List<Slot> slots = new List<Slot>();
        readonly System.Action<BarRow> onPick;
        readonly bool touch;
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
            float stepW = ButtonW * scale + gap;

            // Every group keeps its button; First Night's steps show just what they name.
            // A group with nothing unlocked is not shown (19 Nov, Yassine), nor one a tutorial step leaves out.
            var groups = new List<string>();
            foreach (var g in catalog.groups) if (catalog.ShownRow(g) != null) groups.Add(g);

            // What just came in with a level (19 Nov): its group button and its list line glow a few seconds, so he notices it.
            var shown = new HashSet<string>();
            foreach (var g in groups) foreach (var r in catalog.Members(g)) shown.Add(r.kind);
            if (lastShown != null && lastShown.Count > 0 && shown.Count > lastShown.Count && catalog.coreLevel > lastLevel)
                foreach (var k in shown) if (!lastShown.Contains(k)) NewKinds.Add(k);
            if (catalog.coreLevel < lastLevel) NewKinds.Clear();   // a new run
            if (NewKinds.Count > 0 && newSince < 0f) newSince = Time.unscaledTime;
            lastShown = shown; lastLevel = catalog.coreLevel;

            // The bar floats (18 Nov, Yassine: "the menu at the bottom floating"): no plate, separate tiles over the ground.
            var bar = UiKit.Image("BuildBar", canvas, new Color(0, 0, 0, 0));
            bar.raycastTarget = true; // clicks on the bar never reach the world
            float width = groups.Count * stepW - gap + 2f * EdgeX;
            Root = bar.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(width, ButtonH * scale + 2f * EdgeY));

            BarKeys.Assign(catalog.rows);

            float x = EdgeX;
            foreach (var g in groups)
            {
                slots.Add(MakeButton(bar.transform, g, catalog.ButtonRow(g), new Vector2(x, -EdgeY)));
                x += stepW;
            }
            card = new BuildingCard(canvas, catalog, "Tooltip");
        }

        Slot MakeButton(Transform parent, string group, BarRow row, Vector2 topLeft)
        {
            var s = new Slot { group = group, row = row, open = row != null && catalog.Unlocked(row.kind) };
            // A rounded dark tile (UiLook), its edge lit gold while held.
            var frame = UiLook.Round(group, parent, UiLook.TileFill);
            frame.raycastTarget = true;
            s.frame = frame;
            s.edge = UiLook.Round("edge", frame.transform, UiLook.TileEdge, true);
            s.edge.rectTransform.Fill();
            s.x = topLeft.x;
            s.rect = frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), topLeft, new Vector2(ButtonW, ButtonH));
            s.rect.localScale = new Vector3(scale, scale, 1f);
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.onClick.AddListener(() => ToggleList(s));

            var icon = UiKit.Image("icon", frame.transform, row != null ? row.icon : LockedIcon);
            icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(46, 46));
            icon.preserveAspect = true;
            var iconEdge = icon.gameObject.AddComponent<Outline>();
            iconEdge.effectColor = new Color(0, 0, 0, 0.8f);
            if (row != null && !IsTool(row)) UiIcons.Apply(icon, UiIcons.Group.Buildings, row.kind, row.icon);
            if (row != null) DrawToolMark(icon, row);
            if (!s.open) icon.color = LockedIcon;
            s.icon = icon; s.iconColor = icon.color;
            s.need = NeedTile(frame.transform, 22f, new Vector2(1, 1), new Vector2(-9, -9));

            var name = UiLook.Label("name", frame.transform, group, 12, s.open ? UiKit.Text : UiKit.TextDim, TextAnchor.MiddleCenter);
            s.name = name;
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 9;
            name.resizeTextMaxSize = 12;
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(-4, 16));
            // The cap count on the icon's lower right corner, as the material it lacks sits on its upper right: bold on a dark plate like
            // the group's number (23 Nov, shift-audit: small red on brown was faint at full screen).
            s.countBack = UiLook.Round("count back", frame.transform, UiLook.InkDeep);
            s.countBack.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-3, -30), new Vector2(34, 18));
            s.count = UiLook.Label("count", s.countBack.transform, "", 13, UiKit.Gold, TextAnchor.MiddleCenter, true);
            s.count.rectTransform.Fill();
            s.count.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            s.countBack.gameObject.SetActive(false);

            // The group's number in the icon's top left corner.
            string key = BarGroups.KeyOf(group);
            if (key != null)
            {
                s.keyCode = KeyCode.Alpha0 + (key[0] - '0');
                var kb = UiLook.Round("key", frame.transform, UiLook.InkDeep);
                var kt = UiLook.Label("k", kb.transform, key, 12, UiKit.Gold, TextAnchor.MiddleCenter, true);
                kb.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(4, -4), new Vector2(18, 18));
                kt.rectTransform.Fill();
            }

            UiKit.OnHover(frame.gameObject, () => hovered = s, () => { if (hovered == s) hovered = null; });
            return s;
        }

        static readonly Color LockedIcon = new Color(0.45f, 0.45f, 0.45f, 0.8f);

        // Take down, Repair, Upgrade belts and Copy have no building picture: their mark is drawn on a plain colour.
        static bool IsTool(BarRow row) => row.IsTool;

        static void DrawToolMark(Image icon, BarRow row)
        {
            if (row.mode == PlaceMode.Dismantle)
                UiKit.Label("x", icon.transform, "X", 22, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            if (row.mode == PlaceMode.Repair)
                UiKit.Label("plus", icon.transform, "+", 26, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            if (row.mode == PlaceMode.UpgradeBelts)
                UiKit.Label("up", icon.transform, "^", 24, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            if (row.mode == PlaceMode.Stamp)
            {
                // Copy: two sheets, one over the other.
                var centre = new Vector2(0.5f, 0.5f);
                UiKit.Image("copy back", icon.transform, new Color(1f, 1f, 1f, 0.55f)).rectTransform.Place(centre, centre, centre, new Vector2(-3, 3), new Vector2(15, 15));
                UiKit.Image("copy front", icon.transform, Color.white).rectTransform.Place(centre, centre, centre, new Vector2(3, -3), new Vector2(15, 15));
            }
        }

        // The group's list, going up from its button.
        class ListEntry
        {
            public BarRow row;
            public Button button;
            public Image icon, keyBack;
            public Text name, key;
            public UiLook.Tile need;
        }

        readonly List<ListEntry> listEntries = new List<ListEntry>();
        RectTransform listRoot;
        Slot listFor;
        bool listByKey;       // a group key opened it: it lives as long as that group's tool is in hand
        BarRow listHover;
        public bool ListOpen => listFor != null;
        bool chordOpen;       // a group number opened the list: the next number picks its item (16 Nov)
        public bool ChordOpen => chordOpen && listFor != null;   // shots

        public void CloseList()
        {
            listFor = null; listHover = null; listByKey = false; chordOpen = false;
            if (listRoot != null) listRoot.gameObject.SetActive(false);
        }

        void ToggleList(Slot s)
        {
            if (listFor == s) CloseList();
            else if (s.row != null) { OpenList(s); listByKey = false; }
        }

        void OpenList(Slot s)
        {
            var rows = catalog.Members(s.group);
            if (listRoot == null)
            {
                var back = UiKit.Framed("GroupList", Root, UiKit.Panel);
                back.raycastTarget = true;
                listRoot = back.rectTransform;
            }
            listFor = s;
            float rowH = touch ? 66f : 54f, w = touch ? 300f : 250f;   // 1 Dec (his ask): a big square picture per row, like a card's item picture
            // Above its own button, in the bar's own units: the screen's edges as seen from the bar's left end.
            float k = Root.localScale.x, centre = Root.sizeDelta.x / 2f, half = ((RectTransform)Root.parent).rect.width / (2f * k);
            float x = BarGroups.ListLeft(s.rect.anchoredPosition.x + ButtonW * scale / 2f, w, centre - half, centre + half);
            listRoot.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(x, 6f), new Vector2(w, rows.Count * rowH + 12f));
            for (int i = 0; i < rows.Count; i++)
            {
                if (i == listEntries.Count) listEntries.Add(MakeEntry());
                var e = listEntries[i];
                e.button.gameObject.SetActive(true);
                e.button.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6f + i * rowH), new Vector2(-12, rowH - 4));
                if (e.row != rows[i]) ShowInEntry(e, rows[i]);
            }
            for (int i = rows.Count; i < listEntries.Count; i++) { listEntries[i].row = null; listEntries[i].button.gameObject.SetActive(false); }
            listRoot.gameObject.SetActive(true);
            // Its pictures and counts at once (23 Nov, buildcap shot: a list opened after this frame's Refresh showed a blank white icon).
            if (lastState != null) RefreshList(lastState);
        }

        float ListIcon => touch ? 56f : 44f;

        ListEntry MakeEntry()
        {
            var e = new ListEntry();
            e.button = UiKit.Button("member", listRoot, null, 13, null);
            e.button.onClick.AddListener(() => PickFromList(e.row));
            e.icon = UiKit.Image("icon", e.button.transform, Color.white);
            e.icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(5, 0), new Vector2(ListIcon, ListIcon));
            int size = touch ? 15 : 13;
            e.name = UiKit.Label("name", e.button.transform, "", size, UiKit.Text, TextAnchor.MiddleLeft, true);
            e.name.supportRichText = true;
            e.name.horizontalOverflow = HorizontalWrapMode.Wrap;
            e.name.resizeTextForBestFit = true;
            e.name.resizeTextMinSize = size - 3;
            e.name.resizeTextMaxSize = size;
            e.name.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(ListIcon + 12, 0), new Vector2(-ListIcon - 18, 0));
            // The member's own letter, on the corner of its icon as the group's number is on the bar.
            e.need = NeedTile(e.button.transform, 18f, new Vector2(0, 0.5f), new Vector2(ListIcon + 6, -ListIcon / 2f + 5));
            e.keyBack = UiKit.Image("key", e.button.transform, new Color(0, 0, 0, 0.7f));
            e.key = UiKit.Label("k", e.keyBack.transform, "", 9, new Color(1f, 0.83f, 0.3f), TextAnchor.MiddleCenter, true);
            e.key.rectTransform.Fill();
            UiKit.OnHover(e.button.gameObject, () => listHover = e.row, () => { if (listHover == e.row) listHover = null; });
            return e;
        }

        void ShowInEntry(ListEntry e, BarRow row)
        {
            e.row = row;
            e.name.text = BarKeys.Highlighted(row);
            for (int i = e.icon.transform.childCount - 1; i >= 0; i--) Object.Destroy(e.icon.transform.GetChild(i).gameObject);
            e.icon.sprite = null;
            DrawToolMark(e.icon, row);
            // Its second number (16 Nov): its place in the group, the same locked or not.
            int n = BarGroups.ItemNumber(catalog.ChordKinds(row.group), row.kind);
            string key = n > 0 ? n.ToString() : BarKeys.Corner(row);
            e.keyBack.gameObject.SetActive(key.Length > 0);
            e.key.text = key;
            e.keyBack.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(2, -1), new Vector2(Mathf.Max(12f, e.key.preferredWidth + 4f), 12));
        }

        // A pick closes the list and is the tool in hand.
        void PickFromList(BarRow row)
        {
            if (RefuseShort(row)) return;   // greyed: says what is missing, picks nothing
            CloseList();
            if (Active != row) onPick(row);
        }

        // Locked: grey. Short of something: grey too, picture and name; the hover card says what is missing. No price text.

        void RefreshList(UiState state)
        {
            foreach (var e in listEntries)
            {
                if (e.row == null) continue;
                bool open = catalog.Unlocked(e.row.kind);
                e.button.interactable = open;
                if (IsTool(e.row)) e.icon.color = e.row.icon;
                else UiIcons.Apply(e.icon, UiIcons.Group.Buildings, e.row.kind, e.row.icon);
                if (!open) e.icon.color = LockedIcon;
                string miss = open && !IsTool(e.row) ? Missing(e.row, state, catalog, out _) : null;
                if (miss != null) e.icon.color = ShortIcon;
                ShowNeed(e.need, miss);
                e.name.color = !open ? UiKit.TextDim : e.row == (Active ?? listFor.row) ? UiKit.Gold : NewGlow(e.row.kind) ? Color.Lerp(UiKit.Gold, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : miss != null ? UiKit.TextDim : UiKit.Text;
                string count = open ? CapCount(state, e.row.kind) : "";
                if (count.Length > 0 && Full(state, e.row.kind)) count = "<color=#" + ColorUtility.ToHtmlStringRGB(UiKit.Bad) + ">" + count + "</color>";
                string words = BarKeys.Highlighted(e.row) + (count.Length > 0 ? "  " + count : "");
                if (e.name.text != words) e.name.text = words;
            }
        }

        // The group's button again, for another member, in the same place. An open list stays open.
        void Swap(int index, BarRow row)
        {
            var old = slots[index];
            var s = MakeButton(old.rect.parent, old.group, row, old.rect.anchoredPosition);
            slots[index] = s;
            if (hovered == old) hovered = s;
            if (forcedTip == old) forcedTip = s;
            if (listFor == old) listFor = s;
            Object.Destroy(old.rect.gameObject);
        }

        // The button of the group this kind belongs to.
        Slot SlotOf(string kind)
        {
            var row = catalog.Row(kind);
            return row == null ? null : slots.Find(x => x.group == row.group);
        }

        // For the screenshot run: the list of the group holding this kind.
        public void ShowList(string kind) { var s = SlotOf(kind); if (s != null && s.row != null) { OpenList(s); listByKey = false; } }

        // A button shows the tool in hand while it is in hand, else what its group last placed. Putting a
        // tool down without placing it leaves the group as it was.
        void FollowGroups()
        {
            if (listByKey && listFor != null && (Active == null || Active.group != listFor.group)) CloseList();
            for (int i = 0; i < slots.Count; i++)
            {
                var want = Active != null && Active.group == slots[i].group && catalog.Unlocked(Active.kind) ? Active : catalog.ButtonRow(slots[i].group);
                if (want != null && want != slots[i].row) Swap(i, want);
            }
        }

        // For the screenshot run: what a group's button shows now.
        public string ShownKind(string group) => slots.Find(x => x.group == group)?.row?.kind;

        // A tap anywhere else closes the list; on the map that tap also places what is in hand.
        void WatchList()
        {
            if (listFor == null) return;
            if (!Root.gameObject.activeInHierarchy) { CloseList(); return; }
            if (Input.GetMouseButtonDown(1)) { CloseList(); return; }   // right click closes an open group (16 Nov)
            if (!Input.GetMouseButtonDown(0)) return;
            var at = (Vector2)Input.mousePosition;
            if (!RectTransformUtility.RectangleContainsScreenPoint(listRoot, at, null) && !RectTransformUtility.RectangleContainsScreenPoint(listFor.rect, at, null)) CloseList();
        }

        public bool Empty => slots.Count == 0;

        // The kind's button itself (its line in the open list, else its group's button), for the spotlight's
        // frame: the frame is drawn from this rect, so it sits on the button at every resolution and scale.
        public RectTransform ButtonRect(string kind)
        {
            if (!Root.gameObject.activeInHierarchy) return null;
            if (listFor != null)
            {
                var e = listEntries.Find(x => x.row != null && x.row.kind == kind);
                if (e != null) return (RectTransform)e.button.transform;
            }
            var s = SlotOf(kind);
            return s != null ? s.rect : null;
        }

        // Where a kind's button is on the screen, for the tutorial's arrow: its line in the open list,
        // else its group's button; null when it is not on the bar.
        // The middle of the button's own rect (12 Nov sweep: its pivot is not its middle).
        public Vector2? ButtonOnScreen(string kind)
        {
            var rt = ButtonRect(kind);
            return rt != null ? Spotlight.ScreenRect(rt).center : (Vector2?)null;
        }

        // The row a key picked this frame, or null. A group's number opens its list and gives what it
        // shows, or with that group in hand the next unlocked member; a letter gives its own row.
        public BarRow KeyPressed(bool buildMode)
        {
            foreach (var s in slots)
                if (UiKeys.Down(s.keyCode) && BarKeyMap.Picks(BarGroups.KeyOf(s.group), buildMode)) return NumberKey(int.Parse(BarGroups.KeyOf(s.group)));
            foreach (var r in catalog.rows)
                if (r.keyCode != KeyCode.None && (UiKeys.Down(r.keyCode) || (r.mode == PlaceMode.Dismantle && UiKeys.Down(KeyCode.Backspace))) && catalog.Shows(r)) { CloseList(); return r; }
            return null;
        }

        // A number key (16 Nov, Yassine: "1 and then 1, I get the belt, 1 and then 2, I get the junction"). With a group open by
        // its number, the number picks that item (a locked one picks nothing, the list stays); a number the open group has no
        // item for opens that number's group instead. With none open, the number opens its group, and a group of one item
        // picks it at once. Escape or right click closes the open group.
        public BarRow NumberKey(int n)
        {
            if (chordOpen && listFor != null)
            {
                var kind = BarGroups.SecondPick(catalog.ChordKinds(listFor.group), n, k => catalog.Unlocked(k) && catalog.Row(k) != null && catalog.Shows(catalog.Row(k)), out bool exists);
                if (exists)
                {
                    if (kind == null) return null;
                    CloseList();
                    return catalog.Row(kind);
                }
            }
            var s = slots.Find(x => BarGroups.KeyOf(x.group) == n.ToString());
            if (s == null || s.row == null) return null;
            var members = catalog.ChordKinds(s.group);
            if (members.Count == 1) { CloseList(); return catalog.Unlocked(members[0]) ? catalog.Row(members[0]) : null; }
            OpenList(s);
            listByKey = false;
            chordOpen = true;
            return null;
        }

        BarRow PressGroup(Slot s)
        {
            if (s.row == null) return null;
            OpenList(s);
            // A grey group shows its list and gives nothing; with no tool in hand it closes like a clicked one.
            listByKey = s.open;
            if (!s.open) return null;
            return catalog.Row(BarGroups.KeyPick(catalog.MemberKinds(s.group), catalog.Unlocked, s.row.kind, Active?.kind));
        }

        // For the screenshot run: a press of this group's key.
        public BarRow PressGroup(string group) { var s = slots.Find(x => x.group == group); return s != null ? PressGroup(s) : null; }

        // For the screenshot run: show the tooltip of one member on its group's button, as if hovered.
        public void ForceTooltip(string kind) { forcedTip = kind != null ? SlotOf(kind) : null; forcedRow = kind != null ? catalog.Row(kind) : null; }

        // What the pile is short of for this row, or null when it can pay. A line needs one tile's worth.
        static int Need(BarRow row, string item) => row.costIsPerMetre ? Mathf.Max(1, row.LineCost(item, 1f)) : row.cost[item];

        // What the pile is short of for this row, or null when it can pay.
        // The sim's bill when the game gives it (12 Nov sweep): set by HollowtideUI from IUiGame.TryBill.
        public static System.Func<string, (bool known, string shortItem, int shortBy)> SimBill;
        // The row in hand whose ghost stands on a ramp, with its slope line ("On a slope: +8 stone"); set by the UI each frame
        // from the placement tool, null on the flat (rules c67de2c5). Its card adds the line, no red.
        public static (string kind, string line) SlopeNote;

        public static string Missing(BarRow row, UiState state, UiCatalog catalog, out int shortBy)
        {
            shortBy = 0;
            if (state != null && state.endlessPile) return null;   // an endless pile (the Range) is never short (19 Nov)
            if (!row.costIsPerMetre && SimBill != null)
            {
                var b = SimBill(row.kind);
                if (b.known) { shortBy = b.shortBy; return b.shortItem; }
            }
            // Blocks stand in for stone (WoodPay): short only when both fall short.
            shortBy = 0;
            var need = new Dictionary<string, double>();
            foreach (var kv in row.cost) need[kv.Key] = Need(row, kv.Key);
            var item = WoodPay.FirstShort(need, state.Pile);
            if (item != null) shortBy = Mathf.CeilToInt((float)WoodPay.ShortBy(need, state.Pile, item));
            return item;
        }

        UiState lastState;

        public void Refresh(UiState state)
        {
            lastState = state;
            FollowGroups();
            RefreshShort(state);
            WatchList();
            if (listFor != null) RefreshList(state);
            foreach (var s in slots)
            {
                bool lit = listFor == s || (Active != null && Active.group == s.group);
                bool up = lit || hovered == s;
                bool grey = !s.open || s.allShort || s.shortNow;
                bool fresh = false;
                foreach (var r in catalog.Members(s.group)) if (NewGlow(r.kind)) { fresh = true; break; }
                s.frame.color = lit ? new Color(0.26f, 0.21f, 0.15f, 1f) : !grey ? UiLook.TileFill : new Color(0.12f, 0.115f, 0.13f, 0.9f);
                s.edge.color = lit ? UiKit.Gold : fresh ? Color.Lerp(UiKit.Gold, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : hovered == s ? UiLook.Line : s.open && !grey ? UiLook.TileEdge : new Color(0.22f, 0.21f, 0.23f);
                if (!fresh && newSince >= 0f && Time.unscaledTime - newSince >= NewSeconds) { NewKinds.Clear(); newSince = -1f; }
                s.rect.anchoredPosition = new Vector2(s.x, -EdgeY + (up ? 8f : 0f));
            }

            // A closed drawer (phone) takes its tooltip with it.
            if (!Root.gameObject.activeInHierarchy) hovered = null;
            var tip = hovered ?? forcedTip;
            // With the list open the card follows the list's rows and stays beside it.
            var tipRow = listFor != null ? listHover ?? forcedRow : hovered != null ? hovered.row : forcedRow ?? forcedTip?.row;
            if (tipRow == null) { card.Hide(); return; }
            var words = new StringBuilder(AboutPlan.Summary(tipRow.hint));
            foreach (var (ring, line) in tipRow.ringHints) if (ring <= catalog.maxRing) words.Append(' ').Append(line);
            string builds = ReasonWords.BuildTime(tipRow.buildSeconds);
            if (builds.Length > 0) words.Append(' ').Append(builds).Append('.');
            if (SlopeNote.line != null && SlopeNote.kind == tipRow.kind) words.Append(' ').Append(SlopeNote.line).Append('.');
            string m = Missing(tipRow, state, catalog, out int shortBy);
            // The costs read "have/need" in colour on the card (11 Nov), so no "Not enough" sentence; a
            // line only says what the pile will spend when refined fills in ("4 stone + 3 blocks").
            string live = !catalog.Unlocked(tipRow.kind) ? catalog.ReasonText("locked_" + tipRow.level) : null;
            if (live == null && m == null && !tipRow.costIsPerMetre && tipRow.cost.Count > 0)
            {
                var bill = WoodPay.Of(tipRow.cost);
                foreach (var kv in bill)
                    if (WoodPay.FromRefined(bill, state.Pile, kv.Key) > 0) { live = "Spends " + WoodPay.Words(bill, state.Pile, catalog.ItemName); break; }
            }
            // The two keys on its title (16 Nov): "Belt  (1 then 1)".
            string chord = catalog.ChordOf(tipRow.kind);
            card.Show(tipRow, chord != null ? tipRow.label + "  (" + chord + ")" : tipRow.label, words.ToString(), true, live, live != null && catalog.Unlocked(tipRow.kind) ? UiKit.Text : UiKit.Bad, state.Pile);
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
            card.Root.anchoredPosition = new Vector2(Mathf.Clamp(x, -half, half), Root.anchoredPosition.y + Root.sizeDelta.y * k + 40f);   // over the lifted tile and its cost chip
        }
    }
}
