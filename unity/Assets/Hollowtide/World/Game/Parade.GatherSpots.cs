using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "gatherspots" proof scene (28 Nov, card FTT-480 gather-place-help): a lumber camp picked from the bar and held in the open a
    // few metres off a grove. The spots where the rules would take it light up soft green round the ghost; every lit spot is one the
    // rules accept, and a refused spot nearby says where to go in content's words. Pictures from four sides, then the refusal.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_gatherspots = Scene("gatherspots", "maps/first", "-", "-", "-", p => p.GatherSpotsScene());   // maps/first has woods near the fire

        IEnumerator GatherSpotsScene()
        {
            // parade limit: 60
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("HUD", false, "no HollowtideUI"); yield break; }
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var it in new[] { "wood", "plank", "stone" }) Send(new DebugGive { item = it, count = 2000 }, it);
            yield return new WaitForSeconds(0.5f);
            string dir = ShotDir("gatherspots");

            // The woods nearest the fire, and a spot in the open 3 m off it.
            UiNode tree = null; var fire = new Vector2(Cur.HearthX, Cur.HearthY);
            foreach (var n in ui.State.nodes)
                if (n.kind == "woods" && n.remaining > 0 && (tree == null || (n.pos - fire).sqrMagnitude < (tree.pos - fire).sqrMagnitude)) tree = n;
            Check("the map has woods", tree != null, "no woods on maps/first");
            if (tree == null) yield break;
            var at = RealSim.SnapBuilding(tree.pos + new Vector2(tree.radius + 3f, 0f), 2f);
            var where = WorldKit.ToWorld(at.x, at.y);

            hud.PressBarGroup("Gather");   // the bar names its groups by label (content/bar.json); its first row is the lumber camp
            yield return null;
            Check("a lumber camp is in hand", hud.Placement != null && hud.Placement.Row != null && hud.Placement.Row.kind == "lumber_camp",
                $"in hand: {(hud.Placement?.Row != null ? hud.Placement.Row.kind : "nothing")}");
            var rig = WorldGame.Current.Rig; rig.Locked = false;

            // Holds the pointer over a ground point for a few frames, the answers coming in from the rules' thread.
            IEnumerator Point(Vector2 ground, int frames)
            {
                for (int f = 0; f < frames; f++)
                {
                    var sp = Camera.main.WorldToScreenPoint(WorldKit.ToWorld(ground.x, ground.y));
                    hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) };
                    FrameCap.Stir(); yield return null;
                }
            }

            rig.Jump(where, 16f);
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 4f && hud.Placement.LitSpots.Count == 0) yield return Point(at, 5);
            yield return Point(at, 30);   // every answer of the window in
            int lit = hud.Placement.LitSpots.Count;
            Check("spots light up round a camp held near the woods", lit > 0 && lit < (2 * GatherSpotPlan.Around + 1) * (2 * GatherSpotPlan.Around + 1), $"{lit} lit");

            // Every lit spot is one the rules take, and a refused one in the window says where to go.
            var litNow = new HashSet<(float x, float y)>(hud.Placement.LitSpots);
            int wrong = 0; Vector2? refusedAt = null;
            foreach (var s in GatherSpotPlan.Candidates(at.x, at.y, PlacementTool.Tile))
                if (ui.TryCheck(new PlaceBuilding { kind = "lumber_camp", pos = new Vector2(s.x, s.y), byPlayer = true }, out var r) && r.reason != "unchecked")
                {
                    if (litNow.Contains(s) != r.ok) wrong++;
                    if (!r.ok && r.reason == "not_a_node" && refusedAt == null) refusedAt = new Vector2(s.x, s.y);
                }
            Check("the lit spots are exactly the ones the rules take", wrong == 0, $"{wrong} spots differ");

            var sides = new[] { ("north", 180f), ("east", 270f), ("south", 0f), ("west", 90f) };
            foreach (var (side, yaw) in sides)
            {
                rig.Yaw = yaw; rig.Jump(where, 16f);
                yield return Point(at, 20);
                Photo(System.IO.Path.Combine(dir, "1-lit-" + side + ".png"));
                yield return new WaitForEndOfFrame(); yield return null;
            }

            if (refusedAt is Vector2 no)
            {
                rig.Yaw = 180f; rig.Jump(WorldKit.ToWorld(no.x, no.y), 16f);
                yield return Point(no, 30);
                string words = hud.Placement.CursorText ?? "";
                Check("a camp with nothing to work says to use a green tile", words.Contains("green tile"), $"cursor \"{words}\"");
                Photo(System.IO.Path.Combine(dir, "2-refused.png"));
                yield return new WaitForEndOfFrame();
            }
            else Debug.Log("[parade] gatherspots: no not_a_node spot in the window, the refusal picture is skipped");
            hud.ScriptedInput = null; hud.Placement.Cancel();
        }
    }
}
