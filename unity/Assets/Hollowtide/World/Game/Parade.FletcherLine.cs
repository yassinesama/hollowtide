using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "fletcherline" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_fletcherline = Scene("fletcherline", "maps/test-flat-arena", "proof", "-", "300", p => p.FletcherLineScene());  // 26 Nov (FTT-319): the press of the fletcher acts once per arrow, the sign shows the tip

        // FTT-319 (26 Nov, his "sticks below, heads above, a press per arrow, the roof sign shows the arrow in work"): a fletcher fed wood and stone
        // from two storehouses north of it, both on its one north entry, makes 9 stone arrows. The press must act once for each (against the rules'
        // produced events), the stick saw and feather wheel turn only while it works, the sign shows the stone tip (and the model has the
        // tip of each of the four minerals), and a stalled fletcher stands still. Four sides, press up and down.
        IEnumerator FletcherLineScene()
        {
            string dir = ShotDir("fletcherline");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            ScenePrepare();
            yield return new WaitForSeconds(0.5f);
            var b0 = new Vector2(Mathf.Round(Cur.HearthX), Mathf.Round(Cur.HearthY) + 14f);
            int fId = -1; Vector2 f = default;
            yield return StandBuilding("combiner", b0, 0, (i, p) => { fId = i; f = p; });
            Check("the fletcher stands", fId >= 0, $"id {fId}");
            if (fId < 0) yield break;
            WatchFrom(WorldKit.ToWorld(f.x, f.y, 0.9f));
            int made = 0;
            System.Action<int, string, Vector3> count = (b, item, p) => { if (b == fId) made++; };
            FeelHooks.BuildingProduced += count;
            int dipsBefore = MakerPass.DipsStarted; MakerPass.DipDeepest = 0f;
            // FTT-498 (the fletcher takes input from the north only since FTT-396, so a belt from the west or the east is refused): the wood
            // storehouse stands north of it with a belt straight down into its mouth, the stone storehouse north east of it with a belt west
            // that ends on the wood belt and joins it from the side, so both ride into the one north entry.
            yield return FeedFrom("wood", f + new Vector2(0f, 12f), OutsideEdge(f, 0));
            yield return FeedFrom("stone", f + new Vector2(10f, 6f), new Vector2(f.x, f.y + 6f));
            Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(OutsideEdge(f, 2)), RealSim.SnapTile(OutsideEdge(f, 2, 4f)) } }, "fletcher out belt");   // so a full output never stops it (build 6)
            Send(new SetSpeed { speed = 1 }, "run");
            yield return FletcherCycleSeries(dir, f, fId);
            Debug.Log($"parade {scene}: at the press: sticks {MakerPass.StickPressGap:0.000} m and heads {MakerPass.HeadPressGap:0.000} m from the press place, at progress {MakerPass.PressBottomAt:0.00}");
            yield return WaitFor(() => MakerPass.ArmDepthNow > 0.27f, 90f);
            Time.timeScale = 0f;
            var home = WorldKit.ToWorld(f.x, f.y, 0.9f);
            yield return PhotoAround(dir, "2-press-down", home, 7f);
            WatchFrom(home);   // the photo gives the camera back to the hero: put it on the machine again, or the later events are out of view
            Time.timeScale = 1f;
            // FTT-321: the step check, red on a planted jump (a piece moved half a metre once), then watched clean for the rest of the run.
            MakerPass.StepWatch(f, 3.5f);
            yield return new WaitForSeconds(0.5f);
            MakerPass.PlantJump = 0.5f;
            yield return WaitFor(() => MakerPass.StepJumps > 0, 8f);
            Check("the step check goes red on a planted jump", MakerPass.StepJumps > 0, $"jumps {MakerPass.StepJumps}, largest step {MakerPass.StepMax:0.00} m");
            MakerPass.StepWatch(f, 3.5f);
            yield return WaitFor(() => made >= 9, 240f);
            Debug.Log($"parade {scene}: after the run: {made} arrows, rules stall {StallOf(fId)}");
            Check("no piece jumped through the fletcher (a step under a quarter tile)", MakerPass.StepJumps == 0, $"{MakerPass.StepJumps} jumps, largest step {MakerPass.StepMax:0.000} m; {MakerPass.StepWhere}");
            MakerPass.StepStop();
            float turned = MakerPass.WheelAngleNow;
            yield return new WaitForSeconds(2f);
            FeelHooks.BuildingProduced -= count;
            int dips = MakerPass.DipsStarted - dipsBefore;
            // the rules' made event comes once for a craft (which gives the batch of arrows), and the press acts once for each
            Check("the press acted once for each craft the rules made", made >= 9 && dips >= made && dips <= made + 1, $"{made} crafts made by the rules (each {Mathf.Max(1, MakerPass.BatchShown)} arrows), {dips} presses");
            Check("sticks and heads reach the press spot together, at the press", MakerPass.StickPressGap >= 0f && MakerPass.StickPressGap < 0.03f && MakerPass.HeadPressGap < 0.03f, $"sticks {MakerPass.StickPressGap:0.000} m and heads {MakerPass.HeadPressGap:0.000} m from the press place at progress {MakerPass.PressBottomAt:0.00}");
            Check("the sign shows the stone tip", MakerPass.TipNow == "stone", $"tip shown '{MakerPass.TipNow}'");
            foreach (var mineral in new[] { "stone", "iron", "fire", "stun" })
                Check($"the model has the {mineral} tip and the item name picks it", MakerPass.TipKeys.Split(',').Contains(mineral) && MakerPass.TipKey(mineral + "_arrow", "_arrow") == mineral, $"tips {MakerPass.TipKeys}");
            Check("the wheels turned while it worked", turned > 10f, $"wheel angle {turned:0.0}");
            // A stalled one: the rules' own pause (a stall like any other: the wheels and the press stand still).
            Send(new SetPaused { id = fId, paused = true }, "pause the fletcher");
            yield return new WaitForSeconds(1.5f);
            float a0 = MakerPass.WheelAngleNow;
            yield return new WaitForSeconds(2f);
            Check("a stalled fletcher stands still", Mathf.Approximately(a0, MakerPass.WheelAngleNow), $"wheel angle {a0:0.0} then {MakerPass.WheelAngleNow:0.0}, rules stall {StallOf(fId)}");
            yield return PhotoAround(dir, "1-press-up", home, 7f);
        }

        // The rules' stall reason of a building, by id (what the snapshot says: 0 none).
        string StallOf(int id)
        {
            for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == id) return ((Hollowtide.Core.StallReason)Cur.BuildingStall[i]).ToString() + $" progress {Cur.BuildingProgress[i]:0.00}";
            return "building not found";
        }

        // FTT-328: one cycle in four close-ups of the fletcher's bed from the east, taken at the rules' own progress toward the next craft.
        IEnumerator FletcherCycleSeries(string dir, Vector2 f, int fId)
        {
            // one cycle in four pictures from the east, taken at the rules' own progress toward the next arrow: the wood cut into sticks,
            // the sticks and heads riding as rows, the press down on both, the feather wheel turning. The clock stops on each.
            var seriesAt = WorldKit.ToWorld(f.x, f.y, 0.9f);
            foreach (var (label, lo, hi) in new[] { ("1-cut", 0.12f, 0.2f), ("2-rows-ride", 0.34f, 0.42f), ("3-press-down", 0.6f, 0.65f), ("4-feather", 0.8f, 0.88f) })
            {
                yield return WaitFor(() => { float pr = ProgressOf(fId); return pr >= lo && pr <= hi; }, 60f);
                Time.timeScale = 0f;
                yield return PhotoOne(dir, "cycle-" + label + "-east", WorldKit.ToWorld(f.x, f.y, 0.65f), 3.2f, 270f);   // a close-up of the bed
                WatchFrom(seriesAt);
                Time.timeScale = 1f;
            }
        }
    }
}
