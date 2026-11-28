using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "magestep" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_magestep = Scene("magestep", "maps/guided-wood", "proof", "front", "200", p => p.MageStepScene());

        // magestep -replay <ui bench's guided-run-guided-wood-seed7.jsonl> (16 Nov, content 6fe6a5e, design): the guided wood game played
        // on screen from ui's bench commands to its fire mage step (about tick 1400, the bench moves the mage at 1450), paused at 1420
        // and pictured with the HUD: ui's arrow over the pyromancer and the place by the gate.
        IEnumerator MageStepScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/magestep" : "../../../../Logs/magestep");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5, 30f);
            Check("a guided game", Cur.TutActive && Cur.TutGameId == "guided-wood", $"tutorial {Cur.TutActive}, game {Cur.TutGameId}");
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            yield return WaitFor(() => Cur.Tick >= 1420, 120f);
            ui.Send(new SetSpeed { speed = 0 }, _ => { }); runner.SetSpeed(0);
            yield return new WaitForSeconds(1.2f);   // the twice a second copy of the tutorial's place
            var t = ui.State.tutorial;
            Debug.Log($"parade {scene}: tick {Cur.Tick}, step {Cur.TutStep} of {Cur.TutSteps}: {Cur.TutText}; helper {t.helperKind} {t.helperText}; place {(t.hasPlace ? $"({t.place.x:0.0}, {t.place.y:0.0})" : "none")}, spot {(Cur.TutHasSpot ? $"({Cur.TutSpotX:0.0}, {Cur.TutSpotY:0.0})" : "none")}");
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null && Cur.TutHasSpot) { CameraRig.NoInput = true; rig.Locked = false; rig.Jump(WorldKit.ToWorld(Cur.TutSpotX, Cur.TutSpotY), 26f); }
            for (int f = 0; f < 40; f++) yield return null;
            Photo(System.IO.Path.Combine(dir, "1-mage-step-arrow.png"));
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(0.5f);
            Check("the mage step shows its place", t.hasPlace, $"step {Cur.TutStep}: {Cur.TutText}");
        }
    }
}
