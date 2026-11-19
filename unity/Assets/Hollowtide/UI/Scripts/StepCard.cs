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

        public StepCard(Transform parent, UiCatalog catalog, System.Action pressed)
        {
            root = UiLook.Frame("StepCard", parent);
            root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -60), new Vector2(W, 120));
            root.GetComponent<Image>().color = new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 1f);
            title = UiLook.TitlePlate(root, "", -12, 36);
            title.fontSize = 18;
            stepWords = UiLook.Label("step", root, "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
            stepWords.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(-44, 18));
            line = new InlineWords(root, catalog);
            why = UiLook.Label("why", root, "", 13, UiKit.Flame, TextAnchor.UpperLeft);
            why.horizontalOverflow = HorizontalWrapMode.Wrap;
            why.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -100), new Vector2(-44, 18));
            countBack = UiLook.Round("count bar", root, UiLook.InkDeep);
            countBack.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(22, -110), new Vector2(-44, 8));
            countFill = UiLook.Round("count fill", countBack.transform, UiLook.Bar);
            countFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            button = UiKit.Button("tutorial button", root, "Got it", 13, pressed);
            button.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18, 14), new Vector2(130, 28));
            buttonText = button.GetComponentInChildren<Text>();
            root.gameObject.SetActive(false);
        }

        public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); Words = ""; }
        public bool Shown => root.gameObject.activeInHierarchy;
        public Rect ScreenRect => Spotlight.ScreenRect(root);

        // count: 0 to 1 while the step counts something, below 0 none. done: the title turns green and reads Done.
        public void Show(Vector2 dock, string head, string step, string words, string whyWords, bool done, float count, string buttonLabel)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.anchoredPosition = dock;
            string h = done ? "Done" : string.IsNullOrEmpty(head) ? "First day" : head;
            title.text = h.ToUpperInvariant();
            title.color = done ? UiKit.Good : UiKit.Gold;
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

        // A line of words and icons that wraps at its width; icons are the card's tiles, each with its name as a tip.
        sealed class InlineWords
        {
            const int Size = 17;
            const float IconS = 28f, LineH = 32f;
            public readonly RectTransform Root;
            readonly UiCatalog catalog;
            readonly List<Text> words = new List<Text>();
            readonly List<UiLook.Tile> icons = new List<UiLook.Tile>();
            readonly List<string> iconNames = new List<string>();
            string laidFor; float laidWidth, height; bool laidDone;
            public string Plain { get; private set; } = "";

            public InlineWords(RectTransform parent, UiCatalog catalog)
            {
                this.catalog = catalog;
                Root = UiKit.Rect("line", parent);
                Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -74), new Vector2(W - 44f, LineH));
            }

            bool IsItem(string id) => MiniJson.Obj(ContentData.Items, id) != null;
            string Name(string id)
            {
                if (IsItem(id)) return catalog.ItemName(id);
                var r = catalog.Row(id);
                if (r != null && !string.IsNullOrEmpty(r.label)) return r.label;
                var c = ContentData.Row(id);
                string n = c != null ? MiniJson.Str(c, "displayName") : null;
                return !string.IsNullOrEmpty(n) ? n : id.Replace('_', ' ');
            }

            public float Layout(string text, float width, bool done)
            {
                if (text == laidFor && Mathf.Approximately(width, laidWidth) && done == laidDone) return height;
                laidFor = text; laidWidth = width; laidDone = done;
                Plain = StepLinePlan.Plain(text, Name);
                foreach (var w in words) w.gameObject.SetActive(false);
                foreach (var t in icons) t.rect.gameObject.SetActive(false);
                int usedW = 0, usedI = 0;
                float x = 0f, y = 0f, space = Size * 0.3f;
                var colour = done ? UiLook.Muted : UiKit.Text;
                foreach (var p in StepLinePlan.Pieces(text))
                {
                    RectTransform rt; float w;
                    if (p.icon)
                    {
                        if (usedI == icons.Count)
                        {
                            var tile = UiLook.MakeTile(Root, IconS);
                            tile.fill.raycastTarget = true;   // the tip needs the pointer
                            int k = icons.Count;
                            iconNames.Add("");
                            UiKit.AddTip(tile.rect.gameObject, () => iconNames[k]);
                            icons.Add(tile);
                        }
                        var t = icons[usedI];
                        iconNames[usedI] = Name(p.text);
                        usedI++;
                        UiIcons.Apply(t.pic, IsItem(p.text) ? UiIcons.Group.Items : UiIcons.Group.Buildings, p.text, UiKit.Gold);
                        t.rect.gameObject.SetActive(true);
                        rt = t.rect; w = IconS;
                    }
                    else
                    {
                        if (usedW == words.Count) words.Add(UiLook.Label("word", Root, "", Size, UiKit.Text, TextAnchor.MiddleLeft));
                        var t = words[usedW++];
                        t.text = p.text; t.color = colour;
                        t.gameObject.SetActive(true);
                        w = t.preferredWidth;
                        rt = t.rectTransform;
                    }
                    float gap = x > 0f && !p.glued ? space : 0f;
                    if (x > 0f && !p.glued && x + gap + w > width) { x = 0f; y -= LineH; gap = 0f; }
                    rt.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(x + gap, y - LineH / 2f), new Vector2(w, p.icon ? IconS : LineH));
                    x += gap + w;
                }
                height = -y + LineH;
                Root.sizeDelta = new Vector2(width, height);
                return height;
            }
        }
    }
}
