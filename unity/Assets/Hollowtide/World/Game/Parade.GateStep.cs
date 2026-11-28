using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "gatestep" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_gatestep = Scene("gatestep", "maps/test-flat-arena", "-", "-", "-", p => p.GateStepScene());

        // 19 Nov night (design: the guided gate step stuck, ui took the gate off the bar): guided-wood jumped to its "gate" step (sim
        // d0cffcd9 DebugTutorialStep), a palisade laid, Make gate pressed on one of its pieces through the card's command, and the step
        // must complete (the tutorial moves past it), or this fails.
        IEnumerator GateStepScene()
        {
            bool started = false;
            // 02:21 run: "guided:" now opens guided-hero (16 steps, no gate step); the wooden walls game by its id.
            ui.StartGame("guided:guided-wood", () => started = true);
            yield return WaitFor(() => started, 10f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.TutActive, 10f);
            if (Cur == null || !Cur.TutActive) { Check("the guided gate step completes", false, "SETUP FAILED: no guided game started"); yield break; }
            Debug.Log($"parade {scene}: guided game {Cur.TutGameId}, {Cur.TutSteps} steps");
            string jumped = null;
            runner.Send(new Hollowtide.Game.DebugTutorialStep("gate"), (ok, reason) => jumped = ok ? "ok" : reason);
            yield return WaitFor(() => jumped != null, 5f);
            yield return new WaitForSeconds(0.5f);
            int gateStep = Cur.TutStep;
            Debug.Log($"parade {scene}: jump to the gate step: {jumped ?? "no answer"}, now step {Cur.TutStep} of {Cur.TutSteps}");
            foreach (var item in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = item, count = 400 }, "give");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(hx + 6f, hy - 4f), to = new Vector2(hx + 6f, hy + 4f) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return WaitFor(() => wallWhy != null, 5f);
            yield return new WaitForSeconds(3f);
            int piece = 0;
            foreach (var w in ui.State.walls) if (w.kind == "palisade" && Mathf.Abs(w.from.x - (hx + 6f)) < 0.1f && Mathf.Abs((w.from.y + w.to.y) * 0.5f - hy) < 0.6f) piece = w.id;
            string gateWhy = piece == 0 ? "no palisade piece found" : null;
            if (piece != 0) ui.Send(new MakeGate { wallId = piece }, r => gateWhy = r.ok ? "ok" : r.reason);
            yield return WaitFor(() => gateWhy != null, 5f);
            yield return WaitFor(() => Cur.TutStep > gateStep || !Cur.TutActive, 8f);
            Check("the guided gate step completes", jumped == "ok" && wallWhy == "ok" && gateWhy == "ok" && (Cur.TutStep > gateStep || !Cur.TutActive),
                  (jumped != "ok" ? "SETUP FAILED: the jump to the gate step was refused (" + jumped + "); " : "")
                  + $"wall {wallWhy ?? "no answer"}, Make gate {gateWhy ?? "no answer"}; step {gateStep} became {Cur.TutStep} of {Cur.TutSteps}");
        }
    }
}
