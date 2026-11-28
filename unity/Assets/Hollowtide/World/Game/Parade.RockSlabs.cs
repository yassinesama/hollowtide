using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "rockslabs" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_rockslabs = Scene("rockslabs", "maps/abbey", "proof", "front", "120", p => p.RockSlabsScene());  // 26 Nov (FTT-291): low rocks on the rock cells no peak covers

        // FTT-291 (26 Nov, his "never use that grey tile"): every rock cell no peak covers is drawn as a low rock of its own. The abbey keeps
        // 52 such cells (the strip beside the east ramp, two caps by the west walls). The scene says how many were filled, and shoots the
        // first one and the one farthest from it from four sides, low and close, to see rocks and no flat grey slab.
        IEnumerator RockSlabsScene()
        {
            string dir = ShotDir("rockslabs");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            yield return new WaitForSeconds(1f);
            var at = WorldGame.BareRockAt;
            Check("every bare rock cell got a low rock", WorldGame.BareRockFilled > 0 && at.Count == WorldGame.BareRockFilled, $"{WorldGame.BareRockFilled} cells filled on this map");
            if (at.Count == 0) yield break;
            var far = at[0]; foreach (var q in at) if ((q - at[0]).sqrMagnitude > (far - at[0]).sqrMagnitude) far = q;
            var spots = new[] { ("1-first", at[0]), ("2-farthest", far) };
            foreach (var (name, pt) in spots)
            {
                var w = WorldKit.ToWorld(pt.x, pt.y, 0.4f);
                Debug.Log($"parade {scene}: {name} bare rock cell at ({pt.x:0.0}, {pt.y:0.0}), rock top there {WorldGame.RockTopAt(w.x, w.z) - w.y:0.00} m over the ground");
                yield return PhotoAround(dir, name, w, 9f);
            }
        }
    }
}
