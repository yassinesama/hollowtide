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
        public string EnemyChipWords => enemyCard != null ? enemyCard.ChipWords : "";   // shots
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
        // The middle of the row's top edge in screen pixels, for a guided arrow (17 Nov, content's "towerFocus" step).
        public Vector2? TopMiddle { get { if (!Shown) return null; var r = Spotlight.ScreenRect(root); return new Vector2(r.center.x, r.yMax); } }

        readonly Image[] pictures = new Image[FocusPlan.Words.Length];

        // The picture of a focus choice: a target for the nearest, the kind it means for the others, a near empty heart for the weakest.
        // One set for a group and a single tower (18 Nov, Yassine: the icons differed): StatsCard draws these too.
        public static (UiIcons.Group, string) Picture(string word)
        {
            switch (word)
            {
                case "boss": return (UiIcons.Group.Enemies, "rift_mother");
                case "flyers": return (UiIcons.Group.Enemies, "bat");
                case "ranged": return (UiIcons.Group.Enemies, "bone_archer");
                case "lowest_hp": return (UiIcons.Group.Controls, "weakest");
                default: return (UiIcons.Group.Controls, "nearest");
            }
        }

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
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10 + i * 46, -20), new Vector2(40, 32));
                frames[i] = b.GetComponent<Image>();
                // 16 Nov: a picture per choice, the chosen one in colour with a bright frame, the others greyed; words in the tip.
                var (g, k) = Picture(w);
                pictures[i] = UiKit.Picture(b, g, k, 3f);
                string tip = FocusPlan.Tip(w);
                var trig = b.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => HoverTip = FocusPlan.Label(w) + ": " + tip + (Lit == w ? ". Click again to clear" : ""));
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
                frames[i].color = on ? new Color(1f, 0.85f, 0.35f, 1f) : UiKit.TextDim;
                frames[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(0.45f, 0.34f, 0.14f) : UiKit.Panel;
                pictures[i].color = on ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.8f);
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
            CardKeys.Bind(attack, CardKeyPlan.Attack);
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
            if (!known) { tags.text = ""; lines.text = sb.ToString(); chipsH = 0f; ChipWords = ""; foreach (var c in chips) c.SetActive(false); FitHeight(); return; }
            tags.text = EnemyCardPlan.Tags(card.boss, card.flies, card.onlyTowersHurt);
            sb.Append('\n').Append("Damage ").Append(EnemyCardPlan.Damage(card.damage, card.attacksPerSecond));
            sb.Append('\n').Append("Speed ").Append(card.speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
            if (card.armor > 0f) sb.Append("   Armour ").Append(Mathf.RoundToInt(card.armor));
            if (card.attackRange > 2f) sb.Append("   Range ").Append(Mathf.RoundToInt(card.attackRange));
            var sp = EnemyCardPlan.SpecialLine(card.special, card.specialEverySeconds, card.specialIn);
            if (sp != null) sb.Append('\n').Append(sp);
            lines.text = sb.ToString();
            ChipWords = "";
            float y = -64f - Mathf.Ceil(lines.preferredHeight) - 6f;
            int used = 0;
            y = ChipRow("Resists", EnemyCardPlan.Chips(card.resists, false), UiKit.Bad, y, ref used);
            y = ChipRow("Hurt most by", EnemyCardPlan.Chips(card.weakTo, true), UiKit.Good, y, ref used);
            for (int i = used; i < chips.Count; i++) chips[i].SetActive(false);
            chipsH = -64f - Mathf.Ceil(lines.preferredHeight) - 6f - y;
            FitHeight();
        }

        // What it resists and what hurts it, as chips (14 Nov, Yassine, golem first): the damage kind's picture and "x0.25",
        // "immune" or "x2". A row starts with its caption and wraps inside the card. ChipWords: shots.
        readonly List<GameObject> chips = new List<GameObject>();
        float chipsH;
        public string ChipWords { get; private set; } = "";
        const float ChipH = 20f, CardInner = 306f;

        float ChipRow(string caption, List<(string kind, string words)> row, Color tint, float y, ref int used)
        {
            if (row.Count == 0) return y;
            ChipWords += (ChipWords.Length > 0 ? " | " : "") + caption + ": " + string.Join(", ", row.ConvertAll(c => c.words));
            float x = 0f;
            var head = Chip(used++);
            Fill(head, null, caption, UiKit.TextDim);
            float w = Width(head);
            Put(head, x, y, w); x += w + 6f;
            foreach (var (kind, words) in row)
            {
                var c = Chip(used++);
                Fill(c, kind, words, tint);
                w = Width(c);
                if (x + w > CardInner && x > 0f) { x = 12f; y -= ChipH + 2f; }
                Put(c, x, y, w); x += w + 8f;
            }
            return y - ChipH - 4f;
        }

        GameObject Chip(int i)
        {
            while (chips.Count <= i)
            {
                var go = new GameObject("chip", typeof(RectTransform));
                go.transform.SetParent(root, false);
                var pic = UiKit.Image("kind", go.transform, Color.white);
                pic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(16, 16));
                var words = UiKit.Label("words", go.transform, "", 12, UiKit.Text, TextAnchor.MiddleLeft);
                words.rectTransform.Place(Vector2.zero, new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(-20, 0));
                words.horizontalOverflow = HorizontalWrapMode.Overflow;
                chips.Add(go);
            }
            chips[i].SetActive(true);
            return chips[i];
        }

        static void Fill(GameObject chip, string kind, string words, Color tint)
        {
            var pic = chip.transform.GetChild(0).GetComponent<Image>();
            var text = chip.transform.GetChild(1).GetComponent<Text>();
            pic.gameObject.SetActive(kind != null);
            if (kind != null) UiIcons.Apply(pic, UiIcons.Group.Damage, kind, DamageColor(kind));
            text.rectTransform.offsetMin = new Vector2(kind != null ? 20f : 0f, text.rectTransform.offsetMin.y);
            text.text = words;
            text.color = tint;
        }

        static float Width(GameObject chip)
        {
            var text = chip.transform.GetChild(1).GetComponent<Text>();
            return Mathf.Ceil(text.preferredWidth) + (chip.transform.GetChild(0).gameObject.activeSelf ? 20f : 0f);
        }

        void Put(GameObject chip, float x, float y, float w)
            => chip.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12 + x, y), new Vector2(w, ChipH));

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

        // The card grows with its text, so the buttons never sit on a line (12 Nov rule: every card).
        const float ButtonsH = 38f;
        void FitHeight()
        {
            float h = Mathf.Ceil(64f + lines.preferredHeight + 4f + chipsH + ButtonsH);
            if (Mathf.Abs(root.sizeDelta.y - h) > 0.5f) root.sizeDelta = new Vector2(root.sizeDelta.x, h);
        }
    }
}
