using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "bluearrow" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_bluearrow = Scene("bluearrow", "maps/abbey", "-", "-", "-", p => p.BlueArrowScene());  // 23 Nov: sends blue archers (first does not) and has gatherable pines

        // 18 Nov (sim 86b6817a, rules 33: wooden walls take the fire arrow and burn): a palisade, bone archers beyond it; a fire arrow
        // drawn flying at the wall and the wall piece drawn burning (the burning list feel draws from). Pictured. Runs once in the pass
        // that adds it, then in FULL.
        // 23 Nov (Yassine on the 19:08 build, card blue-archer-shots): the blue archers' shot "should be small", and the black and white
        // spiky thing beside them was a gatherable pine drawn with white needles. On the abbey at night (it sends blue archers; the
        // first map does not, its spawn said unknown_kind on the 19:25 run): the pine nearest the fire
        // from four sides (its needles green), then one blue archer shooting a palisade in its road, paused as its arrow flies, from
        // four sides; the arrow is drawn at the archer's size share.
        IEnumerator BlueArrowScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugGive { item = "wood", count = 900 }, "wood");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            string dir = ShotDir("bluearrow");
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            var wg = WorldGame.Current;
            // The pine: its needles take the summer leaf green, and the one nearest the fire is pictured.
            var needles = LeafyStamp.Pine(3.8f).ColourOf("_leaves");
            bool green = Mathf.Abs(needles.r - LeafyStamp.Green.r) < 0.02f && Mathf.Abs(needles.g - LeafyStamp.Green.g) < 0.02f && Mathf.Abs(needles.b - LeafyStamp.Green.b) < 0.02f;
            Check("a gatherable pine's needles are drawn leaf green, not white", green, $"needles {needles}, leaf green {LeafyStamp.Green}");
            // The game's own pine test (WorldGame.IsPine), the one the drawing uses. 19:34 run: the map named 16 pines and the test
            // found none: the map's tree list was keyed by the map's node names and the drawing's nodes by number (sim ad819bf4 fixed it).
            int pines = 0; foreach (var nd in runner.Map.Nodes) if (nd.Tree == "pine") pines++;
            Vector2? pine = null; float best = float.MaxValue;
            foreach (var nd in runner.Map.Nodes)
            {
                if (nd.Kind == null || !LookTable.NodeIs(nd.Kind, "trees") || !WorldGame.IsPine(nd.SimId)) continue;
                float d = (nd.X - Cur.HearthX) * (nd.X - Cur.HearthX) + (nd.Y - Cur.HearthY) * (nd.Y - Cur.HearthY);
                if (d < best) { best = d; pine = new Vector2(nd.X, nd.Y); }
            }
            Check("the map has a gatherable pine", pine.HasValue, pine.HasValue ? $"nearest at {pine.Value}, {Mathf.Sqrt(best):0} m from the fire" : $"none ({pines} nodes the map names pine)");
            yield return new WaitForSeconds(1f);
            if (pine.HasValue) yield return PhotoAround(dir, "pine", WorldKit.ToWorld(pine.Value.x, pine.Value.y) + Vector3.up * 1.8f, 9f);
            // The archer: on the side of the fire with the fewest trees within 30 m (19:34: east of the abbey's fire is forest and hid
            // the shot), a palisade across its road 12 m out, the archer 24 m out; the pictures are taken round the arrow in flight.
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var way = new Vector2(1f, 0f); int fewest = int.MaxValue;
            foreach (var w in new[] { new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) })
            {
                int trees = 0;
                foreach (var nd in runner.Map.Nodes)
                {
                    if (nd.Kind == null || !LookTable.NodeIs(nd.Kind, "trees")) continue;
                    float along = (nd.X - hx) * w.x + (nd.Y - hy) * w.y, off = Mathf.Abs((nd.X - hx) * w.y - (nd.Y - hy) * w.x);
                    if (along > 6f && along < 30f && off < 8f) trees++;
                }
                if (trees < fewest) { fewest = trees; way = w; }
            }
            var side = new Vector2(-way.y, way.x);
            var w0 = new Vector2(hx, hy) + way * 12f - side * 5f; var w1 = new Vector2(hx, hy) + way * 12f + side * 5f;
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = w0, to = w1, points = new List<Vector2> { w0, w1 } }, r => wallWhy = r.ok ? "ok" : r.reason);
            for (int f = 0; f < 120 && wallWhy == null; f++) yield return null;
            yield return new WaitForSeconds(5f);   // the wall rises
            var archerAt = new Vector2(hx, hy) + way * 24f;
            Spawn("bone_archer_blue", archerAt.x, archerAt.y, 1, 1f);
            var rig = wg.Rig;
            var mid = new Vector2(hx, hy) + way * 17f;
            if (rig != null) { rig.Locked = false; rig.Jump(WorldKit.ToWorld(mid.x, mid.y), 12f); }
            int loosed0 = wg.EnemyArrowsLoosed;
            yield return WaitFor(() => wg.EnemyArrowsLoosed > loosed0 && wg.EnemyArrowsFlying > 0, 40f);
            bool shot = wg.EnemyArrowsLoosed > loosed0 && wg.EnemyArrowsFlying > 0;
            float size = wg.LastEnemyArrowSize, share = LookTable.SizeShare("bone_archer_blue");
            Check("the blue archer shoots the wall in its road", wallWhy == "ok" && shot, $"side {way} with {fewest} trees, wall {wallWhy}, arrows loosed {wg.EnemyArrowsLoosed - loosed0}");
            Check("its arrow is drawn at the archer's size share", shot && share < 0.95f && Mathf.Abs(size - share) < 0.01f, $"arrow size {size:0.00}, blue archer's share {share:0.00}");
            if (shot) { Pause(); for (int f = 0; f < 3; f++) { FrameCap.Stir(); yield return null; } yield return PhotoAround(dir, "arrow", wg.LastEnemyArrowAt, 5f); }
        }
    }
}
