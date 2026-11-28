using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "perfresume" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_perfresume = Scene("perfresume", "maps/valley", "-", "-", "-", p => p.PerfResumeScene());

        // His slow winter game measured (14 Nov, Yassine: "you should have the snapshot of the last game to play ... just so we can measure what's
        // the issue"). The fixture is that game's own save text (docs/playtest/replays/2026-11-14-winter-slow-valley.jsonl, valley seed 2, day 7,
        // winter, end tick 33858): replayed with his waves to its end on whatever sim this build carries (enemy places drift on Mono, the
        // factory and the season do not), the fire kept lit so a drifted night cannot end it, then 5 minutes at speed 1 with the camera where
        // his was, writing the perf file like any game. The same fixture on every later build makes the perf files comparable.
        // perfresume -savefile <his save .txt> (14 Nov evening: his day 5 save of the 19:24 build, to measure the next build on the very game he
        // played, against his live perf file): the save and its .state are copied to a check file of their own (never his slot), Continue's
        // own path loads it (SaveSlot.Load, SaveResume, RealSim.Create), the slot held so nothing is written; then 5 minutes at speed 1 with the
        // camera on the Hearthfire at his distance, a line per minute, the perf file as in any game. -waitkey waits for a key first.
        IEnumerator PerfResumeScene()
        {
            var args = TestRun.Args;
            bool loaded = false;
            yield return LoadHisSave(ok => loaded = ok);
            if (!loaded) yield break;
            var cam = Camera.main; var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig != null) { rig.Locked = false; rig.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 46f); }
            if (System.Array.IndexOf(args, "-waitkey") >= 0)
            {
                runner.SetSpeed(0);
                caption ??= host.gameObject.AddComponent<WatchCaption>();
                caption.Show($"His day {Cur.Day} save is loaded. Press any key to start 5 minutes of measuring.");
                while (!Input.anyKeyDown) yield return null;
                caption.Show("Measuring: 5 minutes at speed 1.");
            }
            ui.Send(new SetSpeed { speed = 1 }, _ => { });
            runner.SetSpeed(1);
            for (int minute = 1; minute <= 5; minute++)
            {
                yield return new WaitForSeconds(60f);
                var c = Cur;
                int alive = 0; for (int i = 0; i < c.Enemies.High; i++) if (c.Enemies.Alive[i]) alive++;
                Debug.Log($"parade {scene}: minute {minute}, tick {c.Tick}, day {c.Day} phase {c.Phase}, enemies alive {alive}, buildings {c.BuildingCount}, belt items {c.BeltItemCount}, frame {PerfLog.Latest.FrameMs:0.0} ms (worst {PerfLog.Latest.FrameWorstMs:0}), sim step {PerfLog.Latest.SimStepMs:0.00} ms, instances {PerfLog.Latest.Instances}, resident {PerfLog.Latest.RssMb:0} MB");
            }
        }
    }
}
