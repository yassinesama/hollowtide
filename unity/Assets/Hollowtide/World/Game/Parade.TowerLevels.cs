using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "towerlevels" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_towerlevels = Scene("towerlevels", "maps/test-flat-arena", "proof", "front", "-", p => p.TowerLevelsScene());

        // 18 Nov (feel cf2dc17c and 46e8e0b2): a level 2 (stone) and a level 3 (iron) arrow tower and ballista side by side, fed and
        // shooting at runners; pictured mid shot with their loaded ammo part and missiles visible. Runs once, then in FULL.
        IEnumerator TowerLevelsScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/towerlevels" : "../../../../Logs/towerlevels");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) rig.Locked = false;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "block", "plank", "iron" }) Send(new DebugGive { item = it, count = 900 }, it);
            float hx = Cur.HearthX, hy = Cur.HearthY;
            // 20 Nov: the volley tower stands in for the arrow tower here: the arrow tower's ladder is its one plank tier since 19 Nov
            // (no stone or iron step), so "arrow tower level 3" could never be reached and this check had been red since.
            var spots = new (string kind, Vector2 at, int level)[] { ("volley_tower", new Vector2(Mathf.Round(hx - 6f), Mathf.Round(hy + 8f)), 2), ("volley_tower", new Vector2(Mathf.Round(hx - 2f), Mathf.Round(hy + 8f)), 3),
                                                                     ("ballista_mast", new Vector2(Mathf.Round(hx + 2f), Mathf.Round(hy + 8f)), 2), ("ballista_mast", new Vector2(Mathf.Round(hx + 6f), Mathf.Round(hy + 8f)), 3) };
            foreach (var sp in spots) Send(new PlaceBuilding { kind = sp.kind, pos = sp.at, byPlayer = true }, sp.kind);
            yield return new WaitForSeconds(6f);
            var ids = new int[spots.Length];
            for (int n = 0; n < spots.Length; n++) foreach (var b in ui.State.buildings) if (b.kind == spots[n].kind && Vector2.Distance(b.pos, spots[n].at) < 1.5f) ids[n] = b.id;
            for (int up = 1; up <= 2; up++)
            {
                for (int n = 0; n < spots.Length; n++) if (ids[n] != 0 && spots[n].level > up) Send(new UpgradeBuilding { id = ids[n] }, $"up {spots[n].kind}");
                yield return new WaitForSeconds(6f);
            }
            Send(new DebugFillHoppers(), "fill");
            var levels = new List<string>();
            for (int n = 0; n < spots.Length; n++) foreach (var b in ui.State.buildings) if (b.id == ids[n]) levels.Add($"{b.kind} level {b.level}");
            Spawn("runner", hx, hy + 24f, 8, 1f);
            if (rig != null) { rig.Yaw = 0f; rig.Jump(WorldKit.ToWorld(hx, hy + 10f), 13f); }
            var wg = WorldGame.Current; int pictures = 0; float next = 0f;
            for (float t0 = Time.time; Time.time - t0 < 20f && pictures < 3; )
            {
                yield return null;
                var c = Cur; bool flying = false;
                for (int i = 0; c != null && i < c.ProjectileCount; i++) flying = true;
                if (flying && Time.time >= next) { Photo(System.IO.Path.Combine(dir, $"{pictures + 1}-level-2-and-3-towers-shooting.png")); pictures++; next = Time.time + 0.7f; }
            }
            Check("level 2 and 3 towers are drawn shooting with their ammo shown", levels.Count == 4 && levels.Contains("volley_tower level 2") && levels.Contains("volley_tower level 3") && levels.Contains("ballista_mast level 2") && levels.Contains("ballista_mast level 3") && pictures > 0 && wg.AmmoPartsShown >= 4,
                  $"{string.Join(", ", levels)}; ammo parts shown on {wg.AmmoPartsShown} towers; {pictures} pictures in {dir}");
        }
    }
}
