using System.Collections;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class Parade
    {
        internal static readonly bool Scene_herospot = Scene("herospot", "maps/test-flat-arena", "-", "-", "-", p => p.HeroSpotScene());

        // FTT-469 (his shot 28 Nov 19:46: at the tutorial start the hero stands in the marked circle and is too small to see): the hero chapter's first step ("Learn to move") draws a bobbing arrow over the hero.
        // The scene starts that chapter, checks the arrow is drawn at step 0 from the default camera, and photographs it; it must be gone once the step is past.
        IEnumerator HeroSpotScene()
        {
            string dir = ShotDir("herospot");
            bool started = false;
            ui.StartGame("guided:guided-hero", () => started = true);
            yield return WaitFor(() => started, 10f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.TutActive, 10f);
            yield return new WaitForSeconds(1.5f);
            bool arrow = false;
            for (int f = 0; f < 30 && !arrow; f++) { FrameCap.Stir(); yield return null; arrow = GuideMarks.HeroArrow; }
            Check("at the first tutorial step an arrow is drawn over the hero", Cur != null && Cur.TutStep == 0 && arrow, $"step {Cur?.TutStep}, arrow {arrow}");
            Photo(System.IO.Path.Combine(dir, "1-start-hero-arrow"));
            yield return new WaitForEndOfFrame(); yield return null;
            string jumped = null;
            runner.Send(new Hollowtide.Game.DebugTutorialStep("chop"), (ok, reason) => jumped = ok ? "ok" : reason);
            yield return WaitFor(() => jumped != null, 5f);
            yield return new WaitForSeconds(0.5f);
            bool gone = false;
            for (int f = 0; f < 30 && !gone; f++) { FrameCap.Stir(); yield return null; gone = !GuideMarks.HeroArrow; }
            Check("the arrow over the hero is gone after the first step", jumped == "ok" && gone, $"jump {jumped}, step {Cur?.TutStep}, arrow {GuideMarks.HeroArrow}");
        }
    }
}
