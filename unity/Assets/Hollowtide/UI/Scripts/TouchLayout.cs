using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The phone layout, landscape. On when the device has touch and no mouse, on a phone browser,
    // with "-touch" on the command line or "touch=1" in the web page address.
    //   bottom left   a virtual stick: shift-world reads StickDirection and walks the hero
    //   bottom right  Act (what a right click does, on the nearest thing within 2 m, named on
    //                 the button) and Bow or Sword
    //   bottom centre Build opens the bar as a drawer; with a tool in hand it turns into Place and Cancel
    //   world         one finger drags a building ghost (it starts at the screen centre) or draws a
    //                 belt or wall; a long press opens a building's panel; two fingers are the camera's.
    //                 With a tool in hand the spot sits above the finger (see PickLift), a thin line
    //                 joins the two, and a quick tap lands right under the finger.
    // Everything sits inside the screen's safe area, buttons are at least 56 points.
    public class TouchLayout
    {
        public const float ActRange = 2f;
        public const float LongPress = 0.5f;

        readonly UiCatalog catalog;
        readonly HollowtideUI ui;
        readonly RectTransform root, stickBase, knob;
        readonly Button act, weapon, build, place, cancel, rotate, findHero, undo;
        public bool GhostDragging => dragging;
        public System.Action OnEmptyTap;
        // A finger is down on the world (not on a button), right now.
        public bool FingerOnWorld => Input.touchCount > 0 && !EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        bool rotateIsRun;
        readonly Text actText, weaponText;
        public Vector2 StickDirection { get; private set; }
        public bool DrawerOpen { get; private set; }

        Vector2 ghostScreen = new Vector2(-1, -1);
        Vector2 dragFrom;
        float dragAt, dragLift;
        bool dragging, dragAiming, pressMoved;
        readonly PickGate gate = new PickGate();
        readonly RectTransform link, linkDot;
        float pressAt = -1f;
        Vector2 pressPos;
        System.Action actNow;

        public TouchLayout(Transform parent, UiCatalog catalog, HollowtideUI ui)
        {
            this.catalog = catalog; this.ui = ui;
            root = UiKit.Rect("Touch", parent).Fill();

            // The stick: a ring and a knob that follows the thumb.
            var baseImg = UiKit.Image("stick", root, new Color(0, 0, 0, 0.35f), UiKit.Circle);
            baseImg.raycastTarget = true;
            stickBase = baseImg.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(130, 120), new Vector2(200, 200));
            var ring = UiKit.Image("ring", stickBase, new Color(1, 1, 1, 0.12f), UiKit.Circle);
            ring.rectTransform.Fill(10f);
            var k = UiKit.Image("knob", stickBase, new Color(1f, 0.9f, 0.7f, 0.85f), UiKit.Circle);
            knob = k.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84, 84));
            var trig = baseImg.gameObject.AddComponent<EventTrigger>();
            void On(EventTriggerType t, System.Action<PointerEventData> f) { var e = new EventTrigger.Entry { eventID = t }; e.callback.AddListener(d => f((PointerEventData)d)); trig.triggers.Add(e); }
            On(EventTriggerType.PointerDown, Stick);
            On(EventTriggerType.Drag, Stick);
            On(EventTriggerType.PointerUp, _ => { StickDirection = Vector2.zero; knob.anchoredPosition = Vector2.zero; });

            // Act and the weapon, round, under the right thumb.
            act = Round("act", new Vector2(-110, 110), 160, "Act", 18, () => actNow?.Invoke());
            actText = act.GetComponentInChildren<Text>();
            weapon = Round("weapon", new Vector2(-265, 70), 96, "Bow", 16, () => ui.SendHero(new HeroToggleWeapon()));
            weaponText = weapon.GetComponentInChildren<Text>();

            // Build, or Place and Cancel while a tool is in hand.
            build = Pill("build", new Vector2(0, 16), new Vector2(190, 64), "Build", () => { DrawerOpen = !DrawerOpen; });
            rotate = Pill("rotate", new Vector2(-200, 16), new Vector2(180, 64), "Rotate", () => ui.Placement.Rotate());
            place = Pill("place", new Vector2(0, 16), new Vector2(180, 64), "Place", () => ui.Placement.Confirm());
            cancel = Pill("cancel", new Vector2(200, 16), new Vector2(180, 64), "Cancel", () => ui.Placement.Cancel());
            undo = Pill("undo", new Vector2(370, 16), new Vector2(130, 64), "Undo", () => ui.UndoLast());
            // Find hero: a small round button above the stick; the camera glides back to him.
            findHero = Round("find hero", Vector2.zero, 72, "Find hero", 12, () => ui.FindHero());
            findHero.GetComponent<RectTransform>().Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(60, 270), new Vector2(72, 72));
            place.GetComponent<Image>().color = UiKit.Good;

            // The thin line from the finger to the spot it drives, and a dot on that spot.
            link = UiKit.Image("finger link", root, new Color(1f, 1f, 1f, 0.75f)).rectTransform;
            link.anchorMin = link.anchorMax = new Vector2(0.5f, 0.5f);
            link.pivot = new Vector2(0.5f, 0f);
            linkDot = UiKit.Image("finger dot", root, new Color(1f, 1f, 1f, 0.9f), UiKit.Circle).rectTransform;
            linkDot.anchorMin = linkDot.anchorMax = new Vector2(0.5f, 0.5f);
            linkDot.sizeDelta = new Vector2(14, 14);
            ShowLink(false, Vector2.zero, Vector2.zero);
        }

        void ShowLink(bool on, Vector2 finger, Vector2 pick)
        {
            link.gameObject.SetActive(on);
            linkDot.gameObject.SetActive(on);
            if (!on) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, finger, null, out var a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, pick, null, out var b);
            var d = b - a;
            link.localPosition = a;
            link.sizeDelta = new Vector2(3f, d.magnitude);
            link.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg);
            linkDot.localPosition = b;
        }

        Button Round(string name, Vector2 fromBottomRight, float size, string label, int font, System.Action onClick)
        {
            var b = UiKit.Button(name, root, label, font, onClick);
            var img = b.GetComponent<Image>();
            img.sprite = UiKit.Circle;
            img.transform.GetChild(0).GetComponent<Image>().sprite = UiKit.Circle;
            b.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), fromBottomRight, new Vector2(size, size));
            var t = b.GetComponentInChildren<Text>();
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.rectTransform.Fill(18f);
            return b;
        }

        Button Pill(string name, Vector2 fromBottomCentre, Vector2 size, string label, System.Action onClick)
        {
            var b = UiKit.Button(name, root, label, 22, onClick);
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), fromBottomCentre, size);
            return b;
        }

        void Stick(PointerEventData d)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stickBase, d.position, d.pressEventCamera, out var local);
            float r = stickBase.sizeDelta.x / 2f;
            var v = Vector2.ClampMagnitude(local, r);
            knob.anchoredPosition = v;
            StickDirection = v / r;   // screen up is map north under the default camera; shift-world turns it by the camera's yaw
        }

        // Turns the raw finger (seen by Unity as a mouse) into what the world tools should see.
        public UiInput Shape(UiInput raw, UiState s, PlacementTool placement, System.Action<int> longPressSelect, System.Func<Vector2, Picked> pickAt)
        {
            var o = raw;
            o.rightDown = false;   // the Act button does the right click
            if (placement.Active && !placement.DrawsRow && (placement.Row.mode == PlaceMode.Point || placement.Row.mode == PlaceMode.Splitter || placement.Row.mode == PlaceMode.Gate || placement.Stamp != null))
            {
                // The ghost starts at the screen centre and one finger drags it.
                if (ghostScreen.x < 0) ghostScreen = new Vector2(Screen.width / 2f, Screen.height / 2f);
                gate.Reset();
                // A finger that starts near the ghost, or near the spot below it that would drive it,
                // moves it; anywhere else it pans the map. A slide carries the ghost above the finger;
                // a quick tap drops it under the finger.
                if (raw.leftDown && !raw.overUi)
                {
                    float lift = ui.PickLiftAt(raw.mouse), zone = Screen.height * 0.18f;
                    if ((raw.mouse - ghostScreen).magnitude < zone || (raw.mouse - (ghostScreen - Vector2.up * lift)).magnitude < zone)
                    { dragging = true; dragAiming = false; dragLift = lift; dragFrom = raw.mouse; dragAt = Time.unscaledTime; }
                }
                if (dragging && raw.leftHeld)
                {
                    if (PickLift.Aiming((raw.mouse - dragFrom).magnitude, Time.unscaledTime - dragAt)) dragAiming = true;
                    if (dragAiming) ghostScreen = raw.mouse + Vector2.up * dragLift;
                }
                if (raw.leftUp || !raw.leftHeld)
                {
                    if (dragging && !dragAiming) ghostScreen = raw.mouse;
                    dragging = dragAiming = false;
                }
                ghostScreen.x = Mathf.Clamp(ghostScreen.x, 0, Screen.width); ghostScreen.y = Mathf.Clamp(ghostScreen.y, 0, Screen.height);
                ShowLink(dragAiming, raw.mouse, ghostScreen);
                o.mouse = ghostScreen;
                o.leftDown = o.leftUp = false; o.leftHeld = false;
                return o;
            }
            ghostScreen = new Vector2(-1, -1);
            if (placement.Active)
            {
                // Belts, walls, rows, the copy box and take down: the tools read the lifted spot.
                var f = gate.Step(raw.mouse.x, raw.mouse.y, raw.leftDown, raw.leftHeld, raw.leftUp, raw.overUi, Input.touchCount >= 2, Time.unscaledTime,
                    raw.leftDown && !raw.overUi ? ui.PickLiftAt(raw.mouse) : 0f);
                o.mouse = new Vector2(f.x, f.y);
                o.leftDown = f.down; o.leftHeld = f.held; o.leftUp = f.up;
                if (f.world) o.overUi = false;
                ShowLink(gate.Aiming, raw.mouse, o.mouse);
            }
            else { gate.Reset(); ShowLink(false, Vector2.zero, Vector2.zero); }
            // Drawing a belt: a second finger tapping the screen drops a waypoint where the drawing
            // finger is now (the phone's right click), for a deliberate detour.
            if (placement.Active && placement.Dragging && placement.Row.mode == PlaceMode.Belt && Input.touchCount >= 2 && Input.GetTouch(1).phase == TouchPhase.Began)
                o.rightDown = true;
            if (placement.Active) return o;   // belts, walls and rows: the finger draws; dismantle: the finger points

            // No tool: a long press opens the panel of what is under the finger; a short tap on empty
            // ground clears the selection and closes the load menu.
            if (raw.leftDown && !raw.overUi) { pressAt = Time.unscaledTime; pressPos = raw.mouse; pressMoved = false; }
            if (pressAt > 0 && raw.leftUp && !pressMoved && Time.unscaledTime - pressAt < LongPress)
            {
                var tapped = pickAt(raw.mouse);
                if (tapped.kind == Picked.Kind.None || tapped.kind == Picked.Kind.Node) OnEmptyTap?.Invoke();
            }
            if (pressAt > 0 && raw.leftHeld && (raw.mouse - pressPos).magnitude > 24f) pressMoved = true;
            if (pressAt > 0 && raw.leftHeld && !pressMoved && Time.unscaledTime - pressAt > LongPress)
            {
                var hit = pickAt(raw.mouse);
                if (hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Wall || hit.kind == Picked.Kind.Unit) longPressSelect(hit.id);
                pressAt = -1f;
            }
            if (!raw.leftHeld) pressAt = -1f;
            o.leftDown = o.leftUp = false; o.leftHeld = false;
            return o;
        }

        // What Act does right now: the nearest thing within 2 m of the hero that takes an action.
        void PickAct(UiState s)
        {
            var h = s.hero;
            actNow = null;
            string label = "Act";
            float best = float.MaxValue;
            void Offer(float d, string text, System.Action a) { if (d <= ActRange && d < best) { best = d; label = text; actNow = a; } }
            float Edge(Vector2 p, float size) => Mathf.Max(0f, (p - h.pos).magnitude - size / 2f);

            if (!h.dead)
            {
                bool carrying = h.Carrying;
                Offer(Edge(s.hearthfire.pos, 3f), carrying ? "Put in pile" : "Load", () =>
                {
                    if (carrying) ui.SendHero(new HeroUnload { targetId = s.hearthfire.id });
                    else ui.OpenLoadMenu(s.hearthfire.id, s.hearthfire.pos);
                });
                foreach (var b in s.buildings)
                {
                    if (b.wrecked) continue;
                    var row = catalog.Row(b.kind);
                    float d = Edge(b.pos, row != null ? row.size : 2f);
                    int id = b.id; var pos = b.pos;
                    if (b.kind == "storehouse")
                        Offer(d, carrying ? "Put in store" : "Load", () => { if (carrying) ui.SendHero(new HeroUnload { targetId = id }); else ui.OpenLoadMenu(id, pos); });
                    else if (carrying && b.hasHopper)
                    {
                        bool takes = false;
                        for (int c = 0; c < 2; c++) { var it = h.ItemAt(c); if (it != null && h.CountAt(c) > 0 && (b.accepts.Count == 0 || b.accepts.Contains(it) || b.hopper.item == it)) takes = true; }
                        if (takes) Offer(d, "Unload into " + (row != null ? row.label.ToLower() : b.kind), () => ui.SendHero(new HeroUnload { targetId = id }));
                    }
                }
                foreach (var w in s.walls)
                {
                    if (w.unbreakable || w.hp >= w.maxHp || h.Count(w.repairItem) <= 0) continue;
                    float d = Picked.DistToSegment(h.pos, w.from, w.to);
                    int id = w.id; var row = catalog.Row(w.kind);
                    Offer(d, "Mend " + (row != null ? row.label.ToLower() : "wall"), () => ui.SendHero(new HeroUnload { targetId = id }));
                }
                foreach (var n in s.nodes)
                {
                    float d = Mathf.Max(0f, (n.pos - h.pos).magnitude - n.radius);
                    int id = n.id; string kind = n.kind;
                    Offer(d, "Gather " + (kind == "woods" ? "wood" : kind == "quarry" ? "stone" : kind), () => ui.SendHero(new HeroGather { nodeId = id }));
                }
            }
            actText.text = label;
            act.interactable = actNow != null;
        }

        public void Refresh(UiState s, PlacementTool placement, BuildBar bar)
        {
            PickAct(s);
            weaponText.text = s.hero.weapon == UiWeapon.Bow ? "Bow" : "Sword";
            bool tool = placement.Active;
            if (tool) DrawerOpen = false;
            bool buildMode = tool || DrawerOpen;
            build.gameObject.SetActive(!tool);
            place.gameObject.SetActive(tool);
            cancel.gameObject.SetActive(tool);
            undo.gameObject.SetActive((tool || DrawerOpen) && placement.CanUndo);
            // Take down on a belt: the Rotate slot becomes Whole run.
            bool dismantle = tool && placement.Row.mode == PlaceMode.Dismantle;
            rotate.gameObject.SetActive(tool && (!dismantle || placement.TargetIsBelt));
            rotate.GetComponentInChildren<Text>().text = dismantle ? "Whole run" : "Rotate";
            if (dismantle != rotateIsRun)
            {
                rotateIsRun = dismantle;
                rotate.onClick.RemoveAllListeners();
                if (dismantle) rotate.onClick.AddListener(() => ui.Placement.ConfirmRun());
                else rotate.onClick.AddListener(() => ui.Placement.Rotate());
            }
            cancel.GetComponentInChildren<Text>().text = placement.placedSome ? "Done" : "Cancel";
            place.interactable = tool && placement.WaitingForPlace;
            place.GetComponentInChildren<Text>().text = tool && placement.Row.mode == PlaceMode.Dismantle ? (placement.TargetIsBelt ? "This piece" : "Take down") : "Place";
            // The bar is a drawer: shown only while open, above the Build button.
            bar.Root.gameObject.SetActive(DrawerOpen);
            // The open drawer owns the bottom of the screen: the stick and the round buttons step
            // aside, and the bar shrinks to fit the screen's width.
            // Build mode: the hero takes no order, so his controls step aside.
            stickBase.gameObject.SetActive(!buildMode);
            act.gameObject.SetActive(!buildMode);
            weapon.gameObject.SetActive(!buildMode);
            if (buildMode) { StickDirection = Vector2.zero; knob.anchoredPosition = Vector2.zero; }
            float room = ((RectTransform)root.parent).rect.width - 16f;
            float k = Mathf.Min(1f, room / Mathf.Max(1f, bar.Root.sizeDelta.x));
            bar.Root.localScale = new Vector3(k, k, 1);
            bar.Root.anchoredPosition = new Vector2(0, 92);
            build.GetComponentInChildren<Text>().text = DrawerOpen ? "Close" : "Build";
        }

        public void Close() => DrawerOpen = false;
    }
}
