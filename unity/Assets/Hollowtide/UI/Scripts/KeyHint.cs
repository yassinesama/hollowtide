using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The tutorial's drawn key (16 Nov): an arrow at the button, a keycap above it pressed again and again,
    // its line, and for the belt a short belt being drawn between two boxes. What to show is KeyHintPlan's.
    public class KeyHint
    {
        readonly RectTransform root, cap, capFace, arrow, example, cap2, capFace2;
        readonly Text capText, words, capText2;
        readonly Image capBack;
        readonly RectTransform hand;
        float shownAt;
        string shownKey;

        // Where the arrow points, in screen pixels: a bar button by kind, or the hero's weapon button.
        public System.Func<string, Vector2?> BarButton;
        public System.Func<Vector2?> WeaponButton;

        public bool Showing => root.gameObject.activeSelf;
        public string ShownWords => Showing ? words.text : null;   // shots
        public string ShownKey => Showing ? shownKey : null;

        public KeyHint(Transform parent)
        {
            root = UiKit.Rect("KeyHint", parent);
            root.sizeDelta = Vector2.zero;

            // The arrow, tip at the root's position, pointing down.
            arrow = UiKit.Rect("arrow", root);
            arrow.sizeDelta = Vector2.zero;
            void Stroke(float w, float h, float turn)
            {
                var bar = UiKit.Image("stroke", arrow, UiKit.Gold);
                bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(w, h));
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, turn);
                var edge = bar.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0, 0, 0, 0.95f); edge.effectDistance = new Vector2(2, -2);
            }
            Stroke(8, 44, 0); Stroke(8, 22, 40); Stroke(8, 22, -40);

            // The keycap: a dark base and a light face that sinks when pressed.
            cap = UiKit.Rect("keycap", root);
            cap.anchorMin = cap.anchorMax = new Vector2(0.5f, 0.5f); cap.pivot = new Vector2(0.5f, 0f);
            capBack = UiKit.Image("base", cap, new Color(0.18f, 0.14f, 0.1f, 1f));
            capBack.raycastTarget = false;
            capBack.rectTransform.Fill();
            capFace = UiKit.Framed("face", cap, new Color(0.93f, 0.88f, 0.76f, 1f)).rectTransform;
            capText = UiKit.Label("letter", capFace, "", 22, new Color(0.16f, 0.12f, 0.08f), TextAnchor.MiddleCenter, true);
            capText.rectTransform.Fill();
            // The second key of a bar item's two numbers (16 Nov: "1 then 1"), pressed after the first.
            cap2 = UiKit.Rect("keycap 2", root);
            cap2.anchorMin = cap2.anchorMax = new Vector2(0.5f, 0.5f); cap2.pivot = new Vector2(0.5f, 0f);
            var back2 = UiKit.Image("base", cap2, new Color(0.18f, 0.14f, 0.1f, 1f));
            back2.raycastTarget = false;
            back2.rectTransform.Fill();
            capFace2 = UiKit.Framed("face", cap2, new Color(0.93f, 0.88f, 0.76f, 1f)).rectTransform;
            capText2 = UiKit.Label("letter", capFace2, "", 22, new Color(0.16f, 0.12f, 0.08f), TextAnchor.MiddleCenter, true);
            capText2.rectTransform.Fill();

            words = UiKit.Label("words", root, "", 16, UiKit.Gold, TextAnchor.LowerCenter, true);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.95f);
            words.rectTransform.anchorMin = words.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            words.rectTransform.pivot = new Vector2(0.5f, 0f);

            // The belt example: a camp box, a fire box, chevrons appearing one by one, a hand dragging.
            var ex = UiKit.Framed("belt example", root, new Color(0.08f, 0.07f, 0.06f, 0.9f));
            example = ex.rectTransform;
            example.anchorMin = example.anchorMax = new Vector2(0.5f, 0.5f); example.pivot = new Vector2(1f, 0f);
            example.sizeDelta = new Vector2(200, 64);
            var from = UiKit.Framed("from", example, new Color(0.45f, 0.3f, 0.15f));
            from.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(30, 30));
            UiKit.Label("w", from.transform, "camp", 10, UiKit.Text, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            var to = UiKit.Framed("to", example, new Color(0.7f, 0.32f, 0.1f));
            to.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(30, 30));
            UiKit.Label("w", to.transform, "fire", 10, UiKit.Text, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            for (int i = 0; i < 7; i++)
            {
                var c = UiKit.Label("chevron", example, ">", 18, UiKit.Gold, TextAnchor.MiddleCenter, true);
                c.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(52 + i * 16, 0), new Vector2(16, 24));
                chevronTexts.Add(c);
            }
            hand = UiKit.Image("hand", example, Color.white, UiKit.Circle).rectTransform;
            hand.GetComponent<Image>().raycastTarget = false;
            hand.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(25, 0), new Vector2(12, 12));
            root.gameObject.SetActive(false);
        }
        readonly List<Text> chevronTexts = new List<Text>();

        public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); shownKey = null; }

        // Every frame with the step's hint (null hides it).
        public void Refresh(KeyHintPlan.Hint? hint)
        {
            if (hint == null) { Hide(); return; }
            var h = hint.Value;
            Vector2? at = h.point == KeyHintPlan.WeaponPoint ? WeaponButton?.Invoke() : BarButton?.Invoke(h.kind);
            if (shownKey != h.key) { shownKey = h.key; shownAt = Time.unscaledTime; }
            root.gameObject.SetActive(true);
            // No button on screen to point at: the key and its line still show, low in the middle.
            arrow.gameObject.SetActive(at != null);
            Vector2 tip = at ?? new Vector2(Screen.width / 2f, Screen.height * 0.3f);
            float bob = 6f * Mathf.Sin(Time.unscaledTime * 4f);
            root.position = tip + Vector2.up * (at != null ? 22f + bob : 0f);

            float t = Time.unscaledTime - shownAt;
            bool two = h.key2 != null;
            bool down = two ? KeyHintPlan.PressedFirst(t) : KeyHintPlan.Pressed(t), down2 = two && KeyHintPlan.PressedSecond(t);
            float capW = h.key.Length > 1 ? 72f : 50f, capH = 50f, arrowH = at != null ? 50f : 0f;
            float apart = two ? capW / 2f + 6f : 0f;
            cap.sizeDelta = new Vector2(capW, capH);
            cap.anchoredPosition = new Vector2(-apart, arrowH);
            capFace.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, down ? -1f : 3f), new Vector2(-6, -8));
            capFace.GetComponent<Image>().color = down ? new Color(0.78f, 0.72f, 0.6f, 1f) : new Color(0.93f, 0.88f, 0.76f, 1f);
            capText.text = h.key;
            cap2.gameObject.SetActive(two);
            if (two)
            {
                cap2.sizeDelta = new Vector2(capW, capH);
                cap2.anchoredPosition = new Vector2(apart, arrowH);
                capFace2.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, down2 ? -1f : 3f), new Vector2(-6, -8));
                capFace2.GetComponent<Image>().color = down2 ? new Color(0.78f, 0.72f, 0.6f, 1f) : new Color(0.93f, 0.88f, 0.76f, 1f);
                capText2.text = h.key2;
            }

            words.text = h.words;
            words.rectTransform.sizeDelta = new Vector2(360, 0);
            words.rectTransform.sizeDelta = new Vector2(360, Mathf.Ceil(words.preferredHeight) + 2f);
            words.rectTransform.anchoredPosition = new Vector2(0, arrowH + capH + 8f);

            // Keep it on screen: the arrow stays on its button, the key and its line slide in from the edges.
            float half = 190f, x = root.position.x;
            float shift = x - half < 8f ? 8f + half - x : x + half > Screen.width - 8f ? Screen.width - 8f - half - x : 0f;
            cap.anchoredPosition += new Vector2(shift, 0);
            cap2.anchoredPosition += new Vector2(shift, 0);
            words.rectTransform.anchoredPosition += new Vector2(shift, 0);

            example.gameObject.SetActive(h.beltExample);
            if (h.beltExample)
            {
                example.anchoredPosition = new Vector2(shift - apart - capW / 2f - 12f, arrowH);
                // Two seconds to draw, one to hold, then again.
                float d = (t % 3f) / 2f;
                int lit = Mathf.Clamp(Mathf.FloorToInt(d * chevronTexts.Count + 0.001f), 0, chevronTexts.Count);
                for (int i = 0; i < chevronTexts.Count; i++) chevronTexts[i].enabled = i < lit;
                hand.anchoredPosition = new Vector2(25 + Mathf.Clamp01(d) * 150f, -6f);
            }
        }
    }
}
