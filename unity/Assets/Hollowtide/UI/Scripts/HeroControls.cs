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
    public partial class HeroControls
    {
        public const KeyCode WeaponKey = KeyCode.Tab, CallKey = KeyCode.C, ReleaseKey = KeyCode.V, LoadKey = KeyCode.Return;
        public const float CallRadius = 8f;

        readonly UiCatalog catalog;
        readonly Canvas canvas;
        readonly System.Action<UiCommand, Vector2?> send;
        readonly System.Action<string, Vector2> sayNo;
        readonly RectTransform panel;
        public RectTransform Panel => panel;
        Text panelHint;
        Button weaponButton, callButton, releaseButton, swordButton;
        Image bowPic, swordPic, recallPic;
        UiWeapon shownWeapon;
        // The weapon button's middle in screen pixels while it shows (the tutorial's key arrow), else null.
        public Vector2? WeaponOnScreen => weaponButton != null && weaponButton.gameObject.activeInHierarchy ? Spotlight.ScreenRect(weaponButton.GetComponent<RectTransform>()).center : (Vector2?)null;

        // Phone: one line (name and health) plus the two carried rows, no keys, no buttons
        // (Bow or Sword is the round button by the thumb).
        public void Compact()
        {
            status.gameObject.SetActive(false);
            panelHint.gameObject.SetActive(false);
            weaponButton.gameObject.SetActive(false);
            swordButton.gameObject.SetActive(false);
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
        readonly PileMenu loadMenu;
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

        // The storehouse halves (FTT-169). HalfAt is filled by the screen from the game; HalfArrow (0 none, 1 in, 2 out) and HalfItem are what
        // the cursor draws this frame, set by World and cleared by the caller before each frame.
        public System.Func<int, Vector2, UiStoreHalf> HalfAt = (_, __) => UiStoreHalf.None;
        public int HalfArrow;
        public int HalfId;   // the storehouse the half under the pointer belongs to (0 none), for the world's light on that half
        public string HalfItem;

        // What the right half would load: what THAT storehouse holds (its one item, its first hopper), else none (the menu asks).
        // Never the global pile: a store holding stone must ask stone even when the wood sits in another store (FTT-169 review).
        static string OutItem(UiBuilding store) => StoreHalves.OutItem(store.hopper.item, store.hopper.count);

        // The first item on his back, null when he carries nothing.
        static string Carried(UiHero h)
        {
            for (int c = 0; c < 2; c++) if (h.ItemAt(c) != null && h.CountAt(c) > 0) return h.ItemAt(c);
            return null;
        }

        // The half under the pointer on a storehouse, and the cursor's arrow and item for it; outItem is what the right half would load.
        UiStoreHalf HalfUnder(Picked hit, Vector2? ground, UiState s, out string outItem)
        {
            outItem = null;
            // A ruin or a frame still rising shows no half: the rules refuse its load and unload (not a storehouse, or busy).
            if (hit.kind != Picked.Kind.Building || ground == null || !catalog.IsStore(hit.building.kind) || !StoreHalves.ShowsHalves(hit.building.wrecked, hit.building.rising)) return UiStoreHalf.None;
            var half = HalfAt(hit.id, ground.Value);
            if (half != UiStoreHalf.None) HalfId = hit.id;
            if (half == UiStoreHalf.In) { HalfArrow = 1; HalfItem = Carried(s.hero); }
            else if (half == UiStoreHalf.Out) { HalfArrow = 2; outItem = OutItem(hit.building); HalfItem = outItem; }
            return half;
        }

        // A right click on a half: the left puts in what he carries (or says he carries nothing), the right loads, or opens the picker.
        void HalfClick(UiStoreHalf half, Picked hit, bool carrying, string outItem)
        {
            if (half == UiStoreHalf.In)
            {
                if (carrying) send(new HeroUnload { targetId = hit.id }, hit.pos);
                else sayNo("You carry nothing to put in", hit.pos);
            }
            else if (outItem == null) OpenLoadMenu(hit.id, hit.pos);
            else { send(new HeroLoad { storehouseId = hit.id, item = outItem }, hit.pos); }
        }

        public Vector2 MoveMarker { get; private set; }
        public float MoveMarkerAge { get; private set; } = 99f;
        // An order the UI sent for him (a group move, an attack-move): the same green marker.
        public void MarkMove(Vector2 to) { MoveMarker = to; MoveMarkerAge = 0f; }

        public HeroControls(Transform parent, Canvas canvas, UiCatalog catalog, float bottom, System.Action<UiCommand, Vector2?> send, System.Action<string, Vector2> sayNo)
        {
            this.catalog = catalog; this.canvas = canvas; this.send = send; this.sayNo = sayNo;
            var p = UiKit.Framed("HeroPanel", parent, UiKit.Panel);
            p.raycastTarget = true;
            panel = p.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, bottom), new Vector2(330, 148));
            var t = p.transform;
            var title = UiKit.Label("title", t, "Hero", 18, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -8), new Vector2(80, 22));
            // His ring (18 Nov): a small gold word beside the health, the sentence on hover.
            var ring = UiKit.Label("ring", t, HeroBoostPlan.RingWord(catalog.heroBoostRadius), 11, UiKit.Gold, TextAnchor.UpperLeft, true);
            ring.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(208, -10), new Vector2(90, 16));
            ring.raycastTarget = true;
            UiKit.AddTip(ring.gameObject, () => { ring.text = HeroBoostPlan.RingWord(catalog.heroBoostRadius); return catalog.heroAuraWords ?? HeroBoostPlan.HeroLine(catalog.heroBoostRadius, catalog.heroBoostPct); });
            UiKit.AddTip(title.gameObject, () => catalog.heroAuraWords ?? HeroBoostPlan.HeroLine(catalog.heroBoostRadius, catalog.heroBoostPct));
            var hpBack = UiKit.Image("hp", t, new Color(0, 0, 0, 0.7f));
            hpBack.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -14), new Vector2(120, 9));
            hpFill = UiKit.Image("fill", hpBack.transform, UiKit.Good);
            hpFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(1, 0), new Vector2(118, -2));
            healPlus = UiKit.Label("healing", t, "+", 18, UiKit.Good, TextAnchor.MiddleLeft, true);
            healPlus.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(191, -8), new Vector2(12, 20));
            healPlus.enabled = false;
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
            // 16 Nov, Yassine: "instead of a text I want to see the weapon itself ... showing both weapons, just grayed out the
            // one not used and color the other with a highlight around it". Two picture tiles, bow and sword; a click on the one
            // not in use swaps (as Tab does); the words and the key are the tip.
            var w = UiKit.Button("weapon", t, "Bow", 13, () => { if (shownWeapon != UiWeapon.Bow) send(new HeroToggleWeapon(), null); });
            weaponButton = w;
            w.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(12, 10), new Vector2(40, 40));
            bowPic = UiKit.Picture(w, UiIcons.Group.Tech, "hunters_bow", 3f);
            CardKeys.Keycap(w.transform, CardKeyPlan.Weapon);   // the hero keys work everywhere: the caps only show them
            UiKit.AddTip(w.gameObject, () => "Bow: shoots by itself from afar. Tab swaps");
            var sw = UiKit.Button("weapon", t, "Axe", 13, () => { if (shownWeapon != UiWeapon.Sword) send(new HeroToggleWeapon(), null); });
            swordButton = sw;
            sw.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 10), new Vector2(40, 40));
            CardKeys.Keycap(sw.transform, CardKeyPlan.Weapon);
            swordPic = UiKit.Picture(sw, UiIcons.Group.Units, "hero_sword", 3f);   // the "?" tile until world renders it
            UiKit.AddTip(sw.gameObject, () => "Axe: hits hard up close. Tab swaps");
            var call = UiKit.Button("call", t, "Call units", 13, () => send(new HeroCallUnits { radius = CallRadius }, null));
            callButton = call;
            call.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(112, 10), new Vector2(40, 40));
            UiKit.Picture(call, UiIcons.Group.Controls, "call", 4f);
            CardKeys.Keycap(call.transform, CardKeyPlan.Call);
            UiKit.AddTip(call.gameObject, () => "Call units: the units near the hero follow him (C)");
            var rel = UiKit.Button("release", t, "Let go", 13, () => send(new HeroReleaseUnits(), null));
            releaseButton = rel;
            rel.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(156, 10), new Vector2(40, 40));
            UiKit.Picture(rel, UiIcons.Group.Controls, "letgo", 4f);
            CardKeys.Keycap(rel.transform, CardKeyPlan.LetGo);
            UiKit.AddTip(rel.gameObject, () => "Let go: the units that follow him stay where they are (V)");
            // Recall to the fire, top right of the panel (11 Nov): the house picture, its countdown over it while it counts.
            var rc = UiKit.Button("recall", t, "", 18, () => send(new RecallHero(), null));
            recallButton = rc;
            rc.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -8), new Vector2(34, 34));
            recallPic = UiKit.Picture(rc, UiIcons.Group.Controls, "recall", 4f);
            CardKeys.Keycap(rc.transform, CardKeyPlan.Recall);
            recallText = UiKit.Label("count", rc.transform, "", 18, UiKit.Text, TextAnchor.MiddleCenter, true);
            recallText.rectTransform.Fill();
            recallText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.95f);
            UiKit.AddTip(rc.gameObject, () => "Recall: the hero walks home to the fire (Shift+H)");
            var hint = UiKit.Label("hint", t, "Right click to walk, gather, load or unload", 12, UiKit.TextDim, TextAnchor.MiddleLeft);
            panelHint = hint;
            hint.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(12, 44), new Vector2(-24, 16));

            loadMenu = new PileMenu(parent, canvas, catalog);
        }

        // The item a node gives, by name, from its content row (21 Nov, check B1f: no node kind typed here).
        string Gives(UiNode n) => catalog.ItemName(NodePlan.Gives(n.kind) ?? n.kind);

        Text recallText;
        Button recallButton;

        // On a computer the one card shows him (19 Nov): the old panel stays for the phone's compact line.
        public bool OnCard;

        // A press of one of his buttons from the one card: the same click as on the old panel.
        public void Press(string id)
        {
            var b = id == "bow" ? weaponButton : id == "sword" ? swordButton : id == "call" ? callButton : id == "letgo" ? releaseButton : id == "recall" ? recallButton : null;
            b?.onClick.Invoke();
        }

        // His words for the card: what he does or why he stopped, in its colour, and each column on his back.
        public (string status, Color color, string col0, string col1) CardWords(UiState s)
        {
            var hero = s.hero;
            string status;
            if (hero.dead) status = "Down. Back at the Hearthfire in " + Mathf.CeilToInt(hero.respawnIn) + " s";
            else if (hero.Carrying) status = "Carrying " + Load(hero, _ => true) + (hero.leadingUnits ? ", units follow him" : "");
            else status = "Carrying nothing" + (hero.leadingUnits ? ", units follow him" : "");
            var stopped = hero.dead ? null : LightWords.HeroIdle(hero.idle);
            if (stopped != null) status = stopped;
            var color = hero.dead ? UiKit.Bad : stopped != null ? UiKit.Flame : UiKit.Text;
            return (status, color, Column(hero, 0) + Makes(s, hero, 0), Column(hero, 1) + Makes(s, hero, 1));
        }

        // On: the picture in colour, a bright gold frame. Off: greyed, a dim frame.
        static void Lit(Button b, Image pic, bool on)
        {
            pic.color = on ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.75f);
            var frame = b.GetComponent<Image>();
            frame.color = on ? new Color(1f, 0.85f, 0.35f, 1f) : UiKit.TextDim;
            var fill = frame.transform.GetChild(0).GetComponent<Image>();
            fill.color = on ? new Color(0.45f, 0.34f, 0.14f, 1f) : UiKit.Panel;
        }
        Text healPlus;   // healing near the Hearthfire (11 Nov)
        public bool LoadMenuOpen => loadMenu.Open;
        // Phone: the menu's buttons at a thumb's size.
        public void BigButtons() => loadMenu.BigButtons();
        // Set each frame by HollowtideUI: false on touch, while a finger is down, or while the camera pans.
        public bool AllowWalkClick = true;
        public void CloseLoadMenu() => loadMenu.Close();

        public void OpenLoadMenu(int storehouseId, Vector2 pos) => loadMenu.Show(storehouseId, pos, "Load onto the hero",
            item => send(new HeroLoad { storehouseId = storehouseId, item = item }, pos),
            s => !s.hero.dead && s.buildings.Exists(b => b.id == storehouseId));

        // The Unloader's picker: the same menu, a tap picks what it gives, Clear picks nothing. No hero needed.
        public void OpenPickMenu(int unloaderId, Vector2 pos) => loadMenu.Show(unloaderId, pos, "Pick what it gives",
            item => send(new SetUnloaderItem { id = unloaderId, item = item }, pos),
            s => s.buildings.Exists(b => b.id == unloaderId && !b.wrecked),
            () => send(new SetUnloaderItem { id = unloaderId, item = null }, pos), zeroPicks: true);   // what to give once it arrives (11 Nov)

        // The filter's picker (17 Nov): the item it turns out to the side; Clear turns nothing aside.
        public void OpenFilterMenu(int filterId, Vector2 pos) => loadMenu.Show(filterId, pos, "Pick what it turns aside",
            item => send(new SetFilter { id = filterId, item = item }, pos),
            s => s.buildings.Exists(b => b.id == filterId && !b.wrecked),
            () => send(new SetFilter { id = filterId, item = null }, pos), zeroPicks: true);

        // The items unlocked this game, so the menu keeps their slots (11 Nov).
        public ICollection<string> KnownItems { set => loadMenu.Known = value; }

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
                if (hit.kind == Picked.Kind.Building && catalog.IsStore(hit.building.kind)) OpenLoadMenu(hit.id, hit.pos);
                else
                {
                    UiBuilding near = null;
                    foreach (var b in s.buildings)
                        if (catalog.IsStore(b.kind) && (near == null || (b.pos - hero.pos).sqrMagnitude < (near.pos - hero.pos).sqrMagnitude)) near = b;
                    if (near != null) OpenLoadMenu(near.id, near.pos);
                }
            }

            // The half of a storehouse under the pointer (FTT-169): left puts in (red), right takes out (blue).
            var half = HalfUnder(hit, ground, s, out string outItem);

            // The hint for what a right click would do here.
            string hint = null;
            switch (hit.kind)
            {
                case Picked.Kind.Node: hint = "Right click: gather " + Gives(hit.node); break;
                case Picked.Kind.Hearthfire: hint = carrying ? "Right click: put " + load + " in your pile" : "The Hearthfire keeps your pile. Click it to level up"; break;
                case Picked.Kind.Building:
                    if (half == UiStoreHalf.In) hint = carrying ? "Right click: put " + load + " in the storehouse" : "This half puts in. You carry nothing";
                    else if (half == UiStoreHalf.Out) hint = outItem != null ? "Right click: take " + catalog.ItemName(outItem) + " out" : "Right click: pick what to take out";
                    else if (catalog.IsStore(hit.building.kind)) hint = carrying ? "Right click: put " + load + " in the storehouse" : "Right click: load from here";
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
                    // A ruin or a rising storehouse offers nothing on a right click: the normal refusal line, no walk, no order.
                    if (catalog.IsStore(hit.building.kind) && StoreHalves.Refusal(hit.building.wrecked, hit.building.rising) is string why)
                    {
                        sayNo(catalog.ReasonText(why), hit.pos);
                        return true;
                    }
                    if (half != UiStoreHalf.None) { HalfClick(half, hit, carrying, outItem); return true; }
                    if (carrying && catalog.IsStore(hit.building.kind)) { send(new HeroUnload { targetId = hit.id }, hit.pos); return true; }
                    if (carrying && hit.building.hasHopper && Load(hero, item => Takes(hit.building, item)) != null) { send(new HeroUnload { targetId = hit.id }, hit.pos); return true; }
                    if (catalog.IsStore(hit.building.kind)) { OpenLoadMenu(hit.id, hit.pos); return true; }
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
            panel.gameObject.SetActive(panelVisible && !OnCard);
            if (panelVisible && !OnCard)
            {
                recallText.text = hero.recallIn > 0f ? Mathf.CeilToInt(hero.recallIn).ToString() : "";
                recallPic.color = hero.recallIn > 0f ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                float f = hero.maxHp > 0 ? Mathf.Clamp01(hero.hp / hero.maxHp) : 0f;
                hpFill.rectTransform.sizeDelta = new Vector2(118 * f, -2);
                hpFill.color = f > 0.5f ? UiKit.Good : f > 0.25f ? new Color(1f, 0.8f, 0.2f) : UiKit.Bad;
                healPlus.enabled = hero.healing && !hero.dead && Mathf.Repeat(Time.unscaledTime, 1f) < 0.7f;   // a soft blink
                if (hero.dead) status.text = "Down. Back at the Hearthfire in " + Mathf.CeilToInt(hero.respawnIn) + " s";
                else if (hero.Carrying) status.text = "Carrying " + load + (hero.leadingUnits ? ", units follow him" : "");
                else status.text = "Carrying nothing" + (hero.leadingUnits ? ", units follow him" : "");
                // Why he stopped, with what to do (sim bd47290), in place of the carry line while it holds.
                var stopped = hero.dead ? null : LightWords.HeroIdle(hero.idle);
                if (stopped != null) status.text = stopped;
                status.color = hero.dead ? UiKit.Bad : stopped != null ? UiKit.Flame : UiKit.Text;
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
                // The weapon in use in colour with a bright ring, the other greyed (16 Nov).
                shownWeapon = hero.weapon;
                Lit(weaponButton, bowPic, hero.weapon == UiWeapon.Bow);
                Lit(swordButton, swordPic, hero.weapon == UiWeapon.Sword);
            }

            loadMenu.Refresh(s, cam);
        }
    }
}
