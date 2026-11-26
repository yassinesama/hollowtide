using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Units you can command, Age of Mythology style but simple (docs/DESIGN.md, 10 Nov):
    // - the selection holds the hero and units together (click, shift click, drag box), a right
    //   click moves all of them;
    // - a double click on a unit or building takes every one of that kind on the screen;
    // - Ctrl (Cmd) and 1 to 9 keep the selection as a group, the number alone takes it back, small
    //   chips at the bottom show the groups and their counts;
    // - a click on an enemy with units, the hero or a tower selected attacks it (a sword cursor);
    // - M then a click is an attack-move (crossed swords), Escape lets go (A stays the camera's);
    // - every order says its voice line through UiVoice (feel owns the clips).
    public partial class HollowtideUI
    {
        readonly SavedGroups savedGroups = new SavedGroups();
        GroupChips chips;
        SwordCursor sword;
        bool attackArmed;
        // The hero clicked on his own (11 Nov): he is the selection, so a click on an enemy attacks with
        // him. Nothing selected (heroPicked false) leaves the enemy click to the enemy card.
        bool heroPicked;
        string materialWanted;           // the item of the rock or tree under the pointer that the hero can gather (cosmetic-world, 25 Nov)
        int swordWanted;                 // 0 none, 1 a sword (attack this one), 2 crossed swords (attack-move)
        float lastClickTime = -9f;
        Vector2 lastClickAt;
        GroupMember? lastClickMember;

        public bool AttackMoveArmed => attackArmed;
        public int SwordKind => swordWanted;
        public bool HeroPicked => heroPicked;
        // FTT-296: the hero's aura ring is drawn only while the screens ask for it: he is picked and alive. (No hero skill is aimed from the
        // screens yet; when one is, its aiming state joins here, in this one flag.)
        public bool HeroAuraWanted => heroPicked && Game != null && !Game.State.hero.dead;
        // For the screenshot log: "hero:-1,archer:104".
        public string SelectionWords => Game == null ? "" : string.Join(",", Selected(Game.State, true).ConvertAll(m => m.type + ":" + m.id));
        public int SavedCount(int n) => savedGroups.Count(n);
        public void ClearSavedGroups() => savedGroups.ClearAll();
        public string BannerWakes => banners != null ? banners.WakesWords : null;   // the dusk banner's waking line (10 Nov)

        bool IsTower(string kind) { var r = Catalog.Row(kind); return r != null && r.isTower; }

        void MakeOrderParts()
        {
            if (chips != null) return;
            chips = new GroupChips(safeRoot, bar.Root.sizeDelta.y + 14f, n => { var s = Game.State; Recall(n, s); });
            sword = new SwordCursor(canvas);
        }

        // What is selected now as members. heroWhenNone: nothing selected means the hero (that is how
        // the game plays, a right click drives him).
        List<GroupMember> Selected(UiState s, bool heroWhenNone)
        {
            if (group != null && group.Active) return new List<GroupMember>(group.Members);
            var list = new List<GroupMember>();
            if (selection != null && selection.SelectedId != 0)
            {
                var m = MemberOf(selection.SelectedId, selection.SelectedIsUnit, s);
                if (m != null) list.Add(m.Value);
            }
            else if ((heroPicked || heroWhenNone) && !s.hero.dead) list.Add(OrderPlan.Hero);
            return list;
        }

        GroupMember? MemberOf(int id, bool unit, UiState s)
        {
            var one = new List<int> { id };
            var none = new List<int>();
            var list = unit ? GroupPanel.From(s, Catalog, none, none, one, null) : GroupPanel.From(s, Catalog, one, one, none, null);
            return list.Count > 0 ? list[0] : (GroupMember?)null;
        }

        // One member is the normal selection (the hero alone is no selection), several the group panel.
        void SetSelected(List<GroupMember> list, UiState s, bool voice)
        {
            selection.Clear(); group.Clear(); enemyGroup?.Clear();
            attackArmed = false;
            heroPicked = false;
            if (list.Count == 1)
            {
                var m = list[0];
                if (m.thing != GroupThing.Hero) selection.Select(m.id, m.thing == GroupThing.Unit);
                else heroPicked = true;
            }
            else if (list.Count > 1) group.Set(list);
            if (voice) UiVoice.Say(OrderPlan.VoiceKind(list), UiVoice.Select);
        }

        // The screen point of this frame's clicks, for picking on the drawn bodies (set in WorldClicks).
        Vector2 pickScreen;

        // On the hero: his drawn body when the game can tell (11 Nov), else within 0.9 m of his ground spot.
        bool NearHero(UiState s, Vector2 ground) => !s.hero.dead
            && ((Game != null && Game.IsOverHero(pickScreen)) || (s.hero.pos - ground).sqrMagnitude < 0.9f * 0.9f);

        // The member under the click: a unit first, then the hero, then a building or wall piece.
        GroupMember? MemberAt(Picked hit, Vector2 ground, UiState s)
        {
            if (hit.kind == Picked.Kind.Unit) return MemberOf(hit.id, true, s);
            if (NearHero(s, ground)) return OrderPlan.Hero;
            if (hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Wall) return MemberOf(hit.id, false, s);
            return null;
        }

        // A seen enemy under the mouse, 0 when none.
        int EnemyAt(UiState s, Vector2 ground, out Vector2 at)
        {
            int best = 0; float bestD = 1.1f * 1.1f; at = ground;
            // The drawn body under the mouse first (11 Nov): a flyer high up or a golem's chest picks too.
            if (Game != null && Game.TryPickEnemy(pickScreen, out int picked))
                for (int i = 0; i < s.enemyCount; i++)
                    if (s.enemies[i].id == picked && (IsSeen == null || IsSeen(s.enemies[i].pos))) { at = s.enemies[i].pos; return picked; }
            for (int i = 0; i < s.enemyCount; i++)
            {
                var p = s.enemies[i].pos;
                float d = (p - ground).sqrMagnitude;
                if (d >= bestD || (IsSeen != null && !IsSeen(p))) continue;
                bestD = d; best = s.enemies[i].id; at = p;
            }
            return best;
        }

        // A left click: only what is selected attacks (nothing selected opens the enemy card, 11 Nov).
        bool CanAttackNow(UiState s) => OrderPlan.CanAttack(Selected(s, false), IsTower);
        // A right click (13 Nov, Yassine: "When I click on a mob with the hero, it is still a click on the floor"): the
        // hero is the one driven when nothing is selected, so a right click on an enemy attacks with him.
        bool CanAttackRight(UiState s) => OrderPlan.CanAttack(Selected(s, true), IsTower);

        int attackRingId;   // the enemy the last attack order went at: a ring on it until another order or its death

        void AttackOne(UiState s, int enemyId, Vector2 at, bool heroWhenNone = false)
        {
            var sel = Selected(s, heroWhenNone);
            var cmd = new AttackTarget { enemyId = enemyId };
            cmd.ids.AddRange(OrderPlan.AttackIds(sel, s.hero.id, IsTower));
            if (cmd.ids.Count > 0) { Send(cmd, at); attackRingId = enemyId; }
            else Debug.LogWarning("ui: attack on " + enemyId + " not sent, no id to send (hero id " + s.hero.id + ")");
            UiVoice.Say(OrderPlan.VoiceKind(sel), UiVoice.Attack);
        }

        void AttackMoveTo(UiState s, Vector2 pos)
        {
            var sel = Selected(s, false);
            var cmd = new AttackMove { pos = pos };
            cmd.ids.AddRange(OrderPlan.MoveIds(sel, s.hero.id));
            if (s.hero.id == 0 && OrderPlan.HasHero(sel)) Send(new HeroMove { pos = pos });
            if (cmd.ids.Count > 0) Send(cmd, pos);
            UiVoice.Say(OrderPlan.VoiceKind(sel), UiVoice.Attack);
            hero.MarkMove(pos);
        }

        // Every one of that kind whose middle is on the screen and in sight.
        List<GroupMember> AllOnScreen(GroupMember like, UiState s)
        {
            var cam = Cam;
            var b = new List<int>(); var u = new List<int>(); var none = new List<int>();
            bool OnScreen(Vector2 p)
            {
                if (cam == null) return true;
                var q = cam.WorldToScreenPoint(Ghost.Ground(p, 1f));
                return q.z > 0 && q.x >= 0 && q.y >= 0 && q.x <= Screen.width && q.y <= Screen.height;
            }
            if (like.thing == GroupThing.Unit) { for (int i = 0; i < s.unitCount; i++) if (OnScreen(s.units[i].pos)) u.Add(s.units[i].id); }
            else foreach (var x in s.buildings) if (OnScreen(x.pos)) b.Add(x.id);
            var all = GroupPanel.From(s, Catalog, b, none, u, IsSeen);
            all.RemoveAll(m => m.thing != like.thing || m.type != like.type);
            if (!all.Exists(m => m.id == like.id)) all.Insert(0, like);
            return all;
        }

        // Left click with nothing in hand. True when the click was an order or a selection made here.
        bool OrderClick(UiInput input, Picked hit, Vector2 ground, UiState s)
        {
            int enemy = EnemyAt(s, ground, out var enemyAt);
            if (enemy != 0 && CanAttackNow(s) && !watching) { AttackOne(s, enemy, enemyAt); return true; }
            var m = MemberAt(hit, ground, s);
            // An enemy with nothing that can attack it selected (or in a film, where nothing attacks): its card (11 Nov).
            if (enemy != 0 && m == null) { if (!EnemyDoubleClick(s, enemy, input.mouse)) OpenEnemyCard(s, enemy); return true; }   // twice: every one of that kind (19 Nov)
            float now = Time.unscaledTime;
            bool dbl = m != null && lastClickMember != null && m.Value.thing != GroupThing.Hero && m.Value.thing != GroupThing.Wall
                && lastClickMember.Value.thing == m.Value.thing && lastClickMember.Value.type == m.Value.type
                && OrderPlan.IsDouble(lastClickTime, lastClickAt.x, lastClickAt.y, now, input.mouse.x, input.mouse.y);
            lastClickTime = dbl ? -9f : now; lastClickAt = input.mouse; lastClickMember = m;
            if (dbl) { SetSelected(AllOnScreen(m.Value, s), s, true); return true; }
            if (input.shift && m != null) { SetSelected(OrderPlan.Toggle(Selected(s, true), m.Value), s, true); return true; }
            if (m != null && (m.Value.thing == GroupThing.Hero || m.Value.thing == GroupThing.Unit)) { SetSelected(new List<GroupMember> { m.Value }, s, true); return true; }
            return false;
        }

        // Right click with walkers selected: on an enemy they attack it, elsewhere they walk there.
        // Nothing selected: the hero (13 Nov fix; before it this returned false at once and hero.World walked him to the
        // ground under the enemy, 147 HeroMove and no AttackTarget in Yassine's 18:51 run).
        bool OrderRightClick(UiInput input, Vector2 ground, UiState s)
        {
            if (Selected(s, true).Count == 0) return false;
            int enemy = EnemyAt(s, ground, out var enemyAt);
            if (enemy != 0 && CanAttackRight(s)) { AttackOne(s, enemy, enemyAt, true); return true; }
            attackRingId = 0;   // any other right click is another order
            if (Selected(s, false).Count == 0) return false;   // the hero alone: hero.World walks him
            if (group.TryMove(ground, s)) return true;
            if (selection.SelectedId != 0 && selection.SelectedIsUnit)
            {
                var mv = new MoveUnits { pos = ground };
                mv.ids.Add(selection.SelectedId);
                Send(mv, ground);
                UiVoice.Say(OrderPlan.VoiceKind(Selected(s, false)), UiVoice.Move);
                return true;
            }
            return false;
        }

        // A arms, a left click sends, Escape or a right click lets go. True when the frame is taken.
        bool AttackMoveFrame(UiInput input, Vector2? ground, UiState s, ref string cursorText)
        {
            if (input.attackKey && !input.overUi && OrderPlan.CanMove(Selected(s, false))) attackArmed = true;
            if (!attackArmed) return false;
            if (!OrderPlan.CanMove(Selected(s, false)) || input.cancel || input.rightDown) { attackArmed = false; return input.cancel; }
            cursorText = "Attack-move: click a spot. Esc cancels";
            swordWanted = 2;
            if (input.leftDown && ground != null && !input.overUi) { AttackMoveTo(s, ground.Value); attackArmed = false; }
            return true;
        }

        // The number keys with Ctrl (Cmd) keep the selection, with Alt they take it back (16 Nov: a plain number opens the bar's
        // group, Yassine's "press 1 and then 1, I get the belt").
        bool GroupKey(UiInput input, UiState s)
        {
            int n = input.numberKey;
            if (n <= 0) return false;
            if (input.groupSave)
            {
                var sel = Selected(s, true);
                savedGroups.Save(n, sel);
                Say(sel.Count == 0 ? "Group " + n + " cleared" : "Group " + n + ": " + GroupPlan.Counted(sel.Count, "thing"));
                return true;
            }
            if (savedGroups.Count(n) == 0) return false;
            Recall(n, s);
            return true;
        }

        void Recall(int n, UiState s)
        {
            if (savedGroups.Count(n) == 0) return;
            SetSelected(savedGroups.Get(n), s, true);
        }

        // Each frame: dead ones leave the groups, the chips follow, the sword cursor shows.
        void OrdersFrame(UiState s, UiInput input)
        {
            MakeOrderParts();
            savedGroups.Prune(m => m.thing == GroupThing.Hero ? true
                : m.thing == GroupThing.Unit ? UnitIsAlive(s, m.id)
                : m.thing == GroupThing.Wall ? s.walls.Exists(w => w.id == m.id) || s.wallRuins.Exists(r => r.id == m.id)
                : s.buildings.Exists(b => b.id == m.id));
            chips.Refresh(savedGroups, IsTouch);
            bool pointer = !(input.overUi || IsTouch);
            sword.Show(pointer ? swordWanted : 0, input.mouse, pointer ? (materialWanted ?? hero.HalfItem) : null, pointer ? hero.HalfArrow : 0);
        }

        static bool UnitIsAlive(UiState s, int id)
        {
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == id) return true;
            return false;
        }
    }

    // The saved groups along the bottom: "1" and the count, a click takes the group back.
    public class GroupChips
    {
        const float W = 46f, H = 30f, Gap = 4f;
        readonly RectTransform root;
        readonly Button[] buttons = new Button[SavedGroups.Slots + 1];
        readonly Text[] texts = new Text[SavedGroups.Slots + 1];

        public RectTransform Root => root;

        public GroupChips(Transform parent, float bottom, System.Action<int> onClick)
        {
            root = UiKit.Rect("GroupChips", parent).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(10, H));
            for (int i = 1; i <= SavedGroups.Slots; i++)
            {
                int n = i;
                var b = UiKit.Button("group chip " + i, root, "", 15, () => onClick(n));
                buttons[i] = b;
                texts[i] = b.GetComponentInChildren<Text>();
                texts[i].supportRichText = true;
                b.gameObject.SetActive(false);
            }
        }

        public void Refresh(SavedGroups groups, bool touch)
        {
            int shown = 0;
            for (int i = 1; i <= SavedGroups.Slots; i++)
            {
                int c = groups.Count(i);
                bool on = c > 0 && !touch;
                buttons[i].gameObject.SetActive(on);
                if (!on) continue;
                texts[i].text = "<color=#ffd34d><size=12>" + i + "</size></color>  " + c;
                buttons[i].GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(shown * (W + Gap), 0), new Vector2(W, H));
                shown++;
            }
            root.sizeDelta = new Vector2(Mathf.Max(10f, shown * (W + Gap) - Gap), H);
            root.gameObject.SetActive(shown > 0);
        }
    }

    // A small sword drawn in code (no picture file) that follows the mouse: one sword over an enemy
    // that a click attacks, two crossed while the attack-move is armed. The arrow hides meanwhile.
    public class SwordCursor
    {
        const int Px = 32;
        readonly Image image, itemImage;
        readonly Sprite one, crossed;
        readonly Canvas canvas;
        int showing;
        string showingItem;
        const float ItemPx = 40f;

        public SwordCursor(Canvas canvas)
        {
            this.canvas = canvas;
            one = Make(false);
            crossed = Make(true);
            image = UiKit.Image("SwordCursor", canvas.transform, Color.white);
            image.raycastTarget = false;
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.sizeDelta = new Vector2(Px, Px);
            image.gameObject.SetActive(false);
            // 25 Nov (cosmetic-world, Yassine: "when hovering resources, the cursor changes to see the material we can collect"): the
            // item's own picture, the same one the piles and cards use, in place of the arrow.
            itemImage = UiKit.Image("ItemCursor", canvas.transform, Color.white);
            itemImage.raycastTarget = false;
            itemImage.preserveAspect = true;
            var ir = itemImage.rectTransform;
            ir.anchorMin = ir.anchorMax = Vector2.zero;
            ir.pivot = new Vector2(0.15f, 0.85f);
            ir.sizeDelta = new Vector2(ItemPx, ItemPx);
            itemImage.gameObject.SetActive(false);
        }

        // item: the material under the pointer that the hero can collect (null none); a sword, when one is wanted, comes first.
        // arrow (FTT-169): 0 none, 1 a red arrow down (put in), 2 a blue arrow up (take out), drawn beside the item or the pointer.
        public void Show(int kind, Vector2 mouse, string item = null, int arrow = 0)
        {
            if (kind != 0) { item = null; arrow = 0; }
            ShowArrow(arrow, mouse, item != null);
            if (item != showingItem)
            {
                showingItem = item;
                itemImage.gameObject.SetActive(item != null);
                if (item != null) UiIcons.Apply(itemImage, UiIcons.Group.Items, item, Color.white);
                Cursor.visible = item == null && kind == 0;
            }
            if (item != null)
            {
                float k2 = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
                itemImage.rectTransform.anchoredPosition = mouse / k2;
                itemImage.rectTransform.SetAsLastSibling();
            }
            if (kind != showing)
            {
                showing = kind;
                image.gameObject.SetActive(kind != 0);
                if (kind != 0) image.sprite = kind == 1 ? one : crossed;
                Cursor.visible = kind == 0 && item == null;
            }
            if (kind == 0) return;
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            var rt = image.rectTransform;
            // One sword: its tip on the mouse. Crossed: centred on it.
            rt.pivot = kind == 1 ? new Vector2(0.05f, 0.95f) : new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = mouse / k;
            rt.SetAsLastSibling();
        }

        // The half arrow: one white up arrow sprite, tinted red or blue, turned over for "in".
        static readonly Color InRed = new Color(0.9f, 0.2f, 0.2f, 1f), OutBlue = new Color(0.25f, 0.5f, 1f, 1f);
        Image arrowImage;
        void ShowArrow(int arrow, Vector2 mouse, bool withItem)
        {
            if (arrow == 0) { if (arrowImage != null) arrowImage.gameObject.SetActive(false); return; }
            if (arrowImage == null)
            {
                arrowImage = UiKit.Image("HalfArrow", canvas.transform, Color.white);
                arrowImage.raycastTarget = false;
                arrowImage.sprite = MakeArrow();
                var r = arrowImage.rectTransform;
                r.anchorMin = r.anchorMax = Vector2.zero;
                r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(Px, Px);
            }
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            arrowImage.gameObject.SetActive(true);
            arrowImage.color = arrow == 1 ? InRed : OutBlue;
            arrowImage.rectTransform.localEulerAngles = new Vector3(0f, 0f, arrow == 1 ? 180f : 0f);
            var off = withItem ? new Vector2(ItemPx * 0.95f, -ItemPx * 0.95f) : new Vector2(22f, -26f);   // beside the item's picture, or the pointer
            arrowImage.rectTransform.anchoredPosition = mouse / k + off;
            arrowImage.rectTransform.SetAsLastSibling();
        }

        // The blank point filtered square both cursor pictures are drawn into, and the dark one pixel edge they share.
        static Texture2D NewTexture(out Color32[] px, out Color32 edge)
        {
            px = new Color32[Px * Px];
            edge = new Color32(20, 16, 12, 255);
            return new Texture2D(Px, Px, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        }

        static Sprite MakeArrow()
        {
            var tex = NewTexture(out var px, out var edge);
            var white = new Color32(255, 255, 255, 255);
            // An up arrow: a triangle head over a bar, a dark edge one pixel wide round it.
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    int dx = Mathf.Abs(x - Px / 2);
                    bool head = y >= 14 && y <= 28 && dx <= (28 - y);
                    bool bar = y >= 3 && y < 14 && dx <= 3;
                    bool inHead = y >= 15 && y <= 27 && dx <= (27 - y);
                    bool inBar = y >= 4 && y < 15 && dx <= 2;
                    if (inHead || inBar) px[y * Px + x] = white;
                    else if (head || bar) px[y * Px + x] = edge;
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, Px, Px), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite Make(bool twin)
        {
            var tex = NewTexture(out var px, out var edge);
            var steel = new Color32(222, 228, 236, 255);
            var guard = new Color32(255, 211, 77, 255);
            var grip = new Color32(120, 72, 40, 255);
            for (int pass = 0; pass < 2; pass++)
                for (int t = 0; t < (twin ? 2 : 1); t++)
                {
                    bool flip = t == 1;
                    int grow = pass == 0 ? 1 : 0;
                    Line(px, 3, 28, 20, 11, 1 + grow, pass == 0 ? edge : steel, flip);   // blade, tip top left
                    Line(px, 16, 8, 23, 15, 1 + grow, pass == 0 ? edge : guard, flip);   // cross guard
                    Line(px, 22, 9, 26, 5, 1 + grow, pass == 0 ? edge : grip, flip);     // grip
                    Line(px, 27, 4, 27, 4, 1 + grow, pass == 0 ? edge : guard, flip);    // pommel
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, Px, Px), new Vector2(0.5f, 0.5f), 100f);
        }

        static void Line(Color32[] px, int x0, int y0, int x1, int y1, int r, Color32 c, bool flip)
        {
            int n = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), 1);
            for (int i = 0; i <= n; i++)
            {
                int cx = Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)n)), cy = Mathf.RoundToInt(Mathf.Lerp(y0, y1, i / (float)n));
                if (flip) cx = Px - 1 - cx;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (dx * dx + dy * dy > r * r + 1) continue;
                        int x = cx + dx, y = cy + dy;
                        if (x >= 0 && y >= 0 && x < Px && y < Px) px[y * Px + x] = c;
                    }
            }
        }
    }
}
