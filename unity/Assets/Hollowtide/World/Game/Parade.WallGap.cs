using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "wallgap" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_wallgap = Scene("wallgap", "maps/test-flat-arena", "proof", "-", "150", p => p.WallGapScene());  // 26 Nov (FTT-292): red marks on the holes of a wall line, none once built over

        // FTT-292 (26 Nov, his "there was a hole in my wall I could not see with my eyes"): a wall line with a one tile gap and another with a
        // diagonal gap (two ends meeting across a corner), as the rules list them (WallGapCount). Each is marked in red from the normal
        // camera height, four sides; then both are built over and no mark is left. Walls stand on whole metre edges (a tile is 1 m).
        IEnumerator WallGapScene()
        {
            string dir = ShotDir("wallgap");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 800 }, it);
            yield return new WaitForSeconds(0.5f);
            float bx = Mathf.Round(Cur.HearthX) - 6f, by = Mathf.Round(Cur.HearthY) + 14f;
            void Wall(float x0, float y0, float x1, float y1) => Send(new PlaceWall { kind = "stone", from = new Vector2(x0, y0), to = new Vector2(x1, y1) }, "wall");
            Wall(bx, by, bx + 5f, by);              // a straight line east, then one tile open, then it goes on
            Wall(bx + 6f, by, bx + 12f, by);
            Wall(bx, by + 6f, bx + 5f, by + 6f);    // a second line: it ends at a corner, and a wall runs north from the corner past it
            Wall(bx + 6f, by + 7f, bx + 6f, by + 13f);
            yield return new WaitForSeconds(4f);
            var wg = WorldGame.Current;
            yield return WaitFor(() => Cur.WallGapCount >= 2 && wg.WallGapMarksDrawn >= 2, 10f);
            Check("the rules list both holes and the world marks both", Cur.WallGapCount == 2 && wg.WallGapMarksDrawn == 2, $"rules {Cur.WallGapCount} holes, marked {wg.WallGapMarksDrawn}");
            var straight = WorldKit.ToWorld(bx + 5.5f, by, 0.5f); var corner = WorldKit.ToWorld(bx + 5.5f, by + 6.5f, 0.5f);
            yield return PhotoAround(dir, "1-straight-gap", straight, 16f);
            yield return PhotoAround(dir, "2-diagonal-gap", corner, 16f);
            Wall(bx + 5f, by, bx + 6f, by);                                         // the straight gap built over
            Wall(bx + 5f, by + 6f, bx + 6f, by + 6f); Wall(bx + 6f, by + 6f, bx + 6f, by + 7f);   // the diagonal gap built over
            yield return new WaitForSeconds(4f);
            yield return WaitFor(() => Cur.WallGapCount == 0 && wg.WallGapMarksDrawn == 0, 10f);
            Check("built over, no hole and no mark is left", Cur.WallGapCount == 0 && wg.WallGapMarksDrawn == 0, $"rules {Cur.WallGapCount} holes, marked {wg.WallGapMarksDrawn}");
            yield return PhotoAround(dir, "3-straight-closed", straight, 16f);
            yield return PhotoAround(dir, "4-diagonal-closed", corner, 16f);
        }
    }
}
