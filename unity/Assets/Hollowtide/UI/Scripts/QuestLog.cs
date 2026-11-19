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
        public System.Action OnRealGame;
        string stepButton = "", nextGameId;
        bool realGame;
        public const float Width = StepCard.W;

        // The first day's steps (sim runs content's "first_day" tutorial in the plain game): one card, no big words.
        public static bool FirstDay(UiTutorial t) => t != null && t.active && t.gameId == "first_day";

        public QuestLog(Transform parent, UiCatalog catalog)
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
            card = new StepCard(parent, catalog, Pressed);
        }

        void Pressed()
        {
            if (stepButton.Length > 0) OnStepButton?.Invoke(stepButton);
            else if (nextGameId != null) OnNextGame?.Invoke(nextGameId);
            else if (realGame) OnRealGame?.Invoke();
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
            if (FirstDay(t))
            {
                bigRoot.gameObject.SetActive(false);
                Buttons(t);
                card.Show(dock, ContentData.ChecklistLine("title") ?? "First day", StepLinePlan.StepWords(t.step, t.steps), t.text, Why(t.why), t.done,
                    t.missionTotal > 0 ? t.missionCount / (float)t.missionTotal : -1f, ButtonLabel());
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
                big.text = string.IsNullOrEmpty(t.text) ? Plan.Text : t.text;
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
            // While Done shows, the next step's words wait for their own mission (no mixed done and new).
            card.Show(dock, Plan.LogLine, StepLinePlan.StepWords(t.step, t.steps), ticked ? "" : t.text ?? "", ticked ? null : Why(t.why), ticked,
                !ticked && Plan.Total > 0 ? Plan.Count / (float)Plan.Total : -1f, ButtonLabel());
        }

        void Buttons(UiTutorial t)
        {
            stepButton = t.button ?? "";
            nextGameId = t.finished && t.nextGame >= 0 && !string.IsNullOrEmpty(t.nextGameId) ? t.nextGameId : null;
            realGame = t.finished && nextGameId == null && !FirstDay(t);
        }

        string ButtonLabel() => stepButton.Length > 0 ? stepButton : nextGameId != null ? "Next game" : realGame ? "Start the real game" : "";

        // The plain game's first day checklist until sim runs the steps itself: its first open row, alone, on the same card.
        public void RefreshDay(IReadOnlyList<UiCheck> list, float cover, float left, System.Func<string, int> pile, UiCatalog catalog)
        {
            bigRoot.gameObject.SetActive(false);
            var rows = new List<(bool, bool)>();
            if (list != null) foreach (var c in list) rows.Add((c.ticks, c.done));
            var (at, step, steps) = StepLinePlan.Current(rows);
            if (at < 0) { card.Hide(); return; }
            var row = list[at];
            stepButton = ""; nextGameId = null; realGame = false;
            string why = Why(row.why) ?? DayListPlan.Needs(row.need, pile, catalog.ItemName);
            card.Show(new Vector2(left, -(cover + 8f)), ContentData.ChecklistLine("title") ?? "First day", StepLinePlan.StepWords(step, steps),
                DayListPlan.Line(row.id, ContentData.ChecklistLine(row.id)), why, false, -1f, "");
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);

        // For the number checks: where the card is on screen, and whether the big words show.
        public Rect LogRect => card.ScreenRect;
        public bool LogShown => card.Shown;
        public bool BigShown => bigRoot.gameObject.activeInHierarchy;
    }
}
