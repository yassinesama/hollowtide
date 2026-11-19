using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The loading screen when a saved game resumes (19 Nov, Yassine): it covers everything in the title look, "Loading your game",
    // a gold bar (or a turning ring while the game gives no number), until the game has caught up with the save. World drives it
    // (HollowtideUI.ShowLoading every frame, then HideLoading once); it fades out over a quarter second so nothing flickers, and
    // while it shows the UI takes no clicks or keys.
    public class LoadingCover
    {
        const float FadeSeconds = 0.25f;
        readonly RectTransform root, barBack, spinner;
        readonly Image fill;
        readonly CanvasGroup group;
        bool on;
        float alpha;

        // True while it shows or fades: the UI under it takes no input.
        public bool Blocking => on;
        public bool Visible => alpha > 0f;

        public LoadingCover(Transform canvas)
        {
            var back = UiKit.Image("LoadingCover", canvas, new Color(0.02f, 0.02f, 0.05f, 1f));
            back.raycastTarget = true;   // no click reaches the game under it
            root = back.rectTransform;
            root.Fill();
            group = back.gameObject.AddComponent<CanvasGroup>();
            var title = UiKit.Label("title", root, "Hollowtide", 44, UiKit.Gold, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(600, 70));
            var words = UiKit.Label("words", root, "Loading your game", 26, UiKit.Text, TextAnchor.MiddleCenter, true);
            words.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 24), new Vector2(600, 40));
            var bar = UiKit.Image("bar", root, new Color(0, 0, 0, 0.6f));
            barBack = bar.rectTransform;
            barBack.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(420, 14));
            fill = UiKit.Image("fill", barBack, UiKit.Gold);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var ring = UiKit.Image("spinner", root, UiKit.Gold);
            ring.sprite = UiLook.Ring;
            spinner = ring.rectTransform;
            spinner.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(34, 34));
            // A gap in the ring so its turning shows: a dark notch on one side.
            var notch = UiKit.Image("notch", spinner, new Color(0.02f, 0.02f, 0.05f, 1f));
            notch.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(10, 12));
            root.gameObject.SetActive(false);
        }

        // progress 0 to 1 fills the bar; below 0 shows the turning ring instead.
        public void Show(float progress)
        {
            on = true;
            alpha = 1f;
            group.alpha = 1f;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            bool known = progress >= 0f;
            barBack.gameObject.SetActive(known);
            spinner.gameObject.SetActive(!known);
            if (known) fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress), 1);
        }

        public void Hide() => on = false;

        // Every frame: the ring turns, and after Hide the cover fades out, then goes away.
        public void Tick()
        {
            if (!root.gameObject.activeSelf) return;
            if (spinner.gameObject.activeSelf) spinner.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 270f);
            if (on) return;
            alpha -= Time.unscaledDeltaTime / FadeSeconds;
            group.alpha = Mathf.Max(0f, alpha);
            group.blocksRaycasts = alpha > 0.5f;
            if (alpha <= 0f) { root.gameObject.SetActive(false); group.blocksRaycasts = true; }
        }
    }
}
