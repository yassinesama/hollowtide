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
        // From content/focus.json ("boss": {"icon": "Enemies/rift_ox"}, 19 Nov one source rule); a word it does not list keeps the
        // UI's own control picture (a target, a near empty heart).
        public static (UiIcons.Group, string) Picture(string word)
        {
            var icon = MiniJson.Str(MiniJson.Obj(ContentData.Focus, word ?? ""), "icon");
            int slash = icon != null ? icon.IndexOf('/') : -1;
            if (slash > 0 && System.Enum.TryParse<UiIcons.Group>(icon.Substring(0, slash), out var g)) return (g, icon.Substring(slash + 1));
            return (UiIcons.Group.Controls, word == "lowest_hp" ? "weakest" : "nearest");
        }

        public FocusRow(Transform parent, System.Action<string> onWord)
        {
            var panel = UiKit.Framed("FocusRow", parent, UiKit.Panel);
            panel.raycastTarget = true;
            // Small and tight to the card under it (19 Nov, Yassine: "the what to attack first also being smaller").
            root = panel.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, 0), new Vector2(178, 42));
            caption = UiKit.Label("caption", panel.transform, "Focus first", 11, UiKit.TextDim, TextAnchor.MiddleLeft, true);
            caption.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(10, -2), new Vector2(-20, 14));
            for (int i = 0; i < FocusPlan.Words.Length; i++)
            {
                string w = FocusPlan.Words[i];
                var b = UiKit.Button("focus " + w, panel.transform, FocusPlan.Label(w), 13, () => onWord(w));
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8 + i * 33, -16), new Vector2(29, 22));
                frames[i] = b.GetComponent<Image>();
                // 16 Nov: a picture per choice, the chosen one in colour with a bright frame, the others greyed; words in the tip.
                var (g, k) = Picture(w);
                pictures[i] = UiKit.Picture(b, g, k, 2f);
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
