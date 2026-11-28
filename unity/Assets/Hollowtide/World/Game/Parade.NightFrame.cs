using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "nightframe" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_nightframe = Scene("nightframe", "maps/test-flat-arena", "-", "-", "300", p => p.NightFrame());

        // ---------- what a frame costs on a big night base at 3 times speed (13 Nov, design) ----------
        // 20 Nov (shift-audit: red on every side build, "1 recorded games, none playable"): it took the last night of a recorded game, but
        // every side build is the quick build, where no recording is playable. The scene now builds its own big base by orders (a ring of
        // towers fed full and a stone wall ring round the fire), starts a night with a big crowd at 3 times speed and times the frames.
        IEnumerator NightFrame()
        {
            // parade limit: 120 (the base rises, then 10 s timed)
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron", "arrow" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            int towers = 0;
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2f / 12f;
                var at = RealSim.SnapBuilding(new Vector2(hx + Mathf.Cos(a) * 11f, hy + Mathf.Sin(a) * 11f), 2f);
                string said = null;
                ui.Send(new PlaceBuilding { kind = k % 3 == 0 ? "ballista_mast" : k % 3 == 1 ? "volley_tower" : "arrow_tower", pos = at, byPlayer = true }, r => said = r.ok ? "ok" : r.reason);
                for (float t0 = Time.realtimeSinceStartup; said == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                if (said == "ok") towers++;
            }
            foreach (var (fx, fy, tx, ty) in new[] { (-16f, -16f, 16f, -16f), (16f, -16f, 16f, 16f), (16f, 16f, -16f, 16f), (-16f, 16f, -16f, -16f) })
                Send(new PlaceWall { kind = "stone", from = new Vector2(hx + fx, hy + fy), to = new Vector2(hx + tx, hy + ty) }, "wall ring");
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            yield return new WaitForSeconds(6f);   // the towers rise
            Send(new DebugFillHoppers(), "fill hoppers");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            foreach (var (ex, ey) in new[] { (0f, -30f), (30f, 0f), (0f, 30f), (-30f, 0f) }) Spawn("runner", hx + ex, hy + ey, 40, 1f);
            yield return new WaitForSeconds(3f);   // settle
            int alive = 0; var en = Cur.Enemies; for (int i = 0; i < en.High; i++) if (en.Alive[i]) alive++;
            Check("night base built", towers >= 8 && alive >= 60, $"{towers} of 12 towers placed, {Cur.BuildingCount} buildings, {Cur.WallCount} wall pieces, {alive} enemies alive at the start of the timing");
            var frames = new List<float>(); int t1 = Cur.Tick;
            float tick = 0f, fill = 0f, refresh = 0f; int n = 0;
            for (float t = 0f; t < 10f; t += Time.unscaledDeltaTime)
            {
                frames.Add(Time.unscaledDeltaTime * 1000f);
                tick += runner.AvgTickMs; fill += runner.AvgFillMs; refresh += MainBoot.AvgRefreshMs; n++;
                FrameCap.Stir();
                yield return null;
            }
            frames.Sort();
            float avg = 0f; foreach (var f in frames) avg += f; avg /= Mathf.Max(1, frames.Count);
            int ticks = Cur.Tick - t1;
            Check("night frame", true, $"own base: {towers} towers, {alive} enemies, 3x, {Cur.Units.High} unit slots: frame avg {avg:F1} ms, 95% {frames[(int)(frames.Count * 0.95f)]:F1} ms; per tick: sim {tick / n:F2} ms, snapshot fill {fill / n:F2} ms; UI state {refresh / n:F2} ms a frame; {ticks / 10f:F0} ticks a second (wants 60)");
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
        }
    }
}
