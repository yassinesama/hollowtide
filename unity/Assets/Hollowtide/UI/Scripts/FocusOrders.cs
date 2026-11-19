using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Focus orders and the enemy card (docs/DESIGN.md, 11 Nov):
    // - a "Focus first" row sits on top of the bottom left panel whenever the selection holds something
    //   that shoots (units, towers, the hero, or a mix): nearest, boss, flyers, archers, weakest. The
    //   word they all share is lit; a click on the lit one clears it (SetFocus with no rule);
    // - a click on an enemy with nothing selected opens its card above the hero panel: name, health,
    //   damage, speed, what it resists, what it is weak to, its special and the wait before the next one.
    public partial class HollowtideUI
    {
        FocusRow focusRow;
        EnemyCardPanel enemyCard;
        readonly List<string> focusSeen = new List<string>();
        readonly List<int> focusIds = new List<int>();

        // For the screenshot log: the open card's enemy id (0 when closed) and the lit focus word.
        public int EnemyCardId => enemyCard != null ? enemyCard.EnemyId : 0;
        // The enemy under the mouse each frame, 0 for none (world draws its reach and dome rings on hover).
        public int EnemyHoverId { get; private set; }
        public string EnemyChipWords => enemyCard != null ? enemyCard.ChipWords : "";   // shots
        public string FocusLit => focusRow != null && focusRow.Shown ? focusRow.Lit ?? "none" : null;
        public string FocusRowPictures => focusRow != null && focusRow.Shown ? focusRow.PictureKeys : null;   // shots: the row's pictures
        string FocusTip => focusRow != null ? focusRow.HoverTip : null;

        void MakeFocusParts()
        {
            if (focusRow != null) return;
            focusRow = new FocusRow(safeRoot, slot =>
            {
                // A slot means the same for everyone it fits (19 Nov): a target rule for towers and units (it clears their focus word,
                // as on the card), the word of the same meaning for the hero; a focus word for all. The lit word clears.
                var s = Game.State;
                var (ri, word) = FocusPlan.TowerRow[slot];
                bool again = slot == focusRow.LitSlot;
                var withRule = focusIds.FindAll(id => id != s.hero.id);
                bool heroIn = focusIds.Contains(s.hero.id) && s.hero.id != 0;
                if (ri >= 0)
                {
                    foreach (var id in withRule) Send(new SetTargetRule { id = id, rule = (UiTargetRule)ri });
                    var clear = new SetFocus { rule = null };
                    foreach (var id in withRule) if (!string.IsNullOrEmpty(FocusOf(s, id))) clear.ids.Add(id);
                    if (clear.ids.Count > 0) Send(clear);
                    string hw = FocusPlan.HeroWord(slot);
                    if (heroIn && hw != null) { var hc = new SetFocus { rule = again ? null : hw }; hc.ids.Add(s.hero.id); Send(hc); }
                }
                else
                {
                    var cmd = new SetFocus { rule = again ? null : word };
                    cmd.ids.AddRange(focusIds);
                    if (cmd.ids.Count > 0) Send(cmd);
                }
            });
            enemyCard = new EnemyCardPanel(statsCard.Card, Catalog);
            enemyCard.OnAttack = enemyId =>
            {
                if (cardHeroId == 0) return;
                var cmd = new AttackTarget { enemyId = enemyId };
                cmd.ids.Add(cardHeroId);
                Send(cmd);
                UiVoice.Say(OrderPlan.VoiceKind(new List<GroupMember> { OrderPlan.Hero }), UiVoice.Attack);
                enemyCard.Close();
            };
        }

        // The hero's id while he can fight, for the card's attack button.
        int cardHeroId;

        // Opens the card for a seen enemy and drops the selection.
        void OpenEnemyCard(UiState s, int enemyId)
        {
            MakeFocusParts();
            SetSelected(new List<GroupMember>(), s, false);
            enemyCard.Open(enemyId);
        }

        readonly List<int> slotsSeen = new List<int>();
        // The slot one holder lights: a tower or unit by its rule and focus word, the hero by its word.
        int SlotOf(UiState s, int id)
        {
            if (id != 0 && id == s.hero.id) return FocusPlan.SlotOf(false, 0, s.hero.focus);
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == id) return FocusPlan.SlotOf(true, (int)s.units[i].targetRule, s.units[i].focus);
            var b = s.buildings.Find(x => x.id == id);
            return b != null ? FocusPlan.SlotOf(true, (int)b.targetRule, b.focus) : -1;
        }

        // The current focus of one holder: the hero, a unit or a tower.
        string FocusOf(UiState s, int id)
        {
            if (id != 0 && id == s.hero.id) return s.hero.focus;
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == id) return s.units[i].focus;
            var b = s.buildings.Find(x => x.id == id);
            return b != null ? b.focus : null;
        }

        void FocusFrame(UiState s, UiInput input, bool ended)
        {
            MakeFocusParts();
            cardHeroId = !ended && !s.hero.dead ? s.hero.id : 0;
            // Who would take the order: the selection, or the hero when nothing is selected.
            focusIds.Clear();
            if (!ended && !enemyCard.Shown) focusIds.AddRange(OrderPlan.AttackIds(Selected(s, true), s.hero.id, IsTower));
            else if (!ended && !s.hero.dead && s.hero.id != 0) focusIds.Add(s.hero.id);
            slotsSeen.Clear();
            foreach (var id in focusIds) slotsSeen.Add(SlotOf(s, id));
            var lit = FocusPlan.CommonSlot(slotsSeen, out bool mixed);
            RectTransform under = group.Active ? group.Root : statsCard.ThingOpen ? statsCard.Card.Root : selection.SelectedId != 0 ? selection.Root : hero.Panel;
            float top = under != null && under.gameObject.activeInHierarchy ? under.anchoredPosition.y + under.sizeDelta.y : bar.Root.sizeDelta.y + 14f;
            // A lone tower or unit carries its row on the one card (design, 11 Nov; units 19 Nov): no second row here.
            bool loneTower = !group.Active && selection.SelectedId != 0;
            focusRow.Refresh(focusIds.Count > 0 && !loneTower && !tech.Open && !pause.Open && !book.Open, lit, mixed, top + 2f);

            // The card: Escape, a new selection or the enemy gone closes it.
            if (enemyCard.Shown)
            {
                bool gone = true; Vector2 at = default;
                for (int i = 0; i < s.enemyCount; i++) if (s.enemies[i].id == enemyCard.EnemyId) { gone = false; at = s.enemies[i].pos; break; }
                if (gone || ended || input.cancel || selection.SelectedId != 0 || group.Active || heroPicked) enemyCard.Close();
                else
                {
                    UiActor a = default;
                    for (int i = 0; i < s.enemyCount; i++) if (s.enemies[i].id == enemyCard.EnemyId) { a = s.enemies[i]; break; }
                    enemyCard.Refresh(Game, a, cardHeroId != 0);
                }
            }
        }
    }

    // The one focus row's pictures and tips (19 Nov: ONE list and ONE picture per focus in the whole game). The tower card's
    // Focus first section and the row over a group, units or the hero both draw from here.
    public static class FocusSlots
    {
        public static int Count => FocusPlan.TowerRow.Length;
        public static void Picture(Transform t, int slot)
        {
            var (ri, word) = FocusPlan.TowerRow[slot];
            if (ri >= 0) StatsCard.RulePicture(t, (UiTargetRule)ri); else StatsCard.FocusPicture(t, word);
        }
        public static string Tip(int slot)
        {
            var (ri, word) = FocusPlan.TowerRow[slot];
            return ri >= 0 && ri < CardPlan.RuleTips.Length ? CardPlan.RuleTips[ri] : FocusPlan.Label(word) + ": " + FocusPlan.Tip(word);
        }
        public static string Name(int slot) { var (ri, word) = FocusPlan.TowerRow[slot]; return ri >= 0 ? "rule pic " + ri : "focus " + word; }
        // Shots: what a slot's picture is, so two rows can be compared.
        public static string PictureKey(Transform slotRoot)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var img in slotRoot.GetComponentsInChildren<Image>(true)) if (img.transform != slotRoot && img.name != "ring" && img.name != "fill") sb.Append(img.name).Append(':').Append(img.sprite != null ? img.sprite.name : "-").Append(' ');
            return sb.ToString();
        }
    }

    // The row of focus buttons over a group, units or the hero: the tower card's row, the same slots, order and pictures.
    public class FocusRow
    {
        readonly RectTransform root;
        readonly Image[] frames = new Image[FocusSlots.Count];
        readonly RectTransform[] slotRects = new RectTransform[FocusSlots.Count];
        public int LitSlot { get; private set; } = -1;
        public string PictureKeys { get { var sb = new System.Text.StringBuilder(); foreach (var r in slotRects) sb.Append(FocusSlots.PictureKey(r)).Append('|'); return sb.ToString(); } }   // shots
        readonly Text caption;
        public string Lit { get; private set; }
        public bool Shown => root.gameObject.activeSelf;
        public float Top => root.anchoredPosition.y + root.sizeDelta.y;
        public string HoverTip { get; private set; }
        // The middle of the row's top edge in screen pixels, for a guided arrow (17 Nov, content's "towerFocus" step).
        public Vector2? TopMiddle { get { if (!Shown) return null; var r = Spotlight.ScreenRect(root); return new Vector2(r.center.x, r.yMax); } }


        // The picture of a focus choice: a target for the nearest, the kind it means for the others, a near empty heart for the weakest.
        // One set for a group and a single tower (18 Nov, Yassine: the icons differed): StatsCard draws these too.
        // From content/focus.json ("boss": {"icon": "Enemies/rift_ox"}, 19 Nov one source rule); a word it does not list keeps the
        // UI's own control picture (a target, a near empty heart).
        public static (UiIcons.Group, string) Picture(string word)
        {
            var icon = MiniJson.Str(MiniJson.Obj(ContentData.Focus, word ?? ""), "icon");
            int slash = icon != null ? icon.IndexOf('/') : -1;
            if (slash > 0 && System.Enum.TryParse<UiIcons.Group>(icon.Substring(0, slash), out var g)) return (g, icon.Substring(slash + 1));
            return (UiIcons.Group.Controls, word == "lowest_hp" ? "weakest" : "nearest");
        }

        const float S = 26f;
        public FocusRow(Transform parent, System.Action<int> onSlot)
        {
            var panel = UiKit.Framed("FocusRow", parent, UiKit.Panel);
            panel.raycastTarget = true;
            // Small and tight to the card under it (19 Nov, Yassine: "the what to attack first also being smaller").
            int n = FocusSlots.Count;
            root = panel.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, 0), new Vector2(12 + n * (S + 4f), 46));
            caption = UiKit.Label("caption", panel.transform, "Focus first", 11, UiKit.TextDim, TextAnchor.MiddleLeft, true);
            caption.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(8, -2), new Vector2(-16, 14));
            for (int i = 0; i < n; i++)
            {
                int slot = i;
                var tile = UiLook.MakeTile(panel.transform, S);
                tile.rect.name = FocusSlots.Name(i);
                tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8 + i * (S + 4f), -16), new Vector2(S, S));
                tile.pic.gameObject.SetActive(false);
                var b = tile.rect.gameObject.AddComponent<Button>();
                b.targetGraphic = tile.fill;
                tile.fill.raycastTarget = true;
                b.onClick.AddListener(() => onSlot(slot));
                FocusSlots.Picture(tile.rect, i);   // the tower card's own picture for this slot
                frames[i] = tile.ring;
                slotRects[i] = tile.rect;
                var trig = b.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => HoverTip = FocusSlots.Tip(slot) + (LitSlot == slot ? ". Click again to clear" : ""));
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => HoverTip = null);
                trig.triggers.Add(enter); trig.triggers.Add(exit);
            }
            root.gameObject.SetActive(false);
        }

        // lit: the slot they all share (-1 none); mixed: they differ.
        public void Refresh(bool show, int lit, bool mixed, float bottom)
        {
            LitSlot = lit;
            Lit = lit >= 0 ? FocusSlots.Name(lit) : null;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) { HoverTip = null; return; }
            root.anchoredPosition = new Vector2(8, bottom);
            caption.text = mixed ? "Focus first (mixed)" : "Focus first";   // the long words are the tip: the row is small now
            for (int i = 0; i < frames.Length; i++) frames[i].enabled = i == lit;   // the lit one framed in gold, as on the card
        }
    }

    // The enemy card: what this enemy is and how to beat it, shown on the one card (19 Nov: one card for everything clicked).
    // This keeps which enemy is open and asks the game for its card; ThingCard.ShowEnemy draws it.
    public class EnemyCardPanel
    {
        readonly UiCatalog catalog;
        readonly ThingCard thing;
        readonly UiEnemyCard card = new UiEnemyCard();
        float askedAt = -9f;
        bool known;
        public int EnemyId { get; private set; }
        public bool Shown => EnemyId != 0;
        public System.Action<int> OnAttack;
        public string ChipWords { get; private set; } = "";   // shots

        public EnemyCardPanel(ThingCard thing, UiCatalog catalog)
        {
            this.catalog = catalog;
            this.thing = thing;
            thing.OnAttack = id => { if (id == EnemyId && EnemyId != 0) OnAttack?.Invoke(EnemyId); };
            thing.OnClose = () => { if (Shown) Close(); };
        }

        public void Open(int enemyId) { EnemyId = enemyId; known = false; askedAt = -9f; }
        public void Close() { if (EnemyId != 0 && thing.ShownId == EnemyId) thing.Hide(); EnemyId = 0; }

        // a: the enemy as the state shows it, for the name and health until the game's card answers. canAttack: the hero can go.
        public void Refresh(IUiGame game, UiActor a, bool canAttack)
        {
            if (Time.unscaledTime - askedAt > 0.25f) { askedAt = Time.unscaledTime; known = game != null && game.TryEnemyCard(EnemyId, card); }
            string kind = known && card.kind != null ? card.kind : a.kind;
            string name = known && !string.IsNullOrEmpty(card.name) ? card.name : catalog.EnemyName(kind);
            float hp = a.maxHp > 0 ? a.hp : card.hp, max = a.maxHp > 0 ? a.maxHp : card.maxHp;
            if (!known) { ChipWords = ""; thing.ShowEnemy(EnemyId, name, hp, max, "", "", null, null, canAttack); return; }
            var sb = new System.Text.StringBuilder();
            sb.Append("Damage ").Append(EnemyCardPlan.Damage(card.damage, card.attacksPerSecond));
            sb.Append("   Speed ").Append(card.speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
            if (card.armor > 0f) sb.Append("   Armour ").Append(Mathf.RoundToInt(card.armor));
            if (card.attackRange > 2f) sb.Append("   Range ").Append(Mathf.RoundToInt(card.attackRange));
            var sp = EnemyCardPlan.SpecialLine(card.special, card.specialEverySeconds, card.specialIn, MiniJson.Str(ContentData.Enemy(kind), "specialName"));
            if (sp != null) sb.Append('\n').Append(sp);
            var resists = EnemyCardPlan.Chips(card.resists, false);
            var weak = EnemyCardPlan.Chips(card.weakTo, true);
            ChipWords = "";
            if (resists.Count > 0) ChipWords += "Resists: " + string.Join(", ", resists.ConvertAll(c => c.words));
            if (weak.Count > 0) ChipWords += (ChipWords.Length > 0 ? " | " : "") + "Hurt most by: " + string.Join(", ", weak.ConvertAll(c => c.words));
            thing.ShowEnemy(EnemyId, name, hp, max, EnemyCardPlan.Tags(card.boss, card.flies, card.onlyTowersHurt), sb.ToString(), resists, weak, canAttack);
        }

        // Until the damage pictures are drawn: a colour per kind.
        public static Color DamageColor(string kind)
        {
            switch (kind)
            {
                case "fire": return new Color(0.95f, 0.45f, 0.15f);
                case "frost": return new Color(0.45f, 0.75f, 1f);
                case "lightning": return new Color(0.95f, 0.9f, 0.3f);
                case "holy": return new Color(1f, 0.95f, 0.7f);
                case "pierce": return new Color(0.75f, 0.65f, 0.45f);
                case "rock": return new Color(0.55f, 0.42f, 0.3f);
                default: return new Color(0.7f, 0.7f, 0.72f);   // physical
            }
        }
    }
}
