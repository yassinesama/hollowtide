using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "watchbuilds" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_watchbuilds = Scene("watchbuilds", "maps/valley", "small", "-", "-", p => p.WatchBuilds());

        IEnumerator WatchBuilds()
        {
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var cam = Camera.main; var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (hud == null || rig == null) { Check("watch", false, "no UI or camera"); yield break; }
            bool ok = false;

            Say("Example 1: pressed on the lumber camp, one tile out, let go beside his line. Wanted: it turns into the line.");
            yield return host.StartCoroutine(HisGameUpTo(1572, r => ok = r));
            if (ok)
            {
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 1572));
                yield return host.StartCoroutine(SimCheck("example 1: camp to the line beside it", sim =>
                    $"{(TileIs(sim, 14.5f, -52.5f, 2, false) && Gives(sim, 1310727) ? "yes" : "no")}: {TileSays(sim, 14.5f, -52.5f)}, the camp gives {Gives(sim, 1310727)}"));
            }

            // Examples 2, 4 and 5: the same drags the smoke makes, paced.
            yield return host.StartCoroutine(HisDrags(hud, cam, rig));

            Say("Examples 6 and 7: his routers by the tower column, nothing re-placed. Wanted: arrows reach the towers north and south.");
            yield return host.StartCoroutine(HisGameUpTo(11293, r => ok = r, 10400));
            if (ok)
            {
                rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(-12f, 14f), 22f);
                runner.SetSpeed(3);
                yield return new WaitForSeconds(30f);   // 90 game seconds at 3x
                runner.SetSpeed(1);
                yield return host.StartCoroutine(SimCheck("examples 6 and 7: the routers feed both branches", sim =>
                {
                    int north = sim.World.Buildings.TryResolve(1310751, out int n) ? sim.State.Arrows(sim.World.Buildings.Items[n]) : -1;
                    int south = sim.World.Buildings.TryResolve(1310755, out int so) ? sim.State.Arrows(sim.World.Buildings.Items[so]) : -1;
                    return $"{(north > 0 && south > 0 ? "yes" : "no")}: tower north {north} arrows, tower south {south} arrows";
                }));
            }

            Say("Example 8: a one tile belt drawn east between his routers. Wanted: it flows the way he drew it.");
            yield return host.StartCoroutine(HisGameUpTo(12299, r => ok = r, 10400));
            if (ok)
            {
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 12299));
                yield return host.StartCoroutine(SimCheck("example 8: drawn direction wins", sim => $"{(TileIs(sim, -12.5f, 13.5f, 1, false) ? "yes" : "no")}: {TileSays(sim, -12.5f, 13.5f)}"));
            }

            Say("Example 9: out of the unloader one tile, then west into the belt. Wanted: the unloader feeds his line.");
            yield return host.StartCoroutine(HisGameUpTo(12652, r => ok = r, 10400));
            if (ok)
            {
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 12652));
                runner.SetSpeed(3);
                yield return new WaitForSeconds(10f);   // half a game minute
                runner.SetSpeed(1);
                yield return host.StartCoroutine(SimCheck("example 9: unloader one tile out feeds his line", sim => $"{(Gives(sim, 1310756) ? "yes" : "no")}: the unloader gives {Gives(sim, 1310756)}"));
            }

            Say("Example 10: out of the mine one tile, let go beside his line. Wanted: it joins and bends into the line.");
            yield return host.StartCoroutine(HisGameUpTo(15959, r => ok = r, 10400));
            if (ok)
            {
                yield return host.StartCoroutine(HisOwnDrag(hud, cam, rig, 15959));
                yield return host.StartCoroutine(SimCheck("example 10: mine one tile out joins the line", sim =>
                    $"{(TileIs(sim, 12.5f, 42.5f, -1, false) && Gives(sim, 1310788) ? "yes" : "no")}: {TileSays(sim, 12.5f, 42.5f)}, the mine gives {Gives(sim, 1310788)}"));
            }

            yield return host.StartCoroutine(HisValley2(hud, cam, rig));

            Say("Example 18: the zigzag along towers (a turn locks after 1 tile near buildings).");
            Waiting("example 18: the zigzag along towers", "ui's turn rule is not driven by this scene yet");
            if (watch) yield return new WaitForSeconds(2f);
        }

        static string TileSays(Hollowtide.Game.Sim sim, float x, float y)
        {
            foreach (var t in sim.State.BeltTiles) if (!t.Bridge && Mathf.Abs(t.Pos.x - x) < 0.01f && Mathf.Abs(t.Pos.y - y) < 0.01f) return $"tile ({x},{y}) to {"NESW"[t.ToSide]}{(t.OpenEnd ? ", open end" : "")}";
            return $"no tile at ({x},{y})";
        }

        static bool TileIs(Hollowtide.Game.Sim sim, float x, float y, int toSide, bool open)
        {
            foreach (var t in sim.State.BeltTiles) if (!t.Bridge && Mathf.Abs(t.Pos.x - x) < 0.01f && Mathf.Abs(t.Pos.y - y) < 0.01f) return (toSide < 0 || t.ToSide == toSide) && t.OpenEnd == open;
            return false;
        }
    }
}
