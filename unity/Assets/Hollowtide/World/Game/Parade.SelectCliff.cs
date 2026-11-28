using System.Collections;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-374 (his shot of 27 Nov: "the green line under the turret, I told you to stay at the height of the base of the turret, not down the canyon"):
    // a tower stands at a cliff edge, is selected, and the selection square must lie at the tower's base height on all four sides, not on the
    // canyon floor under its outer corner. The height read is what the ui really drew (Ghost.ShownSquareLow and High), never worked out here.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_selectcliff = Scene("selectcliff", "maps/test-cliff-ramp", "-", "-", "-", p => p.SelectCliffScene());

        IEnumerator SelectCliffScene()
        {
            string dir = ShotDir("selectcliff");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = item, count = 300 }, "give");
            // The spot is found from the rules' own heights: the nearest place along x = 8 where the footprint stands on the top (the highest ground under it)
            // and the ground just outside its south side is at least a metre lower, the canyon of his shot.
            const float half = 1.5f;
            Vector2 spot = default; float footH = 0f, dropH = 0f; bool found = false;
            for (float y = 4f; y >= -2f && !found; y -= 0.25f)
            {
                float foot = Ground.Footprint(8f, y, half), low = Ground.At(8f, y - half - 0.3f);
                if (foot - low >= 1f) { spot = new Vector2(8f, y); footH = foot; dropH = low; found = true; }
            }
            Check("a cliff edge is found for the tower", found, found ? $"tower at ({spot.x:0.0}, {spot.y:0.0}), base {footH:0.00} m, ground outside its south side {dropH:0.00} m" : "no spot with a drop of a metre on this map");
            if (!found) yield break;
            int id = -1; Vector2 at = default;
            yield return StandBuilding("arrow_tower", spot, 0, (i, p) => { id = i; at = p; });
            Check("the tower stands at the cliff edge", id >= 0, $"id {id}");
            if (id < 0) yield break;
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var marksField = typeof(HollowtideUI).GetField("marks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);   // test only: read, not written
            var marks = marksField?.GetValue(hud) as Ghost;
            if (hud == null || marks == null) { Check("the selection square is read", false, "no HollowtideUI or no marks ghost"); yield break; }
            hud.Select(id);
            for (int f = 0; f < 12; f++) { FrameCap.Stir(); yield return null; }
            float want = Ghost.FootHeight(at, half);
            Check("a square is drawn round the selected tower", marks.ShownSquares >= 4, $"{marks.ShownSquares} square pieces drawn");
            Check("every corner of the selection square is at the tower's base height", marks.ShownSquares >= 4 && marks.ShownSquareHigh - marks.ShownSquareLow < 0.02f && Mathf.Abs(marks.ShownSquareLow - want) < 0.1f,
                  $"square pieces from {marks.ShownSquareLow:0.00} to {marks.ShownSquareHigh:0.00} m, the tower's base is {want:0.00} m, the ground outside its south side {dropH:0.00} m");
            // ToWorld already adds the ground height under the tower (its plateau), so the middle of the picture is the tower itself, and the south and north sides look square at the cliff edge.
            yield return PhotoAround(dir, "1-selected", WorldKit.ToWorld(at.x, at.y, 0.6f), 8f, 35f);
        }
    }
}
