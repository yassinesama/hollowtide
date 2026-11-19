using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // One step on the card look (19 Nov, Yassine: "use the new card kind of design, stop that old ugly shit"): the building card's
    // frame with its corner diamonds, its title plate and fonts, a small "Step 2 of 6", the step's one line with item and building
    // icons on their tiles in place of the words (each icon names itself under the pointer), why it is not passing yet in the
    // flame colour, a count bar, and the step's button. Docked top left under the strip, off the play field.
    public class StepCard
    {
        public const float W = 360f;
        readonly RectTransform root;
        readonly Text title, stepWords, why;
        readonly InlineWords line;
        readonly Image countBack, countFill;
        readonly Button button;
        readonly Text buttonText;
        public string Words { get; private set; } = "";   // shots: title, step, the line in plain words

        readonly Button back;

        public StepCard(Transform parent, UiCatalog catalog, System.Action pressed, System.Action onBack = null)
        {
            root = UiLook.Frame("StepCard", parent);
            root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -60), new Vector2(W, 120));
            root.GetComponent<Image>().color = new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 1f);
            title = UiLook.TitlePlate(root, "", -12, 36);
            title.fontSize = 18;
            stepWords = UiLook.Label("step", root, "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
            stepWords.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(-44, 18));
            line = new InlineWords(root, catalog, 17);
            line.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -74), new Vector2(W - 44f, 32f));
            why = UiLook.Label("why", root, "", 13, UiKit.Flame, TextAnchor.UpperLeft);
            why.horizontalOverflow = HorizontalWrapMode.Wrap;
            why.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -100), new Vector2(-44, 18));
            countBack = UiLook.Round("count bar", root, UiLook.InkDeep);
            countBack.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -110), new Vector2(-44, 8));
            countFill = UiLook.Round("count fill", countBack.transform, UiLook.Bar);
            countFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            // "<" rereads the step before (19 Nov, Yassine: steps went by before he could read them).
            back = UiKit.Button("step back", root, "<", 14, () => onBack?.Invoke());
            back.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -52), new Vector2(26, 20));
            UiKit.AddTip(back.gameObject, () => "The step before");
            back.gameObject.SetActive(false);
            button = UiKit.Button("tutorial button", root, "Got it", 13, pressed);
            button.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18, 14), new Vector2(130, 28));
            buttonText = button.GetComponentInChildren<Text>();
            root.gameObject.SetActive(false);
        }

        public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); Words = ""; }
        public bool Shown => root.gameObject.activeInHierarchy;
        public Rect ScreenRect => Spotlight.ScreenRect(root);

        // count: 0 to 1 while the step counts something, below 0 none. done: the title turns green and reads Done.
        // enter: 0 as a new step comes in, 1 settled (the card slides in a little and its title flashes); canBack: "<" shows.
        public void Show(Vector2 dock, string head, string step, string words, string whyWords, bool done, float count, string buttonLabel, float enter = 1f, bool canBack = false)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            float e = Mathf.Clamp01(enter), ease = e * e * (3f - 2f * e);
            root.anchoredPosition = dock + new Vector2(-28f * (1f - ease), 0f);
            if (back.gameObject.activeSelf != canBack) back.gameObject.SetActive(canBack);
            stepWords.rectTransform.localScale = Vector3.one * (1f + 0.3f * (1f - ease));
            string h = done ? "Done" : string.IsNullOrEmpty(head) ? "First day" : head;
            title.text = h.ToUpperInvariant();
            title.color = done ? UiKit.Good : Color.Lerp(Color.white, UiKit.Gold, ease);
            stepWords.text = step ?? "";
            float y = string.IsNullOrEmpty(step) ? -54f : -74f;
            line.Root.anchoredPosition = new Vector2(22f, y);
            float lh = line.Layout(words ?? "", W - 44f, done);
            y -= lh + 4f;
            bool hasWhy = !done && !string.IsNullOrEmpty(whyWords);
            why.gameObject.SetActive(hasWhy);
            if (hasWhy)
            {
                why.text = whyWords;
                why.rectTransform.anchoredPosition = new Vector2(22f, y);
                float wh = Mathf.Max(18f, why.preferredHeight + 2f);
                why.rectTransform.sizeDelta = new Vector2(-44f, wh);
                y -= wh + 4f;
            }
            bool counts = !done && count >= 0f;
            countBack.gameObject.SetActive(counts);
            if (counts)
            {
                countBack.rectTransform.anchoredPosition = new Vector2(22f, y - 2f);
                countFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(count), 1);
                countFill.rectTransform.sizeDelta = Vector2.zero;
                y -= 14f;
            }
            bool hasButton = !string.IsNullOrEmpty(buttonLabel);
            button.gameObject.SetActive(hasButton);
            if (hasButton) { buttonText.text = buttonLabel; y -= 38f; }
            root.sizeDelta = new Vector2(W, -y + 14f);
            Words = h + (string.IsNullOrEmpty(step) ? "" : " (" + step + ")") + ": " + line.Plain + (hasWhy ? " / " + whyWords : "");
        }
    }
}
