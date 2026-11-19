using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // One advice line under the strip (18 Nov): its picture, content's words with the attack's side, Find when the game gives a
    // place, and x to close. It goes by itself after AdvicePlan.ShowSeconds.
    public class AdviceLine
    {
        readonly RectTransform root;
        readonly Image plate;
        readonly UiLook.Tile icon;
        readonly InlineWords words;
        readonly Button find;
        string closedId; int closedTick = -1;
        UiAdvice shown;
        float since;
        public System.Action<Vector2> OnFind;

        // The card look (19 Nov, Yassine: "use the new card kind of design"): a slim card, its picture on an icon tile, the words
        // with item and building icons in line.
        public AdviceLine(Transform canvas, UiCatalog catalog)
        {
            plate = UiLook.Card("AdviceLine", canvas, true);
            root = plate.rectTransform;
            root.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -152), new Vector2(640, 44));
            icon = UiLook.MakeTile(root, 32f);
            icon.rect.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(32, 32));
            words = new InlineWords(root, catalog, 15);
            words.Root.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(54, 0), new Vector2(640 - 54 - 110, 28));
            find = UiKit.Button("find advice", root, "Find", 13, () => { if (shown != null && shown.hasAt) OnFind?.Invoke(shown.at); });
            UiLook.Fonts(find.transform);
            find.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-44, 0), new Vector2(56, 28));
            UiKit.AddTip(find.gameObject, () => "Find: the camera goes where this is about");
            var close = UiKit.Button("close advice", root, "x", 14, Close);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(30, 28));
            root.gameObject.SetActive(false);
        }

        void Close()
        {
            if (shown != null) { closedId = shown.id; closedTick = shown.tick; }
            root.gameObject.SetActive(false);
        }

        // below: how far down the dusk or night banner reaches (Banners.Bottom); the line sits under it, never on it (18 Nov).
        public void Refresh(UiState s, float below = 0f)
        {
            root.anchoredPosition = new Vector2(0, -Mathf.Max(152f, below + 10f));
            var a = s?.advice;
            if (a == null || !AdvicePlan.IsNew(a.id, a.tick, closedId, closedTick)) { root.gameObject.SetActive(false); return; }
            if (shown == null || shown.id != a.id || shown.tick != a.tick) { shown = a; since = Time.unscaledTime; }
            if (Time.unscaledTime - since > AdvicePlan.ShowSeconds) { Close(); return; }
            root.gameObject.SetActive(true);
            // A warning (18 Nov: the west rift woke) stands out: the ember ink and bright words.
            plate.color = a.warning ? UiLook.WarnInk : new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 1f);
            var colour = a.warning ? Color.white : UiKit.Text;
            if (words.Colour != colour) { words.Colour = colour; words.Dirty(); }
            float h = words.Layout(AdvicePlan.Words(a.line, a.side), 640f - 54f - 110f, false);
            words.Root.anchoredPosition = new Vector2(54f, 0f);
            root.sizeDelta = new Vector2(640f, Mathf.Max(44f, h + 12f));
            var (group, name) = AdvicePlan.Icon(a.icon);
            icon.rect.gameObject.SetActive(name != null);
            if (name != null) UiIcons.Apply(icon.pic, group == "Enemies" ? UiIcons.Group.Enemies : group == "Items" ? UiIcons.Group.Items : UiIcons.Group.Buildings, name, Color.white);
            find.gameObject.SetActive(a.hasAt);
        }
    }
}
