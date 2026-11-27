using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-410 (his words 27 Nov: "I still want the materials to pass seamlessly, no teleport, disappearing. Please have a proper test to spot them."): one scene that watches
    // every belt item and machine piece of a busy base, frame by frame, over three stretches of the strong bot's abbey film played fast, and fails on any jump (a drawn
    // thing with nothing within a quarter metre of it a frame before: the step check of FTT-321 turned on for the whole map), on any belt item the rules hold that the belt
    // drawer left out (a hide spot), and prints where each failure is (the nearest building kind and belt tile) with a picture there. It runs in every proof build.
    public sealed partial class Parade
    {
        string BeltPlace(Vector3 at)
        {
            var c = Cur; int b = -1, t = -1; float bd = 4f * 4f, td = 1.5f * 1.5f;
            var names = runner.Sim.BuildingNames;
            for (int i = 0; i < c.BuildingCount; i++) { float d = (new Vector2(c.BuildingX[i], c.BuildingY[i]) - new Vector2(at.x, at.z)).sqrMagnitude; if (d < bd) { bd = d; b = i; } }
            for (int i = 0; i < c.BeltCount; i++) { float d = (new Vector2(c.BeltPosX[i], c.BeltPosY[i]) - new Vector2(at.x, at.z)).sqrMagnitude; if (d < td) { td = d; t = i; } }
            string building = b >= 0 ? $"beside a {names[c.BuildingKind[b]]} at ({c.BuildingX[b]:0.0}, {c.BuildingY[b]:0.0})" : "no building within 4 m";
            string belt = t >= 0 ? $"belt tile {c.BeltId[t]} at ({c.BeltPosX[t]:0.0}, {c.BeltPosY[t]:0.0}), step {c.BeltTier[t]}" : "no belt tile within 1.5 m";
            return building + ", " + belt;
        }

        IEnumerator BeltWatchScene()
        {
            // parade limit: 400
            string dir = ShotDir("beltwatch");
            var films = ReplayStore.Films();
            var pick = films.Find(f => f.id == "strong-best-abbey-1" && ReplayStore.FilmNotPlayable(f) == null) ?? films.Find(f => ReplayStore.FilmNotPlayable(f) == null);
            Check("film found", pick != null, $"{films.Count} films, {(pick != null ? "playing " + pick.id : "none playable")}");
            if (pick == null) yield break;
            bool started = false;
            ui.StartReplay("film:" + pick.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 20f);
            var rp = ui.Replay;
            if (!(runner.Sim is FilmSource) || rp == null || rp.ticks <= 0) { Check("film start", false, "no film running"); yield break; }
            var rig = WorldGame.Current.Rig;
            int totalJumps = 0, shots = 0, hiddenFrames = 0, windows = 0; float worstHidden = 0;
            foreach (int pct in new[] { 55, 75, 92 })
            {
                ui.ReplayControl(new UiReplayCommand { play = false, seekTick = rp.ticks * pct / 100 });
                yield return null;
                yield return WaitFor(() => !ui.Replay.seeking, 10f);
                yield return WaitFor(() => !UiGameBridge.WorldLoading, 30f);
                yield return new WaitForSecondsRealtime(1f);
                Check($"belts busy at {pct} percent", Cur.BeltItemCount >= 20, $"{Cur.BeltItemCount} belt items, {Cur.BuildingCount} buildings at tick {Cur.Tick}");
                // The camera over the thickest stretch of items: what is drawn must be in view, so the view test never hides a failure.
                var focus = rig.Focus; int most = -1;
                for (int i = 0; i < Cur.BeltItemCount; i += 3)
                {
                    int near = 0;
                    for (int j = 0; j < Cur.BeltItemCount; j++) if ((Cur.ItemX[j] - Cur.ItemX[i]) * (Cur.ItemX[j] - Cur.ItemX[i]) + (Cur.ItemY[j] - Cur.ItemY[i]) * (Cur.ItemY[j] - Cur.ItemY[i]) < 100f) near++;
                    if (near > most) { most = near; focus = WorldKit.ToWorld(Cur.ItemX[i], Cur.ItemY[i]); }
                }
                rig.Locked = false; rig.Jump(focus, 28f);
                ui.ReplayControl(new UiReplayCommand { play = true, speed = 4 });
                yield return new WaitForSecondsRealtime(1f);
                MakerPass.StepWatch(new Vector2(focus.x, focus.z), 60f);   // every thing drawn within 60 m of the busiest stretch
                BeltRenderer.HiddenMost = 0;
                int jumpsSeen = 0; windows++;
                for (float t = 0f; t < 45f; t += Time.unscaledDeltaTime)
                {
                    FrameCap.Stir();
                    yield return null;
                    if (MakerPass.StepJumps > jumpsSeen)
                    {
                        jumpsSeen = MakerPass.StepJumps; totalJumps++;
                        string place = BeltPlace(MakerPass.StepAt);
                        Debug.Log($"parade {scene}: JUMP {jumpsSeen} at ({MakerPass.StepAt.x:0.0}, {MakerPass.StepAt.z:0.0}): {place}: {MakerPass.StepWhere}");
                        if (shots < 8)
                        {
                            shots++;
                            ui.ReplayControl(new UiReplayCommand { play = false });
                            yield return PhotoOne(dir, $"jump-{shots}", MakerPass.StepAt, 7f, 0f);
                            rig.Jump(focus, 28f);
                            ui.ReplayControl(new UiReplayCommand { play = true, speed = 4 });
                        }
                    }
                    if (BeltRenderer.ItemsHidden > 0) { hiddenFrames++; worstHidden = Mathf.Max(worstHidden, BeltRenderer.ItemsHidden); }
                }
                MakerPass.StepStop();
                Check($"no drawn thing jumps at {pct} percent", jumpsSeen == 0, $"{jumpsSeen} jumps, largest step {MakerPass.StepMax:0.00} m; last: {MakerPass.StepWhere}");
            }
            ui.ReplayControl(new UiReplayCommand { play = false });
            Check("no belt item the rules hold is left out of the drawing (no hide spot ever holds one back)", hiddenFrames == 0, $"{hiddenFrames} frames with a hidden item, up to {worstHidden:0} at once");
            Check("the whole watch found no jump, teleport or disappearance", totalJumps == 0, $"{totalJumps} jumps over {windows} stretches, {shots} pictures in {dir}");
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }
    }
}
