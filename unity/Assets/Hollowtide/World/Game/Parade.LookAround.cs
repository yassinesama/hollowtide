using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "lookaround" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_lookaround = Scene("lookaround", "maps/abbey", "proof", "-", "-", p => p.LookAroundScene());

        // lookaround -map maps/abbey (19 Nov, Yassine: no decor pines, no small rocks): his camera on the monsters' road, a mountain foot and
        // the new west ground, revealed, by day, for the eye.
        IEnumerator LookAroundScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/lookaround" : "../../../../Logs/lookaround");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugKillAllEnemies(), "clear");
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Check("the look around pictures", false, "no camera"); yield break; }
            CameraRig.NoInput = true; rig.Locked = false;
            var map = runner.Map; var hero = new Vector2(Cur.HeroX, Cur.HeroY);
            Vector2 road = hero + new Vector2(0f, -20f);
            if (Cur.Roads != null && Cur.Roads.Count > 0 && Cur.Roads[0].Count > 2) { var r = Cur.Roads[0]; var q = r[r.Count / 2]; road = new Vector2(q.x, q.y); }
            Vector2 foot = hero; float bd = 1e9f;
            for (int y = 0; y < map.GridHeight; y++) for (int x = 0; x < map.GridWidth; x++)
            {
                int i = y * map.GridWidth + x; if (map.GridTerrain[i] != 3) continue;
                var c = new Vector2(map.GridOriginX + (x + 0.5f) * map.GridCell, map.GridOriginY + (y + 0.5f) * map.GridCell);
                float d = (c - hero).sqrMagnitude; if (d > 144f && d < bd) { bd = d; foot = c; }
            }
            Vector2 west = default; int nw = 0;
            for (int y = 0; y < map.GridHeight; y++) for (int x = 0; x < map.GridWidth; x++)
            {
                int i = y * map.GridWidth + x; if (map.GridLevel[i] == 0 || map.GridRamp[i]) continue;
                var c = new Vector2(map.GridOriginX + (x + 0.5f) * map.GridCell, map.GridOriginY + (y + 0.5f) * map.GridCell);
                if (c.x < Cur.HearthX) { west += c; nw++; }
            }
            if (nw > 0) west /= nw;
            yield return new WaitForSeconds(1.5f);
            // A plateau rim close: the first raised cell next to low open ground nearest the hero.
            Vector2 rim = west; float rd = 1e9f;
            for (int y = 1; y < map.GridHeight - 1; y++) for (int x = 1; x < map.GridWidth - 1; x++)
            {
                int i = y * map.GridWidth + x; if (map.GridLevel[i] == 0 || map.GridRamp[i]) continue;
                bool edge = map.GridLevel[i - 1] == 0 || map.GridLevel[i + 1] == 0 || map.GridLevel[i - map.GridWidth] == 0 || map.GridLevel[i + map.GridWidth] == 0;
                if (!edge) continue;
                if (map.GridTerrain[i] == 4 || map.GridTerrain[i - 1] == 4 || map.GridTerrain[i + 1] == 4 || map.GridTerrain[i - map.GridWidth] == 4 || map.GridTerrain[i + map.GridWidth] == 4) continue;   // a bare rim, not a wooded one
                var c = new Vector2(map.GridOriginX + (x + 0.5f) * map.GridCell, map.GridOriginY + (y + 0.5f) * map.GridCell); float d = (c - hero).sqrMagnitude; if (d < rd) { rd = d; rim = c; }
            }
            foreach (var (name, at) in new[] { ("1-the-road", road), ("2-a-mountain-foot", foot), ("3-the-west-ground", west), ("4-a-plateau-rim-close", rim) })
            {
                rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(at.x, at.y), name.Contains("close") ? 10f : 30f);
                for (int f = 0; f < 30; f++) yield return null;
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
            }
            Check("every terrain surface wears the ground's picture or its own colour (no stray palette slabs)", WorldGame.WrongPaint.Count == 0, WorldGame.WrongPaint.Count == 0 ? "none" : string.Join(", ", WorldGame.WrongPaint));
            // 19 Nov (Yassine, twice: no small rocks, no firs): what is drawn, not what the map lists.
            Check("no small rock and no decorative fir is drawn", WorldGame.SmallRocksDrawn == 0 && PropLayer.DecorPinesDrawn == 0, $"{WorldGame.SmallRocksDrawn} rocks under 4 m across, {PropLayer.DecorPinesDrawn} decor pines drawn ({PropLayer.DecorPinesSkipped} listed by the map, left out)");
            Check("the look around pictures are taken", true, "road, mountain foot, west ground (judged by eye)");
        }
    }
}
