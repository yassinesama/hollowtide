using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "towersight" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_towersight = Scene("towersight", "maps/test-flat-arena", "proof", "-", "-", p => p.TowerSightScene());

        // towersight (21 Nov; first asked as "towers shoot over walls", then his call: tower heights are fixed and shots pass through
        // walls, so it is now a picture and a record): every tower kind on the bar (the catalog's tower rows, no name list) in a row 3 m behind an ironbound wall, the
        // tallest wall, runners piled at its far side; each tower's shots are seen where they are first drawn (their muzzle, or the start
        // of their path), logged against the wall's drawn top. Each tower pictured from four sides beside the wall.
        IEnumerator TowerSightScene()
        {
            // parade limit: 240 (the towers rise, 20 s of shooting, a picture each)
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/towersight" : "../../../../Logs/towersight");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null && ui.Catalog != null, 30f);
            var rig = WorldGame.Current.Rig;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            var kinds = new List<string>(); var items = new HashSet<string> { "wood", "plank", "stone", "block", "iron" };
            foreach (var r in ui.Catalog.rows) if (r.isTower && r.mode == PlaceMode.Point) { kinds.Add(r.kind); foreach (var it in r.cost.Keys) items.Add(it); }
            foreach (var it in items) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY), wallY = hy - 10f;
            string wallSaid = null;
            ui.Send(new PlaceWall { kind = "reinforced", from = new Vector2(hx - 18f, wallY), to = new Vector2(hx + 18f, wallY) }, r => wallSaid = r.ok ? "ok" : r.reason);
            for (float t0 = Time.realtimeSinceStartup; wallSaid == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
            var placedAt = new Dictionary<string, Vector2>(); string refused = "";
            for (int i = 0; i < kinds.Count; i++)
            {
                var at = RealSim.SnapBuilding(new Vector2(hx - 15f + i * 4.5f, wallY + 3.5f), 2f);
                string said = null;
                ui.Send(new PlaceBuilding { kind = kinds[i], pos = at, byPlayer = true }, r => said = r.ok ? "ok" : r.reason);
                for (float t0 = Time.realtimeSinceStartup; said == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                if (said == "ok") placedAt[kinds[i]] = at; else refused += $"{kinds[i]} ({said}); ";
            }
            ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
            yield return new WaitForSeconds(12f);   // they rise
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            Send(new DebugFillHoppers(), "fill hoppers");
            Spawn("runner", hx - 6f, wallY - 6f, 30, 1f);
            Spawn("runner", hx + 6f, wallY - 6f, 30, 1f);
            Spawn("husk", hx, wallY - 8f, 6, 1f);
            Spawn("runner", hx + 12f, wallY - 3f, 20, 1f);   // close to the wall too: a tower with a short reach (the tesla) has a target
            var starts = new List<Vector3>();
            System.Action<int, bool, Vector3, Vector3, float> launch = (source, has, tip, pos, done) => starts.Add(has ? tip : pos);
            ProjectileRenderer.Launched += launch;
            for (int refill = 0; refill < 7; refill++) { Send(new DebugFillHoppers(), "fill hoppers"); yield return new WaitForSeconds(3f); }   // 21 s of shooting, fed every 3 s
            ProjectileRenderer.Launched -= launch;
            var (_, wallDrawn) = WallRenderer.TopOf("reinforced");
            float wallTop = Ground.At(hx, wallY) + wallDrawn;
            string line = ""; int low = 0, silent = 0;
            foreach (var kv in placedAt)
            {
                float lowest = float.MaxValue; int n = 0;
                foreach (var st in starts)
                    if (Mathf.Abs(st.x - kv.Value.x) < 2f && Mathf.Abs(st.z - kv.Value.y) < 2.5f) { lowest = Mathf.Min(lowest, st.y); n++; }
                if (n == 0) { silent++; line += $"{kv.Key}: no shot seen; "; continue; }
                bool over = lowest >= wallTop;
                if (!over) low++;
                line += $"{kv.Key}: shots leave at {lowest - Ground.At(kv.Value.x, kv.Value.y):0.00} m ({n} shots){(over ? "" : " UNDER the wall")}; ";
            }
            Debug.Log($"parade {scene}: ironbound wall top {wallDrawn:0.00} m; {line}");
            // 21 Nov (shift-audit: the single shot was the play camera from above, the wall seen from its top): four sides each, east and
            // west square to the wall, so the eye sees the shooting height against the wall's top.
            foreach (var kv in placedAt)
                yield return PhotoAround(dir, $"{kv.Key}-beside-ironbound", WorldKit.ToWorld(kv.Value.x, (kv.Value.y + wallY) * 0.5f, 1.5f), 9f);
            // 21 Nov, his call: "the tower's height is fixed", shots go through walls ("don't make it too realistic"); only cliffs block a
            // tower's shots. So this is a record of where each tower's shots leave against the tallest wall, not a judgement.
            Check("record: where each tower's shots leave, against the ironbound wall's top (heights fixed, shots pass through walls)",
                  wallSaid == "ok" && placedAt.Count == kinds.Count,
                  $"wall {wallSaid}; ironbound top {wallDrawn:0.00} m; {placedAt.Count} of {kinds.Count} towers placed{(refused.Length > 0 ? " (refused: " + refused + ")" : "")}; {line}");
        }
    }
}
