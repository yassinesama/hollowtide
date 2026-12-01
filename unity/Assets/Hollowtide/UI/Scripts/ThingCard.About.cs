using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // 1 Dec (his ask: a description on every building's card, "bullet points ... beginner friendly ... use icon instead of words so people
    // can hover and see more"): the summary sentence (when no other section says it), then one icon per fact (AboutPlan); the pointer on an
    // icon shows its fact.
    public partial class ThingCard
    {
        sealed class AboutSection : Section
        {
            const float IconS = 26f, Gap = 6f, SummaryH = 34f;
            public readonly RectTransform rect;

            public AboutSection(RectTransform parent, BarRow row, bool withSummary)
            {
                var facts = AboutPlan.Facts(row.hint);
                height = (withSummary ? SummaryH : 0f) + (facts.Count > 0 ? IconS + 8f : 0f);
                rect = UiKit.Rect("about", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                float y = -4f;
                if (withSummary)
                {
                    var words = UiLook.Label("summary", rect, AboutPlan.Summary(row.hint), 13, UiLook.Muted, TextAnchor.UpperLeft);
                    words.horizontalOverflow = HorizontalWrapMode.Wrap;
                    words.verticalOverflow = VerticalWrapMode.Truncate;
                    words.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(-44, SummaryH - 4f));
                    y -= SummaryH;
                }
                for (int i = 0; i < facts.Count; i++)
                {
                    var f = facts[i];
                    var back = UiKit.Image("fact " + f.tag, rect, new Color(0f, 0f, 0f, 0.35f));
                    back.raycastTarget = true;   // the tip needs the pointer
                    back.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22f + i * (IconS + Gap), y), new Vector2(IconS, IconS));
                    var pic = UiKit.Image("pic", back.transform, Color.white);
                    pic.raycastTarget = false;
                    int slash = f.icon.IndexOf('/');
                    var group = f.icon.Substring(0, slash) == "Units" ? UiIcons.Group.Units : UiIcons.Group.Controls;
                    UiIcons.Apply(pic, group, f.icon.Substring(slash + 1), UiKit.Gold);
                    pic.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
                    string tip = f.title + ": " + f.line;
                    UiKit.AddTip(back.gameObject, () => tip);
                }
            }

            public override void Refresh(ThingCard card, UiBuilding b, BarRow row, bool known) { }
        }
    }
}
