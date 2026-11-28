using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "guided" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_guided = Scene("guided", "maps/test-flat-arena", "-", "-", "-", p => p.Guided());

        IEnumerator Guided()
        {
            bool started = false;
            // The wood chapter by its id (20 Nov): "guided:" with no id starts the file's first game, which is the hero chapter since
            // the tutorial has three chapters, and this scene is about the wood chapter (a camp held by trees). It must land on
            // guided-wood at its first step (Step is an index, 0 is the first).
            ui.StartGame("guided:guided-wood", () => started = true);
            yield return WaitFor(() => started, 10f);
            yield return WaitFor(() => WorldGame.Current != null && Cur != null && Cur.TutActive, 10f);
            Check("guided start", Cur != null && Cur.TutActive && Cur.TutGameId == "guided-wood" && Cur.TutStep == 0, $"\"guided:guided-wood\" gave guided game {Cur?.TutGameId}, step {Cur?.TutStep} of {Cur?.TutSteps} (wants guided-wood, step 0)");
            // The steps are free (12 Nov): holding a lumber camp beside trees, the trees in its reach blink, and a camp at any
            // trees is not refused for the guided game's sake (guided_spot is gone).
            UiNode wood = null;
            foreach (var n in ui.State.nodes) if (n.kind == "woods" && n.remaining > 0 && (wood == null || (n.pos - ui.State.hearthfire.pos).sqrMagnitude < (wood.pos - ui.State.hearthfire.pos).sqrMagnitude)) wood = n;
            if (wood == null) { Check("guided blink", false, "no trees on the map"); yield break; }
            var at = wood.pos + new Vector2(3f, 0f);
            Send(new DebugRevealAll { on = true }, "reveal");
            WorldGame.LookAt = wood.pos; WorldGame.LookDistance = 16f;
            yield return new WaitForSeconds(0.5f);
            // Held the way the placing tool holds it (ui calls WorkReach.Hold through the bridge each frame, and never Drop).
            // 20 Nov: held until the world has DRAWN a frame with the camp in hand (measured: the last drawn frame was 17 frames old).
            // A paused, untouched game draws nothing since 19 Nov (FrameCap: the picture is held to save power, a player's mouse wakes
            // it), so four frames of holding could all be frames the world did not draw.
            int heldFrom = Time.frameCount;
            for (float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 3f; )
            {
                WorkReach.Hold(at, 8f, true); FrameCap.Stir(); yield return null;
                if (WorldGame.BlinkFrame > heldFrom + 1 && WorldGame.BlinkSeen) break;
            }
            int lit = WorldGame.TreesBlinking;
            string seen = $"the world's last drawn frame ({Time.frameCount - WorldGame.BlinkFrame} frames ago): blink {WorldGame.BlinkSeen}, {WorldGame.TreesWalked} trees drawn in view, {WorldGame.ReachedTrees} reached ({WorkReach.Now}, {WorkReach.Trees}), {WorldGame.ReachedDead} dead, {WorldGame.ReachedSpent} spent";
            // 20 Nov: when none blinks, say why, from what the world's own test asks of a tree: in the camp's reach, known under
            // the fog, inside the camera's ground, and drawn by the world (a tree the cut tree layer draws is skipped by it).
            int inReach = 0, known = 0, inView = 0, byFeel = 0;
            var ground = WorldKit.GroundRect(Camera.main, 8f);
            foreach (var n in ui.State.nodes)
            {
                if (n.kind != "woods" || n.remaining <= 0 || (n.pos - at).magnitude - n.radius > 8f) continue;
                inReach++;
                if (FogRenderer.Off || FogRenderer.Known(Cur, n.pos.x, n.pos.y)) known++;
                if (ground.Contains(n.pos)) inView++;
                if (FeelHooks.NodesDrawnByFeel.Contains(n.id)) byFeel++;
            }
            WorkReach.Drop(); yield return null; yield return null;
            Check("guided blink", lit > 0 && WorldGame.TreesBlinking == 0, $"{lit} trees blinking while a camp is held 3 m from trees, {WorldGame.TreesBlinking} after it is put down; of {inReach} trees in its reach: {known} known under the fog, {inView} inside the camera's ground, {byFeel} drawn by the cut tree layer; {seen}");
            foreach (var item in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = item, count = 200 }, "give");
            string reason = null; bool answered = false;
            ui.Send(new PlaceBuilding { kind = "lumber_camp", pos = at }, r => { answered = true; reason = r.ok ? "accepted" : r.reason; });
            yield return WaitFor(() => answered, 3f);
            Check("guided free", reason != "guided_spot", $"a lumber camp at trees of his choosing: {reason ?? "no answer"} (anything but guided_spot)");
            if (Cur.TutLookAt != 0) Check("guided arrow", GuideMarks.ArrowOn == Cur.TutLookAt, $"arrow on {GuideMarks.ArrowOn}, the step looks at {Cur.TutLookAt}");
        }
    }
}
