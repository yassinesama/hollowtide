using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The first minute hints: three short lines, each shown once per launch of the game, then faded.
    // 1 at the start, 2 when the hero first carries something, 3 when he first empties his back
    // (or 25 seconds after hint 2, whichever comes first).
    public class Hints
    {
        static readonly string[] TouchLines =
        {
            "Walk to a tree with the stick, then press Act",
            "Bring it to the core and press Act: it joins your pile",
            "Tap Build, pick the Lumber camp, slide the map onto the woods, tap Place",
            "Walls do not mend by themselves: bring its own wood, planks or blocks and press Act",
        };
        public bool Touch;

        static readonly string[] Lines =
        {
            "Right click a tree to gather wood",
            "Bring it to the core, it joins your pile",
            "Build a Lumber camp on the woods, then a belt",
            "Walls do not mend by themselves: bring a damaged piece its own wood, planks or blocks",
        };
        const float Show = 7f, Fade = 1f;

        // Once per launch, not once per run: Play again does not repeat them.
        static readonly bool[] shown = new bool[4];
        readonly Text text;
        readonly Image back;
        int current = -1;
        float startedAt, firstFrame = -1f, hint2At = -1f;
        bool carried, emptied;
        int lastStack;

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

        void Start(int i)
        {
            if (shown[i] || current >= 0) return;
            shown[i] = true; current = i; startedAt = Time.unscaledTime;
            if (i == 1) hint2At = startedAt;
        }

        public void Hide() => back.gameObject.SetActive(false);

        public void Refresh(UiState s)
        {
            // Nothing before the first state: only that says whether First Night is on, and the step card speaks then.
            if (s.hearthfire.id == 0 || s.tutorial.active) { back.gameObject.SetActive(false); return; }
            if (firstFrame < 0) firstFrame = Time.unscaledTime;
            var h = s.hero;
            if (h.Carrying) carried = true;
            if (lastStack > 0 && h.Total == 0) emptied = true;
            lastStack = h.Total;

            if (Time.unscaledTime - firstFrame > 1.5f) Start(0);
            if (carried && shown[0]) Start(1);
            if (shown[1] && (emptied || (hint2At > 0 && Time.unscaledTime - hint2At > 25f))) Start(2);
            // Once, the first time any wall piece is hurt.
            if (!shown[3] && shown[0]) foreach (var w in s.walls) if (w.hp < w.maxHp) { Start(3); break; }

            if (current < 0 || s.result != UiRunResult.Playing) { back.gameObject.SetActive(false); return; }
            float age = Time.unscaledTime - startedAt;
            if (age > Show + Fade) { current = -1; back.gameObject.SetActive(false); return; }
            float a = age > Show ? 1f - (age - Show) / Fade : Mathf.Clamp01(age / 0.3f);
            back.gameObject.SetActive(true);
            text.text = Touch ? TouchLines[current] : Lines[current];
            var c = UiKit.Text; c.a = a; text.color = c;
            back.color = new Color(0.08f, 0.06f, 0.05f, 0.85f * a);
        }
    }
}
