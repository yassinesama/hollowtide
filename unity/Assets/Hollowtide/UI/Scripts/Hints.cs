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
        readonly Text text;
        readonly Image back;

        public Hints(Transform parent, float bottom)
        {
            back = UiKit.Image("Hint", parent, new Color(0.08f, 0.06f, 0.05f, 0.85f));
            back.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(520, 40));
            text = UiKit.Label("text", back.transform, "", 20, UiKit.Text, TextAnchor.MiddleCenter, true);
            text.rectTransform.Fill();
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
            text.text = Touch ? HintPlan.TouchLines[current] : HintPlan.Lines[current];
            var c = UiKit.Text; c.a = a; text.color = c;
            // The backing fits the words and fades with them (18 Nov: the line ran over the hero's ring with nothing behind it).
            back.rectTransform.sizeDelta = new Vector2(text.preferredWidth + 40f, 42f);
            back.color = new Color(0.07f, 0.06f, 0.08f, 0.88f * a);
            back.color = new Color(0.08f, 0.06f, 0.05f, 0.85f * a);
        }
    }
}
