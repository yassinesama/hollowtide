using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // First Night's step card: one line of instruction at the top of the screen, a tick for the moment a
    // step is passed, the helper's words and an arrow to the bar button or the map spot once the player
    // stalls (the sim says when). Skip tutorial stays on the card; on the last step it reads Start the
    // real game. The steps are content: nothing here knows what they are.
    public class TutorialCard
    {
        const float Height = 44f;

        readonly bool touch;
        readonly float helperHeight;   // a phone's words are longer: two lines
        readonly RectTransform root, arrow;
        readonly Text line, tick, helper, say;
        readonly Button button;
        readonly Text buttonText;
        bool lastStep;

        public System.Action OnSkip, OnRealGame;
        // The bar button of a kind in screen pixels, null when the bar does not show it.
        public System.Func<string, Vector2?> BarButton;
        public System.Func<Vector2, Vector2> WorldToScreen;

        // Every frame: under whatever the top strip covers now, never higher than where it was made (12 Nov).
        readonly float firstTop;
        public void Under(float cover)
        {
            float top = Mathf.Max(firstTop, cover + 8f);
            if (Mathf.Abs(-root.anchoredPosition.y - top) < 0.5f) return;
            root.anchoredPosition = new Vector2(0, -top);
            say.rectTransform.anchoredPosition = new Vector2(0, -top - root.sizeDelta.y - 12f);
        }

        public TutorialCard(Transform parent, float top, bool touch)
        {
            firstTop = top;
            this.touch = touch;
            helperHeight = touch ? 40f : 22f;
            root =UiKit.Framed("Tutorial", parent, UiKit.Panel).rectTransform;
            root.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -top), new Vector2(620, Height));
            tick = UiKit.Label("tick", root, "", 22, UiKit.Good, TextAnchor.MiddleCenter, true);
            tick.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -7), new Vector2(26, 30));
            line = UiKit.Label("line", root, "", 17, UiKit.Text, TextAnchor.MiddleLeft, true);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;   // a guided sentence wraps and the card grows (12 Nov)
            line.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(38, -7), new Vector2(-210, 30));
            button = UiKit.Button("tutorial button", root, "Skip tutorial", 13, Pressed);
            button.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -7), new Vector2(160, 30));
            buttonText = button.GetComponentInChildren<Text>();
            helper = UiKit.Label("helper", root, "", 13, UiKit.TextDim, TextAnchor.MiddleLeft);
            helper.fontStyle = FontStyle.Italic;   // a tip, never to be read as the step itself
            helper.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(38, -Height + 4f), new Vector2(-50, helperHeight));
            if (touch) helper.horizontalOverflow = HorizontalWrapMode.Wrap;
            say = UiKit.Label("say", parent, "", 20, UiKit.Gold, TextAnchor.MiddleCenter, true);
            say.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -top - Height - helperHeight - 12f), new Vector2(760, 30));
            say.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            // A big arrow pointing down, its tip at the rect's position, dark edged so it shows on trees.
            arrow = UiKit.Rect("pointer", parent);
            arrow.sizeDelta = Vector2.zero;
            void Stroke(float x, float y, float w, float h, float turn)
            {
                var bar = UiKit.Image("stroke", arrow, UiKit.Gold);
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(x, y), new Vector2(w, h));
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, turn);
                var edge = bar.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0, 0, 0, 0.95f); edge.effectDistance = new Vector2(2, -2);
            }
            Stroke(0, 0, 10, 60, 0);
            Stroke(0, 0, 10, 30, 40);
            Stroke(0, 0, 10, 30, -40);
            arrow.gameObject.SetActive(false);
            Hide();
        }

        void Hide()
        {
            root.gameObject.SetActive(false);
            say.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
        }

        string Words(string phone, string mouse) => touch && !string.IsNullOrEmpty(phone) ? phone : mouse;

        // A guided step's own button ("Got it", 12 Nov): pressed, it sends TutorialButton with this label.
        public System.Action<string> OnStepButton;
        string stepButton = "";
        public System.Action<string> OnNextGame;
        string nextGameId;
        void Pressed()
        {
            if (stepButton.Length > 0) OnStepButton?.Invoke(stepButton);
            else if (nextGameId != null) OnNextGame?.Invoke(nextGameId);
            else if (lastStep) OnRealGame?.Invoke();
            else OnSkip?.Invoke();
        }
        public float Bottom { get; private set; }

        public void Refresh(UiTutorial t)
        {
            // A guided game's sentence lives in the quest log (12 Nov, Yassine); the card stays for First Night.
            if (!t.active || t.Guided || t.games > 0 || QuestLog.FirstDay(t)) { Hide(); return; }   // the first day's steps are the step card's
            root.gameObject.SetActive(true);
            lastStep = t.finished || t.step >= t.steps - 1;
            line.text = Words(t.touchText, t.text);
            tick.text = t.done ? "✓" : "";
            stepButton = t.button ?? "";
            // A guided game done with another to follow: the button starts it, at a moment the player sees.
            nextGameId = t.finished && t.nextGame >= 0 && !string.IsNullOrEmpty(t.nextGameId) ? t.nextGameId : null;
            buttonText.text = stepButton.Length > 0 ? stepButton : nextGameId != null ? "Next game" : lastStep ? "Start the real game" : "Skip tutorial";

            string tip = Words(t.helperTouchText, t.helperText);
            bool help = t.stalled && !t.done && !string.IsNullOrEmpty(tip);
            helper.text = help ? "Tip: " + tip : "";
            // The card grows with its sentence (a guided step's is up to 100 letters: two or three lines).
            float lineH = Mathf.Max(30f, Mathf.Ceil(line.preferredHeight) + 2f);
            line.rectTransform.sizeDelta = new Vector2(line.rectTransform.sizeDelta.x, lineH);
            float h = Height - 30f + lineH;
            helper.rectTransform.anchoredPosition = new Vector2(38, -h + 4f);
            root.sizeDelta = new Vector2(620, help ? h + helperHeight : h);
            Bottom = -root.anchoredPosition.y + root.sizeDelta.y;
            say.rectTransform.anchoredPosition = new Vector2(0, -Bottom - 12f);
            say.text = t.say ?? "";
            say.gameObject.SetActive(!string.IsNullOrEmpty(t.say));

            Vector2? target = null;
            if (t.stalled && !t.done)
            {
                if (t.barKind != null) target = BarButton?.Invoke(t.barKind);
                if (target == null && t.isLine) target = WorldToScreen?.Invoke((t.from + t.to) / 2f);
                else if (target == null && t.hasSpot) target = WorldToScreen?.Invoke(t.spot);
            }
            arrow.gameObject.SetActive(target != null);
            if (target != null) arrow.position = target.Value + Vector2.up * (14f + 8f * Mathf.Sin(Time.unscaledTime * 4f));
        }
    }
}
