using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-339 (his idea of 26 Nov: no people collecting, a designed machine does it): the two proof scenes of the lumber camp and the mine. Each stands one
    // machine beside its trees or ore on the abbey into its own hopper (no belt), and counts the machine's moves against the rules' own produced events.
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
            // The machine works into its own hopper (it holds ten): no belt, one move per item is all this proves. Spots round the node until the rules accept one.
            int id = -1; Vector2 at = default;
            foreach (var off in new[] { new Vector2(2.5f, 0f), new Vector2(-2.5f, 0f), new Vector2(0f, 2.5f), new Vector2(0f, -2.5f), new Vector2(3.5f, 2f), new Vector2(-3.5f, -2f), new Vector2(2f, -3.5f), new Vector2(-2f, 3.5f), new Vector2(6f, 0f), new Vector2(-6f, 0f), new Vector2(0f, 6f), new Vector2(0f, -6f) })
            {
                yield return PlaceChecked(building, node + off, (i, p) => { id = i; at = p; });
                if (id >= 0) break;
            }
            Check($"the {building} stands by its node", id >= 0, $"id {id}");
            if (id < 0) yield break;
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
                var aim = home + Vector3.up * 0.8f;
                foreach (var site in FeelHooks.Worksites)
                {
                    var tree = site.BuildingId == id && site.Node != 0 ? FeelHooks.Node(site.Node) : null;
                    if (tree != null) aim = Vector3.Lerp(home, tree.position, 0.5f) + Vector3.up * 1.4f;   // between the arm and the tree it hooks; trees in front are left out
                }
                yield return PhotoAround(dir, "1-rope-out", aim, 9f, 40f);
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

        // A building placed and stood at once, or refused at once (its verdict says why): id -1 when it did not stand.
        IEnumerator PlaceChecked(string kind, Vector2 pos, System.Action<int, Vector2> found)
        {
            string verdict = null;
            runner.Send(new PlaceBuilding { kind = kind, pos = pos, rotation = 0, byPlayer = true }, (ok, reason) => verdict = ok ? "ok" : reason);
            yield return WaitFor(() => verdict != null, 5f);
            Debug.Log($"parade {scene}: {kind} at ({pos.x:0.0}, {pos.y:0.0}): {verdict}");
            if (verdict != "ok") { found(-1, default); yield break; }
            var names = runner.Sim.BuildingNames; float end = Time.time + 15f;
            while (Time.time < end)
            {
                yield return new WaitForSeconds(0.5f);
                for (int i = 0; i < Cur.BuildingCount; i++)
                    if (names[Cur.BuildingKind[i]] == kind && !Cur.BuildingRising[i] && !Cur.BuildingWrecked[i] && Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), pos) < 3f)
                    { found(Cur.BuildingId[i], new Vector2(Cur.BuildingX[i], Cur.BuildingY[i])); yield break; }
            }
            found(-1, default);
        }

        IEnumerator LumberMachineScene() => GatherMachineScene("lumbermachine", "lumber_camp", k => k == "woods", true);
        IEnumerator MineMachineScene() => GatherMachineScene("minemachine", "mine", k => k != "woods" && k != "pond" && k != null, false);
    }
}
