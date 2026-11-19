using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The guided start's missions on screen (12 Nov, Yassine): a new mission shows big in the middle, then glides
    // and shrinks into the quest log, top left under the strip, where it stays with its count and the step's
    // sentence. Done: a tick, a short pause, the next one. Timing in MissionPlan; our own gold and brown look.
    // In a guided game it replaces the tutorial card as the place of the sentence, and carries the step's button.
    public class QuestLog
    {
        public readonly MissionPlan Plan = new MissionPlan();
        readonly RectTransform bigRoot, log;
        // The count as a small bar under the step's words (16 Nov, Yassine: "we should see progress 0 / 3 wood in the base").
        readonly Image countBack, countFill;
        readonly Text big, title, sentence, tick;
        // The instruction line flashes gold when it changes inside the same mission (12 Nov), so a new step is seen.
        string lastSentence; int lastMission = -2; float flashAt = -10f;
        public bool Flashing => MissionPlan.Flash(Time.unscaledTime - flashAt) > 0f;
        readonly Button button;
        readonly Text buttonText;
        public System.Action<string> OnStepButton, OnNextGame;
        public System.Func<string, string> WhyWords;   // a reason code in plain words (the catalog's)
        public string Words => log != null && log.gameObject.activeInHierarchy ? title.text + ": " + sentence.text : "";   // shots
        public System.Action OnRealGame;
        string stepButton = "", nextGameId;
        bool realGame;
        public const float Width = 360f;

        public QuestLog(Transform parent)
        {
            var plate = UiKit.Image("Mission", parent, new Color(0.10f, 0.06f, 0.04f, 0.88f));
            plate.raycastTarget = false;
            bigRoot = plate.rectTransform;
            bigRoot.anchorMin = bigRoot.anchorMax = bigRoot.pivot = new Vector2(0.5f, 0.5f);
            big = UiKit.Label("words", bigRoot, "", 30, UiKit.Gold, TextAnchor.MiddleCenter, true);
            big.horizontalOverflow = HorizontalWrapMode.Wrap;
            big.rectTransform.Fill();
            big.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            bigRoot.gameObject.SetActive(false);

            var frame = UiKit.Framed("QuestLog", parent, UiKit.Panel);
            log = frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -60), new Vector2(Width, 80));
            tick = UiKit.Label("tick", log, "", 20, UiKit.Good, TextAnchor.UpperCenter, true);
            tick.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(6, -6), new Vector2(22, 24));
            title = UiKit.Label("title", log, "", 16, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -8), new Vector2(-40, 22));
            sentence = UiKit.Label("sentence", log, "", 13, UiKit.Text, TextAnchor.UpperLeft);
            sentence.horizontalOverflow = HorizontalWrapMode.Wrap;
            sentence.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -32), new Vector2(-40, 20));
            countBack = UiKit.Image("count bar", log, new Color(0.25f, 0.2f, 0.16f, 1f));
            countBack.raycastTarget = false;
            countBack.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -56), new Vector2(-40, 6));
            countFill = UiKit.Image("count fill", countBack.transform, UiKit.Good);
            countFill.raycastTarget = false;
            countFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            button = UiKit.Button("tutorial button", log, "Got it", 13, Pressed);
            button.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-8, 8), new Vector2(120, 28));
            buttonText = button.GetComponentInChildren<Text>();
            log.gameObject.SetActive(false);
        }

        void Pressed()
        {
            if (stepButton.Length > 0) OnStepButton?.Invoke(stepButton);
            else if (nextGameId != null) OnNextGame?.Invoke(nextGameId);
            else if (realGame) OnRealGame?.Invoke();
        }

        public void Hide() { bigRoot.gameObject.SetActive(false); log.gameObject.SetActive(false); }
        // The docked log in screen pixels while it shows, null otherwise (the shots' overlap check).
        public Rect? ScreenRect => log.gameObject.activeInHierarchy ? Spotlight.ScreenRect(log) : (Rect?)null;

        // cover: how far down the strip reaches, in the parent's units. otherPopup: a toast or banner is up. left: where the
        // log starts from the left edge (16 Nov, Yassine: the hero box sat over it and cut the first letters off).
        public void Refresh(UiTutorial t, float cover, bool otherPopup, float left = 8f)
        {
            Plan.MinShowSeconds = t.missionMinShow;
            Plan.Update(Time.unscaledTime, t.Guided || (t.active && t.games > 0), t.mission, t.missionText ?? t.text, t.missionCount, t.missionTotal, t.missionDone, otherPopup);
            if (Plan.Now == MissionPlan.Phase.None) { Hide(); return; }

            var parent = (RectTransform)log.parent;
            Vector2 size = parent.rect.size;
            Vector2 dock = new Vector2(left, -(cover + 8f));
            log.anchoredPosition = dock;

            // Big, then the glide: from the middle to the log's corner, from full size to the log's title size.
            bool bigOn = Plan.Now == MissionPlan.Phase.Big || Plan.Now == MissionPlan.Phase.Glide;
            bigRoot.gameObject.SetActive(bigOn);
            if (bigOn)
            {
                big.text = string.IsNullOrEmpty(t.text) ? Plan.Text : t.text;
                float w = Mathf.Min(760f, size.x - 40f);
                big.rectTransform.offsetMin = new Vector2(16f, 8f); big.rectTransform.offsetMax = new Vector2(-16f, -8f);
                // The height its words take at full width (the plate is w wide before the glide shrinks it).
                var gen = big.GetGenerationSettings(new Vector2(w - 32f, 0f));
                float h = Mathf.Max(60f, big.cachedTextGeneratorForLayout.GetPreferredHeight(big.text, gen) / big.pixelsPerUnit + 24f);
                float g = Smooth(Plan.Glide);
                Vector2 middle = Vector2.zero;
                Vector2 corner = new Vector2(-size.x / 2f + dock.x + Width / 2f, size.y / 2f + dock.y - 20f);
                bigRoot.anchoredPosition = Vector2.Lerp(middle, corner, g);
                bigRoot.sizeDelta = new Vector2(Mathf.Lerp(w, Width, g), Mathf.Lerp(h, 40f, g));
                bigRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, g);
                bigRoot.SetAsLastSibling();
            }

            // The log, once docked: the title with its count, the step's sentence, a tick when done, the step's button.
            bool logOn = Plan.Now == MissionPlan.Phase.Docked || Plan.Now == MissionPlan.Phase.Ticked || Plan.Now == MissionPlan.Phase.Waiting && Plan.Text.Length > 0;
            log.gameObject.SetActive(logOn);
            if (!logOn) return;
            // Done looks done (12 Nov, Yassine): green "Done", the tick, for the whole 2.5 s.
            bool ticked = Plan.Now == MissionPlan.Phase.Ticked;
            title.text = ticked ? "Done: " + Plan.LogLine : Plan.LogLine;
            title.color = ticked ? UiKit.Good : UiKit.Gold;
            tick.text = ticked ? "✓" : "";
            // While the tick shows, the next step's words wait for their own mission (no mixed done and new).
            string now = ticked ? "" : t.text ?? "";
            if (!ticked && t.mission == lastMission && lastSentence != null && now != lastSentence) flashAt = Time.unscaledTime;
            if (!ticked) { lastMission = t.mission; lastSentence = now; }
            // Why it is not passing yet, under the sentence in the flame colour (19 Nov: a tower that reaches no road).
            string why = !ticked && !string.IsNullOrEmpty(t.why) ? (WhyWords != null ? WhyWords(t.why) : t.why) : null;
            sentence.text = why != null ? now + "\n<color=#" + ColorUtility.ToHtmlStringRGB(UiKit.Flame) + ">" + why + "</color>" : now;
            sentence.color = Color.Lerp(UiKit.Text, UiKit.Gold, MissionPlan.Flash(Time.unscaledTime - flashAt));
            stepButton = t.button ?? "";
            nextGameId = t.finished && t.nextGame >= 0 && !string.IsNullOrEmpty(t.nextGameId) ? t.nextGameId : null;
            realGame = t.finished && nextGameId == null;
            string label = stepButton.Length > 0 ? stepButton : nextGameId != null ? "Next game" : realGame ? "Start the real game" : "";
            button.gameObject.SetActive(label.Length > 0);
            buttonText.text = label;
            // Grows with its words.
            float th = Mathf.Max(22f, title.preferredHeight + 2f);
            title.rectTransform.sizeDelta = new Vector2(-40f, th);
            sentence.rectTransform.anchoredPosition = new Vector2(30f, -8f - th - 4f);
            float sh = Mathf.Max(18f, sentence.preferredHeight + 2f);
            sentence.rectTransform.sizeDelta = new Vector2(-40f, sh);
            // The count's bar under the words while the step counts something, filling as it happens.
            bool counts = !ticked && Plan.Total > 0;
            countBack.gameObject.SetActive(counts);
            float bar = counts ? 12f : 0f;
            if (counts)
            {
                countBack.rectTransform.anchoredPosition = new Vector2(30f, -8f - th - 4f - sh - 4f);
                countFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(Plan.Count / (float)Plan.Total), 1);
                countFill.rectTransform.sizeDelta = Vector2.zero;
            }
            log.sizeDelta = new Vector2(Width, 8f + th + 4f + sh + bar + (label.Length > 0 ? 44f : 10f));
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);

        // For the number checks: where the log is on screen, and whether the big text shows.
        public Rect LogRect => Spotlight.ScreenRect(log);
        public bool LogShown => log.gameObject.activeInHierarchy;
        public bool BigShown => bigRoot.gameObject.activeInHierarchy;
    }
}
