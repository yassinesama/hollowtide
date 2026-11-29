using System.Collections;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-475 (his rules 28 Nov evening): the hero tutorial's step card at steps 1 to 4 (chop, handIn, dig, handInStone). A marked game word
    // shows its icon beside the word, the title is the mission alone ("GATHER BY HAND", no 0/5), and the goal is one row under the text: the
    // item's icon, the bar, "0 / 5 wood". Each step is reached by the sim's DebugTutorialStep, checked from the card's own words, and
    // photographed (Logs/stepcard/<n>-<step>.png) for his card.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_stepcard = Scene("stepcard", "maps/test-flat-arena", "-", "-", "-", p => p.StepCardScene());

        IEnumerator StepCardScene()
        {
            bool started = false;
            ui.StartGame("guided:guided-hero", () => started = true);
            yield return WaitFor(() => started, 10f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.TutActive, 10f);
            if (Cur == null || !Cur.TutActive) { Check("the step card shows the hero steps", false, "SETUP FAILED: no guided game started"); yield break; }
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            string dir = ShotDir("stepcard");
            var steps = new[] { ("chop", "wood"), ("handIn", "wood"), ("dig", "stone"), ("handInStone", "stone") };
            for (int n = 0; n < steps.Length; n++)
            {
                var (id, item) = steps[n];
                string jumped = null;
                runner.Send(new Hollowtide.Game.DebugTutorialStep(id), (ok, reason) => jumped = ok ? "ok" : reason);
                yield return WaitFor(() => jumped != null, 5f);
                // The card trails the game by its own pace (StepPacePlan): wait for its words to name this step's goal.
                yield return WaitFor(() => hud != null && hud.Quests.Words.Contains("/ 5 " + item), 12f);
                yield return new WaitForSeconds(0.6f);
                string words = hud != null ? hud.Quests.Words : "";
                Debug.Log($"parade {scene}: step {id} ({jumped}): card \"{words}\"");
                string title = words.Contains(":") ? words.Substring(0, words.IndexOf(':')) : words;
                Check($"step {n + 1} ({id}): the goal sits in the bar with its item", words.Contains("[0 / 5 " + item + "]") || words.Contains("/ 5 " + item + "]"), words);
                Check($"step {n + 1} ({id}): no count in the title", !title.Contains("/5") && !title.Contains("/ 5"), title);
                Photo(System.IO.Path.Combine(dir, $"{n + 1}-{id}.png"));
                yield return new WaitForSeconds(0.3f);
            }
        }
    }
}
