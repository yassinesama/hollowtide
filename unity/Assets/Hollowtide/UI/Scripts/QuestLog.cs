using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The steps on screen. A guided game's new mission shows big in the middle, then glides into the step card top left under
    // the strip (12 Nov, Yassine; timing in MissionPlan). The first day (19 Nov, Yassine: "go one by one, don't tell it to do
    // everything at once") has no big words: only the card, one step at a time, "Step 2 of 6", moving on by itself when done.
    // The card is the building card's look (StepCard). In a guided game it replaces the tutorial card as the place of the
    // sentence, and carries the step's button.
    public class QuestLog
    {
        public readonly MissionPlan Plan = new MissionPlan();
        readonly RectTransform bigRoot;
        readonly Text big;
        readonly StepCard card;
        public System.Action<string> OnStepButton, OnNextGame;
        public System.Func<string, string> WhyWords;   // a reason code in plain words (the catalog's)
        public string Words => card.Shown ? card.Words : "";   // shots
        public System.Action OnRealGame, OnSkip;
        public System.Action<string> OnSound;   // "step_new", "step_done": the card's sound rows
        // The step card's pace (StepPacePlan) and the "<" look at the step before, for PeekSeconds.
        readonly StepPacePlan pace = new StepPacePlan();
        const float PeekSeconds = 5f;
        float peekUntil = -1f;
        // 30 Nov (FTT-520, his words: "they can easily go back to see the different chain of quest"): a guided game keeps every step it
        // showed; each "<" goes one further back, for PeekSeconds after the last press.
        readonly System.Collections.Generic.List<(string title, string text, int step, int steps)> seen = new System.Collections.Generic.List<(string, string, int, int)>();
        string seenKey = "";
        int peekBack;
        public StepPacePlan Pace => pace;   // shots
        string stepButton = "", nextGameId;
        bool realGame, skip;
        public const float Width = StepCard.W;

        // The first day's steps (sim runs content's "first_day" tutorial in the plain game): one card, no big words.
        public static bool FirstDay(UiTutorial t) => t != null && t.active && (t.opening || t.gameId == "first_day");
        // A step with no mission of its own (the first day, an old First Night tutorial): the card alone, one step at a time.
        public static bool OneStep(UiTutorial t) => t != null && t.active && (FirstDay(t) || (!t.Guided && t.games == 0));

        public QuestLog(Transform parent, UiCatalog catalog)
        {
            // The mission's big words on the card look (19 Nov): the card's ink, line and diamonds, the display face.
            var plate = UiLook.Card("Mission", parent);
            plate.raycastTarget = false;
            bigRoot = plate.rectTransform;
            bigRoot.anchorMin = bigRoot.anchorMax = bigRoot.pivot = new Vector2(0.5f, 0.5f);
            big = UiLook.Label("words", bigRoot, "", 30, UiKit.Gold, TextAnchor.MiddleCenter, true);
            big.horizontalOverflow = HorizontalWrapMode.Wrap;
            big.rectTransform.Fill();
            bigRoot.gameObject.SetActive(false);
            card = new StepCard(parent, catalog, Pressed, Back);
        }

        void Pressed()
        {
            if (stepButton.Length > 0) OnStepButton?.Invoke(stepButton);
            else if (nextGameId != null) OnNextGame?.Invoke(nextGameId);
            else if (realGame) OnRealGame?.Invoke();
            else if (skip) OnSkip?.Invoke();
        }

        public void Hide() { bigRoot.gameObject.SetActive(false); card.Hide(); }
        // The card in screen pixels while it shows, null otherwise (the shots' overlap check).
        public Rect? ScreenRect => card.Shown ? card.ScreenRect : (Rect?)null;

        string Why(string code) => string.IsNullOrEmpty(code) ? null : WhyWords != null ? WhyWords(code) : code;

        // cover: how far down the strip reaches, in the parent's units. otherPopup: a toast or banner is up. left: where the
        // card starts from the left edge (16 Nov, Yassine: the hero box sat over it and cut the first letters off).
        public void Refresh(UiTutorial t, float cover, bool otherPopup, float left = 8f)
        {
            Vector2 dock = new Vector2(left, -(cover + 8f));
            bool one = OneStep(t);
            if (one || pace.Head != null)
            {
                // The card trails the game (19 Nov): each step at least 4 s, Done for 1.5 s, the next one slides in; a step already
                // true when it came up is skipped silently.
                float now = Time.unscaledTime;
                pace.Update(now, one, one ? t.gameId + ":" + t.game + ":" + t.step : null, t.text, t.why, t.step, t.steps, one && t.done);
                if (pace.Event != null) OnSound?.Invoke(pace.Event);
                bigRoot.gameObject.SetActive(false);
                if (pace.Now == StepPacePlan.Look.None) { card.Hide(); return; }
                if (pace.Now == StepPacePlan.Look.Wait) return;   // a step that may be skipped: the card stays as it was
                Buttons(t);
                string head = FirstDay(t) || t.gameId == null ? ContentData.ChecklistLine("title") ?? "First day" : "Tutorial";
                var prev = pace.Previous;
                if (prev != null && now < peekUntil)
                {
                    card.Show(dock, "Done", StepLinePlan.StepWords(prev.step, prev.steps), prev.text, null, true, -1f, "", 1f, true);
                    return;
                }
                var h = pace.Head;
                bool live = one && h.leftAt < 0f;   // the step on the card is still the game's own: its tip and button apply
                // An old tutorial's tip shows once the player stalls (the old card's "Tip:" line).
                string why = Why(h.why) ?? (live && t.stalled && !string.IsNullOrEmpty(t.helperText) ? t.helperText : null);
                card.Show(dock, head, StepLinePlan.StepWords(h.step, h.steps), h.text, why, pace.Now == StepPacePlan.Look.Done,
                    live && t.missionTotal > 0 ? t.missionCount / (float)t.missionTotal : -1f, live ? ButtonLabel() : "",
                    pace.EnterAge / StepPacePlan.EnterTime, prev != null, live ? t.missionItem : null, live ? BarWords(t.missionCount, t.missionTotal, t.missionItem) : "");
                return;
            }
            Plan.MinShowSeconds = t.missionMinShow;
            Plan.Update(Time.unscaledTime, t.Guided || (t.active && t.games > 0), t.mission, t.missionText ?? t.text, t.missionCount, t.missionTotal, t.missionDone, otherPopup);
            if (Plan.Now == MissionPlan.Phase.None) { Hide(); return; }

            var parent = (RectTransform)bigRoot.parent;
            Vector2 size = parent.rect.size;

            // Big, then the glide: from the middle to the card's corner, from full size to the card's title size.
            bool bigOn = Plan.Now == MissionPlan.Phase.Big || Plan.Now == MissionPlan.Phase.Glide;
            bigRoot.gameObject.SetActive(bigOn);
            if (bigOn)
            {
                big.text = StepLinePlan.Plain(string.IsNullOrEmpty(t.text) ? Plan.Text : t.text, card.NameOf);   // a marked word ({wood}) as its name, never its braces
                float w = Mathf.Min(760f, size.x - 40f);
                big.rectTransform.offsetMin = new Vector2(16f, 8f); big.rectTransform.offsetMax = new Vector2(-16f, -8f);
                var gen = big.GetGenerationSettings(new Vector2(w - 32f, 0f));
                float h = Mathf.Max(60f, big.cachedTextGeneratorForLayout.GetPreferredHeight(big.text, gen) / big.pixelsPerUnit + 24f);
                float g = Smooth(Plan.Glide);
                Vector2 corner = new Vector2(-size.x / 2f + dock.x + Width / 2f, size.y / 2f + dock.y - 30f);
                bigRoot.anchoredPosition = Vector2.Lerp(Vector2.zero, corner, g);
                bigRoot.sizeDelta = new Vector2(Mathf.Lerp(w, Width, g), Mathf.Lerp(h, 40f, g));
                bigRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, g);
                bigRoot.SetAsLastSibling();
            }

            // The card, once docked: the mission with its count, the step's line, Done when done, the step's button.
            bool on = Plan.Now == MissionPlan.Phase.Docked || Plan.Now == MissionPlan.Phase.Ticked || Plan.Now == MissionPlan.Phase.Waiting && Plan.Text.Length > 0;
            if (!on) { card.Hide(); return; }
            bool ticked = Plan.Now == MissionPlan.Phase.Ticked;
            Buttons(t);
            string key = t.gameId + ":" + t.step;
            if (key != seenKey && !string.IsNullOrEmpty(t.text)) { seenKey = key; seen.Add((Plan.Title, t.text, t.step, t.steps)); }
            if (peekBack > 0 && Time.unscaledTime < peekUntil && peekBack < seen.Count)
            {
                var old = seen[seen.Count - 1 - peekBack];
                card.Show(dock, old.title, StepLinePlan.StepWords(old.step, old.steps), old.text, null, true, -1f, "", 1f, true);
                return;
            }
            peekBack = 0;
            // While Done shows, the next step's words wait for their own mission (no mixed done and new).
            // FTT-475 (his rule 28 Nov): the title is the mission alone; its count is the bar under the text, with the item's icon ("0 / 5 stone").
            card.Show(dock, Plan.Title, StepLinePlan.StepWords(t.step, t.steps), ticked ? "" : t.text ?? "", ticked ? null : Why(t.why), ticked,
                !ticked && Plan.Total > 0 ? Plan.Count / (float)Plan.Total : -1f, ButtonLabel(), 1f, seen.Count > 1, ticked ? null : t.missionItem, ticked ? "" : BarWords(Plan.Count, Plan.Total, t.missionItem));
        }

        // "<": the one-step card toggles its look at the step before; a guided game's goes one step further back each press.
        void Back()
        {
            float now = Time.unscaledTime;
            if (seen.Count > 1) { peekBack = now < peekUntil ? Mathf.Min(peekBack + 1, seen.Count - 1) : 1; peekUntil = now + PeekSeconds; return; }
            peekUntil = now < peekUntil ? -1f : now + PeekSeconds;
        }

        void Buttons(UiTutorial t)
        {
            stepButton = t.button ?? "";
            nextGameId = t.finished && t.nextGame >= 0 && !string.IsNullOrEmpty(t.nextGameId) ? t.nextGameId : null;
            bool last = t.finished || (t.steps > 0 && t.step >= t.steps - 1);
            realGame = nextGameId == null && !FirstDay(t) && (t.finished || OneStep(t) && last);
            skip = OneStep(t) && !FirstDay(t) && !realGame;   // an old tutorial can be skipped, as on its old card
        }

        string BarWords(int count, int total, string item) => MissionPlan.BarWords(count, total, string.IsNullOrEmpty(item) ? null : card.NameOf(item).ToLowerInvariant());

        string ButtonLabel() => stepButton.Length > 0 ? stepButton : nextGameId != null ? "Next game" : realGame ? "Start the real game" : skip ? "Skip tutorial" : "";

        static float Smooth(float x) => x * x * (3f - 2f * x);

        // For the number checks: where the card is on screen, and whether the big words show.
        public Rect LogRect => card.ScreenRect;
        public bool LogShown => card.Shown;
        public bool BigShown => bigRoot.gameObject.activeInHierarchy;
    }
}
