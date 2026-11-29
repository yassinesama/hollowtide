using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "beltlab" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_beltlab = Scene("beltlab", "maps/test-belt-lab", "small", "front", "300", p => p.BeltLabScene());

        IEnumerator BeltLabScene()
        {
            if (runner.MapName != "maps/test-belt-lab") { Check("belt lab map", false, "run on maps/test-belt-lab, not " + runner.MapName); yield break; }
            Send(new SetSpeed { speed = 3 }, "speed");
            // 20 Nov (stale since content's prices by material, 19 Nov): a mine costs 35 wood and 5 planks now and the lab's pile holds no
            // plank, so the first mine was refused (not_enough_plank) and every check after it failed. The scene is about belts: it
            // brings what its buildings cost.
            foreach (var it in new[] { "wood", "plank", "block", "iron" }) Send(new DebugGive { item = it, count = 500 }, it);
            // 28 Nov (FTT-466, stale since rules 123): the lab's storehouse keeps its own stock now, one kind and at most 60, so a belt of coal
            // filled it (coal stuck at 262) and the iron joining the same belt was refused for good (it takes only the kind it holds). The scene
            // is about belts, not stores: the lines end at the Hearthfire, the goal, which takes everything and never fills.
            int store = BuildingNear(new Vector2(14f, 4f), 3f);
            Check("hearthfire", store > 0, "the lab's Hearthfire at (14, 4)");
            if (store <= 0) yield break;
            // 1. coal, start to end
            // 29 Nov (FTT-499, rules 156: a mine stands BESIDE its node, never on it): PlaceBeside asks at eight spots round the rock.
            int coalMine = -1;
            yield return PlaceBeside("mine", new Vector2(-20f, 0f), (i, p) => coalMine = i);
            Check("coal mine beside its rock", coalMine > 0, $"id {coalMine}");
            if (coalMine <= 0) yield break;
            var line = new List<Vector2>(); string why = null;
            yield return WaitFor(() => ui.TryRouteBelt(coalMine, store, line, out why) || (why != null && why != "unchecked"), 5f);
            Check("route mine to the fire", line.Count >= 2, $"{line.Count} points, {why ?? "ok"}");
            if (line.Count < 2) yield break;
            Send(new PlaceBelt { points = new List<Vector2>(line) }, "belt coal");
            int coal0 = Pile("coal");
            yield return new WaitForSeconds(25f);
            Check("coal arrives", Pile("coal") > coal0, $"coal {coal0} then {Pile("coal")}");
            // 2. iron onto the flank of the coal belt
            int ironMine = -1;
            yield return PlaceBeside("mine", new Vector2(-20f, -6f), (i, p) => ironMine = i);
            Check("iron mine beside its rock", ironMine > 0, $"id {ironMine}");
            if (ironMine <= 0) yield break;
            // A flank spot: a tile in the middle of the coal line's longest leg (not a corner: a corner is the end of a leg).
            int leg = 0; for (int i = 1; i + 1 < line.Count; i++) if ((line[i + 1] - line[i]).magnitude > (line[leg + 1] - line[leg]).magnitude) leg = i;
            var legDir = (line[leg + 1] - line[leg]).normalized; float legLen = (line[leg + 1] - line[leg]).magnitude;
            var mid = line[leg] + legDir * Mathf.Round(legLen / 2f / RenderSnapshot.TileSize) * RenderSnapshot.TileSize;
            // 16 Nov, rules 18 (sim 3964fb7, Yassine: "It's up to the player to add the junction here"): a line ending on another
            // line's flank takes that tile over and never joins; so a junction goes on the coal line first, and the iron line ends on it.
            Send(new PlaceBuilding { kind = Hollowtide.Game.CommandLog.Junction, pos = mid, byPlayer = true }, "junction on the coal line");
            int join = 0;
            yield return WaitFor(() => (join = BuildingNear(mid, 0.6f)) > 0, 5f);
            Check("junction on the coal line", join > 0, $"at ({mid.x}, {mid.y})");
            var side = new List<Vector2>(); why = null;
            if (join > 0) yield return WaitFor(() => ui.TryRouteBelt(ironMine, join, side, out why) || (why != null && why != "unchecked"), 5f);
            Check("route iron to the junction", side.Count >= 2, $"{side.Count} points to ({mid.x}, {mid.y}), {why ?? "ok"}");
            if (side.Count >= 2) Send(new PlaceBelt { points = new List<Vector2>(side) }, "belt iron");
            int iron0 = Pile("iron") + Pile("iron_ore");   // an iron deposit gives ore
            int coalAt = Pile("coal");
            yield return new WaitForSeconds(25f);
            Check("iron arrives through the junction", Pile("iron") + Pile("iron_ore") > iron0, $"iron and ore {iron0} then {Pile("iron") + Pile("iron_ore")}");
            Check("coal still arrives past it", Pile("coal") > coalAt, $"coal {coalAt} then {Pile("coal")}");
            // 3. a junction on a corner of the coal belt
            int corner = -1;
            for (int i = 1; i + 1 < line.Count && corner < 0; i++)
            {
                var a = line[i] - line[i - 1]; var b = line[i + 1] - line[i];
                if (Mathf.Abs(a.x * b.y - a.y * b.x) > 0.01f) corner = i;
            }
            if (corner > 0)
            {
                Send(new PlaceBuilding { kind = "belt_junction", pos = line[corner], byPlayer = true }, "junction on the corner");
                int coal1 = Pile("coal");
                yield return new WaitForSeconds(20f);
                Check("coal through the junction", Pile("coal") > coal1, $"junction at ({line[corner].x}, {line[corner].y}): coal {coal1} then {Pile("coal")}");
            }
            else Debug.Log($"parade {scene}: the coal route has no corner, the junction step is skipped");
            // 4. the first part of the coal belt drawn again over itself
            var again = line.GetRange(0, Mathf.Min(4, line.Count));
            string answer = null;
            // Drawn by hand (pressedOn and releasedOn set: 0, open ground): only a hand drawn line replaces the belt it runs along
            // (sim ed28461); a scripted one keeps the 12 Nov rule and answers belt_crossing.
            ui.Send(new PlaceBelt { points = again, pressedOn = 0, releasedOn = 0 }, r => answer = r.ok ? "ok" : r.reason);
            yield return WaitFor(() => answer != null, 5f);
            int coal2 = Pile("coal");
            yield return new WaitForSeconds(20f);
            // Since rules level 8 (his case 21, sim acfaa2f) a line replaces belt tiles only where he pressed on that belt, so a redraw from open
            // ground may be refused belt_crossing. Either answer is right; what must hold is that the belt still carries coal.
            // 29 Nov (FTT-466): the redraw runs over the whole 3 point line, and the two junctions steps 2 and 3 put on it are on that way: a line
            // never crosses a junction tile (no_cross), the third right answer. The belt must still carry coal.
            Check("belt drawn over itself", (answer == "ok" || answer == "belt_crossing" || answer == "no_cross") && Pile("coal") > coal2, $"answer {answer ?? "none"}, coal {coal2} then {Pile("coal")}");
        }

        int BuildingNear(Vector2 at, float within)
        {
            var c = Cur;
            for (int i = 0; i < c.BuildingCount; i++)
                if (Mathf.Abs(c.BuildingX[i] - at.x) < within && Mathf.Abs(c.BuildingY[i] - at.y) < within) return c.BuildingId[i];
            return 0;
        }
    }
}
