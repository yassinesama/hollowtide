using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "machinebelt" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_machinebelt = Scene("machinebelt", "maps/test-flat-arena", "proof", "-", "200", p => p.MachineBeltScene());  // 26 Nov (FTT-320): belt ends tilt up to the bed of a machine and down from its out end

        // FTT-320 (26 Nov, his "a piece rides in and out with no hop"): a sawmill and a fletcher, each with a belt into its mouth and a belt out
        // of its out end. The belt piece before each mouth is drawn tilted up to the bed (0.5 m, the belt is 0.24), and the one after its out end
        // tilted down; their slope is the bed's rise over one tile. Four sides at each machine. The items ride the same slope (the same lift).
        IEnumerator MachineBeltScene()
        {
            string dir = ShotDir("machinebelt");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            ScenePrepare();
            yield return new WaitForSeconds(0.5f);
            var b0 = new Vector2(Mathf.Round(Cur.HearthX) - 8f, Mathf.Round(Cur.HearthY) + 14f);
            int sawId = -1; Vector2 saw = default;
            yield return StandBuilding("sawmill", b0 + new Vector2(8f, 0f), 270, (i, p) => { sawId = i; saw = p; });
            int fId = -1; Vector2 f = default;
            yield return StandBuilding("combiner", b0 + new Vector2(8f, 10f), 0, (i, p) => { fId = i; f = p; });
            Check("both machines stand", sawId >= 0 && fId >= 0, $"sawmill {sawId}, fletcher {fId}");
            if (sawId < 0 || fId < 0) yield break;
            yield return FeedFrom("wood", b0, OutsideEdge(saw, 3));
            Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(OutsideEdge(saw, 1)), RealSim.SnapTile(OutsideEdge(saw, 1, 3f)) } }, "sawmill out belt");
            yield return FeedFrom("wood", f + new Vector2(-9f, 0f), OutsideEdge(f, 3));
            Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(OutsideEdge(f, 2)), RealSim.SnapTile(OutsideEdge(f, 2, 3f)) } }, "fletcher out belt");
            yield return new WaitForSeconds(3f);
            var belts = Object.FindFirstObjectByType<BeltRenderer>();
            Check("belt pieces are tilted at the machines' ends", belts != null && belts.TiltedPieces >= 4, $"{(belts != null ? belts.TiltedPieces : -1)} tilted pieces (2 per machine wanted)");
            float want = (0.5f - BeltRenderer.Top) / (0.98f * 1.5f);   // the piece is 1 m and 0.5 m of reach longer (row word bedReach)
            bool allRight = belts != null && belts.TiltSlopes.Count > 0 && belts.TiltSlopes.TrueForAll(sl => Mathf.Abs(Mathf.Abs(sl) - want) < 0.03f);
            Check("each tilted piece rises the bed's height over one tile", allRight, belts == null ? "no belt renderer" : $"slopes {string.Join(", ", belts.TiltSlopes.ConvertAll(sl => sl.ToString("0.00")))}, wanted about {want:0.00}");
            // The machines' own bed parts (model nodes named *_bed_tread) must wear the belt tread, never the colour palette (build 3: magenta and a checker).
            int beds = 0, onPalette = 0; var palette = Oak.Palette();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.name.EndsWith("_bed_tread")) { beds++; if (r.sharedMaterial == palette) onPalette++; }
            Check("the machines' bed parts wear the belt tread, not the palette", beds >= 2 && onPalette == 0, $"{beds} bed parts, {onPalette} on the palette");
            yield return PhotoAround(dir, "1-sawmill-ends", WorldKit.ToWorld(saw.x, saw.y, 0.4f), 8f);
            yield return PhotoAround(dir, "2-fletcher-ends", WorldKit.ToWorld(f.x, f.y, 0.4f), 8f);
        }
    }
}
