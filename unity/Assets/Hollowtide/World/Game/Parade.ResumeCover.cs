using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "resumecover" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_resumecover = Scene("resumecover", "maps/abbey", "proof", "-", "-", p => p.ResumeCoverScene());

        // 19 Nov (Yassine: a loading screen when resuming until it catches up): resumecover -savefile <a check copy>: Continue's own
        // path (ContinueSave) on the copy; every frame the world draws before the reveal must be under the loading screen. Pictures
        // while covered and right after the reveal.
        IEnumerator ResumeCoverScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/resumecover" : "../../../../Logs/resumecover");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            var args = TestRun.Args;
            int at = System.Array.IndexOf(args, "-savefile");
            string src = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            if (src == null || !System.IO.File.Exists(src)) { Check("a save to resume", false, "-savefile missing"); yield break; }
            string dst = System.IO.Path.Combine(Application.temporaryCachePath, "resumecover-save.txt");
            System.IO.File.Copy(src, dst, true);
            System.IO.File.Copy(src.Substring(0, src.Length - 4) + ".state", dst + ".state", true);
            SaveSlot.InitForCheck(dst);
            UiGameBridge.Saved = SaveSlot.Load(ContentSource.LoadAll());
            // design (content dd2e349f gained a monster row): say exactly what Continue does with his save on this content.
            Debug.Log($"parade {scene}: his save {(UiGameBridge.Saved == null ? "is NOT offered by the menu (no Continue button)" : $"is offered: {UiGameBridge.Saved.MapName} night {UiGameBridge.Saved.Night}, tick {UiGameBridge.Saved.EndTick}")}");
            if (UiGameBridge.Saved == null) { Check("the save is offered", false, "not offered: the menu shows no Continue for it"); yield break; }
            // design: an unloadable save shows the greyed line before any press, and a press deletes nothing.
            string cannot = null;
            for (float tp = Time.realtimeSinceStartup; cannot == null && Time.realtimeSinceStartup - tp < 6f; ) { cannot = ui.SaveCannotLoad; yield return null; }
            Debug.Log($"parade {scene}: the menu's line for it: {cannot ?? "none (it loads)"}");
            if (cannot != null)
            {
                bool back = false;
                ui.ContinueSave(() => back = true);
                for (float tq = Time.realtimeSinceStartup; !back && Time.realtimeSinceStartup - tq < 60f; ) yield return null;
                bool kept = System.IO.File.Exists(dst) && System.IO.File.Exists(dst + ".state") && UiGameBridge.Saved != null;
                Check("an unloadable save: the menu says why before any press, and a press deletes nothing", back && kept && ui.LoadCancelled == false,
                      $"line \"{cannot}\"; Continue {(back ? "came back" : "never came back")}, save {(kept ? "kept" : "DELETED")}; told: {ui.ResumeMismatch ?? "nothing"}");
                SaveSlot.Held = true;
                yield break;
            }
            bool revealed = false;
            int leaks = 0, framesBefore = UiGameBridge.WorldFrames, shots = 0, runBefore = runner.RunNumber;
            ui.ContinueSave(() => revealed = true);
            float t0 = Time.realtimeSinceStartup;
            while (!revealed && Time.realtimeSinceStartup - t0 < 200f)
            {
                // Only the resumed run's frames count (the run before keeps drawing behind the menu until the restart).
                if (runner.RunNumber != runBefore && UiGameBridge.WorldFrames != framesBefore && !UiGameBridge.ResumeCovered) leaks++;
                framesBefore = UiGameBridge.WorldFrames;
                if (UiGameBridge.ResumeCovered && shots == 0 && UiGameBridge.ResumeFramesHidden > 0)
                { Photo(System.IO.Path.Combine(dir, "1-loading-screen-while-catching-up.png")); shots++; }
                yield return null;
            }
            yield return new WaitForSeconds(0.6f);
            Photo(System.IO.Path.Combine(dir, "2-after-the-reveal.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            SaveSlot.Held = true;
            Debug.Log($"parade {scene}: Continue ended by {SaveResume.Way ?? "nothing"}{(SaveResume.Error != null ? ", error: " + SaveResume.Error : "")}{(SaveResume.WhyReplay != null ? ", replay because " + SaveResume.WhyReplay : "")}{(string.IsNullOrEmpty(ui.ResumeMismatch) ? "" : ", told him: " + ui.ResumeMismatch)}; run day {Cur?.Day}, {Cur?.BuildingCount} buildings");
            Check("Continue loads his save by its state, no error", SaveResume.Ready && SaveResume.Error == null, $"{SaveResume.Way ?? "nothing"}{(SaveResume.Error != null ? ": " + SaveResume.Error : "")}");
            Check("resuming: no world frame shows before the state is caught up", revealed && leaks == 0 && UiGameBridge.ResumeFramesHidden >= 4,
                  $"{(revealed ? "revealed" : "never revealed")} after {Time.realtimeSinceStartup - t0:F1} s; {UiGameBridge.ResumeFramesHidden} frames drawn under the screen, {leaks} drawn uncovered before the reveal");
        }
    }
}
