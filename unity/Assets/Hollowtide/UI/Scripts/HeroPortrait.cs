using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The hero's portrait, top left under the strip (14 Nov, Yassine: "have the hero icon on the top left maybe so that we
    // can click on him to select him, or double click to move to where he is and attach the camera until we move it").
    // One click selects him; a second click within DoubleClick centres the camera on him and follows him until the player
    // moves it. His health under the picture; dead, "Down" and the seconds until he is back. Made once, filled each frame.
    public class HeroPortrait
    {
        public const float DoubleClick = 0.35f;
        public const float Size = 64f;
        readonly RectTransform root;
        readonly Image pic, hpFill, veil;
        readonly Text words;
        float lastClick = -10f;

        public System.Action OnSelect, OnCentre;
        public RectTransform Root => root;
        public string Words => words.text;   // shots

        public HeroPortrait(Transform parent)
        {
            var frame = UiKit.Framed("hero portrait", parent, UiKit.Panel);
            root = frame.rectTransform;
            root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -52), new Vector2(Size, Size + 14));
            frame.raycastTarget = true;
            pic = UiKit.Image("hero", root, Color.white);
            pic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(Size - 12, Size - 12));
            UiIcons.Apply(pic, UiIcons.Group.Units, "hero", UiKit.Gold, UiKit.Circle);
            pic.preserveAspect = true;
            pic.raycastTarget = false;
            veil = UiKit.Image("down veil", pic.transform, new Color(0f, 0f, 0f, 0.6f));
            veil.rectTransform.Fill();
            veil.raycastTarget = false;
            var hpBack = UiKit.Image("hp back", root, new Color(0f, 0f, 0f, 0.55f));
            hpBack.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 5), new Vector2(-10, 6));
            hpBack.raycastTarget = false;
            hpFill = UiKit.Image("hp", hpBack.transform, UiKit.Good);
            hpFill.rectTransform.anchorMin = Vector2.zero; hpFill.rectTransform.anchorMax = Vector2.one;
            hpFill.rectTransform.offsetMin = hpFill.rectTransform.offsetMax = Vector2.zero;
            hpFill.raycastTarget = false;
            words = UiKit.Label("words", pic.transform, "", 12, UiKit.Bad, TextAnchor.MiddleCenter, true);
            words.rectTransform.Fill();
            var button = frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Click);
        }

        // A click: select, or centre and follow on the second click in time.
        public void Click()
        {
            float now = Time.unscaledTime;
            bool twice = now - lastClick <= DoubleClick;
            lastClick = twice ? -10f : now;
            if (twice) OnCentre?.Invoke(); else OnSelect?.Invoke();
        }

        // Its box in screen pixels while it shows, null otherwise (the shots' overlap check).
        public Rect? ScreenRect => root.gameObject.activeInHierarchy ? Spotlight.ScreenRect(root) : (Rect?)null;
        // Where anything docked top left must start to sit beside it: its left margin, its width and a gap.
        public const float RightEdge = 8f + Size + 8f;

        public void Refresh(UiHero h, float top)
        {
            root.anchoredPosition = new Vector2(8, -top - 6);
            float f = h.maxHp > 0f ? Mathf.Clamp01(h.hp / h.maxHp) : 0f;
            hpFill.rectTransform.anchorMax = new Vector2(h.dead ? 0f : f, 1);
            hpFill.color = f < 0.3f ? UiKit.Bad : f < 0.6f ? UiKit.Flame : UiKit.Good;
            veil.enabled = h.dead;
            words.text = h.dead ? "Down\n" + Mathf.CeilToInt(Mathf.Max(0f, h.respawnIn)) + " s" : "";
        }
    }
}
