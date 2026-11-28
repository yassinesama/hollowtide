using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "belttierlook" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_belttierlook = Scene("belttierlook", "maps/test-flat-arena", "-", "-", "-", p => p.BeltTierLookScene());  // 26 Nov (FTT-222): a belt run per step (wood, plank, stone, iron), four sides each

        // ---------- the belt ladder's looks (26 Nov, card FTT-222) ----------
        // Four straight belt runs with a corner each, side by side on open ground: wood (not upgraded), then plank, stone and iron, each run
        // taken up with the real button's order (UpgradeBeltRun) and awaited. Checks: the step's game files are in the art table (the art
        // table was refilled after the import) and every tile of each run reports its step in the snapshot. Pictured from four sides.
        IEnumerator BeltTierLookScene()
        {
            // parade limit: 150
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string[] steps = LookTable.List("beltSteps");
            foreach (var step in steps)
                if (step.Length > 0) Check("the " + step + " belt files are in the art table", Oak.Has("belt_straight_" + step) && ArtTable.Texture("belt_band_" + step) != null, "import the files in Art/Feel/belts and refill the art table");
            var runStart = new Vector2[steps.Length];
            for (int r = 0; r < steps.Length; r++)
            {
                float y = hy - 10f - r * 4f;
                runStart[r] = RealSim.SnapTile(new Vector2(hx + 4f, y));
                string why = null;
                ui.Send(new PlaceBelt { points = new List<Vector2> { runStart[r], RealSim.SnapTile(new Vector2(hx + 12f, y)), RealSim.SnapTile(new Vector2(hx + 12f, y + 2f)) } }, a => why = a.ok ? "ok" : a.reason);
                yield return WaitFor(() => why != null, 5f);
                Check("belt run " + r + " is laid", why == "ok", why ?? "no answer");
                if (why != "ok") yield break;
            }
            yield return new WaitForSeconds(4f);
            int TileAt(Vector2 p) { int best = -1; float d = 1.5f; for (int i = 0; i < Cur.BeltCount; i++) { float dd = (new Vector2(Cur.BeltPosX[i], Cur.BeltPosY[i]) - p).magnitude; if (dd < d) { d = dd; best = i; } } return best; }
            var rig = WorldGame.Current.Rig; rig.Locked = false;
            string dir = ShotDir("belttierlook");
            for (int r = 0; r < steps.Length; r++)
            {
                for (int up = 0; up < r; up++)
                {
                    int t = TileAt(runStart[r]);
                    if (t < 0) { Check("a belt tile is found for run " + r, false, "no tile near its start"); yield break; }
                    int tier0 = Cur.BeltTier[t];
                    Send(new UpgradeBeltRun { id = Cur.BeltId[t] }, "run " + r + " step " + (up + 1));
                    yield return WaitFor(() => { int n = TileAt(runStart[r]); return n >= 0 && Cur.BeltTier[n] != tier0; }, 20f);
                    int now = TileAt(runStart[r]);
                    Check("run " + r + " goes up a step to " + steps[up + 1], now >= 0 && Cur.BeltTier[now] == tier0 + 1, $"tier {tier0} to {(now >= 0 ? Cur.BeltTier[now] : -1)}");
                }
            }
            yield return new WaitForSeconds(1f);
            for (int r = 0; r < steps.Length; r++)
            {
                int n = TileAt(runStart[r]);
                Check("run " + r + " shows its step in the snapshot", n >= 0 && Cur.BeltTier[n] == r, $"tier {(n >= 0 ? Cur.BeltTier[n] : -1)}, wanted {r}");
                var at = WorldKit.ToWorld(hx + 8f, runStart[r].y) + Vector3.up * 0.3f;
                yield return PhotoAround(dir, (r + 1) + "-" + (steps[r].Length == 0 ? "wood" : steps[r]), at, 9f);
            }
        }
    }
}
