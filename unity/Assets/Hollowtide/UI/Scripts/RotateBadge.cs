using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Card FTT-529 (his words 1 Dec: "on top of any construction a way to tell the player they can rotate with R ... maybe just a R key
    // clicking like you have done so far + rotate text"): the rotate line over a building in hand (RotateHint.For, "{key:R} rotate"),
    // drawn with the tutorial's own keycap (InlineWords), in a small box just above the price box over the ghost. Never takes a click.
    public sealed class RotateBadge
    {
        readonly RectTransform root;
        readonly InlineWords words;
        const float Width = 110f;

        public RotateBadge(Canvas canvas, UiCatalog catalog)
        {
            var back = UiKit.Image("RotateBadge", canvas.transform, new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 0.96f));
            back.gameObject.AddComponent<Outline>().effectColor = UiLook.Line;
            back.raycastTarget = false;
            back.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            root = back.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(Width + 16f, 30f));
            words = new InlineWords(root, catalog, 15) { KeysBeside = false, Align = TextAnchor.MiddleCenter };
            words.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -4), new Vector2(Width, 24));
            root.gameObject.SetActive(false);
        }

        // midX, footY: canvas units, the middle of the box under it and its top.
        public void Show(string line, float midX, float footY)
        {
            if (string.IsNullOrEmpty(line)) { Hide(); return; }
            float h = words.Layout(line, Width, false);
            root.sizeDelta = new Vector2(Width + 16f, h + 8f);
            root.anchoredPosition = new Vector2(midX - root.sizeDelta.x / 2f, footY + 4f);
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }

        public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }
    }
}
