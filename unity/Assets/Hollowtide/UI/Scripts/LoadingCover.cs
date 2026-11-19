using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The loading screen when a saved game resumes (19 Nov, Yassine): it covers everything until the game has caught up with the save.
    // In the game's look (19 Nov, design): a dark veil, the one card's frame in the middle, the title plate in the game's lettering
    // and gold, "Loading your game", a rounded bar like the health bars (or a ring of turning dots while the game gives no number),
    // and one tip from content's advice lines. World drives it (HollowtideUI.ShowLoading every frame, then HideLoading once); it
    // fades out over a quarter second so nothing flickers, and while it shows the UI takes no clicks or keys.
    public class LoadingCover
    {
        const float FadeSeconds = 0.25f, W = 460f, H = 250f;
        const int Dots = 8;
        readonly RectTransform root, barBack, spinner;
        readonly Image fill;
        readonly Image[] dots = new Image[Dots];
        readonly Text tip, words, stage;
        readonly CanvasGroup group;
        bool on;
        float alpha;

        // True while it shows: the UI under it takes no input.
        public bool Blocking => on;
        public bool Visible => alpha > 0f;

        // content/advice.json, read straight from content so the tip is never typed here.
        [System.Serializable] class AdviceRow { public string id, line; }
        [System.Serializable] class AdviceFile { public AdviceRow[] advice; }

        public LoadingCover(Transform canvas)
        {
            var veil = UiKit.Image("LoadingCover", canvas, new Color(0.03f, 0.028f, 0.035f, 1f));
            veil.raycastTarget = true;   // no click reaches the game under it
            root = veil.rectTransform;
            root.Fill();
            group = veil.gameObject.AddComponent<CanvasGroup>();
            // A picture, not a black page (19 Nov, Yassine: "loading should have an image"): the menu's still picture, darkened.
            var tex = Resources.Load<Texture2D>("World/menu_backdrop");
            if (tex != null)
            {
                var pic = UiKit.Rect("picture", root).gameObject.AddComponent<RawImage>();
                pic.texture = tex; pic.raycastTarget = false;
                pic.rectTransform.Fill();
                var fit = pic.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = tex.height > 0 ? (float)tex.width / tex.height : 16f / 9f;
                var shade = UiKit.Image("shade", root, new Color(0.02f, 0.02f, 0.04f, 0.45f));
                shade.raycastTarget = false;
                shade.rectTransform.Fill();
            }
            // A soft warm glow behind the card, so the page is not a flat black.
            var glow = UiKit.Image("glow", root, new Color(0.35f, 0.22f, 0.1f, 0.18f));
            glow.sprite = UiKit.Circle;
            glow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 620));
            var card = UiLook.Frame("card", root);
            card.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
            UiLook.TitlePlate(card, ContentData.GameTitle, -20, 60);
            words = UiLook.Label("words", card, "Loading your game", 18, UiKit.Text, TextAnchor.MiddleCenter, true);
            words.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(W - 40, 26));
            // The bar, rounded like a health bar.
            var back = UiLook.Round("bar", card, UiLook.InkDeep);
            barBack = back.rectTransform;
            barBack.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(W - 80, 14));
            fill = UiLook.Round("fill", barBack, UiKit.Gold);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            // The ring of dots, the brightest one leading.
            spinner = UiKit.Rect("spinner", card);
            spinner.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -156), new Vector2(56, 56));
            for (int i = 0; i < Dots; i++)
            {
                float a = i * Mathf.PI * 2f / Dots;
                var d = UiKit.Image("dot " + i, spinner, UiKit.Gold);
                d.sprite = UiKit.Circle;
                d.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(a) * 22f, Mathf.Cos(a) * 22f), new Vector2(9, 9));
                dots[i] = d;
            }
            stage = UiLook.Label("stage", card, "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
            stage.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -156), new Vector2(W - 40, 20));
            tip = UiLook.Label("tip", card, "", 14, UiLook.Muted, TextAnchor.MiddleCenter);
            tip.horizontalOverflow = HorizontalWrapMode.Wrap;
            tip.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(W - 60, 44));
            root.gameObject.SetActive(false);
        }

        // One tip from content, chosen when the cover appears; lines that wait for a side or a name are left out.
        static string PickTip()
        {
            var text = Resources.Load<TextAsset>("Content/advice");
            if (text == null) return "";
            AdviceFile file = null;
            try { file = JsonUtility.FromJson<AdviceFile>(text.text); } catch { return ""; }
            if (file?.advice == null) return "";
            var lines = new System.Collections.Generic.List<string>();
            foreach (var r in file.advice) if (!string.IsNullOrEmpty(r.line) && r.line.IndexOf('{') < 0) lines.Add(r.line);
            return lines.Count == 0 ? "" : "Tip: " + lines[Random.Range(0, lines.Count)];
        }

        // progress 0 to 1 fills the bar; below 0 shows the turning dots instead.
        public void Show(float progress) => Show(progress, "Loading your game", null);

        // The same with its own words ("Building the world") and the stage under the bar ("terrain cells").
        public void Show(float progress, string title, string stageWords)
        {
            words.text = title ?? "Loading";
            stage.text = string.IsNullOrEmpty(stageWords) ? "" : char.ToUpperInvariant(stageWords[0]) + stageWords.Substring(1);
            spinner.anchoredPosition = new Vector2(0, string.IsNullOrEmpty(stageWords) ? -156 : -176);
            if (!root.gameObject.activeSelf || !on) tip.text = PickTip();
            on = true;
            alpha = 1f;
            group.alpha = 1f;
            group.blocksRaycasts = true;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            bool known = progress >= 0f;
            barBack.gameObject.SetActive(known);
            spinner.gameObject.SetActive(!known);
            if (known) fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress), 1);
        }

        public void Hide() => on = false;

        // Every frame: the dots turn, and after Hide the cover fades out, then goes away.
        public void Tick()
        {
            if (!root.gameObject.activeSelf) return;
            if (spinner.gameObject.activeSelf)
            {
                int lead = (int)(Time.unscaledTime * 10f) % Dots;
                for (int i = 0; i < Dots; i++)
                {
                    int behind = (lead - i + Dots) % Dots;
                    var c = UiKit.Gold; c.a = 1f - behind / (float)Dots * 0.85f;
                    dots[i].color = c;
                }
            }
            if (on) return;
            alpha -= Time.unscaledDeltaTime / FadeSeconds;
            group.alpha = Mathf.Max(0f, alpha);
            group.blocksRaycasts = alpha > 0.5f;
            if (alpha <= 0f) root.gameObject.SetActive(false);
        }
    }
}
