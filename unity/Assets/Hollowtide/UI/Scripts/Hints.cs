using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The first minute hints: draws what HintPlan says, so the newcomer run reads the same lines at the
    // same moments (12 Nov). Each shows once per launch of the game, then fades.
    public class Hints
    {
        public bool Touch;

        // Once per launch, not once per run: Play again does not repeat them.
        static readonly HintPlan plan = new HintPlan();
        readonly InlineWords text;
        readonly Image back;
        readonly CanvasGroup fade;
        const float MaxW = 560f;
        public string Words => back.gameObject.activeSelf ? text.Plain : "";   // shots
        public Transform Root => back.transform;

        // On the card look, slim and small, just over the build bar (19 Nov, Yassine's 15:54 shot: a big band crossed the field);
        // items as their icons in the line.
        public Hints(Transform parent, float bottom, UiCatalog catalog)
        {
            back = UiLook.Card("Hint", parent, true);
            back.raycastTarget = false;
            back.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(MaxW, 36));
            fade = back.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts = false;
            text = new InlineWords(back.rectTransform, catalog, 15) { Align = TextAnchor.MiddleCenter };
            text.Root.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MaxW - 32f, 28f));
            back.gameObject.SetActive(false);
            // Under every panel and menu, just above the world signs: a hint never covers a button.
            back.transform.SetSiblingIndex(1);
        }

        public void Hide() => back.gameObject.SetActive(false);

        public void Refresh(UiState s)
        {
            // Nothing before the first state: only that says whether First Night is on, and the step card speaks then.
            bool wallHurt = false;
            foreach (var w in s.walls) if (w.hp < w.maxHp) { wallHurt = true; break; }
            var h = s.hero;
            int current = plan.Update(Time.unscaledTime, s.hearthfire.id != 0, s.tutorial.active, s.result == UiRunResult.Playing, h.Carrying, h.Total, wallHurt, out float a);
            if (current < 0) { back.gameObject.SetActive(false); return; }
            back.gameObject.SetActive(true);
            float lh = text.Layout(Touch ? HintPlan.TouchLines[current] : HintPlan.Lines[current], MaxW - 32f, false);
            // The card fits the words and fades with them (18 Nov: the line ran over the hero's ring with nothing behind it).
            text.Root.sizeDelta = new Vector2(MaxW - 32f, lh);
            back.rectTransform.sizeDelta = new Vector2(MaxW, lh + 10f);
            fade.alpha = a;
        }
    }
}
