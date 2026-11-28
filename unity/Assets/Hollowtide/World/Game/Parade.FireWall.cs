using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "firewall" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_firewall = Scene("firewall", "maps/test-flat-arena", "proof", "front", "-", p => p.FireWallScene());

        IEnumerator FireWallScene()
        {
            // 18 Nov, sim's layout (ArcherOrderTests, ring 16): a building or unit in range comes before any wall and archers shoot over
            // walls, so the wall is shot only when it is on their road and nothing better is in range. A closed palisade square round the
            // hearth, 16 m out on every side, nothing built near it; night; a bone archer 30 m north. It stops about 10 m from the north
            // side and looses a fire arrow every 5 s at the piece on its road, which burns.
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/firewall" : "../../../../Logs/firewall");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugGive { item = "wood", count = 900 }, "wood");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var c0 = new Vector2(hx - 16f, hy - 16f); var c1 = new Vector2(hx + 16f, hy - 16f); var c2 = new Vector2(hx + 16f, hy + 16f); var c3 = new Vector2(hx - 16f, hy + 16f);
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = c0, to = c0, points = new List<Vector2> { c0, c1, c2, c3, c0 } }, r => wallWhy = r.ok ? "ok" : r.reason);
            for (int f = 0; f < 120 && wallWhy == null; f++) yield return null;
            yield return new WaitForSeconds(5f);   // the wall rises
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Spawn("bone_archer", hx, hy + 30f, 1, 1f);
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 20f), 16f); }
            runner.SetSpeed(1);
            var wg = WorldGame.Current; int fire0 = wg.FireArrowsAtWalls; bool burning = false; int pictures = 0; float next = 0f;
            for (float t0 = Time.time; Time.time - t0 < 45f && !(burning && wg.FireArrowsAtWalls > fire0 && pictures >= 2); )
            {
                yield return null;
                var c = Cur;
                bool now = false;
                for (int i = 0; c != null && i < c.BurnCount; i++) if (c.BurnThing[i] == 0) now = true;
                burning |= now;
                bool arrowUp = wg.EnemyArrowsFlying > 0 && wg.FireArrowsAtWalls > fire0;
                if ((now || arrowUp) && Time.time >= next && pictures < 3) { Photo(System.IO.Path.Combine(dir, $"{pictures + 1}-fire-arrow-wall-{(now ? "burning" : "arrow")}.png")); pictures++; next = Time.time + 1f; }
            }
            Check("a fire arrow is drawn at the wooden wall and the wall burns", wallWhy == "ok" && wg.FireArrowsAtWalls > fire0 && burning,
                  $"ring {wallWhy}, fire arrows at walls drawn {wg.FireArrowsAtWalls - fire0}, a wall piece burning {burning}, {pictures} pictures in {dir}");
        }
    }
}
