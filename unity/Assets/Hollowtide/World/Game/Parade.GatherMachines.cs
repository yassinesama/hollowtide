using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-339 (his idea of 26 Nov: no people collecting, a designed machine does it): the two proof scenes of the lumber camp and the mine. Each stands one
    // machine beside its trees or ore on the abbey with a belt south to a storehouse, and counts the machine's moves against the rules' own produced events.
    public sealed partial class Parade
    {
        // The node nearest the hearth that this test accepts; false when the map has none.
        bool NodeNear(System.Func<string, bool> kindOk, out Vector2 at)
        {
            at = default; float best = float.MaxValue; bool found = false;
            for (int i = 0; i < Cur.NodeCount; i++)
            {
                if (!kindOk(Cur.NodeKind[i])) continue;
                var p = new Vector2(Cur.NodeX[i], Cur.NodeY[i]);
                float d = (p - new Vector2(Cur.HearthX, Cur.HearthY)).sqrMagnitude;
                if (d < best) { best = d; at = p; found = true; }
            }
            return found;
        }

        IEnumerator GatherMachineScene(string scene, string building, System.Func<string, bool> kindOk, bool crane)
        {
            string dir = ShotDir(scene);
            yield return FishingPrepare();
            GrantPriceOf(building, "storehouse");
            if (!NodeNear(kindOk, out var node)) { Check("the map has a node for this machine", false, "none"); yield break; }
            int id = -1; Vector2 at = default;
            yield return StandBuilding(building, node + new Vector2(2.5f, 0f), 0, (i, p) => { id = i; at = p; });
            Check($"the {building} stands by its node", id >= 0, $"id {id}");
            if (id < 0) yield break;
            int store = -1; Vector2 sat = default;
            yield return StandBuilding("storehouse", at + new Vector2(0f, -9f), 0, (i, p) => { store = i; sat = p; });
            if (store >= 0)
            {
                var from = OutsideEdge(at, 2); var to = OutsideEdge(sat, 0); to.x = from.x;
                Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(from), RealSim.SnapTile(to) } }, "belt");
            }
            var home = WorldKit.ToWorld(at.x, at.y, 1.0f);
            WatchFrom(home);
            int made = 0;
            System.Action<int, string, Vector3> count = (b, item, p) => { if (b == id) made++; };
            FeelHooks.BuildingProduced += count;
            int hitsBefore = MakerPass.DipsStarted, pullsBefore = MakerPass.PullsStarted;
            MakerPass.StepWatch(at, 4f);
            yield return WaitFor(() => made >= 1, 90f);
            if (crane)
            {
                yield return new WaitForSeconds(1.0f);   // the rope is at the tree top
                Time.timeScale = 0f;
                yield return PhotoAround(dir, "1-rope-out", home, 8f);
                WatchFrom(home);
                Time.timeScale = 1f;
            }
            yield return WaitFor(() => MakerPass.TapNow > 0.95f, 60f);
            Time.timeScale = 0f;
            yield return PhotoAround(dir, crane ? "2-axe-down" : "1-pick-down", home, 6f);
            WatchFrom(home);
            Time.timeScale = 1f;
            yield return WaitFor(() => made >= 8, 240f);
            yield return new WaitForSeconds(2.5f);
            FeelHooks.BuildingProduced -= count;
            int hits = MakerPass.DipsStarted - hitsBefore, pulls = MakerPass.PullsStarted - pullsBefore;
            Check("one hit for each item the rules gathered, counted from the game's own events", made >= 8 && hits == made, $"{made} items, {hits} hits");
            if (crane) Check("one pull of the rope for each item", pulls == made, $"{made} items, {pulls} pulls");
            Check("no worker walks to the trees or rocks", WorkLayer.WorkersShown == 0, $"{WorkLayer.WorkersShown} workers drawn");
            Check("nothing jumps between frames (under a quarter tile)", MakerPass.StepJumps == 0, $"{MakerPass.StepJumps} jumps, largest step {MakerPass.StepMax:0.00} m {MakerPass.StepWhere}");
        }

        IEnumerator LumberMachineScene() => GatherMachineScene("lumbermachine", "lumber_camp", k => k == "woods", true);
        IEnumerator MineMachineScene() => GatherMachineScene("minemachine", "mine", k => k != "woods" && k != "pond" && k != null, false);
    }
}
