using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The hero's clicks and keys, and his panel bottom left (shown when nothing else is selected).
    // Right click the ground: walk there. Right click a node: gather by hand. Right click a
    // storehouse: pick what to load on his back (or L). Right click a tower, a barracks, a
    // storehouse or the Hearthfire while carrying: unload into it. Tab switches bow and sword,
    // C calls the units near him, X lets them go. Every action is a command; the sim decides.
    public class HeroControls
    {
        public const KeyCode WeaponKey = KeyCode.Tab, CallKey = KeyCode.C, ReleaseKey = KeyCode.X, LoadKey = KeyCode.Return;
        public const float CallRadius = 8f;

        readonly UiCatalog catalog;
        readonly Canvas canvas;
        readonly System.Action<UiCommand, Vector2?> send;
        readonly System.Action<string, Vector2> sayNo;
        readonly RectTransform panel;
        public RectTransform Panel => panel;
        Text panelHint;
        Button weaponButton, callButton, releaseButton;

        // Phone: one line (name and health) plus the two carried rows, no keys, no buttons
        // (Bow or Sword is the round button by the thumb).
        public void Compact()
        {
            status.gameObject.SetActive(false);
            panelHint.gameObject.SetActive(false);
            weaponButton.gameObject.SetActive(false);
            callButton.gameObject.SetActive(false);
            releaseButton.gameObject.SetActive(false);
            for (int i = 0; i < stack.Length; i++)
                stack[i].rectTransform.anchoredPosition = new Vector2(12 + (i % 10) * 15, -34 - (i / 10) * 15);
            stackCount.rectTransform.anchoredPosition += new Vector2(0, 20);
            stackCount2.rectTransform.anchoredPosition += new Vector2(0, 20);
            countY = -30f;
            panel.sizeDelta = new Vector2(330, 70);
        }
        float countY = -50f;
        // Phone: the hint names the stick and the Act button instead of the mouse.
        public void TouchWords() => panelHint.text = "Stick to walk, Act to gather, load, unload or mend";
        readonly Text status, weaponText;
        readonly Image hpFill;
        readonly Image[] stack = new Image[20];
        Text stackCount, stackCount2;

        // What would go into a target, in words: "7 wood and 3 arrows". goes says which items it takes.
        string Load(UiHero h, System.Func<string, bool> goes)
        {
            var parts = new List<string>();
            for (int c = 0; c < 2; c++)
            {
                var item = h.ItemAt(c); int n = h.CountAt(c);
                if (item != null && n > 0 && goes(item)) parts.Add(n + " " + catalog.ItemName(item));
            }
            return parts.Count == 0 ? null : string.Join(" and ", parts);
        }

        // A tower takes its feeds (or whatever its hopper holds); with no list, anything.
        static bool Takes(UiBuilding b, string item) => b.accepts.Count == 0 || b.accepts.Contains(item) || b.hopper.item == item;
        readonly RectTransform loadMenu;
        readonly Text loadTitle;
        readonly List<(Button b, Image icon, Text text)> loadButtons = new List<(Button, Image, Text)>();
        int loadFrom;              // storehouse id the menu is open for, 0 when closed
        Vector2 loadFromPos;
        public Vector2 MoveMarker { get; private set; }
        public float MoveMarkerAge { get; private set; } = 99f;

        public HeroControls(Transform parent, Canvas canvas, UiCatalog catalog, float bottom, System.Action<UiCommand, Vector2?> send, System.Action<string, Vector2> sayNo)
        {
            this.catalog = catalog; this.canvas = canvas; this.send = send; this.sayNo = sayNo;
            var p = UiKit.Framed("HeroPanel", parent, UiKit.Panel);
            p.raycastTarget = true;
            panel = p.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, bottom), new Vector2(330, 148));
            var t = p.transform;
            var title = UiKit.Label("title", t, "Hero", 18, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -8), new Vector2(80, 22));
            var hpBack = UiKit.Image("hp", t, new Color(0, 0, 0, 0.7f));
            hpBack.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -14), new Vector2(120, 9));
            hpFill = UiKit.Image("fill", hpBack.transform, UiKit.Good);
            hpFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(1, 0), new Vector2(118, -2));
            status = UiKit.Label("status", t, "", 14, UiKit.Text, TextAnchor.UpperLeft);
            status.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -32), new Vector2(-24, 18));

            // The stack on his back, one square per item, up to the backpack size.
            for (int i = 0; i < stack.Length; i++)
            {
                stack[i] = UiKit.Image("stack " + i, t, Color.white);
                // Two rows of ten: one row per column on his back.
                stack[i].rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12 + (i % 10) * 15, -54 - (i / 10) * 15), new Vector2(12, 12));
            }

            stackCount = UiKit.Label("stack count", t, "", 13, UiKit.Text, TextAnchor.MiddleLeft, true);
            stackCount.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(166, -50), new Vector2(150, 20));
            stackCount2 = UiKit.Label("stack count 2", t, "", 13, UiKit.Text, TextAnchor.MiddleLeft, true);
            stackCount2.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(166, -65), new Vector2(150, 20));
            var w = UiKit.Button("weapon", t, "Bow (Tab)", 13, () => send(new HeroToggleWeapon(), null));
            weaponButton = w;
            w.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 12), new Vector2(92, 28));
            // The one key map for every worker is docs/CONTRACT.md section 7a.
            weaponText = w.GetComponentInChildren<Text>();
            var call = UiKit.Button("call", t, "Call units (C)", 13, () => send(new HeroCallUnits { radius = CallRadius }, null));
            callButton = call;
            call.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(108, 12), new Vector2(110, 28));
            var rel = UiKit.Button("release", t, "Let go (X)", 13, () => send(new HeroReleaseUnits(), null));
            releaseButton = rel;
            rel.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(222, 12), new Vector2(96, 28));
            var hint = UiKit.Label("hint", t, "Right click to walk, gather, load or unload", 12, UiKit.TextDim, TextAnchor.MiddleLeft);
            panelHint = hint;
            hint.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(12, 44), new Vector2(-24, 16));

            var lm = UiKit.Framed("LoadMenu", parent, UiKit.Panel);
            lm.raycastTarget = true;
            loadMenu = lm.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(200, 80));
            loadTitle = UiKit.Label("title", lm.transform, "Load onto the hero", 13, UiKit.Gold, TextAnchor.UpperCenter, true);
            loadTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(0, 16));
            // A Close button, so a phone (no Escape key) can always leave the menu.
            var close = UiKit.Button("close", lm.transform, "Close", 14, () => CloseLoadMenu());
            close.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-4, -4), new Vector2(64, 24));
            closeRect = close.GetComponent<RectTransform>();
            loadMenu.gameObject.SetActive(false);
        }

        static readonly Dictionary<string, string> NodeItem = new Dictionary<string, string> { { "woods", "wood" }, { "quarry", "stone" }, { "iron", "iron ore" } };
        static string Gives(UiNode n) => NodeItem.TryGetValue(n.kind, out var s) ? s : n.kind;

        public bool LoadMenuOpen => loadFrom != 0;
        RectTransform closeRect;
        // Phone: the menu's buttons at a thumb's size.
        public void BigButtons() { bigButtons = true; closeRect.sizeDelta = new Vector2(90, 48); }
        bool bigButtons;
        // Set each frame by HollowtideUI: false on touch, while a finger is down, or while the camera pans.
        public bool AllowWalkClick = true;
        public void CloseLoadMenu() => loadFrom = 0;

        public void OpenLoadMenu(int storehouseId, Vector2 pos) { loadFrom = storehouseId; loadFromPos = pos; }

        // Right clicks, keys and the hint under the mouse. Returns true when it used the click.
        public bool World(UiInput input, Vector2? ground, Picked hit, UiState s, ref string cursorText)
        {
            var hero = s.hero;
            bool carrying = hero.Carrying;
            string load = Load(hero, _ => true);

            if (input.cancel) CloseLoadMenu();
            if (input.weapon) send(new HeroToggleWeapon(), null);
            if (input.call) send(new HeroCallUnits { radius = CallRadius }, null);
            if (input.release) send(new HeroReleaseUnits(), null);
            if (input.load)
            {
                if (hit.kind == Picked.Kind.Building && hit.building.kind == "storehouse") OpenLoadMenu(hit.id, hit.pos);
                else
                {
                    UiBuilding near = null;
                    foreach (var b in s.buildings)
                        if (b.kind == "storehouse" && (near == null || (b.pos - hero.pos).sqrMagnitude < (near.pos - hero.pos).sqrMagnitude)) near = b;
                    if (near != null) OpenLoadMenu(near.id, near.pos);
                }
            }

            // The hint for what a right click would do here.
            string hint = null;
            switch (hit.kind)
            {
                case Picked.Kind.Node: hint = "Right click: gather " + Gives(hit.node); break;
                case Picked.Kind.Hearthfire: hint = carrying ? "Right click: put " + load + " in your pile" : "The core keeps your pile. Click it to level up"; break;
                case Picked.Kind.Building:
                    if (hit.building.kind == "storehouse") hint = carrying ? "Right click: put " + load + " in the storehouse" : "Right click: load from here";
                    else if (carrying && hit.building.hasHopper)
                    {
                        // Only the column the building takes goes in; say which.
                        var into = Load(hero, item => Takes(hit.building, item));
                        hint = into != null ? "Right click: unload " + into + Makes(s, hero, hero.ItemAt(0) != null && Takes(hit.building, hero.ItemAt(0)) ? 0 : 1) : "It takes none of what you carry";
                    }
                    break;
            }
            if (hit.kind == Picked.Kind.Wall && carrying)
            {
                var w = s.walls.Find(x => x.id == hit.id);
                var mend = w != null && w.hp < w.maxHp ? Load(hero, item => item == w.repairItem) : null;
                if (mend != null) hint = "Right click: mend it with " + mend;
            }
            if (hint != null) cursorText = cursorText == null ? hint : cursorText + "\n" + hint;

            if (!input.rightDown || ground == null || input.overUi) return false;
            CloseLoadMenu();
            switch (hit.kind)
            {
                case Picked.Kind.Node: send(new HeroGather { nodeId = hit.id }, hit.pos); return true;
                case Picked.Kind.Hearthfire:
                    if (carrying) { send(new HeroUnload { targetId = hit.id }, hit.pos); return true; }
                    break;
                case Picked.Kind.Wall:
                {
                    // Mending: unload the matching stack into the damaged piece. Anything else says
                    // why not, and the click still walks him there.
                    var w = s.walls.Find(x => x.id == hit.id);
                    if (w == null) break;
                    bool whole = w.hp >= w.maxHp;
                    if (!whole && hero.Count(w.repairItem) > 0) { send(new HeroUnload { targetId = hit.id }, hit.pos); return true; }
                    sayNo(catalog.Words.NoMend(whole, w.repairItem), hit.pos);
                    break;
                }
                case Picked.Kind.Building:
                    if (carrying && hit.building.kind == "storehouse") { send(new HeroUnload { targetId = hit.id }, hit.pos); return true; }
                    if (carrying && hit.building.hasHopper && Load(hero, item => Takes(hit.building, item)) != null) { send(new HeroUnload { targetId = hit.id }, hit.pos); return true; }
                    if (hit.building.kind == "storehouse") { OpenLoadMenu(hit.id, hit.pos); return true; }
                    break;
            }
            // Walking by click is for the mouse only: never from a finger (the stick walks the hero)
            // and never at the end of a drag that panned the camera.
            if (!AllowWalkClick) return false;
            var to = ground.Value;
            send(new HeroMove { pos = to }, null);
            MoveMarker = to; MoveMarkerAge = 0f;
            return true;
        }

        // Near a tower that turns what he carries into shots (4 tiles): " = 100 arrows" after the column.
        string Makes(UiState s, UiHero h, int c)
        {
            var item = h.ItemAt(c); int n = h.CountAt(c);
            if (item == null || n <= 0) return "";
            foreach (var b in s.buildings)
            {
                if (b.wrecked || (b.pos - h.pos).sqrMagnitude > 64f) continue;
                if (catalog.ammoPer.TryGetValue((b.kind, item), out var a)) return " = " + n * a.per + " " + a.shots;
            }
            return "";
        }

        // "7 wood" for a filled column, "0 / 10" for an empty one.
        string Column(UiHero h, int c)
        {
            var item = h.ItemAt(c); int n = h.CountAt(c);
            return item != null && n > 0 ? n + " / " + h.stackMax + " " + catalog.ItemName(item) : "0 / " + h.stackMax;
        }

        public void Refresh(UiState s, Camera cam, bool panelVisible)
        {
            string load = Load(s.hero, _ => true);
            MoveMarkerAge += Time.unscaledDeltaTime;
            var hero = s.hero;
            // The marker sits where he will actually stop once the game says so, not on the click.
            if (hero.hasMoveTo && MoveMarkerAge < 1.5f) MoveMarker = hero.moveTo;
            panel.gameObject.SetActive(panelVisible);
            if (panelVisible)
            {
                float f = hero.maxHp > 0 ? Mathf.Clamp01(hero.hp / hero.maxHp) : 0f;
                hpFill.rectTransform.sizeDelta = new Vector2(118 * f, -2);
                hpFill.color = f > 0.5f ? UiKit.Good : f > 0.25f ? new Color(1f, 0.8f, 0.2f) : UiKit.Bad;
                if (hero.dead) status.text = "Down. Back at the core in " + Mathf.CeilToInt(hero.respawnIn) + " s";
                else if (hero.Carrying) status.text = "Carrying " + load + (hero.leadingUnits ? ", units follow him" : "");
                else status.text = "Carrying nothing" + (hero.leadingUnits ? ", units follow him" : "");
                status.color = hero.dead ? UiKit.Bad : UiKit.Text;
                for (int i = 0; i < stack.Length; i++)
                {
                    int col = i / 10, slotIndex = i % 10;
                    bool slot = slotIndex < hero.stackMax;
                    stack[i].enabled = slot;
                    if (!slot) continue;
                    string item = hero.ItemAt(col);
                    bool full = item != null && slotIndex < hero.CountAt(col);
                    if (full) UiIcons.Apply(stack[i], UiIcons.Group.Items, item, catalog.ItemColor(item));
                    else { stack[i].sprite = UiKit.White; stack[i].color = new Color(1, 1, 1, 0.12f); }
                }
                // The squares sit left; each row's count sits right after its last square.
                float countX = 16 + Mathf.Min(hero.stackMax, 10) * 15;
                stackCount.rectTransform.anchoredPosition = new Vector2(countX, countY);
                stackCount2.rectTransform.anchoredPosition = new Vector2(countX, countY - 15);
                stackCount.text = Column(hero, 0) + Makes(s, hero, 0);
                stackCount2.text = Column(hero, 1) + Makes(s, hero, 1);
                weaponText.text = (hero.weapon == UiWeapon.Bow ? "Bow" : "Sword") + " (Tab)";
            }

            // The load menu: one button per item in the pile, next to the storehouse.
            bool open = loadFrom != 0 && !hero.dead && s.buildings.Exists(b => b.id == loadFrom);
            if (!open) loadFrom = 0;
            loadMenu.gameObject.SetActive(open);
            if (!open || cam == null) return;
            var sp = cam.WorldToScreenPoint(Ghost.Ground(loadFromPos, 3.5f));
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            loadMenu.anchoredPosition = new Vector2(sp.x / k, sp.y / k);
            int n = 0;
            foreach (var item in catalog.pileOrder)
            {
                int have = s.Pile(item);
                if (have <= 0) continue;
                if (n == loadButtons.Count) loadButtons.Add(MakeLoadButton());
                var (b, icon, text) = loadButtons[n];
                b.gameObject.SetActive(true);
                float rowH = bigButtons ? 52f : 32f, top = bigButtons ? 56f : 32f;
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8 + (n % 3) * 112, -top - (n / 3) * rowH), new Vector2(108, rowH - 4));
                UiIcons.Apply(icon, UiIcons.Group.Items, item, catalog.ItemColor(item));
                text.text = catalog.ItemName(item) + "  " + have;
                b.onClick.RemoveAllListeners();
                string chosen = item; int from = loadFrom; var at = loadFromPos;
                b.onClick.AddListener(() => { send(new HeroLoad { storehouseId = from, item = chosen }, at); CloseLoadMenu(); });
                n++;
            }
            for (int i = n; i < loadButtons.Count; i++) loadButtons[i].b.gameObject.SetActive(false);
            int rows = Mathf.Max(1, (n + 2) / 3);
            loadMenu.sizeDelta = new Vector2(16 + 3 * 112, (bigButtons ? 60f : 36f) + rows * (bigButtons ? 52f : 32f));
            loadTitle.text = n > 0 ? "Load onto the hero" : "The pile is empty";
        }

        (Button, Image, Text) MakeLoadButton()
        {
            var b = UiKit.Button("load", loadMenu, null, 13, null);
            var icon = UiKit.Image("icon", b.transform, Color.white);
            icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(5, 0), new Vector2(18, 18));
            var text = UiKit.Label("n", b.transform, "", 13, UiKit.Text, TextAnchor.MiddleLeft, true);
            text.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(-26, 0));
            return (b, icon, text);
        }
    }
}
