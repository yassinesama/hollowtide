using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "rampall" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_rampall = Scene("rampall", "maps/abbey", "-", "-", "-", p => p.RampAllScene());

        // 19 Nov (feel 3373f910): the ram carrier walking at a stone wall on flat ground: its walk, the step back of its wind up and
        // the head landing on the wall pictured; its blows counted from the game's events.
        // rampall -map maps/abbey (20 Nov, his ask: the stone base on ramps for EVERY building): each kind the build bar places as one
        // building (the catalog's point rows, no name list) put halfway down a ramp in turn, left to finish rising, its base measured
        // (top at the floor 1 cm, its bottom edge never above the ground), pictured close, then taken down before the next. Kinds the
        // game refuses there are listed with the game's reason.
        IEnumerator RampAllScene()
        {
            // parade limit: 300 (every building kind, each finished at speed 3, pictured from two sides, then taken down)
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/rampall" : "../../../../Logs/rampall");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null && ui.Catalog != null, 30f);
            var rig = WorldGame.Current.Rig;
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 120f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            var kinds = new List<string>(); var items = new HashSet<string> { "wood", "plank", "stone", "block", "iron" };
            foreach (var r in ui.Catalog.rows) if (r.mode == PlaceMode.Point) { kinds.Add(r.kind); foreach (var it in r.cost.Keys) items.Add(it); }
            foreach (var it in items) Send(new DebugGive { item = it, count = 5000 }, it);
            yield return new WaitForSeconds(0.5f);
            var map = runner.Map; int gw = map.GridWidth, gh = map.GridHeight; float gc = map.GridCell;
            // One spot halfway down each ramp (20 Nov, side build: the unloader was refused on rock at the first one; the others are tried).
            var spots = new List<Vector2>();
            for (int i = 0; i < gw * gh && map.GridRamp.Length == gw * gh; i++)
                if (map.GridRamp[i] && map.GridLevel[i] == 0 && map.GridRampRise[i] >= 0.4f && map.GridRampRise[i] <= 0.6f)
                {
                    var cc = new Vector2(map.GridOriginX + (i % gw + 0.5f) * gc, map.GridOriginY + (i / gw + 0.5f) * gc);
                    bool near = false; foreach (var q in spots) if (Vector2.Distance(q, cc) < 8f) near = true;
                    if (!near) spots.Add(cc);
                }
            if (spots.Count == 0) { Check("a ramp to build on", false, "SETUP FAILED: no ramp on this map"); yield break; }
            var B = WorldGame.Current.Buildings;
            int placed = 0, good = 0; string bad = "", refused = "";
            foreach (var kind in kinds)
            {
                Vector2? at = null; var whys = new HashSet<string>(); int storeId = 0; var where = spots; List<Vector2> flushSpots = null;
                for (int pass = 0; pass < 2 && at == null; pass++)
                {
                    // 20 Nov (side build: the unloader read "rock", only the last spot's answer): an unloader must touch a storehouse (the
                    // rules' no_store), so on a second pass a storehouse (the bar's row that shows a pile) goes on the ramp first.
                    if (pass == 1)
                    {
                        if (!whys.Contains("no_store")) break;
                        var store = ui.Catalog.rows.Find(r => r.showsPile && r.mode == PlaceMode.Point);
                        if (store == null) break;
                        Vector2? storeAt = null;
                        yield return PlaceFirst(store.kind, Around(spots[0], 1f, 3), v => storeAt = v);
                        if (storeAt == null) break;
                        yield return new WaitForSeconds(1f);
                        float storeHalf = 0f; Vector2 storeMid = storeAt.Value;
                        var c0 = Cur; for (int i = 0; i < c0.BuildingCount; i++) if (Vector2.Distance(new Vector2(c0.BuildingX[i], c0.BuildingY[i]), storeAt.Value) < 1f) { storeId = c0.BuildingId[i]; storeHalf = c0.BuildingHalf[i]; storeMid = new Vector2(c0.BuildingX[i], c0.BuildingY[i]); }
                        // 20 Nov (side build of 98812b76: 1 m steps round its middle overlapped it or missed it): flush against each of its four
                        // sides, the two halves apart, slid along the side, each snapped as the game snaps a building of this size.
                        var row = ui.Catalog.rows.Find(r => r.kind == kind);
                        float mine = row != null ? row.size : 2f;
                        var flush = new List<Vector2>();
                        foreach (var d in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                            foreach (float slide in new[] { 0f, -0.5f, 0.5f, -1f, 1f })
                                flush.Add(RealSim.SnapBuilding(storeMid + d * (storeHalf + mine * 0.5f) + new Vector2(d.y, d.x) * slide, mine));
                        flushSpots = flush; where = new List<Vector2> { storeMid };
                    }
                    foreach (var spot in where)
                    foreach (var p in flushSpots ?? Around(spot, 1f, 3))
                    {
                        if (at != null) break;
                        string answer = null;
                        ui.Send(new PlaceBuilding { kind = kind, pos = p, byPlayer = true }, r => answer = r.ok ? "ok" : r.reason ?? "refused");
                        for (float t0 = Time.realtimeSinceStartup; answer == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                        if (answer == "ok") { at = p; break; }
                        whys.Add(answer ?? "no answer");
                    }
                }
                if (at == null) { refused += $"{kind} ({string.Join(", ", whys)}); "; continue; }
                int kindNo = -1; for (int q = 0; q < runner.Sim.BuildingNames.Count; q++) if (runner.Sim.BuildingNames[q] == kind) kindNo = q;
                placed++;
                ui.Send(new SetSpeed { speed = 3 }, _ => { }); runner.SetSpeed(3);
                int id = 0; float bx = 0f, by = 0f, bhalf = 0f;
                bool Rising()
                {
                    var r = Cur;
                    for (int i = 0; i < r.BuildingCount; i++)
                        // 20 Nov (side build: the mine read "no base"; the lumber camp taken down on the same spot was still there): this kind only
                        if (r.BuildingKind[i] == kindNo && !r.BuildingWrecked[i] && Vector2.Distance(new Vector2(r.BuildingX[i], r.BuildingY[i]), at.Value) < 2f) { id = r.BuildingId[i]; bx = r.BuildingX[i]; by = r.BuildingY[i]; bhalf = r.BuildingHalf[i]; return r.BuildingRising[i]; }
                    return true;
                }
                yield return WaitFor(() => !Rising(), 90f);
                bool finished = !Rising();
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
                yield return new WaitForSeconds(1f);
                var pl = id != 0 ? B.PlinthOf(id) : null;
                string fault = !finished ? "still rising after 90 s" : pl == null ? "no base" : null;
                if (pl != null)
                {
                    float top = Mathf.Abs(pl.Floor - Ground.Footprint(bx, by, bhalf > 0f ? bhalf : RenderSnapshot.TileSize / 2f)), over = 0f;
                    foreach (var b in pl.Bottom) over = Mathf.Max(over, b.y - Ground.At(b.x, b.z));
                    if (top > 0.01f) fault = $"top {top * 100f:0} cm off the floor";
                    else if (over > 0.001f) fault = $"bottom {over * 100f:0} cm over the ground";
                }
                if (fault == null) good++; else bad += $"{kind}: {fault}; ";
                float size = Mathf.Max(2f, bhalf * 2f);
                if (rig != null)
                    foreach (var (side, turn) in new[] { ("a", 0f), ("b", 180f) })   // two sides across the slope: a tree's crown may hide one
                    {
                        rig.Locked = false; rig.Yaw = SideOnYaw(bx, by) + turn; rig.Jump(WorldKit.ToWorld(bx, by, 1f), 4f + size * 2f);
                        for (int f = 0; f < 6; f++) { FrameCap.Stir(); yield return null; }
                        Photo(System.IO.Path.Combine(dir, $"{placed:00}-{kind}-{side}.png"));
                        yield return new WaitForEndOfFrame(); yield return null;
                    }
                Debug.Log($"parade {scene}: {kind} at ({bx:0.0}, {by:0.0}), {(fault ?? "base ok")}");
                string gone = null;
                ui.Send(new Remove { id = id }, r => gone = r.ok ? "ok" : r.reason);
                for (float t0 = Time.realtimeSinceStartup; gone == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                // The storehouse put down for it goes too (20 Nov: it stayed beside every later building in the pictures): asked twice, the answer logged.
                for (int tryNo = 0; tryNo < 2 && storeId != 0; tryNo++)
                {
                    string sg = null;
                    ui.Send(new Remove { id = storeId }, r => sg = r.ok ? "ok" : r.reason);
                    for (float t0 = Time.realtimeSinceStartup; sg == null && Time.realtimeSinceStartup - t0 < 5f; ) yield return null;
                    Debug.Log($"parade {scene}: storehouse {storeId} taken down: {sg ?? "no answer"}");
                    if (sg == "ok") break;
                    yield return new WaitForSeconds(2f);
                }
                yield return new WaitForSeconds(1.5f);
            }
            Check("every building kind placed on a ramp stands on its stone base: top at the floor, no gap", placed > 0 && good == placed,
                  $"{kinds.Count} kinds on the bar, {placed} placed on the ramp, {good} with a sound base; {(bad.Length > 0 ? "faults: " + bad : "")}pictures in Logs/rampall");
            Check("every building kind the bar places can be placed on a ramp", refused.Length == 0, refused.Length == 0 ? $"all {kinds.Count}" : "refused: " + refused);
        }
    }
}
