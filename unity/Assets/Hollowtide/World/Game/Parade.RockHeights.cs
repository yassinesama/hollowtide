using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "rockheights" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_rockheights = Scene("rockheights", "maps/abbey", "-", "-", "-", p => p.RockHeightsScene());  // 26 Nov (FTT-089): needs rock peaks; on the flat arena it found 0 and went red

        // 19 Nov night (sim, design: his palisade at (16..24, -32) on the abbey closes the pass in the sim, both ends rock cells, yet his
        // picture shows open grass there): the sim's rock and woods cells (Grid: Mountain, Forest) drawn as red dots over the ground at
        // that spot, and the whole map compared: a sim rock cell with no drawn rock over it, and drawn rock (WorldGame.RockTopAt, the
        // rocks' own boxes) over a cell the sim walks. Every mismatch listed by area; pictured from above and at the game angle.
        // Card towers-rock (rules 122): each peak drawn is as tall as the rules say; the tallest peak shot from four sides.
        IEnumerator RockHeightsScene()
        {
            string dir = ShotDir("rockheights");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            if (!(runner.Sim is RealSim rs) || rs.Sim == null) { Check("rock heights", false, "SETUP FAILED: no real sim"); yield break; }
            yield return new WaitForSeconds(1f);
            var peaks = rs.Sim.World.RockPeaks; var drawn = WorldGame.Current.DrawnPeakHeights();
            int bad = 0; float worst = 0f, tallest = 0f; int ti = 0;
            for (int i = 0; i < peaks.Count; i++)
            {
                var at = WorldKit.ToWorld(peaks[i].X, peaks[i].Y); float best = float.MaxValue;
                foreach (var d in drawn) if (Mathf.Abs(d.x - at.x) < 0.01f && Mathf.Abs(d.z - at.z) < 0.01f) best = Mathf.Min(best, Mathf.Abs(d.drawn - peaks[i].Tall));
                if (best > 0.05f) bad++; worst = Mathf.Max(worst, best == float.MaxValue ? 99f : best);
                if (peaks[i].Tall > tallest) { tallest = peaks[i].Tall; ti = i; }
            }
            Check("rock heights", peaks.Count > 0 && bad == 0, $"{peaks.Count} peaks in the rules, {drawn.Count} drawn, {bad} differ by over 5 cm, worst gap {worst:0.000} m, tallest {tallest:0.0} m");
            var top = WorldKit.ToWorld(peaks[ti].X, peaks[ti].Y);
            Debug.Log($"parade {scene}: rules say {tallest:0.00} m for the peak at ({peaks[ti].X:0}, {peaks[ti].Y:0}); drawn top at {Mathf.Max(0f, WorldGame.RockTopAt(top.x, top.z) - top.y):0.00} m over its ground");
            yield return PhotoAround(dir, "tallest-peak", top + Vector3.up * (tallest * 0.5f), tallest * 2.5f);
        }
    }
}
