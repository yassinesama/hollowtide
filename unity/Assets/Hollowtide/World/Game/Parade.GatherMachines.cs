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
        internal static readonly bool Scene_lumbermachine = Scene("lumbermachine", "maps/abbey", "proof", "-", "300", p => p.LumberMachineScene());  // 27 Nov (FTT-339): the lumber camp crane pulls once for each wood the rules gather, the axe bites, no worker walks
        internal static readonly bool Scene_lumberspeed = Scene("lumberspeed", "maps/abbey", "proof", "-", "300", p => p.LumberSpeedScene());  // 27 Nov (FTT-368): the lumber camp and its belt at game speed x3, no wood hidden more than 3 m from the exit
        internal static readonly bool Scene_minemachine = Scene("minemachine", "maps/abbey", "proof", "-", "300", p => p.MineMachineScene());  // 27 Nov (FTT-339): the mine pick nods once for each ore the rules gather, no worker walks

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

        // The side of a machine whose ground is flat for 5 tiles (within 0.3 m of the machine's own ground): south first, then east, west, north. Zero when no side is flat.
        static Vector2 FlatSide(Vector2 at)
        {
            float h0 = Ground.At(at.x, at.y);
            foreach (var d in new[] { new Vector2(0f, -1f), new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f) })
            {
                bool flat = true;
                for (int k = 1; k <= 6 && flat; k++) { var q = at + d * k; flat = Mathf.Abs(Ground.At(q.x, q.y) - h0) < 0.3f; }
                if (flat) return d;
            }
            return Vector2.zero;
        }

        // FTT-367 (his words 27 Nov: the camp and the mine stand ON their resource, the tool smashes that resource, once it is empty the hook pulls the closest full one onto the spot): the
        // scene tries the nodes of this kind nearest the hearth until the machine stands on one, lays a storehouse and a belt on the side of the chute (south), and counts the machine's moves
        // against the rules' own events: wood made = axe hits, trees emptied (NodeDry by this machine) = trees pulled (NodePulled) = hook pulls. Pictures (four sides each): at rest, the axe
        // down on the tree under the scaffold, the tree empty, the hook out on a full tree, the full tree set in the old spot, a wood item on the belt beside the camp.
        IEnumerator GatherMachineScene(string scene, string building, System.Func<string, bool> kindOk, bool crane, int speed = 1)
        {
            string dir = ShotDir(scene);
            yield return FishingPrepare();
            GrantPriceOf(building, "storehouse");
            var candidates = new List<Vector2>();
            for (int i = 0; i < Cur.NodeCount; i++) if (kindOk(Cur.NodeKind[i])) candidates.Add(new Vector2(Cur.NodeX[i], Cur.NodeY[i]));
            var hearth = new Vector2(Cur.HearthX, Cur.HearthY);
            candidates.Sort((p, q) => (p - hearth).sqrMagnitude.CompareTo((q - hearth).sqrMagnitude));
            Check("the map has a node for this machine", candidates.Count > 0, $"{candidates.Count} nodes");
            int id = -1, store = -1; Vector2 at = default, side = default; string beltVerdict = null;
            // A node is taken only when its machine stands beside it AND its storehouse stands at the end of a belt the rules accept on one of the four sides (a patch of trees or rocks refused all seven spots on one
            // side in the 23:47 and 00:21 runs): a node that fails goes to the next nearest. (Its machine, once placed, stays standing; the scene watches only the one that has its store.)
            for (int t = 0; t < Mathf.Min(candidates.Count, 40) && id < 0; t++)
            {
                if ((candidates[t] - hearth).magnitude < 7f) continue;   // not on the fire's own ground
                if (FlatSide(candidates[t]) == Vector2.zero) continue;   // its belt needs a flat side
                int idT = -1; Vector2 atT = default;
                yield return PlaceBeside(building, candidates[t], (i, p) => { idT = i; atT = p; });
                if (idT < 0) continue;
                var sideT = FlatSide(atT);
                if (sideT == Vector2.zero) { Debug.Log($"parade {scene}: the {building} at ({atT.x:0.0}, {atT.y:0.0}) has no flat side, next node"); continue; }
                var acrossT = new Vector2(-sideT.y, sideT.x);
                foreach (var dirTry in new[] { sideT, acrossT, -acrossT, -sideT })
                {
                    foreach (float dist in new[] { 5f, 7f })
                    {
                        int st = -1;
                        yield return PlaceChecked("storehouse", atT + dirTry * dist, (i, p) => st = i);
                        if (st < 0) continue;
                        string bv = null;
                        runner.Send(new PlaceBelt { points = new List<Vector2> { atT + dirTry * 1.6f, atT + dirTry * (dist - 1.6f) } }, (ok, reason) => bv = ok ? "ok" : reason);
                        yield return WaitFor(() => bv != null, 5f);
                        if (bv == "ok") { id = idT; at = atT; store = st; side = dirTry; beltVerdict = bv; }
                        break;
                    }
                    if (id >= 0) break;
                }
                if (id < 0) Debug.Log($"parade {scene}: the {building} at ({atT.x:0.0}, {atT.y:0.0}) found no side for a storehouse and a belt, next node");
            }
            Check($"the {building} stands beside a node of its kind with a storehouse on a belt", id >= 0, $"id {id}, storehouse {store}, belt {beltVerdict}");
            if (id < 0) yield break;
            var machine = FeelHooks.Building(id);
            Debug.Log($"parade {scene}: the machine root {machine?.name}, scale {machine?.localScale}, children {machine?.childCount}");
            Time.timeScale = 0f;
            yield return PhotoAround(dir, "0-at-rest", WorldKit.ToWorld(at.x, at.y, 1.0f), 8f, 35f);
            Time.timeScale = 1f;
            Check("its belt to the storehouse is laid", store >= 0 && beltVerdict == "ok", $"storehouse {store}, belt {beltVerdict}");
            if (speed != 1) Send(new SetSpeed { speed = speed }, $"game speed x{speed}");
            var home = WorldKit.ToWorld(at.x, at.y, 1.0f);
            WatchFrom(home);
            int made = 0, dry = 0, pulled = 0; Vector3 pulledFrom = default; int pulledNode = 0; bool moved = false;
            System.Action<int, string, Vector3> count = (b, item, p) => { if (b == id) made++; };
            System.Action<int, string, Vector3, int> emptied = (node, item, p, by) => { if (by == id) dry++; };
            System.Action<int, int, Vector3, Vector3> pull = (node, by, from, to) => { if (by == id) { pulled++; pulledFrom = from; pulledNode = node; } };
            FeelHooks.BuildingProduced += count; FeelHooks.NodeDry += emptied; FeelHooks.NodePulled += pull;
            int hitsBefore = MakerPass.HitsBy.TryGetValue(id, out int h0) ? h0 : 0, pullsBefore = MakerPass.PullsBy.TryGetValue(id, out int p0) ? p0 : 0;
            MakerPass.StepWatch(at, 4f);
            yield return WaitFor(() => made >= 1, 90f);
            yield return WaitFor(() => MakerPass.TapNow > 0.95f, 60f);
            Time.timeScale = 0f;
            yield return PhotoAround(dir, crane ? "1-axe-down" : "1-pick-down", home, 6f);
            WatchFrom(home);
            Time.timeScale = 1f;
            if (crane)
            {
                // The tree runs out (the woods row holds 40 wood), then (rules 151) the camp works the next full tree beside it: the node it works changes.
                int workedBefore = WorkNodeOf(id);
                yield return WaitFor(() => dry >= 1, 240f);
                Time.timeScale = 0f;
                yield return PhotoAround(dir, "2-tree-empty", home, 6f);
                WatchFrom(home);
                Time.timeScale = 1f;
                yield return WaitFor(() => { int n = WorkNodeOf(id); return n > 0 && n != workedBefore; }, 90f);
                moved = WorkNodeOf(id) != workedBefore && WorkNodeOf(id) > 0;
                Time.timeScale = 0f;
                yield return PhotoAround(dir, "3-next-tree", home, 6f);
                WatchFrom(home);
                Time.timeScale = 1f;
            }
            yield return WaitFor(() => made >= 8, 120f);
            Time.timeScale = 0f;
            yield return PhotoAround(dir, "5-wood-on-belt", WorldKit.ToWorld(at.x + side.x * 2.5f, at.y + side.y * 2.5f, 0.4f), 5f, 40f);
            WatchFrom(home);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(2.5f);
            FeelHooks.BuildingProduced -= count; FeelHooks.NodeDry -= emptied; FeelHooks.NodePulled -= pull;
            int hits = (MakerPass.HitsBy.TryGetValue(id, out int h1) ? h1 : 0) - hitsBefore, pulls = (MakerPass.PullsBy.TryGetValue(id, out int p1) ? p1 : 0) - pullsBefore;
            Check("one smash for each item the rules gathered, counted from the game's own events", made >= 8 && hits == made, $"{made} items, {hits} hits");
            if (crane) Check("when its tree is empty the camp works the next full tree beside it (the rules' node it works changes, no hook)", dry >= 1 && moved, $"{dry} trees emptied, camp moved on: {moved}");
            Check("no worker walks to the trees or rocks", WorkLayer.WorkersShown == 0, $"{WorkLayer.WorkersShown} workers drawn");
            if (speed != 1) Send(new SetSpeed { speed = 1 }, "normal speed");
            Check("nothing jumps between frames (under a quarter tile)", MakerPass.StepJumps == 0, $"{MakerPass.StepJumps} jumps, largest step {MakerPass.StepMax:0.00} m {MakerPass.StepWhere}");
        }

        // The node a building works now (the picture's BuildingWorkNode), 0 for none.
        int WorkNodeOf(int building)
        {
            for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == building) return Cur.BuildingWorkNode[i];
            return 0;
        }

        // FTT-367 after rules 156 (aa6cf96f: a camp or a mine stands BESIDE its nodes, never on one): the machine is asked at a few spots round the node, 3 to 4 m off (its reach is 8), the first the rules take.
        IEnumerator PlaceBeside(string kind, Vector2 node, System.Action<int, Vector2> found)
        {
            int id = -1; Vector2 at = default;
            foreach (var off in new[] { new Vector2(3f, 0f), new Vector2(-3f, 0f), new Vector2(0f, 3f), new Vector2(0f, -3f), new Vector2(4f, 3f), new Vector2(-4f, 3f), new Vector2(4f, -3f), new Vector2(-4f, -3f) })
            {
                yield return PlaceChecked(kind, node + off, (i, p) => { id = i; at = p; });
                if (id >= 0) break;
            }
            found(id, at);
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
        // FTT-368: the same camp at game speed x3, where the hidden spot once reached 7 m round the exit and wood vanished after the junction.
        IEnumerator LumberSpeedScene() => GatherMachineScene("lumberspeed", "lumber_camp", k => k == "woods", true, 3);
        IEnumerator MineMachineScene() => GatherMachineScene("minemachine", "mine", k => k != "woods" && k != "pond" && k != null, false);
    }
}
