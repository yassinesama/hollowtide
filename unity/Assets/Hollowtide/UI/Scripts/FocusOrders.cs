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
        public string FocusLit => focusRow != null && focusRow.Shown ? focusRow.Lit ?? "none" : null;
        string FocusTip => focusRow != null ? focusRow.HoverTip : null;

        void MakeFocusParts()
        {
            if (focusRow != null) return;
            focusRow = new FocusRow(safeRoot, word =>
            {
                var cmd = new SetFocus { rule = FocusPlan.Click(focusRow.Lit, word) };
                cmd.ids.AddRange(focusIds);
                if (cmd.ids.Count > 0) Send(cmd);
            });
            enemyCard = new EnemyCardPanel(safeRoot, Catalog);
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
            focusSeen.Clear();
            foreach (var id in focusIds) focusSeen.Add(FocusOf(s, id));
            var lit = FocusPlan.Common(focusSeen, out bool mixed);
            RectTransform under = group.Active ? group.Root : selection.SelectedId != 0 ? selection.Root : hero.Panel;
            float top = under != null && under.gameObject.activeInHierarchy ? under.anchoredPosition.y + under.sizeDelta.y : bar.Root.sizeDelta.y + 14f;
            // A lone tower carries its merged row on its card (design, 11 Nov): no second row here.
            bool loneTower = !group.Active && selection.SelectedId != 0 && !selection.SelectedIsUnit;
            focusRow.Refresh(focusIds.Count > 0 && !loneTower && !tech.Open && !pause.Open, lit, mixed, top + 6f);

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
                    float cardBottom = focusRow.Shown ? focusRow.Top + 6f : top + 6f;
                    enemyCard.Refresh(Game, a, cardBottom);
                }
            }
        }
    }

    // The row of five focus buttons.
    public class FocusRow
    {
        readonly RectTransform root;
        readonly Image[] frames = new Image[FocusPlan.Words.Length];
        readonly Text caption;
        public string Lit { get; private set; }
        public bool Shown => root.gameObject.activeSelf;
        public float Top => root.anchoredPosition.y + root.sizeDelta.y;
        public string HoverTip { get; private set; }

        public FocusRow(Transform parent, System.Action<string> onWord)
        {
            var panel = UiKit.Framed("FocusRow", parent, UiKit.Panel);
            panel.raycastTarget = true;
            root = panel.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, 0), new Vector2(330, 56));
            caption = UiKit.Label("caption", panel.transform, "Focus first", 12, UiKit.TextDim, TextAnchor.MiddleLeft, true);
            caption.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -4), new Vector2(-24, 16));
            for (int i = 0; i < FocusPlan.Words.Length; i++)
            {
                string w = FocusPlan.Words[i];
                var b = UiKit.Button("focus " + w, panel.transform, FocusPlan.Label(w), 13, () => onWord(w));
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10 + i * 62, -22), new Vector2(58, 26));
                frames[i] = b.GetComponent<Image>();
                string tip = FocusPlan.Tip(w);
                var trig = b.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => HoverTip = tip + (Lit == w ? ". Click again to clear" : ""));
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => HoverTip = null);
                trig.triggers.Add(enter); trig.triggers.Add(exit);
            }
            root.gameObject.SetActive(false);
        }

        public void Refresh(bool show, string lit, bool mixed, float bottom)
        {
            Lit = lit;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) { HoverTip = null; return; }
            root.anchoredPosition = new Vector2(8, bottom);
            caption.text = mixed ? "Focus first (they differ: a click sets them all)" : lit != null && !System.Array.Exists(FocusPlan.Words, x => x == lit) ? "Focus first: " + FocusPlan.Label(lit) : "Focus first";
            for (int i = 0; i < frames.Length; i++)
            {
                bool on = FocusPlan.Words[i] == lit;
                frames[i].color = on ? Color.white : UiKit.Gold;
                frames[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.PanelLight;
            }
        }
    }

    // The enemy card: what this enemy is and how to beat it.
    public class EnemyCardPanel
    {
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Text title, tags, lines;
        readonly Image picture, hpFill;
        readonly UiEnemyCard card = new UiEnemyCard();
        float askedAt = -9f;
        bool known;
        public int EnemyId { get; private set; }
        public bool Shown => EnemyId != 0;
        public System.Action<int> OnAttack;

        public EnemyCardPanel(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            var panel = UiKit.Framed("EnemyCard", parent, UiKit.Panel);
            panel.raycastTarget = true;
            root = panel.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, 0), new Vector2(330, 176));
            var t = panel.transform;
            title = UiKit.Label("title", t, "", 18, UiKit.Bad, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -8), new Vector2(-70, 22));
            picture = UiKit.Image("picture", t, Color.white);
            picture.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -6), new Vector2(44, 44));
            picture.preserveAspect = true;
            tags = UiKit.Label("tags", t, "", 13, UiKit.Gold, TextAnchor.UpperLeft, true);
            tags.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -30), new Vector2(-70, 18));
            var hpBack = UiKit.Image("hp", t, new Color(0.25f, 0.08f, 0.06f, 1f));
            hpBack.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -50), new Vector2(-70, 8));
            hpFill = UiKit.Image("fill", hpBack.transform, UiKit.Bad);
            hpFill.rectTransform.Place(Vector2.zero, new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            lines = UiKit.Label("lines", t, "", 13, UiKit.Text, TextAnchor.UpperLeft);
            lines.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -64), new Vector2(-24, -64 - ButtonsH));
            lines.horizontalOverflow = HorizontalWrapMode.Wrap;
            lines.verticalOverflow = VerticalWrapMode.Overflow;
            var close = UiKit.Button("close", t, "Close", 12, Close);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-8, 8), new Vector2(56, 22));
            // The hero goes for this one enemy (Yassine, 11 Nov: "I can't select an enemy to attack with the hero").
            var attack = UiKit.Button("attack this", t, "Hero attacks it", 12, () => { if (EnemyId != 0) OnAttack?.Invoke(EnemyId); });
            attack.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-70, 8), new Vector2(110, 22));
            root.gameObject.SetActive(false);
        }

        public void Open(int enemyId) { EnemyId = enemyId; known = false; askedAt = -9f; }
        public void Close() { EnemyId = 0; root.gameObject.SetActive(false); }

        // a: the enemy as the state shows it, for the name and health until the game's card answers.
        public void Refresh(IUiGame game, UiActor a, float bottom)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.anchoredPosition = new Vector2(8, bottom);
            if (Time.unscaledTime - askedAt > 0.25f) { askedAt = Time.unscaledTime; known = game != null && game.TryEnemyCard(EnemyId, card); }
            string kind = known && card.kind != null ? card.kind : a.kind;
            title.text = known && !string.IsNullOrEmpty(card.name) ? card.name : catalog.EnemyName(kind);
            UiIcons.Apply(picture, UiIcons.Group.Enemies, kind, catalog.EnemyColor(kind));
            float hp = a.maxHp > 0 ? a.hp : card.hp, max = a.maxHp > 0 ? a.maxHp : card.maxHp;
            hpFill.rectTransform.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01(hp / max) : 0f, 1f);
            var sb = new System.Text.StringBuilder();
            sb.Append("Health ").Append(Mathf.CeilToInt(hp)).Append('/').Append(Mathf.CeilToInt(max));
            if (!known) { tags.text = ""; lines.text = sb.ToString(); FitHeight(); return; }
            tags.text = EnemyCardPlan.Tags(card.boss, card.flies, card.onlyTowersHurt);
            sb.Append('\n').Append("Damage ").Append(EnemyCardPlan.Damage(card.damage, card.attacksPerSecond));
            sb.Append('\n').Append("Speed ").Append(card.speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
            if (card.armor > 0f) sb.Append("   Armour ").Append(Mathf.RoundToInt(card.armor));
            if (card.attackRange > 2f) sb.Append("   Range ").Append(Mathf.RoundToInt(card.attackRange));
            var res = EnemyCardPlan.Scales(card.resists, false);
            if (res.Length > 0) sb.Append('\n').Append("Resists: ").Append(res);
            var weak = EnemyCardPlan.Scales(card.weakTo, true);
            if (weak.Length > 0) sb.Append('\n').Append("Weak to: ").Append(weak);
            var sp = EnemyCardPlan.SpecialLine(card.special, card.specialEverySeconds, card.specialIn);
            if (sp != null) sb.Append('\n').Append(sp);
            lines.text = sb.ToString();
            FitHeight();
        }

        // The card grows with its text, so the buttons never sit on a line (12 Nov rule: every card).
        const float ButtonsH = 38f;
        void FitHeight()
        {
            float h = Mathf.Ceil(64f + lines.preferredHeight + 4f + ButtonsH);
            if (Mathf.Abs(root.sizeDelta.y - h) > 0.5f) root.sizeDelta = new Vector2(root.sizeDelta.x, h);
        }
    }
}
