using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "beltruin" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_beltruin = Scene("beltruin", "maps/test-flat-arena", "proof", "-", "150", p => p.BeltRuinScene());  // 26 Nov (FTT-316): destroyed belt pieces drawn as ruins in their shapes, then rebuilt

        // FTT-316 (26 Nov, rules 142: a destroyed belt piece stays as a ruin): a belt with a turn, and a second belt crossing it over a bridge.
        // A straight piece, the turn and the bridge piece are destroyed: each is drawn in place as a broken piece in its own shape (the
        // snapshot's Gap rows), four sides; then all are rebuilt in one go (RebuildAll over the ruins' ids) and the belt is whole again.
        IEnumerator BeltRuinScene()
        {
            string dir = ShotDir("beltruin");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 800 }, it);
            yield return new WaitForSeconds(0.5f);
            float bx = Mathf.Round(Cur.HearthX) - 4f, by = Mathf.Round(Cur.HearthY) + 14f;
            Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(new Vector2(bx, by)), RealSim.SnapTile(new Vector2(bx + 8f, by)), RealSim.SnapTile(new Vector2(bx + 8f, by + 6f)) } }, "belt with a turn");
            yield return new WaitForSeconds(2f);
            Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(new Vector2(bx + 4f, by - 3f)), RealSim.SnapTile(new Vector2(bx + 4f, by + 3f)) } }, "crossing belt");
            yield return new WaitForSeconds(5f);
            int TileAt(Vector2 p) { int best = -1; float d = 0.9f; for (int i = 0; i < Cur.BeltCount; i++) { float dd = (new Vector2(Cur.BeltPosX[i], Cur.BeltPosY[i]) - p).magnitude; if (dd < d) { d = dd; best = i; } } return best; }
            int straight = TileAt(RealSim.SnapTile(new Vector2(bx + 2f, by))), turn = TileAt(RealSim.SnapTile(new Vector2(bx + 8f, by))), bridge = -1;
            for (int i = 0; i < Cur.BeltCount; i++) if (Cur.BeltBridge[i]) { bridge = i; break; }
            Check("the line has a straight piece, a turn and a bridge piece", straight >= 0 && turn >= 0 && bridge >= 0, $"straight {straight}, turn {turn}, bridge {bridge}, {Cur.BeltCount} pieces");
            if (straight < 0 || turn < 0 || bridge < 0) yield break;
            int piecesBefore = Cur.BeltCount;
            foreach (int t in new[] { straight, turn, bridge })
            {
                int id = Cur.BeltId[t];
                runner.Ask(() => runner.Sim is RealSim real ? real.DebugHit(id, 1e6f) : "no sim", _ => { });
                yield return new WaitForSeconds(0.3f);
            }
            yield return WaitFor(() => Cur.GapCount >= 3 && BeltRenderer.RuinsDrawn >= 3, 10f);
            Check("three ruins are listed and drawn in place", Cur.GapCount == 3 && BeltRenderer.RuinsDrawn == 3, $"rules {Cur.GapCount} ruins, drawn {BeltRenderer.RuinsDrawn}");
            var mid = WorldKit.ToWorld(bx + 5f, by, 0.3f);
            yield return PhotoAround(dir, "1-ruins", mid, 14f);
            var ids = new List<int>(); for (int i = 0; i < Cur.GapCount; i++) ids.Add(Cur.GapId[i]);
            Send(new RebuildAll { ids = ids }, "rebuild all");
            yield return WaitFor(() => Cur.GapCount == 0, 20f);
            yield return new WaitForSeconds(3f);
            Check("rebuilt in one go: no ruin left and the belt is whole", Cur.GapCount == 0 && BeltRenderer.RuinsDrawn == 0 && Cur.BeltCount >= piecesBefore, $"rules {Cur.GapCount} ruins, drawn {BeltRenderer.RuinsDrawn}, pieces {Cur.BeltCount} of {piecesBefore}");
            yield return PhotoAround(dir, "2-rebuilt", mid, 14f);
        }
    }
}
