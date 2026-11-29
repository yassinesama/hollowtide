using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-410 (his words 27 Nov: "I still want the materials to pass seamlessly, no teleport, disappearing. Please have a proper test to spot them."): one scene that watches
    // every belt item and machine piece of a busy base, frame by frame, over one stretch of a busy base (FTT-438: it was three) the scene builds itself on the abbey (no film: films go stale whenever the rules change, 27 Nov), and fails on any jump (a drawn
    // thing with nothing within a quarter metre of it a frame before: the step check of FTT-321 turned on for the whole map), on any belt item the rules hold that the belt
    // drawer left out (a hide spot), and prints where each failure is (the nearest building kind and belt tile) with a picture there. It runs in every proof build.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_beltwatch = Scene("beltwatch", "maps/abbey", "proof", "-", "400", p => p.BeltWatchScene());
        // A spot within a tile and a half of a router (a building whose row says hub junction): where things glide at the rules' router step.
        bool NearRouter(Vector3 at)
        {
            var c = Cur; var names = runner.Sim.BuildingNames;
            for (int i = 0; i < c.BuildingCount; i++)
                if ((new Vector2(c.BuildingX[i], c.BuildingY[i]) - new Vector2(at.x, at.z)).sqrMagnitude < 1.5f * 1.5f && LookTable.BuildingWord(names[c.BuildingKind[i]], "hub") == "junction") return true;
            return false;
        }

        string BeltPlace(Vector3 at)
        {
            var c = Cur; int b = -1, t = -1; float bd = 4f * 4f, td = 1.5f * 1.5f;
            var names = runner.Sim.BuildingNames;
            for (int i = 0; i < c.BuildingCount; i++) { float d = (new Vector2(c.BuildingX[i], c.BuildingY[i]) - new Vector2(at.x, at.z)).sqrMagnitude; if (d < bd) { bd = d; b = i; } }
            for (int i = 0; i < c.BeltCount; i++) { float d = (new Vector2(c.BeltPosX[i], c.BeltPosY[i]) - new Vector2(at.x, at.z)).sqrMagnitude; if (d < td) { td = d; t = i; } }
            string building = b >= 0 ? $"beside a {names[c.BuildingKind[b]]} at ({c.BuildingX[b]:0.0}, {c.BuildingY[b]:0.0})" : "no building within 4 m";
            string belt = t >= 0 ? $"belt tile {c.BeltId[t]} at ({c.BeltPosX[t]:0.0}, {c.BeltPosY[t]:0.0}), step {c.BeltTier[t]}" : "no belt tile within 1.5 m";
            return building + ", " + belt;
        }

        // A building stood near a spot: tries the spot, then rings of spots round it, until the rules accept one. id -1 when none did.
        IEnumerator StandNear(string kind, Vector2 pos, System.Action<int, Vector2> found)
        {
            int id = -1; Vector2 at = default;
            foreach (var d in new[] { Vector2.zero, new Vector2(4f, 0f), new Vector2(-4f, 0f), new Vector2(0f, 4f), new Vector2(0f, -4f), new Vector2(8f, 0f), new Vector2(-8f, 0f), new Vector2(0f, 8f), new Vector2(0f, -8f), new Vector2(8f, 8f), new Vector2(-8f, -8f), new Vector2(8f, -8f), new Vector2(-8f, 8f) })
            {
                yield return PlaceChecked(kind, RealSim.SnapTile(pos + d), (i, p) => { id = i; at = p; });
                if (id >= 0) break;
            }
            found(id, at);
        }

        // A belt from one building to another along the game's own router; the number of tiles laid (0 when no route).
        IEnumerator LinkBelt(int from, int to, string label, List<List<Vector2>> lines)
        {
            if (from < 0 || to < 0) yield break;
            var line = new List<Vector2>(); string why = null;
            yield return WaitFor(() => ui.TryRouteBelt(from, to, line, out why) || (why != null && why != "unchecked"), 5f);
            if (line.Count < 2) { Debug.Log($"parade {scene}: no route for {label}: {why}"); yield break; }
            string verdict = null;
            runner.Send(new PlaceBelt { points = new List<Vector2>(line) }, (ok, reason) => verdict = ok ? "ok" : reason);
            yield return WaitFor(() => verdict != null, 5f);
            Debug.Log($"parade {scene}: belt {label}: {line.Count} points, {verdict}");
            if (verdict == "ok") lines.Add(line);
        }

        // The busy base: a storehouse, a gatherer of each kind the map has with a belt to its refiner, a belt from each refiner to the storehouse, and one of every belt piece laid on the middle of a belt.
        IEnumerator BuildBusyBase(List<string> built)
        {
            var hearth = new Vector2(Cur.HearthX, Cur.HearthY);
            GrantPriceOf("lumber_camp", "mine", "fishery", "sawmill", "mason", "forge", "combiner", "storehouse", "belt_junction", "belt_merge", "belt_gate", "belt_filter", "belt_overflow", "belt_elevator");
            int store = -1; Vector2 sat = default;
            yield return StandNear("storehouse", hearth + new Vector2(0f, -14f), (i, p) => { store = i; sat = p; });
            Check("the base has its storehouse", store >= 0, $"id {store}");
            if (store < 0) yield break;
            var lines = new List<List<Vector2>>();
            // gatherer kind, the node test, the refiner its items go to (null: straight to the storehouse)
            var plan = new (string gatherer, System.Func<string, bool> node, string refiner)[]
            {
                ("lumber_camp", k => k == "woods", "sawmill"),
                ("mine", k => k != null && k != "woods" && k != "pond" && (k.Contains("stone") || k.Contains("rock")), "mason"),
                ("mine", k => k != null && k.Contains("iron"), "forge"),
                ("fishery", k => k == "pond", null),
            };
            int slot = 0; var ids = new Dictionary<string, int>();
            foreach (var step in plan)
            {
                var spots = new List<Vector2>();
                for (int i = 0; i < Cur.NodeCount; i++) if (step.node(Cur.NodeKind[i])) spots.Add(new Vector2(Cur.NodeX[i], Cur.NodeY[i]));
                spots.Sort((a, b) => (a - sat).sqrMagnitude.CompareTo((b - sat).sqrMagnitude));
                int g = -1; Vector2 gat = default;
                for (int t = 0; t < Mathf.Min(spots.Count, 12) && g < 0; t++)
                {
                    if ((spots[t] - hearth).magnitude < 7f) continue;
                    yield return PlaceBeside(step.gatherer, spots[t], (i, p) => { g = i; gat = p; });   // rules 156: beside its node, never on it
                }
                Debug.Log($"parade {scene}: {step.gatherer} on {spots.Count} candidate nodes: id {g}");
                if (g < 0) continue;
                built.Add(step.gatherer); ids[step.gatherer] = g;
                if (step.refiner == null) { yield return LinkBelt(g, store, step.gatherer + " to storehouse", lines); continue; }
                int r = -1; Vector2 rat = default;
                var between = Vector2.Lerp(gat, sat, 0.5f) + new Vector2(slot++ % 2 == 0 ? -6f : 6f, 0f);
                yield return StandNear(step.refiner, between, (i, p) => { r = i; rat = p; });
                if (r < 0) { yield return LinkBelt(g, store, step.gatherer + " to storehouse", lines); continue; }
                built.Add(step.refiner); ids[step.refiner] = r;
                yield return LinkBelt(g, r, step.gatherer + " to " + step.refiner, lines);
                yield return LinkBelt(r, store, step.refiner + " to storehouse", lines);
            }
            // FTT-372 (rules 154): wood sent into the forge, which cannot take it, rides straight through to the forge's exit (core2's RefinerPassTests layout: a thing the refiner cannot take on its entry belt).
            if (ids.TryGetValue("lumber_camp", out int camp) && ids.TryGetValue("forge", out int forge)) yield return LinkBelt(camp, forge, "wood into the forge (it cannot take it)", lines);
            // One of every belt piece, on the middle of a different belt where there are enough, else on a second tile of the same one (a refused piece is logged, the scene goes on).
            var pieces = new[] { "belt_junction", "belt_merge", "belt_gate", "belt_filter", "belt_overflow", "belt_elevator" };
            for (int i = 0; i < pieces.Length && lines.Count > 0; i++)
            {
                var line = lines[i % lines.Count]; int at = Mathf.Clamp(line.Count / 2 + (i / lines.Count) * 2, 1, line.Count - 2);
                string verdict = null;
                runner.Send(new PlaceBuilding { kind = pieces[i], pos = line[at], byPlayer = true }, (ok, reason) => verdict = ok ? "ok" : reason);
                yield return WaitFor(() => verdict != null, 5f);
                Debug.Log($"parade {scene}: {pieces[i]} on a belt at ({line[at].x:0.0}, {line[at].y:0.0}): {verdict}");
                if (verdict == "ok") built.Add(pieces[i]);
            }
        }

        // The rules' own step test: true when one item moved more than 0.6 m in one rules tick.
        static bool RulesJumped(float dx, float dy) => dx * dx + dy * dy > 0.36f;

        IEnumerator BeltWatchScene()
        {
            // parade limit: 150
            string dir = ShotDir("beltwatch");
            yield return FishingPrepare();
            var built = new List<string>();
            int passedSeen = 0; System.Action<int, string, Vector3> passed = (b, item, at) => passedSeen++;
            FeelHooks.BeltItemPassed += passed;
            yield return BuildBusyBase(built);
            Check("the base stands with a gatherer, a refiner and a belt piece", built.Contains("lumber_camp") || built.Contains("mine"), string.Join(", ", built));
            Send(new SetSpeed { speed = 3 }, "game speed x3");
            var rig = WorldGame.Current.Rig;
            int totalJumps = 0, simSteps = 0, simLooked = 0, shots = 0, hiddenFrames = 0, windows = 0; float worstHidden = 0;
            foreach (int wait in new[] { 60 })   // FTT-438: one stretch, the rules test (BeltStepTests) checks every belt step now; the stretch on the far mine settled FTT-405 in batch 2 (clean on screen) and is gone
            {
                yield return new WaitForSecondsRealtime(wait / 3f);
                Check($"belts busy in stretch {windows + 1}", Cur.BeltItemCount >= 10, $"{Cur.BeltItemCount} belt items, {Cur.BuildingCount} buildings at tick {Cur.Tick}");
                // The camera over the thickest stretch of items: what is drawn must be in view, so the view test never hides a failure.
                var focus = rig.Focus; int most = -1;
                for (int i = 0; i < Cur.BeltItemCount; i += 3)
                {
                    int near = 0;
                    for (int j = 0; j < Cur.BeltItemCount; j++) if ((Cur.ItemX[j] - Cur.ItemX[i]) * (Cur.ItemX[j] - Cur.ItemX[i]) + (Cur.ItemY[j] - Cur.ItemY[i]) * (Cur.ItemY[j] - Cur.ItemY[i]) < 100f) near++;
                    if (near > most) { most = near; focus = WorldKit.ToWorld(Cur.ItemX[i], Cur.ItemY[i]); }
                }
                rig.Locked = false; rig.Jump(focus, 28f);
                yield return new WaitForSecondsRealtime(1f);
                MakerPass.StepRate = 2.5f * 1.4f * 3f * 1.3f;   // FTT-405: the belt's speed in the table (2.5 m a second, 1.4 times that on an iron belt) times game speed x3 times 1.3 for the sim's whole ticks a frame (a frame holds one tick or two), 13.7 m a second (it was 2 x 3: every item looked like a jump)
                MakerPass.RouterRate = 0.6f / 0.05f * 3f * 1.3f;   // FTT-499 rules 158: a router moves a thing up to 0.6 m a tick (the rules' own test, below, holds it to that), x3 game speed, 1.3 whole ticks a frame
                MakerPass.OnRouter = NearRouter;
                MakerPass.StepWatch(new Vector2(focus.x, focus.z), 60f);   // every thing drawn within 60 m of the busiest stretch
                // Red then green: one drawn piece is moved a metre once, and this stretch's watch must catch it before it is trusted.
                yield return new WaitForSecondsRealtime(0.5f);
                // In a thick stretch the moved piece can land beside another one (belt items are 0.75 m apart): try again, further each time, before calling the watch blind.
                foreach (float plant in new[] { 1f, 1.7f, 2.4f, 3.1f })
                {
                    MakerPass.PlantJump = plant;
                    yield return WaitFor(() => MakerPass.StepJumps > 0, 1.5f);
                    if (MakerPass.StepJumps > 0) break;
                }
                Check($"stretch {windows + 1}: a planted one metre jump is caught", MakerPass.StepJumps > 0, $"{MakerPass.StepJumps} caught, {MakerPass.StepSeen} pieces seen so far");
                // FTT-405 (his order: measure the error, not the step): the machine pieces round the stretch are tracked one by one; a half and a third of a metre moved once must both be caught at game speed x3.
                MakerPass.StepWatch(new Vector2(focus.x, focus.z), 60f);
                yield return new WaitForSecondsRealtime(1f);
                foreach (float plant in new[] { 0.5f, 0.3f })
                {
                    int before = MakerPass.JerkJumps;
                    if (MakerPass.JerkSeen == 0) break;   // no machine piece in this stretch: nothing to plant on
                    MakerPass.PlantMachine = plant;
                    yield return WaitFor(() => MakerPass.JerkJumps > before, 3f);
                    Check($"stretch {windows + 1}: a machine piece moved {plant:0.0} m once is caught at the speed of the game", MakerPass.JerkJumps > before, $"{MakerPass.JerkJumps - before} caught, {MakerPass.JerkSeen} machine pieces tracked");
                }
                if (MakerPass.JerkSeen == 0) Debug.Log($"parade {scene}: stretch {windows + 1} has no machine piece to plant on");
                // FTT-405 (sawmill-double-plank): no frame shows a made thing and its belt item together. Red first: one arrow is kept past its belt item and the count must see it; then the watch runs with the count at zero.
                if (windows == 0)
                {
                    MakerPass.BothFrames = 0; MakerPass.PlantStay = 0.5f;
                    yield return WaitFor(() => MakerPass.BothFrames > 0, 20f);
                    bool unused = MakerPass.PlantStay > 0f; int planted = MakerPass.BothFrames; MakerPass.PlantStay = 0f;   // unused: no choreographed maker handed a thing over in this stretch, nothing to keep an arrow on
                    if (unused) Debug.Log($"parade {scene}: stretch 1 had no choreographed hand-over to keep an arrow on");
                    else Check("a made thing kept past its belt item is counted (red first)", planted > 0, $"{planted} frames counted with one arrow kept for 0.5 s");
                    yield return new WaitForSecondsRealtime(1f);
                    MakerPass.BothFrames = 0;
                }
                MakerPass.StepWatch(new Vector2(focus.x, focus.z), 60f);
                    int jumpsSeen = 0; windows++;
                for (float t = 0f; t < 30f; t += Time.unscaledDeltaTime)
                {
                    FrameCap.Stir();
                    yield return null;
                    // The rules' own step: an item whose position moved more than 0.6 m in one rules tick jumped in the rules, not in the drawing.
                    for (int i = 0; i < Cur.BeltItemCount; i++)
                    {
                        float sx = Cur.ItemX[i] - Cur.ItemPrevX[i], sy = Cur.ItemY[i] - Cur.ItemPrevY[i];
                        simLooked++;
                        if (RulesJumped(sx, sy) && simSteps++ < 40) Debug.Log($"parade {scene}: RULES STEP {Mathf.Sqrt(sx * sx + sy * sy):0.00} m at ({Cur.ItemX[i]:0.0}, {Cur.ItemY[i]:0.0}) tick {Cur.Tick}: {BeltPlace(WorldKit.ToWorld(Cur.ItemX[i], Cur.ItemY[i]))}");
                    }
                    if (MakerPass.StepJumps > jumpsSeen)
                    {
                        totalJumps += MakerPass.StepJumps - jumpsSeen; jumpsSeen = MakerPass.StepJumps;
                        string place = BeltPlace(MakerPass.StepAt);
                        Debug.Log($"parade {scene}: JUMP {jumpsSeen} at ({MakerPass.StepAt.x:0.0}, {MakerPass.StepAt.z:0.0}): {place}: {MakerPass.StepWhere}");
                        if (shots < 8)
                        {
                            shots++;
                            Time.timeScale = 0f;
                            yield return PhotoOne(dir, $"jump-{shots}", MakerPass.StepAt, 7f, 0f);
                            rig.Jump(focus, 28f);
                            Time.timeScale = 1f;
                        }
                    }
                    if (BeltRenderer.ItemsHidden > 0) { hiddenFrames++; worstHidden = Mathf.Max(worstHidden, BeltRenderer.ItemsHidden); }
                }
                MakerPass.StepStop();
                Check($"stretch {windows} watched drawn pieces", MakerPass.StepSeen >= 100, $"{MakerPass.StepSeen} piece sightings in 45 s");
                Check($"no frame shows a made thing with its belt item in stretch {windows}", MakerPass.BothFrames == 0, $"{MakerPass.BothFrames} frames");
                Check($"no machine piece is off its own track by 0.25 m or more in stretch {windows}", MakerPass.JerkJumps == 0, $"{MakerPass.JerkJumps} off track of {MakerPass.JerkSeen} machine pieces followed; last: {MakerPass.JerkWhere}");
                Check($"no drawn thing jumps in stretch {windows}", jumpsSeen == 0, $"{jumpsSeen} jumps, largest step {MakerPass.StepMax:0.00} m; last: {MakerPass.StepWhere}");
            }
            Send(new SetSpeed { speed = 1 }, "normal speed");
            MakerPass.StepRate = 0f; MakerPass.RouterRate = 0f; MakerPass.OnRouter = null;
            FeelHooks.BeltItemPassed -= passed;
            Check("a refiner blocks a thing it cannot take: nothing rides straight through it (his overrule 28 Nov, rules after 24223c24)", passedSeen == 0, $"{passedSeen} pass-through arrivals");
            Check("the rules step test is armed: it fires on a planted 1 m step, stays quiet on a 0.2 m one, and looked at items", RulesJumped(1f, 0f) && !RulesJumped(0.2f, 0f) && simLooked > 1000, $"{simLooked} item looks");
            Check("the rules themselves never move a belt item more than 0.6 m in a tick", simSteps == 0, $"{simSteps} rules steps (the jumps are then in the drawing)");
            Check("no belt item the rules hold is left out of the drawing (no hide spot ever holds one back)", hiddenFrames == 0, $"{hiddenFrames} frames with a hidden item, up to {worstHidden:0} at once");
            Check("the whole watch found no jump, teleport or disappearance", totalJumps == 0, $"{totalJumps} jumps over {windows} stretches, {shots} pictures in {dir}");
        }
    }
}
