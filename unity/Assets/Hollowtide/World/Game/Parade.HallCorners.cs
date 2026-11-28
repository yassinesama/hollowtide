using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "hallcorners" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_hallcorners = Scene("hallcorners", "maps/test-cliff-ramp", "-", "-", "-", p => p.HallCornersScene());

        // 23 Nov (design: the white ball hangs on the fire's hall's corner post at level 3): the hall's four corners at levels 1, 2 and 3,
        // by night (four pictures each, from outside the corner) and once by day, with every round thing near the hall named.
        IEnumerator HallCornersScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            string dir = ShotDir("hallcorners");
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            var hall = WorldKit.ToWorld(Cur.HearthX, Cur.HearthY);
            foreach (int level in new[] { 1, 2, 3 })
            {
                Send(new DebugSetCoreLevel { level = level }, "level " + level);
                Send(new DebugSetPhase { phase = "Day" }, "day");
                yield return new WaitForSeconds(3f);
                yield return PhotoAround(dir, $"level{level}-day", hall + Vector3.up * 2f, 14f);
                Send(new DebugSetPhase { phase = "Night" }, "night");
                yield return new WaitForSeconds(3f);
                LogRound(hall);
                foreach (var (corner, cx, cy) in new[] { ("ne", 1f, 1f), ("se", 1f, -1f), ("sw", -1f, -1f), ("nw", -1f, 1f) })
                    yield return PhotoAround(dir, $"level{level}-night-{corner}", hall + new Vector3(cx * 3f, 2.5f, cy * 3f), 7f);
            }
            Check("the hall pictured at levels 1 to 3", true, dir);
        }
    }
}
