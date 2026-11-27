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

        IEnumerator GatherMachineScene(string scene, string building, System.Func<string, bool> kindOk, bool crane, Vector2 spot, Vector2 storeSpot, Vector2 beltFrom, Vector2 beltTo, int speed = 1)
        {
            string dir = ShotDir(scene);
            yield return FishingPrepare();
            GrantPriceOf(building, "storehouse");
            if (!NodeNear(kindOk, out var node)) { Check("the map has a node for this machine", false, "none"); yield break; }
            // The machine's output holds one item (row outputCap 1) and stops until a belt takes it. The spots below are the ones the rules accept on the abbey,
            // found and run by sim-tests/Game/GatherMachineSetupTests.cs (the camp with its belt makes 37 wood in 40 s, the mine 26 ore in 80 s, no hand taking items out).
            int id = -1; Vector2 at = default;
            yield return PlaceChecked(building, spot, (i, p) => { id = i; at = p; });
            Check($"the {building} stands where the rules accept it", id >= 0, $"id {id}");
            if (id < 0) yield break;
            // What is tall on this machine, and one picture of it standing still before any move (the clock stopped at once).
            Time.timeScale = 0f;
            var machine = FeelHooks.Building(id);
            if (machine != null)
                foreach (var r in machine.GetComponentsInChildren<Renderer>(true))
                {
                    var size = r.bounds.size;
                    if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) <= 4f) continue;
                    string chain = r.name; for (var up = r.transform.parent; up != null && up != machine.parent; up = up.parent) chain = up.name + "/" + chain;
                    Debug.Log($"parade {scene}: TALL part {chain}: size {size.x:0.0} x {size.y:0.0} x {size.z:0.0} m, centre {r.bounds.center}, local turn {r.transform.localEulerAngles}, local scale {r.transform.localScale}");
                }
            Debug.Log($"parade {scene}: the machine root {machine?.name}, scale {machine?.localScale}, children {machine?.childCount}");
            yield return PhotoAround(dir, "0-at-rest", WorldKit.ToWorld(at.x, at.y, 1.0f), 8f, 35f);
            Time.timeScale = 1f;
            int store = -1;
            yield return PlaceChecked("storehouse", storeSpot, (i, p) => store = i);
            string beltVerdict = null;
            runner.Send(new PlaceBelt { points = new List<Vector2> { beltFrom, beltTo } }, (ok, reason) => beltVerdict = ok ? "ok" : reason);
            yield return WaitFor(() => beltVerdict != null, 5f);
            Check("its belt to the storehouse is laid", store >= 0 && beltVerdict == "ok", $"storehouse {store}, belt {beltVerdict}");
            if (speed != 1) Send(new SetSpeed { speed = speed }, $"game speed x{speed}");   // FTT-368: the camp's hidden belt spot grew with game speed
            const int target = 8;
            var home = WorldKit.ToWorld(at.x, at.y, 1.0f);
            WatchFrom(home);
            int made = 0;
            System.Action<int, string, Vector3> count = (b, item, p) => { if (b == id) made++; };
            FeelHooks.BuildingProduced += count;
            int hitsBefore = MakerPass.HitsBy.TryGetValue(id, out int h0) ? h0 : 0, pullsBefore = MakerPass.PullsBy.TryGetValue(id, out int p0) ? p0 : 0;
            MakerPass.StepWatch(at, 4f);
            BeltRenderer.HiddenFarthest = 0f;
            yield return WaitFor(() => made >= 1, 90f);
            if (crane)
            {
                yield return WaitFor(() => MakerPass.RopeFlying, 20f);   // the rope is casting now
                Time.timeScale = 0f;
                var aim = home + Vector3.up * 0.8f;
                foreach (var site in FeelHooks.Worksites)
                {
                    var tree = site.BuildingId == id && site.Node != 0 ? FeelHooks.Node(site.Node) : null;
                    if (tree != null) aim = Vector3.Lerp(home, tree.position, 0.5f) + Vector3.up * 1.4f;   // between the arm and the tree it hooks; trees in front are left out
                }
                float far = Vector3.Distance(MakerPass.RopeDrawnEnd, MakerPass.RopeTreeTop);
                Debug.Log($"parade {scene}: rope drawn end {MakerPass.RopeDrawnEnd}, wanted end {MakerPass.RopeWantedEnd}, tree top {MakerPass.RopeTreeTop}, casting {MakerPass.RopeFlying}");
                yield return PhotoAround(dir, "1-rope-out", aim, 9f, 40f);
                WatchFrom(home);
                Time.timeScale = 1f;
            }
            yield return WaitFor(() => MakerPass.TapNow > 0.95f, 60f);
            Time.timeScale = 0f;
            yield return PhotoAround(dir, crane ? "2-axe-down" : "1-pick-down", home, 6f);
            WatchFrom(home);
            Time.timeScale = 1f;
            yield return WaitFor(() => made >= target, 120f);
            yield return new WaitForSeconds(2.5f);
            FeelHooks.BuildingProduced -= count;
            int hits = (MakerPass.HitsBy.TryGetValue(id, out int h1) ? h1 : 0) - hitsBefore, pulls = (MakerPass.PullsBy.TryGetValue(id, out int p1) ? p1 : 0) - pullsBefore;
            Check("one hit for each item the rules gathered, counted from the game's own events", made >= target && hits == made, $"{made} items, {hits} hits");
            if (crane) Check("one pull of the rope for each item", pulls == made, $"{made} items, {pulls} pulls");
            if (crane) Check("each rope pull reaches the tree it works (the drawn end gets within a metre of the hook point: the row's treeHeight, 1.8 m up the trunk, where the hook grabs it)", MakerPass.RopePullsDone >= 5 && MakerPass.RopeWorst < 1f, $"{MakerPass.RopePullsDone} whole pulls, the worst got {MakerPass.RopeWorst:0.00} m near");
            Check("no worker walks to the trees or rocks", WorkLayer.WorkersShown == 0, $"{WorkLayer.WorkersShown} workers drawn");
            if (speed != 1) Send(new SetSpeed { speed = 1 }, "normal speed");
            Check("a belt item is hidden only while its own piece rides it (never more than 3 m from the exit)", BeltRenderer.HiddenFarthest < 3f, $"farthest hidden item {BeltRenderer.HiddenFarthest:0.0} m from where its spot started");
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

        IEnumerator LumberMachineScene() => GatherMachineScene("lumbermachine", "lumber_camp", k => k == "woods", true, new Vector2(-12f, -1f), new Vector2(-12f, 3f), new Vector2(-12f, 0.5f), new Vector2(-12f, 1.5f));
        // FTT-368: the same camp at game speed x3, where the hidden spot once reached 7 m round the exit and wood vanished after the junction.
        IEnumerator LumberSpeedScene() => GatherMachineScene("lumberspeed", "lumber_camp", k => k == "woods", true, new Vector2(-12f, -1f), new Vector2(-12f, 3f), new Vector2(-12f, 0.5f), new Vector2(-12f, 1.5f), 3);
        IEnumerator MineMachineScene() => GatherMachineScene("minemachine", "mine", k => k != "woods" && k != "pond" && k != null, false, new Vector2(-12.5f, -10.5f), new Vector2(-9f, -10f), new Vector2(-11.5f, -10.5f), new Vector2(-10.5f, -10f));
    }
}
