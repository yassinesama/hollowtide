using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // What is left of the old building card (19 Nov: every standing building, its ruin, a unit, an enemy and the hero show on
    // the one card, ThingCard). It holds the one card and hands it the building to show, and keeps the focus and rule pictures
    // the one card and the group's row draw.
    public class StatsCard
    {
        static readonly Color BarBack = new Color(0f, 0f, 0f, 0.55f);
        readonly ThingCard card;
        public ThingCard Card => card;
        public bool Open => card.Open;
        public bool ThingOpen => card.Open;
        public string HoverTip => null;   // the one card's tips show through UiKit.AddTip
        public int BodiesBuilt => card.BodiesBuilt;   // shots: bodies made, the leak rule
        public System.Action<int, string> OnFocus;
        public System.Action<int, UiTargetRule> OnRule;
        public System.Action<int, bool> OnPause;

        public StatsCard(Transform parent, UiCatalog catalog)
        {
            card = new ThingCard(parent, catalog);
            card.OnPause = (id, p) => OnPause?.Invoke(id, p);
            card.OnRule = (id, r) => OnRule?.Invoke(id, r);
            card.OnFocus = (id, w) => OnFocus?.Invoke(id, w);
            catalogRef = catalog;
        }
        readonly UiCatalog catalogRef;

        public void Hide() => card.Hide();

        // The selected building on the one card: standing, or its ruin with Rebuild and Clear.
        public void Refresh(UiBuilding b, IUiGame game, Vector2? screenAt, float uiScale, Vector2 area)
        {
            if (b == null) { Hide(); return; }
            var row = catalogRef.Row(b.kind);
            if (b.wrecked) { card.ShowBuildingRuin(b, row); return; }
            if (ThingCard.Takes(b, row, game.State.hearthfire.id)) { card.Show(b, row, game); return; }
            Hide();   // a kind content does not know: nothing to show
        }

        // The picture on a focus button: a boss's face for Boss, an archer for Archers.
        public static void FocusPicture(Transform t, string word)
        {
            var pic = UiKit.Image("pic", t, Color.white);
            pic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
            var (group, kind) = FocusRow.Picture(word);   // the group's focus row draws the same pictures (18 Nov)
            UiIcons.Apply(pic, group, kind, Color.white);
            pic.raycastTarget = false;
        }

        // The picture on each target button.
        public static void RulePicture(Transform t, UiTargetRule rule)
        {
            // Nearest, Weakest and Flyers first wear the focus row's pictures, the same as a group's (18 Nov).
            string same = rule == UiTargetRule.Weakest ? "lowest_hp" : rule == UiTargetRule.FlyersFirst ? "flyers"
                : rule == UiTargetRule.Strongest ? (ContentData.Focus.ContainsKey("strongest") ? "strongest" : null)
                : rule == UiTargetRule.ClosestToHearthfire ? (ContentData.Focus.ContainsKey("furthest") ? "furthest" : null) : "nearest";
            if (same != null) { FocusPicture(t, same); return; }
            switch (rule)
            {
                case UiTargetRule.Strongest:
                case UiTargetRule.Weakest:
                {
                    // A health bar: full for the highest health, a sliver for the lowest.
                    var back = UiKit.Image("hp", t, BarBack);
                    back.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 7));
                    var fill = UiKit.Image("fill", back.transform, UiKit.Bad);
                    fill.rectTransform.Place(new Vector2(0, 0), new Vector2(rule == UiTargetRule.Strongest ? 1f : 0.2f, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                    back.raycastTarget = fill.raycastTarget = false;
                    break;
                }
                case UiTargetRule.ClosestToHearthfire:
                {
                    // The core's gem, the way the top strip draws it.
                    var gem = UiKit.Image("gem", t, UiKit.Gem);
                    gem.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 14));
                    gem.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                    gem.raycastTarget = false;
                    break;
                }
                case UiTargetRule.FlyersFirst:
                {
                    var bat = UiKit.Image("flyer", t, Color.white);
                    bat.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
                    UiIcons.Apply(bat, UiIcons.Group.Enemies, ContentData.FirstFlyer(), new Color(0.5f, 0.4f, 0.6f));
                    bat.raycastTarget = false;
                    break;
                }
                default:
                {
                    // Nearest: a ring with a dot in it.
                    var ring = UiKit.Image("ring", t, UiKit.Text, UiKit.Circle);
                    ring.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));
                    var hole = UiKit.Image("hole", ring.transform, UiKit.PanelLight, UiKit.Circle);
                    hole.rectTransform.Fill(3f);
                    var dot = UiKit.Image("dot", ring.transform, UiKit.Bad, UiKit.Circle);
                    dot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6));
                    ring.raycastTarget = hole.raycastTarget = dot.raycastTarget = false;
                    break;
                }
            }
        }
    }
}
