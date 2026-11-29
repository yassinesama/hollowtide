using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "sawmillcut" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_sawmillcut = Scene("sawmillcut", "maps/test-flat-arena", "proof", "-", "240", p => p.SawmillCutScene());  // 26 Nov (FTT-301): the arm of the sawmill dips once per plank the rules make

        // FTT-301 (26 Nov, his "the machine moves at the rhythm at which it produces, one hit for each thing produced"): a sawmill fed by a
        // belt from a wood storehouse makes 10 planks (then its full output stops it). The arm must come down once for each, counted against
        // the rules' own produced events; the wheels turn only while it works and stand still once it stalls. Four sides, arm up and down.
        IEnumerator SawmillCutScene()
        {
            string dir = ShotDir("sawmillcut");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            ScenePrepare();
            yield return new WaitForSeconds(0.5f);
            var b0 = new Vector2(Mathf.Round(Cur.HearthX) - 6f, Mathf.Round(Cur.HearthY) + 14f);
            int sawId = -1; Vector2 saw = default;
            yield return StandBuilding("sawmill", b0 + new Vector2(8f, 0f), 270, (i, p) => { sawId = i; saw = p; });   // turned so it takes in from the west
            Check("the sawmill stands", sawId >= 0, $"id {sawId}");
            if (sawId < 0) yield break;
            WatchFrom(WorldKit.ToWorld(saw.x, saw.y, 0.8f));   // the makers move only while in the camera's view: keep it on the sawmill for the whole run
            int made = 0;
            System.Action<int, string, Vector3> count = (b, item, p) => { if (b == sawId) made++; };
            FeelHooks.BuildingProduced += count;
            int dipsBefore = MakerPass.DipsStarted; MakerPass.DipDeepest = 0f;
            yield return FeedFrom("wood", b0, OutsideEdge(saw, 3));
            Send(new SetSpeed { speed = 1 }, "run");
            // The arm is photographed at the bottom of one dip: the clock stops on that very frame (the pause by speed comes late).
            yield return WaitFor(() => MakerPass.ArmDepthNow > 0.3f * Mathf.Max(0.1f, MakerPass.LaneSlideRow > 0f ? MakerPass.LaneSlideRow : 1f), 90f);
            Time.timeScale = 0f;
            var home = WorldKit.ToWorld(saw.x, saw.y, 0.8f);
            yield return PhotoAround(dir, "2-arm-down", home, 7f);
            WatchFrom(home);   // the photo gives the camera back to the hero: put it on the machine again, or the later events are out of view
            Time.timeScale = 1f;
            // FTT-321: the step check, red on a planted jump (a piece moved half a metre once), then watched clean for the rest of the run.
            MakerPass.StepWatch(saw, 3.5f);
            yield return new WaitForSeconds(0.5f);
            MakerPass.PlantJump = 0.5f;
            yield return WaitFor(() => MakerPass.StepJumps > 0, 8f);
            Check("the step check goes red on a planted jump", MakerPass.StepJumps > 0, $"jumps {MakerPass.StepJumps}, largest step {MakerPass.StepMax:0.00} m");
            MakerPass.StepWatch(saw, 3.5f);
            // FTT-467 (29 Nov, flaky): the wheel's angle wraps at 360, so "angle > 10" passed or failed by luck (a red read 6.8 after many
            // turns). The turn is now added up frame by frame while it works.
            float turned = 0f, lastAngle = MakerPass.WheelAngleNow;
            yield return WaitFor(() => { turned += Mathf.Abs(Mathf.DeltaAngle(lastAngle, MakerPass.WheelAngleNow)); lastAngle = MakerPass.WheelAngleNow; return made >= 10; }, 120f);
            Check("no piece jumped through the sawmill (a step under a quarter tile)", MakerPass.StepJumps == 0, $"{MakerPass.StepJumps} jumps, largest step {MakerPass.StepMax:0.000} m; {MakerPass.StepWhere}");
            MakerPass.StepStop();
            // FTT-467: the stall came from the 60 wood running out, so at 10 planks the sawmill was sometimes still at work (a red: the wheels
            // turned 30 degrees "stalled"). The input now stops on purpose: the wood storehouse is taken down at 10 planks, then the scene
            // waits until no plank has come for 4 s (what was already on the belt and in the hopper is used up) before the stall checks.
            int storeId = -1; var names = runner.Sim.BuildingNames;
            for (int i = 0; i < Cur.BuildingCount; i++)
                if (names[Cur.BuildingKind[i]] == "storehouse" && !Cur.BuildingWrecked[i] && Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), b0) < 3f) storeId = Cur.BuildingId[i];
            string cut = null;
            if (storeId >= 0) ui.Send(new Remove { id = storeId }, r => cut = r.ok ? "ok" : r.reason);
            yield return WaitFor(() => cut != null, 5f);
            Debug.Log($"parade {scene}: wood storehouse {storeId} taken down at {made} planks: {cut ?? "no answer"}");
            int seen = made; float quietSince = Time.time;
            yield return WaitFor(() => { if (made != seen) { seen = made; quietSince = Time.time; } return Time.time - quietSince > 4f; }, 60f);
            Check("the input stopped and the sawmill ran dry", cut == "ok" && Time.time - quietSince > 4f, $"cut {cut}, {made} planks, the last {Time.time - quietSince:0.0} s ago");
            FeelHooks.BuildingProduced -= count;
            int dips = MakerPass.DipsStarted - dipsBefore;
            Check("the arm came down once for each thing made", made >= 10 && dips == made, $"{made} planks made by the rules, {dips} dips, the arm went down {MakerPass.DipDeepest:0.00} m");
            float row = MakerPass.LaneSlideRow > 0f ? MakerPass.LaneSlideRow : 0.33f;
            Check("the arm goes down about as far as its row says", MakerPass.DipDeepest > 0.85f * row, $"deepest {MakerPass.DipDeepest:0.00} m of {row:0.00}");
            Check("the wheels turned while it worked", turned > 10f, $"turned {turned:0} degrees while it made {made} planks");
            float a0 = MakerPass.WheelAngleNow;
            yield return new WaitForSeconds(2f);
            Check("a stalled sawmill stands still", Mathf.Approximately(a0, MakerPass.WheelAngleNow), $"wheel angle {a0:0.0} then {MakerPass.WheelAngleNow:0.0}");
            yield return PhotoAround(dir, "1-arm-up", home, 7f);
        }
    }
}
