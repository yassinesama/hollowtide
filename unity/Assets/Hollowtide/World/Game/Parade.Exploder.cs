using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "exploder" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_exploder = Scene("exploder", "maps/test-flat-arena", "proof", "-", "-", p => p.ExploderScene());

        // 19 Nov (sim rules 54, feel b11895b2): exploders running at a palisade on flat ground; pictured running (TNT on the body), at
        // the fuse (the laugh) and at the blast; fuses and blasts counted from the game's events.
        IEnumerator ExploderScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/exploder" : "../../../../Logs/exploder");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            Send(new DebugGive { item = "wood", count = 900 }, "wood");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            string wallWhy = null;
            ui.Send(new PlaceWall { kind = "palisade", from = new Vector2(hx - 6f, hy - 8f), to = new Vector2(hx + 6f, hy - 8f) }, r => wallWhy = r.ok ? "ok" : r.reason);
            yield return new WaitForSeconds(4f);
            int fuses = WorldGame.ExploderFuses, blasts = WorldGame.ExploderBlasts;
            if (rig != null) { rig.Locked = false; rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy - 12f), 16f); }
            // 01:15 run: by day the three stood still 5 m short of the wall (day monsters roam); at night they march.
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return new WaitForSeconds(0.5f);
            Spawn("exploder", hx - 1f, hy - 16f, 3, 1f);
            yield return WaitFor(() => WorldGame.Current.ExplodersDrawn > 0, 5f);
            bool drawnAny = WorldGame.Current.ExplodersDrawn > 0;
            yield return new WaitForSeconds(1.5f);
            Photo(System.IO.Path.Combine(dir, "1-running-with-its-tnt.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return WaitFor(() => WorldGame.ExploderFuses > fuses, 60f);
            // design: one mid laugh, close enough to see the head thrown back (the 01:38 picture was too far to tell).
            if (rig != null) { rig.Yaw = 90f; rig.Jump(WorldKit.ToWorld(hx, hy - 9f), 6f); }   // from the side: the head-back reads
            yield return new WaitForSeconds(0.3f);
            Photo(System.IO.Path.Combine(dir, "2-the-laugh.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return WaitFor(() => WorldGame.ExploderBlasts > blasts, 5f);
            yield return new WaitForSeconds(0.1f);
            Photo(System.IO.Path.Combine(dir, "3-the-blast.png"));
            yield return new WaitForEndOfFrame(); yield return null;
            yield return new WaitForSeconds(5f);
            Check("exploders run with their TNT, laugh at the wall and blow up", wallWhy == "ok" && WorldGame.ExploderFuses > fuses && WorldGame.ExploderBlasts > blasts,
                  (wallWhy != "ok" ? "SETUP FAILED: the wall was refused (" + wallWhy + "); " : drawnAny ? "" : "SETUP FAILED: no exploder was drawn (spawn refused or no exploder row); ")
                  + $"wall {wallWhy ?? "no answer"}; {WorldGame.ExploderFuses - fuses} fuses lit, {WorldGame.ExploderBlasts - blasts} blasts");
        }
    }
}
