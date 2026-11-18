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
        readonly Image icon;
        readonly Text words;
        readonly Button find;
        string closedId; int closedTick = -1;
        UiAdvice shown;
        float since;
        public System.Action<Vector2> OnFind;

        public AdviceLine(Transform canvas)
        {
            plate = UiKit.Framed("AdviceLine", canvas, UiKit.Panel);
            plate.raycastTarget = true;
            root = plate.rectTransform;
            root.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -152), new Vector2(640, 40));
            icon = UiKit.Image("icon", root, Color.white);
            icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(30, 30));
            icon.raycastTarget = false;
            words = UiKit.Label("words", root, "", 14, UiKit.Text, TextAnchor.MiddleLeft, true);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(-150, 0));
            find = UiKit.Button("find advice", root, "Find", 13, () => { if (shown != null && shown.hasAt) OnFind?.Invoke(shown.at); });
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
            words.text = AdvicePlan.Words(a.line, a.side);
            // A warning (18 Nov: the west rift woke) stands out: an ember plate and bright words.
            plate.color = a.warning ? new Color(0.42f, 0.13f, 0.07f, 0.97f) : UiKit.Panel;
            words.color = a.warning ? Color.white : UiKit.Text;
            var (group, name) = AdvicePlan.Icon(a.icon);
            icon.enabled = name != null;
            if (name != null) UiIcons.Apply(icon, group == "Enemies" ? UiIcons.Group.Enemies : group == "Items" ? UiIcons.Group.Items : UiIcons.Group.Buildings, name, Color.white);
            find.gameObject.SetActive(a.hasAt);
        }
    }
}
